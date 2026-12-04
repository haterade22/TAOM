using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.CoopInterop;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.ArmyTargeting;

[TestClass]
[TestCategory("RequiresGame")]
public class SiegeSituationTests
{
    private sealed class Sut : SiegeSituation
    {
        internal readonly List<SiegeEvent> Sieges = new();
        internal readonly HashSet<Army> Gathering = new();
        internal readonly Dictionary<Army, float> Strengths = new();
        internal readonly Dictionary<PartyBase, float> PartyStrengths = new();
        internal readonly Dictionary<MobileParty, float> Gaps = new();
        internal readonly Dictionary<Settlement, int> Walls = new();
        internal readonly Dictionary<Settlement, float> Food = new();
        internal readonly Dictionary<Settlement, float> Days = new();
        internal readonly List<(Settlement Fort, MobileParty Besieger)> Restored = new();

        internal Sut(IArmyTargetingService service, IArmyTargetingSettingsProvider settings, IPlayerControlQuery players) : base(service, settings, players) { }

        protected override List<SiegeEvent>? ActiveSieges => Sieges;
        protected override bool IsGathering(Army army) => Gathering.Contains(army);
        protected override float StrengthOf(Army army) => Strengths[army];
        protected override float StrengthOf(PartyBase party) => PartyStrengths[party];
        protected override float GapsBetween(MobileParty leader, Settlement target) => Gaps[leader];
        protected override int WallLevel(Settlement fort) => Walls.TryGetValue(fort, out int level) ? level : 0;
        protected override float FoodStocks(Settlement fort) => Food.TryGetValue(fort, out float food) ? food : 100f;
        public override float TravelDays(MobileParty party, Settlement fort) => Days[fort];
        protected override void SetLastAttacker(Settlement fort, MobileParty besieger) => Restored.Add((fort, besieger));
    }

    private BareMap _map = null!;
    private IArmyTargetingService _service = null!;
    private IArmyTargetingSettingsProvider _settings = null!;
    private IPlayerControlQuery _players = null!;
    private Sut _sut = null!;
    private Kingdom _gondor = null!;
    private Clan _owner = null!;
    private Settlement _fort = null!;
    private IFaction _mordor = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _service = Substitute.For<IArmyTargetingService>();
        _service.IsWithinDefenderSiegeReach(Arg.Any<float>()).Returns(c => c.Arg<float>() < 8.02f);
        _service.IsQualifyingReliefThreat(Arg.Any<float>(), Arg.Any<float>()).Returns(c => c.ArgAt<float>(0) > c.ArgAt<float>(1));
        _settings = Substitute.For<IArmyTargetingSettingsProvider>();
        _settings.EnableArmyStrategicIntelligence.Returns(true);
        _players = Substitute.For<IPlayerControlQuery>();
        _players.OfParty(Arg.Any<MobileParty?>()).Returns(PlayerControl.NotPlayer);
        _players.OfClan(Arg.Any<Clan?>()).Returns(PlayerControl.NotPlayer);
        _sut = new Sut(_service, _settings, _players);
        _gondor = Realm();
        _owner = ClanOf(_gondor);
        _fort = Fort(_owner);
        _mordor = EnemyOf(_gondor);
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    [TestMethod]
    public void DefenderSiegeReach_IsTheEnginesOwnCutoff()
    {
        var engine = typeof(AiMilitaryBehavior).GetField("AverageSiegeDurationAsDays", BindingFlags.Static | BindingFlags.NonPublic);

        Assert.IsNotNull(engine);
        Assert.AreEqual((float)engine.GetRawConstantValue(), ArmyTargetingService.DefenderSiegeReachDays);
    }

    private void BesiegeFort(MobileParty? leader = null) => _sut.Sieges.Add(Besiege(_fort, _mordor, leader));

