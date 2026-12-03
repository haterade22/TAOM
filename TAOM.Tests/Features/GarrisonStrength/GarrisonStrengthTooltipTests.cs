using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.GarrisonStrength;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.GarrisonStrength;

/// <summary>The tooltip lines: <c>TextObject.ToString</c> needs the game's text manager, so the class loads the game assemblies.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class GarrisonStrengthTooltipTests
{
    private GarrisonStrengthService _sut = null!;

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    [TestInitialize]
    public void Setup() => _sut = Build(new GarrisonStrengthConfig { Enabled = true });

    private static GarrisonStrengthService Build(GarrisonStrengthConfig config)
    {
        var provider = Substitute.For<IGarrisonStrengthConfigProvider>();
        provider.GetConfig().Returns(config);
        return new GarrisonStrengthService(provider);
    }

    [DataTestMethod]
    [DataRow(FortTier.Standard, "Fortress garrison", 260f)]
    [DataRow(FortTier.Key, "Key fortress", 300f)]
    [DataRow(FortTier.Crown, "Crown of the realm", 370f)]
    public void ApplyLimit_NamesTheRankInItsOwnLine(FortTier tier, string name, float result)
    {
        var limit = new ExplainedNumber(200f, includeDescriptions: true);

        _sut.ApplyLimit(tier, ref limit);

        Assert.AreEqual(1, limit.GetLines().FindAll(l => l.name == name).Count, name);
        Assert.AreEqual(result, limit.ResultNumber, 0.01f);
    }

    [TestMethod]
    public void ApplyWage_AddsTheGarrisonQuartersLine()
    {
        var wage = new ExplainedNumber(100f, includeDescriptions: true);

        _sut.ApplyWage(ref wage);

        Assert.AreEqual(55f, wage.ResultNumber, 0.01f);
        Assert.AreEqual(1, wage.GetLines().FindAll(l => l.name == "Garrison quarters").Count);
    }

    [TestMethod]
    public void AddLevy_AddsTheLocalLevyLine_WithTheCount()
    {
        var change = new ExplainedNumber(0f, includeDescriptions: true);

        _sut.AddLevy(true, ref change);

        Assert.AreEqual(2f, change.ResultNumber, 0f);
        Assert.AreEqual(1, change.GetLines().FindAll(l => l.name == "Local levy" && l.number == 2f).Count);
    }
}
