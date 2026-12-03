namespace TAOM.Features.ArmyTargeting;

/// <summary>
/// Primitives extracted from the sealed TaleWorlds types at the <c>TaomTargetScoreModel</c>
/// boundary, so the scoring policy can live in a service with no engine dependency.
/// </summary>
public sealed class TargetScoreContext
{
    /// <summary>The engine's target score, or the target ladder's while it is on. May be NaN if engine state is corrupt.</summary>
    public float BaseScore { get; set; }

    /// <summary>Mission classification, mapped from <c>Army.ArmyTypes</c>.</summary>
    public ArmyTargetingMission Mission { get; set; }

    /// <summary>
    /// <c>MapFaction.StringId</c> of the attacking party. Note empire_s is Mordor, empire_w is
    /// Gondor and empire is Dunland: all three share culture "empire", so culture cannot
    /// distinguish them and the faction id is the only safe key.
    /// </summary>
    public string FactionId { get; set; }

    /// <summary><c>MapFaction.StringId</c> of the settlement's owner. Null for unowned settlements.</summary>
    public string TargetFactionId { get; set; }

    /// <summary><c>Settlement.StringId</c> of the candidate target.</summary>
    public string TargetSettlementId { get; set; }

    /// <summary><c>Settlement.StringId</c> of the army's current commitment, or null.</summary>
    public string CommittedTargetId { get; set; }

    /// <summary>
    /// True when the army's own kingdom has a fortification under hostile siege within the engine's
    /// 8.02-day defender cutoff (<c>AiMilitaryBehavior.GetDistanceScoreForDefending</c>). Never set while
    /// the party assaults the target: an army on the walls stays there.
    /// </summary>
    public bool HasReachableHomeSiege { get; set; }

    /// <summary>
    /// True when the candidate settlement is a fortification (castle or town) currently under siege by
    /// a faction at war with the evaluating party's faction.
    /// </summary>
    public bool IsTargetBesiegedFortification { get; set; }

    /// <summary>True when <see cref="BaseScore"/> already holds the ladder's defend rung.</summary>
    public bool HasLadderScore { get; set; }

    /// <summary>
    /// Distance in town gaps from the target settlement to the closest qualifying non-besieging enemy
    /// army of the target's map faction, or <see cref="float.PositiveInfinity"/> when none qualifies.
    /// </summary>
    public float NearestReliefThreatInTownGaps { get; set; } = float.PositiveInfinity;
}
