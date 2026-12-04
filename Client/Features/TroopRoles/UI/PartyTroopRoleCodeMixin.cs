using Bannerlord.UIExtenderEx.Attributes;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// The role code and effect marks on a row of the party screen (#1722, docs/features/troop-roles.md): bound by <c>TaomPartyTroopRole.xml</c> on both sides, for troops and prisoners. Reads
/// <c>viewModel.Character</c> once as the row is built; skips heroes (player, companions, captive lords), troops without a role and the switched-off option so those rows stay as today. A
/// row with a role code loses the engine's weapon icon: the tuple templates draw it themselves, so its data is emptied.
/// </summary>
[ViewModelMixin]
internal sealed class PartyTroopRoleCodeMixin : TroopRoleCardMixin<PartyCharacterVM>
{
    public PartyTroopRoleCodeMixin(PartyCharacterVM viewModel)
        : base(viewModel, ReadCharacter, nameof(PartyTroopRoleCodeMixin), row => row.TypeIconData = NoIcon())
    {
    }

    private static BasicCharacterObject? ReadCharacter(PartyCharacterVM viewModel)
    {
        if (viewModel == null || viewModel.IsHero)
            return null;
        var character = viewModel.Character;
        return character == null || character.IsHero ? null : character;
    }
}
