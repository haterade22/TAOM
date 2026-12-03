using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.ViewModelCollection.HUD.FormationMarker;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// Gives the engine's formation marker one name, <c>TaomMarks</c>: the marks of its company (#1722). The view model keeps its Formation for its whole life, so the answer never
/// changes and nothing is refreshed here: <see cref="CompanyMarksCounter"/> writes the marks. The target has no OnFinalize of its own, so UIExtenderEx hooks the one of every view model (docs/reviews/lessons/harmony-il.md);
/// accepted, because the marker has no other place to read from.
/// </summary>
[ViewModelMixin]
internal sealed class FormationMarkerMarksMixin : BaseViewModelMixin<MissionFormationMarkerTargetVM>
{
    public FormationMarkerMarksMixin(MissionFormationMarkerTargetVM viewModel) : base(viewModel)
    {
    }

    [DataSourceProperty]
    public CompanyMarksVM TaomMarks => CompanyMarksVM.Of(ViewModel?.Formation);
}

/// <summary>The same name on the engine's order card.</summary>
[ViewModelMixin]
internal sealed class OrderTroopItemMarksMixin : BaseViewModelMixin<OrderTroopItemVM>
{
    public OrderTroopItemMarksMixin(OrderTroopItemVM viewModel) : base(viewModel)
    {
    }

    [DataSourceProperty]
    public CompanyMarksVM TaomMarks => CompanyMarksVM.Of(ViewModel?.Formation);
}
