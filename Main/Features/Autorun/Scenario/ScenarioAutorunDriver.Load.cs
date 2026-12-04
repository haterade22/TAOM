namespace TAOM.Features.Autorun.Scenario;

/// <summary>The campaign-load kind (#1075): loads an existing save from the main menu, fails fast on a load error or dialog, and catches a non-wait menu.</summary>
internal sealed partial class ScenarioAutorunDriver
{
    private bool _loadLeftMenu;
    private double _elapsedStart = double.NaN, _elapsedEnd = double.NaN;
    private int _realDaysRun;
    private double _menuDays = double.NaN;
    private double _menuStuckHeld;

    private void StartLoad()
    {
        _logger.LogInfo(Prefix + "loading save='" + _plan.SaveName + "'");
        var started = _host.LoadCampaign(_plan.SaveName, out var detail);
        _skipNextDt = true;
        if (!started)
        {
            var inquiry = CloseLoadInquiry();
            var why = string.IsNullOrWhiteSpace(detail) ? "load failed" : OneLine(detail);
            if (!string.IsNullOrEmpty(inquiry))
                why = why + " (dialog: " + OneLine(inquiry!) + ")";
            _logger.LogWarning(Prefix + "load_failed: " + why);
            Finish("load_failed: " + why);
            return;
        }

        _logger.LogInfo(Prefix + "loaded " + OneLine(detail));
        _loadLeftMenu = false;
        Enter(Phase.Loading);
    }

    private void Loading()
    {
        var screen = _host.Screen;
        if (ScenarioRules.OnMap(screen))
        {
            Enter(Phase.WaitMap);
            return;
        }

        var inquiry = CloseLoadInquiry();
        if (inquiry != null)
        {
            var title = OneLine(inquiry).Trim();
            _logger.LogWarning(Prefix + "load_inquiry: " + (title.Length == 0 ? "(no title)" : title));
            Finish(title.Length == 0 ? "load_inquiry" : "load_inquiry: " + title);
            return;
        }

        if (screen != AutorunScreen.MainMenu)
            _loadLeftMenu = true;
        else if (_loadLeftMenu)
        {
            _logger.LogWarning(Prefix + "load_failed: returned to the main menu before the map opened");
            Finish("load_failed: returned to main menu");
            return;
        }

        if (!ScenarioRules.Waiting(_wall - _phaseStart, ScenarioRules.LoadWaitSeconds))
        {
            _logger.LogWarning(Prefix + "load_timeout: the map did not open in " + ScenarioPlan.Num(ScenarioRules.LoadWaitSeconds) + " s screen=" + screen);
            Finish("load_timeout");
        }
    }

    private string? CloseLoadInquiry()
    {
        var title = _host.HideInquiry();
        if (title != null)
            _inquiries++;
        return title;
    }

    private void StartLoadClock(double elapsedDays)
    {
        _elapsedStart = _elapsedEnd = elapsedDays;
        _realDaysRun = 0;
        ResetLoadMenuClock(elapsedDays);
    }

    private void RecordLoadDay(double elapsedDays, int wholeDay)
    {
        _elapsedEnd = elapsedDays;
        _lastDay = wholeDay;
        var ran = ScenarioRules.RealDaysRun(_elapsedStart, _elapsedEnd);
        if (ran > _realDaysRun)
        {
            _realDaysRun = ran;
            _dayChanged = _wall;
        }
    }

    private void ResetLoadMenuClock(double elapsedDays)
    {
        _menuDays = elapsedDays;
        _menuStuckHeld = 0.0;
    }

    private bool CheckLoadedMenuStuck(double elapsedDays)
    {
        if (_plan.Kind != ScenarioPlan.KindCampaignLoad || _host.Screen != AutorunScreen.MapMenu)
        {
            ResetLoadMenuClock(elapsedDays);
            return false;
        }

        if (ScenarioRules.ClockAdvanced(elapsedDays, _menuDays))
        {
            ResetLoadMenuClock(elapsedDays);
            return false;
        }

        if (double.IsNaN(_menuDays) && ScenarioRules.WholeDay(elapsedDays) != ScenarioRules.UnknownDay)
            _menuDays = elapsedDays;

        _menuStuckHeld += _dt;
        if (ScenarioRules.Waiting(_menuStuckHeld, ScenarioRules.LoadMenuLimit(_plan.StallSeconds)))
            return false;

        var menu = _host.OpenMenuId;
        var reason = string.IsNullOrWhiteSpace(menu) ? "menu_stuck" : "menu_stuck: " + OneLine(menu!);
        _logger.LogWarning(Prefix + "menu_stuck: cannot leave game menu open_menu=" + (menu ?? "none") + " day=" + _lastDay);
        Finish(reason);
        return true;
    }
}
