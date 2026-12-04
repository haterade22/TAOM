using System.Reflection;
using Bannerlord.UIExtenderEx.Attributes;
using HarmonyLib;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Items;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// The role code on a card of the encyclopedia troop tree (#1671 B6, docs/features/troop-roles.md):
/// "MI", "SI", "AR" at the top left of the card in place of the engine's type icon, in the colour of
/// the tier the kingdom gives the role, and a second code "A" for a marked assassin. Bound by two
/// widgets and a wrapper around the type icon, copied into both card templates that bind this VM as
/// <c>{Unit}</c>: the clone of <c>EncyclopediaUnitTreeNodeItem.xml</c> and the inline card of
/// <c>TAOMEncyclopediaUnitPage.xml</c>, the page the game loads for a troop.
/// The unit VM keeps its troop only in the private <c>_character</c> field (pinned in
/// <c>ReflectionSiteBindingTests</c>), read once at construction. The shared properties, widths,
/// effect marks (#1722) and lazy hover live on <see cref="TroopRoleCardMixin{TViewModel}"/>. With
/// the switch off, or for a troop with no role, no code shows and the engine's type icon stays. A
/// throw hides the codes and leaves the type icon.
/// </summary>
[ViewModelMixin]
internal sealed class EncyclopediaUnitRoleCodeMixin : TroopRoleCardMixin<EncyclopediaUnitVM>
{
    public EncyclopediaUnitRoleCodeMixin(EncyclopediaUnitVM viewModel)
        : base(viewModel, ReadCharacter, nameof(EncyclopediaUnitRoleCodeMixin))
    {
    }

    private static BasicCharacterObject? ReadCharacter(EncyclopediaUnitVM viewModel) =>
        viewModel == null ? null : CharacterField?.GetValue(viewModel) as BasicCharacterObject;

    /// <summary>The private character field of <see cref="EncyclopediaUnitVM"/>, pinned at line 35 in <c>ReflectionSiteBindingTests</c>.</summary>
    private static readonly FieldInfo CharacterField =
        AccessTools.Field(typeof(EncyclopediaUnitVM), "_character");
}
