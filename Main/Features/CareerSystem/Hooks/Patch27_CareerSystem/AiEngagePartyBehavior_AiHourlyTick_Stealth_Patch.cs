using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TAOM.Core.Logging;
using TAOM.Features.CareerSystem.Domain;

namespace TAOM.Features.CareerSystem.Hooks.Patch27_CareerSystem;

/// <summary>
/// Career StealthBonus (#614): an enemy lord scores hunting a party lower when its leader holds the passive, by
/// <see cref="CareerPassiveMath.ScaleHuntScore"/>. <c>AiEngagePartyBehavior.AiHourlyTick</c> is the only producer of
/// <c>GoAroundParty</c> scores, one per candidate target, and the think params are reset before each think, so the
/// postfix scales each entry once. Runs in the hourly party tick on the main thread, so the once-only flag needs no lock;
/// the counter counts every scaled score and the detail line is built once per process.
/// </summary>
[HarmonyPatch(typeof(AiEngagePartyBehavior), "AiHourlyTick")]
[HarmonyPatchCategory("Patch27_CareerSystem")]
public static class AiEngagePartyBehavior_AiHourlyTick_Stealth_Patch
{
    internal const string CheckId = "taom.career.stealth-hunt";
    private static readonly OutcomeCounter Scaled = Outcomes.Counter(CheckId);
    private static ICareerPassiveService? _passives;
    private static bool _passWritten;

    [HarmonyPostfix]
    public static void Postfix(PartyThinkParams p)
    {
        try
        {
            var scores = p.AIBehaviorScores;
            for (int i = 0; i < scores.Count; i++)
            {
                var (data, score) = scores[i];
                if (data.AiBehavior != AiBehavior.GoAroundParty || data.Party is not MobileParty target) continue;
                var heroId = target.LeaderHero?.StringId;
                if (heroId == null) continue;

                _passives ??= IoC.Resolve<ICareerPassiveService>();
                var stealth = _passives.GetPassiveMagnitude(heroId, PassiveEffectType.StealthBonus);
                var scaled = CareerPassiveMath.ScaleHuntScore(score, stealth);
                if (scaled == score) continue;

                p.SetBehaviorScore(data, scaled);
                Scaled.Pass();
                if (_passWritten) continue;
                _passWritten = true;
                Outcomes.Pass(CheckId, "", Detail(stealth, score, scaled));
            }
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("CareerSystem", "AiEngagePartyBehavior_AiHourlyTick_Stealth_Patch.Postfix", ex);
        }
    }

    internal static string Detail(float stealth, float before, float after)
        => FormattableString.Invariant($"stealth={stealth:0.###} before={before:0.###} after={after:0.###}");
}
