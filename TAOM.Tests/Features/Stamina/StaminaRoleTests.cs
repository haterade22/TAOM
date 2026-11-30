using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.Stamina;
using TAOM.Features.Stamina.Domain;
using TAOM.Features.Stamina.Hooks;
using TaleWorlds.Core;

// A troop's role multiplies its stamina pool and regeneration (#1649): one more factor in the product of the race and the
// culture, inside the same limits. The rules are StaminaService.Profile's; the hook that supplies the role is
// StaminaHooks.RoleMultipliers, which the Troop Roles module sets, so Stamina never names Troop Roles.

namespace TAOM.Tests.Features.Stamina;

[TestClass]
public class StaminaRoleTests
{
    private const float Delta = 0.0001f;
    private static readonly StaminaEconomy E = StaminaEconomy.Default;

    // The pool is 130 at tier 3; the multipliers are kept in 0.7 to 1.6.
    private static StaminaPeoples Peoples(Dictionary<string, StaminaPeople>? races = null, Dictionary<string, StaminaPeople>? cultures = null) =>
        new StaminaPeoples(
            new Dictionary<string, StaminaPeople>(races ?? new Dictionary<string, StaminaPeople>(), StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, StaminaPeople>(cultures ?? new Dictionary<string, StaminaPeople>(), StringComparer.OrdinalIgnoreCase),
            0.7f, 1.6f, 10f, 60f, 1.35f);

    private static StaminaProfile Profile(StaminaPeoples peoples, (float pool, float regen)? role, string? race = null, string? culture = null) =>
        StaminaService.Profile(E, peoples, tier: 3, hero: false, heroLevel: 0, race, culture, armourKg: 0f, role);

    [TestMethod]
    public void Profile_RoleMultipliesThenClamps()
    {
        var peoples = Peoples(races: new Dictionary<string, StaminaPeople> { ["orc"] = new StaminaPeople(1.3f, 1.3f, false) });

        var within = Profile(peoples, (1.1f, 0.9f), race: "orc");
        Assert.AreEqual(130f * 1.3f * 1.1f, within.Pool, Delta, "race times role");
        Assert.AreEqual(1.3f * 0.9f, within.RegenFactor, Delta);

        var over = Profile(peoples, (1.5f, 1.5f), race: "orc");
        Assert.AreEqual(130f * 1.6f, over.Pool, Delta, "1.3 x 1.5 = 1.95 stops at the maximum");
        Assert.AreEqual(1.6f, over.RegenFactor, Delta);

        var under = Profile(peoples, (0.4f, 0.4f), race: "orc");
        Assert.AreEqual(130f * 0.7f, under.Pool, Delta, "1.3 x 0.4 = 0.52 stops at the minimum");
        Assert.AreEqual(0.7f, under.RegenFactor, Delta);
    }

    [TestMethod]
    public void Profile_RoleAlone_ScalesThePlainPool()
    {
        var profile = Profile(Peoples(), (1.2f, 1.1f));

        Assert.AreEqual(130f * 1.2f, profile.Pool, Delta);
        Assert.AreEqual(1.1f, profile.RegenFactor, Delta);
        Assert.AreEqual(1f, profile.CostFactor, Delta, "the role does not touch the armour's cost");
    }

    [TestMethod]
    public void Profile_RaceCultureAndRole_AllMultiply()
    {
        var peoples = Peoples(
            races: new Dictionary<string, StaminaPeople> { ["orc"] = new StaminaPeople(0.9f, 1f, false) },
            cultures: new Dictionary<string, StaminaPeople> { ["c"] = new StaminaPeople(1.1f, 1.2f, false) });

        var profile = Profile(peoples, (1.2f, 0.9f), race: "orc", culture: "c");

        Assert.AreEqual(130f * 0.9f * 1.1f * 1.2f, profile.Pool, Delta);
        Assert.AreEqual(1.2f * 0.9f, profile.RegenFactor, Delta);
    }

    [TestMethod]
    public void Profile_NullRole_Unchanged()
    {
        var peoples = Peoples(races: new Dictionary<string, StaminaPeople> { ["elf"] = new StaminaPeople(1.3f, 1.4f, false) });

        var without = StaminaService.Profile(E, peoples, 3, false, 0, "elf", null, 12f);
        var withNull = StaminaService.Profile(E, peoples, 3, false, 0, "elf", null, 12f, role: null);
        var neutral = Profile(peoples, (1f, 1f), race: "elf");

        foreach (var profile in new[] { withNull, neutral })
        {
            Assert.AreEqual(without.Pool, profile.Pool, Delta);
            Assert.AreEqual(without.RegenFactor, profile.RegenFactor, Delta);
        }
        Assert.AreEqual(without.Pool, Profile(peoples, null, race: "elf").Pool, Delta);
        Assert.AreEqual(130f * 1.3f, without.Pool, Delta);
        Assert.AreEqual(without.CostFactor, withNull.CostFactor, Delta);
    }

    [DataTestMethod]
    [DataRow(float.NaN, 1f)]
    [DataRow(1f, float.NaN)]
    [DataRow(float.PositiveInfinity, 1f)]
    [DataRow(1f, float.NegativeInfinity)]
    [DataRow(-1f, 1f)]
    [DataRow(1f, -0.5f)]
    public void Profile_NaNRole_Unchanged(float rolePool, float roleRegen)
    {
        var peoples = Peoples(
            races: new Dictionary<string, StaminaPeople> { ["elf"] = new StaminaPeople(1.3f, 1.4f, false) },
            cultures: new Dictionary<string, StaminaPeople> { ["c"] = new StaminaPeople(1.1f, 1.1f, false) });
        var plain = Profile(peoples, null, race: "elf", culture: "c");

        var profile = Profile(peoples, (rolePool, roleRegen), race: "elf", culture: "c");

        Assert.AreEqual(plain.Pool, profile.Pool, Delta, "the race and the culture stay, the bad half is dropped");
        Assert.AreEqual(plain.RegenFactor, profile.RegenFactor, Delta);
        Assert.AreEqual(130f * 1.3f * 1.1f, profile.Pool, Delta);
    }

    [TestMethod]
    public void Profile_OneBadHalf_DropsOnlyThatHalf()
    {
        var profile = Profile(Peoples(), (float.NaN, 1.2f));

        Assert.AreEqual(130f, profile.Pool, Delta);
        Assert.AreEqual(1.2f, profile.RegenFactor, Delta);
    }

    [TestMethod]
    public void Profile_ExemptPeople_HasNoStaminaWhateverTheRole()
    {
        var peoples = Peoples(races: new Dictionary<string, StaminaPeople> { ["wraith"] = new StaminaPeople(1f, 1f, true) });

        var profile = Profile(peoples, (1.5f, 1.5f), race: "wraith");

        Assert.IsTrue(profile.Exempt);
        Assert.AreEqual(0f, profile.Pool);
    }

    [TestMethod]
    public void Profile_ZeroRole_StopsAtTheMinimum_NotAtZero()
    {
        var profile = Profile(Peoples(), (0f, 0f));

        Assert.AreEqual(130f * 0.7f, profile.Pool, Delta);
        Assert.AreEqual(0.7f, profile.RegenFactor, Delta);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Hook_Unset_EnrolAsToday()
    {
        var previous = StaminaHooks.RoleMultipliers;
        try
        {
            StaminaHooks.RoleMultipliers = null;

            // What Enrol hands to Profile when no feature sets the hook: nothing, so the profile is the one it always was.
            Assert.IsNull(StaminaHooks.RoleOf(new BasicCharacterObject()));
            Assert.IsNull(StaminaHooks.RoleOf(null));
        }
        finally
        {
            StaminaHooks.RoleMultipliers = previous;
        }
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Hook_Set_IsAskedOncePerCharacter_AndItsAnswerPassesThrough()
    {
        var previous = StaminaHooks.RoleMultipliers;
        try
        {
            BasicCharacterObject? asked = null;
            StaminaHooks.RoleMultipliers = c =>
            {
                asked = c;
                return (1.2f, 0.8f);
            };
            var character = new BasicCharacterObject();

            var role = StaminaHooks.RoleOf(character);

            Assert.AreSame(character, asked);
            Assert.AreEqual(1.2f, role!.Value.pool, Delta);
            Assert.AreEqual(0.8f, role.Value.regen, Delta);
        }
        finally
        {
            StaminaHooks.RoleMultipliers = previous;
        }
    }

    [TestMethod]
    public void Enrol_AsksTheHookForTheCharacter_AndPassesTheRoleToProfile()
    {
        var ticker = TAOM.Tests.Infrastructure.RepoPaths.ReadSource("Main/Features/Stamina/Hooks/StaminaTicker.cs", stripComments: true);

        StringAssert.Contains(ticker, "var role = StaminaHooks.RoleOf(character);");
        StringAssert.Contains(ticker, "agent.SpawnEquipment?.GetTotalWeightOfArmor(true) ?? 0f, role);");
    }

    [TestMethod]
    public void StaminaFeature_NamesNoTroopRolesType()
    {
        foreach (var path in System.IO.Directory.GetFiles(TAOM.Tests.Infrastructure.RepoPaths.RepoPath("Main", "Features", "Stamina"), "*.cs", System.IO.SearchOption.AllDirectories))
            Assert.IsFalse(TAOM.Tests.Infrastructure.RepoPaths.MentionsOutsideComments(path, "TroopRoles"), path);
    }
}
