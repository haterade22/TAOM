using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Features.CulturalFeats;
using TAOM.Features.GarrisonStrength;
using TAOM.Features.TroopProgression;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.GarrisonStrength;

/// <summary>
/// The garrison traits of the kingdoms (#1688, part 3b) reach the game through four model lines and one boundary class. They run only in
/// a campaign, so each is held here as a whole statement and in its place. The trait rules are in CulturalFeatsServiceTests,
/// WageModifierServiceTests and GarrisonModelBoundaryTests.MusterLine_*.
/// </summary>
[TestClass]
public class GarrisonTraitWiringTests
{
    private const string PartySizeModel = "Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs";
    private const string WageModel = "Main/Features/TroopProgression/Models/TaomPartyWageModel.cs";
    private const string FoodModel = "Main/Features/SettlementFood/Models/TaomSettlementFoodModel.cs";
    private const string GarrisonModel = "Main/Features/BattleBalance/Models/TaomSettlementGarrisonModel.cs";
    private const string MusterLine = "Main/Features/CulturalFeats/GarrisonMusterLine.cs";
    private const string Adapter = "Main/Features/CulturalFeats/CultureFeatAdapter.cs";

    private static string Flat(string path) => Regex.Replace(RepoPaths.ReadSource(path, stripComments: true), @"\s+", " ");

    [TestMethod]
    public void PartySizeModel_AppliesTheLimitTrait_OfTheOwnersCulture_BesideTheOtherGarrisonLines()
    {
        var src = RepoPaths.ReadSource(PartySizeModel, stripComments: true);
        int garrison = src.IndexOf("public override ExplainedNumber CalculateGarrisonPartySizeLimit", System.StringComparison.Ordinal);
        int power = src.IndexOf("_factionPower.ApplyGarrisonLimit(settlement, ref result);", garrison, System.StringComparison.Ordinal);
        int trait = src.IndexOf("_feats.ApplyGarrisonLimitFeats(CultureFeatAdapter.FromOwnerOrNull(settlement), ref result);", garrison, System.StringComparison.Ordinal);
        int rank = src.IndexOf("GarrisonLines.Limit(settlement, ref result);", garrison, System.StringComparison.Ordinal);
        int ret = src.IndexOf("return result;", rank, System.StringComparison.Ordinal);

        Assert.IsTrue(garrison >= 0 && power > garrison && trait > power && rank > trait && ret > rank, "the trait line sits with the other factor lines, before the return");
        Assert.AreEqual(1, Regex.Matches(src, @"ApplyGarrisonLimitFeats").Count);
    }

    [TestMethod]
    public void TheLimitTrait_FollowsTheOwnerNotTheRealm()
    {
        StringAssert.Contains(Flat(Adapter), "public static ICultureFeatAdapter? FromOwnerOrNull(Settlement? settlement) => FromOrNull(settlement?.OwnerClan?.Culture);");
    }

    [TestMethod]
    public void WageModel_ReadsTheCostlyTrait_FromTheSameOwnerCultureAsTheOtherGarrisonFeats_AndGrowsNoLine()
    {
        var src = Flat(WageModel);

        StringAssert.Contains(src, "gondorGarrisonBonus: BonusIfHas(garrisonCulture, TaomCulturalFeats.GondorGarrisonWageFeat), costlyGarrisonBonus: BonusIfHas(garrisonCulture, TaomCulturalFeats.GarrisonCostlyFeat));");
        StringAssert.Contains(src, "var garrisonCulture = mobileParty.CurrentSettlement.Owner?.Culture;");
    }

    [TestMethod]
    public void FoodModel_AppliesTheFoodTraits_AfterTheRefund_BeforeTheSiegeRation_WithTheFreeGarrisonFlag()
    {
        var src = RepoPaths.ReadSource(FoodModel, stripComments: true);
        int refund = src.IndexOf("GarrisonUpkeep.GarrisonFoodRefund(upkeepFree, garrisonMen, NumberOfMenOnGarrisonToEatOneFood);", System.StringComparison.Ordinal);
        int trait = src.IndexOf("_feats.ApplyGarrisonFoodFeats(CultureFeatAdapter.FromOwnerOrNull(town.Settlement), upkeepFree, garrisonMen, NumberOfMenOnGarrisonToEatOneFood, ref result);", System.StringComparison.Ordinal);
        int ration = src.IndexOf("_siegeClock.ApplyRation(", System.StringComparison.Ordinal);

        Assert.IsTrue(refund >= 0 && trait > refund && ration > trait);
        StringAssert.Contains(Flat(FoodModel), "bool upkeepFree = GarrisonUpkeep.IsUpkeepFree(_battleBalanceConfig?.GetConfig()?.SiegeDefence, town.MapFaction?.Culture?.StringId);");
        StringAssert.Contains(Flat(FoodModel), "int garrisonMen = town.GarrisonParty?.Party.NumberOfAllMembers ?? 0;");
    }