    [TestMethod]
    public void NeedsReliefArmy_OwnFortUnderHostileSiege_IsTrue()
    {
        Assert.IsFalse(_sut.NeedsReliefArmy(_gondor), "no siege");

        BesiegeFort();

        Assert.IsTrue(_sut.NeedsReliefArmy(_gondor));
        Assert.IsFalse(_sut.NeedsReliefArmy(Realm()), "another realm's fort");

        _settings.EnableArmyStrategicIntelligence.Returns(false);
        Assert.IsFalse(_sut.NeedsReliefArmy(_gondor), "switched off");
    }

    [TestMethod]
    public void NeedsReliefArmy_TheOwnerClanChangesRealmDuringTheSiege_FollowsTheClan()
    {
        BesiegeFort();
        var rohan = Realm();
        _mordor.IsAtWarWith(rohan).Returns(true);

        Set(_owner, "_kingdom", rohan);

        Assert.IsFalse(_sut.NeedsReliefArmy(_gondor));
        Assert.IsTrue(_sut.NeedsReliefArmy(rohan));
    }

    [TestMethod]
    public void NeedsReliefArmy_PeaceWithTheBesieger_IsFalse()
    {
        BesiegeFort();

        _mordor.IsAtWarWith(_gondor).Returns(false);

        Assert.IsFalse(_sut.NeedsReliefArmy(_gondor));
    }

    [TestMethod]
    public void NeedsReliefArmy_ASiegeThatEnded_IsFalse()
    {
        BesiegeFort();

        _fort.SiegeEvent = null;

        Assert.IsFalse(_sut.NeedsReliefArmy(_gondor));
    }

    [TestMethod]
    public void NeedsReliefArmy_ADefenderArmyStillGathers_WaitsForIt()
    {
        BesiegeFort();
        var relief = ArmyOf(_gondor, Lord(_owner));
        _sut.Gathering.Add(relief);

        Assert.IsFalse(_sut.NeedsReliefArmy(_gondor));

        _sut.Gathering.Clear();

        Assert.IsTrue(_sut.NeedsReliefArmy(_gondor), "once it marches, another may gather");
    }

    [TestMethod]
    public void NeedsReliefArmy_ABesiegerArmyGathers_StillNeedsRelief()
    {
        BesiegeFort();
        _sut.Gathering.Add(ArmyOf(_gondor, Lord(_owner), Army.ArmyTypes.Besieger));

        Assert.IsTrue(_sut.NeedsReliefArmy(_gondor));
    }

    [TestMethod]
    public void NeedsReliefArmy_ThePlayersArmyGathers_StillNeedsRelief()
    {
        BesiegeFort();
        var player = Lord(_owner);
        Set(Campaign.Current, "MainParty", player);
        _sut.Gathering.Add(ArmyOf(_gondor, player));

        Assert.IsTrue(_sut.NeedsReliefArmy(_gondor));
    }

    [TestMethod]
    public void NearestHomeSiegeDays_ReadsTheTravelDaysToTheBesiegedFort()
    {
        var lord = Lord(_owner);
        Assert.AreEqual(float.PositiveInfinity, _sut.NearestHomeSiegeDays(lord), "no siege");

        BesiegeFort();
        _sut.Days[_fort] = 9f;
        Assert.AreEqual(9f, _sut.NearestHomeSiegeDays(lord), 0.0001f, "a fort out of reach returns its finite days; the factory decides reach");

        _sut.Days[_fort] = 4f;
        Assert.AreEqual(4f, _sut.NearestHomeSiegeDays(lord), 0.0001f);
        Assert.AreEqual(float.PositiveInfinity, _sut.NearestHomeSiegeDays(Lord(ClanOf(Realm()))), "another realm's lord");
        Assert.AreEqual(float.PositiveInfinity, _sut.NearestHomeSiegeDays(Lord(ClanOf(null))), "a lord with no kingdom");
    }

