using System;
using HarmonyLib;
using TAOM.Core.Logging;
using TAOM.Features.BattleHud;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.GauntletUI.Mission.Singleplayer;
using TaleWorlds.MountAndBlade.ViewModelCollection.HUD.KillFeed;

namespace TAOM.Client.Features.BattleHud;

/// <summary>
/// Writes a personal kill-feed line when the player starts a lasting role effect, or for a Hearten win (ADR-013, #1746, #1760).
/// Replaces core's <see cref="NullEffectFeedAdapter"/> in <see cref="TaomClientComposition"/>.
/// A throw latches the adapter off for the session after one <see cref="Outcomes.Swallowed"/> record
/// so it never reaches <c>RoleEffectRunner.Tick</c> and stands down combat effects.
/// </summary>
internal sealed class EffectFeedAdapter : IEffectFeedAdapter
{
    private static readonly AccessTools.FieldRef<MissionGauntletKillNotificationSingleplayerUIHandler, SPKillFeedVM>? DataSourceField = BindDataSourceCore();

    private bool _faulted;

    /// <summary>The handler's protected feed view model field: a game build without it leaves feed lines off.</summary>
    internal static Delegate? BindDataSource() => BindDataSourceCore();

    private static AccessTools.FieldRef<MissionGauntletKillNotificationSingleplayerUIHandler, SPKillFeedVM>? BindDataSourceCore()
    {
        var field = AccessTools.Field(typeof(MissionGauntletKillNotificationSingleplayerUIHandler), "_dataSource");
        return field?.FieldType == typeof(SPKillFeedVM)
            ? AccessTools.FieldRefAccess<MissionGauntletKillNotificationSingleplayerUIHandler, SPKillFeedVM>(field)
            : null;
    }

    public void Started(EffectMark mark) => Send(mark, heartened: false);

    public void Heartened() => Send(default, heartened: true);

    private void Send(EffectMark mark, bool heartened)
    {
        var dataSource = DataSourceField;
        if (_faulted || dataSource == null)
            return;
        try
        {
            if (!BannerlordConfig.ReportPersonalDamage)
                return;
            var handler = Mission.Current?.GetMissionBehavior<MissionGauntletKillNotificationSingleplayerUIHandler>();
            if (handler == null)
                return;
            var feed = dataSource(handler);
            if (feed == null)
                return;
            var text = heartened ? EffectFeedText.HeartenedLine() : EffectFeedText.LineOf(mark);
            if (text != null)
                feed.OnPersonalMessage(text);
        }
        catch (Exception ex)
        {
            _faulted = true;
            Outcomes.Swallowed("BattleHud", "EffectFeedAdapter", ex);
        }
    }
}
