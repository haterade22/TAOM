using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.LongDefeat.Domain;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.LongDefeat;

/// <summary>
/// The two decisions the Long Defeat adapters make that need no engine: which attacker the late <c>scale</c> sample reads (a roster soldier, never the commander or a summoned one), and the health
/// a felled soldier is brought to so <c>KillAgentCheat</c>'s blow of 2000 is lethal. The engine calls themselves are tied to these by source, and so is the wiring of the upgrade's filter and
/// tally (#1161), whose decisions are tested in <c>UpgradeTallyTests</c>.
/// </summary>
[TestClass]
public class LongDefeatAdapterRulesTests
{
    [TestMethod]
    public void FirstRoster_SkipsTheCommanderAndTheSummoned_ReadingTheOldestRosterSoldier()
    {
        var registry = new LongDefeatAgentRegistry();
        var commander = "commander";
        var summoned = "summoned";
        var roster = "roster";
        var later = "later";
        registry.Register(commander, AttackerRole.Commander);
        registry.Register(summoned, AttackerRole.Summoned);
        registry.Register(roster, AttackerRole.Roster);
        registry.Register(later, AttackerRole.Roster);

        Assert.AreSame(roster, LongDefeatEffectsAdapter.FirstRoster(new[] { commander, summoned, roster, later }, registry, _ => true));
        Assert.AreSame(later, LongDefeatEffectsAdapter.FirstRoster(new[] { commander, summoned, roster, later }, registry, a => a != roster));
    }

    [TestMethod]
    public void FirstRoster_FindsNoneWhenOnlyTheCommanderAndSummonsStand()
    {
        var registry = new LongDefeatAgentRegistry();
        registry.Register("commander", AttackerRole.Commander);
        registry.Register("summoned", AttackerRole.Summoned);

        Assert.IsNull(LongDefeatEffectsAdapter.FirstRoster(new[] { "commander", "summoned" }, registry, _ => true));
    }

    [TestMethod]
    public void FirstRoster_WithNoRegistry_TakesTheFirstThatFits()
    {
        Assert.AreEqual("b", LongDefeatEffectsAdapter.FirstRoster(new[] { "a", "b", "c" }, null, a => a != "a"));
    }

    [TestMethod]
    public void ReadScale_PicksItsAttackerThroughFirstRoster()
    {
        var body = Body("Main/Adapters/LongDefeatEffectsAdapter.cs", "public LdScaleSample ReadScale()");

        StringAssert.Contains(body, "FirstRoster(");
    }

    [TestMethod]
    public void FellHealth_BringsAnyHealthUnderTheBlowsDamage_AndLeavesLowerHealthAlone()
    {
        // Mission.KillAgentCheat inflicts 2000 (Mission.cs:6228), and Agent.HandleBlow kills only when the health left is under 1 (Agent.cs:5502-5533).
        Assert.IsTrue(LongDefeatBattlefieldAdapter.FellHealth(2415f) < 2000f);
        Assert.IsTrue(LongDefeatBattlefieldAdapter.FellHealth(4410f) < 2000f);
        Assert.AreEqual(37f, LongDefeatBattlefieldAdapter.FellHealth(37f));
        Assert.AreEqual(0f, LongDefeatBattlefieldAdapter.FellHealth(0f));
    }

    [TestMethod]
    public void Fell_WritesTheHealthBeforeTheBlow()
    {
        var body = Body("Main/Adapters/LongDefeatBattlefieldAdapter.cs", "public int Fell(int count)");

        var write = body.IndexOf("FellHealth(", System.StringComparison.Ordinal);
        var kill = body.IndexOf("KillAgentCheat(", System.StringComparison.Ordinal);
        Assert.IsTrue(write >= 0 && kill > write, "Fell must lower a standing soldier's health before KillAgentCheat");
    }

    [TestMethod]
    public void Read_MeansTheHealthOfTheSamePeopleRestDefendersHeals_RunnersIncluded()
    {
        // The field-care check compares the next tick's reading with RestDefenders' own read-back, so both walk every active human of the defending team with a limit, running away or not.
        var read = Body("Main/Adapters/LongDefeatBattlefieldAdapter.Diagnostics.cs", "public LdReading Read(");
        var rest = Body("Main/Adapters/LongDefeatBattlefieldAdapter.cs", "public LdRest RestDefenders(float share)");

        var health = read.IndexOf("agent.Health / ", System.StringComparison.Ordinal);
        var runner = read.IndexOf("defendersFleeing++", System.StringComparison.Ordinal);
        Assert.IsTrue(health >= 0 && runner > health, "the defenders' health is summed before the loop sets a runner aside");
        StringAssert.Contains(read, "healthShares / healthRead");
        StringAssert.Contains(rest, "!agent.IsHuman || !agent.IsActive() || !(limit > 0f)");
        StringAssert.Contains(read, "if (limit > 0f)");
    }

