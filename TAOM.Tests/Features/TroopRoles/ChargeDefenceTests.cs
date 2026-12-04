using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.CoopInterop;
using TAOM.Features.CoopInterop.Missions;
using TAOM.Features.CultureDoctrine.Hooks;
using TAOM.Features.DreadAura;
using TAOM.Features.Stamina.Hooks;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ChargeDefenceTests
{
    private const float Delta = 0.0001f;

    private static (float X, float Y) AtDegrees(double degrees)
    {
        var rad = degrees * Math.PI / 180.0;
        return ((float)Math.Cos(rad), (float)Math.Sin(rad));
    }

    [DataTestMethod]
    [DataRow(0.0, 120f, true)]
    [DataRow(59.9, 120f, true)]
    [DataRow(60.0, 120f, true)]
    [DataRow(-60.0, 120f, true)]
    [DataRow(60.1, 120f, false)]
    [DataRow(-60.1, 120f, false)]
    [DataRow(90.0, 120f, false)]
    [DataRow(180.0, 120f, false)]
    [DataRow(90.0, 180f, true)]
    [DataRow(90.1, 180f, false)]
    [DataRow(15.0, 30f, true)]
    [DataRow(15.1, 30f, false)]
    public void InFrontArc_RespectsHalfArcBorders(double angleDegrees, float arcDegrees, bool expected)
    {
        var (cx, cy) = AtDegrees(angleDegrees);

        Assert.AreEqual(expected, ChargeDefenceRules.InFrontArc(1f, 0f, 0f, 0f, cx * 5f, cy * 5f, arcDegrees));
    }

    [TestMethod]
    public void InFrontArc_ZeroVectorsOrOutOfRangeArc_ReturnFalse()
    {
        Assert.IsFalse(ChargeDefenceRules.InFrontArc(0f, 0f, 0f, 0f, 5f, 0f, 120f), "zero look vector");
        Assert.IsFalse(ChargeDefenceRules.InFrontArc(1f, 0f, 3f, 4f, 3f, 4f, 120f), "charger at same point");
        Assert.IsFalse(ChargeDefenceRules.InFrontArc(1f, 0f, 0f, 0f, 5f, 0f, 29.9f), "arc below 30");
        Assert.IsFalse(ChargeDefenceRules.InFrontArc(1f, 0f, 0f, 0f, 5f, 0f, 180.1f), "arc above 180");
    }

    [DataTestMethod]
    [DataRow(float.NaN, 0f, 0f, 0f, 5f, 0f, 120f)]
    [DataRow(1f, float.PositiveInfinity, 0f, 0f, 5f, 0f, 120f)]
    [DataRow(1f, 0f, float.NegativeInfinity, 0f, 5f, 0f, 120f)]
    [DataRow(1f, 0f, 0f, float.NaN, 5f, 0f, 120f)]
    [DataRow(1f, 0f, 0f, 0f, float.NaN, 0f, 120f)]
    [DataRow(1f, 0f, 0f, 0f, 5f, float.PositiveInfinity, 120f)]
    [DataRow(1f, 0f, 0f, 0f, 5f, 0f, float.NaN)]
    public void InFrontArc_AnyNonFiniteInput_ReturnsFalse(float lx, float ly, float vx, float vy, float cx, float cy, float arc)
    {
        Assert.IsFalse(ChargeDefenceRules.InFrontArc(lx, ly, vx, vy, cx, cy, arc));
    }

    [TestMethod]
    public void Holds_WeightBordersAndNonFiniteWeight_AreEnforced()
    {
        var trait = new ChargeDefenceTrait(120f, 550f);

        Assert.IsTrue(ChargeDefenceRules.Holds(trait, 550, 1f, 0f, 0f, 0f, 5f, 0f));
        Assert.IsFalse(ChargeDefenceRules.Holds(trait, 551, 1f, 0f, 0f, 0f, 5f, 0f));
        Assert.IsFalse(ChargeDefenceRules.Holds(trait, -1, 1f, 0f, 0f, 0f, 5f, 0f));
        Assert.IsFalse(ChargeDefenceRules.Holds(new ChargeDefenceTrait(120f, float.NaN), 400, 1f, 0f, 0f, 0f, 5f, 0f));
        Assert.IsFalse(ChargeDefenceRules.Holds(null, 400, 1f, 0f, 0f, 0f, 5f, 0f));
    }

    private static BasicCharacterObject Troop(string id)
    {
        var troop = (BasicCharacterObject)FormatterServices.GetUninitializedObject(typeof(BasicCharacterObject));
        troop.StringId = id;
        return troop;
    }

    private sealed class FakeAgent
    {
        public BasicCharacterObject? Character;
        public bool Mounted;
        public bool InShieldWall;
        public bool Detached;
        public bool WieldsShield;
        public (float X, float Y) Look;
        public (float X, float Y) Pos;
    }

    private static bool Ask(TroopRoleRuntime? runtime, FakeAgent? charger, FakeAgent? victim, int weight) =>
        TroopRoleHooks.HoldsAgainstChargeFor(
            runtime,
            charger,
            victim,
            weight,
            a => a.Character,
            a => a.Mounted,
            a => a.InShieldWall,
            a => a.Detached,
            a => a.WieldsShield,
            a => a.Look,
            a => a.Pos);

    [TestMethod]
    public void HoldsAgainstHorses_IsTheShieldWallAndTheSquare_AndNoOtherOrder()
    {
        foreach (ArrangementOrder.ArrangementOrderEnum order in Enum.GetValues(typeof(ArrangementOrder.ArrangementOrderEnum)))
        {
            var holds = order == ArrangementOrder.ArrangementOrderEnum.ShieldWall || order == ArrangementOrder.ArrangementOrderEnum.Square;
            Assert.AreEqual(holds, TroopRoleHooks.HoldsAgainstHorses(order), order + ": the doctrine's AI goes from the wall to the square when cavalry comes");
        }

        var source = System.IO.File.ReadAllText(RepoPaths.RepoPath("Main", "Features", "TroopRoles", "Hooks", "TroopRoleHooks.Effects.cs"));
        StringAssert.Contains(source, "InWallOrSquare = man => man.Formation is { } formation && HoldsAgainstHorses(formation.ArrangementOrder.OrderEnum);");
        StringAssert.Contains(source, "            InWallOrSquare,");
    }

    [TestMethod]
    public void HoldsAgainstChargeFor_EachConditionAloneFalseDeclines_AllTrueHoldsAndCountsOnce()
    {
        var config = OneTroop("sb", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Troops["plain"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet
        {
            ChargeDefence = new ChargeDefenceRow { ArcDegrees = 120f, MaxChargerWeight = 550f },
        };
        var telemetry = new TroopRoleTelemetry();
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), telemetry)
        {
            Live = true,
            EffectsLive = true,
        };

        FakeAgent Charger(float x = 5f, float y = 0f) => new FakeAgent { Pos = (x, y) };
        FakeAgent Victim(string id = "sb", bool mounted = false, bool wall = true, bool detached = false, bool shield = true) =>
            new FakeAgent { Character = Troop(id), Mounted = mounted, InShieldWall = wall, Detached = detached, WieldsShield = shield, Look = (1f, 0f), Pos = (0f, 0f) };

        Assert.IsFalse(Ask(null, Charger(), Victim(), 480), "no runtime");
        runtime.EffectsLive = false;
        Assert.IsFalse(Ask(runtime, Charger(), Victim(), 480), "role effects off");
        runtime.EffectsLive = true;
        Assert.IsFalse(Ask(runtime, null, Victim(), 480), "no charger");
        Assert.IsFalse(Ask(runtime, Charger(), null, 480), "no victim");
        Assert.IsFalse(Ask(runtime, Charger(), Victim(id: "plain"), 480), "no trait");
        Assert.IsFalse(Ask(runtime, Charger(), Victim(), 551), "over maxChargerWeight");
        Assert.IsFalse(Ask(runtime, Charger(), Victim(mounted: true), 480), "victim mounted");
        Assert.IsFalse(Ask(runtime, Charger(), Victim(wall: false), 480), "not in shield wall");
        Assert.IsFalse(Ask(runtime, Charger(), Victim(detached: true), 480), "detached");
        Assert.IsFalse(Ask(runtime, Charger(), Victim(shield: false), 480), "no shield in hand");
        Assert.IsFalse(Ask(runtime, Charger(x: -5f, y: 0f), Victim(), 480), "from rear");
        Assert.AreEqual(0, telemetry.Snapshot().ChargesHeld, "no declined check increments telemetry");

        Assert.IsTrue(Ask(runtime, Charger(), Victim(), 550), "all conditions hold at weight border");
        Assert.AreEqual(1, telemetry.Snapshot().ChargesHeld);
    }

    [DataTestMethod]
    [DataRow(30f, 100f, true)]
    [DataRow(180f, 2000f, true)]
    [DataRow(29.9f, 550f, false)]
    [DataRow(180.1f, 550f, false)]
    [DataRow(120f, 99.9f, false)]
    [DataRow(120f, 2000.1f, false)]
    [DataRow(float.NaN, 550f, false)]
    [DataRow(120f, float.PositiveInfinity, false)]
    public void Validator_EnforcesChargeDefenceLimits(float arc, float weight, bool valid)
    {
        var problem = TraitValidator.Problem(new TraitSet { ChargeDefence = new ChargeDefenceRow { ArcDegrees = arc, MaxChargerWeight = weight } });

        Assert.AreEqual(valid, problem == null, problem ?? "");
    }

    [TestMethod]
    public void DynamicCondition_RefusesChargeDefence()
    {
        var problem = TraitValidator.DynamicProblem(new TraitSet { ChargeDefence = new ChargeDefenceRow { ArcDegrees = 120f, MaxChargerWeight = 550f } });

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "ChargeDefence");
    }

    [TestMethod]
    public void ShippedShieldbearer_HasUnscaledChargeDefence()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var provider = new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
        var resolver = new TroopRoleResolver(provider, RaceManager(("cave_troll", 11), ("hill_troll", 12)));

        var defence = resolver.Resolve("gondor_mt_fountain_guard", "gondor", HumanRaceId).Traits.ChargeDefence;

        Assert.IsNotNull(defence);
        Assert.AreEqual(120f, defence!.ArcDegrees, Delta, "unique tier never scales arcDegrees");
        Assert.AreEqual(550f, defence.MaxChargerWeight, Delta, "unique tier never scales maxChargerWeight");
    }

    [TestMethod]
    public void Wiring_ModuleSetsChargeSeam_AndHookReusesBehindShieldWall()
    {
        var moduleSource = RepoPaths.ReadSource("Main/Features/TroopRoles/TroopRolesModule.cs", stripComments: true);
        var effectsSource = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Effects.cs", stripComments: true);

        StringAssert.Contains(moduleSource, "CombatMechanicsHooks.ShieldWallHoldsCharge = TroopRoleHooks.HoldsAgainstCharge;");
        StringAssert.Contains(effectsSource, "RoleEffectRunner.BehindShieldWall(");

        var previous = (TroopRoleHooks.Runtime, StaminaHooks.RoleMultipliers, StaminaHooks.RegenBoost, CareerTroopHooks.VictimFearFactor,
            SpawnAssignmentHooks.Runtime, FormationRoutingHooks.FunctionOf, CombatMechanicsHooks.ShieldWallHoldsCharge);
        try
        {
            CombatMechanicsHooks.ShieldWallHoldsCharge = null;
            using var container = new Container();
            container.RegisterInstance(Substitute.For<IPathService>());
            container.RegisterInstance(Substitute.For<IRaceManager>());
            container.RegisterInstance(Substitute.For<IModLogger>());
            container.RegisterInstance(Substitute.For<IRaceCombatModifiersResolver>());
            container.RegisterInstance(Substitute.For<ICareerAgentStatService>());
            container.RegisterInstance(Substitute.For<IDreadRegistry>());
            container.RegisterInstance(Substitute.For<ICoopSessionProvider>());
            container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
            var module = new TroopRolesModule();
            module.RegisterServices(container);
            module.InitializeStatics(container);

            Assert.IsNotNull(CombatMechanicsHooks.ShieldWallHoldsCharge);
            Assert.IsFalse(CombatMechanicsHooks.ShieldWallHoldsCharge!(null!, null!, 480));
        }
        finally
        {
            (TroopRoleHooks.Runtime, StaminaHooks.RoleMultipliers, StaminaHooks.RegenBoost, CareerTroopHooks.VictimFearFactor,
                SpawnAssignmentHooks.Runtime, FormationRoutingHooks.FunctionOf, CombatMechanicsHooks.ShieldWallHoldsCharge) = previous;
        }
    }
}

