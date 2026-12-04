using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// What a run proves about itself. The rules say how many soldiers of each squad stand; this asks the engine the same at every quiet moment, so a dice result the field did not show,
/// or a soldier the engine killed by itself, is counted. It writes one line at the end of a match, for a person and for the unattended run.
/// </summary>
internal sealed class BoardRunReport
{
    internal const string CheckId = "taom.board-is-set.match";

    private readonly IModLogger _logger;
    private readonly IOutcomeLog _outcomes;

    private float _seconds;
    private int _looks;
    private int _wrongLooks;
    private string _firstWrong = "";
    private bool _wasBusy;
    private bool _finished = true;
    private bool _look;
    private bool _armyNamed;
    private string _scene = "";

    public BoardRunReport(IModLogger logger, IOutcomeLog outcomes)
    {
        _logger = logger;
        _outcomes = outcomes;
    }

    /// <summary>The line of the last match; empty before the first has ended.</summary>
    public string LastLine { get; private set; } = "";

    public void Begin(BoardMatchSetup setup)
    {
        _seconds = 0f;
        _looks = 0;
        _wrongLooks = 0;
        _firstWrong = "";
        _wasBusy = false;
        _finished = false;
        _look = setup.Look;
        _scene = setup.Scene;
        _armyNamed = false;
    }

    public void Tick(float dt, BoardDirector director, IBoardStageAdapter stage, BoardSession session)
    {
        if (dt > 0f && session.Phase == BoardPhase.Playing)
            _seconds += dt;
        if (session.Phase == BoardPhase.Playing && session.Match is { } played)
            NameArmies(played);

        if (session.Match is { } match && _wasBusy && !session.IsBusy)
            Compare(match, stage);
        _wasBusy = session.IsBusy;
        if (session.Phase == BoardPhase.Over)
            Finish(director, stage, session);
    }

    public void Finish(BoardDirector director, IBoardStageAdapter stage, BoardSession session)
    {
        if (_finished || session.Match is not { } match)
            return;

        _finished = true;
        NameArmies(match);
        if (_look)
            CountLook(match, stage);
        var line = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "result={0} reason={1} round={2} points={3}:{4} orders={5} refused={6} seconds={7:F0} felled={8} shots={9} late={10} looks={11} wrong={12}{13}",
            match.Result?.Winner?.ToString() ?? (match.IsOver ? "draw" : "unfinished"), match.Result?.Reason.ToString() ?? "none", match.Round, match.PointsOf(BoardSide.West), match.PointsOf(BoardSide.East),
            director.Orders, director.Refused, _seconds, stage.Felled, stage.ShotsShown, director.LateSquads, _looks, _wrongLooks, _firstWrong.Length == 0 ? "" : " first=" + _firstWrong);
        LastLine = line;
        _logger.LogInfo("[BoardIsSet][Match] " + line);
        if (!match.IsOver)
            return;

        if (_wrongLooks == 0 && director.Refused == 0)
            _outcomes.Pass(CheckId, "", line);
        else
            _outcomes.Fail(CheckId, "", line);
    }

    /// <summary>The squads as they fight: after the muster, which may exchange one, so at the first tick of play, or at the end of a match that never played.</summary>
    private void NameArmies(BoardMatch match)
    {
        if (_armyNamed)
            return;

        _armyNamed = true;
        foreach (var piece in match.Pieces)
            _logger.LogInfo($"[BoardIsSet][Army] {piece.Side} #{piece.Id} {piece.Stats.TroopId} role={piece.Stats.RoleId} tier={piece.Stats.Tier} cost={piece.Stats.Cost} figures={piece.Stats.Figures} "
                + $"hp={piece.Stats.HpPerFigure} atk={piece.Stats.Attack} def={piece.Stats.Defence} arm={piece.Stats.Armour} move={piece.Stats.Move} melee={piece.Stats.Melee.Family}:{piece.Stats.Melee.Damage} "
                + $"missile={(piece.Stats.Missile == null ? "-" : piece.Stats.Missile.Family + ":" + piece.Stats.Missile.Damage + "@" + piece.Stats.Missile.Range)}");
    }

    /// <summary>
    /// A look has no quiet moment after an order, so it counts once, at its end: the engine ends each behaviour's mission before it removes the agents
    /// (<c>Mission.EndMissionInternal</c>), and the soldiers have stood since the start.
    /// </summary>
    private void CountLook(BoardMatch match, IBoardStageAdapter stage)
    {
        var wrong = Compare(match, stage);
        _logger.LogInfo($"[BoardIsSet][Look] {_scene}: {match.Pieces.Count} squads counted, {(wrong.Count == 0 ? "the field shows the soldiers of the rules" : "WRONG " + string.Join(";", wrong))}");
    }

    private List<string> Compare(BoardMatch match, IBoardStageAdapter stage)
    {
        _looks++;
        var wrong = new List<string>();
        foreach (var piece in match.Pieces.Where(p => !stage.IsLeaving(p.Id)))
        {
            var standing = stage.StandingOf(piece.Id);
            var right = piece.OnBoard ? piece.LivingFigures : 0;
            if (standing != right)
                wrong.Add($"#{piece.Id}:rules={right},field={standing}");
        }

        if (wrong.Count == 0)
            return wrong;

        _wrongLooks++;
        if (_firstWrong.Length == 0)
            _firstWrong = "round" + match.Round + ";" + string.Join(";", wrong);
        return wrong;
    }
}
