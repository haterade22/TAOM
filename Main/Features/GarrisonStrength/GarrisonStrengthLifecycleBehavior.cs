using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.SaveSystem;

namespace TAOM.Features.GarrisonStrength;

public class GarrisonStrengthLifecycleBehavior : CampaignBehaviorBase
{
    private readonly GarrisonWeightTable _table;

    public GarrisonStrengthLifecycleBehavior(GarrisonWeightTable table)
    {
        _table = table;
        _table.Clear();
    }

    public override void RegisterEvents()
    {
        CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, _table.Clear);
        CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    internal void OnSettlementOwnerChanged(
        Settlement settlement,
        bool openToClaim,
        Hero newOwner,
        Hero oldOwner,
        Hero capturerHero,
        ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail) => _table.Clear();
}
