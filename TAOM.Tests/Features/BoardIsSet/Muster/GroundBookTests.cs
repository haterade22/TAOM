using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Muster;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Muster;

/// <summary>The ground of a hex helps some squads and hinders others, and the home ground of a kingdom comes from the role data.</summary>
[TestClass]
public class GroundBookTests
{
    private static readonly PieceStats Line = new() { RoleId = "line", Call = RoleCall.Watch };
    private static readonly PieceStats Rider = new() { RoleId = "shock_cavalry", Call = RoleCall.Skirmish, Mounted = true, ChargePercent = 30 };
    private static readonly PieceStats Archer = new() { RoleId = "bowman", Call = RoleCall.Volley, Missile = new PieceWeapon(WeaponFamily.Bow, new DamageRoll(1, 6, 2), 7, DamageKind.Pierce) };
    private static readonly PieceStats Skirmisher = new() { RoleId = "skirmisher", Call = RoleCall.Skirmish, SlipsAway = true, Missile = Archer.Missile };
    private static readonly PieceStats Troll = new() { RoleId = "beast", Call = RoleCall.Shove, Beast = true };

    [TestMethod]
    public void Rows_Wood_CoversFootFromMissilesAndSlowsRidersMost()
    {
        Assert.AreEqual((2, 6), Read(Line, HexKind.Wood, e => (e.Steps, e.MissileDefence)));
        Assert.AreEqual((3, 0), Read(Rider, HexKind.Wood, e => (e.Steps, e.MissileDefence)));
        Assert.AreEqual((2, 0), Read(Troll, HexKind.Wood, e => (e.Steps, e.MissileDefence)));
        Assert.IsTrue(Read(Rider, HexKind.Wood, e => e.StopsCharge));
    }

    [TestMethod]
    public void Rows_Stony_HelpsOnlyThoseWhoHoldALine()
    {
        Assert.AreEqual(5, Read(Line, HexKind.Stony, e => e.MeleeDefence));
        Assert.AreEqual(0, Read(Archer, HexKind.Stony, e => e.MeleeDefence));
        Assert.AreEqual(0, Read(Rider, HexKind.Stony, e => e.MeleeDefence));
        Assert.AreEqual(2, Read(Line, HexKind.Stony, e => e.Steps));
    }

    [TestMethod]
    public void Rows_Grass_HelpsRidersAndThoseWhoCharge()
    {
        Assert.AreEqual(5, Read(Rider, HexKind.Grass, e => e.MeleeAttack));
        Assert.AreEqual(5, Read(new PieceStats { RoleId = "shock", ChargePercent = 20 }, HexKind.Grass, e => e.MeleeAttack));
        Assert.AreEqual(0, Read(Line, HexKind.Grass, e => e.MeleeAttack));
        Assert.AreEqual(1, Read(Rider, HexKind.Grass, e => e.Steps));
    }

    [TestMethod]
    public void Rows_Marsh_HarmsAllButThoseWhoSlipAway()
    {
        Assert.AreEqual((2, -5), Read(Line, HexKind.Marsh, e => (e.Steps, e.MeleeDefence)));
        Assert.AreEqual((3, -5), Read(Rider, HexKind.Marsh, e => (e.Steps, e.MeleeDefence)));
        Assert.AreEqual((1, 0), Read(Skirmisher, HexKind.Marsh, e => (e.Steps, e.MeleeDefence)));
    }

    [TestMethod]
    public void Rows_Barren_GivesShootersAClearShotAndNobodyCover()
    {
        Assert.AreEqual((4, -4), Read(Archer, HexKind.Barren, e => (e.MissileAttack, e.MissileDefence)));
        Assert.AreEqual((0, -4), Read(Line, HexKind.Barren, e => (e.MissileAttack, e.MissileDefence)));
    }

