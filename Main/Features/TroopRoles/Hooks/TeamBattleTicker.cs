using System;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks.Behaviors;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Fills the team battle board twice a second (#1652 slice 3, docs/features/troop-roles.md). Main thread, from the mission tick while the
/// gate is live and the battle is on; <see cref="TickHits"/> runs on every live frame, whatever the mode. It reads what the engine already keeps and walks no agent:
/// the length of each team's <c>ActiveAgents</c> (the soldiers spawned and still fighting, heroes and the player included, mounts left out
/// because a mount has no team; a routing soldier still counts until he leaves the field), the troops not yet spawned for each side
/// (<c>DefaultBattleMissionAgentSpawnLogic.NumberOfRemaining...Troops</c>, added once to each side that has a team in the group, so a reinforcement wave
/// is not mistaken for a lost battle), <c>Mission.GetRemovedAgentRatioForSide</c> (the engine's own share of a side removed, over the side's
/// whole strength) and one <c>IsEnemyOf</c> per pair of teams. A tick costs a few dozen managed reads and, for four teams, twelve native
/// hostility calls; after the first tick it allocates nothing. On its first run, and when the number of teams changes, it also gives every formation the
/// set-spears and shelter behaviours (<see cref="SpearBraceInstaller"/>), when the option is on. A throw stands the board down for the mission after one log line.
/// Boundary code, game-tested (ADR-008): the arithmetic is <see cref="TeamBattleMath"/>'s.
/// </summary>
public sealed class TeamBattleTicker
{
    /// <summary>Seconds between runs.</summary>
    public const float IntervalSeconds = 0.5f;

    private readonly TroopRoleRuntime _runtime;
    private readonly int[] _reserve = new int[2];
    private readonly float[] _removed = new float[2];
    private int[] _index = new int[8];
    private int[] _side = new int[8];
    private int[] _active = new int[8];
    private bool[] _hostile = new bool[64];
    private float _next;
    private bool _spawnLooked;
    private DefaultBattleMissionAgentSpawnLogic? _spawn;
    private bool _disabled;
    private int _teamsWithSpearBrace = -1;

    private readonly SwayRunner _sway;
    private readonly RoleEffectRunner _effects;
    private readonly WheelsRunner _wheels;
    private readonly RangeProbeRunner _ranges;
    private readonly RecklessRunner _reckless;

    public TeamBattleTicker(TroopRoleRuntime runtime)
    {
        _runtime = runtime;
        _sway = new SwayRunner(runtime);
        _effects = new RoleEffectRunner(runtime);
        _wheels = new WheelsRunner(runtime);
        _ranges = new RangeProbeRunner(runtime);
        _reckless = new RecklessRunner(runtime);
    }

    /// <summary>
    /// One frame of a live mission, whatever its mode: the role effects (#1690, poison included) take the hits that wait for them and lower health once a second. Hits
    /// land in Stealth too: a hideout assault is fought in it to its end and a sneak-in until its main camp fight. A mode test here would leave those hits in the inbox.
    /// The range probe of #1680 runs here for the same reason: its queue is filled at every spawn while the gate is live, in any mode.
    /// </summary>
    public void TickHits(float now)
    {
        _effects.Tick(now);
        _reckless.Tick(now);
        _ranges.Tick();
    }

    /// <summary>Restores any active reckless flags and stats when the mission ends.</summary>
    public void Clear() => _reckless.Clear();

    /// <summary>
    /// One frame of the battle. The morale sway (#1652 slices 5 and 6) walks a capped share of the soldiers on every frame, so it runs before the two-hertz gate of the board. The board's
    /// own run does nothing until it is due.
    /// </summary>
    public void Tick(Mission mission, float now)
    {
        _sway.Tick(mission, now);
        _wheels.Tick(mission, now);
        if (now < _next || _disabled)
            return;
        _next = now + IntervalSeconds;
        try
        {
            Run(mission);
        }
        catch (Exception ex)
        {
            _disabled = true;
            _runtime.Board.Clear();
            _runtime.Logger.LogError($"[TroopRoles] the team board stands down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    /// <summary>
    /// A soldier was removed. When he was killed or struck down (a general who routs has not fallen), was his team's general and the gate is live, marks the team's leader dead for the next tick. The engine can
    /// call this off the main thread (#634), so it reads only managed fields (teams, general, characters and the profile cache) and posts to thread-safe queues.
    /// </summary>
    public void NoteRemoved(Agent? removed, Agent? killer, AgentState state)
    {
        if (state != AgentState.Killed && state != AgentState.Unconscious)
            return;
        var team = _runtime.Live ? removed?.Team : null;
        if (team != null && ReferenceEquals(team.GeneralAgent, removed))
            _runtime.Board.MarkLeaderDead(team.TeamIndex);
        if (!_runtime.EffectsLive || removed == null || killer == null || ReferenceEquals(removed, killer) || removed.Character == null)
            return;
        var killerTeam = killer.Team;
        if (team == null || killerTeam == null || ReferenceEquals(team, killerTeam))
            return;
        var traits = _runtime.ProfileOf(killer.Character).Traits;
        if (traits.Fearless && traits.Reckless != null)
            _runtime.Reckless.PostKill(killer, killer.Index, removed, traits.Reckless);
    }

    private void Run(Mission mission)
    {
        _runtime.Board.ApplyPending();
        var teams = mission.Teams;
        var count = teams.Count;
        Fit(count);
        if (count != _teamsWithSpearBrace)
        {
            _teamsWithSpearBrace = count;
            if (_runtime.Settings.AiSpearBraceEnabled && !mission.IsSiegeBattle)
                SpearBraceInstaller.Ensure(teams);
        }
        for (var i = 0; i < count; i++)
        {
            var team = teams[i];
            _index[i] = team.TeamIndex;
            _side[i] = (int)team.Side;
            _active[i] = team.ActiveAgents.Count;
            for (var j = 0; j < count; j++)
                _hostile[i * count + j] = i != j && team.IsEnemyOf(teams[j]);
        }

        ReadSides(mission);
        var margin = _runtime.Resolver.BoardMargin;
        for (var i = 0; i < count; i++)
        {
            TeamBattleMath.Strengths(i, count, _side, _active, _hostile, _reserve, out var own, out var enemy);
            var side = _side[i];
            var ownRemoved = SideValue(side);
            var enemyRemoved = SideValue(1 - side);
            _runtime.Board.Publish(_index[i], TeamBattleMath.Ratio(enemy, own), ownRemoved, enemyRemoved, TeamBattleMath.Winning(ownRemoved, enemyRemoved, margin));
        }
        _runtime.Board.EndTick();
    }

    /// <summary>The troops still to spawn and the share removed, for each of the two battle sides. A mission without the spawn logic has no reserve.</summary>
    private void ReadSides(Mission mission)
    {
        if (!_spawnLooked)
        {
            _spawnLooked = true;
            _spawn = mission.GetMissionBehavior<DefaultBattleMissionAgentSpawnLogic>();
        }
        _reserve[(int)BattleSideEnum.Defender] = _spawn?.NumberOfRemainingDefenderTroops ?? 0;
        _reserve[(int)BattleSideEnum.Attacker] = _spawn?.NumberOfRemainingAttackerTroops ?? 0;
        _removed[(int)BattleSideEnum.Defender] = mission.GetRemovedAgentRatioForSide(BattleSideEnum.Defender);
        _removed[(int)BattleSideEnum.Attacker] = mission.GetRemovedAgentRatioForSide(BattleSideEnum.Attacker);
    }

    /// <summary>The removed share of a battle side; zero for a team with no side, whose opposite is none either.</summary>
    private float SideValue(int side) => side >= 0 && side < _removed.Length ? _removed[side] : 0f;

    private void Fit(int teams)
    {
        if (teams <= _index.Length)
            return;
        _index = new int[teams];
        _side = new int[teams];
        _active = new int[teams];
        _hostile = new bool[teams * teams];
    }
}
