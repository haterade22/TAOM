using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace TAOM.Features.WreckageRecovery.Hooks;

/// <summary>
/// Patch178, #1644: transpiler on the private <c>CalculateAndShowRecoverTroopsDecision()</c> (v1.5.7 :1100-1124). Vanilla
/// rolls the survivors found with <c>MBRandom.RandomInt(min, max)</c> (2-5, 5-10 or 10-15 by wreckage size) whatever fell
/// wounded. The one call is followed by <see cref="WreckageRecoveryAccess.CapRolled"/>, so the roll, the hours and the
/// menu (whose init <c>GameMenu.SwitchToMenu</c> runs before this method returns) all see the capped count.
/// Soft-fails: with no single anchor, or on a second application, the IL is returned unchanged.
/// </summary>
[HarmonyPatchCategory(WreckageRecoveryModule.PatchCategory)]
[HarmonyPatch(typeof(BattleWreckageCampaignBehavior), "CalculateAndShowRecoverTroopsDecision")]
public static class Patch178_RecoverRollCap
{
    internal static readonly MethodInfo? Roll = AccessTools.Method(typeof(MBRandom), nameof(MBRandom.RandomInt), new[] { typeof(int), typeof(int) });
    internal static readonly MethodInfo? Cap = AccessTools.Method(typeof(WreckageRecoveryAccess), nameof(WreckageRecoveryAccess.CapRolled));

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        if (Roll == null || Cap == null)
        {
            WreckageRecoveryAccess.Degraded("RecoverRollCap", "MBRandom.RandomInt(int, int) or CapRolled did not resolve");
            return code;
        }

        if (code.Any(i => i.Calls(Cap)))
            return code;
        var at = -1;
        for (var i = 0; i < code.Count; i++)
        {
            if (!code[i].Calls(Roll))
                continue;
            if (at >= 0)
            {
                WreckageRecoveryAccess.Degraded("RecoverRollCap", "more than one MBRandom.RandomInt(int, int) call");
                return code;
            }

            at = i;
        }

        if (at < 0)
        {
            WreckageRecoveryAccess.Degraded("RecoverRollCap", "no MBRandom.RandomInt(int, int) call");
            return code;
        }

        code.Insert(at + 1, new CodeInstruction(OpCodes.Ldarg_0));
        code.Insert(at + 2, new CodeInstruction(OpCodes.Call, Cap));
        return code;
    }
}

/// <summary>
/// Patch178, #1644: transpiler on the private <c>GetEffectiveTroopCountToRecover(int)</c> (v1.5.7 :1126-1136), which every
/// count of the result reads. Its one <c>MobilePartyHelper.GetHeroWithHighestSkill(MobileParty, SkillObject)</c> call is
/// swapped in place for <see cref="WreckageRecoveryAccess.Surgeon"/>, which has the same shape, so the Medicine skill
/// that decides how many survive is the party surgeon's, as in every other healing path. The swap changes the opcode and
/// operand in place, so the instruction keeps its labels.
/// Soft-fails: with no single anchor, or a lookup that did not resolve, the IL is returned unchanged and a warning logged;
/// a second application finds its own call already present and returns the IL unchanged without a warning.
/// </summary>
[HarmonyPatchCategory(WreckageRecoveryModule.PatchCategory)]
[HarmonyPatch(typeof(BattleWreckageCampaignBehavior), "GetEffectiveTroopCountToRecover")]
public static class Patch178_RecoverSurgeon
{
    internal static readonly MethodInfo? HighestSkill = AccessTools.Method(typeof(MobilePartyHelper),
        nameof(MobilePartyHelper.GetHeroWithHighestSkill), new[] { typeof(MobileParty), typeof(SkillObject) });
    internal static readonly MethodInfo? Surgeon = AccessTools.Method(typeof(WreckageRecoveryAccess), nameof(WreckageRecoveryAccess.Surgeon));

    [HarmonyTranspiler]
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        if (HighestSkill == null || Surgeon == null)
        {
            WreckageRecoveryAccess.Degraded("RecoverSurgeon", "GetHeroWithHighestSkill or Surgeon did not resolve");
            return code;
        }

        if (code.Any(i => i.Calls(Surgeon)))
            return code;
        var hits = code.Where(i => i.Calls(HighestSkill)).ToList();
        if (hits.Count != 1)
        {
            WreckageRecoveryAccess.Degraded("RecoverSurgeon", $"{hits.Count} GetHeroWithHighestSkill calls, expected 1");
            return code;
        }

        hits[0].opcode = OpCodes.Call;
        hits[0].operand = Surgeon;
        return code;
    }
}