    [TestMethod]
    public void GarrisonModel_AppliesTheMuster_AfterTheLevy_BeforeTheReturn_AndTakesItFromTheContainer()
    {
        var src = RepoPaths.ReadSource(GarrisonModel, stripComments: true);
        int levy = src.IndexOf("GarrisonLines.Levy(settlement, ref result);", System.StringComparison.Ordinal);
        int muster = src.IndexOf("_muster.Apply(settlement, ref result);", System.StringComparison.Ordinal);
        int ret = src.IndexOf("return result;", muster, System.StringComparison.Ordinal);

        Assert.IsTrue(levy >= 0 && muster > levy && ret > muster);
        StringAssert.Contains(src, "_muster = IoC.Resolve<GarrisonMusterLine>();");
        StringAssert.Contains(src, "public TaomSettlementGarrisonModel(IBattleBalanceConfigProvider configProvider)");
    }

    [TestMethod]
    public void MusterLine_ReadsTheTraitOfTheOwnersCulture() =>
        StringAssert.Contains(Flat(MusterLine), "_feats.GarrisonMusterBonus(CultureFeatAdapter.FromOwnerOrNull(fort));");

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void MusterLine_NoFortOrNoTown_AddsNothing()
    {
        var feats = Substitute.For<ICulturalFeatsService>();
        feats.GarrisonMusterBonus(Arg.Any<ICultureFeatAdapter?>()).Returns(1f);
        var sut = new GarrisonMusterLine(feats, new GarrisonModelBoundary(Service(), null!));
        var change = new ExplainedNumber(2f);

        sut.Apply(null, ref change);
        sut.Apply(BareMap.Bare<Settlement>(), ref change);

        Assert.AreEqual(2f, change.ResultNumber, 0f);
    }

    [TestMethod]
    public void MusterLine_NeverReadsTheFeatureSwitch_SoItWorksWithGarrisonStrengthOff()
    {
        var src = RepoPaths.ReadSource(MusterLine, stripComments: true);

        Assert.IsFalse(Regex.IsMatch(src, @"\bEnabled\b"));
        Assert.IsFalse(src.Contains("GarrisonLines"), "the lines are empty while the feature is off");
    }

    [TestMethod]
    public void TheNewLines_AreRegistered_AndSubModuleAndIoCStayUntouched()
    {
        StringAssert.Contains(Flat("Main/Features/CulturalFeats/CulturalFeatsIoC.cs"), "container.Register<GarrisonMusterLine>(Reuse.Singleton);");
        foreach (var path in new[] { "Main/IoC.cs", "Main/SubModule.cs" })
            Assert.IsFalse(RepoPaths.ReadSource(path).Contains("GarrisonMusterLine"), path);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void WageStack_EreborsCheapestGarrison_KeepsThirtyPercent_AfterTheRelief()
    {
        var wage = new ExplainedNumber(1000f, false);
        new WageModifierService(Substitute.For<ITroopCostService>())
            .ApplyWageModifiers(ref wage, new WageFeatInputs(isApplicable: true, ereborGarrisonBonus: -0.25f), WageFeatInputs.None, 0f, 0f, null);

        Service().ApplyWage(ref wage);

        Assert.AreEqual(300f, wage.ResultNumber, 0.01f);
        Assert.IsTrue(wage.ResultNumber > 0f);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void WageStack_ThePaidGuardsOfAKingdom_StillGetTheRelief()
    {
        var wage = new ExplainedNumber(1000f, false);
        new WageModifierService(Substitute.For<ITroopCostService>())
            .ApplyWageModifiers(ref wage, new WageFeatInputs(isApplicable: true, costlyGarrisonBonus: 0.15f), WageFeatInputs.None, 0f, 0f, null);

        Service().ApplyWage(ref wage);

        Assert.AreEqual(700f, wage.ResultNumber, 0.01f);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void WageStack_EveryGarrisonWageFeat_LeavesThePayAboveTheFloor()
    {
        foreach (float bonus in new[] { -0.25f, -0.2f, 0f, 0.15f })
        {
            var wage = new ExplainedNumber(1000f, false);
            new WageModifierService(Substitute.For<ITroopCostService>())
                .ApplyWageModifiers(ref wage, new WageFeatInputs(isApplicable: true, ereborGarrisonBonus: bonus), WageFeatInputs.None, 0f, 0f, null);

            Service().ApplyWage(ref wage);

            Assert.IsTrue(wage.ResultNumber >= 200f - 0.01f, "bonus " + bonus + " pays " + wage.ResultNumber);
        }
    }

    private static GarrisonStrengthService Service()
    {
        var provider = Substitute.For<IGarrisonStrengthConfigProvider>();
        provider.GetConfig().Returns(new GarrisonStrengthConfig { Enabled = true });
        return new GarrisonStrengthService(provider);
    }
}
