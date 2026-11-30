using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BattleWreckages;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TAOM.Core.Logging;

namespace TAOM.Features.WreckageRecovery.Hooks;

/// <summary>
/// Patch178, #1644: the "recover troops" result of a battle site is offered only when the main party can keep enough of
/// its wounded. Postfix on the private <c>BattleWreckageCampaignBehavior.RecoverTroopsCondition(BattleWreckage)</c> (v1.5.7
/// :1025-1043): vanilla passes on any dead or wounded non-hero of the tier limit, of either side. A true answer is narrowed
/// by <see cref="WreckageRecoveryAccess.Pool"/> and <see cref="WreckageRecoveryRules.CanOffer"/>, so with fewer than two
/// recoverable wounded vanilla picks another result; a false answer stays false. Every pool entry passes vanilla's own
/// wounded test, so a postfix loses nothing a prefix would decide.
/// </summary>
[HarmonyPatchCategory(WreckageRecoveryModule.PatchCategory)]
[HarmonyPatch(typeof(BattleWreckageCampaignBehavior), "RecoverTroopsCondition")]
public static class Patch178_RecoverCondition
{
    [HarmonyPostfix]
    public static void Postfix(BattleWreckageCampaignBehavior __instance, BattleWreckage wreckage, ref bool __result)
    {
        if (!__result || !WreckageRecoveryAccess.IsReady)
            return;
        try
        {
            __result = WreckageRecoveryRules.CanOffer(WreckageRecoveryRules.Total(WreckageRecoveryAccess.Pool(__instance, wreckage)));
        }
        catch (Exception ex)
        {
            WreckageRecoveryAccess.Fault("RecoverCondition", ex, vanillaRuns: true);
        }
    }
}

/// <summary>
/// Patch178, #1644: replaces the private <c>ApplyRecoverTroopsReward()</c> (v1.5.7 :1060-1088). Vanilla draws
/// <c>GetEffectiveTroopCountToRecover(_recoverTroopCountsToAdd)</c> random elements of a list of troop types built from
/// the dead and the wounded, so the dead return and one fallen troop can return many times. This draws from the
/// recoverable wounded without replacement, gives the Medicine XP (tier x 10 a troop, as vanilla) to the party's surgeon,
/// and hands the roster to vanilla's <c>AddLootedTroop</c> with the line <see cref="WreckageRecoveryRules.Explanation"/>
/// picks. The fault boundary is in docs/reference/harmony-patch-registry.md "Patch178_WreckageRecovery".
/// </summary>
[HarmonyPatchCategory(WreckageRecoveryModule.PatchCategory)]
[HarmonyPatch(typeof(BattleWreckageCampaignBehavior), "ApplyRecoverTroopsReward")]
public static class Patch178_RecoverReward
{
    internal const string CheckId = "taom.wreckage-recovery.reward";

    [HarmonyPrefix]
    public static bool Prefix(BattleWreckageCampaignBehavior __instance)
    {
        if (!WreckageRecoveryAccess.IsReady)
            return true;
        TroopRoster roster;
        List<CharacterObject> drawn;
        Hero? surgeon;
        int pooled;
        try
        {
            var pool = WreckageRecoveryAccess.Pool(__instance, WreckageRecoveryAccess.EncounteredOf(__instance));
            pooled = WreckageRecoveryRules.Total(pool);
            var count = WreckageRecoveryAccess.EffectiveCount(__instance, WreckageRecoveryAccess.FoundCount(__instance));
            drawn = WreckageRecoveryRules.Draw(pool, count, WreckageRecoveryAccess.RandomBelow);
            surgeon = WreckageRecoveryAccess.Surgeon(MobileParty.MainParty, DefaultSkills.Medicine);
            roster = TroopRoster.CreateDummyTroopRoster();
            foreach (var troop in drawn)
                roster.AddToCounts(troop, 1, insertAtFront: false, woundedCount: 1);
        }
        catch (Exception ex)
        {
            WreckageRecoveryAccess.Fault("RecoverReward", ex, vanillaRuns: true);
            return true;
        }

        try
        {
            foreach (var troop in drawn)
                surgeon?.AddSkillXp(DefaultSkills.Medicine, troop.Tier * 10);
            if (drawn.Count > 0)
                WreckageRecoveryAccess.AddLootedTroop(__instance, roster);
            WreckageRecoveryAccess.AddExplanation(__instance, new TextObject(WreckageRecoveryRules.Explanation(drawn.Count)));
            if (drawn.Count > 0)
                Outcomes.Pass(CheckId, "", $"recovered={drawn.Count} recoverable={pooled}");
            else
                Outcomes.Skip(CheckId, "empty", $"recoverable={pooled}");
        }
        catch (Exception ex)
        {
            WreckageRecoveryAccess.Fault("RecoverRewardApply", ex, vanillaRuns: false);
        }

        return false;
    }
}

