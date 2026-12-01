using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The war beast's charge (#1649, the maintainer, 2026-11-30): the four war beast troops have a charge, and a war beast's trample takes it. Outside a Fords
// of War match the trample writes its damage outside the damage model, so the trample task asks the role hook for a factor. Only a beast troop with a
// charge gets one: the war ram, the elks and the moose keep their trample, and so does a troll, which has no charge. In a Fords match the damage model
// already gives the trample the charge, so the hook steps aside.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class BeastChargeFactorTests
{
    private const float Delta = 0.0001f;

    [TestMethod]
    public void TheChargeFactor_IsOneAtAWalk_GrowsOnAStraightLine_AndIsWholeFromTheFullSpeed()
    {
        var service = new TroopRoleService();
        var beast = TroopTraitsBuilder.Build(Charge(30f, 0f, minSpeed: 2f, fullSpeed: 4.5f), new Dictionary<string, int>());

        Assert.AreEqual(1f, service.ChargeFactor(beast, 2f), Delta);
        Assert.AreEqual(1.15f, service.ChargeFactor(beast, 3.25f), Delta);
        Assert.AreEqual(1.3f, service.ChargeFactor(beast, 4.5f), Delta);
        Assert.AreEqual(1.3f, service.ChargeFactor(beast, 6.5f), Delta);
        Assert.AreEqual(1f, service.ChargeFactor(beast, float.NaN), Delta, "a speed that is not a number is no charge");
        Assert.AreEqual(1f, service.ChargeFactor(TroopTraits.None, 6.5f), Delta, "no charge trait");
    }

    [TestMethod]
    public void TheTrampleTask_AsksTheHookOnceATrample_ForTheTrampleOnly_AndABlockedVictimTakesNoCharge()
    {
        var source = File.ReadAllText(RepoPaths.RepoPath("Main", "Features", "ElephantLike", "BehaviorTreeElements", "ElephantLikeAttackTasks.cs"));

        StringAssert.Contains(source, "_roleCharge = AttackKind == ElephantLikeAttackKind.Trample ? TroopRoleHooks.TrampleCharge(rider) : 1f;");
        StringAssert.Contains(source, "if (!blocking)\r\n            riderMultiplier *= _roleCharge;".Replace("\r\n", source.Contains("\r\n") ? "\r\n" : "\n"));
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(source, @"TroopRoleHooks\.TrampleCharge\(").Count, "one ask a trample, not one a victim");
        Assert.IsTrue(source.IndexOf("riderMultiplier *= _roleCharge;") < source.IndexOf("_service.ComputeInflictedDamage("), "the factor is in the multiplier before the damage is computed");
    }
}

