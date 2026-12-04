using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TAOM.Features.BoardIsSet;

namespace TAOM.Adapters;

/// <summary>The engine half of <see cref="IBoardMenuAdapter"/>: initial-state options, the multi-selection popup and <c>MBGameManager</c>.</summary>
internal sealed class BoardMenuAdapter : IBoardMenuAdapter
{
    // The engine's own "Ok" row (Native global_strings.xml str_ok), already translated.
    private const string OkText = "{=oHaWR73d}Ok";
    private const string ChooseText = "{=TAOM_BIS_Choose}Choose";
    private const string CancelText = "{=TAOM_BIS_Cancel}Cancel";
    private const string NoticeTitle = "{=TAOM_BIS_MenuOption}The Board Is Set";

    public bool HasOption(string id) => Module.CurrentModule?.GetInitialStateOptionWithId(id) != null;

    public void AddOption(string id, string label, string hint, int orderIndex, Func<bool> isHidden, Action onChosen) =>
        Module.CurrentModule.AddInitialStateOption(new InitialStateOption(id, new TextObject(label), orderIndex, onChosen, () => (false, new TextObject("")), new TextObject(hint), isHidden));

    public void Choose(string title, string description, IReadOnlyList<BoardChoice> choices, Action<string> onPicked) =>
        MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
            titleText: new TextObject(title).ToString(),
            descriptionText: new TextObject(description).ToString(),
            inquiryElements: choices.Select(c => new InquiryElement(c.Id, new TextObject(c.Label).ToString(), null)).ToList(),
            isExitShown: true,
            minSelectableOptionCount: 1,
            maxSelectableOptionCount: 1,
            affirmativeText: new TextObject(ChooseText).ToString(),
            negativeText: new TextObject(CancelText).ToString(),
            affirmativeAction: chosen =>
            {
                if (chosen is { Count: > 0 } && chosen[0].Identifier is string id)
                    onPicked(id);
            },
            negativeAction: _ => { }));

    public void Notify(string message) =>
        InformationManager.ShowInquiry(new InquiryData(new TextObject(NoticeTitle).ToString(), new TextObject(message).ToString(), true, false, new TextObject(OkText).ToString(), string.Empty, null, null));

    public void EndGame() => MBGameManager.EndGame();
}
