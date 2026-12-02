using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Features.ArmourAcquisition.Domain;

namespace TAOM.Features.Arena;

/// <summary>The two prize lists the engine asks for: fewer than 4 heroes draw Regular, 4 or more Elite.</summary>
public enum PrizeBand
{
    Regular,
    Elite,
}

/// <summary>
/// Which items a tournament may award (docs/features/arena.md "Prize pools"). Every prize is light, medium or
/// heavy and below on the armour ladder (Mike, 2026-10-02): a small tournament awards light, medium and
/// civilian kit, a big one heavy. Elite, lord and named kit never, nor anything its XML keeps off the market
/// (the troll gear). Weapons, shields and harness carry no table class and are judged by engine tier, the
/// split the armour gate's own fallback makes (Tier4 heavy, Tier5 and Tier6 elite).
/// </summary>
public static class TournamentPrizeRules
{
    /// <summary>
    /// The regular band's junk floor for an item the class table does not list (a weapon, a shield, harness,
    /// or armour added since the table was generated). Engine Tier is Round(Tierf) - 1, so this drops Tier1 and
    /// the lower half of Tier2 (Tierf 1.5 to 2). A table piece is judged by its class and by
    /// <see cref="RegularMinTableArmourValue"/> instead.
    /// </summary>
    internal const float RegularMinTierf = 2f;

    /// <summary>
    /// The regular band's floor on <c>ItemObject.Value</c> for a piece the class table lists. The engine sorts
    /// the pool by value and a small tournament draws from a quarter of it by hero count
    /// (<c>FightTournamentGame.GetTournamentPrize</c>), so cheap armour would otherwise fill the prizes.
    /// </summary>
    internal const int RegularMinTableArmourValue = 750;

    /// <summary>The table's class when it has one, else the class the engine tier implies.</summary>
    public static ArmourClass PrizeClass(ArmourClass? tableClass, int engineTierIndex) =>
        tableClass ?? ArmourClassRules.FromEngineTier(engineTierIndex);

    /// <summary>
    /// The item's <c>is_merchandise</c> as loaded: the armour gate's record keeps it from before the gate
    /// flipped heavy and above to NotMerchandise. Without a record (a failed gate init) the live flag decides.
    /// </summary>
    public static bool XmlMerchandise(bool? recorded, bool liveNotMerchandise) =>
        recorded ?? !liveNotMerchandise;

    /// <param name="tableClass">The class table's class for the item, null when it lists none (then the engine
    /// tier implies the class and the Tierf floor applies, a NaN Tierf failing it).</param>
    /// <param name="engineTierIndex"><c>(int)ItemObject.Tier</c>, Tier1 = 0 in v1.5.3.</param>
    /// <param name="xmlMerchandise">From <see cref="XmlMerchandise"/>: a gated heavy piece is still a prize,
    /// an XML non-merchandise item never is.</param>
    /// <param name="itemValue"><c>ItemObject.Value</c>, judged only for a table piece in the regular band.</param>
    /// <param name="craftedByPlayer"><c>ItemObject.IsCraftedByPlayer</c>: a weapon smithed in this campaign is
    /// never a prize, as in vanilla's own pool (<c>DefaultTournamentModel.GetRegularRewardItems</c>).</param>
    public static bool Fits(PrizeBand band, ArmourClass? tableClass, int engineTierIndex, float tierf,
        bool xmlMerchandise, int itemValue, bool craftedByPlayer = false)
    {
        if (!xmlMerchandise || craftedByPlayer)
            return false;
        var cls = PrizeClass(tableClass, engineTierIndex);
        if (band == PrizeBand.Elite)
            return cls == ArmourClass.Heavy;
        if (cls != ArmourClass.Light && cls != ArmourClass.Medium && cls != ArmourClass.Civilian)
            return false;
        return tableClass.HasValue ? itemValue >= RegularMinTableArmourValue : tierf >= RegularMinTierf;
    }

    /// <summary>
    /// The band the alternatives at Join are drawn from, the advertised prize's own: a heavy prize is a big
    /// tournament's, so its alternatives come from the elite band, and so do an elite, lord or named prize's (a
    /// save from before the pools were capped at heavy, or vanilla's fallback list when the elite pool is empty,
    /// can advertise one; Mike, 2026-10-04). Light, medium and civilian prizes, and a prize whose engine tier is
    /// unknown (null: no tier was read), draw the regular band.
    /// </summary>
    /// <param name="tableClass">The armour gate's class for the prize, null when the table has none.</param>
    /// <param name="engineTierIndex"><c>(int)ItemObject.Tier</c> of the prize, Tier1 = 0 in v1.5.3.</param>
    public static PrizeBand AdvertisedBand(ArmourClass? tableClass, int? engineTierIndex) =>
        engineTierIndex is int tier && ArmourClassRules.IsGated(PrizeClass(tableClass, tier))
            ? PrizeBand.Elite
            : PrizeBand.Regular;

    /// <summary>How many prizes the player chooses between at Join (Mike, 2026-10-02).</summary>
    public const int ChoiceCount = 3;

    /// <summary>
    /// The prizes offered at Join: the advertised prize first, then alternatives from <paramref name="pool"/>,
    /// at most <see cref="ChoiceCount"/> in all, distinct. The draw is seeded by <paramref name="seedKey"/> (the
    /// town and the tournament's creation time) over the pool in id order, so reopening the menu, in this
    /// session or after a reload, offers the same three while the advertised prize stands: vanilla re-rolls that
    /// prize at the join menu when lords arrive or leave
    /// (<c>TournamentCampaignBehavior.game_menu_tournament_join_on_init</c>), and the alternatives follow it.
    /// No two choices share a display name from <paramref name="nameOf"/>: of the items sharing one, the lowest
    /// id stays, and none takes the advertised prize's name. An item with no name is told apart by its id.
    /// </summary>
    public static IReadOnlyList<string> PickChoices(IEnumerable<string> pool, string advertised, string seedKey,
        Func<string, string?>? nameOf = null)
    {
        string LabelOf(string id) => nameOf?.Invoke(id) is { Length: > 0 } name ? "name:" + name : "id:" + id;

        var picks = new List<string> { advertised };
        var shownLabels = new HashSet<string>(StringComparer.Ordinal) { LabelOf(advertised) };
        var candidates = pool.Where(id => !string.IsNullOrEmpty(id) && id != advertised)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .Where(id => shownLabels.Add(LabelOf(id)))
            .ToList();
        var random = new Random(StableSeed(seedKey));
        for (var i = candidates.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }
        picks.AddRange(candidates.Take(ChoiceCount - 1));
        return picks;
    }

    /// <summary>FNV-1a over the key's characters: string.GetHashCode differs between processes.</summary>
    private static int StableSeed(string key)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var c in key ?? string.Empty)
                hash = (hash ^ c) * 16777619u;
            return (int)hash;
        }
    }

    /// <summary>
    /// The town culture's share of the fitting items, in order, or every fitting item when that share is
    /// empty or the town has no culture: the engine's prize roll indexes the list unguarded
    /// (FightTournamentGame.GetTournamentPrize), so it must never be empty while anything fits.
    /// </summary>
    public static List<T> PreferCulture<T>(IReadOnlyList<T> fitting, string? cultureId, Func<T, string?> cultureOf)
    {
        if (!string.IsNullOrEmpty(cultureId))
        {
            var own = fitting.Where(item => cultureOf(item) == cultureId).ToList();
            if (own.Count > 0)
                return own;
        }
        return fitting.ToList();
    }
}