    [TestMethod]
    public void RestDefenders_ReadsEachHealthBackAfterTheWrite_SoTheCheckSeesWhatTheEngineKept()
    {
        var rest = Body("Main/Adapters/LongDefeatBattlefieldAdapter.cs", "public LdRest RestDefenders(float share)");

        var write = rest.IndexOf("agent.Health = ", System.StringComparison.Ordinal);
        var readBack = rest.IndexOf("after += agent.Health / limit", System.StringComparison.Ordinal);
        Assert.IsTrue(write >= 0 && readBack > write, "the mean after comes from the engine's stored health, not from the value written");
        StringAssert.Contains(rest, "Math.Min(limit, health + share * (limit - health))");
    }

    [TestMethod]
    public void Upgradable_SkipsRunnersAndPostArchers_AndBothUpgradeReadsGoThroughIt()
    {
        var body = Body("Main/Adapters/LongDefeatBattlefieldAdapter.Upgrades.cs", "private IEnumerable<Agent> Upgradable()");

        StringAssert.Contains(body, "!a.IsRunningAway", "Agent.OnFleeing nulls the formation and keeps the state, so a runner is still active");
        StringAssert.Contains(body, "a.Formation != null");
        StringAssert.Contains(body, "&& HasSpawnFloor(a)", "#1402: a man with no floor under his centre is replaced by one on the ground below");
        StringAssert.Contains(body, "!_postedByAgent.ContainsKey(a)", "the posts hold their archers by agent, and a strayed one leaves the posts formation");
        Assert.IsFalse(body.Contains("FormationIndex"), "#1401: a stranger the tactic put into the posts formation (index 4) is an upgradable soldier; only the registry keeps a post archer out");
        StringAssert.Contains(Body("Main/Adapters/LongDefeatBattlefieldAdapter.Upgrades.cs", "public IReadOnlyDictionary<string, int> StandingDefendersByTroop()"), "in Upgradable()",
            "the shop counts the soldiers the replace may take");
        StringAssert.Contains(Body("Main/Adapters/LongDefeatBattlefieldAdapter.Upgrades.cs", "public LdUpgradeReport ReplaceDefenders("), "= Upgradable().Where(",
            "the replace takes only the soldiers the shop counted");
    }

    [TestMethod]
    public void HasSpawnFloor_AsksTheQuestionTheNativeSpawnAsks()
    {
        var body = Body("Main/Adapters/LongDefeatBattlefieldAdapter.Upgrades.cs", "private bool HasSpawnFloor(Agent agent)");

        StringAssert.Contains(body, "GetGroundHeightAtPosition(");
        StringAssert.Contains(body, "BodyFlags.CommonCollisionExcludeFlagsForAgent", "the spawn's own flags: with others the ray can stop on a body that a soldier falls through");
        StringAssert.Contains(body, "<= UpgradeTally.LevelBand", "the band in which the check reads a replacement back");
    }

    [TestMethod]
    public void ReplaceDefenders_HandsEachSpawnToTheTally_WithItsActivityAndDistance()
    {
        var body = Body("Main/Adapters/LongDefeatBattlefieldAdapter.Upgrades.cs", "public LdUpgradeReport ReplaceDefenders(");

        StringAssert.Contains(body, "var active = fresh.IsActive();");
        StringAssert.Contains(body, "spawns.Add(new UpgradeSpawn(active, UpgradeTally.Moved(stood.AsVec2.Distance(at.AsVec2), stood.z - at.z), ",
            "the tally decides replaced and read back; the troop id cannot fail, because the engine copies it from the same object, and the place can; the ground distance within a height band, because a replacement may settle a little lower but not onto another floor (#1402)");
        StringAssert.Contains(body, "return UpgradeTally.Of(old.Count, spawns, FramePointRadius);");
    }

    // The gate rule's safety at Helm's Deep rests on this one comparison, and the fake field cannot hold a scene's heights: every visible gate, a strict greater-than, the doorway band added.
    // With Any, or without the band, a man in a doorway could count as above the walls and excuse himself (docs/reviews/rca-ld-gate-walls-2026-11-22.md).
    [TestMethod]
    public void HighLineClearsGates_ComparesTheHighLineWithEveryGatesDoorwayBand_Strictly()
    {
        var body = Body("Adapters/LongDefeatBattlefieldAdapter.Gates.cs", "public bool HighLineClearsGates");

        StringAssert.Contains(body, "_gates.Count > 0 && _gates.All(g => _highZ > g.GameEntity.GlobalPosition.z + GateRules.HeightBand)");
    }

    private static string Body(string relative, string header)
    {
        var path = RepoPaths.CSharpFiles("Main").Single(f => f.Replace('\\', '/').EndsWith("/" + relative));
        var source = RepoPaths.StripComments(File.ReadAllText(path));
        var start = source.IndexOf(header, System.StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, header + " not found in " + relative);
        var next = Regex.Match(source.Substring(start + header.Length), @"\n    (public|private|internal|protected)\b");
        return next.Success ? source.Substring(start, header.Length + next.Index) : source.Substring(start);
    }
}
