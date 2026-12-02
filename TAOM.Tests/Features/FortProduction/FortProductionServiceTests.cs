using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TAOM.Features.FortProduction;

namespace TAOM.Tests.Features.FortProduction;

[TestClass]
[TestCategory("RequiresGame")]
public class FortProductionServiceTests
{
    private FortProductionConfig _config = null!;
    private FortProductionService _sut = null!;

    [TestInitialize]
    public void Init()
    {
        _config = new FortProductionConfig { Enabled = true, CastleVillageBonus = 0.4f, CastleMinGarrisonMen = 50 };
        var provider = Substitute.For<IFortProductionConfigProvider>();
        provider.GetConfig().Returns(_ => _config);
        _sut = new FortProductionService(provider);
    }

    private static BoundFortFacts Snap(bool castle = true, int garrison = 80, bool siege = false) =>
        new BoundFortFacts(castle, garrison, siege);

    private float Apply(BoundFortFacts s, float baseAmount = 50f)
    {
        var en = new ExplainedNumber(baseAmount);
        _sut.ApplyCastleVillageBonus(s, ref en);
        return en.ResultNumber;
    }

    [TestMethod]
    public void CastleBonus_CastleGarrisonedNotBesieged_AddsFactor()
    {
        Assert.AreEqual(70f, Apply(Snap()), 0.0001f);
    }

    [TestMethod]
    public void CastleBonus_TownBound_Unchanged()
    {
        Assert.AreEqual(50f, Apply(Snap(castle: false)), 0.0001f);
    }

    [TestMethod]
    public void CastleBonus_UnderSiege_Unchanged()
    {
        Assert.AreEqual(50f, Apply(Snap(siege: true)), 0.0001f);
    }

    [TestMethod]
    public void CastleBonus_GarrisonBelowMinimum_Unchanged()
    {
        Assert.AreEqual(50f, Apply(Snap(garrison: 49)), 0.0001f);
    }

    [TestMethod]
    public void CastleBonus_GarrisonAtMinimum_Applies()
    {
        Assert.AreEqual(70f, Apply(Snap(garrison: 50)), 0.0001f);
    }

    [TestMethod]
    public void CastleBonus_Disabled_Unchanged()
    {
        _config = new FortProductionConfig { Enabled = false, CastleVillageBonus = 0.4f, CastleMinGarrisonMen = 50 };
        Assert.AreEqual(50f, Apply(Snap()), 0.0001f);
    }

    [TestMethod]
    public void CastleBonus_WithFeatFactor_AddsNotMultiplies()
    {
        var en = new ExplainedNumber(100f);
        en.AddFactor(0.1f);
        var s = Snap();

        _sut.ApplyCastleVillageBonus(s, ref en);

        Assert.AreEqual(150f, en.ResultNumber, 0.0001f);
    }
}
