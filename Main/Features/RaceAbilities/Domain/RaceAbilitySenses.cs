using System.Collections.Generic;

namespace TAOM.Features.RaceAbilities.Domain;

// What one hero perceives at one decision, gathered by the sensor from the engine and read by
// RaceAbilityService. One instance, owned by RaceAbilitySensor, cleared and refilled each decision, so a
// decision allocates nothing once the lists have grown.
public sealed class RaceAbilitySenses
{
    // Health over HealthLimit, 0 to 1.
    public float HealthFraction { get; set; } = 1f;

    // 0 to 100; -1 when the soldier has no morale component (the player).
    public float Morale { get; set; } = -1f;

    // Lost health since the previous decision (about a second ago).
    public bool TookDamage { get; set; }

    public bool WieldsRanged { get; set; }

    public bool Mounted { get; set; }

    public List<EnemySense> Enemies { get; } = new List<EnemySense>();

    public void Clear()
    {
        HealthFraction = 1f;
        Morale = -1f;
        TookDamage = false;
        WieldsRanged = false;
        Mounted = false;
        Enemies.Clear();
    }
}

public readonly struct EnemySense
{
    public EnemySense(float distance, float healthFraction, bool cavalryClosing)
    {
        Distance = distance;
        HealthFraction = healthFraction;
        CavalryClosing = cavalryClosing;
    }

    public float Distance { get; }

    public float HealthFraction { get; }

    // Mounted and riding towards the soldier.
    public bool CavalryClosing { get; }
}
