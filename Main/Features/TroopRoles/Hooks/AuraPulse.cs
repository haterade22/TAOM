using System;
using System.Collections.Generic;
using System.Diagnostics;
using TAOM.Core.Collections;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.DreadAura.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The aura pulse's engine side (#1649 rally, #1652 slice 7): the sources, ONE nearby-ally query for each source that serves all of his auras, and what each aura then
/// does to the allies it reaches. A source is a soldier whose profile has a rally trait or aura rows, or a banner bearer while he carries the standard and his
/// culture has a banner aura; the rows are read from the profile at each pulse, so a hero named general pulses as a commander from then on. Which source pulses when
/// is <see cref="AuraSourceBook{TSource}"/>'s (eight queries a frame, a pulse a second, spread over tenths), the rows of a pulse and its one radius are
/// <see cref="AuraPulsePlan"/>'s, what a morale row gives is <see cref="TroopRoleService.MoraleGain"/>'s, and a melee, charge or stamina row writes a timed boost
/// (<see cref="AuraBoostTable{TKey}"/>) that the damage hook and Stamina read, so no hit asks a query.
/// "Ally" is every team not hostile to the source's, an allied army included; the query returns its own centre, which is skipped by reference, so no aura reaches the
/// soldier who gives it. Morale goes through <see cref="DreadAgentGate.CanAffect"/> (a live AI-controlled human with a morale component: the gate the Dread Aura writes
/// through, which also keeps this behavior to the soldiers this peer owns in co-op) and never to a soldier who is routing; one morale source gives to an ally in a round,
/// the first to reach him. A boost goes to any live human who is not a mount. A source who is dead, routed, panicked or no longer in his slot is let go at the next round.
/// Main thread only, from the mission tick. Holds agent references for one mission: <see cref="Clear"/> at its end. A throw stands the pulse down for the mission after
/// one log line. Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class AuraPulse
{
    private readonly TroopRoleRuntime _runtime;
    private readonly AuraSourceBook<Agent> _book = new AuraSourceBook<Agent>();
    private readonly AuraPulsePlan _plan = new AuraPulsePlan();
    private readonly HeartenRunner _hearten;
    private readonly BannerBearerWatch _watch;
    private readonly Func<Agent, bool> _wantsBearer;
    private readonly Func<Agent, bool> _isGone;
    private readonly List<RallyPulseScheduler<Agent>.Due> _due = new List<RallyPulseScheduler<Agent>.Due>();
    /// <summary>Every Mission.GetNearby* overload clears the list it is handed, so one field keeps the pulse allocation-free.</summary>
    private readonly MBList<Agent> _nearby = new MBList<Agent>();
    private readonly HashSet<Agent> _rallied = new HashSet<Agent>(ReferenceIdentity.Instance);
    private readonly HashSet<Agent> _rallySources = new HashSet<Agent>(ReferenceIdentity.Instance);
    private readonly HashSet<Agent> _auraSources = new HashSet<Agent>(ReferenceIdentity.Instance);
    private readonly HashSet<Agent> _bearers = new HashSet<Agent>(ReferenceIdentity.Instance);
    private bool _disabled;
    private int _sources;
    private int _pulses;
    private int _rallies;
    private float _given;
    private int _auraSourceCount;
    private int _bearerCount;
    private int _auraPulses;
    private float _auraGiven;
    private float _maxStrength;
    private long _slowestTicks;
    private float _slowestAt;
    private float _openedAt;
    private float _battleStart = float.NaN;
    private bool _timedOnce;
    private long _firstTicks;
    private long _nearbySeen;
    private long _rowsDropped;
    private bool _droppedLogged;
    private long _totalTicks;

    public AuraPulse(TroopRoleRuntime runtime)
    {
        _runtime = runtime;
        _hearten = new HeartenRunner(runtime);
        _watch = new BannerBearerWatch(_book.Nominate);
        _wantsBearer = WantsBearer;
        _isGone = IsGone;
    }

    /// <summary>Rally sources added this mission (a soldier with a rally trait), whether or not they were pruned later or the pulse stood down.</summary>
    public int SourcesRegistered => _sources;

    /// <summary>Pulses of a source that had a rally row.</summary>
    public int Pulses => _pulses;

    /// <summary>Allies rallied by a rally row this mission, counted once for each pulse that raised one's morale.</summary>
    public int AlliesRallied => _rallies;

    public float MoraleGiven => _given;

    /// <summary>Aura sources (#1652 slice 7): soldiers with an aura row of their own and banner bearers, each counted once.</summary>
    public int AuraSources => _auraSourceCount;

    /// <summary>The aura sources that carried a standard while their culture had a banner aura.</summary>
    public int AuraBearers => _bearerCount;

    /// <summary>Pulses of a source that had an aura row (a pulse with both a rally and an aura row counts here and in <see cref="Pulses"/>).</summary>
    public int AuraPulses => _auraPulses;

    /// <summary>Morale the morale rows of the data's gave, in morale points.</summary>
    public float AuraMorale => _auraGiven;

    /// <summary>The highest grown strength an aura row of the data's reached at a pulse.</summary>
    public float AuraMaxStrength => _maxStrength;

    /// <summary>The slowest frame of pulse work among the frames on which a source pulsed, the first such frame excepted, in milliseconds. One pulse serves the rally and the auras, so both lines read it.</summary>
    public double SlowestFrameMs => _slowestTicks * 1000.0 / Stopwatch.Frequency;

    /// <summary>The first frame on which a source pulsed, in milliseconds. It is kept apart from the slowest frame, because it includes the first run of the pulse code.</summary>
    public double FirstFrameMs => _firstTicks * 1000.0 / Stopwatch.Frequency;

    /// <summary>The allies the nearby-ally queries returned, summed over every pulse: with the pulse counts, the mean size of a query.</summary>
    public long NearbySeen => _nearbySeen;

    /// <summary>Aura rows that did not fit in a pulse, summed over every pulse; above zero means the data gives a source more rows than a pulse carries.</summary>
    public long RowsDropped => _rowsDropped;

    /// <summary>The mission time of the slowest frame, in seconds after the gate opened (<see cref="GateOpened"/>): when the outlier happened, which its length alone does not say.</summary>
    public float SlowestAtSeconds => _slowestTicks > 0 ? _slowestAt - _openedAt : 0f;

    /// <summary>The pulse work of every frame on which a source pulsed, in milliseconds.</summary>
    public double TotalFrameMs => _totalTicks * 1000.0 / Stopwatch.Frequency;

    /// <summary>True once a throw has stopped the pulse for the mission: the check lines fail on it.</summary>
    public bool StoodDown => _disabled;

    /// <summary>Hearten runner delegated from this pulse so <see cref="TroopRolesMissionLogic"/> stays under 150 lines (#1760).</summary>
    internal HeartenRunner Hearten => _hearten;

    /// <summary>The gate opened at this mission time: the zero of <see cref="SlowestAtSeconds"/>, and the start of listening for banner events.</summary>
    public void GateOpened(Mission mission, float now)
    {
        _openedAt = now;
        _watch.Attach(mission);
    }

    /// <summary>
    /// Adds a soldier whose role has a rally or an aura, or who is built carrying a standard of a culture that has a banner aura (a reinforcement bearer). Called for every
    /// soldier built and for a hero named a general; a second call changes nothing. A throw would break the spawn that raised OnAgentBuild (lesson #595), so it stands the pulse down.
    /// </summary>
    public void TryRegister(Agent? agent, float now)
    {
        if (agent == null || !agent.IsHuman || agent.IsMount)
            return;
        _hearten.TryRegister(agent, now);
        if (_disabled)
            return;
        try
        {
            var profile = _runtime.ProfileOf(agent.Character);
            var traits = profile.Traits;
            var standard = profile.BannerAuras.Length > 0 && agent.Banner != null;
            if (!traits.HasAuraSource && !standard)
                return;
            _book.Add(agent, now);
            if (traits.HasRally && _rallySources.Add(agent))
                _sources++;
            if (traits.HasAuras && _auraSources.Add(agent))
            {
                _auraSourceCount++;
                ArmKinds(traits.Auras);
            }

            if (standard)
                ArmKinds(profile.BannerAuras);
        }
        catch (Exception ex)
        {
            StandDown(ex);
        }
    }

    public void Tick(Mission mission, float now)
    {
        if (!_disabled)
        {
            if (float.IsNaN(_battleStart))
            {
                _battleStart = now;
                _book.Restart(now);
            }
            try
            {
                _book.Admit(now, _wantsBearer);
                if (_runtime.Boosts.AnyArmed)
                    _runtime.Board.SetNow(now);
                if (_book.Count > 0)
                    Pulse(mission, now);
            }
            catch (Exception ex)
            {
                StandDown(ex);
            }
        }
        _hearten.Tick(mission, now);
    }

    public void Clear()
    {
        ClearAura();
        _hearten.Clear();
    }

    private void ClearAura()
    {
        _watch.Detach();
        _book.Clear();
        _due.Clear();
        _nearby.Clear();
        _rallied.Clear();
        _rallySources.Clear();
        _auraSources.Clear();
        _bearers.Clear();
    }

    /// <summary>A nominated soldier is a source when his culture has a banner aura. Whether he carries the standard is read at his pulse, a second later.</summary>
    private bool WantsBearer(Agent agent)
    {
        if (IsGone(agent) || !agent.IsHuman || agent.IsMount)
            return false;
        var banner = _runtime.ProfileOf(agent.Character).BannerAuras;
        if (banner.Length == 0)
            return false;
        ArmKinds(banner);
        return true;
    }

    /// <summary>A kind of boost that some source gives is armed, so the hooks read the table; morale needs none.</summary>
    private void ArmKinds(AuraTrait[] rows)
    {
        foreach (var row in rows)
            if (row.Kind != AuraKind.Morale)
                _runtime.Boosts.Arm(row.Kind);
    }

    /// <summary>
    /// One frame: the sources due, each pulsed. A new round forgets who was rallied, opens a round of the boost table and lets go the sources that fell, were routed, lost
    /// their slot or carry nothing. A frame on which no source is due is not timed; a frame that pulses costs two timestamp reads for the measurement.
    /// </summary>
    private void Pulse(Mission mission, float now)
    {
        _book.SelectDue(now, _due);
        if (_due.Count == 0)
            return;
        var started = Stopwatch.GetTimestamp();
        if (_book.StartsRound(now))
        {
            _rallied.Clear();
            _runtime.Boosts.BeginRound();
            _book.Prune(_isGone);
        }

        for (var i = 0; i < _due.Count; i++)
            PulseFrom(mission, _due[i], now);
        var ticks = Stopwatch.GetTimestamp() - started;
        _totalTicks += ticks;
        if (!_timedOnce)
        {
            _timedOnce = true;
            _firstTicks = ticks;
        }
        else if (ticks > _slowestTicks)
        {
            _slowestTicks = ticks;
            _slowestAt = now;
        }
    }

    private void PulseFrom(Mission mission, RallyPulseScheduler<Agent>.Due due, float now)
    {
        var source = due.Source;
        var team = source.Team;
        if (IsGone(source) || team == null)
            return;
        var profile = _runtime.ProfileOf(source.Character);
        var own = profile.Traits.SourceAuras;
        var banner = profile.BannerAuras.Length > 0 && source.Banner != null ? profile.BannerAuras : null;
        if (own.Length == 0 && banner == null)
        {
            _book.MarkDormant(source);
            return;
        }

        if (banner != null)
            NoteBearer(source);
        _plan.Load(own, banner, now - Math.Max(due.AddedAt, _battleStart));
        if (_plan.Dropped > 0)
            NoteDropped(source, _plan.Dropped);
        if (_plan.Count == 0 || !(_plan.QueryRadius > 0f))
            return;
        if (_plan.HasRally)
            _pulses++;
        if (_plan.HasAura)
        {
            _auraPulses++;
            if (_plan.MaxAuraStrength > _maxStrength)
                _maxStrength = _plan.MaxAuraStrength;
        }

        var origin = source.Position.AsVec2;
        mission.GetNearbyAllyAgents(origin, _plan.QueryRadius, team, _nearby);
        _nearbySeen += _nearby.Count;
        foreach (var ally in _nearby)
            Touch(source, ally, origin, due.Elapsed, now);
    }

    /// <summary>A source has more rows than a pulse carries: counted for the aura line at every pulse, and written to the log once a mission.</summary>
    private void NoteDropped(Agent source, int dropped)
    {
        _rowsDropped += dropped;
        if (_droppedLogged)
            return;
        _droppedLogged = true;
        _runtime.Logger.LogWarning($"[TroopRoles] an aura source ({source.Character?.StringId}) has {dropped} more aura rows than the {AuraLimits.MaxRowsPerPulse} a pulse carries; the rows past the limit give nothing");
    }

    /// <summary>A bearer is counted once, as a source and as a bearer, however often he takes the standard up.</summary>
    private void NoteBearer(Agent source)
    {
        if (_auraSources.Add(source))
            _auraSourceCount++;
        if (_bearers.Add(source))
            _bearerCount++;
    }

    /// <summary>
    /// One ally of one pulse, offered to every row that reaches him. The query's list can hold a null (a reclaimed id), and holds the source himself, who is skipped by
    /// reference. The ally's distance is read only when some row reaches less far than the query.
    /// </summary>
    private void Touch(Agent source, Agent ally, Vec2 origin, float elapsed, float now)
    {
        if (ally == null || ReferenceEquals(ally, source))
            return;
        var distanceSquared = _plan.NeedsDistance ? ally.Position.AsVec2.DistanceSquared(origin) : 0f;
        for (var i = 0; i < _plan.Count; i++)
        {
            if (_plan.NeedsDistance && !_plan.Reaches(i, distanceSquared))
                continue;
            var row = _plan.RowAt(i);
            if (row.Kind == AuraKind.Morale)
                Rally(row, _plan.StrengthAt(i), ally, elapsed);
            else
                Boost(row, _plan.StrengthAt(i), ally, now);
        }
    }

    /// <summary>A morale row's gift to one ally: the gate, the rule of the round, the write, and the count for the line the row belongs to.</summary>
    private void Rally(AuraTrait row, float strength, Agent ally, float elapsed)
    {
        if (_rallied.Contains(ally) || !DreadAgentGate.CanAffect(ally) || ally.CommonAIComponent.IsPanicked)
            return;
        var gain = _runtime.Service.MoraleGain(strength, row.Ceiling, false, false, ally.GetMorale(), elapsed);
        if (!(gain > 0f))
            return;
        ally.ChangeMorale(gain);
        _rallied.Add(ally);
        if (row.IsRally)
        {
            _rallies++;
            _given += gain;
        }
        else
        {
            _auraGiven += gain;
        }
    }

    /// <summary>A melee, charge or stamina row's boost for one ally: written beside the agent object, for a live human who is not a mount (a mount's blows are his rider's).</summary>
    private void Boost(AuraTrait row, float strength, Agent ally, float now)
    {
        if (!ally.IsActive() || !ally.IsHuman || ally.IsMount)
            return;
        _runtime.Boosts.Write(row.Kind, ally.Index, ally, strength, now);
    }

    private static bool IsGone(Agent agent) =>
        agent == null || !agent.IsActive() || !AgentSlotIdentity.IsCurrentOccupant(agent) || (agent.CommonAIComponent?.IsPanicked ?? false);

    private void StandDown(Exception ex)
    {
        _disabled = true;
        ClearAura();
        _runtime.Boosts.Clear();
        _runtime.Logger.LogError($"[TroopRoles] the aura pulse stands down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
    }
}
