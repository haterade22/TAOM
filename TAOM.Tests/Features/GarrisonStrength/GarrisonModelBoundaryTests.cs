using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.CulturalFeats;
using TAOM.Features.GarrisonStrength;
using TAOM.Features.GarrisonStrength.Hooks;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.GarrisonStrength;

/// <summary>What the three model lines do for a party or a fort: the wage line leaves every party but a garrison alone, and the limit line reads the rank.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class GarrisonModelBoundaryTests
{
    private GarrisonStrengthConfig _config = null!;
    private GarrisonModelBoundary _sut = null!;

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    [TestInitialize]
    public void Setup()
    {
        _config = new GarrisonStrengthConfig { Enabled = true };
        var targeting = Substitute.For<IArmyTargetingConfigProvider>();
        targeting.GetConfig().Returns(new ArmyTargetingConfig());
        var forts = Substitute.For<IFortValueProvider>();
        forts.Get(Arg.Any<string?>()).Returns(FortValue.Unknown);
        var ladder = new TargetLadderService(targeting, forts);
        var provider = Substitute.For<IGarrisonStrengthConfigProvider>();
        provider.GetConfig().Returns(_config);
        _sut = new GarrisonModelBoundary(new GarrisonStrengthService(provider), new GarrisonRankReader(ladder));
    }

    [TestCleanup]
    public void Cleanup() => GarrisonLines.Initialize(null);

    private static MobileParty Party(bool garrison)
    {
        var party = Bare<MobileParty>();
        Set(party, "IsGarrison", garrison);
        return party;
    }

    [TestMethod]
    public void ApplyWage_AGarrison_GetsTheRelief()
    {
        var result = _sut.ApplyWage(Party(garrison: true), new ExplainedNumber(100f));

        Assert.AreEqual(55f, result.ResultNumber, 0.01f);
    }

    [TestMethod]
    public void ApplyWage_AnyPartyThatIsNotAGarrison_IsLeftAlone()
    {
        var wage = new ExplainedNumber(100f);
        wage.AddFactor(-0.1f);

        var result = _sut.ApplyWage(Party(garrison: false), wage);

        Assert.AreEqual(90f, result.ResultNumber, 0.01f);
        Assert.AreEqual(-0.1f, result.SumOfFactors, 0.0001f);
    }

    [TestMethod]
    public void ApplyWage_NoParty_IsLeftAlone() => Assert.AreEqual(100f, _sut.ApplyWage(null, new ExplainedNumber(100f)).ResultNumber, 0f);

    [TestMethod]
    public void ApplyWage_AnEreborGarrison_PaysThirtyPercent()
    {
        var wage = new ExplainedNumber(100f);
        wage.AddFactor(-0.25f);

        Assert.AreEqual(30f, _sut.ApplyWage(Party(garrison: true), wage).ResultNumber, 0.01f);
    }

    [TestMethod]
    public void ApplyLimit_NoFort_IsLeftAlone()
    {
        var limit = new ExplainedNumber(200f);

        _sut.ApplyLimit(null, ref limit);

        Assert.AreEqual(200f, limit.ResultNumber, 0f);
    }

    [TestMethod]
    public void ApplyLimit_AStandardFort_GetsTheStandardFactor()
    {
        using var map = new BareMap();
        var fort = Fort(ClanOf(Realm()), castle: true);
        var limit = new ExplainedNumber(200f);

        _sut.ApplyLimit(fort, ref limit);

        Assert.AreEqual(260f, limit.ResultNumber, 0.01f);
    }

    [TestMethod]
    public void ApplyLimit_TheOnlyFortOfARealm_KeepsItsOwnRank_SoASecondFortSendsNoManHome()
    {
        using var map = new BareMap();
        var realm = Realm();
        var fort = Fort(ClanOf(realm), castle: true);
        Set(realm, "_fiefsCache", new MBList<Town> { fort.Town });
        var limit = new ExplainedNumber(200f);

        _sut.ApplyLimit(fort, ref limit);

        Assert.AreEqual(260f, limit.ResultNumber, 0.01f);
    }

    [TestMethod]
    public void Lines_BeforeAnyInitialize_ChangeNothing()
    {
        GarrisonLines.Initialize(null);
        var limit = new ExplainedNumber(200f);
        var change = new ExplainedNumber(0f);

        GarrisonLines.Limit(null, ref limit);
        GarrisonLines.Levy(null, ref change);

        Assert.AreEqual(200f, limit.ResultNumber, 0f);
        Assert.AreEqual(0f, change.ResultNumber, 0f);
        Assert.AreEqual(100f, GarrisonLines.Wage(Party(garrison: true), new ExplainedNumber(100f)).ResultNumber, 0f);
        Assert.AreEqual(40, GarrisonLines.TakeWish(40));
    }

    [TestMethod]
    public void Lines_AfterInitialize_ReachTheBoundary()
    {
        GarrisonLines.Initialize(_sut);

        Assert.AreEqual(55f, GarrisonLines.Wage(Party(garrison: true), new ExplainedNumber(100f)).ResultNumber, 0.01f);
        Assert.AreEqual(100f, GarrisonLines.Wage(Party(garrison: false), new ExplainedNumber(100f)).ResultNumber, 0f);
        Assert.AreEqual(40, GarrisonLines.TakeWish(99));
    }

    /// <summary>A fort with a garrison of <paramref name="men"/> of 500 places (or none), and the food change the model gives.</summary>
    private static Settlement LevyFort(bool castle, int? men, float foodChange)
    {
        var fort = Fort(ClanOf(Realm()), castle);
        fort.Town.GarrisonAutoRecruitmentIsEnabled = true;
        if (men != null)
        {
            var party = Lord(ClanOf(null));
            var roster = Bare<TroopRoster>();
            Set(roster, "_totalRegulars", men);
            Set(party.Party, "MemberRoster", roster);
            Set(party.Party, "_cachedPartyMemberSizeLimit", 500);
            var garrison = Bare<GarrisonPartyComponent>();
            Set(garrison, "MobileParty", party);
            fort.Town.GarrisonPartyComponent = garrison;
        }

        var food = Substitute.For<SettlementFoodModel>();
        food.CalculateTownFoodStocksChange(fort.Town, Arg.Any<bool>(), Arg.Any<bool>()).Returns(new ExplainedNumber(foodChange));
        var size = Substitute.For<PartySizeLimitModel>();
        size.CalculateGarrisonPartySizeLimit(fort, Arg.Any<bool>()).Returns(new ExplainedNumber(500f));
        var models = Bare<GameModels>();
        Set(models, "SettlementFoodModel", food);
        Set(models, "PartySizeLimitModel", size);
        Set(Campaign.Current, "_gameModels", models);
        return fort;
    }

    private float Levy(Settlement fort)
    {
        var change = new ExplainedNumber(2f);
        _sut.ApplyLevy(fort, ref change);
        Assert.AreEqual(change.ResultNumber > 2f, _sut.LevyIsOpen(fort), "the levy comes exactly while it is open");
        return change.ResultNumber - 2f;
    }

    [DataTestMethod]
    [DataRow(true, 299, 3f, 1f, "a castle under 60 percent")]
    [DataRow(false, 299, 3f, 2f, "a town under 60 percent")]
    [DataRow(false, null, 3f, 2f, "a town with no garrison yet")]
    [DataRow(true, null, 3f, 1f, "a castle with no garrison yet")]
    [DataRow(false, 300, 3f, 0f, "at the share")]
    [DataRow(false, 299, 0f, 0f, "no food surplus")]
    [DataRow(false, 299, -2f, 0f, "hunger")]
    public void ApplyLevy_AStagedFort_GetsItsMen_WhileItIsShortOfMenAndFed(bool castle, int? men, float food, float expected, string note)
    {
        using var map = new BareMap();

        Assert.AreEqual(expected, Levy(LevyFort(castle, men, food)), 0f, note);
    }

    [TestMethod]
    public void ApplyLevy_RecruitmentSwitchedOff_AddsNothing()
    {
        using var map = new BareMap();
        var fort = LevyFort(castle: false, men: 100, foodChange: 3f);
        fort.Town.GarrisonAutoRecruitmentIsEnabled = false;

        Assert.AreEqual(0f, Levy(fort), 0f);
    }

    [TestMethod]
    public void ApplyLevy_AFullGarrison_NeverAsksTheFoodModel()
    {
        using var map = new BareMap();

        Levy(LevyFort(castle: false, men: 450, foodChange: 3f));

        Campaign.Current.Models.SettlementFoodModel.DidNotReceive().CalculateTownFoodStocksChange(Arg.Any<Town>(), Arg.Any<bool>(), Arg.Any<bool>());
    }

    [DataTestMethod]
    [DataRow(1f, 299, true, 1f, "the trait adds its man with the feature off")]
    [DataRow(1f, 300, true, 0f, "at the share")]
    [DataRow(1f, 299, false, 0f, "recruitment switched off")]
    [DataRow(0f, 299, true, 0f, "a culture without the trait")]
    public void MusterLine_AStagedFort_GetsItsManThroughTheSameLevyRule(float bonus, int men, bool auto, float expected, string note)
    {
        using var map = new BareMap();
        _config.Enabled = false;
        var fort = LevyFort(castle: true, men: men, foodChange: 3f);
        fort.Town.GarrisonAutoRecruitmentIsEnabled = auto;
        var feats = Substitute.For<ICulturalFeatsService>();
        feats.GarrisonMusterBonus(Arg.Any<ICultureFeatAdapter?>()).Returns(bonus);
        var change = new ExplainedNumber(2f);

        new GarrisonMusterLine(feats, _sut).Apply(fort, ref change);

        Assert.AreEqual(2f + expected, change.ResultNumber, 0f, note);
    }

    [TestMethod]
    public void ApplyLevy_NoSettlementOrNoTown_AddsNothing()
    {
        var change = new ExplainedNumber(0f);

        _sut.ApplyLevy(null, ref change);
        _sut.ApplyLevy(Bare<Settlement>(), ref change);

        Assert.AreEqual(0f, change.ResultNumber, 0f);
    }
}
