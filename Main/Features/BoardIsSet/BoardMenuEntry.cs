using TAOM.Adapters;
using TAOM.Features.CoopInterop;

namespace TAOM.Features.BoardIsSet;

/// <summary>Puts "The Board Is Set" on the main menu. Safe to repeat: the option's id is the guard, because the engine's first-screen hook can run more than once.</summary>
internal sealed class BoardMenuEntry
{
    internal const string OptionId = "TaomBoardIsSet";

    private const int OrderIndex = 102;

    private readonly IBoardMenuAdapter _menu;
    private readonly BoardCatalog _catalog;
    private readonly BoardSetupPrompt _prompt;
    private readonly IDedicatedServerProvider _dedicated;

    public BoardMenuEntry(IBoardMenuAdapter menu, BoardCatalog catalog, BoardSetupPrompt prompt, IDedicatedServerProvider dedicated)
    {
        _menu = menu;
        _catalog = catalog;
        _prompt = prompt;
        _dedicated = dedicated;
    }

    public void Install()
    {
        if (!_menu.HasOption(OptionId))
            _menu.AddOption(OptionId, "{=TAOM_BIS_MenuOption}The Board Is Set",
                "{=TAOM_BIS_MenuHint}A battle in turns on a small board. Choose a kingdom, move your squads and let the dice decide each blow.", OrderIndex,
                () => _dedicated.IsDedicatedServer || !_catalog.HasContent, _prompt.Begin);
    }
}
