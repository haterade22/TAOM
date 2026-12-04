using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Features.WarChronicle.Ledger;
using TAOM.Tests.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace TAOM.Tests.Features.WarChronicle.Ledger;

/// <summary>
/// Which side is the besieger in each siege battle, and which wins capture the fort. The battle's component is fixed when the
/// battle is created and says both. The battle type is not: <c>SiegeAssaultEventComponent.OnAddInvolvedParty</c> rewrites an
/// assault to <c>SiegeOutside</c> when a relief party joins it, and <c>SiegeOutsideEventComponent</c> rewrites a relief battle
/// to <c>SallyOut</c> when the garrison joins and to <c>Siege</c> when the last besieger leaves. <c>KingdomManager.SiegeCompleted</c>
/// captures on Siege, SallyOut and BlockadeSallyOutBattle with <c>isWin</c>, and a relief component never sends <c>isWin: true</c>.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class SiegeLedgerReaderTests
{
    private const MapEvent.BattleTypes Assault = MapEvent.BattleTypes.Siege;
    private const MapEvent.BattleTypes Sally = MapEvent.BattleTypes.SallyOut;
    private const MapEvent.BattleTypes Relief = MapEvent.BattleTypes.SiegeOutside;
    private const MapEvent.BattleTypes BlockadeSally = MapEvent.BattleTypes.BlockadeSallyOutBattle;

    private static MapEventComponent Component(string name, MapEvent.BattleTypes type)
    {
        switch (name)
        {
            case "assault": return Bare<SiegeAssaultEventComponent>("_eventType", type);
            case "sally": return Bare<SiegeSallyOutEventComponent>();
            case "relief": return Bare<SiegeOutsideEventComponent>("_eventType", type);
            case "blockade": return Bare<BlockadeBattleEventComponent>("_isSallyOut", type == BlockadeSally);
            case "field": return Bare<FieldBattleEventComponent>();
            default: throw new AssertFailedException(name);
        }
    }

    private static T Bare<T>(string? field = null, object? value = null)
    {
        var target = (T)FormatterServices.GetUninitializedObject(typeof(T));
        if (field != null)
            SetField(target!, field, value);
        return target;
    }

    private static void SetField(object target, string field, object? value)
    {
        var info = target.GetType().GetField(field, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(info, $"{target.GetType().Name}.{field} is gone");
        info!.SetValue(target, value);
    }

    private static MapEvent BattleOf(MapEventComponent component, BattleState state)
    {
        var mapEvent = Bare<MapEvent>("_battleState", state);
        typeof(MapEvent).GetProperty("Component")!.GetSetMethod(nonPublic: true)!.Invoke(mapEvent, new object[] { component });
        return mapEvent;
    }

    [DataTestMethod]
    [DataRow("assault", Assault, BattleState.AttackerVictory, SiegeBattleKind.Assault, true, true)]
    [DataRow("assault", Assault, BattleState.DefenderVictory, SiegeBattleKind.Assault, false, false)]
    [DataRow("assault", Relief, BattleState.AttackerVictory, SiegeBattleKind.Assault, true, false)]
    [DataRow("assault", Relief, BattleState.DefenderVictory, SiegeBattleKind.Assault, false, false)]
    [DataRow("sally", Sally, BattleState.DefenderVictory, SiegeBattleKind.Sally, true, true)]
    [DataRow("sally", Sally, BattleState.AttackerVictory, SiegeBattleKind.Sally, false, false)]
    [DataRow("relief", Relief, BattleState.DefenderVictory, SiegeBattleKind.Relief, true, false)]
    [DataRow("relief", Relief, BattleState.AttackerVictory, SiegeBattleKind.Relief, false, false)]
    [DataRow("relief", Sally, BattleState.DefenderVictory, SiegeBattleKind.Relief, true, false)]
    [DataRow("relief", Sally, BattleState.AttackerVictory, SiegeBattleKind.Relief, false, false)]
    [DataRow("relief", Assault, BattleState.DefenderVictory, SiegeBattleKind.Relief, true, false)]
    [DataRow("blockade", BlockadeSally, BattleState.DefenderVictory, SiegeBattleKind.Other, true, true)]
    [DataRow("blockade", BlockadeSally, BattleState.AttackerVictory, SiegeBattleKind.Other, false, false)]
    public void ReadBattle_KindSideAndCapture_FollowTheComponent_WhateverTheTypeSays(
        string component, MapEvent.BattleTypes type, BattleState state, SiegeBattleKind kind, bool besiegerWon, bool captures)
    {
        var battle = BattleOf(Component(component, type), state);
        Assert.AreEqual(type, battle.EventType, "the bare battle does not have the type of this row");

        var facts = SiegeLedgerReader.ReadBattle(battle);

        Assert.IsNotNull(facts);
        Assert.AreEqual((kind, besiegerWon, captures), (facts!.Battle, facts.BesiegerWon == true, facts.CapturesFort));
        Assert.IsNotNull(facts.BesiegerWon);
    }

    [DataTestMethod]
    [DataRow(BattleState.None)]
    [DataRow(BattleState.DefenderPullBack)]
    public void ReadBattle_WithoutAVictory_HasNoWinnerAndNoCapture(BattleState state)
    {
        var facts = SiegeLedgerReader.ReadBattle(BattleOf(Component("assault", Assault), state));

        Assert.IsNull(facts!.BesiegerWon);
        Assert.IsFalse(facts.CapturesFort);
    }

    [DataTestMethod]
    [DataRow("field", MapEvent.BattleTypes.FieldBattle)]
    [DataRow("blockade", MapEvent.BattleTypes.BlockadeBattle)]
    public void ReadBattle_ABattleThatIsNoSiegeBattle_IsNull(string component, MapEvent.BattleTypes type)
    {
        Assert.IsNull(SiegeLedgerReader.ReadBattle(BattleOf(Component(component, type), BattleState.AttackerVictory)));
    }

    [TestMethod]
    public void CampIsEmpty_FalseWhileAPartyIsInTheCamp_TrueAfterTheLastOneLeft()
    {
        var siege = Bare<SiegeEvent>();
        var camp = new BesiegerCamp(siege, null);
        SetField(siege, "BesiegerCamp", camp);
        var parties = (IList<MobileParty>)typeof(BesiegerCamp)
            .GetField("_besiegerParties", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(camp)!;

        parties.Add(Bare<MobileParty>());
        Assert.IsFalse(SiegeLedgerReader.CampIsEmpty(siege));

        parties.Clear();
        Assert.IsTrue(SiegeLedgerReader.CampIsEmpty(siege));
    }

    [TestMethod]
    public void ReadStartedAndReadEnded_OfAStagedSiege_ReadEachFieldFromItsOwnPlace()
    {
        using var map = new BareMap();
        InstallEncounterRules();
        var ticksPerDay = typeof(CampaignTime).GetField("TimeTicksPerDay", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previousTicksPerDay = ticksPerDay.GetValue(null);
        ticksPerDay.SetValue(null, 24000L);
        try
        {
            var (siege, parties) = StagedSiege();

            BareMap.SetHour(24);
            var started = SiegeLedgerReader.ReadStarted(siege)!;

            Assert.AreEqual(("town_X", SiegeFortKind.Town, "attackers", "holders"), (started.FortId, started.Kind, started.Besieger, started.Holder));
            Assert.AreEqual(400, started.GarrisonMen);
            Assert.AreEqual(450, started.GarrisonCap);
            Assert.AreEqual(470, started.Defenders);
            Assert.AreEqual(300f, started.CampStrength!.Value, 0.001f);
            Assert.AreEqual(130f, started.DefenderStrength!.Value, 0.001f, "the garrison (80) and the lord who fights (50); the passive lord (999) and the one out of the gate (999) do not count");
            Assert.AreEqual(1234f, started.Food!.Value, 0.001f);

            BareMap.SetHour(24 + 60);
            Assert.IsNull(SiegeLedgerReader.ReadEnded(siege), "the engine raises the end event with the parties still in the camp, and again later");

            parties.Clear();
            var ended = SiegeLedgerReader.ReadEnded(siege)!;

            Assert.AreEqual(("town_X", "attackers", "holders"), (ended.FortId, ended.Besieger, ended.Holder));
            Assert.AreEqual(400, ended.GarrisonMen);
            Assert.AreEqual(2.5f, ended.LengthDays!.Value, 0.001f);
            Assert.AreEqual(1.5f, ended.DaysStarving!.Value, 0.001f);
            Assert.AreEqual(0.375f, ended.WallsLeft!.Value, 0.001f, "the mean of the two wall sections");
        }
        finally
        {
            ticksPerDay.SetValue(null, previousTicksPerDay);
        }
    }

    [TestMethod]
    public void WallsLeft_WithoutASection_IsUnknown()
    {
        Assert.IsNull(SiegeLedgerReader.WallsLeft(null));
        Assert.IsNull(SiegeLedgerReader.WallsLeft(new List<float>()));
        Assert.AreEqual(0f, SiegeLedgerReader.WallsLeft(new List<float> { 0f, 0f }));
    }

    private static (SiegeEvent Siege, IList<MobileParty> Camp) StagedSiege()
    {
        var holders = BareMap.Realm();
        holders.StringId = "holders";
        var attackers = BareMap.Realm();
        attackers.StringId = "attackers";
        var fort = BareMap.Fort(BareMap.ClanOf(holders));
        fort.StringId = "town_X";
        fort.Town.FoodStocks = 1234f;
        BareMap.Set(fort, "_settlementWallSectionHitPointsRatioList", new MBList<float> { 0.25f, 0.5f });
        var garrison = BareMap.Bare<GarrisonPartyComponent>();
        var garrisonParty = PartyOf(400, sizeLimit: 450, strength: 80f);
        BareMap.Set(garrisonParty, "IsGarrison", true);
        BareMap.Set(garrisonParty, "_currentSettlement", fort);
        BareMap.Set(garrison, "MobileParty", garrisonParty);
        fort.Town.GarrisonPartyComponent = garrison;
        var fighter = PartyOf(30, strength: 50f);
        BareMap.Set(fighter, "Aggressiveness", 1f);
        BareMap.Set(fighter, "_currentSettlement", fort);
        var passive = PartyOf(30, strength: 999f);
        BareMap.Set(passive, "_currentSettlement", fort);
        var outside = PartyOf(30, strength: 999f);
        BareMap.Set(outside, "Aggressiveness", 1f);
        BareMap.Set(fort, "_partiesCache", new MBList<MobileParty> { garrisonParty, fighter, passive, outside });
        var militia = BareMap.Bare<MilitiaPartyComponent>();
        BareMap.Set(militia, "MobileParty", PartyOf(70));
        fort.MilitiaPartyComponent = militia;

        BareMap.SetHour(48);
        BareMap.Set(fort.Party, "_lastEatingTime", CampaignTime.Now);
        BareMap.Set(fort.Party, "_remainingFoodPercentage", -1);

        BareMap.SetHour(24);
        var siege = BareMap.Besiege(fort, attackers);
        BareMap.Set(siege.BesiegerCamp, "SiegeEvent", siege);
        BareMap.Set(siege, "SiegeStartTime", CampaignTime.Now);
        var parties = new MBList<MobileParty> { PartyOf(90, strength: 100f), PartyOf(150, strength: 200f) };
        BareMap.Set(siege.BesiegerCamp, "_besiegerParties", parties);
        return (siege, parties);
    }

    private static MobileParty PartyOf(int men, int sizeLimit = 0, float strength = 0f)
    {
        var party = BareMap.Lord(BareMap.ClanOf(null));
        var roster = BareMap.Bare<TroopRoster>();
        BareMap.Set(roster, "_totalRegulars", men);
        BareMap.Set(party.Party, "MemberRoster", roster);
        BareMap.Set(party.Party, "_cachedPartyMemberSizeLimit", sizeLimit);
        BareMap.Set(party.Party, "_cachedEstimatedStrength", strength);
        return party;
    }

    private static void InstallEncounterRules(float reliefRadius = 7.2f)
    {
        var models = BareMap.Bare<GameModels>();
        BareMap.Set(models, "EncounterModel", new DefaultEncounterModel());
        var diplomacy = Substitute.For<DiplomacyModel>();
        diplomacy.IsAtConstantWar(Arg.Any<IFaction>(), Arg.Any<IFaction>()).Returns(true);
        BareMap.Set(models, "DiplomacyModel", diplomacy);
        var aiModel = Substitute.For<MobilePartyAIModel>();
        aiModel.SettlementDefendingNearbyPartyCheckRadius.Returns(reliefRadius);
        BareMap.Set(models, "MobilePartyAIModel", aiModel);
        BareMap.Set(Campaign.Current, "_gameModels", models);
    }

    private static void WithTwentyFourHourDays(Action body)
    {
        var ticksPerDay = typeof(CampaignTime).GetField("TimeTicksPerDay", BindingFlags.Static | BindingFlags.NonPublic)!;
        var previous = ticksPerDay.GetValue(null);
        ticksPerDay.SetValue(null, 24000L);
        try
        {
            body();
        }
        finally
        {
            ticksPerDay.SetValue(null, previous);
        }
    }

    private static MapEvent StormOn(Settlement? fort)
    {
        var component = Bare<SiegeAssaultEventComponent>("_eventType", Assault);
        BareMap.Set(component, "MapEventSettlement", fort);
        return BattleOf(component, BattleState.None);
    }

    [TestMethod]
    public void ReadStorm_AnAssaultOfAStagedSiege_ReadsTheSiegeAtThatMoment()
    {
        using var map = new BareMap();
        InstallEncounterRules();
        WithTwentyFourHourDays(() =>
        {
            var (siege, _) = StagedSiege();

            BareMap.SetHour(24 + 36);
            var storm = SiegeLedgerReader.ReadStorm(StormOn(siege.BesiegedSettlement))!;

            Assert.AreEqual(("town_X", SiegeFortKind.Town, "attackers", "holders"), (storm.FortId, storm.Kind, storm.Besieger, storm.Holder));
            Assert.AreEqual(1.5f, storm.LengthDays!.Value, 0.001f);
            Assert.AreEqual(300f, storm.CampStrength!.Value, 0.001f);
            Assert.AreEqual(130f, storm.DefenderStrength!.Value, 0.001f);
            Assert.AreEqual(400, storm.GarrisonMen);
            Assert.AreEqual(1234f, storm.Food!.Value, 0.001f);
            Assert.AreEqual(0.375f, storm.WallsLeft!.Value, 0.001f);
        });
    }

    [DataTestMethod]
    [DataRow("sally", Sally)]
    [DataRow("relief", Relief)]
    [DataRow("field", MapEvent.BattleTypes.FieldBattle)]
    [DataRow("blockade", MapEvent.BattleTypes.BlockadeBattle)]
    public void ReadStorm_AnyBattleThatIsNoAssault_IsNull(string component, MapEvent.BattleTypes type)
    {
        Assert.IsNull(SiegeLedgerReader.ReadStorm(BattleOf(Component(component, type), BattleState.None)));
    }

    [TestMethod]
    public void ReadStorm_AnAssaultWhoseSettlementHasNoSiege_OrNoSettlement_IsNull()
    {
        using var map = new BareMap();

        Assert.IsNull(SiegeLedgerReader.ReadStorm(StormOn(BareMap.Fort(BareMap.ClanOf(null)))), "no siege event");
        Assert.IsNull(SiegeLedgerReader.ReadStorm(StormOn(null)));
    }

    private static MobileParty ReliefParty(Settlement fort, float strength, float fromCamp)
    {
        var party = PartyOf(50, strength: strength);
        BareMap.Set(party, "_defaultBehavior", AiBehavior.DefendSettlement);
        BareMap.Set(party, "_targetSettlement", fort);
        BareMap.Set(party, "_position", new CampaignVec2(new Vec2(10f + fromCamp, 10f), true));
        return party;
    }

    [TestMethod]
    public void ReadStorm_ReliefStrength_CountsTheHoldersDefendersBesideTheCamp()
    {
        using var map = new BareMap();
        InstallEncounterRules(reliefRadius: 8f);
        WithTwentyFourHourDays(() =>
        {
            var (siege, _) = StagedSiege();
            var fort = siege.BesiegedSettlement;
            var holders = (Kingdom)fort.MapFaction;
            BareMap.Set(siege.BesiegerCamp, "_leaderParty", ReliefParty(fort, 0f, fromCamp: 0f));
            var loneLord = ReliefParty(fort, 250f, fromCamp: 3f);
            var armyLeader = ReliefParty(fort, 80f, fromCamp: 8f);
            var member = ReliefParty(fort, 520f, fromCamp: 8f);
            BareMap.ArmyOf(holders, armyLeader);
            BareMap.Set(member, "_attachedTo", armyLeader);
            BareMap.Set(armyLeader, "_attachedParties", new MBList<MobileParty> { member });
            var forAnotherFort = ReliefParty(BareMap.Fort(BareMap.ClanOf(holders)), 1000f, fromCamp: 1f);
            var onPatrol = ReliefParty(fort, 2000f, fromCamp: 1f);
            BareMap.Set(onPatrol, "_defaultBehavior", AiBehavior.PatrolAroundPoint);
            var inactive = ReliefParty(fort, 4000f, fromCamp: 1f);
            inactive.IsActive = false;
            var tooFar = ReliefParty(fort, 8000f, fromCamp: 8.5f);
            var insideTheFort = ReliefParty(fort, 16000f, fromCamp: 1f);
            BareMap.Set(insideTheFort, "_currentSettlement", fort);
            var calledByAnArmy = ReliefParty(fort, 30f, fromCamp: 2f);
            BareMap.Set(calledByAnArmy, "_army", armyLeader.Army);
            BareMap.SetWarParties(holders, loneLord, armyLeader, member, forAnotherFort, onPatrol, inactive, tooFar, insideTheFort, calledByAnArmy, null);

            Assert.AreEqual(880f, SiegeLedgerReader.ReadStorm(StormOn(fort))!.ReliefStrength!.Value, 0.001f,
                "the lone lord 250, the army 80 + 520 with its member once, and 30 for the lord who has not joined his army yet");
        });
    }

    [TestMethod]
    public void ReadStorm_WithNoReliefBesideTheCamp_ReliefStrengthIsZero()
    {
        using var map = new BareMap();
        InstallEncounterRules();
        WithTwentyFourHourDays(() =>
        {
            var (siege, _) = StagedSiege();
            var fort = siege.BesiegedSettlement;
            BareMap.Set(siege.BesiegerCamp, "_leaderParty", PartyOf(100, strength: 300f));
            BareMap.SetWarParties((Kingdom)fort.MapFaction);

            Assert.AreEqual(0f, SiegeLedgerReader.ReadStorm(StormOn(fort))!.ReliefStrength);
        });
    }

    [TestMethod]
    public void ReadStorm_WithoutACampLeaderOrAWarPartyList_ReliefStrengthIsNull()
    {
        using var map = new BareMap();
        InstallEncounterRules();
        WithTwentyFourHourDays(() =>
        {
            var (siege, _) = StagedSiege();
            var fort = siege.BesiegedSettlement;
            BareMap.SetWarParties((Kingdom)fort.MapFaction);

            Assert.IsNull(SiegeLedgerReader.ReadStorm(StormOn(fort))!.ReliefStrength, "no camp leader");

            (siege, _) = StagedSiege();
            BareMap.Set(siege.BesiegerCamp, "_leaderParty", PartyOf(100));

            Assert.IsNull(SiegeLedgerReader.ReadStorm(StormOn(siege.BesiegedSettlement))!.ReliefStrength, "no war party list");
        });
    }

    [TestMethod]
    public void ReadDispersed_AnArmyBesiegingAFort_ReadsItsFacts()
    {
        using var map = new BareMap();
        InstallEncounterRules();
        WithTwentyFourHourDays(() =>
        {
            var (siege, _) = StagedSiege();
            var leader = PartyOf(10);
            BareMap.Set(leader, "_besiegerCamp", siege.BesiegerCamp);
            var kingdom = BareMap.Realm();
            kingdom.StringId = "attackers";
            var army = BareMap.ArmyOf(kingdom, leader);
            BareMap.Set(army, "_kingdom", kingdom);
            BareMap.Set(army, "_parties", new MBList<MobileParty> { leader, PartyOf(1), PartyOf(1) });
            BareMap.Set(army, "Cohesion", 30.6f);
            var clan = BareMap.ClanOf(kingdom);
            BareMap.Set(clan, "_influence", -120.4f);
            var owner = BareMap.Bare<Hero>();
            BareMap.Set(owner, "_clan", clan);
            BareMap.Set(army, "ArmyOwner", owner);

            BareMap.SetHour(24 + 12);
            var facts = ArmyLedgerReader.ReadDispersed(army, Army.ArmyDispersionReason.CohesionDepleted)!;

            Assert.AreEqual(("attackers", "CohesionDepleted", 3, "town_X"), (facts.Kingdom, facts.Reason, facts.Parties, facts.FortId));
            Assert.AreEqual(30.6f, facts.Cohesion!.Value, 0.001f);
            Assert.AreEqual(-120.4f, facts.LeaderClanInfluence!.Value, 0.001f);
            Assert.AreEqual(0.5f, facts.SiegeDays!.Value, 0.001f);
        });
    }

    [TestMethod]
    public void ReadDispersed_AnArmyThatBesiegesNothingAndHasNoOwner_LeavesThoseFactsOut()
    {
        using var map = new BareMap();
        var kingdom = BareMap.Realm();
        kingdom.StringId = "attackers";
        var army = BareMap.ArmyOf(kingdom, PartyOf(10));
        BareMap.Set(army, "_kingdom", kingdom);
        BareMap.Set(army, "_parties", new MBList<MobileParty>());

        var facts = ArmyLedgerReader.ReadDispersed(army, Army.ArmyDispersionReason.Unknown)!;

        Assert.AreEqual("attackers", facts.Kingdom);
        Assert.IsNull(facts.FortId);
        Assert.IsNull(facts.SiegeDays);
        Assert.IsNull(facts.LeaderClanInfluence);
        Assert.AreEqual(0, facts.Parties);
    }

    /// <summary>
    /// <c>Army.OnRemovePartyInternal</c> disperses an army twice when its leader party is removed: first with <c>LeaderPartyRemoved</c>, and then, after
    /// <c>DisperseInternal</c> cleared the kingdom and its own guard, with <c>ArmyLeaderIsDead</c> or <c>ObjectiveFinished</c>.
    /// </summary>
    [TestMethod]
    public void ReadDispersed_TheSecondRaiseOfARemovedLeader_IsNull()
    {
        using var map = new BareMap();
        var army = BareMap.ArmyOf(BareMap.Realm(), PartyOf(10));
        BareMap.Set(army, "_kingdom", null);
        BareMap.Set(army, "_parties", new MBList<MobileParty>());

        Assert.IsNull(ArmyLedgerReader.ReadDispersed(army, Army.ArmyDispersionReason.ArmyLeaderIsDead));
    }

    [TestMethod]
    public void NullInputs_AreNull()
    {
        Assert.IsNull(SiegeLedgerReader.ReadStorm(null));
        Assert.IsNull(ArmyLedgerReader.ReadDispersed(null, Army.ArmyDispersionReason.Unknown));
        Assert.IsNull(SiegeLedgerReader.ReadStarted(null));
        Assert.IsNull(SiegeLedgerReader.ReadEnded(null));
        Assert.IsNull(SiegeLedgerReader.ReadBattle(null));
    }
}
