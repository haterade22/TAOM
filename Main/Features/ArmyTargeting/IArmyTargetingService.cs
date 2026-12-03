namespace TAOM.Features.ArmyTargeting;

public interface IArmyTargetingService
{
    float GetTargetMultiplier(string candidateId, string committedTargetId, string factionId);
    float GetStrengthMultiplier(string factionId);
    bool IsInPriorityList(string factionId, string settlementId);

    /// <summary>
    /// Returns the modified ourStrength to feed into vanilla base.GetTargetScoreForFaction.
    /// Besieger armies receive a faction-specific multiplier; other army types pass through.
    /// </summary>
    float GetEffectiveStrength(string factionId, bool isBesieger, float ourStrength);

    /// <summary>
    /// True when a target is close enough that Patch22 may overturn vanilla's "unreachable"
    /// verdict for a priority-list entry. A non-finite distance returns FALSE: vanilla already
    /// rejected the target, and an unmeasurable reading is not grounds to overrule it.
    /// </summary>
    /// <param name="normalizedDistance">Map distance to the attacker's nearest owned fortification, in town gaps.</param>
    bool IsWithinBorderRescueRange(float normalizedDistance);

    /// <summary>
    /// Soft theater weighting. Returns the primary, secondary or foreign weight depending on
    /// whether the target's owner sits in the attacker's primary theater, any shared theater, or
    /// none. Never returns zero, and returns 1.0 for any faction absent from the table so
    /// player-founded and rebel kingdoms are unaffected.
    /// </summary>
    float GetTheaterWeight(string attackerFactionId, string targetFactionId);

    /// <summary>
    /// Returns the final target score after vanilla base has computed BaseScore. Besieger armies
    /// receive the priority, theater and relief threat terms; Defender armies receive the home-defence multiplier, or the
    /// player's slider over its default when the score holds the ladder's defend rung; everything else passes through. A non-finite or non-positive BaseScore is returned unchanged.
    /// </summary>
    float ApplyTargetScoreModifiers(TargetScoreContext context);

    /// <summary>
    /// True when <paramref name="travelDays"/> is finite, non-negative, and strictly below the engine's
    /// 8.02-day defender siege reach cutoff (<c>AiMilitaryBehavior.GetDistanceScoreForDefending</c>).
    /// </summary>
    bool IsWithinDefenderSiegeReach(float travelDays);

    /// <summary>
    /// True when an enemy army's strength exceeds our real (un-inflated) strength times the configured
    /// relief threat ratio. Non-finite inputs and non-positive ourRealStrength fail the gate.
    /// </summary>
    bool IsQualifyingReliefThreat(float enemyArmyStrength, float ourRealStrength);

    /// <summary>
    /// Clears the one-shot diagnostic latches so a second campaign in the same process still
    /// produces provenance breadcrumbs.
    /// </summary>
    void ResetDiagnostics();
}
