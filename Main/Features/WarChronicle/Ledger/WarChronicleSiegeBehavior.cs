using System;
using TAOM.Adapters;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;

namespace TAOM.Features.WarChronicle.Ledger;

/// <summary>
/// Thin router for the siege and army lines of the war ledger (docs/features/war-chronicle.md "The war ledger"). It saves
/// nothing and writes on the co-op authority only, like the ledger's other lines. Built fresh in every campaign,
/// because its constructor clears the pending captures of <see cref="SiegeLedgerService"/>.
/// </summary>
public class WarChronicleSiegeBehavior : CampaignBehaviorBase
{
    private readonly SiegeLedgerService _ledger;
    private readonly ICoopSessionProvider _coop;
    private readonly IModLogger _logger;

    public WarChronicleSiegeBehavior(
        SiegeLedgerService ledger, ICoopSessionProvider coop, IModLogger logger)
    {
        _ledger = ledger;
        _coop = coop;
        _logger = logger;

        _ledger.ResetForNewSession();
    }

    public override void RegisterEvents()
    {
        CampaignEvents.OnSiegeEventStartedEvent.AddNonSerializedListener(this, OnSiegeStarted);
        CampaignEvents.OnSiegeEventEndedEvent.AddNonSerializedListener(this, OnSiegeEnded);
        CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);
        CampaignEvents.MapEventStarted.AddNonSerializedListener(this, OnMapEventStarted);
        CampaignEvents.ArmyDispersed.AddNonSerializedListener(this, OnArmyDispersed);
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    private void OnSiegeStarted(SiegeEvent siege) =>
        Run("start", () => SiegeLedgerReader.ReadStarted(siege), _ledger.LogStarted);

    private void OnMapEventEnded(MapEvent mapEvent) =>
        Run("battle", () => SiegeLedgerReader.ReadBattle(mapEvent), _ledger.LogBattle);

    private void OnMapEventStarted(MapEvent mapEvent, PartyBase attacker, PartyBase defender) =>
        Run("storm", () => SiegeLedgerReader.ReadStorm(mapEvent), _ledger.LogStorm);

    private void OnArmyDispersed(Army army, Army.ArmyDispersionReason reason, bool isPlayersArmy) =>
        Run("army", () => ArmyLedgerReader.ReadDispersed(army, reason), _ledger.LogArmyEnded);

    private void OnSiegeEnded(SiegeEvent siege) =>
        Run("end", () => SiegeLedgerReader.ReadEnded(siege), _ledger.LogEnded);

    internal void Run(string line, Func<ArmyLedgerFacts?> read, Action<ArmyLedgerFacts?> write) =>
        Guard(line, () => write(read()));

    internal void Run(string line, Func<SiegeLedgerFacts?> read, Action<SiegeLedgerFacts?> write) =>
        Guard(line, () => write(read()));

    private void Guard(string line, Action work)
    {
        if (!_coop.IsAuthority)
            return;

        try
        {
            work();
        }
        catch (Exception ex)
        {
            _logger.LogWarning($"[WarChronicle] Siege ledger {line} line skipped ({ex.GetType().Name}: {ex.Message}).");
        }
    }
}
