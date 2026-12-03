using System.Linq;
using System.Reflection;
using HarmonyLib;
using Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Features.GarrisonStrength;
using TAOM.Features.GarrisonStrength.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.GarrisonStrength;

[TestClass]
[TestCategory("RequiresGame")]
public class GarrisonStrengthPatchTests
{
    private static readonly string[] ExpectedReaders =
    {
        "AiVisitSettlementBehavior.CalculateBeingSettlementOwnerScores",
        "ClanVariablesCampaignBehavior.UpdateClanSettlementsPaymentLimit",
        "FactionHelper.FindIdealGarrisonStrengthPerWalledCenter",
        "GarrisonTroopsCampaignBehavior.CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage",
    };

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    private static MethodInfo Target() =>
        AccessTools.Method(typeof(FactionHelper), nameof(FactionHelper.SettlementFoodPotentialEffectOnGarrisonSizeConstant));

    [TestMethod]
    public void Target_Resolves_AndIsAPublicStaticFloatOfOneSettlement()
    {
        var target = Target();

        Assert.IsNotNull(target, "FactionHelper.SettlementFoodPotentialEffectOnGarrisonSizeConstant did not resolve");
        Assert.IsTrue(target.IsStatic && target.IsPublic);
        Assert.AreEqual(typeof(float), target.ReturnType);
        CollectionAssert.AreEqual(new[] { typeof(Settlement) }, target.GetParameters().Select(p => p.ParameterType).ToArray());
    }

    [TestMethod]
    public void Postfix_ParameterNamesMatchTheTarget_AndTheResultIsByRefFloat()
    {
        var postfix = typeof(FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch).GetMethod("Postfix")!;
        var parameters = postfix.GetParameters();

        CollectionAssert.AreEqual(new[] { "settlement", "__result" }, parameters.Select(p => p.Name).ToArray());
        Assert.AreEqual(Target().GetParameters()[0].Name, parameters[0].Name);
        Assert.IsTrue(parameters[1].ParameterType.IsByRef);
        Assert.AreEqual(typeof(float), parameters[1].ParameterType.GetElementType());
        Assert.AreEqual(typeof(void), postfix.ReturnType);
    }

    [DataTestMethod]
    [DataRow(typeof(FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch))]
    [DataRow(typeof(GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch))]
    public void PatchClass_IsInTheModulesCategory_AndTheCategoryIsNumbered(System.Type patch)
    {
        var attribute = patch.GetCustomAttribute<HarmonyPatchCategory>();

        Assert.IsNotNull(attribute);
        Assert.AreEqual(GarrisonStrengthModule.PatchCategory, attribute!.info.category);
        Assert.AreEqual("Patch188_GarrisonStrength", GarrisonStrengthModule.PatchCategory);
    }

    [TestMethod]
    public void Target_HasTheFourEngineReaders_AndNoOther()
    {
        var target = Target();

        var callers = IlCallScanner.FindCallers(typeof(Settlement).Assembly, m => IlCallScanner.SameMethod(m, target), out var unreadable, out var scanned);

        Assert.AreEqual(0, unreadable.Count, string.Join("; ", unreadable));
        Assert.IsTrue(scanned > 1000, "the scan walked the engine assembly");
        Assert.AreEqual(ExpectedReaders.Length, callers.Count, string.Join("; ", callers));
        foreach (var reader in ExpectedReaders)
            Assert.IsTrue(callers.Any(c => c.Contains(reader)), reader + " is missing from: " + string.Join("; ", callers));
    }

    [TestMethod]
    public void Target_IsLargerThanTheInliningLine_SoThePatchedCopyIsTheOneThatRuns()
    {
        var il = Target().GetMethodBody()!.GetILAsByteArray()!;

        Assert.IsTrue(il.Length > 32, "IL is " + il.Length + " bytes: a body this small can be inlined into a caller compiled before the patch (lessons/harmony-il.md)");
    }

    [TestMethod]
    public void TheLordsLevel_HasThreeCallers_AllInItsOwnClass()
    {
        var target = AccessTools.Method(typeof(GarrisonTroopsCampaignBehavior), "CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage");
        Assert.IsNotNull(target);

        var callers = IlCallScanner.FindCallers(typeof(Settlement).Assembly, m => IlCallScanner.SameMethod(m, target), out var unreadable, out _);

        Assert.AreEqual(0, unreadable.Count, string.Join("; ", unreadable));
        Assert.AreEqual(3, callers.Count, string.Join("; ", callers));
        Assert.IsTrue(callers.All(c => c.Contains("GarrisonTroopsCampaignBehavior.")), string.Join("; ", callers));
    }

    [TestMethod]
    public void TheLordsWish_HasOneCaller_TheVisitThink()
    {
        var target = typeof(DefaultSettlementGarrisonModel).GetMethod("FindNumberOfTroopsToTakeFromGarrison")!.GetBaseDefinition();

        var callers = IlCallScanner.FindCallers(typeof(Settlement).Assembly, m => IlCallScanner.SameMethod(m, target), out var unreadable, out _);

        Assert.AreEqual(0, unreadable.Count, string.Join("; ", unreadable));
        Assert.AreEqual(1, callers.Count, string.Join("; ", callers));
        StringAssert.Contains(callers[0], "AiVisitSettlementBehavior.");
    }

    [TestMethod]
    public void Postfix_CallsTheWeightBoundary()
    {
        var postfix = typeof(FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch).GetMethod("Postfix")!;

        var calls = IlCallScanner.ExtractCalledMethods(postfix, postfix.GetMethodBody()!.GetILAsByteArray()!);

        Assert.IsTrue(calls.Any(c => c.DeclaringType == typeof(GarrisonWeights) && c.Name == nameof(GarrisonWeights.Scale)));
    }
}
