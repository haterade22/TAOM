using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.SaveSystem;

namespace TAOM.Adapters;

/// <summary>
/// Engine side of the save filter (#1713), v1.5.7. <c>FactionManager._stances</c> is the only holder of the links: no clan, kingdom or
/// behavior keeps one. The two fields and one value are private, so they are reached by name (gated by ReflectionSiteBindingTests).
/// </summary>
internal sealed class StanceStoreAdapter : IStanceStoreAdapter
{
    /// <summary>The members of <c>StanceLink</c> the engine saves, all of them read by <see cref="IStanceView"/>.</summary>
    internal static readonly string[] KnownMembers =
    {
        "_stanceType", "BehaviorPriority", "_warStartDate", "_peaceDeclarationDate", "_troopCasualties1", "_troopCasualties2",
        "ShipCasualties1", "ShipCasualties2", "_successfulSieges1", "_successfulSieges2", "_successfulRaids1", "_successfulRaids2",
        "_totalTributePaidFrom1To2", "_dailyTributeFrom1To2", "_dailyTributeInstallments", "_successfulTownSieges1", "_successfulTownSieges2",
        "Faction1", "Faction2",
    };

    private static readonly FieldInfo? Stances = AccessTools.Field(typeof(FactionManager), "_stances");
    private static readonly FieldInfo? Links = AccessTools.Field(AccessTools.TypeByName("TaleWorlds.CampaignSystem.FactionManagerStancesData"), "_stances");
    private static readonly FieldInfo? DailyTribute = AccessTools.Field(typeof(StanceLink), "_dailyTributeFrom1To2");
    private static readonly string? BindingProblem = FindProblem(Stances, Links, DailyTribute, SavedMembers(typeof(StanceLink)));

    private readonly AccessTools.FieldRef<StanceLink, int>? _dailyTribute =
        BindingProblem == null ? AccessTools.FieldRefAccess<StanceLink, int>(DailyTribute) : null;

    public string? Problem => BindingProblem;

    public int LinkCount => ReadTable(out _)?.Count ?? 0;

    public FilteredStances? Filter(Func<IStanceView, bool> isEmpty)
    {
        Campaign.Current?.WaitAsyncTasks();
        var table = ReadTable(out var owner);
        if (table == null)
            return null;

        var copy = new Dictionary<(IFaction, IFaction), StanceLink>();
        var view = new LinkView(_dailyTribute!, Campaign.Current!.Models.DiplomacyModel);
        foreach (var pair in table)
        {
            view.Link = pair.Value;
            if (pair.Value == null || !isEmpty(view))
                copy.Add(pair.Key, pair.Value!);
        }

        return new FilteredStances(owner!, table, copy, copy.Count, table.Count - copy.Count);
    }

    public void Install(FilteredStances stances) => Links!.SetValue(stances.Owner, stances.Copy);

    public void Restore(FilteredStances stances) => Links!.SetValue(stances.Owner, stances.Original);

    public WarStateSum ReadWarState()
    {
        Campaign.Current?.WaitAsyncTasks();
        var sum = new WarStateSum();
        var factions = Kingdom.All.Select(k => ((IFaction)k, "k:" + k.StringId)).Concat(Clan.All.Select(c => ((IFaction)c, "c:" + c.StringId)))
            .Where(f => !f.Item1.IsEliminated).ToList();
        for (int i = 0; i < factions.Count; i++)
        {
            for (int j = i + 1; j < factions.Count; j++)
                sum.Add(factions[i].Item2, factions[j].Item2, FactionManager.IsAtWarAgainstFaction(factions[i].Item1, factions[j].Item1));
        }

        return sum;
    }

    internal static string? FindProblem(FieldInfo? stances, FieldInfo? links, FieldInfo? dailyTribute, IEnumerable<string> savedMembers)
    {
        if (stances == null)
            return "FactionManager._stances is gone";
        if (links == null || links.DeclaringType != stances.FieldType)
            return "FactionManagerStancesData._stances is gone";
        if (links.FieldType != typeof(Dictionary<(IFaction, IFaction), StanceLink>))
            return "the table of links has the type " + links.FieldType;
        if (dailyTribute == null || dailyTribute.FieldType != typeof(int))
            return "StanceLink._dailyTributeFrom1To2 is gone";

        var unknown = savedMembers.Except(KnownMembers).ToList();
        return unknown.Count == 0 ? null : "a link saves members the rule does not know: " + string.Join(", ", unknown);
    }

    internal static IReadOnlyList<string> SavedMembers(Type type) =>
        type.GetMembers(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.IsDefined(typeof(SaveableFieldAttribute), false) || m.IsDefined(typeof(SaveablePropertyAttribute), false))
            .Select(m => m.Name).ToList();

    private static Dictionary<(IFaction, IFaction), StanceLink>? ReadTable(out object? owner)
    {
        owner = null;
        var manager = Campaign.Current?.FactionManager;
        if (BindingProblem != null || manager == null)
            return null;

        owner = Stances!.GetValue(manager);
        return owner == null ? null : (Dictionary<(IFaction, IFaction), StanceLink>?)Links!.GetValue(owner);
    }

    /// <summary>One object for the whole walk, moved from link to link, so 44,000 links allocate nothing.</summary>
    internal sealed class LinkView : IStanceView
    {
        private readonly AccessTools.FieldRef<StanceLink, int> _dailyTribute;
        private readonly DiplomacyModel _diplomacy;

        internal LinkView(AccessTools.FieldRef<StanceLink, int> dailyTribute, DiplomacyModel diplomacy)
        {
            _dailyTribute = dailyTribute;
            _diplomacy = diplomacy;
        }

        internal StanceLink Link { get; set; } = null!;

        public bool IsPair => Link.Faction1 != null && Link.Faction2 != null && Link.Faction1 != Link.Faction2;

        public bool BothKingdoms => Link.Faction1.IsKingdomFaction && Link.Faction2.IsKingdomFaction;

        public bool IsNeutral => Link.IsNeutral;

        public int BehaviorPriority => Link.BehaviorPriority;

        public bool HasWarStartDate => Link.WarStartDate != default;

        public bool HasPeaceDeclarationDate => Link.PeaceDeclarationDate != default;

        public int TroopCasualties1 => Link.TroopCasualties1;

        public int TroopCasualties2 => Link.TroopCasualties2;

        public int ShipCasualties1 => Link.ShipCasualties1;

        public int ShipCasualties2 => Link.ShipCasualties2;

        public int SuccessfulSieges1 => Link.SuccessfulSieges1;

        public int SuccessfulSieges2 => Link.SuccessfulSieges2;

        public int SuccessfulRaids1 => Link.SuccessfulRaids1;

        public int SuccessfulRaids2 => Link.SuccessfulRaids2;

        public int SuccessfulTownSieges1 => Link.SuccessfulTownSieges1;

        public int SuccessfulTownSieges2 => Link.SuccessfulTownSieges2;

        public int TotalTribute => Link.TotalTributePaidFrom1To2;

        public int DailyTribute => _dailyTribute(Link);

        public int DailyTributeInstallments => Link.DailyTributeInstallments;

        public bool DefaultIsWar => _diplomacy.GetDefaultDiplomaticStance(Link.Faction1, Link.Faction2) == DiplomacyModel.DiplomacyStance.War;
    }
}
