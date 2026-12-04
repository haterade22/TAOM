using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// The questions at the main menu: your kingdom, the enemy's, how hard, and the field when there is more than one. Then the client's game manager loads the match. Cancelling a
/// question starts nothing. Nothing here throws, because it runs inside a menu click.
/// </summary>
internal sealed class BoardSetupPrompt
{
    private const string NoClient = "{=TAOM_BIS_NoClient}The Board Is Set needs the game client and cannot start here.";

    private readonly BoardCatalog _catalog;
    private readonly IBoardMenuAdapter _menu;
    private readonly IBoardGameManagerFactory _factory;
    private readonly IModLogger _logger;

    public BoardSetupPrompt(BoardCatalog catalog, IBoardMenuAdapter menu, IBoardGameManagerFactory factory, IModLogger logger)
    {
        _catalog = catalog;
        _menu = menu;
        _factory = factory;
        _logger = logger;
    }

    public void Begin() => Guarded(() =>
        _menu.Choose("{=TAOM_BIS_Ask_Own_Title}Choose Your Kingdom", "{=TAOM_BIS_Ask_Own_Desc}Your squads are soldiers of this kingdom, with the roles they have in battle.", _catalog.Kingdoms,
            west => Guarded(() => _menu.Choose("{=TAOM_BIS_Ask_Enemy_Title}Choose Your Enemy", "{=TAOM_BIS_Ask_Enemy_Desc}The computer commands this kingdom against you.", _catalog.Kingdoms,
                east => Guarded(() => AskLevel(west, east))))));

    /// <summary>Starts a match. False, with the player told why, when this process cannot load one.</summary>
    public bool Start(BoardMatchSetup setup)
    {
        try
        {
            _logger.LogInfo($"[BoardIsSet] starting {setup}");
            if (_factory.Start(setup))
                return true;

            _menu.Notify(NoClient);
            return false;
        }
        catch (Exception ex)
        {
            Fault(ex);
            return false;
        }
    }

    private void AskLevel(string west, string east) =>
        _menu.Choose("{=TAOM_BIS_Ask_Level_Title}Choose the Difficulty", "{=TAOM_BIS_Ask_Level_Desc}A captain weighs what can strike back at him. A squire does not.",
            new[]
            {
                new BoardChoice(nameof(BoardAiLevel.Squire), "{=TAOM_BIS_Level_Squire}Squire"),
                new BoardChoice(nameof(BoardAiLevel.Captain), "{=TAOM_BIS_Level_Captain}Captain"),
            },
            level => Guarded(() => AskMap(west, east, level == nameof(BoardAiLevel.Squire) ? BoardAiLevel.Squire : BoardAiLevel.Captain)));

    private void AskMap(string west, string east, BoardAiLevel level)
    {
        void Go(string scene) => Guarded(() => Start(new BoardMatchSetup(scene, west, east, level, (uint)Environment.TickCount)));

        if (_catalog.Maps.Count == 1)
            Go(_catalog.Maps[0].Scene);
        else
            _menu.Choose("{=TAOM_BIS_Ask_Map_Title}Choose the Battlefield", "{=TAOM_BIS_Ask_Map_Desc}The board is laid on level ground of this field.",
                _catalog.Maps.Select(m => new BoardChoice(m.Scene, m.Name)).ToList(), Go);
    }

    private void Guarded(Action step)
    {
        try
        {
            step();
        }
        catch (Exception ex)
        {
            Fault(ex);
        }
    }

    private void Fault(Exception ex)
    {
        _logger.LogError($"[BoardIsSet] the start flow failed: {ex}");
        try
        {
            _menu.Notify(BoardExit.StartFailed);
        }
        catch (Exception)
        {
            // swallow-ok: the notice is the last resort; a menu that cannot show it has nothing left to tell.
        }
    }
}
