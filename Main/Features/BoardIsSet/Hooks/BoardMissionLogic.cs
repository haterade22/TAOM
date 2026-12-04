using System;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Features.BoardIsSet.Hooks;

/// <summary>
/// The engine's end of a board match: it lays the board and spawns the squads on the first mission tick (an agent spawned in <c>AfterStart</c> restarts the load,
/// docs/reviews/rca-fords-of-war-2026-10-31.md), ticks the director and the stage, and ends the mission after the result. Every override sits in a try, because a throw out of a
/// mission tick hangs the game (#699).
/// </summary>
public sealed class BoardMissionLogic : MissionLogic
{
    private readonly BoardMatchSetup _setup;
    private readonly BoardMap _map;
    private readonly BoardRosterService _rosters;
    private readonly BoardSession _session;
    private readonly BoardRunReport _report;
    private readonly IModLogger _logger;
    private readonly BoardExit _exit;

    private BoardDirector? _director;
    private BoardStageAdapter? _stage;
    private bool _startDue;
    private bool _failed;
    private int _faults;

    internal BoardMissionLogic(BoardMatchSetup setup, BoardMap map, BoardRosterService rosters, BoardSession session, BoardRunReport report, IBoardMenuAdapter menu, IModLogger logger)
    {
        _setup = setup;
        _map = map;
        _rosters = rosters;
        _session = session;
        _report = report;
        _logger = logger;
        _exit = new BoardExit(menu, logger);
    }

    public override void AfterStart()
    {
        base.AfterStart();
        _startDue = true;
    }

    public override void OnMissionTick(float dt)
    {
        if (_startDue)
        {
            _startDue = false;
            Guarded("the start", Start, fatal: true);
        }

        try
        {
            _stage?.Tick(dt);
            _director?.Tick(dt);
            if (_director != null && _stage != null)
                _report.Tick(dt, _director, _stage, _session);
        }
        catch (Exception ex)
        {
            Fault("a tick", ex);
        }

        _exit.Tick(dt, _failed, _session.Phase == BoardPhase.Over);
    }

    public override bool MissionEnded(ref MissionResult missionResult) => false;

    protected override void OnEndMission()
    {
        base.OnEndMission();
        Guarded("the end", () =>
        {
            if (_director != null && _stage != null)
                _report.Finish(_director, _stage, _session);
            _stage?.Clear();
            _director = null;
            _stage = null;
            _session.Close();
        });
    }

    private void Start()
    {
        // Neutral sides: no soldier looks for a target, and Mission.CancelsDamageAndBlocksAttackBecauseOfNonEnemyCase stops any blow the engine finds by itself.
        Mission.PlayerTeam.SetIsEnemyOf(Mission.PlayerEnemyTeam, false);
        Mission.PlayerEnemyTeam.SetIsEnemyOf(Mission.PlayerTeam, false);

        if (BoardOpening.Open(_setup, _map, new BoardGroundAdapter(Mission), _rosters, _logger) is not { } opening)
        {
            _failed = true;
            return;
        }

        var (match, place) = opening;
        var stage = new BoardStageAdapter(Mission, place.Geometry, _logger);
        var spawned = match.Pieces.Count(stage.Spawn);
        _logger.LogInfo($"[BoardIsSet] board at {place.Geometry.Centre} axis {place.Geometry.Axis:F2}, {place.BadHexes} hexes blocked, roughness {place.Roughness:F2} m; "
            + $"{spawned} of {match.Pieces.Count} squads on the field, {match.FirstSide} begins");

        _stage = stage;
        _director = new BoardDirector(_setup, match, place.Geometry, stage, _session);
        _report.Begin(_setup);
        _director.Open(id => stage.MiddleOf(id) is { } p ? (p.x, p.y, p.z) : null);
        if (!_setup.WestAi)
            _director.OpenMuster(_rosters.SquadsOf(_setup.WestCulture), new ArmyDraft(MusterRules.Default, BoardRules.Default.SquadsPerSide));
    }

    private void Guarded(string what, Action act, bool fatal = false)
    {
        try
        {
            act();
        }
        catch (Exception ex)
        {
            _failed |= fatal;
            Fault(what, ex);
        }
    }

    private void Fault(string what, Exception ex)
    {
        if (++_faults <= 5)
            _logger.LogError($"[BoardIsSet] {what} failed ({ex.GetType().Name}: {ex.Message})\n{ex.StackTrace}");
    }
}