    [TestMethod]
    public void NearestHomeSiegeDays_TwoOwnBesiegedForts_ReturnsNearest()
    {
        var lord = Lord(_owner);
        Assert.AreEqual(float.PositiveInfinity, _sut.NearestHomeSiegeDays(lord), "no siege");

        var secondFort = Fort(_owner);
        BesiegeFort();
        _sut.Sieges.Add(Besiege(secondFort, _mordor));
        _sut.Days[_fort] = 4.5f;
        _sut.Days[secondFort] = 1.75f;

        Assert.AreEqual(1.75f, _sut.NearestHomeSiegeDays(lord), 0.0001f);
        Assert.AreEqual(float.PositiveInfinity, _sut.NearestHomeSiegeDays(Lord(ClanOf(null))), "a lord with no kingdom");
    }

    [TestMethod]
    public void NearestHomeSiegeDays_ForeignPeaceAndEndingSieges_AreIgnored()
    {
        var lord = Lord(_owner);
        var foreign = Fort(ClanOf(Realm()));
        _sut.Sieges.Add(Besiege(foreign, _mordor));
        _sut.Days[foreign] = 0.5f;
        var peaceFort = Fort(_owner);
        _sut.Sieges.Add(Besiege(peaceFort, Substitute.For<IFaction>()));
        _sut.Days[peaceFort] = 0.5f;
        var endingFort = Fort(_owner);
        var ending = Besiege(endingFort, _mordor);
        endingFort.SiegeEvent = null;
        _sut.Sieges.Add(ending);
        _sut.Days[endingFort] = 0.5f;
        Assert.AreEqual(float.PositiveInfinity, _sut.NearestHomeSiegeDays(lord));

        BesiegeFort();
        _sut.Days[_fort] = 3.25f;
        Assert.AreEqual(3.25f, _sut.NearestHomeSiegeDays(lord), 0.0001f);
    }

    [TestMethod]
    public void IsUnderHostileSiege_NeedsAWarBetweenTheBesiegerAndTheDefender()
    {
        Assert.IsFalse(_sut.IsUnderHostileSiege(_fort, _gondor), "no siege");

        BesiegeFort();

        Assert.IsTrue(_sut.IsUnderHostileSiege(_fort, _gondor));
        Assert.IsFalse(_sut.IsUnderHostileSiege(_fort, Realm()));
        Assert.IsFalse(_sut.IsUnderHostileSiege(_fort, null));
        Assert.IsFalse(_sut.IsUnderHostileSiege(null, _gondor));
    }

    [TestMethod]
    public void NearestReliefThreat_TakesTheNearestQualifyingArmyOfTheTargetsRealm()
    {
        var attacker = Lord(ClanOf(Realm()));
        Assert.AreEqual(float.PositiveInfinity, _sut.NearestReliefThreatInTownGaps(_fort, attacker, 1000f), "no army");

        StageArmy(strength: 1500f, gaps: 1.5f);
        StageArmy(strength: 1200f, gaps: 0.5f);
        StageArmy(strength: 900f, gaps: 0.1f);

        Assert.AreEqual(0.5f, _sut.NearestReliefThreatInTownGaps(_fort, attacker, 1000f), 0.0001f);
    }

    [TestMethod]
    public void NearestReliefThreat_LeavesOutArmiesThatCannotRelieve()
    {
        var attacker = Lord(ClanOf(Realm()));
        Set(StageArmy(1500f, 0.1f), "_armyIsDispersing", true);
        Set(StageArmy(1500f, 0.1f).LeaderParty, "IsActive", false);
        Set(StageArmy(1500f, 0.1f).LeaderParty, "_currentSettlement", _fort);
        StageArmy(1500f, float.NaN);
        var besieging = StageArmy(1500f, 0.1f).LeaderParty;
        Set(besieging, "_besiegerCamp", Besiege(Fort(ClanOf(Realm())), _gondor, besieging).BesiegerCamp);
        Set(besieging.BesiegerCamp, "SiegeEvent", Bare<SiegeEvent>());

        Assert.AreEqual(float.PositiveInfinity, _sut.NearestReliefThreatInTownGaps(_fort, attacker, 1000f));
    }

