using System;
using HarmonyLib;
using TAOM.Core.Logging;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace TAOM.Features.ArmyTargeting.Hooks;

/// <summary>
/// Lets a kingdom lord who already passed <c>CanLordCreateArmy</c> inside
/// <c>AiMilitaryBehavior.AiHourlyTick</c> also score <c>Army.ArmyTypes.Defender</c> with
/// <c>WillGatherAnArmy = true</c> and gathered strength while his kingdom has a fortification under
/// hostile siege and no relief army gathers yet. Vanilla runs the gathering pass for <c>Besieger</c> only
/// (<c>AiMilitaryBehavior.cs:538-541</c>), even though <c>AiPartyThinkBehavior.cs:135-143</c> and
/// <c>AiMilitaryBehavior.cs:266</c> already support forming a <c>Defender</c> army.
/// </summary>
[HarmonyPatch(typeof(AiMilitaryBehavior), "AiHourlyTick")]
[HarmonyPatchCategory("Patch22_ArmyTargeting")]
public static class AiMilitaryBehavior_AiHourlyTick_Patch
{
    internal const string ReliefPassId = "taom.army-targeting.relief-pass";
    private static readonly OutcomeCounter ReliefPasses = Outcomes.Counter(ReliefPassId);
    private static ISiegeSituation _sieges;

    [HarmonyPostfix]
    public static void Postfix(AiMilitaryBehavior __instance, MobileParty mobileParty, PartyThinkParams p)
    {
        var members = p.PossibleArmyMembersUponArmyCreation;
        if (members == null || members.Count == 0 || mobileParty.MapFaction is not Kingdom kingdom)
            return;

        bool willGather = p.WillGatherAnArmy;
        try
        {
            _sieges ??= IoC.Resolve<ISiegeSituation>();
            if (!_sieges.NeedsReliefArmy(kingdom))
                return;

            float strength = mobileParty.GetTotalLandStrengthWithFollowers();
            for (int i = 0; i < members.Count; i++)
                strength += members[i].Party.GetCustomStrength(BattleSideEnum.Attacker, MapEvent.PowerCalculationContext.PlainBattle);

            p.WillGatherAnArmy = true;
            __instance.FindBestTargetAndItsValueForFaction(Army.ArmyTypes.Defender, p, strength);
            ReliefPasses.Pass();
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("ArmyTargeting", "AiMilitaryBehavior_AiHourlyTick_Patch.Postfix", ex);
        }
        finally
        {
            p.WillGatherAnArmy = willGather;
        }
    }
}
