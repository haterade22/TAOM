using System;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ViewModelCollection;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// Drives the battle HUD effect bar (<see cref="BattleHudEffectBarPrefab"/>) on Native's
/// <see cref="MissionAgentStatusVM"/>. Holds no agent or mission handle; reads
/// <see cref="TroopRoleHooks.EffectsOnPlayer"/> into a reused buffer once a frame and delegates state,
/// text caching and start-message cooldowns to <see cref="EffectBarModel"/>. A throw latches the bar hidden
/// for the rest of the mission after one <see cref="Outcomes.Swallowed"/> record.
/// </summary>
[ViewModelMixin("Tick")]
internal sealed class MissionAgentStatusEffectBarMixin : BaseViewModelMixin<MissionAgentStatusVM>
{
    private readonly HeldEffect[] _buffer = new HeldEffect[HeldEffect.Kinds];
    private readonly EffectBarModel _model = new EffectBarModel();
    private readonly MBBindingList<EffectBarRowVM> _rows = new MBBindingList<EffectBarRowVM>();
    private bool _showEffectBar;
    private bool _faulted;

    public MissionAgentStatusEffectBarMixin(MissionAgentStatusVM viewModel) : base(viewModel)
    {
        for (var i = 0; i < HeldEffect.Kinds; i++)
        {
            var kind = (HeldEffectKind)i;
            _rows.Add(new EffectBarRowVM(
                EffectBarModel.ImageIdOf(kind),
                EffectBarModel.NameText(kind),
                EffectBarModel.NameColorOf(kind),
                EffectBarModel.BarColorOf(kind)));
        }
    }

    [DataSourceProperty]
    public bool ShowEffectBar
    {
        get => _showEffectBar;
        set { if (_showEffectBar != value) { _showEffectBar = value; OnPropertyChanged(nameof(ShowEffectBar)); } }
    }

    [DataSourceProperty]
    public MBBindingList<EffectBarRowVM> EffectBarRows => _rows;

    public override void OnRefresh()
    {
        if (_faulted)
            return;
        try
        {
            Refresh();
        }
        catch (Exception ex)
        {
            _faulted = true;
            Outcomes.Swallowed("BattleHud", "MissionAgentStatusEffectBarMixin", ex);
            HideAll();
        }
    }

    private void Refresh()
    {
        var vm = ViewModel;
        var mission = Mission.Current;
        if (vm == null || mission == null)
        {
            if (_showEffectBar || _model.AnyVisible)
            {
                _model.Reset();
                HideAll();
            }
            return;
        }

        var count = TroopRoleHooks.EffectsOnPlayer(_buffer);
        _model.Refresh(_buffer, count, mission.CurrentTime);
        if (!_showEffectBar && !_model.AnyVisible && !_model.AnyMessageDue)
            return;

        ShowEffectBar = _model.AnyVisible && vm.ShowAgentHealthBar;
        for (var i = 0; i < HeldEffect.Kinds; i++)
        {
            var state = _model.Row(i);
            var row = _rows[i];
            if (state.IsVisible)
            {
                row.IsVisible = true;
                row.StrengthText = state.StrengthText;
                row.SecondsText = state.SecondsText;
                row.BarWidth = state.BarWidth;
            }
            else if (row.IsVisible)
            {
                row.IsVisible = false;
                row.BarWidth = 0f;
            }

            if (state.MessageDue)
                InformationManager.DisplayMessage(new InformationMessage(_model.CachedMessageText(i), Color.ConvertStringToColor(row.NameColor)));
        }
    }

    private void HideAll()
    {
        ShowEffectBar = false;
        for (var i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsVisible)
                continue;
            _rows[i].IsVisible = false;
            _rows[i].BarWidth = 0f;
        }
    }
}
