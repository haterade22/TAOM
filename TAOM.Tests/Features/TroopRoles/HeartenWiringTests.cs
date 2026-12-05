using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// Wiring, check-line, string-row and describer pins for Hearten (#1760).

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class HeartenWiringTests
{
    private const string Key = "m3";

    private static string Body(string source, string signature)
    {
        var start = source.IndexOf(signature, System.StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, "found " + signature);
        var end = source.IndexOf("\n    }", start, System.StringComparison.Ordinal);
        Assert.IsTrue(end > start, "end of " + signature);
        return source.Substring(start, end - start);
    }

    [TestMethod]
    public void TroopRoleChecks_Hearten_PassesSkipsAndFailsOnStandDownOrImpossibleCounts()
    {
        Assert.IsTrue(OutcomeLog.IsValidId(TroopRoleChecks.HeartenId));
        Assert.AreEqual("taom.troop-roles.hearten", TroopRoleChecks.HeartenId);

        var log = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(log, Key, new TroopRoleSnapshot
        {
            EffectsOn = true,
            HeartenSources = 4,
            HeartenRolls = 12,
            HeartenWins = 2,
            HeartenCleansed = 5,
            HeartenEffectsRemoved = 8,
        });
        log.Received(1).Pass(TroopRoleChecks.HeartenId, Key, "sources=4 rolls=12 wins=2 cleansed=5 effects=8");

        var stoodDown = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(stoodDown, Key, new TroopRoleSnapshot
        {
            EffectsOn = true,
            HeartenSources = 2,
            HeartenRolls = 1,
            HeartenStoodDown = true,
        });
        stoodDown.Received(1).Fail(TroopRoleChecks.HeartenId, Key, "reason=stood-down sources=2 rolls=1 wins=0 cleansed=0 effects=0");

        var badWins = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(badWins, Key, new TroopRoleSnapshot { EffectsOn = true, HeartenSources = 1, HeartenRolls = 1, HeartenWins = 2 });
        badWins.Received(1).Fail(TroopRoleChecks.HeartenId, Key, "sources=1 rolls=1 wins=2 cleansed=0 effects=0");

        var badEffects = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(badEffects, Key, new TroopRoleSnapshot { EffectsOn = true, HeartenSources = 1, HeartenRolls = 2, HeartenWins = 1, HeartenCleansed = 3, HeartenEffectsRemoved = 2 });
        badEffects.Received(1).Fail(TroopRoleChecks.HeartenId, Key, "sources=1 rolls=2 wins=1 cleansed=3 effects=2");

        var rollsNoSource = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(rollsNoSource, Key, new TroopRoleSnapshot { EffectsOn = true, HeartenRolls = 2 });
        rollsNoSource.Received(1).Fail(TroopRoleChecks.HeartenId, Key, "sources=0 rolls=2 wins=0 cleansed=0 effects=0");

        var off = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(off, Key, new TroopRoleSnapshot());
        off.Received(1).Skip(TroopRoleChecks.HeartenId, Key, "reason=effects-off");

        var noSources = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(noSources, Key, new TroopRoleSnapshot { EffectsOn = true });
        noSources.Received(1).Skip(TroopRoleChecks.HeartenId, Key, "reason=no-sources");

        var noRolls = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(noRolls, Key, new TroopRoleSnapshot { EffectsOn = true, HeartenSources = 2 });
        noRolls.Received(1).Skip(TroopRoleChecks.HeartenId, Key, "reason=no-rolls sources=2 rolls=0 wins=0 cleansed=0 effects=0");

        var noneCleansed = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(noneCleansed, Key, new TroopRoleSnapshot { EffectsOn = true, HeartenSources = 2, HeartenRolls = 4, HeartenWins = 1 });
        noneCleansed.Received(1).Skip(TroopRoleChecks.HeartenId, Key, "reason=none-cleansed sources=2 rolls=4 wins=1 cleansed=0 effects=0");
    }

    [TestMethod]
    public void HeartenWiring_AuraPulseDelegatesWithoutAddingIndexAccess_AndMissionLogicStaysUnder150Lines()
    {
        var runner = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/HeartenRunner.cs", stripComments: true);
        StringAssert.Contains(runner, "_runtime.EffectsLive");
        StringAssert.Contains(runner, "AgentSlotIdentity.IsCurrentOccupant(agent)");
        StringAssert.Contains(runner, "EffectVictims.CanAffect(man)");
        StringAssert.Contains(runner, "HeartenRules.Triggers(");
        StringAssert.Contains(runner, "HeartenRules.RemoveCount(");
        StringAssert.Contains(runner, "effects.Cleanse(");
        StringAssert.Contains(runner, "_runtime.EffectFeed.Heartened();");
        StringAssert.Contains(runner, "SoldierAt(agents, i)");
        StringAssert.Contains(runner, "!InReach(man.Formation, requiredFormation, captain)");
        StringAssert.Contains(runner, "ReferenceEquals(formation, required) || (formation != null && captain != null && ReferenceEquals(formation.Captain, captain))");
        StringAssert.Contains(runner, "CleanseTeam(team, formation, leader, maxToRemove)");
        StringAssert.Contains(runner, "CleanseTeam(team, null, null, maxToRemove)");
        StringAssert.Contains(runner, "if (cleansedMen > 0 && IsOnPlayerSide(mission, team))");
        Assert.IsFalse(Regex.IsMatch(Body(runner, "public void Tick("), @"\bnew\b"), "no allocation on tick");
        Assert.IsFalse(Regex.IsMatch(Body(runner, "private int CleanseTeam("), @"\bnew\b"), "no allocation on pulse walk");

        var pulse = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/AuraPulse.cs", stripComments: true);
        StringAssert.Contains(pulse, "_hearten.TryRegister(agent, now);");
        StringAssert.Contains(pulse, "_hearten.Tick(mission, now);");
        StringAssert.Contains(pulse, "_hearten.Clear();");
        StringAssert.Contains(pulse, "internal HeartenRunner Hearten => _hearten;");
        Assert.AreEqual(Regex.Matches(pulse, @"\.Index").Count, Regex.Matches(pulse, @"\.Index, ally,").Count);

        var end = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleMissionEnd.cs", stripComments: true);
        foreach (var field in new[] { "Sources", "Rolls", "Wins", "Cleansed", "EffectsRemoved", "StoodDown" })
            StringAssert.Contains(end, "pulse.Hearten." + field + ";");

        var adapter = RepoPaths.ReadSource("Client/Features/BattleHud/EffectFeedAdapter.cs", stripComments: true);
        StringAssert.Contains(adapter, "public void Heartened() => Send(default, heartened: true);");
        StringAssert.Contains(Body(adapter, "private void Send("), "heartened ? EffectFeedText.HeartenedLine() : EffectFeedText.LineOf(mark)");

        var logic = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRolesMissionLogic.cs");
        var decl = EntryPointLineCountGateTests.Parse(logic).Single(d => d.Name == "TroopRolesMissionLogic");
        Assert.IsTrue(decl.Lines < 150, "TroopRolesMissionLogic must stay under 150 lines: " + decl.Lines);
    }

    [TestMethod]
    public void EnglishModuleStrings_MatchHeartenFeedAndDescriberKeys()
    {
        var rows = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_module_strings.xml"))
            .Descendants("string")
            .ToDictionary(e => (string)e.Attribute("id")!, e => (string)e.Attribute("text")!);

        Assert.AreEqual("{=taom_effect_feed_heartened}Heartened", rows["taom_effect_feed_heartened"]);
        Assert.AreEqual(
            "{=taom_troop_trait_hearten_side}Hearten: every {SECONDS} s, a {CHANCE}% chance to clear bad effects from his side",
            rows["taom_troop_trait_hearten_side"]);
        Assert.AreEqual(
            "{=taom_troop_trait_hearten_formation}Hearten: every {SECONDS} s, a {CHANCE}% chance to clear bad effects from his formation",
            rows["taom_troop_trait_hearten_formation"]);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TroopRoleDescriber_HeartenLines_RenderSideAndFormation_AndRespectRoleEffectsOption()
    {
        var config = new TroopRolesConfig();
        config.Functions[TroopRoleFunction.Commander] = new TraitSet
        {
            Hearten = new HeartenRow { Chance = 0.05f, IntervalSeconds = 30f, Reach = "side", OneShare = 0.6f, TwoShare = 0.3f, AllShare = 0.1f },
        };
        config.Functions[TroopRoleFunction.Captain] = new TraitSet
        {
            Hearten = new HeartenRow { Chance = 0.08f, IntervalSeconds = 30f, Reach = "formation", OneShare = 0.6f, TwoShare = 0.3f, AllShare = 0.1f },
        };
        var on = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings { EnableRoleEffects = true }));
        var off = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings { EnableRoleEffects = false }));

        var commander = new TroopRoleSubject("h", null, HumanRaceId, isHero: true, isCommander: true);
        var captain = new TroopRoleSubject("h", null, HumanRaceId, isHero: true, isCommander: false);

        CollectionAssert.AreEqual(
            new[] { "Hearten: every 30 s, a 5% chance to clear bad effects from his side" },
            on.TraitLines(commander).Select(l => l.ToString()).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Hearten: every 30 s, a 8% chance to clear bad effects from his formation" },
            on.TraitLines(captain).Select(l => l.ToString()).ToArray());
        Assert.AreEqual(0, off.TraitLines(commander).Count);
        Assert.AreEqual(0, off.TraitLines(captain).Count);
    }

    [TestMethod]
    public void HeartenRunner_APanickedLeaderSkipsHisRoll_ButStaysScheduled_ForARallyEndsPanic()
    {
        var runner = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/HeartenRunner.cs", stripComments: true);

        Assert.IsTrue(Regex.IsMatch(runner, @"IsGone\(Agent agent\) =>\s+agent == null \|\| !AgentSlotIdentity\.IsCurrentOccupant\(agent\) \|\| !agent\.IsActive\(\);"),
            "the slot check before the native state read, and panic never drops a leader");
        StringAssert.Contains(Body(runner, "public void Tick(Mission mission, float now)"), "if (!(leader.CommonAIComponent?.IsPanicked ?? false))");
    }

    [TestMethod]
    public void TroopRoleChecks_Hearten_MoreEffectsThanSixAManCanHold_Fails()
    {
        var log = Substitute.For<IOutcomeLog>();
        TroopRoleChecks.Hearten(log, Key, new TroopRoleSnapshot
        {
            EffectsOn = true,
            HeartenSources = 1,
            HeartenRolls = 1,
            HeartenWins = 1,
            HeartenCleansed = 1,
            HeartenEffectsRemoved = 7,
        });
        log.Received(1).Fail(TroopRoleChecks.HeartenId, Key, "sources=1 rolls=1 wins=1 cleansed=1 effects=7");
    }
}
