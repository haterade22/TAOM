using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace TAOM.Adapters;

public sealed class FirstUseHintsAdapter : IFirstUseHintsAdapter
{
    public bool IsCampaignActive => Campaign.Current != null;

    public bool IsMapFree() => MapPopupGate.IsMapFree();

    public bool VanillaHintsEnabled
    {
        get => BannerlordConfig.EnableTutorialHints;
        set => BannerlordConfig.EnableTutorialHints = value;
    }
}
