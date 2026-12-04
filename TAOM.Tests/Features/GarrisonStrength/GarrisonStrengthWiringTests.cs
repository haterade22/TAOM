using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using DryIoc;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TAOM.Composition;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.GarrisonStrength;
using TAOM.Features.GarrisonStrength.Hooks;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.GarrisonStrength;

[TestClass]
public class GarrisonStrengthWiringTests
{
    private const string PartySizeModel = "Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs";
    private const string WageModel = "Main/Features/TroopProgression/Models/TaomPartyWageModel.cs";
    private const string GarrisonModel = "Main/Features/BattleBalance/Models/TaomSettlementGarrisonModel.cs";

    [TestMethod]
    public void FeatureModules_ListTheModuleOnce() => Assert.AreEqual(1, FeatureModules.All.OfType<GarrisonStrengthModule>().Count());

    [TestMethod]
    public void Module_IsNamedGarrisonStrength_NotParked_AppliesOneCategoryAtGameInit_AndOwnsNoSaveData()
    {
        var module = new GarrisonStrengthModule();

        Assert.AreEqual("GarrisonStrength", module.Id);
        Assert.IsNull(module.ParkedReason);
        Assert.IsFalse(module.OwnsSaveData);
        var decls = module.PatchCategories.ToList();
        CollectionAssert.AreEqual(new[] { "Patch188_GarrisonStrength" }, decls.Select(d => d.Category).ToArray());
        Assert.IsTrue(decls.All(d => d.Phase == ApplyPhase.GameInit));
        Assert.AreEqual(0, module.GameModels.Count, "the three models are TAOM's own and call GarrisonLines");
    }

    [TestMethod]
    public void Module_DeclaresTheLifecycleBehaviorOnce()
    {
        var behaviors = new GarrisonStrengthModule().CampaignBehaviors;

        Assert.AreEqual(1, behaviors.Count);
        Assert.AreEqual(typeof(GarrisonStrengthLifecycleBehavior), behaviors[0].BehaviorType);
    }