    private Army StageArmy(float strength, float gaps)
    {
        var army = ArmyOf(_gondor, Lord(_owner));
        _sut.Strengths[army] = strength;
        _sut.Gaps[army.LeaderParty] = gaps;
        return army;
    }

    private MobileParty Camper(float strength)
    {
        var lord = Lord(ClanOf(Realm()));
        _sut.PartyStrengths[lord.Party] = strength;
        return lord;
    }

    [TestMethod]
    public void BesiegerStrength_IsTheWholeCamp()
    {
        Assert.AreEqual(0f, _sut.BesiegerStrength(_fort), "no siege");

        var siege = Besiege(_fort, _mordor);
        Set(siege.BesiegerCamp, "_besiegerParties", new MBList<MobileParty> { Camper(400f), Camper(250f), Camper(50f) });

        Assert.AreEqual(700f, _sut.BesiegerStrength(_fort));
    }

    private static void StageAiSiege(Settlement fort, Kingdom besieger, out MobileParty leader)
    {
        leader = Lord(ClanOf(besieger));
        Set(leader, "IsLordParty", true);
        var component = Bare<LordPartyComponent>();
        Set(component, "_leader", Bare<Hero>());
        Set(leader, "_partyComponent", component);
        var siege = Besiege(fort, besieger, leader);
        Set(siege.BesiegerCamp, "SiegeEvent", siege);
        Set(leader, "_besiegerCamp", siege.BesiegerCamp);
    }

    [TestMethod]
    public void IsOwnAiSiegeOfOthers_MatchesOnlyAnActiveOwnAiCampThatThePartyIsNotIn()
    {
        var target = Fort(ClanOf(Realm()), castle: true);
        var arrival = Lord(_owner);
        Assert.IsFalse(_sut.IsOwnAiSiegeOfOthers(target, arrival), "no siege");

        StageAiSiege(target, Realm(), out _);
        Assert.IsFalse(_sut.IsOwnAiSiegeOfOthers(target, arrival), "another realm's siege");

        StageAiSiege(target, _gondor, out var leader);
        Assert.IsTrue(_sut.IsOwnAiSiegeOfOthers(target, arrival), "the own realm's AI camp");
        Set(arrival, "_targetSettlement", target);
        Assert.IsTrue(_sut.IsOwnAiSiegeOfOthers(target, arrival), "a party on its way is not in the siege yet");
        StageAiSiege(Fort(ClanOf(Realm())), _gondor, out var elsewhere);
        Assert.IsTrue(_sut.IsOwnAiSiegeOfOthers(target, elsewhere), "a party that besieges another fort");
        Assert.IsFalse(_sut.IsOwnAiSiegeOfOthers(target, leader), "the party in that siege");

        _players.OfParty(leader).Returns(PlayerControl.Player);
        Assert.IsFalse(_sut.IsOwnAiSiegeOfOthers(target, arrival), "a camp led by a player's party");

        _players.OfParty(leader).Returns(PlayerControl.NotPlayer);
        _players.OfClan(leader.ActualClan).Returns(PlayerControl.Player);
        Assert.IsFalse(_sut.IsOwnAiSiegeOfOthers(target, arrival), "a camp led by a clan member of a player");

        _players.OfClan(leader.ActualClan).Returns(PlayerControl.NotPlayer);
        target.SiegeEvent = null;
        Assert.IsFalse(_sut.IsOwnAiSiegeOfOthers(target, arrival), "a siege that ended");
    }