[TestClass]
[TestCategory("RequiresGame")]
public class ChargeDefenceDescriberTests
{
    private const string ExpectedLine = "Stands against horses: behind his shield in a Shield Wall or a Square, the weight of a horse alone does not floor him from the front";

    [TestMethod]
    public void TraitLines_ShowsLineWhenEffectsEnabled_AndHidesWhenDisabled()
    {
        var config = OneTroop("sb", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet
        {
            ChargeDefence = new ChargeDefenceRow { ArcDegrees = 120f, MaxChargerWeight = 550f },
        };
        var subject = new TroopRoleSubject("sb", "c", HumanRaceId, isHero: false);

        var on = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings { EnableRoleEffects = true }));
        var off = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings { EnableRoleEffects = false }));

        CollectionAssert.AreEqual(new[] { ExpectedLine }, on.TraitLines(subject).Select(l => l.ToString()).ToArray());
        Assert.AreEqual(0, off.TraitLines(subject).Count);
        Assert.AreEqual(0, on.Marks(subject).Count, "defensive trait leaves no hit mark");
    }

    [TestMethod]
    public void ModuleStringsXml_RegistersChargeDefenceKeyWithMatchingEnglishText()
    {
        var xml = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_module_strings.xml"));
        var entry = xml.Descendants("string").SingleOrDefault(e => (string?)e.Attribute("id") == "taom_troop_trait_charge_defence");

        Assert.IsNotNull(entry);
        Assert.AreEqual("{=taom_troop_trait_charge_defence}" + ExpectedLine, (string?)entry!.Attribute("text"));
    }
}
