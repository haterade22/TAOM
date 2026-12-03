using System;
using System.Collections.Generic;
using System.Linq;
using BehaviorTreeWrapper;
using TAOM.Core.Logging;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.AdvancedCombat;

/// <summary>
/// Cells of live agents for the creature trees' range scans. The cells are rebuilt every two seconds
/// from the mission tick while something reads them: a build nobody queried makes the next scheduled
/// rebuild a skip, and the next query rebuilds first. Until #592 the trees read the grid from the
/// engine's asynchronous agent tick while this tick rebuilt it; the third player freeze of 2026-09-13
/// had nothing but four warg trees, each scanning here on every evaluation. Every reader and the
/// rebuild are on the mission tick now, the tripwire reports any thread that comes back, and the
/// rebuild fills the spare of two maps and publishes it by one reference write, so a reader never
/// walks a map being cleared (#592, #595). A removal uses each map's agent-to-cell index and reaches both maps.
/// </summary>
public class SpatialGrid
{
    public static SpatialGrid Instance { get; internal set; }

    // Two maps: a rebuild fills the spare one and publishes it by one reference write, so the map a reader
    // holds is never cleared under it until a later rebuild. Each map has its agent-to-cell index, which
    // makes a removal one cell's List.Remove per map instead of a walk over every cell.
    private Dictionary<(int, int), List<Agent>> _grid = new();
    private Dictionary<Agent, (int, int)> _cellOf = new();
    private Dictionary<(int, int), List<Agent>> _spareGrid = new();
    private Dictionary<Agent, (int, int)> _spareCellOf = new();
    private readonly Stack<List<Agent>> _spareLists = new();

    // The list the last UpdateGrid passed (the mission's live AllAgents), whether anything queried the last
    // build, and how many scheduled rebuilds were skipped since it because nothing did.
    private List<Agent>? _agents;
    private bool _queriedSinceBuild;
    private int _skippedRebuilds;
    private bool _skipLogged;
    private bool _queryRebuildLogged;

    /// <summary>Builds made so far; tests read it.</summary>
    internal int BuildCount { get; private set; }

    /// <summary>Where the grid's INFO lines go: the file log, or a test's capture.</summary>
    internal Action<string> InfoLog { get; set; } = LogInfoToFile;

    public float CellSize = 20f;

    // Far beyond any map: a query past it is a bad input, and every cell index it names fits an int.
    private const float MaxQueryExtent = 1e7f;

    private static readonly Action<string> ReportOffThread =
        message => Debug.Print(message, 0, Debug.DebugColor.Red);

    // Removals raised off the main thread (OnAgentDeleted is native's to place, #634), applied from the
    // mission tick by ApplyPendingRemovals so only that tick ever edits a cell list.
    private static readonly Action<string> ReportParkedRemoval =
        message => Debug.Print(message, 0, Debug.DebugColor.Yellow);
    private readonly DeferredCallbackQueue _pendingRemovals = new(ReportParkedRemoval);

    // The Agent-typed API delegates to the generic helpers below, which never touch an Agent, so
    // tests can run the exact query on plain points. One position read per agent per query.
    private static readonly Func<Agent, Vec3> AgentPosition = agent => agent.Position;
    private static readonly Func<Agent, bool> IsLiveAgent = agent => agent.IsActive();

    // The two engine reads the grid makes on an agent. A seam, like InfoLog: a test drives the rebuild, the
    // wake-up query and the removals on bare Agent objects with no native pointer behind them.
    internal Func<Agent, Vec3> PositionOf { get; set; } = AgentPosition;
    internal Func<Agent, bool> IsLive { get; set; } = IsLiveAgent;

    private static void LogInfoToFile(string message)
    {
        try { IoC.Resolve<IModLogger>()?.LogInfo(message); }
        catch { /* a log line must never break the mission tick */ }
    }

    public void UpdateGrid(List<Agent> agents)
    {
        MissionThreadGuard.NoteCall("SpatialGrid.UpdateGrid", ReportOffThread);
        _agents = agents;
        // Nothing read the last build: skip this one. The next query rebuilds first, so a reader that
        // arrives later (a creature spawned mid-battle) never sees cells older than a rebuild would give it.
        if (BuildCount > 0 && !_queriedSinceBuild)
        {
            _skippedRebuilds++;
            if (!_skipLogged)
            {
                _skipLogged = true;
                InfoLog($"[SpatialGrid] Scheduled rebuild skipped: nothing queried build {BuildCount}, so rebuilds pause " +
                    "while nothing reads the grid and the next query rebuilds first. Logged once per grid (one grid per mission).");
            }
            return;
        }
        Rebuild(agents);
    }