    [TestMethod]
    public void IsAiLedSiege_MatchesOnlyAnActiveAiLedCamp()
    {
        var target = Fort(ClanOf(Realm()));
        Assert.IsFalse(_sut.IsAiLedSiege(target), "no siege");

        StageAiSiege(target, _gondor, out var leader);
        Assert.IsTrue(_sut.IsAiLedSiege(target), "AI leader");

        _players.OfParty(leader).Returns(PlayerControl.Player);
        Assert.IsFalse(_sut.IsAiLedSiege(target), "player leader");

        _players.OfParty(leader).Returns(PlayerControl.NotPlayer);
        _players.OfClan(leader.ActualClan).Returns(PlayerControl.Player);
        Assert.IsFalse(_sut.IsAiLedSiege(target), "player clan leader");

        _players.OfClan(leader.ActualClan).Returns(PlayerControl.NotPlayer);
        target.SiegeEvent = null;
        Assert.IsFalse(_sut.IsAiLedSiege(target), "ended siege");
    }

    [TestMethod]
    public void GarrisonStrength_IsTheSumThatTheEngineTakesOverThePartiesInside()
    {
        var models = Bare<GameModels>();
        Set(models, "EncounterModel", new DefaultEncounterModel());
        var diplomacy = Substitute.For<DiplomacyModel>();
        diplomacy.IsAtConstantWar(Arg.Any<IFaction>(), Arg.Any<IFaction>()).Returns(true);
        Set(models, "DiplomacyModel", diplomacy);
        Set(Campaign.Current, "_gameModels", models);
        BesiegeFort();
        _sut.PartyStrengths[_fort.Party] = 0f;
        Set(_fort, "_partiesCache", new MBList<MobileParty>());
        Assert.AreEqual(0f, _sut.GarrisonStrength(_fort), "nobody inside");

        var caravan = Inside(5000f);
        Set(caravan, "IsCaravan", true);
        Set(_fort, "_partiesCache", new MBList<MobileParty> { Inside(300f), caravan, Inside(120f), Inside(80f) });

        Assert.AreEqual(500f, _sut.GarrisonStrength(_fort));
    }

    [DataTestMethod]
    [DataRow(0, 1000f)]
    [DataRow(1, 1330f)]
    [DataRow(2, 1660f)]
    [DataRow(3, 1990f)]
    public void DefenceEstimate_ScalesGarrisonStrengthByWallLevel(int walls, float expected)
    {
        _sut.Walls[_fort] = walls;

        Assert.AreEqual(expected, _sut.DefenceEstimate(_fort, 1000f), 0.01f);
    }

    [DataTestMethod]
    [DataRow(100f, 1990f, "full food keeps full wall factor 1.99")]
    [DataRow(50f, 1742.5f, "half food halves half of the wall bonus: 1.99 - 0.5 * 0.99 * 0.5")]
    [DataRow(0f, 1495f, "empty store halves the wall bonus: 1.99 - 0.5 * 0.99")]
    [DataRow(float.NaN, 1990f, "NaN food takes no reduction")]
    [DataRow(float.NegativeInfinity, 1990f, "-Inf food takes no reduction")]
    public void DefenceEstimate_LowFood_ReducesWallFactor(float food, float expected, string note)
    {
        _sut.Walls[_fort] = 3;
        _sut.Food[_fort] = food;

        Assert.AreEqual(expected, _sut.DefenceEstimate(_fort, 1000f), 0.01f, note);
    }

    private MobileParty Inside(float strength)
    {
        var party = Lord(_owner);
        _sut.PartyStrengths[party.Party] = strength;
        return party;
    }

    private Army Relief(float strength, AiBehavior behavior = AiBehavior.DefendSettlement, Settlement? target = null)
    {
        var leader = Lord(_owner);
        Set(leader, "_defaultBehavior", behavior);
        var army = ArmyOf(_gondor, leader, Army.ArmyTypes.Besieger);
        Set(army, "_aiBehaviorObject", target ?? _fort);
        _sut.Strengths[army] = strength;
        return army;
    }

