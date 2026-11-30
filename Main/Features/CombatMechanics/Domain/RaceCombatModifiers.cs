namespace TAOM.Features.CombatMechanics.Domain;

// One row of the per-race combat-modifier table (combat_mechanics_config.json → raceModifiers).
// Open table by design: new flavor ("tree spirits dig their feet in") is a data row, not code.
public class RaceCombatModifiers
{
    // Skill points added to the attacker's side of the crush-through skill delta.
    public float CtbAttackBonus { get; set; }

    // Skill points added to the defender's side of the crush-through skill delta.
    public float CtbDefenseBonus { get; set; }

    // Multiplies the victim's knockdown resistance in the charge-knockdown decision (dwarf 2.5); it also divides the chance of
    // Hammerhand's shield bash and kick knockdown. A row of 0 means no resistance.
    public float KnockdownResistanceMultiplier { get; set; } = 1f;

    // Multiplies CalculateStaggerThresholdDamage; feeds vanilla shrug-off via the registered model.
    public float StaggerThresholdMultiplier { get; set; } = 1f;

    // Elves strike true from any angle — skip the non-overhead crush-through penalty.
    public bool RemoveNonOverheadPenalty { get; set; }

    // "Brute": fraction added to effective swing energy inside the crush-through decision
    // (decision bias only — never a native momentum change).
    public float SwingEnergyBonusFactor { get; set; }

    // A campaign character's base health (the trolls' 1000). 0 keeps the engine's base: the campaign starts every
    // troop at EngineBaseHitPoints (DefaultCharacterStatsModel.MaxHitpoints) whatever its race, while Custom Battle
    // reads the race Monster's hit_points, so this row and the Monster must carry the same number.
    public int BaseHitPoints { get; set; }

    /// <summary>Multiplies every hit a fighter of this race takes, melee and missile alike; a hit a raised shield stops is not scaled.</summary>
    public float IncomingDamageMultiplier { get; set; } = 1f;

    // DefaultCharacterStatsModel.MaxHitpoints' starting value in v1.5.3.
    public const int EngineBaseHitPoints = 100;

    public static readonly RaceCombatModifiers Neutral = new RaceCombatModifiers();
}
