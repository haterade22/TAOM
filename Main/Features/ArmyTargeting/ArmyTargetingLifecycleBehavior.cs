using TAOM.Adapters;
using TAOM.Features.CoopInterop;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.SaveSystem;

namespace TAOM.Features.ArmyTargeting;

/// <summary>
/// Keeps the ArmyTargeting singletons honest across a campaign's lifetime.
///
/// <para>Both <c>IMapReachAdapter</c> and <c>ITargetScoreContextFactory</c> are registered
/// <c>Reuse.Singleton</c> in a container built once in <c>OnSubModuleLoad</c>, so they outlive any
/// one campaign. Two consequences needed a real lifecycle hook rather than a heuristic:</para>
///
/// <list type="bullet">
/// <item>The reach cache keys on a faction's fief COUNT, which cannot see a same-count exchange:
/// one fortification lost and another gained in the same transfer leaves the count unchanged while
/// every cached distance is now measured against the wrong anchor set. This listens to the transfer
/// itself and invalidates both the losing and the gaining faction.</item>
/// <item>Cleanup was call-driven, so a finalized campaign's <c>Settlement</c> graph stayed reachable
/// from a process-lifetime singleton until the next campaign happened to score a target. On a build
/// whose open crash report is a 20.3 GB commit, adding a root that survives
/// <c>Campaign.OnDestroy</c> is not acceptable.</item>
/// </list>
///
/// <para>Holds no state of its own, so <c>SyncData</c> is empty.</para>
/// </summary>
public class ArmyTargetingLifecycleBehavior : CampaignBehaviorBase
{
    private readonly IMapReachAdapter _reach;
    private readonly ISiegeSituation _sieges;
    private readonly ITargetScoreContextFactory _contextFactory;
    private readonly ICoopSessionProvider _session;

    public ArmyTargetingLifecycleBehavior(
        IMapReachAdapter reach,
        ISiegeSituation sieges,
        ITargetScoreContextFactory contextFactory,
        ICoopSessionProvider session)
    {
        _reach = reach;
        _sieges = sieges;
        _contextFactory = contextFactory;
        _session = session;
        _reach.Reset();
        _contextFactory.Reset();
    }

    public override void RegisterEvents()
    {
        CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
        CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);
    }

    public override void SyncData(IDataStore dataStore)
    {
        // No persisted state: every cache here is derived and rebuilt on demand.
    }

    /// <summary>
    /// Invalidates the reach cache for both sides of a fief transfer. Ownership at this point has
    /// already moved, so the losing side is read from <paramref name="oldOwner"/> rather than from
    /// the settlement.
    /// </summary>
    internal void OnSettlementOwnerChanged(
        Settlement settlement,
        bool openToClaim,
        Hero newOwner,
        Hero oldOwner,
        Hero capturerHero,
        ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
    {
        // `?.` throughout: these are computed properties on sealed types and can throw before a
        // plain null check runs (adapters.md).
        _reach.InvalidateFaction(newOwner?.MapFaction?.StringId);
        _reach.InvalidateFaction(oldOwner?.MapFaction?.StringId);
        _reach.InvalidateFaction(settlement?.MapFaction?.StringId);
    }

    internal void OnMapEventEnded(MapEvent mapEvent)
    {
        if (mapEvent?.Component != null && _session.IsAuthority)
            _sieges.RestoreLastAttacker(mapEvent.MapEventSettlement);
    }
}
