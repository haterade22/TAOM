using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Autorun;

/// <summary>
/// Plays one match with nobody at the keyboard: it starts it from the main menu with the computer on both sides, saves pictures in the moment the blows land, writes what came of it and
/// closes the game. Ticked with wall seconds from the client's application tick.
/// </summary>
internal sealed class BoardAutorunDriver
{
    internal const string DoneFile = "board_autorun_done.txt";
    internal const string StatusFile = "board_autorun_status.txt";
    internal const string EventsFile = "board_events.txt";
    private const double SettleSeconds = 4;
    private const double StatusSeconds = 5;
    private const double StartWaitSeconds = 600;
    private const double LookSeconds = 4;
    private const float AgainSeconds = 25f;
    private const double ExitWaitSeconds = 60;

    private static readonly double[] MeleeMoments = { 0.5, 0.75, 1.1 };
    private static readonly double[] MissileMoments = { 0.95, 1.35 };

    private readonly BoardAutorunPlan _plan;
    private readonly IBoardAutorunHost _host;
    private readonly BoardSession _session;
    private readonly BoardCatalog _catalog;
    private readonly BoardRunReport _report;
    private readonly IModLogger _logger;
    private readonly List<(double At, string Name)> _moments = new();
    private readonly StringBuilder _events = new();

    private Phase _phase;
    private double _wall;
    private double _since;
    private double _status;
    private int _seen;
    private int _pictures;
    private int _step;
    private bool _endTaken, _left, _menuLeft;
    private string _match = "";
    private string _reason = "";

    public BoardAutorunDriver(BoardAutorunPlan plan, IBoardAutorunHost host, BoardSession session, BoardCatalog catalog, BoardRunReport report, IModLogger logger)
    {
        _plan = plan;
        _host = host;
        _session = session;
        _catalog = catalog;
        _report = report;
        _logger = logger;
        _phase = plan.Armed ? Phase.Menu : Phase.Off;
    }

    private enum Phase
    {
        Off,
        Menu,
        Loading,
        Live,

        /// <summary>The armies stand and nobody has begun: a look at the field.</summary>
        Field,
        Looking,
        Between,
        Leaving,
    }

    public void Tick(float dt)
    {
        if (_phase == Phase.Off || !(dt > 0f))
            return;

        _wall += dt;
        _since += dt;
        TakeDuePictures();
        if (_wall - _status >= StatusSeconds)
        {
            _status = _wall;
            _host.WriteFile(EventsFile, _events.ToString());
            _host.WriteFile(StatusFile, $"phase={_phase} wall={_wall:F0} round={_session.Match?.Round ?? 0} shown={_session.ShownCount}\n");
        }

        switch (_phase)
        {
            case Phase.Menu:
                WaitAtMenu();
                break;
            case Phase.Loading:
                if (_session.IsActive)
                    Go(_step < _plan.Looks.Count ? Phase.Field : Phase.Live);
                else if ((_menuLeft && _host.AtMainMenu) || _since > StartWaitSeconds)
                    Leave("no-start");
                else
                    _menuLeft |= !_host.AtMainMenu;
                break;
            case Phase.Live:
                Watch();
                break;
            case Phase.Field:
                LookAtField();
                break;
            case Phase.Looking:
                if (!_endTaken && _plan.Pictures > 0 && _since > LookSeconds / 2)
                {
                    _endTaken = true;
                    _host.TakeScreenshot("hud_end.bmp");
                }

                if (_since <= LookSeconds)
                    break;
                if (_plan.Again)
                {
                    _host.PlayAgain();
                    Go(Phase.Between);
                }
                else
                {
                    Leave("final");
                }

                break;
            case Phase.Between:
                if (!_session.IsActive)
                    _left = true;
                if (_left && _session.IsActive && _since > AgainSeconds)
                {
                    _host.TakeScreenshot("hud_again.bmp");
                    Leave("final");
                }
                else if (_since > StartWaitSeconds)
                {
                    Leave("no-second-battle");
                }

                break;
            default:
                if (_host.AtMainMenu && ++_step < _plan.Steps)
                {
                    Go(Phase.Menu);
                }
                else if (_host.AtMainMenu)
                {
                    Finish();
                }
                else if (_since > ExitWaitSeconds)
                {
                    if (_step + 1 < _plan.Steps)
                        Keep("no-menu");
                    Finish();
                }

                break;
        }
    }

