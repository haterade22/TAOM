using System;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using SandBox.ViewModelCollection;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.ViewModelCollection.Scoreboard;

namespace TAOM.Features.TroopRoles.Report;

/// <summary>
/// Shared base for the two battle-board mixins, forwarding every bound property, command and tick to <see cref="RoleReportPanel"/>.
/// Notifies with <c>OnPropertyChanged</c> so UIExtenderEx never wraps a null value. The end of the battle refreshes through <c>IsOver</c> itself, because BannerlordCoop skips
/// <c>SPScoreboardVM.OnTick</c> once a simulated battle is over. Neither target declares <c>OnFinalize</c>, so UIExtenderEx patches the base's.
/// </summary>
internal abstract class ScoreboardRoleReportMixinBase<TViewModel> : BaseViewModelMixin<TViewModel>
    where TViewModel : ScoreboardBaseVM
{
    private readonly RoleReportPanel? _panel;

    protected ScoreboardRoleReportMixinBase(TViewModel viewModel) : base(viewModel)
    {
        try
        {
            var settings = TAOM.IoC.Resolve<TroopRoleSettingsProvider>();
            var resolver = TAOM.IoC.Resolve<TroopRoleResolver>();
            var describer = TAOM.IoC.Resolve<TroopRoleDescriber>();
            var runtime = TAOM.IoC.Resolve<TroopRoleRuntime>();
            var coop = TAOM.IoC.Resolve<ICoopSessionProvider>();
            _panel = new RoleReportPanel(viewModel, settings, resolver, describer, runtime, coop);
            viewModel.PropertyChangedWithBoolValue += (_, change) =>
            {
                if (change.Value && change.PropertyName == nameof(ScoreboardBaseVM.IsOver))
                    OnRefresh();
            };
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", "ScoreboardRoleReportMixin", ex);
        }
    }

    [DataSourceProperty]
    public bool TaomRoleReportAvailable => _panel?.IsAvailable ?? false;

    [DataSourceProperty]
    public bool TaomRoleReportOpen => _panel?.IsOpen ?? false;

    [DataSourceProperty]
    public string TaomRoleReportButtonText => _panel?.ButtonText ?? string.Empty;

    [DataSourceProperty]
    public RoleReportPanel? TaomRoleReport => _panel;

    [DataSourceMethod]
    public void ExecuteTaomToggleRoleReport()
    {
        if (_panel == null)
            return;
        _panel.Toggle();
        OnPropertyChanged(nameof(TaomRoleReportOpen));
        OnPropertyChanged(nameof(TaomRoleReportButtonText));
    }

    public override void OnRefresh()
    {
        if (_panel == null || !_panel.IsOpen)
            return;
        _panel.Tick();
    }
}

/// <summary>Role report bindings for campaign and simulation battles.</summary>
[ViewModelMixin("OnTick")]
internal sealed class SPScoreboardRoleReportMixin : ScoreboardRoleReportMixinBase<SPScoreboardVM>
{
    public SPScoreboardRoleReportMixin(SPScoreboardVM viewModel) : base(viewModel)
    {
    }
}

/// <summary>Role report bindings for Custom Battle.</summary>
[ViewModelMixin("OnTick")]
internal sealed class CustomBattleScoreboardRoleReportMixin : ScoreboardRoleReportMixinBase<CustomBattleScoreboardVM>
{
    public CustomBattleScoreboardRoleReportMixin(CustomBattleScoreboardVM viewModel) : base(viewModel)
    {
    }
}
