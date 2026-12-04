using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.CoopInterop;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.ArmyTargeting;

[TestClass]
[TestCategory("RequiresGame")]
public class TargetScoreContextFactoryTests
{
    private BareMap _map = null!;
    private IArmyTargetingService _service = null!;
    private IArmyTargetingSettingsProvider _settings = null!;
    private ISiegeSituation _sieges = null!;
    private TargetScoreContextFactory _sut = null!;
    private Settlement _target = null!;
    private MobileParty _lord = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _settings = Substitute.For<IArmyTargetingSettingsProvider>();
        _settings.EnableArmyStrategicIntelligence.Returns(true);
        _sieges = Substitute.For<ISiegeSituation>();
        _sieges.NearestHomeSiegeDays(Arg.Any<MobileParty>()).Returns(2f);
        _sieges.NearestReliefThreatInTownGaps(Arg.Any<Settlement>(), Arg.Any<MobileParty>(), Arg.Any<float>()).Returns(0.5f);
        _sieges.IsUnderHostileSiege(Arg.Any<Settlement>(), Arg.Any<IFaction>()).Returns(true);
        _service = Substitute.For<IArmyTargetingService>();
        _service.IsWithinDefenderSiegeReach(Arg.Any<float>()).Returns(c => c.Arg<float>() >= 0f && c.Arg<float>() < ArmyTargetingService.DefenderSiegeReachDays);
        _sut = new TargetScoreContextFactory(_service, _settings, _sieges);
        _target = Fort(ClanOf(Realm()));
        _lord = Lord(ClanOf(Realm()));
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    private TargetScoreContext Create(Army.ArmyTypes mission, float baseScore = 10f, MobileParty? lord = null) =>
        _sut.Create(_target, mission, lord ?? _lord, 700f, baseScore);

    [TestMethod]
    public void StrengthForVanilla_OnlyABesiegerCarriesTheFactionAggression()
    {
        ((Kingdom)_lord.MapFaction).StringId = "empire_s";
        _service.GetEffectiveStrength("empire_s", true, 700f).Returns(1400f);
        _service.GetEffectiveStrength("empire_s", false, 700f).Returns(700f);

        Assert.AreEqual(1400f, _sut.StrengthForVanilla(Army.ArmyTypes.Besieger, _lord, 700f));
        Assert.AreEqual(700f, _sut.StrengthForVanilla(Army.ArmyTypes.Defender, _lord, 700f));
        Assert.AreEqual(700f, _sut.StrengthForVanilla(Army.ArmyTypes.Raider, _lord, 700f));
    }

    [TestMethod]
    public void Create_Besieger_ReadsTheHomeSiegeAndTheReliefThreatWithTheRealStrength()
    {
        var context = Create(Army.ArmyTypes.Besieger);

        Assert.AreEqual(10f, context.BaseScore);
        Assert.IsTrue(context.HasReachableHomeSiege);
        Assert.AreEqual(0.5f, context.NearestReliefThreatInTownGaps);
        _sieges.Received(1).NearestReliefThreatInTownGaps(_target, _lord, 700f);
    }

    [TestMethod]
    public void Create_AssaultOnTheTargetRuns_ReadsNoThreatAndNoHomeSiege()
    {
        PutInBattle(_lord, _target, MapEvent.BattleTypes.Siege);

        var context = Create(Army.ArmyTypes.Besieger);

        Assert.IsFalse(context.HasReachableHomeSiege);
        Assert.AreEqual(float.PositiveInfinity, context.NearestReliefThreatInTownGaps);
        Assert.AreEqual(0, System.Linq.Enumerable.Count(_sieges.ReceivedCalls()));
    }

    [TestMethod]
    public void Create_AnotherBattleOrAnotherFort_IsNoAssaultOfTheTarget()
    {
        PutInBattle(_lord, _target, MapEvent.BattleTypes.SallyOut);
        Assert.IsTrue(Create(Army.ArmyTypes.Besieger).HasReachableHomeSiege, "a sally is no assault");

        PutInBattle(_lord, Fort(ClanOf(Realm())), MapEvent.BattleTypes.Siege);
        Assert.IsTrue(Create(Army.ArmyTypes.Besieger).HasReachableHomeSiege, "an assault on another fort");
    }

    [DataTestMethod]
    [DataRow("assault", MapEvent.BattleTypes.Siege, true)]
    [DataRow("assault", MapEvent.BattleTypes.SiegeOutside, true)]
    [DataRow("sally", MapEvent.BattleTypes.SallyOut, false)]
    [DataRow("relief", MapEvent.BattleTypes.SiegeOutside, false)]
    [DataRow("relief", MapEvent.BattleTypes.SallyOut, false)]
    [DataRow("relief", MapEvent.BattleTypes.Siege, false)]
    [DataRow("field", MapEvent.BattleTypes.FieldBattle, false)]
    public void Create_BesiegerBattleKind_FollowsComponent_WhateverLiveTypeReads(
        string component, MapEvent.BattleTypes type, bool expectedAssaulting)
    {
        var battle = PutInBattle(_lord, component == "field" ? null : _target, component, type);
        Assert.AreEqual(type, battle.EventType, "the bare battle does not have the type of this row");

        var context = Create(Army.ArmyTypes.Besieger);

        Assert.AreEqual(!expectedAssaulting, context.HasReachableHomeSiege);
        Assert.AreEqual(expectedAssaulting ? float.PositiveInfinity : 0.5f, context.NearestReliefThreatInTownGaps);
    }

    [TestMethod]
    public void Create_BattleWithoutComponent_IsNoAssault()
    {
        var battle = Bare<MapEvent>();
        var side = Bare<MapEventSide>();
        Set(side, "_mapEvent", battle);
        Set(_lord.Party, "_mapEventSide", side);

        Assert.IsTrue(Create(Army.ArmyTypes.Besieger).HasReachableHomeSiege);
    }

