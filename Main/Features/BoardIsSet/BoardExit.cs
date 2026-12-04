using TAOM.Adapters;
using TAOM.Core.Logging;
using System;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// The way back to the main menu that needs nobody: a while after the result, and soon after a start that failed, which then tells the player. It acts once. A player who
/// looks at the result can leave sooner with the button, and the engine's own call is safe to repeat.
/// </summary>
internal sealed class BoardExit
{
    internal const float AfterResultSeconds = 60f;
    internal const float AfterFailureSeconds = 3f;
    internal const string StartFailed = "{=TAOM_BIS_StartFailed}The Board Is Set could not start. The log has the reason.";

    private readonly IBoardMenuAdapter _menu;
    private readonly IModLogger _logger;
    private float _seconds;
    private bool _done;

    public BoardExit(IBoardMenuAdapter menu, IModLogger logger)
    {
        _menu = menu;
        _logger = logger;
    }

    public void Tick(float dt, bool failed, bool over)
    {
        if (_done || !(failed || over) || !(dt > 0f))
            return;

        _seconds += dt;
        if (_seconds < (failed ? AfterFailureSeconds : AfterResultSeconds))
            return;

        _done = true;
        try
        {
            _menu.EndGame();
            if (failed)
                _menu.Notify(StartFailed);
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[BoardIsSet] returning to the main menu failed: {ex.Message}");
        }
    }
}
