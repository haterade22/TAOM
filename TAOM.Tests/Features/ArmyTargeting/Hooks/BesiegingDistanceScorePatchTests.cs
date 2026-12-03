using System;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Hooks;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.ArmyTargeting.Hooks;

[TestClass]
[TestCategory("RequiresGame")]
public class BesiegingDistanceScorePatchTests
{
    private static readonly string[] Services = { "_service", "_settings", "_reach", "_scorer", "_logger" };

    private BareMap _map = null!;
    private object?[] _before = null!;
    private IArmyTargetingService _service = null!;
    private ITargetScorer _scorer = null!;
    private Settlement _target = null!;
    private MobileParty _lord = null!;

    private static FieldInfo Field(string name) =>
        typeof(AiMilitaryBehavior_CalculateDistanceScoreForBesieging_Patch).GetField(name, BindingFlags.Static | BindingFlags.NonPublic)!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _service = Substitute.For<IArmyTargetingService>();
        _scorer = Substitute.For<ITargetScorer>();
        _scorer.SiegeTravelTerm(Arg.Any<Settlement>(), Arg.Any<MobileParty>()).Returns(0.5f);
        var settings = Substitute.For<IArmyTargetingSettingsProvider>();
        settings.EnableArmyStrategicIntelligence.Returns(true);
        settings.BorderProximityFloor.Returns(0.2f);
        _before = Array.ConvertAll(Services, name => Field(name).GetValue(null));
        object[] fakes = { _service, settings, Substitute.For<IMapReachAdapter>(), _scorer, Substitute.For<IModLogger>() };
        for (int i = 0; i < Services.Length; i++)
            Field(Services[i]).SetValue(null, fakes[i]);

        _target = Fort(ClanOf(Realm()));
        _lord = Lord(ClanOf(Realm()));
    }

    [TestCleanup]
    public void Cleanup()
    {
        for (int i = 0; i < Services.Length; i++)
            Field(Services[i]).SetValue(null, _before[i]);
        _map.Dispose();
    }

    private float After(float engineScore)
    {
        var navigation = MobileParty.NavigationType.Default;
        bool isFromPort = false, isTargetingPort = false;
        AiMilitaryBehavior_CalculateDistanceScoreForBesieging_Patch.Postfix(
            _target, _lord, ref navigation, ref engineScore, ref isFromPort, ref isTargetingPort);
        return engineScore;
    }

    [TestMethod]
    public void AReachableTarget_TakesTheTravelTerm()
    {
        Assert.AreEqual(0.4f, After(0.8f), 0.0001f);
        _service.DidNotReceive().IsInPriorityList(Arg.Any<string>(), Arg.Any<string>());
    }

    [TestMethod]
    public void ARescuedBorderTarget_TakesTheTravelTermToo()
    {
        _service.IsInPriorityList(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _service.IsWithinBorderRescueRange(Arg.Any<float>()).Returns(true);

        Assert.AreEqual(0.1f, After(0f), 0.0001f, "floor 0.2 x 0.5");
    }

    [TestMethod]
    public void ATargetTheEngineRefuses_StaysRefusedWithoutATravelQuestion()
    {
        Assert.AreEqual(0f, After(0f));
        Assert.AreEqual(-1f, After(-1f));
        Assert.IsTrue(float.IsNaN(After(float.NaN)));
        Assert.AreEqual(float.PositiveInfinity, After(float.PositiveInfinity));
        _scorer.DidNotReceive().SiegeTravelTerm(Arg.Any<Settlement>(), Arg.Any<MobileParty>());
    }
}
