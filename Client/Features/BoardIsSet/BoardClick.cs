using System;
using TAOM.Core.Logging;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The work of a click on the board's panel. Gauntlet's command dispatch rethrows a fault, so a command that does more than set a property runs here: the fault costs that
/// click, the log has it, and the match goes on (docs/reviews/lessons/localization-ui.md, "A Gauntlet command handler is an entry point").
/// </summary>
internal static class BoardClick
{
    internal static void Safely(IModLogger? logger, string what, Action act)
    {
        try
        {
            act();
        }
        catch (Exception ex)
        {
            logger?.LogError($"[BoardIsSet] {what} failed: {ex}");
        }
    }
}