    [TestMethod]
    public void ReliefOnTheWay_CountsTheArmiesThatMarchToDefendTheFort()
    {
        Relief(300f);
        Relief(200f);
        _sut.Gathering.Add(Relief(5000f, AiBehavior.GoToPoint));

        Assert.AreEqual(500f, _sut.ReliefOnTheWay(_fort, Lord(_owner)));
    }

    [TestMethod]
    public void ReliefOnTheWay_SkipsTheOwnArmyOtherTargetsAndArmiesThatDoNotCome()
    {
        var mine = Relief(5000f);
        Relief(5000f, target: Fort(_owner));
        Relief(5000f, AiBehavior.BesiegeSettlement);
        Set(Relief(5000f), "_armyIsDispersing", true);
        Set(Relief(5000f), "LeaderParty", null);

        Assert.AreEqual(0f, _sut.ReliefOnTheWay(_fort, mine.LeaderParty));
        Assert.AreEqual(0f, _sut.ReliefOnTheWay(_fort, Lord(ClanOf(null))), "a clan without a realm has no armies");
    }

    [TestMethod]
    public void RestoreLastAttacker_AfterASallyOrAReliefBattle_PutsTheCampLeaderBack()
    {
        var besieger = Lord(ClanOf(Realm()));
        BesiegeFort(besieger);
        Set(_fort, "_lastAttackerParty", Lord(_owner));
        long counted = Outcomes.Counter(SiegeSituation.LastAttackerRestoredId).Passes;

        _sut.RestoreLastAttacker(_fort);

        Assert.AreEqual(counted + 1, Outcomes.Counter(SiegeSituation.LastAttackerRestoredId).Passes);
        Assert.AreEqual(1, _sut.Restored.Count);
        Assert.AreSame(_fort, _sut.Restored[0].Fort);
        Assert.AreSame(besieger, _sut.Restored[0].Besieger);
    }

    [TestMethod]
    public void RestoreLastAttacker_NothingToRepair_WritesNothing()
    {
        _sut.RestoreLastAttacker(null);
        _sut.RestoreLastAttacker(_fort);

        var besieger = Lord(ClanOf(Realm()));
        BesiegeFort(besieger);
        Set(_fort, "_lastAttackerParty", besieger);
        _sut.RestoreLastAttacker(_fort);

        Set(_fort, "_lastAttackerParty", Lord(_owner));
        besieger.IsActive = false;
        _sut.RestoreLastAttacker(_fort);

        besieger.IsActive = true;
        _settings.EnableArmyStrategicIntelligence.Returns(false);
        _sut.RestoreLastAttacker(_fort);

        Assert.AreEqual(0, _sut.Restored.Count);
    }

    private sealed class EngineReads : SiegeSituation
    {
        internal EngineReads() : base(Substitute.For<IArmyTargetingService>(), Substitute.For<IArmyTargetingSettingsProvider>(), Substitute.For<IPlayerControlQuery>()) { }

        internal float Days(MobileParty party, Settlement fort) => TravelDays(party, fort);
        internal float Gaps(MobileParty leader, Settlement target) => GapsBetween(leader, target);
        internal bool Gathers(Army army) => IsGathering(army);
        internal float Strength(Army army) => StrengthOf(army);
        internal void Write(Settlement fort, MobileParty besieger) => SetLastAttacker(fort, besieger);
        internal int Walls(Settlement fort) => WallLevel(fort);
        internal float Food(Settlement fort) => FoodStocks(fort);
    }

    private static bool LandDistance(MobileParty.NavigationType navCapabilities, ref float __result)
    {
        __result = navCapabilities == MobileParty.NavigationType.Default ? 161.28f : float.NaN;
        return false;
    }

    private static bool Waiting(ref bool __result)
    {
        __result = true;
        return false;
    }

    private static bool Estimate(ref float __result)
    {
        __result = 950f;
        return false;
    }

    private static bool WallLevelThree(ref int __result)
    {
        __result = 3;
        return false;
    }

    private static bool FoodFifty(ref float __result)
    {
        __result = 50f;
        return false;
    }

