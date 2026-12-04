using System;
using System.Linq;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet;

/// <summary>
/// Another battle right after one: the same two kingdoms and the player's own army, on new ground against a new army. A match can only be started from the main menu, so the wish waits here until the game is back there.
/// </summary>
internal sealed class BoardAgain
{
    internal const float MenuSeconds = 0.5f;

    private readonly BoardSetupPrompt _prompt;
    private readonly IModLogger _logger;
    private BoardMatchSetup? _next;
    private float _atMenu;

    public BoardAgain(BoardSetupPrompt prompt, IModLogger logger)
    {
        _prompt = prompt;
        _logger = logger;
    }

    public bool IsWanted => _next != null;

    public void Ask(BoardMatchSetup last, BoardMatch played)
    {
        _atMenu = 0f;
        _next = last with { Seed = last.Seed * 1664525u + 1013904223u, WestTroops = string.Join(",", played.Pieces.Where(p => p.Side == BoardSide.West).Select(p => p.Stats.TroopId)), EastTroops = "" };
    }

    /// <summary>Call every frame of the application. It asks for the menu only while a battle is wanted.</summary>
    public void Tick(float dt, Func<bool> isAtMainMenu)
    {
        if (_next is not { } setup)
            return;

        if (!(dt > 0f) || !FiniteFloatValidator.IsFinite(dt))
            return;

        _atMenu = isAtMainMenu() ? _atMenu + dt : 0f;
        if (!(_atMenu >= MenuSeconds))
            return;

        _next = null;
        _logger.LogInfo("[BoardIsSet] another battle with the same kingdoms");
        _prompt.Start(setup);
    }
}
