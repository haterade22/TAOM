using System;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.CustomBattle;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Hooks;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// Loads a board match: a campaign-free Custom Battle game from the main menu and then the mission on top of its screen, as <c>FordsOfWarGameManager</c> does. The way back is
/// <c>EndGame</c>; without it the end of the mission would show the Custom Battle screen underneath.
/// </summary>
public sealed class BoardGameManager : CustomGameManager
{
    private readonly BoardMatchSetup _setup;
    private readonly BoardMissionLauncher _launcher;
    private readonly IBoardMenuAdapter _menu;
    private readonly IModLogger _logger;

    internal BoardGameManager(BoardMatchSetup setup, BoardMissionLauncher launcher, IBoardMenuAdapter menu, IModLogger logger)
    {
        _setup = setup;
        _launcher = launcher;
        _menu = menu;
        _logger = logger;
    }

    public override void OnLoadFinished()
    {
        base.OnLoadFinished();
        if (_launcher.Launch(_setup))
            return;

        ReturnToMainMenu(_logger);
        _menu.Notify(BoardExit.StartFailed);
    }

    /// <summary>The initial menu is the active state while no game exists; during the load and the match <c>Game.Current</c> is set.</summary>
    internal static bool IsAtMainMenu => TaleWorlds.Core.GameStateManager.Current?.ActiveState is InitialState && TaleWorlds.Core.Game.Current == null;

    /// <summary>Leaves a finished match for another one with the same kingdoms.</summary>
    internal static void PlayAgain()
    {
        if (IoC.Resolve<BoardSession>() is not { Setup: { } setup, Match: { } match })
            return;

        IoC.Resolve<BoardAgain>().Ask(setup, match);
        ReturnToMainMenu(IoC.Resolve<IModLogger>());
    }

    /// <summary>Ends the running board game and shows the main menu. Does nothing in any other game, and never throws.</summary>
    internal static void ReturnToMainMenu(IModLogger? logger)
    {
        try
        {
            if (Current is BoardGameManager)
                EndGame();
        }
        catch (Exception ex)
        {
            logger?.LogWarning($"[BoardIsSet] returning to the main menu failed: {ex.Message}");
        }
    }
}

/// <summary>Starts a game under the board's own manager (ADR-013). Registered in <c>TaomClientComposition</c>.</summary>
internal sealed class BoardGameManagerFactory : IBoardGameManagerFactory
{
    private readonly BoardMissionLauncher _launcher;
    private readonly IBoardMenuAdapter _menu;
    private readonly IModLogger _logger;

    public BoardGameManagerFactory(BoardMissionLauncher launcher, IBoardMenuAdapter menu, IModLogger logger)
    {
        _launcher = launcher;
        _menu = menu;
        _logger = logger;
    }

    public bool Start(BoardMatchSetup setup)
    {
        MBGameManager.StartNewGame(new BoardGameManager(setup, _launcher, _menu, _logger));
        return true;
    }
}