[TestClass]
[TestCategory("RequiresGame")]
public class BeastChargeTests
{
    private const float Delta = 0.0001f;
    private const int CaveTrollRace = 7;
    private const int HillTrollRace = 8;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id, string culture = "c", int race = HumanRaceId) =>
        new BasicCharacterObject { StringId = id, Race = race, Culture = new BasicCultureObject { StringId = culture } };

    // A war beast troop with the charge as its own override, a troll that is a beast with none, a lancer with a charge of his own and a bowman.
    private static TroopRoleRuntime Arm(bool live = true)
    {
        var config = OneTroop("mumak_rider", TroopRoleWeight.Colossal, TroopRoleFunction.BeastRider);
        config.Troops["elephant_rider"] = new TroopRoleRow(TroopRoleWeight.ExtraHeavy, TroopRoleFunction.BeastRider);
        config.Troops["ram_rider"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.BeastRider);
        config.Troops["charging_troll"] = new TroopRoleRow(TroopRoleWeight.Colossal, TroopRoleFunction.Beast);
        config.Troops["captain"] = new TroopRoleRow(TroopRoleWeight.Colossal, TroopRoleFunction.Captain);
        config.Troops["troll"] = new TroopRoleRow(TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        config.Troops["lancer"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.ShockCavalry);
        config.Troops["bowman"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Bowman);
        config.TraitOverrides["mumak_rider"] = Charge(30f, 0f, minSpeed: 2f, fullSpeed: 4.5f);
        config.TraitOverrides["elephant_rider"] = Charge(30f, 0f, minSpeed: 2f, fullSpeed: 4.5f);
        config.TraitOverrides["ram_rider"] = Charge(30f, 0f, minSpeed: 5f, fullSpeed: 10f);
        config.TraitOverrides["charging_troll"] = Charge(30f, 0f, minSpeed: 2f, fullSpeed: 4.5f);
        config.TraitOverrides["captain"] = Charge(30f, 0f, minSpeed: 2f, fullSpeed: 4.5f);
        config.Functions[TroopRoleFunction.ShockCavalry] = Charge(30f, 0f, minSpeed: 5f, fullSpeed: 10f);
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        TroopRoleHooks.Runtime = runtime;
        return runtime;
    }

    private static float Trample(string troop, float speed, bool fordsLive = false)
    {
        var traits = TroopRoleHooks.TrampleChargeTraits(Troop(troop), fordsLive);
        return traits == null ? 1f : TroopRoleHooks.TrampleFactor(traits, speed);
    }

    [TestMethod]
    public void TheTrample_OfAWarBeastTroop_TakesTheChargeOfItsSpeed_AndCountsOneCallAndOneCharge()
    {
        var runtime = Arm();

        Assert.AreEqual(1.3f, Trample("mumak_rider", 5f), Delta);
        Assert.AreEqual(1f, Trample("mumak_rider", 1f), Delta, "a standing beast tramples as before");
        Assert.AreEqual(1.3f, Trample("elephant_rider", 5f), Delta, "an extra heavy mount (the war elephant) takes it too");
        var counts = runtime.Telemetry.Snapshot();
        Assert.AreEqual(2, counts.Charge, "only a trample that grew counts");
        Assert.AreEqual(2, counts.Calls, "a charge never stands above the calls on the damage line");
    }

    [TestMethod]
    public void TheTrample_OfATroopThatIsNoWarBeast_IsUnchanged_WhateverItsOwnCharge()
    {
        var runtime = Arm();

        Assert.IsNull(TroopRoleHooks.TrampleChargeTraits(Troop("lancer"), fordsLive: false), "a shock cavalryman on a war ram: his charge is for his weapon");
        Assert.IsNull(TroopRoleHooks.TrampleChargeTraits(Troop("troll"), fordsLive: false), "a beast with no charge");
        Assert.IsNull(TroopRoleHooks.TrampleChargeTraits(Troop("charging_troll"), fordsLive: false), "a troll is a beast, not a beast rider: the gate wants the rider's function");
        Assert.IsNull(TroopRoleHooks.TrampleChargeTraits(Troop("ram_rider"), fordsLive: false), "a beast rider on a heavy mount (a ram or an elk): his charge is for his weapon");
        Assert.IsNull(TroopRoleHooks.TrampleChargeTraits(Troop("captain"), fordsLive: false), "a hero on a war beast is a captain");
        Assert.IsNull(TroopRoleHooks.TrampleChargeTraits(Troop("bowman"), fordsLive: false));
        Assert.IsNull(TroopRoleHooks.TrampleChargeTraits(null, fordsLive: false));
        Assert.AreEqual(1f, TroopRoleHooks.TrampleCharge(null), Delta, "no rider");
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Charge);
    }

    [TestMethod]
    public void TheTrample_InAFordsMatch_TakesNothingHere_BecauseTheDamageModelGivesItTheChargeThere()
    {
        var runtime = Arm();

        Assert.AreEqual(1f, Trample("mumak_rider", 5f, fordsLive: true), Delta);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().Charge);
    }

    [TestMethod]
    public void TheTrample_IsUnchanged_WhileTheGateIsShut_AndWithNoRuntime()
    {
        Arm(live: false);
        Assert.AreEqual(1f, Trample("mumak_rider", 5f), Delta);

        TroopRoleHooks.Runtime = null;
        Assert.AreEqual(1f, Trample("mumak_rider", 5f), Delta);
    }

    // ---- the shipped rows, as the game resolves them ----

    private static TroopRoleProfile Shipped(string id, string culture, int race)
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var config = new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>()).GetConfig();
        var resolver = Resolver(config, ("cave_troll", CaveTrollRace), ("hill_troll", HillTrollRace));
        var runtime = new TroopRoleRuntime(resolver, new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        return runtime.ProfileOf(Troop(id, culture, race));
    }

    private static void AssertBeastBody(TroopRoleProfile profile, string id)
    {
        Assert.AreEqual(TroopRoleFunction.Beast, profile.Function, id);
        Assert.IsNull(profile.Traits.Stamina, id + ": a troll's stamina is its race row's, and a rider does not carry his beast");
        Assert.IsNotNull(profile.Traits.ShockResist, id);
        Assert.IsTrue(profile.Traits.ShockResist!.KnockdownPercent >= 100f, id + ": no role charge floors it");
        Assert.AreEqual(0f, profile.Traits.ShockResist.DismountPercent, Delta, id + ": Patch48 already stops every unseat from a creature mount, so a percent would only be a false line on a page");
    }

    [DataTestMethod]
    [DataRow("harad_elephant_rider")]
    [DataRow("harad_mumakil_rider")]
    [DataRow("fow_harad_elephant_rider")]
    [DataRow("fow_harad_mumakil_rider")]
    public void AShippedWarBeastTroop_HasTheCharge_WithNoKnockdownRoll(string id)
    {
        var profile = Shipped(id, "aserai", HumanRaceId);

        Assert.AreEqual(TroopRoleFunction.BeastRider, profile.Function, id + ": the mount gives the beast rider function, a beast is a troll");
        Assert.IsTrue(profile.Weight >= TroopRoleWeight.ExtraHeavy, id + ": the mount row keeps the colossal or extra heavy weight the trample gate reads");
        Assert.IsNull(profile.Traits.Stamina, id + ": a rider does not carry his beast's stamina");
        Assert.IsNotNull(profile.Traits.ShockResist, id);
        Assert.IsTrue(profile.Traits.ShockResist!.KnockdownPercent >= 100f, id + ": no role charge floors it");
        Assert.AreEqual(0f, profile.Traits.ShockResist.DismountPercent, Delta, id + ": Patch48 already stops every unseat from a creature mount");
        Assert.AreEqual(0f, profile.Traits.ShockResist.KnockbackPercent, Delta, id + ": the beast row's knock-back resistance is gone, the engine never asks a rider for it");
        var charge = profile.Traits.Charge;
        Assert.IsNotNull(charge, id + " has the war beast's charge");
        Assert.AreEqual(30f, charge!.DamagePercent, Delta, id);
        Assert.AreEqual(0f, charge.KnockdownChance, Delta, id + ": the trample floors its victims itself");
        Assert.IsTrue(charge.FullSpeed <= 5f, id + ": a mumak reached 5 m/s in the measured runs (docs/features/mumakil.md), so the slowest war beast gets the whole percent");
    }

    [DataTestMethod]
    [DataRow("harad_elephant_rider")]
    [DataRow("harad_mumakil_rider")]
    [DataRow("fow_harad_elephant_rider")]
    [DataRow("fow_harad_mumakil_rider")]
    public void TheTrample_OfAShippedWarBeastTroop_TakesTheCharge_ThroughTheGate(string id)
    {
        var profile = Shipped(id, "aserai", HumanRaceId);
        TroopRoleHooks.Runtime = new TroopRoleRuntime(Resolver(new TroopRolesConfigProvider(PathsOfTheRepo(), Substitute.For<IModLogger>()).GetConfig(), ("cave_troll", CaveTrollRace), ("hill_troll", HillTrollRace)),
            new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry()) { Live = true };

        Assert.AreEqual(TroopRoleFunction.BeastRider, profile.Function, id);
        Assert.IsNotNull(TroopRoleHooks.TrampleChargeTraits(Troop(id, "aserai"), fordsLive: false), id + " keeps the trample charge: BeastRider, extra heavy or more, with a charge");
    }

    private static IPathService PathsOfTheRepo()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return pathService;
    }

    [DataTestMethod]
    [DataRow("cave_troll", "mordor", CaveTrollRace)]
    [DataRow("hill_troll", "mordor", HillTrollRace)]
    [DataRow("gundabad_mountain_troll", "gundabad", HillTrollRace)]
    [DataRow("taom_troll_bandit_cave", "wild_trolls", CaveTrollRace)]
    [DataRow("taom_troll_bandit_hill", "wild_trolls", HillTrollRace)]
    [DataRow("fow_cave_troll", "mordor", CaveTrollRace)]
    [DataRow("fow_hill_troll", "mordor", HillTrollRace)]
    public void AShippedTroll_HasNoCharge_SoNoRollGoesBeforeTrollStrikes_AndItsPageShowsNoChargeLine(string id, string culture, int race)
    {
        var profile = Shipped(id, culture, race);

        AssertBeastBody(profile, id);
        Assert.IsNull(profile.Traits.Charge, id + ": Troll Strikes owns the damage and the knockdown of a troll's swing (docs/reviews/rca-beast-charge-2026-11-30.md)");
    }
}