    private void Rebuild(List<Agent> agents)
    {
        BuildCellsInto(_spareGrid, _spareCellOf, _spareLists, agents, IsLive, PositionOf, CellSize);
        (_grid, _spareGrid) = (_spareGrid, _grid);
        (_cellOf, _spareCellOf) = (_spareCellOf, _cellOf);
        _queriedSinceBuild = false;
        _skippedRebuilds = 0;
        BuildCount++;
    }

    /// <summary>
    /// Drop a deleted agent from both maps. Its managed handle would otherwise sit here until the next rebuild,
    /// reading position from the engine slot its index now belongs to (#595).
    /// </summary>
    public void Remove(Agent agent)
    {
        if (agent == null) return;
        _pendingRemovals.RunOrDefer("SpatialGrid.Remove", () => RemoveNow(agent));
    }

    /// <summary>Applies removals parked off the main thread. Call from the mission tick.</summary>
    public void ApplyPendingRemovals() => _pendingRemovals.Drain();

    internal int PendingRemovalCount => _pendingRemovals.Count;

    /// <summary>Every agent handle either map generation holds, in its cells and in its agent-to-cell index;
    /// tests read it.</summary>
    internal IEnumerable<Agent> HeldAgents() =>
        _grid.Values.Concat(_spareGrid.Values).SelectMany(cell => cell).Concat(_cellOf.Keys).Concat(_spareCellOf.Keys);

    // Both generations: no rebuild reaches the spare map while nothing queries the grid, and a deleted agent keeps
    // its Mission reference, so a handle left there would hold the finished mission until the next mission's
    // AdvancedCombatBehavior replaced the grid (the base held no deleted agent). The grid's surviving agents still
    // reach that mission through Agent.Team until then, which this removal does not change (plan 033 review, R18).
    private void RemoveNow(Agent agent)
    {
        RemoveFromCells(_grid, _cellOf, agent);
        RemoveFromCells(_spareGrid, _spareCellOf, agent);
    }

    /// <summary>Buckets every included item by the cell of its position into <paramref name="cells"/> and
    /// records each item's cell in <paramref name="cellOf"/>, after returning the previous build's lists to
    /// <paramref name="spareLists"/>. Pure; tests drive it with plain points.</summary>
    internal static void BuildCellsInto<T>(Dictionary<(int, int), List<T>> cells, Dictionary<T, (int, int)> cellOf,
        Stack<List<T>> spareLists, List<T> items, Func<T, bool> include, Func<T, Vec3> positionOf, float cellSize)
    {
        foreach (List<T> list in cells.Values)
        {
            list.Clear();
            spareLists.Push(list);
        }
        cells.Clear();
        cellOf.Clear();
        foreach (T item in items)
        {
            if (!include(item))
                continue;
            Vec3 pos = positionOf(item);
            var key = ((int)Math.Floor(pos.x / cellSize), (int)Math.Floor(pos.y / cellSize));
            if (!cells.TryGetValue(key, out List<T> list))
            {
                list = spareLists.Count > 0 ? spareLists.Pop() : new List<T>();
                cells[key] = list;
            }
            list.Add(item);
            cellOf[item] = key;
        }
    }

    /// <summary>The fresh-container form, kept for the query tests.</summary>
    internal static Dictionary<(int, int), List<T>> BuildCells<T>(List<T> items, Func<T, bool> include, Func<T, Vec3> positionOf, float cellSize)
    {
        var cells = new Dictionary<(int, int), List<T>>();
        BuildCellsInto(cells, new Dictionary<T, (int, int)>(), new Stack<List<T>>(), items, include, positionOf, cellSize);
        return cells;
    }

    /// <summary>Removes <paramref name="item"/> from the one cell <paramref name="cellOf"/> names. Returns
    /// false when it is in no cell. Pure.</summary>
    internal static bool RemoveFromCells<T>(Dictionary<(int, int), List<T>> cells, Dictionary<T, (int, int)> cellOf, T item)
    {
        if (!cellOf.TryGetValue(item, out (int, int) key)) return false;
        cellOf.Remove(item);
        return cells.TryGetValue(key, out List<T> list) && list.Remove(item);
    }

    public List<Agent> GetAgentsInRadius(Vec3 center, float radius)
    {
        List<Agent> agents = new();
        GetAgentsInRadius(center, radius, agents);
        return agents;
    }

