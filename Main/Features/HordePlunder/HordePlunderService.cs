using TAOM.Core.Validation;

namespace TAOM.Features.HordePlunder;

/// <summary>
/// Horde Plunder (#1645, docs/features/horde-plunder.md): the realms that live off plunder take more from each raid and
/// raid more often. Every answer is "no bonus" (factor 1, zero grain) unless the master switch is on, the side switch
/// for the party is on, and the culture or kingdom is listed.
/// </summary>
public sealed class HordePlunderService
{
    private readonly HordePlunderConfig _config;
    private readonly IHordePlunderSettingsProvider _settings;

    public HordePlunderService(IHordePlunderConfigProvider config, IHordePlunderSettingsProvider settings)
    {
        _config = config.GetConfig() ?? new HordePlunderConfig();
        _settings = settings;
    }

    /// <summary>
    /// The engine's raid loot multiplier for <paramref name="cultureId"/>'s party, scaled. A base that is not a positive
    /// finite number is returned unchanged, so vanilla's own value decides.
    /// </summary>
    public float ScaleLoot(string? cultureId, bool isPlayerParty, float baseMultiplier)
    {
        if (!(FiniteFloatValidator.IsFinite(baseMultiplier) && baseMultiplier > 0f)) return baseMultiplier;
        var entry = Entry(cultureId, isPlayerParty);
        return entry == null ? baseMultiplier : baseMultiplier * entry.LootMultiplier;
    }

    /// <summary>Grain for the raiding party of <paramref name="cultureId"/> when its raid loots a village.</summary>
    public int FoodPerRaid(string? cultureId, bool isPlayerParty) => Entry(cultureId, isPlayerParty)?.FoodPerRaid ?? 0;

    /// <summary>
    /// The RaidCompleted decision. The engine raises the event for a won militia fight too, and sets the village to
    /// Looted just before it raises the event for a finished raid (#770, #774), so only a looted village pays.
    /// </summary>
    public int RaidFoodGrant(bool attackerWon, bool villageLooted, string? cultureId, bool isPlayerParty)
        => attackerWon && villageLooted ? FoodPerRaid(cultureId, isPlayerParty) : 0;

    /// <summary>Factor on a special resource's per_raid. Only heroes of human players earn special resources.</summary>
    public float ResourceRaidMultiplier(string? cultureId) => Entry(cultureId, isPlayerParty: true)?.ResourceRaidMultiplier ?? 1f;

    /// <summary>Factor on an AI party's raid target score for kingdom <paramref name="kingdomId"/>.</summary>
    public float AiRaidScoreMultiplier(string? kingdomId)
    {
        if (kingdomId == null || !Applies(isPlayerParty: false)) return 1f;
        return _config.KingdomRaidScoreMultipliers.TryGetValue(kingdomId, out var factor) ? factor : 1f;
    }

    private HordePlunderCultureEntry? Entry(string? cultureId, bool isPlayerParty)
    {
        if (cultureId == null || !Applies(isPlayerParty)) return null;
        return _config.Cultures.TryGetValue(cultureId, out var entry) ? entry : null;
    }

    private bool Applies(bool isPlayerParty)
        => _settings.IsEnabled && (isPlayerParty ? _settings.ApplyToPlayer : _settings.ApplyToAi);
}
