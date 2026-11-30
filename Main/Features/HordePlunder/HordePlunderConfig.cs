using System.Collections.Generic;

namespace TAOM.Features.HordePlunder;

/// <summary>
/// <c>ModuleData/configs/horde_plunder.json</c> (#1645, docs/features/horde-plunder.md). The compiled defaults list no
/// culture and no kingdom, so a missing file makes the feature inert rather than inventing a bonus.
/// </summary>
public sealed class HordePlunderConfig
{
    public const float MinLootMultiplier = 1f;
    public const float MaxLootMultiplier = 10f;
    public const int MaxFoodPerRaid = 500;
    public const float MinResourceRaidMultiplier = 1f;
    public const float MaxResourceRaidMultiplier = 10f;
    public const float MinRaidScoreMultiplier = 1f;
    public const float MaxRaidScoreMultiplier = 10f;

    /// <summary>Master switch when MCM is not loaded; MCM's <c>EnableHordePlunder</c> wins when it is.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Player switch when MCM is not loaded (<c>HordePlunderApplyToPlayer</c>): human players' loot, food and resource pay.</summary>
    public bool ApplyToPlayer { get; set; } = true;

    /// <summary>AI switch when MCM is not loaded (<c>HordePlunderApplyToAi</c>): AI parties' loot and food, and the AI raid score.</summary>
    public bool ApplyToAi { get; set; } = true;

    /// <summary>Culture StringId of the raiding party to its raid bonuses.</summary>
    public Dictionary<string, HordePlunderCultureEntry> Cultures { get; set; } = new();

    /// <summary>
    /// Kingdom (<c>MapFaction.StringId</c>) to the factor on its AI parties' raid target score. Keyed on the kingdom, not
    /// the culture, because the score context carries only the faction id.
    /// </summary>
    public Dictionary<string, float> KingdomRaidScoreMultipliers { get; set; } = new();
}

public sealed class HordePlunderCultureEntry
{
    /// <summary>
    /// Factor on the engine's raid loot multiplier: village gold, the keep chance of each drawn item (0.5 x m, so 2 keeps
    /// every one), the village's production goods and the common-loot roll (RaidEventComponent v1.5.7 :347, :420, :445, :464).
    /// </summary>
    public float LootMultiplier { get; set; } = 1f;

    /// <summary>Grain added to the raiding leader party when its raid loots the village.</summary>
    public int FoodPerRaid { get; set; }

    /// <summary>Factor on the special resource's per_raid pay for a hero of this culture.</summary>
    public float ResourceRaidMultiplier { get; set; } = 1f;
}