    [TestMethod]
    public void Module_RegistersTheServiceGraph_AsSingletons()
    {
        var container = Container(Substitute.For<IPathService>());

        Assert.AreSame(container.Resolve<GarrisonStrengthService>(), container.Resolve<GarrisonStrengthService>());
        Assert.AreSame(container.Resolve<GarrisonWeightTable>(), container.Resolve<GarrisonWeightTable>());
        Assert.IsNotNull(container.Resolve<IGarrisonStrengthConfigProvider>());
        Assert.IsNotNull(container.Resolve<GarrisonRankReader>());
        Assert.IsNotNull(container.Resolve<GarrisonWeights>());
        Assert.IsNotNull(container.Resolve<GarrisonModelBoundary>());
        Assert.IsTrue(container.Resolve<GarrisonStrengthService>().Enabled, "the shipped file switches the feature on");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TheBehavior_ClearsTheTableWhenItIsBuilt_ForANewCampaign()
    {
        GameAssemblies.EnsureLoaded();
        var table = new GarrisonWeightTable();
        table.Store("gondor", new Dictionary<string, float> { ["a"] = 2f });

        _ = new GarrisonStrengthLifecycleBehavior(table);

        Assert.IsFalse(table.TryWeight("gondor", "a", out _));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TheOwnerEvent_ClearsEveryRealm_BecauseAThirdRealmsFrontMovesToo()
    {
        GameAssemblies.EnsureLoaded();
        var table = new GarrisonWeightTable();
        var sut = new GarrisonStrengthLifecycleBehavior(table);
        table.Store("gondor", new Dictionary<string, float> { ["a"] = 2f });
        table.Store("rohan", new Dictionary<string, float> { ["b"] = 2f });

        sut.OnSettlementOwnerChanged(null!, false, null!, null!, null!, default);

        Assert.IsFalse(table.TryWeight("gondor", "a", out _));
        Assert.IsFalse(table.TryWeight("rohan", "b", out _));
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    [TestCategory("RequiresGame")]
    public void InitializeStatics_HandsTheLinesOutOnlyWhileTheFeatureIsOn(bool enabled)
    {
        GameAssemblies.EnsureLoaded();
        var container = Container(Substitute.For<IPathService>());
        var provider = Substitute.For<IGarrisonStrengthConfigProvider>();
        provider.GetConfig().Returns(new GarrisonStrengthConfig { Enabled = enabled });
        container.RegisterInstance(provider, IfAlreadyRegistered.Replace);
        try
        {
            new GarrisonStrengthModule().InitializeStatics(container);

            var garrison = BareMap.Bare<MobileParty>();
            BareMap.Set(garrison, "IsGarrison", true);
            Assert.AreEqual(enabled ? 55f : 100f, GarrisonLines.Wage(garrison, new ExplainedNumber(100f)).ResultNumber, 0.01f);
            Assert.AreEqual(enabled ? 40 : 99, GarrisonLines.TakeWish(99));
            Assert.AreEqual(enabled ? 1.5f / 0.55f : 1.5f, KeepFactorInThePatch(), 0.0001f);
        }
        finally
        {
            GarrisonLines.Initialize(null);
            GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch.Initialize(null, KeepFactorTranspiler.EngineFactor);
            FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch.Initialize(null);
        }
    }

    private static float KeepFactorInThePatch()
    {
        var round = AccessTools.Method(typeof(TaleWorlds.Library.MathF), "Round", new[] { typeof(float) });
        var il = new List<CodeInstruction> { new(OpCodes.Ldc_R4, 1.5f), new(OpCodes.Call, round) };
        return (float)GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch.Transpiler(il).First().operand;
    }

    private static DryIoc.Container Container(IPathService paths)
    {
        var container = new DryIoc.Container();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        container.RegisterInstance(paths);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(new TAOM.Features.CulturalFeats.HomelandStronghold(Substitute.For<TAOM.Features.CulturalFeats.ICulturalFeatsService>(), Substitute.For<TAOM.Features.CultureConversion.ICultureConversionStore>()));
        ArmyTargetingIoC.RegisterArmyTargetingFeature(container);
        new GarrisonStrengthModule().RegisterServices(container);
        return container;
    }

    [TestMethod]
    public void PartySizeModel_AddsTheRankLine_LastInTheGarrisonLimit()
    {
        var src = RepoPaths.ReadSource(PartySizeModel, stripComments: true);
        int garrison = src.IndexOf("public override ExplainedNumber CalculateGarrisonPartySizeLimit", System.StringComparison.Ordinal);
        int power = src.IndexOf("_factionPower.ApplyGarrisonLimit(settlement, ref result);", garrison, System.StringComparison.Ordinal);
        int line = src.IndexOf("GarrisonLines.Limit(settlement, ref result);", garrison, System.StringComparison.Ordinal);
        int ret = src.IndexOf("return result;", line, System.StringComparison.Ordinal);

        Assert.IsTrue(garrison >= 0 && power > garrison && line > power && ret > line, "the line follows every existing garrison line and precedes the return");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(src, @"GarrisonLines\.").Count);
    }

    [TestMethod]
    public void WageModel_WrapsTheRelief_AroundTheArgumentOfItsLastLine_AfterTheOtherReliefs()
    {
        var src = RepoPaths.ReadSource(WageModel, stripComments: true);

        StringAssert.Contains(src, "return TAOM.Features.BattleBalance.Hooks.FreeGarrisonUpkeepLine.Wage(mobileParty, TAOM.Features.GarrisonStrength.Hooks.GarrisonLines.Wage(mobileParty, result), CultureText);");
        int ai = src.IndexOf("_aiPartySize.ApplyAiWageRelief(", System.StringComparison.Ordinal);
        int power = src.IndexOf("FactionPowerWageLine.Apply(mobileParty, ref result)", System.StringComparison.Ordinal);
        int line = src.IndexOf("GarrisonLines.Wage(", System.StringComparison.Ordinal);
        Assert.IsTrue(ai >= 0 && ai < power && power < line, "the garrison relief follows the AI and faction power reliefs, and the free-upkeep line zeroes the wage last");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(src, @"GarrisonLines\.").Count);
    }

    [TestMethod]
    public void GarrisonModel_AddsTheLevy_BesideTheGrowth_BeforeTheReturn()
    {
        var src = RepoPaths.ReadSource(GarrisonModel, stripComments: true);
        int growth = src.IndexOf("result.Add(growth, GameTexts.FindText(\"str_culture\"));", System.StringComparison.Ordinal);
        int levy = src.IndexOf("GarrisonLines.Levy(settlement, ref result);", System.StringComparison.Ordinal);
        int ret = src.IndexOf("return result;", levy, System.StringComparison.Ordinal);

        Assert.IsTrue(growth >= 0 && levy > growth && ret > levy);
    }

    [TestMethod]
    public void GarrisonModel_LowersTheMenALordTakes_AroundTheBaseCall()
    {
        var src = System.Text.RegularExpressions.Regex.Replace(RepoPaths.ReadSource(GarrisonModel, stripComments: true), @"\s+", " ");

        StringAssert.Contains(src, "public override int FindNumberOfTroopsToTakeFromGarrison(MobileParty mobileParty, Settlement settlement, float defaultIdealGarrisonStrengthPerWalledCenter = 0f) => GarrisonLines.TakeWish(base.FindNumberOfTroopsToTakeFromGarrison(mobileParty, settlement, defaultIdealGarrisonStrengthPerWalledCenter));");
    }

    [DataTestMethod]
    [DataRow("Main/IoC.cs")]
    [DataRow("Main/SubModule.cs")]
    public void TheSingleOwnerFiles_NameNothingOfTheFeature(string path)
    {
        var text = RepoPaths.ReadSource(path);

        Assert.IsFalse(text.Contains("GarrisonStrength"), path + " is single-owner: the module registers through FeatureModules.cs only");
        Assert.IsFalse(text.Contains("GarrisonLines"), path);
    }

    [TestMethod]
    public void TheModels_StayAtTheirConstructors_SoSubModuleIsNotEdited()
    {
        foreach (var path in new[] { PartySizeModel, WageModel, GarrisonModel })
            Assert.IsFalse(RepoPaths.ReadSource(path, stripComments: true).Contains("IoC.Resolve<GarrisonStrength"), path);
    }

    [TestMethod]
    public void TheFeature_ResolvesNothingThroughTheLocator_SoTheServiceFilesStayInsideTheGate()
    {
        var files = RepoPaths.CSharpFiles("Main/Features/GarrisonStrength").ToList();

        Assert.IsTrue(files.Count >= 10);
        foreach (var file in files)
            Assert.IsFalse(RepoPaths.MentionsOutsideComments(file, "IoC.Resolve"), file);
    }
}
