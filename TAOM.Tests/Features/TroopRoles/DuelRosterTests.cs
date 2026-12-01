using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The armies of the roles_duel step (#1670): one troop against one troop, the ids and the counts from the arm file, A on the side the arm file names. The hero is not an army: the roster never lists him,
/// and Missing checks him as it does for every step. The row, its handler and its cannot-share rule are here too.
/// </summary>
[TestClass]
public class DuelRosterTests
{
    private const string Step = "roles_duel";
    private static readonly DuelArmies Armies = new("troop_a", 30, "troop_b", 20, true);

    // ---- the armies ----

    [TestMethod]
    public void TheArmies_AreTheTwoTroopsAndNothingElse_AOnThePlayersSide()
    {
        foreach (var steps in new[] { Step, "enter,roles_duel", " Roles_Duel " })
        {
            var player = SeatTrialRoster.PlayerFor(steps, Armies);
            var enemy = SeatTrialRoster.EnemyFor(steps, Armies);

            Assert.AreEqual(new SeatTrialGroup("troop_a", 30), player.Single(), steps);
            Assert.AreEqual(new SeatTrialGroup("troop_b", 20), enemy.Single(), steps);
        }
    }

    [TestMethod]
    public void ASwappedDuel_PutsBOnThePlayersSide()
    {
        var swapped = Armies with { AOnPlayerSide = false };

        Assert.AreEqual(new SeatTrialGroup("troop_b", 20), SeatTrialRoster.PlayerFor(Step, swapped).Single());
        Assert.AreEqual(new SeatTrialGroup("troop_a", 30), SeatTrialRoster.EnemyFor(Step, swapped).Single());
    }

    [TestMethod]
    public void TheStep_WithNoArmies_FieldsNobody_AndMissingSaysSo()
    {
        Assert.AreEqual(0, SeatTrialRoster.PlayerFor(Step).Count);
        Assert.AreEqual(0, SeatTrialRoster.EnemyFor(Step).Count);

        var missing = SeatTrialRoster.Missing(_ => true, _ => true, Step);

        CollectionAssert.AreEqual(new[] { "duel:armies" }, missing.ToArray());
    }

    [TestMethod]
    public void Missing_ChecksBothDuelTroops_AndTheHero()
    {
        var asked = new System.Collections.Generic.List<string>();

        var missing = SeatTrialRoster.Missing(_ => true, id => { asked.Add(id); return id != "troop_b"; }, Step, Armies);

        CollectionAssert.AreEqual(new[] { "character:troop_b" }, missing.ToArray());
        CollectionAssert.AreEquivalent(new[] { SeatTrialRoster.Hero, "troop_a", "troop_b" }, asked);
    }

    [TestMethod]
    public void Missing_AMirrorDuel_AsksForTheTroopOnce()
    {
        var asked = new System.Collections.Generic.List<string>();

        SeatTrialRoster.Missing(_ => true, id => { asked.Add(id); return true; }, Step, new DuelArmies("troop_a", 30, "troop_a", 30, true));

        Assert.AreEqual(1, asked.Count(id => id == "troop_a"));
    }

    [TestMethod]
    public void TheOtherSteps_IgnoreAnArmedDuel_AndKeepTheirArmies()
    {
        Assert.AreSame(SeatTrialRoster.RolesPlayer, SeatTrialRoster.PlayerFor("roles_battle", Armies));
        Assert.AreSame(SeatTrialRoster.RolesEnemy, SeatTrialRoster.EnemyFor("roles_battle", Armies));
        Assert.AreSame(SeatTrialRoster.SpearsPlayer, SeatTrialRoster.PlayerFor("roles_spears", Armies));
        Assert.AreSame(SeatTrialRoster.Player, SeatTrialRoster.PlayerFor("enter,fly", Armies));
        Assert.AreSame(SeatTrialRoster.Enemy, SeatTrialRoster.EnemyFor(null, Armies));
        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, _ => true, "roles_battle").Count, "no duel key is asked of another step");
    }

    // ---- the row ----

    [TestMethod]
    public void TheRow_IsKnownByName_NotInAll_BeforeTheBraceProbes_AndTurnsTheRolesOn()
    {
        Assert.AreEqual(Step, RolesTrialRows.Duel);
        var row = RolesTrialRows.Rows.Single(r => r.Name == Step);
        Assert.AreEqual(DuelTrialRules.BudgetSeconds, row.BudgetSeconds);
        Assert.AreEqual(0, row.Requires.Count);
        Assert.IsTrue(SeatTrialSteps.Known.Any(s => s.Name == Step));
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step));
        Assert.AreEqual(RolesTrialRows.ThousandOff, RolesTrialRows.Rows[RolesTrialRows.Rows.ToList().FindIndex(r => r.Name == Step) - 1].Name, "right after the thousand rows");
        Assert.IsTrue(RolesTrialRows.NamedIn(Step), "the roles switch follows any roles row");
        Assert.IsTrue(RolesTrialRows.DuelNamedIn(" Roles_Duel,enter"));
        Assert.IsFalse(RolesTrialRows.DuelNamedIn("roles_battle"));
        Assert.IsFalse(RolesTrialRows.DuelNamedIn(null));
    }

    [TestMethod]
    public void TheBudget_CoversTheWaitTheDeploymentTheWatchAndTheVerdict()
    {
        Assert.IsTrue(DuelTrialRules.BudgetSeconds >= DuelTrialRules.BattleWaitSeconds + DuelTrialRules.DeploySeconds + DuelTrialRules.WatchLimitSeconds + 10f);
    }

    [TestMethod]
    public void TheStep_AloneOrBesideEnter_IsAccepted_AndBesideAnyOtherStepIsRefused()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var alone, out _));
        CollectionAssert.AreEqual(new[] { Step }, alone.Select(s => s.Name).ToArray());
        Assert.IsTrue(SeatTrialSteps.TryChoose("roles_duel,enter", out var withEnter, out _));
        CollectionAssert.AreEqual(new[] { "enter", Step }, withEnter.Select(s => s.Name).ToArray());
        foreach (var list in new[] { "roles_duel,roles_battle", "fly,roles_duel", "roles_duel,brace_probe", "stamina_gate,roles_duel" })
            Assert.IsFalse(SeatTrialSteps.TryChoose(list, out _, out _), list);
    }
}
