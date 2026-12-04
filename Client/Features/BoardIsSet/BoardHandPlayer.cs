using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Autorun;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// Plays the player's side of a watched run by the player's own means: it chooses squads, exchanges one, begins the battle, and gives every order as the clicks a person would make, with a moment of the pointer on
/// the target first. So a run proves the way from a click to an order, and its pictures show the panel as a player sees it. The AI only says what to click.
/// </summary>
internal sealed class BoardHandPlayer
{
    private const float MusterSeconds = 4f;

    private const float PictureSeconds = 0.35f;
    private const float PopupSeconds = 1.0f;

    private readonly BoardSession _session;
    private readonly BoardSelection _selection;
    private readonly IBoardAutorunHost _host;
    private readonly IModLogger _logger;
    private readonly Action<Hex>? _pointAt;
    private readonly Func<Hex, string>? _pointerCheck;
    private readonly Func<Hex, bool>? _onScreen;
    private readonly float _betweenClicks;
    private readonly bool _withPictures;
    private readonly BoardAi _mind = new(BoardAiLevel.Captain, 77);
    private readonly Queue<BoardCommand> _plan = new();
    private float _since;
    private int _mustered;
    private int _pictures;
    private BoardCommand? _aimed;
    private string? _picture;
    private float _pictureAfter;
    private Hex _moved;
    private bool _groundShown;
    private bool _stopShown;
    private int _stopSearchedIn = -1;
    private Hex? _pointed;

    /// <param name="pointAt">Puts the real pointer on a hex, so the engine's popup opens over it.</param>
    /// <param name="pointerCheck">Says which hex the real pointer meets, against the hex it was put on, ending in pass or FAIL; logged with the picture.</param>
    /// <param name="onScreen">True for a hex that shows in the middle of the screen; the "ground" picture points only at one of those.</param>
    public BoardHandPlayer(BoardSession session, BoardSelection selection, IBoardAutorunHost host, IModLogger logger, BoardAutorunPlan plan, Action<Hex>? pointAt = null,
        Func<Hex, string>? pointerCheck = null, Func<Hex, bool>? onScreen = null)
    {
        _session = session;
        _selection = selection;
        _host = host;
        _logger = logger;
        _pointAt = pointAt;
        _pointerCheck = pointerCheck;
        _onScreen = onScreen;
        _betweenClicks = plan.ClickSeconds;
        _withPictures = plan.Pictures > 0;
    }

    /// <remarks>The pointer moves in every frame before its picture but not in the frame of the picture, so the check reads a pointer that has come to rest.</remarks>
    public void Tick(float dt)
    {
        if (dt > 0f && FiniteFloatValidator.IsFinite(dt))
            _since += dt;
        if (_picture != null && _since >= _pictureAfter)
        {
            _host.TakeScreenshot(_picture);
            if (_pointed is { } aimed && _pointerCheck?.Invoke(aimed) is { } check)
                _logger.LogInfo($"[BoardIsSet][Hand] pointer check: {check}");
            if (_selection.Forecast is { } forecast)
                _logger.LogInfo($"[BoardIsSet][Hand] {_picture}: squad {forecast.AttackerId} on {forecast.TargetId}, charged={forecast.Terms.Charged} charge stopped={forecast.ChargeStopped} own ground={forecast.OwnGround} their ground={forecast.TheirGround}");
            _picture = null;
            _pointed = null;
            return;
        }

        if (_picture != null && _pointed is { } hex)
            _pointAt?.Invoke(hex);
        if (_session.Phase == BoardPhase.Deploying)
            Muster();
        else if (_session.IsPlayersTurn && _since >= _betweenClicks && _picture == null)
            Click();
    }

    private void Muster()
    {
        if (_since < MusterSeconds || _session.Match is not { } match)
            return;

        _since = 0f;
        var first = match.On(BoardSide.West).First();
        switch (_mustered++)
        {
            case 0:
                _selection.Click(first.Hex);
                break;
            case 1:
                Picture("muster");
                break;
            case 2:
                if (_session.Roster.FirstOrDefault(s => _session.CanExchange(first.Id, s)) is { } other && _session.Exchange(first.Id, other))
                    _selection.Choose(first.Id);
                break;
            case 3:
                Picture("exchanged");
                break;
            case 4:
                _moved = FreeHex(match);
                _selection.Choose(first.Id);
                _selection.Click(_moved);
                break;
            case 5:
                var stands = _session.WhereIs(first.Id);
                var centre = _session.Geometry!.CentreOf(_moved);
                var off = stands is { } p ? Math.Sqrt(centre.DistanceSquaredTo(new GroundPoint(p.X, p.Y))) : double.NaN;
                _logger.LogInfo($"[BoardIsSet][Hand] a squad moved at the muster: rules {first.Hex}, its soldiers {off:F1} m from that hex {(off < 1.5 && first.Hex == _moved ? "ok" : "WRONG")}");
                Picture("moved");
                break;
            default:
                _selection.Drop();
                _session.Begin();
                break;
        }
    }

    private static Hex FreeHex(BoardMatch match)
    {
        for (var i = 0; i < match.Grid.Count; i++)
            if (match.Grid.HexAt(i) is var hex && BoardSetup.IsDeployHex(match.Rules, BoardSide.West, hex) && !match.Grid.IsBlocked(hex) && match.Pieces.All(p => p.Hex != hex))
                return hex;
        return match.On(BoardSide.West).First().Hex;
    }

