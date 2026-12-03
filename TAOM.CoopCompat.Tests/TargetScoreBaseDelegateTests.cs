using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.ArmyTargeting.Models;

namespace TAOM.CoopCompat.Tests;

/// <summary>
/// #1688: the model hands the engine's method to the scorer as a delegate, so CoopModelPatchBaseCallGateTests sees no base
/// call and lists it as reviewed. This proves the claim of that entry: a patch on the engine's method runs through the
/// delegate, whether the patch is applied before the model is built (Coop's order) or after it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TargetScoreBaseDelegateTests
{
    private const float FromThePatch = 42f;

    private sealed class PassThroughScorer : ITargetScorer
    {
        public float Score(VanillaTargetScore vanilla, Settlement target, Army.ArmyTypes missionType, MobileParty party, float ourStrength) =>
            vanilla(target, missionType, party, ourStrength);

        public float SiegeTravelTerm(Settlement target, MobileParty party) => 1f;
    }

    private static bool HandBack(ref float __result)
    {
        __result = FromThePatch;
        return false;
    }

    [DataTestMethod]
    [DataRow(false, DisplayName = "patched after the model is built")]
    [DataRow(true, DisplayName = "patched before the model is built")]
    public void APatchOnTheEnginesMethod_RunsThroughTheModelsDelegate(bool patchFirst)
    {
        var target = AccessTools.DeclaredMethod(
            typeof(DefaultTargetScoreCalculatingModel), nameof(DefaultTargetScoreCalculatingModel.GetTargetScoreForFaction));
        Assert.IsNotNull(target);
        var harmony = new Harmony("taom.tests.target-score-delegate");
        try
        {
            var model = patchFirst ? null : new TaomTargetScoreModel(new PassThroughScorer());
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(TargetScoreBaseDelegateTests), nameof(HandBack)));
            model ??= new TaomTargetScoreModel(new PassThroughScorer());

            Assert.AreEqual(FromThePatch, model.GetTargetScoreForFaction(null!, Army.ArmyTypes.Besieger, null!, 1f), 0f);
        }
        finally
        {
            harmony.Unpatch(target, HarmonyPatchType.All, harmony.Id);
        }
    }
}
