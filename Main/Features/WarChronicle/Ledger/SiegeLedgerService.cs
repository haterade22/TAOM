using System.Collections.Generic;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Features.WarChronicle.Ledger;

/// <summary>
/// Writes the <c>t=siege</c> lines and the <c>t=army</c> line. The engine ends a capturing siege before it changes the owner, so the only
/// sign of a capture is a battle that ended with the capturing win: this service keeps that sign per fort until
/// the siege ends. Every end without it is <c>lifted</c>.
/// </summary>
public sealed class SiegeLedgerService
{
    private readonly IKingdomWarSnapshotAdapter _snapshots;
    private readonly IModLogger _logger;
    private readonly HashSet<string> _capturedForts = new HashSet<string>();

    public SiegeLedgerService(IKingdomWarSnapshotAdapter snapshots, IModLogger logger)
    {
        _snapshots = snapshots;
        _logger = logger;
    }

    public void ResetForNewSession() => _capturedForts.Clear();

    public void LogStarted(SiegeLedgerFacts? facts)
    {
        if (facts == null)
            return;

        Forget(facts.FortId);
        _logger.LogInfo(SiegeLedgerFormatter.Start(_snapshots.GetCampaignId(), _snapshots.GetElapsedDay(), facts));
    }

    public void LogBattle(SiegeLedgerFacts? facts)
    {
        if (facts == null)
            return;

        if (facts.CapturesFort && !string.IsNullOrEmpty(facts.FortId))
            _capturedForts.Add(facts.FortId!);
        if (facts.Battle == SiegeBattleKind.Other || !facts.BesiegerWon.HasValue)
            return;

        _logger.LogInfo(SiegeLedgerFormatter.Battle(_snapshots.GetCampaignId(), _snapshots.GetElapsedDay(), facts));
    }

    public void LogStorm(SiegeLedgerFacts? facts)
    {
        if (facts == null)
            return;

        _logger.LogInfo(SiegeLedgerFormatter.Storm(_snapshots.GetCampaignId(), _snapshots.GetElapsedDay(), facts));
    }

    public void LogArmyEnded(ArmyLedgerFacts? facts)
    {
        if (facts == null)
            return;

        _logger.LogInfo(SiegeLedgerFormatter.Army(_snapshots.GetCampaignId(), _snapshots.GetElapsedDay(), facts));
    }

    public void LogEnded(SiegeLedgerFacts? facts)
    {
        if (facts == null)
            return;

        var taken = !string.IsNullOrEmpty(facts.FortId) && _capturedForts.Remove(facts.FortId!);
        _logger.LogInfo(SiegeLedgerFormatter.End(_snapshots.GetCampaignId(), _snapshots.GetElapsedDay(), facts, taken));
    }

    private void Forget(string? fortId)
    {
        if (!string.IsNullOrEmpty(fortId))
            _capturedForts.Remove(fortId!);
    }
}
