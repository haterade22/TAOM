using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.LargeBattles;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;
using TAOM.Features.Warg;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The armies and the row of the warg battle (#1717): 180 Nurn Warg Raiders and 700 orcs on foot against 880 Rohirrim on foot, with the slot total of the large battle (roles_full). The
/// step is wired like roles_full: a roles row, its own rosters, its own cultures, and a battle of its own.
/// </summary>
[TestClass]
public class WargFullRosterTests
{
    private const string Step = "warg_full";

    private static XElement Troop(string id)
    {
        var file = id.StartsWith("rohan", StringComparison.Ordinal) ? "troops_rohan.xml" : id.StartsWith("gundabad", StringComparison.Ordinal) ? "troops_gundabad.xml" : "troops_mordor.xml";
        return XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", file)).Descendants("NPCCharacter")
            .Single(e => (string?)e.Attribute("id") == id);
    }

    private static string? Slot(XElement troop, string slot) =>
        troop.Descendants("equipment").FirstOrDefault(e => (string?)e.Attribute("slot") == slot)?.Attribute("id")?.Value;

    private static bool Mounted(string id) => Slot(Troop(id), "Horse") != null;

    [TestMethod]
    public void TheStep_FieldsItsOwnArmies_UnderItsOwnCultures_AndSharesNoBattleWithTheOtherRolesSteps()
    {
        foreach (var steps in new[] { Step, "enter,warg_full", " Warg_Full " })
        {
            Assert.AreSame(SeatTrialRoster.WargFullPlayer, SeatTrialRoster.PlayerFor(steps), steps);
            Assert.AreSame(SeatTrialRoster.WargFullEnemy, SeatTrialRoster.EnemyFor(steps), steps);
            Assert.AreEqual((SeatTrialRoster.WargFullPlayerCulture, SeatTrialRoster.WargFullEnemyCulture), (SeatTrialRoster.PlayerCultureFor(steps), SeatTrialRoster.EnemyCultureFor(steps)), steps);
        }

        Assert.AreEqual(("mordor", "vlandia"), (SeatTrialRoster.WargFullPlayerCulture, SeatTrialRoster.WargFullEnemyCulture));
        Assert.AreEqual((880, 880), (SeatTrialRoster.WargFullPlayer.Sum(g => g.Count), SeatTrialRoster.WargFullEnemy.Sum(g => g.Count)));
        Assert.IsTrue(RolesTrialRows.WargFullNamedIn(Step));
        Assert.IsTrue(RolesTrialRows.NamedIn(Step), "a roles row, so the roles run as they do in the large battle");
        Assert.IsFalse(RolesTrialRows.FullNamedIn(Step));
        Assert.IsFalse(RolesTrialRows.ThousandNamedIn(Step));
        Assert.IsFalse(RolesTrialRows.WargFullNamedIn("roles_full"));
        Assert.IsFalse(RolesTrialRows.WargFullNamedIn(null));
        Assert.IsFalse(WargTrialRows.NamedIn(Step), "the gait step's twelve riders are not added to this army");
        Assert.IsFalse(SeatTrialSteps.All.Any(s => s.Name == Step));
        Assert.AreEqual(ThousandTrialRules.BudgetSeconds, RolesTrialRows.Rows.Single(r => r.Name == Step).BudgetSeconds);
    }

    [TestMethod]
    public void TheOtherSteps_KeepTheirArmies()
    {
        Assert.AreSame(SeatTrialRoster.FullPlayer, SeatTrialRoster.PlayerFor("roles_full"));
        Assert.AreSame(SeatTrialRoster.FullEnemy, SeatTrialRoster.EnemyFor("roles_full"));
        Assert.AreSame(SeatTrialRoster.ThousandPlayer, SeatTrialRoster.PlayerFor("roles_thousand"));
        Assert.AreEqual(SeatTrialRoster.RolesPlayerCulture, SeatTrialRoster.PlayerCultureFor("roles_full"));
        Assert.AreEqual(SeatTrialRoster.PlayerCulture, SeatTrialRoster.PlayerCultureFor(null));
    }

    [TestMethod]
    public void TheField_HoldsTheRidersAndNobodyElseMounted_AndKeepsTheSlotTotalOfTheLargeBattle()
    {
        var groups = SeatTrialRoster.WargFullPlayer.Concat(SeatTrialRoster.WargFullEnemy).ToList();
        var riders = groups.Where(g => Mounted(g.Id)).ToList();
        CollectionAssert.AreEqual(new[] { SeatTrialRoster.WargFullRider }, riders.Select(g => g.Id).ToArray());
        Assert.AreEqual(180, riders.Single().Count);

        var slots = groups.Sum(g => g.Count) + 1 + riders.Sum(g => g.Count) + 1;
        var largeBattle = SeatTrialRoster.FullPlayer.Concat(SeatTrialRoster.FullEnemy).ToList();
        var largeBattleSlots = largeBattle.Sum(g => g.Count) + 1 + largeBattle.Where(g => Mounted(g.Id)).Sum(g => g.Count) + 1;
        Assert.IsTrue(slots <= largeBattleSlots, $"a soldier takes one slot and a rider two, the hero and his mount included: {slots} against the large battle's {largeBattleSlots}");
        Assert.IsTrue(slots <= LargeBattlesSettingsProvider.DefaultSlots);
        Assert.IsTrue(slots > LargeBattlesSettingsProvider.DefaultSlots - 100, "the field uses nearly the whole budget: " + slots);
        Assert.IsTrue(WargFullTrialRules.MinFieldSoldiers < groups.Sum(g => g.Count) + 1);
        Assert.IsTrue(WargFullTrialRules.MinWargs <= riders.Single().Count);
    }

    [TestMethod]
    public void TheRider_SitsOnAWargItem_AndTheOrcsOnFootRideNothing()
    {
        var rider = Troop(SeatTrialRoster.WargFullRider);
        StringAssert.StartsWith(Slot(rider, "Horse") ?? "", "Item.warg_", "the Nurn Warg Raider's mount is a warg item");
        Assert.IsNotNull(Slot(rider, "HorseHarness"));
        foreach (var group in SeatTrialRoster.WargFullPlayer.Where(g => g.Id != SeatTrialRoster.WargFullRider))
            Assert.IsNull(Slot(Troop(group.Id), "Horse"), group.Id);
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheWargItem_NamesAWargMonster_TheTreesAttachTo()
    {
        var gameDir = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        var armory = Path.Combine(string.IsNullOrWhiteSpace(gameDir) ? @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord" : gameDir, "Modules", "LOTRLOME_Armory");
        if (!Directory.Exists(armory))
            Assert.Inconclusive("LOTRLOME_Armory is not installed on this machine; the live data cannot be checked here.");

        var itemId = Slot(Troop(SeatTrialRoster.WargFullRider), "Horse")!.Substring("Item.".Length);
        var item = XDocument.Load(Path.Combine(armory, "ModuleData", "LOTRLOME_items", "LOTRAOM_horses.xml")).Descendants("Item")
            .Single(e => (string?)e.Attribute("id") == itemId);
        var monster = (string?)item.Descendants("Horse").Single().Attribute("monster");
        Assert.IsTrue(WargConfig.IsWargMonster(monster?.Substring("Monster.".Length)), $"{itemId} has Monster {monster}");
    }

    [TestMethod]
    public void EveryIdOfTheStep_IsInTheTroopFiles()
    {
        var known = new HashSet<string>(
            XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", "troops_mordor.xml")).Descendants("NPCCharacter")
                .Concat(XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops", "troops_rohan.xml")).Descendants("NPCCharacter"))
                .Select(e => (string?)e.Attribute("id") ?? ""))
        {
            SeatTrialRoster.Hero,
        };

        Assert.AreEqual(0, SeatTrialRoster.Missing(_ => true, known.Contains, Step).Count);
        CollectionAssert.AreEqual(new[] { "culture:mordor", "culture:vlandia" }, SeatTrialRoster.Missing(_ => false, known.Contains, Step).ToArray());
    }

    [TestMethod]
    public void TheStep_AloneOrBesideEnter_IsAccepted()
    {
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step, out var alone, out _));
        CollectionAssert.AreEqual(new[] { Step }, alone.Select(s => s.Name).ToArray());
        Assert.IsTrue(SeatTrialSteps.TryChoose(Step + ",enter", out var withEnter, out _));
        CollectionAssert.AreEqual(new[] { "enter", Step }, withEnter.Select(s => s.Name).ToArray());
    }

    [DataTestMethod]
    [DataRow("warg_full,roles_full")]
    [DataRow("roles_thousand,warg_full")]
    [DataRow("warg_full,warg_gaits")]
    [DataRow("enter,fly,warg_full")]
    [DataRow("warg_full,stamina_gate")]
    public void TheStep_BesideAnyStepButEnter_IsRefused(string list)
    {
        Assert.IsFalse(SeatTrialSteps.TryChoose(list, out var steps, out var error), list);
        Assert.AreEqual(0, steps.Count);
        Assert.IsTrue(error.Length > 0);
    }
}
