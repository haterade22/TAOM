using System;
using System.Collections.Generic;
using TAOM.Features.BoardIsSet;

namespace TAOM.Adapters;

/// <summary>What The Board Is Set asks of the engine's main menu. Every text arrives as raw <c>{=KEY}English</c> and is resolved when it is shown.</summary>
internal interface IBoardMenuAdapter
{
    bool HasOption(string id);

    void AddOption(string id, string label, string hint, int orderIndex, Func<bool> isHidden, Action onChosen);

    /// <summary>A question with one answer; nothing happens when the player cancels.</summary>
    void Choose(string title, string description, IReadOnlyList<BoardChoice> choices, Action<string> onPicked);

    void Notify(string message);

    /// <summary>Ends the running game and shows the main menu. Safe to repeat.</summary>
    void EndGame();
}