    private void Click()
    {
        _since = 0f;
        var match = _session.Match!;
        if (_plan.Count == 0)
            foreach (var order in _mind.Next(match))
                _plan.Enqueue(order);

        var next = _plan.Peek();
        if (!_groundShown && ShowGround(match))
            return;
        if (_withPictures && !_stopShown && _aimed == null && _stopSearchedIn != match.Round && ShowStop(match))
            return;

        if (next.Kind == BoardCommandKind.EndTurn)
        {
            _plan.Clear();
            _selection.EndTurn();
            return;
        }

        if (match.Find(next.PieceId) is not { OnBoard: true } piece)
        {
            _plan.Clear();
            return;
        }

        if (_aimed is not { } aimed || aimed.PieceId != next.PieceId || aimed.Kind != next.Kind)
        {
            _aimed = next;
            _selection.Choose(piece.Id);
            if (next.Call)
                _selection.ToggleCall();
            _selection.Hover(AimOf(match, next, piece), SideOf(match, next, piece));
            if (next.Kind == BoardCommandKind.Attack || _pictures < 2)
                Picture(next.Kind.ToString().ToLowerInvariant());
            return;
        }

        _aimed = null;
        _plan.Dequeue();
        if (next.Kind == BoardCommandKind.Guard)
            _selection.Guard(next.Facing);
        else
            _selection.Click(AimOf(match, next, piece));
    }

    /// <summary>
    /// Once in a run: a squad is chosen and the pointer rests on the nearest hex with ground, the real pointer too, so a picture shows the rings of the way, the line under the board and the
    /// popup over the hex.
    /// </summary>
    private bool ShowGround(BoardMatch match)
    {
        _groundShown = true;
        var squad = match.On(BoardSide.West).FirstOrDefault(match.CanAct);
        var ground = Enumerable.Range(0, match.Grid.Count).Select(match.Grid.HexAt).Where(h => match.Grid.KindAt(h) is not (HexKind.Open or HexKind.Blocked)).ToList();
        if (squad == null || ground.Count == 0)
            return false;

        var seen = ground.OrderBy(h => h.DistanceTo(squad.Hex)).Where(h => _onScreen?.Invoke(h) ?? true).ToList();
        if (seen.Count == 0)
        {
            _logger.LogInfo($"[BoardIsSet][Hand] none of the {ground.Count} hexes with ground shows in the middle of the screen; no popup picture");
            return false;
        }

        _aimed = null;
        _selection.Choose(squad.Id);
        var nearest = seen[0];
        _selection.Hover(nearest);
        Picture("ground", PopupSeconds);
        _pointed = nearest;
        _logger.LogInfo($"[BoardIsSet][Hand] the pointer rests on {nearest} ({match.Grid.KindAt(nearest)}) for the popup");
        return true;
    }

    /// <summary>
    /// Once in a run, at the first click of a round until it finds one: a squad that charges points at an enemy it would reach by a charge, where the ground of either hex stops that
    /// charge, so a picture shows the reason "The ground stops the charge". Nothing is ordered; the next aim chooses its own squad again.
    /// </summary>
    private bool ShowStop(BoardMatch match)
    {
        _stopSearchedIn = match.Round;
        foreach (var squad in match.On(BoardSide.West).Where(p => p.Stats.ChargePercent > 0 && match.CanAct(p)).ToList())
        {
            _selection.Choose(squad.Id);
            foreach (var target in _selection.Targets.ToList())
            {
                if (match.Find(target.Key) is not { } enemy || !BoardForecast.ChargeStops(match, squad, enemy, target.Value))
                    continue;

                _selection.Hover(enemy.Hex);
                if (_selection.Forecast is not { ChargeStopped: true })
                    continue;

                _stopShown = true;
                Picture("stop");
                _logger.LogInfo($"[BoardIsSet][Hand] squad {squad.Id} points at {enemy.Id} on {match.Grid.KindAt(enemy.Hex)}, from {_selection.Origin} ({(_selection.Origin is { } from ? match.Grid.KindAt(from) : HexKind.Open)}): the ground stops its charge");
                return true;
            }
        }

        _selection.Hover(null);
        _selection.Drop();
        _logger.LogInfo($"[BoardIsSet][Hand] round {match.Round}: no squad that charges reaches an enemy where the ground stops its charge; no stop picture yet");
        return false;
    }

    private static Hex AimOf(BoardMatch match, in BoardCommand order, Piece piece) => order.Kind switch
    {
        BoardCommandKind.Move => order.Hex,
        BoardCommandKind.Attack => match.Find(order.TargetId)!.Hex,
        _ => piece.Hex,
    };

    /// <summary>An attack from beside the enemy points at the side the squad stands on, so it is struck from there.</summary>
    private static int? SideOf(BoardMatch match, in BoardCommand order, Piece piece) =>
        order.Kind == BoardCommandKind.Attack && match.Find(order.TargetId) is { } enemy && enemy.Hex.IsBeside(piece.Hex) ? enemy.Hex.DirectionTo(piece.Hex) : null;

    private void Picture(string what, float after = PictureSeconds)
    {
        if (!_withPictures || _pictures >= 24)
            return;

        _picture = $"hud_hand_{_pictures++:D2}_{what}.bmp";
        _pictureAfter = after;
    }
}
