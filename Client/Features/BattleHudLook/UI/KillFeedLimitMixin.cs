using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.ViewModelCollection.HUD.KillFeed.General;

namespace TAOM.Features.BattleHudLook.UI;

/// <summary>
/// Keeps the kill feed in the top third of the screen. Vanilla has no limit: each death adds a row and pushes the older rows
/// down, so in a big fight the feed runs down the right edge over the effect bar (docs/features/battle-hud.md). Here the
/// oldest row goes when an eleventh comes. Pinned by <c>KillFeedLimitTests</c>. The target has no OnFinalize of its own, so UIExtenderEx
/// hooks the one of every view model (docs/reviews/lessons/harmony-il.md); accepted in place of a Harmony patch.
/// </summary>
[ViewModelMixin(nameof(SPGeneralKillNotificationVM.OnAgentRemoved))]
internal sealed class KillFeedLimitMixin : BaseViewModelMixin<SPGeneralKillNotificationVM>
{
    /// <summary>Vanilla's first row starts 20 below the top and each row takes 32 of the 1080 units of the screen's height, so ten rows end at 340.</summary>
    internal const int MaxRows = 10;

    public KillFeedLimitMixin(SPGeneralKillNotificationVM vm) : base(vm)
    {
    }

    public override void OnRefresh()
    {
        if (ViewModel?.NotificationList is { } rows)
            DropOldest(rows);
    }

    /// <summary>The list holds the oldest row first; the widget draws the last one at the top.</summary>
    internal static void DropOldest<T>(MBBindingList<T> rows)
    {
        while (rows.Count > MaxRows)
            rows.RemoveAt(0);
    }
}