    /// <summary>
    /// Zero-alloc overload: clears <paramref name="buffer"/> and fills it with the agents in radius. Use from
    /// per-eval BT hot paths (e.g. the creature engage decorators) with a reusable field buffer to avoid a fresh
    /// List allocation every scan — the shared <c>ElephantLikeEngageDecorator</c> uses the equivalent
    /// <c>Mission.GetNearbyAgents(..., scratch)</c> form. The allocating overload above delegates here.
    /// </summary>
    public void GetAgentsInRadius(Vec3 center, float radius, List<Agent> buffer)
    {
        PrepareQuery("SpatialGrid.GetAgentsInRadius");
        CollectInRadius(_grid, center, radius, CellSize, PositionOf, buffer);
    }

    /// <summary>
    /// Whether any live agent within <paramref name="radius"/> of <paramref name="center"/> passes <paramref name="test"/>, for the
    /// per-frame creature trees that only need a yes or no. It walks the cells from the center outward, stops at the first match,
    /// runs the cheap <paramref name="test"/> before it reads a position, and builds no list. Pass a static lambda and a small
    /// struct for <paramref name="state"/> and a call allocates nothing. It looks in the same cells as
    /// <see cref="GetAgentsInRadius(Vec3, float, List{Agent})"/>, so the two answer alike for the same grid.
    /// </summary>
    public bool AnyAgentInRadius<TState>(Vec3 center, float radius, Func<Agent, TState, bool> test, TState state)
    {
        PrepareQuery("SpatialGrid.AnyAgentInRadius");
        return AnyInRadius(_grid, center, radius, CellSize, PositionOf, test, state);
    }

    /// <summary>
    /// What every query does first: report a read off the mission thread, rebuild when scheduled rebuilds were skipped, and mark the
    /// build read so that the next scheduled rebuild runs.
    /// </summary>
    private void PrepareQuery(string site)
    {
        bool offThread = MissionThreadGuard.NoteCall(site, ReportOffThread);
        // Only the mission thread may build; an off-thread reader (a reported regression) reads what is there.
        if (_skippedRebuilds > 0 && !offThread && _agents != null)
        {
            if (!_queryRebuildLogged)
            {
                _queryRebuildLogged = true;
                InfoLog($"[SpatialGrid] A query found {_skippedRebuilds} scheduled rebuilds skipped and rebuilt the grid " +
                    $"before answering (build {BuildCount + 1}). Logged once per grid (one grid per mission).");
            }
            Rebuild(_agents);
        }
        _queriedSinceBuild = true;
    }

    /// <summary>
    /// Clears <paramref name="buffer"/> and fills it with the items whose position is within
    /// <paramref name="radius"/> of <paramref name="center"/> (3D distance, inclusive), looking up only
    /// the cells in the query's bounding box. Returns how many cells it looked up. Touches no state
    /// but the caller's buffer.
    /// </summary>
    internal static int CollectInRadius<T>(Dictionary<(int, int), List<T>> cells, Vec3 center, float radius, float cellSize, Func<T, Vec3> positionOf, List<T> buffer)
    {
        buffer.Clear();
        float radiusSquared = radius * radius;
        int minX = (int)Math.Floor((center.x - radius) / cellSize);
        int maxX = (int)Math.Floor((center.x + radius) / cellSize);
        int minY = (int)Math.Floor((center.y - radius) / cellSize);
        int maxY = (int)Math.Floor((center.y + radius) / cellSize);

        // Cells are keyed on (x, y) only: a battlefield's vertical spread is a few metres, so a z axis
        // mostly added empty lookups (7 x 7 x 7 = 343 for the warg's 60 m scan, now 7 x 7 = 49). The
        // distance test below stays 3D, so on a grid built from current positions the result is the
        // same sphere. Between rebuilds (every 2 s) positions are live and cells are not: a column
        // also returns an agent that has since moved up or down into the sphere, which a z cell
        // would have missed. Within a column, items come back in build order.
        int probes = 0;
        for (int x = minX; x <= maxX; x++)
        for (int y = minY; y <= maxY; y++)
        {
            probes++;
            if (!cells.TryGetValue((x, y), out List<T> cell)) continue;
            foreach (T item in cell)
            {
                Vec3 pos = positionOf(item);
                float dx = pos.x - center.x;
                float dy = pos.y - center.y;
                float dz = pos.z - center.z;
                if (dx * dx + dy * dy + dz * dz <= radiusSquared)
                    buffer.Add(item);
            }
        }
        return probes;
    }

