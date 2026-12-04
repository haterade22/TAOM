using Bannerlord.UIExtenderEx.Attributes;
using TAOM.Client.Features.CustomBattles.Muster;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Recruitment;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.TroopSelection;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>The role code and effect marks on a volunteer of the recruitment screen and on his card in the cart (#1722). An empty place has no character and shows nothing. The engine's view model has no OnFinalize of its own, as the troop choice's: one more UIExtenderEx hook on the base method for each, accepted as for the battle marks (docs/reviews/lessons/harmony-il.md).</summary>
[ViewModelMixin]
internal sealed class RecruitTroopRoleMixin : TroopRoleCardMixin<RecruitVolunteerTroopVM>
{
    public RecruitTroopRoleMixin(RecruitVolunteerTroopVM viewModel)
        : base(viewModel, card => Soldier(card?.Character), nameof(RecruitTroopRoleMixin), card => card.TypeIconData = NoIcon())
    {
    }

    internal static BasicCharacterObject? Soldier(BasicCharacterObject? character) => character == null || character.IsHero ? null : character;
}

/// <summary>The same on the window in which the player chooses his men for a fight that takes only a part of the party, a hideout for example.</summary>
[ViewModelMixin]
internal sealed class TroopSelectionRoleMixin : TroopRoleCardMixin<TroopSelectionItemVM>
{
    public TroopSelectionRoleMixin(TroopSelectionItemVM viewModel)
        : base(viewModel, card => RecruitTroopRoleMixin.Soldier(card?.Troop.Character), nameof(TroopSelectionRoleMixin), card => card.TypeIconData = NoIcon())
    {
    }
}

/// <summary>The same on TAOM's Custom Battle screen, in the list of available troops. That list has no weapon icon.</summary>
[ViewModelMixin]
internal sealed class MusterTroopRoleMixin : TroopRoleCardMixin<TcbTroopVM>
{
    public MusterTroopRoleMixin(TcbTroopVM viewModel) : base(viewModel, row => RecruitTroopRoleMixin.Soldier(row?.Troop), nameof(MusterTroopRoleMixin))
    {
    }
}

/// <summary>The same in the list of an army's chosen units.</summary>
[ViewModelMixin]
internal sealed class MusterUnitRoleMixin : TroopRoleCardMixin<TcbUnitVM>
{
    public MusterUnitRoleMixin(TcbUnitVM viewModel) : base(viewModel, row => RecruitTroopRoleMixin.Soldier(row?.Troop), nameof(MusterUnitRoleMixin))
    {
    }
}
