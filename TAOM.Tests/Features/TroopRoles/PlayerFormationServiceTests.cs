using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

// The decision of Troop Roles' formations by role (docs/features/troop-roles.md): which slot a function takes in the
// player's own team, in a field battle or a siege. Pure: a function, a mission kind and flags in, a slot or nothing out.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class PlayerFormationServiceTests
{
    private static PlayerFormationsConfig Table(bool enabled = true)
    {
        var formations = new PlayerFormationsConfig { Enabled = enabled };
        formations.Field[TroopRoleFunction.Shock] = FormationClass.HeavyInfantry;
        formations.Field[TroopRoleFunction.Bowman] = FormationClass.Ranged;
        formations.Field[TroopRoleFunction.MeleeCavalry] = FormationClass.Cavalry;
        formations.Siege[TroopRoleFunction.Shock] = FormationClass.Skirmisher;
        formations.Siege[TroopRoleFunction.MeleeCavalry] = FormationClass.Infantry;
        return formations;
    }

    private static PlayerFormationService Service(PlayerFormationsConfig formations, TaomSettings? settings = null, TroopRolesConfig? config = null)
    {
        config ??= new TroopRolesConfig();
        foreach (var pair in formations.Field)
            config.PlayerFormations.Field[pair.Key] = pair.Value;
        foreach (var pair in formations.Siege)
            config.PlayerFormations.Siege[pair.Key] = pair.Value;
        config.PlayerFormations.Enabled = formations.Enabled;
        var provider = Substitute.For<ITroopRolesConfigProvider>();
        provider.GetConfig().Returns(config);
        return new PlayerFormationService(provider, new TroopRoleSettingsProvider(settings ?? new TaomSettings()));
    }

    [TestMethod]
    public void Slot_FieldBattle_FunctionMapsToConfiguredClass()
    {
        var sut = Service(Table());

        Assert.AreEqual(FormationClass.HeavyInfantry, sut.SlotFor(TroopRoleFunction.Shock, PlayerFormationMission.Field, playerIsGeneral: true));
        Assert.AreEqual(FormationClass.Ranged, sut.SlotFor(TroopRoleFunction.Bowman, PlayerFormationMission.Field, playerIsGeneral: true));
        Assert.AreEqual(FormationClass.Cavalry, sut.SlotFor(TroopRoleFunction.MeleeCavalry, PlayerFormationMission.Field, playerIsGeneral: true));
    }

    [TestMethod]
    public void Slot_Siege_UsesSiegeTable()
    {
        var sut = Service(Table());

        Assert.AreEqual(FormationClass.Skirmisher, sut.SlotFor(TroopRoleFunction.Shock, PlayerFormationMission.Siege, playerIsGeneral: true), "not the field table's HeavyInfantry");
        Assert.AreEqual(FormationClass.Infantry, sut.SlotFor(TroopRoleFunction.MeleeCavalry, PlayerFormationMission.Siege, playerIsGeneral: true), "the siege table replaces the mounted formation");
    }

    [TestMethod]
    public void Slot_FunctionMissingFromTheTable_ReturnsNone()
    {
        var sut = Service(Table());

        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Shieldbearer, PlayerFormationMission.Field, playerIsGeneral: true));
        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Bowman, PlayerFormationMission.Siege, playerIsGeneral: true), "the siege table has no Bowman row here");
    }

    [TestMethod]
    public void Slot_ConfigDisabled_ReturnsNone()
    {
        var sut = Service(Table(enabled: false));

        Assert.IsFalse(sut.Enabled);
        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Shock, PlayerFormationMission.Field, playerIsGeneral: true));
    }

    [TestMethod]
    public void Slot_FormationSwitchOff_ReturnsNone()
    {
        var sut = Service(Table(), new TaomSettings { EnablePlayerRoleFormations = false });

        Assert.IsFalse(sut.Enabled);
        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Shock, PlayerFormationMission.Field, playerIsGeneral: true));
    }

    [TestMethod]
    public void Slot_TroopRolesSwitchOff_ReturnsNone()
    {
        var sut = Service(Table(), new TaomSettings { EnableTroopRoles = false });

        Assert.IsFalse(sut.Enabled, "with roles off no troop has a role, so no formation is formed by one");
        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Shock, PlayerFormationMission.Field, playerIsGeneral: true));
    }

    [TestMethod]
    public void Slot_NoRoleOrHero_ReturnsNone()
    {
        var sut = Service(Table());

        Assert.IsNull(sut.SlotFor(null, PlayerFormationMission.Field, playerIsGeneral: true), "a troop with no role, and a hero, carry no function");
        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Commander, PlayerFormationMission.Field, playerIsGeneral: true));
        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Captain, PlayerFormationMission.Field, playerIsGeneral: true));
    }

    [TestMethod]
    public void Slot_PlayerNotGeneral_ReturnsNone()
    {
        var sut = Service(Table());

        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Shock, PlayerFormationMission.Field, playerIsGeneral: false), "an AI general owns the formations: the engine's split stays");
    }

    [TestMethod]
    public void Slot_OtherMissionKind_ReturnsNone()
    {
        var sut = Service(Table());

        Assert.IsNull(sut.SlotFor(TroopRoleFunction.Shock, PlayerFormationMission.None, playerIsGeneral: true));
    }

    [TestMethod]
    public void FunctionOf_GeneratedRow_ReturnsItsFunction()
    {
        var config = new TroopRolesConfig();
        config.Troops["a_troop"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Berserker);
        var sut = Service(Table(), config: config);

        Assert.AreEqual(TroopRoleFunction.Berserker, sut.FunctionOf("a_troop"));
    }

    [TestMethod]
    public void FunctionName_GeneratedRow_ReturnsTheSnakeCaseName()
    {
        var config = new TroopRolesConfig();
        config.Troops["a_troop"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.ShockCavalry);
        var sut = Service(Table(), config: config);

        Assert.AreEqual("shock_cavalry", sut.FunctionName("a_troop"), "the doctrine file names functions as troop_roles.json does");
    }

    [TestMethod]
    public void FunctionName_TroopRolesOff_ReturnsNull()
    {
        var config = new TroopRolesConfig();
        config.Troops["a_troop"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        var sut = Service(Table(), new TaomSettings { EnableTroopRoles = false }, config);

        Assert.IsNull(sut.FunctionName("a_troop"), "with roles off no troop has a function, so a doctrine routes nobody by one");
    }

    [TestMethod]
    public void FunctionName_FormationSwitchOff_StillAnswers()
    {
        var config = new TroopRolesConfig();
        config.Troops["a_troop"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        var sut = Service(Table(), new TaomSettings { EnablePlayerRoleFormations = false }, config);

        Assert.AreEqual("shock", sut.FunctionName("a_troop"), "the switch for the player's own formations does not touch the AI doctrine");
    }

    [TestMethod]
    public void FunctionName_NoRowOrNoId_ReturnsNull()
    {
        var sut = Service(Table());

        Assert.IsNull(sut.FunctionName("not_a_troop"));
        Assert.IsNull(sut.FunctionName(null));
    }

    [TestMethod]
    public void FunctionOf_NoRowOrNoId_ReturnsNull()
    {
        var sut = Service(Table());

        Assert.IsNull(sut.FunctionOf("not_a_troop"));
        Assert.IsNull(sut.FunctionOf(null));
    }

    [TestMethod]
    public void Gate_EverythingOn_IsOpen()
    {
        var sut = Service(Table());

        Assert.AreEqual(PlayerFormationGate.Open, sut.Gate(PlayerFormationMission.Field, playerIsGeneral: true, singlePlayer: true));
        Assert.AreEqual(PlayerFormationGate.Open, sut.Gate(PlayerFormationMission.Siege, playerIsGeneral: true, singlePlayer: true));
    }

    [TestMethod]
    public void Gate_EitherSwitchOffOrTheTableOff_IsToggleOff_BeforeAnyOtherReason()
    {
        var formationsOff = Service(Table(), new TaomSettings { EnablePlayerRoleFormations = false });
        var rolesOff = Service(Table(), new TaomSettings { EnableTroopRoles = false });
        var tableOff = Service(Table(enabled: false));

        foreach (var sut in new[] { formationsOff, rolesOff, tableOff })
            Assert.AreEqual(PlayerFormationGate.ToggleOff, sut.Gate(PlayerFormationMission.None, playerIsGeneral: false, singlePlayer: false));
    }

    [TestMethod]
    public void Gate_OtherMissionKind_IsNotBattle_BeforeTheRankAndTheSession()
    {
        var sut = Service(Table());

        Assert.AreEqual(PlayerFormationGate.NotBattle, sut.Gate(PlayerFormationMission.None, playerIsGeneral: false, singlePlayer: false));
    }

    [TestMethod]
    public void Gate_PlayerNotTheGeneral_IsNotGeneral_BeforeTheSession()
    {
        var sut = Service(Table());

        Assert.AreEqual(PlayerFormationGate.NotGeneral, sut.Gate(PlayerFormationMission.Field, playerIsGeneral: false, singlePlayer: false));
    }

    [TestMethod]
    public void Gate_CoopSession_IsNotSinglePlayer()
    {
        var sut = Service(Table());

        Assert.AreEqual(PlayerFormationGate.NotSinglePlayer, sut.Gate(PlayerFormationMission.Field, playerIsGeneral: true, singlePlayer: false));
    }
}
