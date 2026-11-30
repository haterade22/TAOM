using System;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.Diplomacy;
using TAOM.Features.Diplomacy.Models;
using TAOM.Features.WarOfTheRingMomentum.Domain;

namespace TAOM.Features.WarOfTheRingMomentum;

/// <summary>
/// LOTRAOM parity source: WarOfTheRingData.EndWarIfConditionsMet. BOTH victories are
/// gated on the player requirement (LOTRAOM gates the Evil branch too — the plan's
/// "Evil ungated" note was wrong against source). LOTRAOM's SetKingdomLinksToNeutral
/// (same-side stance reset) is dropped: momentum never set alliance stances on TAOM,
/// so there is nothing to undo; cross-side pairs get MakePeace instead.
/// </summary>
public class MomentumVictoryService : IMomentumVictoryService
{
    private readonly IMomentumSettingsProvider _settings;
    private readonly IPlayerMomentumService _playerService;
    private readonly IWarOfTheRingService _wotrService;
    private readonly IAllianceAdapter _allianceAdapter;
    private readonly IModLogger _logger;
    private readonly IOutcomeLog _outcomes;

    public MomentumVictoryService(
        IMomentumSettingsProvider settings,
        IPlayerMomentumService playerService,
        IWarOfTheRingService wotrService,
        IAllianceAdapter allianceAdapter,
        IModLogger logger,
        IOutcomeLog outcomes)
    {
        _settings = settings;
        _playerService = playerService;
        _wotrService = wotrService;
        _allianceAdapter = allianceAdapter;
        _logger = logger;
        _outcomes = outcomes;
    }

    /// <summary>"held": a due win waited for the minimum war length; "allowed": a win passed it (#1665).</summary>
    public const string MinWarDaysCheckId = "taom.wotr-victory.min-days";

    public void NoteWarStart(MomentumWarState state, double elapsedCampaignDays)
    {
        if (state != null && state.HasWarStarted && IsFinite(elapsedCampaignDays))
            state.NoteWarStartDay(Math.Floor(elapsedCampaignDays));
    }

    public WarOutcome CheckAndApplyVictory(MomentumWarState state, double elapsedCampaignDays)
    {
        NoteWarStart(state, elapsedCampaignDays);

        // Endless-war mode (default): the war is tracked but never resolves via momentum.
        if (!_settings.VictoryEnabled)
            return WarOutcome.None;

        if (state == null || state.HasWarEnded || !state.HasWarStarted || !IsFinite(elapsedCampaignDays))
            return WarOutcome.None;

        bool playerRequirementMet = !_settings.RequireParticipationForVictory
                                    || _playerService.HasPlayerMetVictoryRequirement();
        if (!playerRequirementMet)
            return WarOutcome.None;

        float internalMomentum = state.InternalMomentum;
        int threshold = _settings.VictoryThreshold;

        var outcome = WarOutcome.None;
        if (internalMomentum >= threshold || state.Evil.KingdomIds.Count == 0)
            outcome = WarOutcome.FreeVictory;
        else if (internalMomentum <= -threshold || state.Free.KingdomIds.Count == 0)
            outcome = WarOutcome.EvilVictory;

        if (outcome == WarOutcome.None)
            return WarOutcome.None;

        var earliestDay = EarliestVictoryDay(state);
        if (earliestDay == null)
            return WarOutcome.None;
        var today = Math.Floor(elapsedCampaignDays);
        var detail = $"day={Day(today)} earliest={Day(earliestDay.Value)} outcome={outcome}";
        if (today < earliestDay.Value)
        {
            _outcomes.Pass(MinWarDaysCheckId, "held", "stage=held " + detail);
            return WarOutcome.None;
        }
        _outcomes.Pass(MinWarDaysCheckId, "allowed", "stage=allowed " + detail);

        _logger.LogInfo($"[Momentum] War of the Ring decided: {outcome} (momentum {internalMomentum:F0}, threshold {threshold})");

        // Ordering is load-bearing:
        // 1. Freeze the meter — all event processing early-returns on HasWarEnded.
        state.MarkWarEnded(outcome);
        // 2. Phase → WarEnded lifts the three peace-block layers.
        _wotrService.EndWar(outcome);
        // 3. Only now can MakePeaceAction succeed.
        PeaceOutCrossSidePairs(state);

        return outcome;
    }

    /// <summary>
    /// The later of the configured Full War day and the day the war really started, plus the minimum (#1665).
    /// The start day is one tick late, because momentum enrolls on the daily tick after the phase turns, so
    /// it counts from the day before, as the War Chronicle does (ChronicleService.PhaseDay).
    /// </summary>
    private double? EarliestVictoryDay(MomentumWarState state)
    {
        var fullWarDay = _wotrService.GetEffectivePhaseDay(WarPhase.FullWar);
        if (fullWarDay == null)
            return null;

        double start = fullWarDay.Value;
        if (state.WarStartDay.HasValue)
            start = Math.Max(start, state.WarStartDay.Value - 1);
        return start + _settings.MinimumWarDaysForVictory;
    }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static string Day(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private void PeaceOutCrossSidePairs(MomentumWarState state)
    {
        foreach (var freeId in state.Free.KingdomIds)
        {
            foreach (var evilId in state.Evil.KingdomIds)
            {
                if (_allianceAdapter.AreAtWar(freeId, evilId))
                {
                    _logger.LogInfo($"[Momentum] Peace: {freeId} ↔ {evilId}");
                    _allianceAdapter.MakePeace(freeId, evilId);
                }
            }
        }
    }
}
