using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.WarChronicle.Ledger;
using TAOM.Tests.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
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
            Assert.AreEqual(1234f, started.Food!.Value, 0.001f);

            BareMap.SetHour(24 + 60);
            Assert.IsNull(SiegeLedgerReader.ReadEnded(siege), "the engine raises the end event with the parties still in the camp, and again later");

            parties.Clear();
            var ended = SiegeLedgerReader.ReadEnded(siege)!;

            Assert.AreEqual(("town_X", "attackers", "holders"), (ended.FortId, ended.Besieger, ended.Holder));
            Assert.AreEqual(400, ended.GarrisonMen);
            Assert.AreEqual(2.5f, ended.LengthDays!.Value, 0.001f);
            Assert.AreEqual(1.5f, ended.DaysStarving!.Value, 0.001f);
        }
        finally
        {
            ticksPerDay.SetValue(null, previousTicksPerDay);
        }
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
        var garrison = BareMap.Bare<GarrisonPartyComponent>();
        BareMap.Set(garrison, "MobileParty", PartyOf(400, sizeLimit: 450));
        fort.Town.GarrisonPartyComponent = garrison;
        var militia = BareMap.Bare<MilitiaPartyComponent>();
        BareMap.Set(militia, "MobileParty", PartyOf(70));
        fort.MilitiaPartyComponent = militia;

        BareMap.SetHour(48);
        BareMap.Set(fort.Party, "_lastEatingTime", CampaignTime.Now);
        BareMap.Set(fort.Party, "_remainingFoodPercentage", -1);

        BareMap.SetHour(24);
        var siege = BareMap.Besiege(fort, attackers);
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

    [TestMethod]
    public void NullInputs_AreNull()
    {
        Assert.IsNull(SiegeLedgerReader.ReadStarted(null));
        Assert.IsNull(SiegeLedgerReader.ReadEnded(null));
        Assert.IsNull(SiegeLedgerReader.ReadBattle(null));
    }
}
