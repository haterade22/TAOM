using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.MissionPerf;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class HoldBlockAndFrenzyTests
{
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private static TroopRoleRuntime NewRuntime(bool live = true, Func<string?, bool>? isMonster = null, string? wallTroop = null)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        if (wallTroop != null)
        {
            config.Troops[wallTroop] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Spear);
            config.CultureConditionals["c"] = new List<ConditionalRow>
            {
                new ConditionalRow(new ConditionWhen { Dynamic = new DynamicCondition(shieldWall: true) }, new TraitSet { HoldBlock = true }, new[] { TroopRoleFunction.Spear }),
            };
        }
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        if (isMonster != null)
            runtime.IsMonsterCrushAttacker = isMonster;
        return runtime;
    }

    private static Agent Man(string id)
    {
        var agent = (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));
        Set(agent, "_character", new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } });
        return agent;
    }

    private static void Set(Agent agent, string name, object value)
    {
        var field = typeof(Agent).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "Agent." + name + " no longer exists");
        var setter = new DynamicMethod("Set" + name, null, new[] { typeof(Agent), typeof(object) }, typeof(HoldBlockAndFrenzyTests).Module, skipVisibility: true);
        var il = setter.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(field!.FieldType.IsValueType ? OpCodes.Unbox_Any : OpCodes.Castclass, field.FieldType);
        il.Emit(OpCodes.Stfld, field);
        il.Emit(OpCodes.Ret);
        ((Action<Agent, object>)setter.CreateDelegate(typeof(Action<Agent, object>)))(agent, value);
    }

    private static TroopTraits ShieldWallHoldBlockTraits() =>
        TroopTraitsBuilder.Build(new TraitSet(), NoRaces, new[] { new DynamicRule(new DynamicCondition(shieldWall: true), null, null, false, holdBlock: true) });

    private static TroopTraits UnconditionalHoldBlockTraits() =>
        TroopTraitsBuilder.Build(new TraitSet { HoldBlock = true }, NoRaces);

    private static TroopTraits FrenzyTraits(float percent = 50f) =>
        TroopTraitsBuilder.Build(new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = percent } }, NoRaces);

    private static DynamicInputs WallInputs(bool shieldWall) =>
        new DynamicInputs(TeamReading.Unknown, new FormationReading(known: true, shieldWall: shieldWall, count: 20, square: false), 0f, 1f);

    // ---- The held block ----

    [TestMethod]
    public void HoldsAgainst_AManOnFootInTheWall_HoldsAMansBlowAndCounts()
    {
        var runtime = NewRuntime(isMonster: id => id == "cave_troll");

        Assert.IsTrue(TroopRoleHooks.HoldsAgainst(runtime, ShieldWallHoldBlockTraits(), WallInputs(shieldWall: true), defenderOnFoot: true, attackerIsHuman: true, attackerMonsterId: "human"));
        Assert.IsTrue(TroopRoleHooks.HoldsAgainst(runtime, UnconditionalHoldBlockTraits(), default, defenderOnFoot: true, attackerIsHuman: true, attackerMonsterId: null));
        Assert.AreEqual(2, runtime.Telemetry.Snapshot().BlocksHeld);
    }

    [DataTestMethod]
    [DataRow(false, true, true, "human", DisplayName = "the company stands in another order")]
    [DataRow(true, false, true, "human", DisplayName = "the defender rides or is no man")]
    [DataRow(true, true, false, "warg", DisplayName = "the attacker is no man")]
    [DataRow(true, true, true, "cave_troll", DisplayName = "the attacker is a listed monster")]
    public void HoldsAgainst_OneConditionMissing_DoesNotHoldAndCountsNothing(bool shieldWall, bool onFoot, bool human, string monster)
    {
        var runtime = NewRuntime(isMonster: id => id == "cave_troll");

        Assert.IsFalse(TroopRoleHooks.HoldsAgainst(runtime, ShieldWallHoldBlockTraits(), WallInputs(shieldWall), onFoot, human, monster));
        Assert.IsFalse(TroopRoleHooks.HoldsAgainst(runtime, TroopTraits.None, WallInputs(true), defenderOnFoot: true, attackerIsHuman: true, attackerMonsterId: "human"));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().BlocksHeld);
    }

    [DataTestMethod]
    [DataRow(false, true, true, "human", HoldMiss.NoWall, DisplayName = "the company stands in another order")]
    [DataRow(true, false, true, "human", HoldMiss.Mounted, DisplayName = "the defender rides or is no man")]
    [DataRow(true, true, false, "warg", HoldMiss.Beast, DisplayName = "the attacker is no man")]
    [DataRow(true, true, true, "cave_troll", HoldMiss.Beast, DisplayName = "the attacker is a listed monster")]
    public void HoldsAgainst_OneConditionMissing_CountsWhyOnce(bool shieldWall, bool onFoot, bool human, string monster, HoldMiss expected)
    {
        var runtime = NewRuntime(isMonster: id => id == "cave_troll");

        TroopRoleHooks.HoldsAgainst(runtime, ShieldWallHoldBlockTraits(), WallInputs(shieldWall), onFoot, human, monster);

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(1L, s.HoldNoWall + s.HoldMounted + s.HoldBeast + s.HoldDetached);
        Assert.AreEqual(1L, expected switch { HoldMiss.NoWall => s.HoldNoWall, HoldMiss.Mounted => s.HoldMounted, HoldMiss.Beast => s.HoldBeast, _ => s.HoldDetached });
    }

    [TestMethod]
    public void HoldsAgainst_AMissAndAHold_AllocateNothing()
    {
        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var runtime = NewRuntime(isMonster: id => id == "cave_troll");
        var traits = ShieldWallHoldBlockTraits();
        var open = WallInputs(false);
        var wall = WallInputs(true);
        TroopRoleHooks.HoldsAgainst(runtime, traits, open, true, true, "human");
        TroopRoleHooks.HoldsAgainst(runtime, traits, wall, true, true, "human");

        const int batch = 200;
        var allocated = long.MaxValue;
        for (var run = 0; run < 5 && allocated != 0; run++)
        {
            var before = AllocationCounter.ReadOrZero();
            for (var i = 0; i < batch; i++)
            {
                TroopRoleHooks.HoldsAgainst(runtime, traits, open, true, true, "human");
                TroopRoleHooks.HoldsAgainst(runtime, traits, wall, true, true, "human");
            }
            allocated = System.Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }

        Assert.AreEqual(0, allocated, "bytes for 200 misses and 200 holds");
        var s = runtime.Telemetry.Snapshot();
        Assert.IsTrue(s.HoldNoWall > batch && s.BlocksHeld > batch, "both paths ran");
    }

    /// <summary>An engine man without a native agent answers until his flags are asked, so each early exit is seen: one that went on would throw.</summary>
    [TestMethod]
    public void HoldBlock_NothingToHold_ReturnsTheVerdictBeforeItReadsTheAgents()
    {
        var previous = TroopRoleHooks.Runtime;
        try
        {
            var (attacker, plain, waller) = (Man("z"), Man("t"), Man("waller"));
            TroopRoleHooks.Runtime = null;
            Assert.IsTrue(TroopRoleHooks.HoldBlock(attacker, waller, verdict: true), "no runtime");
            var runtime = NewRuntime(wallTroop: "waller");
            TroopRoleHooks.Runtime = runtime;
            Assert.IsFalse(TroopRoleHooks.HoldBlock(attacker, waller, verdict: false), "nothing to take back");
            Assert.IsTrue(TroopRoleHooks.HoldBlock(attacker, plain, verdict: true), "no trait");
            Assert.IsTrue(TroopRoleHooks.HoldBlock(null, waller, verdict: true), "no attacker");
            runtime.Live = false;
            Assert.IsTrue(TroopRoleHooks.HoldBlock(attacker, waller, verdict: true), "the mission gate is closed");
            runtime.Live = true;
            runtime.SetConditions(new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false));
            Assert.IsTrue(runtime.ProfileOf(waller.Character).Traits.CanHoldBlock, "in a battle the wall's rule reaches him, so the next verdict is the detached one");
            Set(waller, "_detachment", Substitute.For<IDetachment>());
            Assert.IsTrue(TroopRoleHooks.HoldBlock(attacker, waller, verdict: true), "a man sent to a ladder stands in no wall");
            Assert.AreEqual(0, runtime.Telemetry.Snapshot().BlocksHeld);
            Assert.AreEqual(1L, runtime.Telemetry.Snapshot().HoldDetached, "the man sent away is counted");
            Assert.AreEqual(2L, runtime.Telemetry.Snapshot().Crushes, "the crushes on the plain man and on the man sent away; no verdict without both agents and an open gate");
        }
        finally { TroopRoleHooks.Runtime = previous; }
    }

    [TestMethod]
    public void Hooks_HandTheRulesTheValuesOfTheTwoAgents()
    {
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Crush.cs", stripComments: true);

        StringAssert.Contains(source, "return !HoldsAgainst(runtime, traits, in inputs, defender.IsHuman && !defender.HasMount, attacker.IsHuman, attacker.Monster?.StringId);");
        StringAssert.Contains(source, "FrenzyCrushFor(runtime, traits, attacker.Health, attacker.HealthLimit);");
        StringAssert.Contains(source, "|| attacker == null || !attacker.IsHuman)");
        StringAssert.Contains(RepoPaths.ReadSource("Main/Features/TroopRoles/TroopRolesModule.cs", stripComments: true),
            "runtime.IsMonsterCrushAttacker = crushThrough.IsMonsterAttacker;");
    }

    // ---- Frenzy ----

    [DataTestMethod]
    [DataRow(49.9f, 100f, true)]
    [DataRow(50f, 100f, false)]
    [DataRow(80f, 100f, false)]
    [DataRow(float.NaN, 100f, false)]
    [DataRow(-1f, 100f, false)]
    [DataRow(20f, 0f, false)]
    [DataRow(20f, float.NaN, false)]
    public void FrenzyCrushFor_ActsStrictlyBelowHalfOfTheHealthLimit(float health, float limit, bool acts)
    {
        var runtime = NewRuntime();

        Assert.AreEqual(acts ? true : (bool?)null, TroopRoleHooks.FrenzyCrushFor(runtime, FrenzyTraits(50f), health, limit));
        Assert.AreEqual(acts ? 1 : 0, runtime.Telemetry.Snapshot().FrenzySwings);
        Assert.IsNull(TroopRoleHooks.FrenzyCrushFor(runtime, TroopTraits.None, 10f, 100f), "no trait");
    }

    [TestMethod]
    public void FrenzyCrush_AThrustACouchedBlowAndAClosedGate_HaveNoOpinionBeforeTheAgentIsRead()
    {
        var previous = TroopRoleHooks.Runtime;
        try
        {
            var runtime = NewRuntime();
            TroopRoleHooks.Runtime = runtime;
            var attacker = Man("z");
            Assert.IsNull(TroopRoleHooks.FrenzyCrush(attacker, StrikeType.Thrust, isPassiveUsageHit: false));
            Assert.IsNull(TroopRoleHooks.FrenzyCrush(attacker, StrikeType.Swing, isPassiveUsageHit: true));
            Assert.IsNull(TroopRoleHooks.FrenzyCrush(null, StrikeType.Swing, isPassiveUsageHit: false));
            runtime.Live = false;
            Assert.IsNull(TroopRoleHooks.FrenzyCrush(attacker, StrikeType.Swing, isPassiveUsageHit: false));
            TroopRoleHooks.Runtime = null;
            Assert.IsNull(TroopRoleHooks.FrenzyCrush(attacker, StrikeType.Swing, isPassiveUsageHit: false));
        }
        finally { TroopRoleHooks.Runtime = previous; }
    }

    // ---- Merge, builder and validation ----

    [TestMethod]
    public void Merge_HoldBlockCombinesByOr_AndOverrideReplaces()
    {
        Assert.AreEqual(true, TraitMerge.Combine(new TraitSet { HoldBlock = true }, 1.5f, new TraitSet(), 1f).HoldBlock);
        Assert.AreEqual(false, TraitMerge.Combine(new TraitSet { HoldBlock = false }, 1f, new TraitSet { HoldBlock = false }, 1f).HoldBlock);
        Assert.IsNull(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f).HoldBlock);
        Assert.AreEqual(false, TraitMerge.Replace(new TraitSet { HoldBlock = true }, new TraitSet { HoldBlock = false }).HoldBlock);
    }

    [TestMethod]
    public void Merge_FrenzyNeverScales_SecondRowWins_OverrideReplaces()
    {
        var scaled = TraitMerge.Combine(new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = 50f } }, 1.75f, null, 1f);
        var both = TraitMerge.Combine(new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = 40f } }, 1.5f,
            new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = 60f } }, 1.5f);
        var replaced = TraitMerge.Replace(new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = 50f } },
            new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = 30f } });

        Assert.AreEqual(50f, scaled.Frenzy!.BelowHealthPercent, 0.0001f);
        Assert.AreEqual(60f, both.Frenzy!.BelowHealthPercent, 0.0001f);
        Assert.AreEqual(30f, replaced.Frenzy!.BelowHealthPercent, 0.0001f);
    }

    [DataTestMethod]
    [DataRow(10f, true)]
    [DataRow(50f, true)]
    [DataRow(90f, true)]
    [DataRow(9.9f, false)]
    [DataRow(90.1f, false)]
    [DataRow(0f, false)]
    [DataRow(-10f, false)]
    [DataRow(float.NaN, false)]
    [DataRow(float.PositiveInfinity, false)]
    public void Validator_FrenzyBelowHealthPercent_AcceptsTenToNinetyOnly(float percent, bool valid)
    {
        var problem = TraitValidator.Problem(new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = percent } });

        Assert.AreEqual(valid, problem == null, problem);
    }

    [TestMethod]
    public void DynamicValidator_AcceptsHoldBlockTrue_RefusesHoldBlockFalseAndFrenzy()
    {
        Assert.IsNull(TraitValidator.DynamicProblem(new TraitSet { HoldBlock = true }));
        Assert.IsNotNull(TraitValidator.DynamicProblem(new TraitSet { HoldBlock = false }));
        Assert.IsNotNull(TraitValidator.DynamicProblem(new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = 50f } }));
    }

    // ---- Telemetry thread-safety and reset ----

    [TestMethod]
    public void Telemetry_CountBlockHeldAndFrenzySwing_ThreadSafeAndResettable()
    {
        var telemetry = new TroopRoleTelemetry();

        Parallel.For(0, 8, _ =>
        {
            for (var i = 0; i < 500; i++)
            {
                telemetry.CountBlockHeld();
                telemetry.CountFrenzySwing();
            }
        });

        var s = telemetry.Snapshot();
        Assert.AreEqual(4000, s.BlocksHeld);
        Assert.AreEqual(4000, s.FrenzySwings);

        telemetry.Reset();
        var after = telemetry.Snapshot();
        Assert.AreEqual(0, after.BlocksHeld);
        Assert.AreEqual(0, after.FrenzySwings);
    }

    // ---- Describer lines ----

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Describer_HoldBlockAndFrenzy_WriteExpectedLinesWithoutRepeatingShieldWall()
    {
        var config = OneTroop("wall_man", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Troops["static_man"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Troops["z_man"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Berserker);
        config.CultureConditionals["c"] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Dynamic = new DynamicCondition(shieldWall: true) }, new TraitSet { HoldBlock = true },
                new[] { TroopRoleFunction.Line }),
        };
        config.Functions[TroopRoleFunction.Spear] = new TraitSet { HoldBlock = true };
        config.Functions[TroopRoleFunction.Berserker] = new TraitSet { Frenzy = new FrenzyRow { BelowHealthPercent = 50f } };
        var resolver = Resolver(config);
        var describer = new TroopRoleDescriber(resolver, new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));

        var wallLines = describer.TraitLines(new TroopRoleSubject("wall_man", "c", HumanRaceId, false)).Select(l => l.ToString()).ToArray();
        var staticLines = describer.TraitLines(new TroopRoleSubject("static_man", "c", HumanRaceId, false)).Select(l => l.ToString()).ToArray();
        var frenzyLines = describer.TraitLines(new TroopRoleSubject("z_man", "c", HumanRaceId, false)).Select(l => l.ToString()).ToArray();

        CollectionAssert.AreEqual(new[] { "Steady block: in a shield wall no man's swing breaks his guard; a troll's does" }, wallLines);
        CollectionAssert.AreEqual(new[] { "Steady block: no man's swing breaks his guard; a troll's does" }, staticLines);
        CollectionAssert.AreEqual(new[] { "Frenzy: below 50% of his health his swing breaks a guard, but no steady block" }, frenzyLines);
    }

    // ---- Shipped data ----

    [TestMethod]
    public void ShippedData_ExactNineCulturesHaveShieldWallHoldBlockForTheFourFootFunctions()
    {
        var config = ShippedConfig();
        var expectedCultures = new[] { "gondor", "gondor_soldiers", "arthedain", "cardolan", "erebor", "eredluin", "erebor_warriors", "khuzait", "rhun_raiders" };
        var expectedFunctions = new[] { TroopRoleFunction.Line, TroopRoleFunction.Spear, TroopRoleFunction.Pike, TroopRoleFunction.Shieldbearer };

        var actual = config.CultureConditionals
            .Where(kv => kv.Value.Any(r => r.Traits.HoldBlock == true))
            .Select(kv => kv.Key)
            .OrderBy(k => k)
            .ToArray();

        CollectionAssert.AreEqual(expectedCultures.OrderBy(k => k).ToArray(), actual);
        foreach (var culture in expectedCultures)
        {
            var row = config.CultureConditionals[culture].Single(r => r.Traits.HoldBlock == true);
            Assert.IsTrue(row.When.Dynamic is { ShieldWall: true }, culture);
            CollectionAssert.AreEquivalent(expectedFunctions, row.Functions!.ToArray(), culture);
        }
    }

    [TestMethod]
    public void ShippedData_OnlyTheTwoTroopsOfTheBerserkerRaceHaveFrenzy_AtFiftyPercentUnscaled()
    {
        var config = ShippedConfig();
        var resolver = new TroopRoleResolver(ShippedProvider(), RaceManager());
        var ofTheRace = CharacterRaces().Where(kv => kv.Value == "berserker" && config.Troops.ContainsKey(kv.Key)).Select(kv => kv.Key).ToArray();

        var withFrenzy = config.Troops.Keys.Where(id => resolver.Resolve(id, "isengard", HumanRaceId).Traits.Frenzy != null).ToArray();

        CollectionAssert.AreEquivalent(new[] { "urukhai_berserker", "urukhai_nazg_hai" }, withFrenzy);
        CollectionAssert.AreEquivalent(ofTheRace, withFrenzy, "a new troop of the race needs its own row");
        Assert.IsTrue(config.Races.Values.All(r => r.Frenzy == null), "a race row would give it to heroes and to every troop of the race");
        foreach (var id in withFrenzy)
            Assert.AreEqual(50f, resolver.Resolve(id, "isengard", HumanRaceId).Traits.Frenzy!.BelowHealthPercent, 0.0001f, id + " must not scale with Isengard's tier");
    }

    private static TroopRolesConfig ShippedConfig() => ShippedProvider().GetConfig();

    private static TroopRolesConfigProvider ShippedProvider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static Dictionary<string, string?> CharacterRaces()
    {
        var races = new Dictionary<string, string?>();
        foreach (var file in Directory.EnumerateFiles(RepoPaths.RepoPath("Main", "_Module", "ModuleData"), "*.xml", SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Languages/"))
                continue;
            XDocument doc;
            try { doc = XDocument.Load(file); }
            catch (System.Xml.XmlException) { continue; }
            foreach (var npc in doc.Descendants("NPCCharacter"))
                if ((string?)npc.Attribute("id") is { } id && !races.ContainsKey(id))
                    races[id] = (string?)npc.Attribute("race");
        }
        return races;
    }
}