    private void WaitAtMenu()
    {
        if (_wall > _plan.WallLimitSeconds)
        {
            Keep("wall-limit");
            Finish();
            return;
        }

        if (!_host.AtMainMenu)
        {
            _since = 0;
            return;
        }

        _host.HideAnyInquiry();
        if (_since < SettleSeconds)
            return;

        var setup = _plan.Setup(_catalog.Maps.Count > 0 ? _catalog.Maps[0].Scene : "", _step);
        _logger.LogInfo($"[BoardIsSet][Autorun] {setup}");
        if (_host.Start(setup))
        {
            _menuLeft = false;
            Go(Phase.Loading);
        }
        else
            Leave("start-refused");
    }

    private void Watch()
    {
        if (!_session.IsActive)
        {
            Leave("match-vanished");
            return;
        }

        for (var i = _session.Unread(ref _seen); i < _session.Shown.Count; i++)
        {
            var shown = _session.Shown[i];
            if (_session.Match is { } match && BoardEventLine.Of(match, shown) is { } line)
                Note(line);
            if (shown is StrikeRolled strike)
                foreach (var moment in strike.Missile ? MissileMoments : MeleeMoments)
                    _moments.Add((_wall + moment, $"{(strike.Missile ? "shot" : "melee")}_{strike.AttackerId}_{strike.TargetId}_{moment * 100:F0}"));
        }

        if (_session.Phase == BoardPhase.Over)
        {
            _match = _report.LastLine;
            Go(Phase.Looking);
        }
        else if (_wall > _plan.WallLimitSeconds)
        {
            Leave("wall-limit");
        }
    }

    private void LookAtField()
    {
        if (!_session.IsActive)
        {
            Leave("look-vanished");
            return;
        }

        if (_since < LookSeconds)
            return;

        _host.TakeScreenshot($"hud_look_{_step:D2}_{_plan.Looks[_step]}.bmp");
        Leave("final");
    }

    private void TakeDuePictures()
    {
        for (var i = 0; i < _moments.Count; i++)
        {
            if (_moments[i].At > _wall)
                continue;

            if (_pictures < _plan.Pictures)
                _host.TakeScreenshot($"hud_{++_pictures:D3}_{_moments[i].Name}.bmp");
            _moments.RemoveAt(i--);
        }
    }

    /// <summary>Back to the menu for the next start. The first reason that is not <c>final</c> stays, so a later look or the match never hides a failed start.</summary>
    private void Leave(string reason)
    {
        Keep(reason);
        _host.ReturnToMainMenu();
        Go(Phase.Leaving);
    }

    private void Keep(string reason)
    {
        if (_reason.Length == 0 || _reason == "final")
            _reason = reason;
    }

    private void Note(string line) => _events.Append(DateTime.Now.ToString("HH:mm:ss.f", CultureInfo.InvariantCulture)).Append("  ").Append(line).Append('\n');

    private void Finish()
    {
        _phase = Phase.Off;
        _host.WriteFile(EventsFile, _events.ToString());
        _host.WriteFile(DoneFile, $"reason={_reason}\npictures={_pictures}\nwall={_wall:F0}\nmatch={(_match.Length > 0 ? _match : _report.LastLine)}\n");
        _host.Quit();
    }

    private void Go(Phase phase)
    {
        Note("PHASE " + phase);
        _phase = phase;
        _since = 0;
    }
}