    [TestMethod]
    public void Rows_OpenGround_DoesNothingEvenForAKingdomOfThePlains()
    {
        var rows = GroundBook.Rows(Line, On(GroundCondition.Plain, new TroopTraits { Might = new MightTrait(10, 10) }));

        Assert.AreEqual(GroundEffect.None, rows[(int)HexKind.Open]);
        Assert.IsTrue(rows[(int)HexKind.Grass].Home);
    }

    [TestMethod]
    public void Rows_HomeOfMight_AddsOnePointOfAttackAndNoFasterStep()
    {
        var elf = GroundBook.Rows(Line, On(GroundCondition.Forest, new TroopTraits { Might = new MightTrait(10, 0) }))[(int)HexKind.Wood];

        Assert.AreEqual((true, 1, 0, 2, false), (elf.Home, elf.MeleeAttack, elf.MissileAttack, elf.Steps, elf.StopsCharge));
        Assert.AreEqual(6, elf.MissileDefence, "the rule of the role stays");
    }

    [TestMethod]
    public void Rows_HomeOfResist_AddsOnePointOfDefenceAgainstEveryBlow()
    {
        var dwarf = GroundBook.Rows(Line, On(GroundCondition.Mountain, new TroopTraits { Resist = new ResistTrait(10, 10, 10, 0) }))[(int)HexKind.Stony];

        Assert.AreEqual((6, 1), (dwarf.MeleeDefence, dwarf.MissileDefence));
    }

    [TestMethod]
    public void Rows_HomeInTheMarsh_TakesAwayTheHarmButNotTheSteps()
    {
        var orc = GroundBook.Rows(Line, On(GroundCondition.Swamp, new TroopTraits { Might = new MightTrait(6, 6) }))[(int)HexKind.Marsh];

        Assert.AreEqual((0, 2, 1), (orc.MeleeDefence, orc.Steps, orc.MeleeAttack));
    }

    [TestMethod]
    public void Rows_ATraitTheTroopHasEverywhere_IsNoHome()
    {
        var always = new TroopTraits { Might = new MightTrait(10, 10) };

        Assert.IsFalse(GroundBook.Rows(Line, _ => always).Any(e => e.Home));
    }

    [TestMethod]
    public void Shipped_TheKingdomsOfTheRoleData_HaveTheirHomes()
    {
        string Homes(string culture) => string.Join(" ", ShippedRoster.ByCulture[culture].SelectMany(s => Enum.GetValues(typeof(HexKind)).Cast<HexKind>().Where(k => s.On(k).Home)).Distinct().OrderBy(k => k));

        Assert.AreEqual("Wood", Homes("lothlorien"));
        Assert.AreEqual("Grass", Homes("vlandia"));
        Assert.AreEqual("Marsh Barren", Homes("mordor"));
        Assert.AreEqual("", Homes("isengard"));
        StringAssert.Contains(Homes("erebor"), "Stony");
    }

    [TestMethod]
    public void Shipped_TheHomeOfRohan_IsForItsRidersAlone()
    {
        foreach (var squad in ShippedRoster.ByCulture["vlandia"])
            Assert.AreEqual(squad.Mounted, squad.On(HexKind.Grass).Home, squad.TroopId);
    }

    [TestMethod]
    public void Guide_FieldAndRocks_HaveNoRowsOfTheirOwn()
    {
        Assert.AreEqual(0, GroundBook.Guide(HexKind.Open).Count);
        Assert.AreEqual(0, GroundBook.Guide(HexKind.Blocked).Count);
    }

    [TestMethod]
    public void Guide_Wood_NamesRidersAndBeastsApartFromFoot() => AssertGuide(HexKind.Wood,
        ("Foot", new GroundEffect { Steps = 2, MissileDefence = 6, StopsCharge = true }),
        ("Riders", new GroundEffect { Steps = 3, StopsCharge = true }),
        ("Beasts", new GroundEffect { Steps = 2, StopsCharge = true }));