    /// <summary>
    /// True when an item that passes <paramref name="test"/> lies within <paramref name="radius"/> of <paramref name="center"/> (3D distance,
    /// inclusive). It looks in the same cells as <see cref="CollectInRadius{T}"/>, the query's bounding box, but in rings from the center
    /// cell outward, so a crowd that holds a match near the center is not walked. <paramref name="test"/> runs before the position is
    /// read, so an item it refuses costs no read. A center or radius that is no number, or a radius below zero, answers false: a NaN cast
    /// to int is int.MinValue and would name a wrong cell. Touches no state.
    /// </summary>
    internal static bool AnyInRadius<T, TState>(Dictionary<(int, int), List<T>> cells, Vec3 center, float radius, float cellSize,
        Func<T, Vec3> positionOf, Func<T, TState, bool> test, TState state)
    {
        // A positive requirement, so NaN fails it. The bound keeps every cell index far inside the int range.
        if (!(radius >= 0f && radius < MaxQueryExtent && cellSize > 0f && Math.Abs(center.x) < MaxQueryExtent && Math.Abs(center.y) < MaxQueryExtent))
            return false;

        float radiusSquared = radius * radius;
        int centerX = (int)Math.Floor(center.x / cellSize);
        int centerY = (int)Math.Floor(center.y / cellSize);
        int minX = (int)Math.Floor((center.x - radius) / cellSize);
        int maxX = (int)Math.Floor((center.x + radius) / cellSize);
        int minY = (int)Math.Floor((center.y - radius) / cellSize);
        int maxY = (int)Math.Floor((center.y + radius) / cellSize);
        int rings = Math.Max(Math.Max(centerX - minX, maxX - centerX), Math.Max(centerY - minY, maxY - centerY));

        for (int ring = 0; ring <= rings; ring++)
        {
            // A ring is the cells at Chebyshev distance `ring` from the center cell, cut to the box: its top and bottom rows, then the
            // two columns between them. Ring 0 is the center cell alone.
            int left = centerX - ring, right = centerX + ring, top = centerY - ring, bottom = centerY + ring;
            int rowFrom = Math.Max(left, minX), rowTo = Math.Min(right, maxX);
            if (top >= minY && top <= maxY)
            {
                for (int x = rowFrom; x <= rowTo; x++)
                {
                    if (AnyInCell(cells, x, top, center, radiusSquared, positionOf, test, state)) return true;
                }
            }

            if (ring == 0)
                continue;

            if (bottom >= minY && bottom <= maxY)
            {
                for (int x = rowFrom; x <= rowTo; x++)
                {
                    if (AnyInCell(cells, x, bottom, center, radiusSquared, positionOf, test, state)) return true;
                }
            }

            int columnFrom = Math.Max(top + 1, minY), columnTo = Math.Min(bottom - 1, maxY);
            if (left >= minX && left <= maxX)
            {
                for (int y = columnFrom; y <= columnTo; y++)
                {
                    if (AnyInCell(cells, left, y, center, radiusSquared, positionOf, test, state)) return true;
                }
            }

            if (right >= minX && right <= maxX)
            {
                for (int y = columnFrom; y <= columnTo; y++)
                {
                    if (AnyInCell(cells, right, y, center, radiusSquared, positionOf, test, state)) return true;
                }
            }
        }

        return false;
    }

    private static bool AnyInCell<T, TState>(Dictionary<(int, int), List<T>> cells, int x, int y, Vec3 center, float radiusSquared,
        Func<T, Vec3> positionOf, Func<T, TState, bool> test, TState state)
    {
        if (!cells.TryGetValue((x, y), out List<T> cell))
            return false;

        foreach (T item in cell)
        {
            if (!test(item, state))
                continue;
            Vec3 pos = positionOf(item);
            float dx = pos.x - center.x;
            float dy = pos.y - center.y;
            float dz = pos.z - center.z;
            if (dx * dx + dy * dy + dz * dz <= radiusSquared)
                return true;
        }

        return false;
    }

    public List<Agent> GetNearAliveAgentsInRange(float range, Agent target)
    {
        return GetAgentsInRadius(target.Position, range);
    }

    public List<Agent> GetNearAliveAgentsInRange(float range, Vec3 targetPos)
    {
        return GetAgentsInRadius(targetPos, range);
    }

    /// <summary>Zero-alloc overload — fills <paramref name="buffer"/> with the alive agents in range of <paramref name="target"/>.</summary>
    public void GetNearAliveAgentsInRange(float range, Agent target, List<Agent> buffer)
    {
        GetAgentsInRadius(target.Position, range, buffer);
    }
}