    private static Harmony Stub(MethodBase engine, string prefix)
    {
        var harmony = new Harmony("taom.tests.siege-situation." + System.Guid.NewGuid());
        harmony.Patch(engine, prefix: new HarmonyMethod(typeof(SiegeSituationTests).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static)));
        return harmony;
    }

    [TestMethod]
    public void ArmyReads_AreTheEnginesWaitForMembersAndItsStrengthEstimate()
    {
        var army = ArmyOf(_gondor, Lord(_owner));
        var waiting = Stub(AccessTools.Method(typeof(Army), nameof(Army.IsWaitingForArmyMembers)), nameof(Waiting));
        var estimate = Stub(AccessTools.PropertyGetter(typeof(Army), nameof(Army.EstimatedStrength)), nameof(Estimate));
        try
        {
            Assert.IsTrue(new EngineReads().Gathers(army));
            Assert.AreEqual(950f, new EngineReads().Strength(army));
        }
        finally
        {
            waiting.UnpatchAll(waiting.Id);
            estimate.UnpatchAll(estimate.Id);
        }
    }

    [TestMethod]
    public void WallLevel_ReadsTownGetWallLevel_AndIsZeroWithoutATown()
    {
        var walls = Stub(AccessTools.Method(typeof(Town), nameof(Town.GetWallLevel)), nameof(WallLevelThree));
        try
        {
            Assert.AreEqual(3, new EngineReads().Walls(_fort));
            Assert.AreEqual(0, new EngineReads().Walls(Bare<Settlement>()));
        }
        finally
        {
            walls.UnpatchAll(walls.Id);
        }
    }

    [TestMethod]
    public void FoodStocks_ReadsTownFoodStocks_AndIsHundredWithoutATown()
    {
        var food = Stub(AccessTools.PropertyGetter(typeof(Fief), nameof(Fief.FoodStocks)), nameof(FoodFifty));
        try
        {
            Assert.AreEqual(50f, new EngineReads().Food(_fort), 0.0001f);
            Assert.AreEqual(100f, new EngineReads().Food(Bare<Settlement>()), 0.0001f);
        }
        finally
        {
            food.UnpatchAll(food.Id);
        }
    }

    [TestMethod]
    public void DistanceReads_DivideTheEnginesLandDistanceByTheLordSpeedAndByTheTownGap()
    {
        var harmony = Stub(
            AccessTools.Method(typeof(DistanceHelper), nameof(DistanceHelper.FindClosestDistanceFromMobilePartyToSettlement),
                new[] { typeof(MobileParty), typeof(Settlement), typeof(MobileParty.NavigationType) }),
            nameof(LandDistance));
        int hoursInDay = CampaignTime.HoursInDay;
        try
        {
            CampaignTime.HoursInDay = 24;
            Campaign.Current.EstimatedAverageLordPartySpeed = 3.36f;
            Set(Campaign.Current, "_averageDistanceBetweenClosestTwoTowns",
                new Dictionary<MobileParty.NavigationType, float> { [MobileParty.NavigationType.All] = 80.64f });
            var lord = Lord(_owner);

            Assert.AreEqual(2f, new EngineReads().Days(lord, _fort), 0.0001f);
            Assert.AreEqual(2f, new EngineReads().Gaps(lord, _fort), 0.0001f);
        }
        finally
        {
            CampaignTime.HoursInDay = hoursInDay;
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [TestMethod]
    public void SetLastAttacker_WritesTheEnginesOwnField()
    {
        var besieger = Lord(ClanOf(Realm()));
        var objects = Bare<CampaignObjectManager>();
        Set(objects, "Settlements", new MBReadOnlyList<Settlement>());
        Set(Campaign.Current, "CampaignObjectManager", objects);

        new EngineReads().Write(_fort, besieger);

        Assert.AreSame(besieger, _fort.LastAttackerParty);
    }
}
