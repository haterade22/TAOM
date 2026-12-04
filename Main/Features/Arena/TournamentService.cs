using System;
using System.Collections.Generic;
using TAOM.Core.Domain;
using TAOM.Features.ArmourAcquisition;
using TAOM.Features.TournamentRewards;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace TAOM.Features.Arena;

public class TournamentService : ITournamentService
{
    // Tunable constants moved out of the model body.
    internal const float TournamentStartChance1Lord = 0.45f;
    internal const float TournamentStartChance2Lords = 0.75f;
    internal const float TournamentStartChance3Lords = 0.90f;
    internal const float TournamentEndChanceGraceDays = 20f;
    internal const float TournamentEndChanceRamp = 0.033f;

    // Race name (lower-case) that must never be mounted in tournaments — custom skeleton clips
    // inside the mount. One-line extension point if more custom-skeleton races are added later.
    private const string DwarfRaceName = "dwarf";

    private readonly IRaceManager _raceManager;
    private readonly IArmourGateService _armourGate;
    private readonly TournamentRewardsService _rewards;

    public TournamentService(IRaceManager raceManager, IArmourGateService armourGate, TournamentRewardsService rewards)
    {
        _raceManager = raceManager;
        _armourGate = armourGate;
        _rewards = rewards;
    }

    public float CalculateStartChance(int lordCount)
    {
        return lordCount switch
        {
            <= 0 => 0f,
            1 => TournamentStartChance1Lord,
            2 => TournamentStartChance2Lords,
            3 => TournamentStartChance3Lords,
            _ => 1.00f
        };
    }

    public float CalculateEndChance(float elapsedDays)
    {
        return MathF.Max(0f, (elapsedDays - TournamentEndChanceGraceDays) * TournamentEndChanceRamp);
    }

    public MBList<ItemObject> BuildPrizePool(string? cultureId, PrizeBand band)
    {
        var fitting = new List<ItemObject>();
        foreach (var item in Items.All)
        {
            if (!item.HasWeaponComponent && !item.HasArmorComponent) continue;
            if (item.ItemType == ItemObject.ItemTypeEnum.Horse) continue;
            var id = item.StringId;
            var xmlMerchandise = TournamentPrizeRules.XmlMerchandise(_armourGate.GetRecord(id)?.IsMerchandise, item.NotMerchandise);
            var tableClass = _armourGate.GetTableClass(id);
            if (TournamentPrizeRules.Fits(band, tableClass, (int)item.Tier, item.Tierf, xmlMerchandise, item.Value,
                    item.IsCraftedByPlayer))
                fitting.Add(item);
        }
        var pool = new MBList<ItemObject>();
        foreach (var item in TournamentPrizeRules.PreferCulture(fitting, cultureId, i => i.Culture?.StringId))
            pool.Add(item);
        return pool;
    }

    public IReadOnlyList<string> PrizeChoices(string? cultureId, string advertisedItemId, int? advertisedTierIndex, string seedKey)
    {
        // The alternatives come from the advertised prize's own band: a heavy prize is a big tournament's.
        var band = TournamentPrizeRules.AdvertisedBand(_armourGate.GetClass(advertisedItemId), advertisedTierIndex);
        var names = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [advertisedItemId] = Game.Current?.ObjectManager?.GetObject<ItemObject>(advertisedItemId)?.Name?.ToString(),
        };
        foreach (var item in BuildPrizePool(cultureId, band))
            names[item.StringId] = item.Name?.ToString();
        return TournamentPrizeRules.PickChoices(names.Keys, advertisedItemId, seedKey,
            id => names.TryGetValue(id, out var name) ? name : null);
    }

    public int RenownReward(int vanillaRenown, string? townId, string? winnerCultureId) =>
        _rewards.RenownReward(vanillaRenown, townId, winnerCultureId);

    public int InfluenceReward(int vanillaInfluence, string? townId, string? winnerCultureId,
        string? winnerKingdomId, string? townKingdomId) =>
        _rewards.InfluenceReward(vanillaInfluence, townId, winnerCultureId, winnerKingdomId, townKingdomId);

    public string? ArmourDummyId(string? participantCultureId, bool inTournament)
    {
        if (inTournament)
            return null;
        return string.IsNullOrEmpty(participantCultureId)
            ? "gear_practice_dummy_empire"
            : $"gear_practice_dummy_{participantCultureId}";
    }

    public bool ShouldDismountInTournament(int raceId)
    {
        // Validate-before-lookup: GetRaceNameFromId returns "human" as a fallback for unknown ids
        // (see .claude/rules/csharp-architecture.md "Validate Before Lookup"). Treat an invalid id
        // as "not dwarf" so we never strip a mount based on a coerced fallback name.
        if (!_raceManager.IsValidRaceId(raceId))
            return false;
        var name = _raceManager.GetRaceNameFromId(raceId);
        return string.Equals(name, DwarfRaceName, StringComparison.OrdinalIgnoreCase);
    }
}
