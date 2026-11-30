using System;
using System.Collections.Generic;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BattleWreckages;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TAOM.Core.Logging;
using TAOM.Features.AlignmentDesertion;

namespace TAOM.Features.WreckageRecovery.Hooks;

/// <summary>
/// The engine boundary of Wreckage Recovery (#1644): reads a battle site's wounded into <see cref="WreckageRecoveryRules"/>,
/// asks <see cref="IDesertionRecruitGuard"/> about each troop for the main party, and reaches the private members of
/// <see cref="BattleWreckageCampaignBehavior"/> (v1.5.7) the Patch178 hooks need.
/// </summary>
internal static class WreckageRecoveryAccess
{
    internal const string Feature = "WreckageRecovery";

    private static readonly AccessTools.FieldRef<BattleWreckageCampaignBehavior, BattleWreckage> Encountered =
        AccessTools.FieldRefAccess<BattleWreckageCampaignBehavior, BattleWreckage>("_encounteredBattleWreckage");

    internal static readonly AccessTools.FieldRef<BattleWreckageCampaignBehavior, int> FoundCount =
        AccessTools.FieldRefAccess<BattleWreckageCampaignBehavior, int>("_recoverTroopCountsToAdd");

    internal static readonly AccessTools.FieldRef<BattleWreckageCampaignBehavior, CampaignTime> RequiredDuration =
        AccessTools.FieldRefAccess<BattleWreckageCampaignBehavior, CampaignTime>("_requiredInvestigationDuration");

    private static readonly Func<BattleWreckageCampaignBehavior, int> TierLimit =
        AccessTools.MethodDelegate<Func<BattleWreckageCampaignBehavior, int>>(
            AccessTools.Method(typeof(BattleWreckageCampaignBehavior), "GetRecoverTroopsTierLimit"));

    internal static readonly Func<BattleWreckageCampaignBehavior, int, int> EffectiveCount =
        AccessTools.MethodDelegate<Func<BattleWreckageCampaignBehavior, int, int>>(
            AccessTools.Method(typeof(BattleWreckageCampaignBehavior), "GetEffectiveTroopCountToRecover"));

    internal static readonly Action<BattleWreckageCampaignBehavior, TroopRoster> AddLootedTroop =
        AccessTools.MethodDelegate<Action<BattleWreckageCampaignBehavior, TroopRoster>>(
            AccessTools.Method(typeof(BattleWreckageCampaignBehavior), "AddLootedTroop"));

    internal static readonly Action<BattleWreckageCampaignBehavior, TextObject> AddExplanation =
        AccessTools.MethodDelegate<Action<BattleWreckageCampaignBehavior, TextObject>>(
            AccessTools.Method(typeof(BattleWreckageCampaignBehavior), "AddConsequenceExplanation"));

    private static IDesertionRecruitGuard? _guard;
    private static IModLogger? _logger;
    private static bool _logged;

    public static void Initialize(IDesertionRecruitGuard guard, IModLogger logger)
    {
        _guard = guard;
        _logger = logger;
    }

    internal static bool IsReady => _guard != null;

    internal static BattleWreckage? EncounteredOf(BattleWreckageCampaignBehavior behavior) => Encountered(behavior);

    /// <summary>
    /// The recoverable wounded of <paramref name="wreckage"/> for the main party; empty for a null wreckage. The dead
    /// rosters are never read. A wounded roster's <c>Number</c> is its wounded count (<c>MapEventParty</c> adds one per
    /// wounded troop, v1.5.7 <c>MapEventParty.cs:313</c>).
    /// </summary>
    internal static List<RecoverableTroop<CharacterObject>> Pool(BattleWreckageCampaignBehavior behavior, BattleWreckage? wreckage)
    {
        if (wreckage == null)
            return new List<RecoverableTroop<CharacterObject>>();
        var stacks = new List<WreckageCasualty<CharacterObject>>();
        foreach (var element in wreckage.GetTotalWoundedInBattle())
        {
            var troop = element.Character;
            if (troop == null)
                continue;
            stacks.Add(new WreckageCasualty<CharacterObject>(troop, troop.Tier, troop.IsHero, element.Number));
        }

        var party = MobileParty.MainParty?.Party;
        var guard = _guard;
        return WreckageRecoveryRules.Pool(stacks, TierLimit(behavior),
            troop => guard != null && guard.WouldDesertFromParty(party, troop));
    }

    /// <summary>
    /// The party's surgeon, as every other healing path reads it (<c>MobileParty.EffectiveSurgeon</c>: the assigned surgeon
    /// while he is in the party, else the leader). Vanilla's highest-skill helper is the fallback for a leaderless party;
    /// a null party gives null, where the helper would throw. Same shape as
    /// <c>MobilePartyHelper.GetHeroWithHighestSkill</c>, so a transpiler can swap the call.
    /// </summary>
    public static Hero? Surgeon(MobileParty? party, SkillObject skill)
        => party == null ? null : party.EffectiveSurgeon ?? MobilePartyHelper.GetHeroWithHighestSkill(party, skill);

    /// <summary>Vanilla's rolled survivor count, capped at the recoverable wounded. Called from the transpiled roll.</summary>
    public static int CapRolled(int rolled, BattleWreckageCampaignBehavior behavior)
    {
        try
        {
            if (!IsReady)
                return rolled;
            return WreckageRecoveryRules.CapFound(rolled, WreckageRecoveryRules.Total(Pool(behavior, EncounteredOf(behavior))));
        }
        catch (Exception ex)
        {
            Fault("CapRolled", ex, vanillaRuns: true);
            return rolled;
        }
    }

    internal static int RandomBelow(int n) => MBRandom.RandomInt(n);

    /// <summary>A transpiler that did not find its anchor: the patch is not applied there, and vanilla runs.</summary>
    internal static void Degraded(string site, string message)
        => _logger?.LogWarning($"[WreckageRecovery] {site}: {message}; that part keeps vanilla's behaviour");

    /// <summary>Reports a caught fault. <paramref name="vanillaRuns"/> says whether vanilla's code still runs after it.</summary>
    internal static void Fault(string site, Exception ex, bool vanillaRuns)
    {
        Outcomes.Swallowed(Feature, site, ex);
        if (_logged)
            return;
        _logged = true;
        var after = vanillaRuns ? "keeping vanilla's answer" : "vanilla skipped, the troops already granted stay";
        _logger?.LogError($"[WreckageRecovery] {site} failed, {after}: {ex}");
    }
}