    [TestMethod]
    public void Guide_Stony_PutsTheBattleLineFirstAndEveryoneElseLast() => AssertGuide(HexKind.Stony,
        ("BattleLine", new GroundEffect { Steps = 2, MeleeDefence = 5, StopsCharge = true }),
        ("Others", new GroundEffect { Steps = 2, StopsCharge = true }));

    [TestMethod]
    public void Guide_Grass_ListsOnlyThoseItHelps() => AssertGuide(HexKind.Grass,
        ("Chargers, Riders", new GroundEffect { MeleeAttack = 5 }));

    [TestMethod]
    public void Guide_Marsh_ShowsWhoDoesNotMindItBeforeEveryoneElse() => AssertGuide(HexKind.Marsh,
        ("Skirmishers", GroundEffect.None),
        ("Riders", new GroundEffect { Steps = 3, MeleeDefence = -5, StopsCharge = true }),
        ("Others", new GroundEffect { Steps = 2, MeleeDefence = -5, StopsCharge = true }));

    [TestMethod]
    public void Guide_Barren_GivesShootersTheirOwnRow() => AssertGuide(HexKind.Barren,
        ("Shooters", new GroundEffect { MissileAttack = 4, MissileDefence = -4 }),
        ("Others", new GroundEffect { MissileDefence = -4 }));

    [TestMethod]
    public void Guide_AGroundTheSameForEveryGroup_HasOneRowForEveryone()
    {
        var notes = GroundBook.Guide(_ => new GroundEffect { Steps = 2 });

        Assert.AreEqual("All", string.Join(", ", notes.Single().Groups));
    }

    [TestMethod]
    public void Guide_ForEveryShippedSquad_TheFirstRowThatNamesItGivesItsOwnEffect()
    {
        var wrong = new List<string>();
        foreach (var squad in ShippedRoster.ByCulture.Values.SelectMany(s => s))
            foreach (var kind in new[] { HexKind.Wood, HexKind.Stony, HexKind.Grass, HexKind.Marsh, HexKind.Barren })
            {
                var own = GroundBook.Rows(squad, _ => new TroopTraits())[(int)kind];
                var row = GroundBook.Guide(kind).FirstOrDefault(n => n.Groups.Any(g => Names(g, squad)));
                if ((row?.Effect ?? GroundEffect.None) != own)
                    wrong.Add($"{squad.TroopId} ({squad.RoleId}) on {kind}: reads {(row == null ? "no row" : string.Join(", ", row.Groups))}");
            }

        Assert.AreEqual(0, wrong.Count, string.Join("\n", wrong.Distinct().Take(20)));
    }

    /// <summary>Whether the words of a group name the squad, as a player reads them.</summary>
    private static bool Names(GroundGroup group, PieceStats squad) => group switch
    {
        GroundGroup.Foot => !squad.Mounted && !squad.Beast,
        GroundGroup.BattleLine => squad.Call == RoleCall.Watch,
        GroundGroup.Shooters => squad.Missile != null,
        GroundGroup.Chargers => !squad.Mounted && squad.ChargePercent > 0,
        GroundGroup.Skirmishers => squad.SlipsAway,
        GroundGroup.Riders => squad.Mounted,
        GroundGroup.Beasts => squad.Beast,
        _ => true,
    };

    /// <summary>The groups of each row and its whole effect, every field of it.</summary>
    private static void AssertGuide(HexKind kind, params (string Groups, GroundEffect Effect)[] expected) =>
        CollectionAssert.AreEqual(expected.Select(e => e.Groups + " = " + e.Effect).ToList(), GroundBook.Guide(kind).Select(n => string.Join(", ", n.Groups) + " = " + n.Effect).ToList());

    private static T Read<T>(PieceStats stats, HexKind kind, Func<GroundEffect, T> read) => read(GroundBook.Rows(stats, _ => new TroopTraits())[(int)kind]);

    private static Func<GroundCondition, TroopTraits> On(GroundCondition ground, TroopTraits there) => asked => asked == ground ? there : new TroopTraits();
}