    [TestMethod]
    public void Create_Defender_ReadsOnlyTheSiegeOfTheTarget()
    {
        var context = Create(Army.ArmyTypes.Defender);

        Assert.IsTrue(context.IsTargetBesiegedFortification);
        Assert.IsFalse(context.HasReachableHomeSiege);
        _sieges.Received(1).IsUnderHostileSiege(_target, _lord.MapFaction);
    }

    [DataTestMethod]
    [DataRow(Army.ArmyTypes.Raider, 10f, true)]
    [DataRow(Army.ArmyTypes.Besieger, 0f, true)]
    [DataRow(Army.ArmyTypes.Besieger, float.NaN, true)]
    [DataRow(Army.ArmyTypes.Besieger, float.PositiveInfinity, true)]
    [DataRow(Army.ArmyTypes.Besieger, 10f, false)]
    [DataRow(Army.ArmyTypes.Defender, 10f, false)]
    public void Create_NothingToScale_ReadsNoSiege(Army.ArmyTypes mission, float baseScore, bool enabled)
    {
        _settings.EnableArmyStrategicIntelligence.Returns(enabled);

        Create(mission, baseScore);

        Assert.AreEqual(0, System.Linq.Enumerable.Count(_sieges.ReceivedCalls()));
    }

    [TestMethod]
    public void Create_ManyCandidatesInOneThink_ReadTheHomeSiegeOnce()
    {
        SetHour(1);
        for (int i = 0; i < 5; i++)
            Create(Army.ArmyTypes.Besieger);
        Assert.AreEqual(2f, _sut.NearestHomeSiegeDays(_lord));
        _sieges.Received(1).NearestHomeSiegeDays(_lord);

        _sieges.NearestHomeSiegeDays(Arg.Any<MobileParty>()).Returns(float.PositiveInfinity);
        SetHour(2);

        Assert.AreEqual(float.PositiveInfinity, _sut.NearestHomeSiegeDays(_lord));
        Assert.IsFalse(Create(Army.ArmyTypes.Besieger).HasReachableHomeSiege, "the next think reads again");
        _sieges.Received(2).NearestHomeSiegeDays(_lord);
    }

    [TestMethod]
    public void NearestHomeSiegeDays_SamePartyAndHour_CachesUntilTimeAdvances()
    {
        SetHour(1);
        Assert.AreEqual(2f, _sut.NearestHomeSiegeDays(_lord));
        Assert.AreEqual(2f, _sut.NearestHomeSiegeDays(_lord));
        _sieges.Received(1).NearestHomeSiegeDays(_lord);

        _sieges.NearestHomeSiegeDays(_lord).Returns(4.5f);
        SetHour(2);
        Assert.AreEqual(4.5f, _sut.NearestHomeSiegeDays(_lord));
        _sieges.Received(2).NearestHomeSiegeDays(_lord);
    }

    [TestMethod]
    public void Create_AnotherPartyInTheSameHour_ReadsItsOwnHomeSiege()
    {
        var other = Lord(ClanOf(Realm()));
        _sieges.NearestHomeSiegeDays(other).Returns(9f);
        Create(Army.ArmyTypes.Besieger);

        Assert.AreEqual(9f, _sut.NearestHomeSiegeDays(other));
        Assert.IsFalse(Create(Army.ArmyTypes.Besieger, lord: other).HasReachableHomeSiege);
    }

    [TestMethod]
    public void Reset_DropsTheRememberedHomeSiegeAndTheSpentLogLatches()
    {
        Create(Army.ArmyTypes.Besieger);

        _sut.Reset();
        Create(Army.ArmyTypes.Besieger);

        _sieges.Received(2).NearestHomeSiegeDays(_lord);
        _service.Received(1).ResetDiagnostics();
    }

    [TestMethod]
    public void Registration_ResolvesTheSiegeReadsTheFactoryAndTheScorerAsSingletons()
    {
        var container = new DryIoc.Container();
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        DryIoc.Registrator.RegisterInstance(container, paths);
        DryIoc.Registrator.RegisterInstance(container, Substitute.For<IModLogger>());
        DryIoc.Registrator.RegisterInstance(container, Substitute.For<IPlayerControlQuery>());
        DryIoc.Registrator.RegisterInstance(container, new TAOM.Features.CulturalFeats.HomelandStronghold(Substitute.For<TAOM.Features.CulturalFeats.ICulturalFeatsService>(), Substitute.For<TAOM.Features.CultureConversion.ICultureConversionStore>()));

        ArmyTargetingIoC.RegisterArmyTargetingFeature(container);

        var sieges = DryIoc.Resolver.Resolve<ISiegeSituation>(container);
        var factory = DryIoc.Resolver.Resolve<ITargetScoreContextFactory>(container);
        Assert.IsInstanceOfType(sieges, typeof(SiegeSituation));
        Assert.AreSame(sieges, DryIoc.Resolver.Resolve<ISiegeSituation>(container));
        Assert.IsInstanceOfType(factory, typeof(TargetScoreContextFactory));
        Assert.AreSame(factory, DryIoc.Resolver.Resolve<ITargetScoreContextFactory>(container));
        var scorer = DryIoc.Resolver.Resolve<ITargetScorer>(container);
        Assert.IsInstanceOfType(scorer, typeof(TargetScorer));
        Assert.AreSame(scorer, DryIoc.Resolver.Resolve<ITargetScorer>(container));
        Assert.AreSame(DryIoc.Resolver.Resolve<IFortStanding>(container), DryIoc.Resolver.Resolve<IFortStanding>(container));
    }
}
