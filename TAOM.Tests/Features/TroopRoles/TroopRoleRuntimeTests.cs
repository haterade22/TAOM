using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The mission-time boundary: the runtime reads id, culture and race off an engine character on a cache miss, a
// hero gets no role, and the static facade the models will call answers None until the runtime is live. These build
// engine characters, so they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleRuntimeTests
{
    private sealed class HeroCharacter : BasicCharacterObject
    {
        public override bool IsHero => true;
    }

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Troop(string id, string culture, int race) =>
        new BasicCharacterObject { StringId = id, Race = race, Culture = new BasicCultureObject { StringId = culture } };

    private static TroopRoleRuntime NewRuntime(TroopRolesConfig config, params (string Name, int Id)[] races) =>
        new TroopRoleRuntime(Resolver(config, races), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());

    [TestMethod]
    public void ProfileOf_Troop_ResolvesFromItsIdCultureAndRace_AndKeepsTheAnswer()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        config.Cultures["c"] = new CultureRow { Scale = 2f };
        var runtime = NewRuntime(config);
        var troop = Troop("t", "c", HumanRaceId);

        var profile = runtime.ProfileOf(troop);

        Assert.IsTrue(profile.HasRole);
        Assert.AreEqual(0.3f, profile.Traits.MissileWardChance, 0.0001f, "his culture's scale applies");
        Assert.AreSame(profile, runtime.ProfileOf(troop));
    }

    [TestMethod]
    public void ProfileOf_TroopOfARaceRow_GetsTheRaceTraits()
    {
        var config = new TroopRolesConfig();
        config.Races["troll"] = new TraitSet { BonusVs = new BonusVsRow { MountedPercent = 20 } };
        var runtime = NewRuntime(config, ("troll", TrollRaceId));

        var profile = runtime.ProfileOf(Troop("troll_brute", "c", TrollRaceId));

        Assert.IsFalse(profile.HasRole);
        Assert.AreEqual(20f, profile.Traits.BonusVs!.MountedPercent, 0.0001f);
    }

    private static TroopRolesConfig HeroConfig()
    {
        var config = OneTroop("lord", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = Ward(0.5f);
        config.Functions[TroopRoleFunction.Captain] = Ward(0.2f);
        config.Functions[TroopRoleFunction.Commander] = Ward(0.4f);
        return config;
    }

    [TestMethod]
    public void ProfileOf_Hero_IsACaptain_EvenWithAGeneratedRowForHisId()
    {
        var runtime = NewRuntime(HeroConfig());
        var hero = new HeroCharacter { StringId = "lord" };

        var profile = runtime.ProfileOf(hero);

        Assert.AreEqual(TroopRoleFunction.Captain, profile.Function);
        Assert.AreEqual(0.2f, profile.Traits.MissileWardChance, 0.0001f);
    }

    [TestMethod]
    public void NameGeneral_UpgradesACachedCaptain_ToACommander()
    {
        var runtime = NewRuntime(HeroConfig());
        var general = new HeroCharacter { StringId = "lord" };
        var other = new HeroCharacter { StringId = "lord" };
        var asCaptain = runtime.ProfileOf(general);
        Assert.AreEqual(TroopRoleFunction.Captain, runtime.ProfileOf(other).Function);

        runtime.NameGeneral(general);

        var asCommander = runtime.ProfileOf(general);
        Assert.AreNotSame(asCaptain, asCommander);
        Assert.AreEqual(TroopRoleFunction.Commander, asCommander.Function);
        Assert.AreEqual(0.4f, asCommander.Traits.MissileWardChance, 0.0001f);
        Assert.AreEqual(TroopRoleFunction.Captain, runtime.ProfileOf(other).Function, "only the named character changes");
    }

    [TestMethod]
    public void NameGeneral_BeforeTheFirstRead_ResolvesACommander()
    {
        var runtime = NewRuntime(HeroConfig());
        var general = new HeroCharacter { StringId = "lord" };

        runtime.NameGeneral(general);

        Assert.AreEqual(TroopRoleFunction.Commander, runtime.ProfileOf(general).Function);
    }

    [TestMethod]
    public void NameGeneral_ANonHero_KeepsHisTroopRole()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = Ward(0.5f);
        config.Functions[TroopRoleFunction.Commander] = Ward(0.4f);
        var runtime = NewRuntime(config);
        var troop = Troop("t", "c", HumanRaceId);

        runtime.NameGeneral(troop);

        Assert.AreEqual(TroopRoleFunction.Shieldbearer, runtime.ProfileOf(troop).Function);
    }

    [TestMethod]
    public void NameGeneral_Null_ChangesNothing()
    {
        var runtime = NewRuntime(HeroConfig());

        runtime.NameGeneral(null);

        Assert.AreEqual(TroopRoleFunction.Captain, runtime.ProfileOf(new HeroCharacter { StringId = "lord" }).Function);
    }

    [TestMethod]
    public void Clear_ForgetsTheGenerals()
    {
        var runtime = NewRuntime(HeroConfig());
        var general = new HeroCharacter { StringId = "lord" };
        runtime.NameGeneral(general);

        runtime.Clear();

        Assert.AreEqual(TroopRoleFunction.Captain, runtime.ProfileOf(general).Function);
    }

    [TestMethod]
    public void ProfileOf_Null_ReturnsNone()
    {
        Assert.AreSame(TroopRoleProfile.None, NewRuntime(new TroopRolesConfig()).ProfileOf(null));
    }

    [TestMethod]
    public void Clear_StopsBeingLive_AndForgetsTheCache()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        var runtime = NewRuntime(config);
        var troop = Troop("t", "c", HumanRaceId);
        runtime.Live = true;
        var before = runtime.ProfileOf(troop);

        runtime.Clear();

        Assert.IsFalse(runtime.Live);
        Assert.AreNotSame(before, runtime.ProfileOf(troop));
    }

    [TestMethod]
    public void Hooks_ProfileOf_NoRuntime_ReturnsNone()
    {
        TroopRoleHooks.Runtime = null;

        Assert.AreSame(TroopRoleProfile.None, TroopRoleHooks.ProfileOf(Troop("t", "c", HumanRaceId)));
    }

    [TestMethod]
    public void Hooks_ProfileOf_RuntimeNotLive_ReturnsNone()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        TroopRoleHooks.Runtime = NewRuntime(config);

        Assert.AreSame(TroopRoleProfile.None, TroopRoleHooks.ProfileOf(Troop("t", "c", HumanRaceId)));
    }

    [TestMethod]
    public void Hooks_ProfileOf_RuntimeLive_ReturnsTheRole()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        var runtime = NewRuntime(config);
        runtime.Live = true;
        TroopRoleHooks.Runtime = runtime;

        var profile = TroopRoleHooks.ProfileOf(Troop("t", "c", HumanRaceId));

        Assert.IsTrue(profile.HasRole);
        Assert.AreEqual(TroopRoleWeight.Heavy, profile.Weight);
    }

    [TestMethod]
    public void Clear_ResetsTheMissionsCounts()
    {
        var runtime = NewRuntime(HeroConfig());
        runtime.Telemetry.CountCall();
        runtime.Telemetry.CountPierced();

        runtime.Clear();

        var s = runtime.Telemetry.Snapshot();
        Assert.AreEqual(0, s.Calls);
        Assert.AreEqual(0, s.Pierced);
    }

    [TestMethod]
    public void CommanderCount_CountsTheHeroesNamedGeneral_NotATroopNorAnUnnamedHero()
    {
        var config = HeroConfig();
        config.Troops["t"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        var runtime = NewRuntime(config);
        runtime.Live = true;
        runtime.NameGeneral(new HeroCharacter { StringId = "lord" });
        runtime.NameGeneral(new HeroCharacter { StringId = "other" });
        runtime.NameGeneral(Troop("t", "c", HumanRaceId));
        runtime.ProfileOf(new HeroCharacter { StringId = "captain" });

        Assert.AreEqual(2, runtime.CommanderCount());
    }

    [TestMethod]
    public void CommanderCount_AfterClear_IsZero()
    {
        var runtime = NewRuntime(HeroConfig());
        runtime.NameGeneral(new HeroCharacter { StringId = "lord" });

        runtime.Clear();

        Assert.AreEqual(0, runtime.CommanderCount());
    }

    // ---- the mission's conditions (#1652, slice 1) ----

    private static MissionConditions Night() => new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);

    private static MissionConditions Day() => new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);

    private static TroopRolesConfig NightMightConfig()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.FunctionConditionals[TroopRoleFunction.Line] = new System.Collections.Generic.List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, new TraitSet { Might = new MightRow { MeleePercent = -20f } }, null),
        };
        config.Functions[TroopRoleFunction.Shieldbearer] = Ward(0.5f);
        config.Functions[TroopRoleFunction.Captain] = Ward(0.2f);
        config.FunctionConditionals[TroopRoleFunction.Captain] = new System.Collections.Generic.List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, new TraitSet { Might = new MightRow { MeleePercent = 5f } }, null),
        };
        return config;
    }

    [TestMethod]
    public void Conditions_AreNeutralUntilTheMissionSetsThem()
    {
        var runtime = NewRuntime(NightMightConfig());

        Assert.IsFalse(runtime.Conditions.InMission);
        Assert.AreEqual(LightCondition.None, runtime.Conditions.Light);
        Assert.IsNull(runtime.ProfileOf(Troop("t", "c", HumanRaceId)).Traits.Might, "a conditional row waits for a mission that says it is night");
    }

    [TestMethod]
    public void SetConditions_MakesTheProfilesResolveUnderThem()
    {
        var runtime = NewRuntime(NightMightConfig());

        runtime.SetConditions(Night());

        Assert.AreEqual(Night(), runtime.Conditions);
        Assert.AreEqual(-20f, runtime.ProfileOf(Troop("t", "c", HumanRaceId)).Traits.Might!.MeleePercent, 0.0001f);
        Assert.AreEqual(5f, runtime.ProfileOf(new HeroCharacter { StringId = "lord" }).Traits.Might!.MeleePercent, 0.0001f, "a hero's function row too");
    }

    [TestMethod]
    public void SetConditions_ByDay_LeavesTheConditionalRowOut()
    {
        var runtime = NewRuntime(NightMightConfig());

        runtime.SetConditions(Day());

        Assert.IsNull(runtime.ProfileOf(Troop("t", "c", HumanRaceId)).Traits.Might);
    }

    [TestMethod]
    public void SetConditions_ForgetsProfilesCachedBefore_SoNoneIsBuiltWithoutThem()
    {
        var runtime = NewRuntime(NightMightConfig());
        var troop = Troop("t", "c", HumanRaceId);
        var before = runtime.ProfileOf(troop);
        Assert.IsNull(before.Traits.Might);

        runtime.SetConditions(Night());

        var after = runtime.ProfileOf(troop);
        Assert.AreNotSame(before, after);
        Assert.IsNotNull(after.Traits.Might);
    }

    [TestMethod]
    public void Clear_ResetsTheConditionsToNeutral_AndNoProfileOfOneMissionIsReadInTheNext()
    {
        var runtime = NewRuntime(NightMightConfig());
        var troop = Troop("t", "c", HumanRaceId);
        runtime.SetConditions(Night());
        Assert.IsNotNull(runtime.ProfileOf(troop).Traits.Might);

        runtime.Clear();

        Assert.IsFalse(runtime.Conditions.InMission, "neutral again");
        Assert.IsNull(runtime.ProfileOf(troop).Traits.Might, "the night mission's profile is gone");
        runtime.SetConditions(Day());
        Assert.IsNull(runtime.ProfileOf(troop).Traits.Might, "and a day mission builds its own");
    }

    [TestMethod]
    public void SetConditions_AfterAGeneralWasNamed_KeepsTheGeneral()
    {
        var runtime = NewRuntime(NightMightConfig());
        var general = new HeroCharacter { StringId = "lord" };
        runtime.NameGeneral(general);

        runtime.SetConditions(Night());

        Assert.AreEqual(TroopRoleFunction.Commander, runtime.ProfileOf(general).Function, "only the cache is cleared, not who is general");
    }
}
