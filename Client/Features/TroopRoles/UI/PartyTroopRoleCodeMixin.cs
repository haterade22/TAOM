using System;
using Bannerlord.UIExtenderEx.Attributes;
using TAOM.Core.Logging;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Generic;
using TaleWorlds.Localization;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// The role code and effect marks on a row of the party screen (#1722, docs/features/troop-roles.md):
/// bound by <c>TaomPartyTroopRole.xml</c> on both sides, for troops and prisoners. Reads
/// <c>viewModel.Character</c> once as the row is built; skips heroes (player, companions, captive
/// lords), troops without a role and the switched-off option so those rows stay as today. When a row
/// has a role code, clears <c>viewModel.TypeIconData</c> to an empty <see cref="StringItemWithHintVM"/>
/// so the engine's weapon-icon widget draws nothing without editing that vanilla widget in the tuple
/// templates.
/// </summary>
[ViewModelMixin]
internal sealed class PartyTroopRoleCodeMixin : TroopRoleCardMixin<PartyCharacterVM>
{
    public PartyTroopRoleCodeMixin(PartyCharacterVM viewModel)
        : base(viewModel, ReadCharacter, nameof(PartyTroopRoleCodeMixin))
    {
        if (!HasRoleCode || viewModel == null)
            return;
        try
        {
            viewModel.TypeIconData = new StringItemWithHintVM("", TextObject.GetEmpty());
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", nameof(PartyTroopRoleCodeMixin), ex);
        }
    }

    private static BasicCharacterObject? ReadCharacter(PartyCharacterVM viewModel)
    {
        if (viewModel == null || viewModel.IsHero)
            return null;
        var character = viewModel.Character;
        return character == null || character.IsHero ? null : character;
    }
}
