using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features.FortProduction;

namespace TAOM.Tests.Features.FortProduction;

[TestClass]
public class FortProductionFactorTests
{
    private FortProductionConfig _config = null!;
    private FortProductionService _sut = null!;

    [TestInitialize]
    public void Init()
    {
        _config = new FortProductionConfig { Enabled = true, CastleVillageBonus = 0.25f, CastleMinGarrisonMen = 50 };
        var provider = Substitute.For<IFortProductionConfigProvider>();
        provider.GetConfig().Returns(_ => _config);
        _sut = new FortProductionService(provider);
    }

    [DataTestMethod]
    [DataRow(true, 80, false, 0.25f)]
    [DataRow(true, 50, false, 0.25f)]
    [DataRow(true, 49, false, 0f)]
    [DataRow(true, 80, true, 0f)]
    [DataRow(false, 80, false, 0f)]
    public void CastleBonusFactor_ByFortFacts_IsTheBonusOrZero(bool castle, int garrison, bool siege, float expected)
    {
        Assert.AreEqual(expected, _sut.CastleBonusFactor(new BoundFortFacts(castle, garrison, siege)), 0.0001f);
    }

    [TestMethod]
    public void CastleBonusFactor_ZeroBonus_AddsNoFactor()
    {
        _config = new FortProductionConfig { Enabled = true, CastleVillageBonus = 0f, CastleMinGarrisonMen = 50 };

        Assert.AreEqual(0f, _sut.CastleBonusFactor(new BoundFortFacts(true, 80, false)), 0.0001f);
    }

    [TestMethod]
    public void CastleBonusFactor_Disabled_IsZero()
    {
        _config = new FortProductionConfig { Enabled = false, CastleVillageBonus = 0.25f, CastleMinGarrisonMen = 50 };

        Assert.AreEqual(0f, _sut.CastleBonusFactor(new BoundFortFacts(true, 80, false)), 0.0001f);
    }
}
