using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TaleWorlds.Core;

// What a spawn model hands the engine for one troop, after the engine's own model has answered: the player's team takes
// its role slot, an AI team keeps the formation its doctrine routes it to, and every other troop keeps the engine's
// answer. Pure: the engine's index and four facts in, the final index out.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpawnAssignmentRulesTests
{
    private const int EngineIndex = 2;

    [TestMethod]
    public void Final_PlayerTeamWithARoleSlot_TakesTheSlot()
    {
        var index = SpawnAssignmentRules.Final(EngineIndex, isPlayerTeam: true, FormationClass.HeavyInfantry, unrouted: FormationClass.Infantry, routed: FormationClass.Infantry);

        Assert.AreEqual((int)FormationClass.HeavyInfantry, index);
    }

    [TestMethod]
    public void Final_PlayerTeamWithARoleSlot_IgnoresADoctrineRoute()
    {
        var index = SpawnAssignmentRules.Final(EngineIndex, isPlayerTeam: true, FormationClass.Ranged, unrouted: FormationClass.Infantry, routed: FormationClass.HeavyInfantry);

        Assert.AreEqual((int)FormationClass.Ranged, index, "Part 1 owns the player's own formations");
    }

    [TestMethod]
    public void Final_PlayerTeamNoSlotNotRouted_KeepsTheEnginesIndex()
    {
        var index = SpawnAssignmentRules.Final(EngineIndex, isPlayerTeam: true, null, unrouted: FormationClass.Cavalry, routed: FormationClass.Cavalry);

        Assert.AreEqual(EngineIndex, index, "a saved Order of Battle card, or the class, as the engine decided");
    }

    [TestMethod]
    public void Final_PlayerTeamNoSlotRouted_TakesTheRoutedClass()
    {
        var index = SpawnAssignmentRules.Final(EngineIndex, isPlayerTeam: true, null, unrouted: FormationClass.Cavalry, routed: FormationClass.HeavyCavalry);

        Assert.AreEqual((int)FormationClass.HeavyCavalry, index, "a troop id the doctrine routes keeps its row, as before this feature");
    }

    [TestMethod]
    public void Final_AiTeamRouted_RestoresTheRoutedClass_WhereTheEngineFoldedItToACard()
    {
        var index = SpawnAssignmentRules.Final(0, isPlayerTeam: false, null, unrouted: FormationClass.Infantry, routed: FormationClass.HeavyInfantry);

        Assert.AreEqual((int)FormationClass.HeavyInfantry, index);
    }

    [TestMethod]
    public void Final_AiTeamNotRouted_KeepsTheEnginesIndex()
    {
        var index = SpawnAssignmentRules.Final(1, isPlayerTeam: false, null, unrouted: FormationClass.Ranged, routed: FormationClass.Ranged);

        Assert.AreEqual(1, index);
    }

    [TestMethod]
    public void Final_AiTeam_NeverTakesARoleSlot()
    {
        var index = SpawnAssignmentRules.Final(1, isPlayerTeam: false, FormationClass.HeavyInfantry, unrouted: FormationClass.Ranged, routed: FormationClass.Ranged);

        Assert.AreEqual(1, index, "a slot is computed for the player's team only; an AI team given one is ignored");
    }

    [TestMethod]
    public void TakesRoleSlot_PlayerSideTroopOfThePlayerTeam_Takes()
    {
        Assert.IsTrue(SpawnAssignmentRules.TakesRoleSlot(slotsOn: true, isPlayerSide: true, originTeamIsPlayerTeam: true, isHero: false));
    }

    [TestMethod]
    public void TakesRoleSlot_EnemySideTroop_NeverTakes_EvenWhenTheEngineNamesThePlayerTeamForIt()
    {
        Assert.IsFalse(SpawnAssignmentRules.TakesRoleSlot(slotsOn: true, isPlayerSide: false, originTeamIsPlayerTeam: true, isHero: false),
            "with no ally team the engine names the player team for any origin");
    }

    [TestMethod]
    public void TakesRoleSlot_AllyOrOtherTeamOnThePlayersSide_DoesNotTake()
    {
        Assert.IsFalse(SpawnAssignmentRules.TakesRoleSlot(slotsOn: true, isPlayerSide: true, originTeamIsPlayerTeam: false, isHero: false));
    }

    [TestMethod]
    public void TakesRoleSlot_Hero_NeverTakes()
    {
        Assert.IsFalse(SpawnAssignmentRules.TakesRoleSlot(slotsOn: true, isPlayerSide: true, originTeamIsPlayerTeam: true, isHero: true));
    }

    [TestMethod]
    public void TakesRoleSlot_SlotsOff_NeverTakes()
    {
        Assert.IsFalse(SpawnAssignmentRules.TakesRoleSlot(slotsOn: false, isPlayerSide: true, originTeamIsPlayerTeam: true, isHero: false));
    }

    [TestMethod]
    public void IsPlayerTeam_NeedsTheSideAndTheTeam()
    {
        Assert.IsTrue(SpawnAssignmentRules.IsPlayerTeam(isPlayerSide: true, originTeamIsPlayerTeam: true));
        Assert.IsFalse(SpawnAssignmentRules.IsPlayerTeam(isPlayerSide: false, originTeamIsPlayerTeam: true));
        Assert.IsFalse(SpawnAssignmentRules.IsPlayerTeam(isPlayerSide: true, originTeamIsPlayerTeam: false));
    }

    [TestMethod]
    public void Final_EveryAnswerIsAnIndexOfTheEightRegularFormations()
    {
        foreach (var slot in new FormationClass?[] { null, FormationClass.Infantry, FormationClass.Skirmisher, FormationClass.HeavyCavalry })
            foreach (var routed in new[] { FormationClass.Infantry, FormationClass.Skirmisher, FormationClass.HeavyCavalry })
                foreach (var player in new[] { true, false })
                {
                    var index = SpawnAssignmentRules.Final(3, player, slot, FormationClass.Infantry, routed);

                    Assert.IsTrue(index >= 0 && index < (int)FormationClass.NumberOfRegularFormations, "index " + index);
                }
    }

    [TestMethod]
    public void SlotFor_CavalryClassBeastRider_TakesHeavyCavalry()
    {
        Assert.AreEqual(FormationClass.HeavyCavalry, SpawnAssignmentRules.SlotFor(FormationClass.Cavalry, FormationClass.HeavyCavalry));
    }

    [TestMethod]
    public void SlotFor_HorseArcherClassBeastRider_KeepsTheEnginesFormation()
    {
        Assert.IsNull(SpawnAssignmentRules.SlotFor(FormationClass.HorseArcher, FormationClass.HeavyCavalry));
    }

    [TestMethod]
    public void SlotFor_HorseArcherClassTroop_NeverMovesToAnyCavalrySlot()
    {
        foreach (var slot in new[] { FormationClass.Cavalry, FormationClass.LightCavalry, FormationClass.HeavyCavalry })
            Assert.IsNull(SpawnAssignmentRules.SlotFor(FormationClass.HorseArcher, slot), slot.ToString());
    }

    [TestMethod]
    public void SlotFor_FootSpearmanInTheLightCavalrySlot_StillTakesIt()
    {
        Assert.AreEqual(FormationClass.LightCavalry, SpawnAssignmentRules.SlotFor(FormationClass.Infantry, FormationClass.LightCavalry));
    }

    [TestMethod]
    public void SlotFor_FootSkirmisherInTheSkirmisherSlot_StillTakesIt()
    {
        Assert.AreEqual(FormationClass.Skirmisher, SpawnAssignmentRules.SlotFor(FormationClass.Infantry, FormationClass.Skirmisher));
    }

    [TestMethod]
    public void SlotFor_LancerClassTroop_TakesCavalry()
    {
        Assert.AreEqual(FormationClass.Cavalry, SpawnAssignmentRules.SlotFor(FormationClass.Cavalry, FormationClass.Cavalry));
    }

    [TestMethod]
    public void SlotFor_HorseArcherClassTroopInItsOwnSlot_TakesIt()
    {
        Assert.AreEqual(FormationClass.HorseArcher, SpawnAssignmentRules.SlotFor(FormationClass.HorseArcher, FormationClass.HorseArcher));
        Assert.AreEqual(FormationClass.Ranged, SpawnAssignmentRules.SlotFor(FormationClass.HorseArcher, FormationClass.Ranged));
    }

    [TestMethod]
    public void SlotFor_NoSlot_StaysNone()
    {
        Assert.IsNull(SpawnAssignmentRules.SlotFor(FormationClass.Cavalry, null));
    }
}
