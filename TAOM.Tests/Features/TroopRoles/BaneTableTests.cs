using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

// The bane rules of #1652 slice 8 as the hot path asks them: one bool (any rule), the victim's race against a mask, and only then the weapon item,
// looked up in a cache keyed by the item object and filled the first time an item is seen. A plain class stands in for the item, so a fake that throws
// proves which questions never reach it. The book (BaneBook) is the rules with their race names turned into engine ids, once per process.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class BaneTableTests
{
    private const int Orc = 3;
    private const int Uruk = 5;
    private const int Elf = 9;
    private const int Human = 0;

    private static readonly ulong Sword = 1UL << (int)WeaponClass.OneHandedSword;
    private static readonly ulong Axe = 1UL << (int)WeaponClass.OneHandedAxe;
    private static readonly ulong Arrow = 1UL << (int)WeaponClass.Arrow;

    private sealed class FakeItem
    {
        public FakeItem(string id, string? culture = null)
        {
            Id = id;
            Culture = culture;
        }

        public string Id { get; }

        public string? Culture { get; }
    }

    private static readonly Dictionary<string, int> Races = new Dictionary<string, int> { ["orc"] = Orc, ["uruk"] = Uruk, ["elf"] = Elf, ["human"] = Human, ["huge"] = 64 };

    private static int? RaceId(string name) => Races.TryGetValue(name, out var id) ? id : (int?)null;

    private static BaneRuleRow Rule(string[]? cultures, string[]? classes, string[]? items, params (string Race, float Percent)[] races)
    {
        var row = new BaneRuleRow
        {
            ItemCultures = cultures == null ? null : new List<string>(cultures),
            WeaponClasses = classes == null ? null : new List<string>(classes),
            Items = items == null ? null : new List<string>(items),
            Races = new Dictionary<string, float>(),
        };
        foreach (var (race, percent) in races)
            row.Races[race] = percent;
        return row;
    }

    private static BaneTable<FakeItem> Table(Func<FakeItem, BaneItemInfo> read, params BaneRuleRow[] rules) =>
        new BaneTable<FakeItem>(BaneBook.Build(rules, RaceId), read);

    private static BaneItemInfo Info(FakeItem item) => new BaneItemInfo(item.Id, item.Culture);

    private static BaneItemInfo Throws(FakeItem item) => throw new InvalidOperationException("the item was read");

    private static BaneRuleRow ElvenBlades(float percent = 25f) =>
        Rule(new[] { "elf_culture" }, new[] { "OneHandedSword", "OneHandedAxe" }, null, ("orc", percent), ("uruk", percent));

    [TestMethod]
    public void PercentFor_NoRules_ZeroAndNeverReadsTheItem()
    {
        var table = Table(Throws);

        Assert.IsFalse(table.Any);
        Assert.IsFalse(table.MayApply(Orc));
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("a", "elf_culture"), Orc, Sword));
    }

    [TestMethod]
    public void PercentFor_RaceNotInTheMask_NeverReadsTheItem()
    {
        var table = Table(Throws, ElvenBlades());

        Assert.IsTrue(table.Any);
        Assert.IsFalse(table.MayApply(Human));
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("a", "elf_culture"), Human, Sword), "no rule names a human, so the item is not asked");
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("a", "elf_culture"), Elf, Sword));
    }

    [TestMethod]
    public void PercentFor_RaceIdBeyondTheMask_NeverReadsTheItem()
    {
        var table = Table(Throws, ElvenBlades());

        foreach (var race in new[] { -1, 64, 65, int.MaxValue, int.MinValue })
        {
            Assert.IsFalse(table.MayApply(race), "race " + race);
            Assert.AreEqual(0f, table.PercentFor(new FakeItem("a", "elf_culture"), race, Sword));
        }
    }

    [TestMethod]
    public void PercentFor_ARaceInTheMask_AsksTheItem()
    {
        var reads = 0;
        var table = Table(item =>
        {
            reads++;
            return Info(item);
        }, ElvenBlades());

        Assert.IsTrue(table.MayApply(Orc));
        Assert.AreEqual(25f, table.PercentFor(new FakeItem("a", "elf_culture"), Orc, Sword));
        Assert.AreEqual(1, reads);
    }

    [TestMethod]
    public void PercentFor_ARuleByCultureAndClass_NeedsBoth()
    {
        var table = Table(Info, ElvenBlades());

        Assert.AreEqual(25f, table.PercentFor(new FakeItem("blade", "elf_culture"), Orc, Sword));
        Assert.AreEqual(25f, table.PercentFor(new FakeItem("blade", "elf_culture"), Uruk, Axe));
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("bow_arrow", "elf_culture"), Orc, Arrow), "the culture fits and the class does not");
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("blade", "orc_culture"), Orc, Sword), "the class fits and the culture does not");
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("blade", null), Orc, Sword), "an item with no culture");
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("blade", "elf_culture"), Orc, 0UL), "a bare hand has no class");
    }

    [TestMethod]
    public void PercentFor_ARuleByItemId_MatchesWhateverTheClassIs()
    {
        var table = Table(Info, Rule(null, null, new[] { "sting" }, ("orc", 60f)));

        Assert.AreEqual(60f, table.PercentFor(new FakeItem("sting"), Orc, Sword));
        Assert.AreEqual(60f, table.PercentFor(new FakeItem("sting"), Orc, Arrow));
        Assert.AreEqual(60f, table.PercentFor(new FakeItem("sting"), Orc, 0UL));
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("other"), Orc, Sword));
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("sting"), Uruk, Sword), "the rule names no uruk");
    }

    [TestMethod]
    public void PercentFor_EmptyWeaponClasses_MatchesEveryClassOfTheCulture()
    {
        foreach (var classes in new[] { null, new string[0] })
        {
            var table = Table(Info, Rule(new[] { "elf_culture" }, classes, null, ("orc", 15f)));

            Assert.AreEqual(15f, table.PercentFor(new FakeItem("a", "elf_culture"), Orc, Sword));
            Assert.AreEqual(15f, table.PercentFor(new FakeItem("a", "elf_culture"), Orc, Arrow));
            Assert.AreEqual(15f, table.PercentFor(new FakeItem("a", "elf_culture"), Orc, 0UL));
            Assert.AreEqual(0f, table.PercentFor(new FakeItem("a", "other"), Orc, Sword));
        }
    }

    [TestMethod]
    public void PercentFor_WeaponClassesGivenWithItemIds_DoNotNarrowTheItemMatch()
    {
        var table = Table(Info, Rule(new[] { "elf_culture" }, new[] { "OneHandedSword" }, new[] { "sting" }, ("orc", 30f)));

        Assert.AreEqual(30f, table.PercentFor(new FakeItem("sting", null), Orc, Axe), "the item id matches whatever the class is");
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("a", "elf_culture"), Orc, Axe), "the culture selector keeps its class filter");
        Assert.AreEqual(30f, table.PercentFor(new FakeItem("a", "elf_culture"), Orc, Sword));
    }

    [TestMethod]
    public void PercentFor_TwoRulesMatchOneItemAndRace_TheHighestWinsAndTheyDoNotAdd()
    {
        var byItem = Rule(null, null, new[] { "sting" }, ("orc", 60f));
        var byCulture = Rule(new[] { "elf_culture" }, new[] { "OneHandedSword" }, null, ("orc", 25f), ("uruk", 80f));

        foreach (var table in new[] { Table(Info, byItem, byCulture), Table(Info, byCulture, byItem) })
        {
            var sting = new FakeItem("sting", "elf_culture");

            Assert.AreEqual(60f, table.PercentFor(sting, Orc, Sword));
            Assert.AreEqual(80f, table.PercentFor(sting, Uruk, Sword));
        }
    }

    [TestMethod]
    public void PercentFor_TwoClassRulesOfOneCulture_EachActsOnItsOwnClasses()
    {
        var table = Table(Info,
            Rule(new[] { "elf_culture" }, new[] { "OneHandedSword" }, null, ("orc", 20f)),
            Rule(new[] { "elf_culture" }, new[] { "OneHandedAxe" }, null, ("orc", 45f)));
        var item = new FakeItem("a", "elf_culture");

        Assert.AreEqual(20f, table.PercentFor(item, Orc, Sword));
        Assert.AreEqual(45f, table.PercentFor(item, Orc, Axe));
    }

    [TestMethod]
    public void PercentFor_FirstSightOfAnItem_ReadsItOnceAndNeverAgain()
    {
        var reads = 0;
        var table = Table(item =>
        {
            reads++;
            return Info(item);
        }, ElvenBlades());
        var blade = new FakeItem("blade", "elf_culture");

        for (var i = 0; i < 5; i++)
        {
            table.PercentFor(blade, Orc, Sword);
            table.PercentFor(blade, Uruk, Axe);
        }

        Assert.AreEqual(1, reads, "one read of the item for ten blows, whatever the race and class");
        Assert.AreEqual(1, table.CachedItems);
    }

    [TestMethod]
    public void PercentFor_TwoItemObjectsWithOneId_AreTwoCacheEntries()
    {
        var reads = 0;
        var table = Table(item =>
        {
            reads++;
            return Info(item);
        }, ElvenBlades());

        table.PercentFor(new FakeItem("blade", "elf_culture"), Orc, Sword);
        table.PercentFor(new FakeItem("blade", "elf_culture"), Orc, Sword);

        Assert.AreEqual(2, reads, "the cache key is the object, never the id");
        Assert.AreEqual(2, table.CachedItems);
    }

    [TestMethod]
    public void PercentFor_NoRuleMatchesTheItem_ManyItemsShareOneEmptyEntry()
    {
        var table = Table(Info, ElvenBlades());
        var first = new FakeItem("plain_sword", "orc_culture");
        var second = new FakeItem("plain_axe", "orc_culture");

        Assert.AreEqual(0f, table.PercentFor(first, Orc, Sword));
        Assert.AreEqual(0f, table.PercentFor(second, Orc, Axe));

        Assert.AreSame(table.EntryOf(first), table.EntryOf(second), "an item no rule matches costs no array of its own");
        Assert.AreEqual(2, table.CachedItems);
    }

    [TestMethod]
    public void PercentFor_NoItem_IsZero()
    {
        var table = Table(Throws, ElvenBlades());

        Assert.AreEqual(0f, table.PercentFor(null, Orc, Sword), "a bare hand has no item");
    }

    [TestMethod]
    public void PercentFor_ARaceOnlyAnotherRuleNames_IsZeroForThisRulesItem()
    {
        var table = Table(Info, ElvenBlades(), Rule(null, null, new[] { "sting" }, ("elf", 99f)));

        Assert.AreEqual(0f, table.PercentFor(new FakeItem("blade", "elf_culture"), Elf, Sword), "the blades name no elf, though the mask holds elves");
        Assert.AreEqual(99f, table.PercentFor(new FakeItem("sting"), Elf, Sword));
    }

    [TestMethod]
    public void Build_AnUnknownRace_SkipsThatRuleAndSaysWhich()
    {
        var book = BaneBook.Build(new[] { Rule(null, null, new[] { "a" }, ("orc", 10f), ("gnome", 10f)), Rule(null, null, new[] { "b" }, ("uruk", 20f)) }, RaceId);

        Assert.AreEqual(1, book.SkippedRules);
        Assert.AreEqual(1, book.Problems.Count);
        StringAssert.Contains(book.Problems[0], "gnome");
        Assert.IsTrue(book.Any);
        var table = new BaneTable<FakeItem>(book, Info);
        Assert.AreEqual(0f, table.PercentFor(new FakeItem("a"), Orc, Sword), "the whole rule went, not only the gnome");
        Assert.AreEqual(20f, table.PercentFor(new FakeItem("b"), Uruk, Sword));
    }

    [TestMethod]
    public void Build_ARaceIdThatDoesNotFitTheMask_SkipsThatRule()
    {
        var book = BaneBook.Build(new[] { Rule(null, null, new[] { "a" }, ("huge", 10f)) }, RaceId);

        Assert.AreEqual(1, book.SkippedRules);
        StringAssert.Contains(book.Problems[0], "huge");
        Assert.IsFalse(book.Any);
    }

    [TestMethod]
    public void Build_EveryRuleBad_LeavesNoRulesAndTheOneBoolFalse()
    {
        var book = BaneBook.Build(new[] { Rule(null, null, new[] { "a" }, ("gnome", 10f)) }, RaceId);

        Assert.IsFalse(book.Any);
        Assert.AreEqual(0UL, book.RaceMask);
        Assert.IsFalse(Table(Throws).Any);
    }

    [TestMethod]
    public void Build_NoRows_IsTheSharedEmptyBook()
    {
        Assert.AreSame(BaneBook.Empty, BaneBook.Build(new List<BaneRuleRow>(), RaceId));
        Assert.IsFalse(BaneBook.Empty.Any);
    }

    [TestMethod]
    public void Build_TheMaskHoldsEveryRaceAnyRuleNames()
    {
        var book = BaneBook.Build(new[] { ElvenBlades(), Rule(null, null, new[] { "sting" }, ("elf", 99f)) }, RaceId);

        Assert.AreEqual((1UL << Orc) | (1UL << Uruk) | (1UL << Elf), book.RaceMask);
    }

    [TestMethod]
    public void PercentFor_ARuleWithWielderCultures_AppliesOnlyToAWielderOfOne()
    {
        var rule = Rule(new[] { "rivendell" }, new[] { "Arrow" }, null, ("orc", 15f));
        rule.WielderCultures = new List<string> { "rivendell", "lindon" };
        var table = Table(Info, rule);
        var arrow = new FakeItem("elven_arrow", "rivendell");

        Assert.AreEqual(15f, table.PercentFor(arrow, Orc, Arrow, "lindon"));
        Assert.AreEqual(0f, table.PercentFor(arrow, Orc, Arrow, "umbar"));
        Assert.AreEqual(0f, table.PercentFor(arrow, Orc, Arrow, null));
        Assert.AreEqual(0f, table.PercentFor(arrow, Orc, Sword, "lindon"));
    }

    [TestMethod]
    public void PercentFor_AnOpenRuleAndAWielderRule_TheHighestThatAppliesWins()
    {
        var open = Rule(null, null, new[] { "blade" }, ("orc", 10f));
        var elvesOnly = Rule(null, null, new[] { "blade" }, ("orc", 25f));
        elvesOnly.WielderCultures = new List<string> { "rivendell" };
        var table = Table(Info, open, elvesOnly);
        var blade = new FakeItem("blade");

        Assert.AreEqual(25f, table.PercentFor(blade, Orc, Sword, "rivendell"));
        Assert.AreEqual(10f, table.PercentFor(blade, Orc, Sword, "gondor"));
    }

    [TestMethod]
    public void ForgetItems_EmptiesTheCache_AndTheAnswerIsTheSame()
    {
        var table = Table(Info, Rule(null, null, new[] { "blade" }, ("orc", 10f)));
        var blade = new FakeItem("blade");
        Assert.AreEqual(10f, table.PercentFor(blade, Orc, Sword));

        table.ForgetItems();

        Assert.AreEqual(0, table.CachedItems);
        Assert.AreEqual(10f, table.PercentFor(blade, Orc, Sword));
    }

    [TestMethod]
    public void PercentFor_AnItemRuleWithClassesAndWielders_AppliesToAnyClassForAWielder()
    {
        var rule = Rule(null, new[] { "Arrow" }, new[] { "blade" }, ("orc", 20f));
        rule.WielderCultures = new List<string> { "rivendell" };
        var table = Table(Info, rule);
        var blade = new FakeItem("blade");

        Assert.AreEqual(20f, table.PercentFor(blade, Orc, Sword, "rivendell"), "the item selector is never narrowed by the class list");
        Assert.AreEqual(20f, table.PercentFor(blade, Orc, 0UL, "rivendell"));
        Assert.AreEqual(0f, table.PercentFor(blade, Orc, Sword, "gondor"));
    }
}