/// <summary>
/// Patch178, #1644: postfix on the private <c>game_menu_recover_troops_decision_init(MenuCallbackArgs)</c> (v1.5.7
/// :1138-1159). Vanilla's text names "the party member with the highest skill in medicine"; the count now comes from the
/// party's surgeon, so this rewrites <c>RECOVER_TROOPS_TEXT</c> to name the surgeon, with vanilla's other variables.
/// </summary>
[HarmonyPatchCategory(WreckageRecoveryModule.PatchCategory)]
[HarmonyPatch(typeof(BattleWreckageCampaignBehavior), "game_menu_recover_troops_decision_init")]
public static class Patch178_RecoverMenuText
{
    [HarmonyPostfix]
    public static void Postfix(BattleWreckageCampaignBehavior __instance)
    {
        if (!WreckageRecoveryAccess.IsReady)
            return;
        try
        {
            var found = WreckageRecoveryAccess.FoundCount(__instance);
            var effective = WreckageRecoveryAccess.EffectiveCount(__instance, found);
            var surgeon = WreckageRecoveryAccess.Surgeon(MobileParty.MainParty, DefaultSkills.Medicine);
            var isYou = surgeon == null || surgeon == Hero.MainHero;
            var text = effective == found
                ? new TextObject(isYou
                    ? "{=taom_wreckage_recover_all_you}You found {TOTAL_WOUNDED_COUNT} wounded survivors of the battle. As your party's surgeon, you believe that all of them can be saved. Treating them will take {RECOVER_DURATION_HOURS} more hours. Or, you can focus on gathering loot."
                    : "{=taom_wreckage_recover_all_surgeon}You found {TOTAL_WOUNDED_COUNT} wounded survivors of the battle. As your party's surgeon, {SURGEON} believes that all of them can be saved. Treating them will take {RECOVER_DURATION_HOURS} more hours. Or, you can focus on gathering loot.")
                : new TextObject(isYou
                    ? "{=taom_wreckage_recover_only_you}You found {TOTAL_WOUNDED_COUNT} wounded survivors of the battle. As your party's surgeon, you believe that only {EFFECTIVE_COUNT} can be saved. Treating them will take {RECOVER_DURATION_HOURS} more hours. Or, you can focus on gathering loot."
                    : "{=taom_wreckage_recover_only_surgeon}You found {TOTAL_WOUNDED_COUNT} wounded survivors of the battle. As your party's surgeon, {SURGEON} believes that only {EFFECTIVE_COUNT} can be saved. Treating them will take {RECOVER_DURATION_HOURS} more hours. Or, you can focus on gathering loot.");
            text.SetTextVariable("TOTAL_WOUNDED_COUNT", found);
            text.SetTextVariable("EFFECTIVE_COUNT", effective);
            text.SetTextVariable("RECOVER_DURATION_HOURS", (int)WreckageRecoveryAccess.RequiredDuration(__instance).ToHours);
            if (!isYou)
                text.SetTextVariable("SURGEON", surgeon!.Name);
            GameTexts.SetVariable("RECOVER_TROOPS_TEXT", text);
        }
        catch (Exception ex)
        {
            WreckageRecoveryAccess.Fault("RecoverMenuText", ex, vanillaRuns: true);
        }
    }
}
