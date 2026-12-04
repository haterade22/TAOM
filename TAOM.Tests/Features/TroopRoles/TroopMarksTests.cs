using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The effect marks of a troop (#1722): the same rules as the lines of the troop page, so a mark never shows an effect that the page does not name.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopMarkLookTests
{
    private static string Picture(string id) => RepoPaths.RepoPath("Main", "_Module", "GUI", "SpriteData", "FactionMap", id + ".png");

    [TestMethod]
    public void EachMark_HasAPictureAndAColour()
    {
        var marks = Enum.GetValues(typeof(EffectMark)).Cast<EffectMark>().ToArray();

        Assert.AreEqual(TroopMarkLook.Marks, marks.Length);
        foreach (var mark in marks)
        {
            Assert.IsTrue(File.Exists(Picture(TroopMarkLook.IconOf(mark))), $"{mark}: {TroopMarkLook.IconOf(mark)}.png is not in the module");
            StringAssert.Matches(TroopMarkLook.ColorOf(mark), new System.Text.RegularExpressions.Regex("^#[0-9A-F]{8}$"), "Gauntlet parses a bound colour by Substring");
        }

        Assert.AreEqual(marks.Length, marks.Select(TroopMarkLook.IconOf).Distinct().Count());
        Assert.AreEqual(marks.Length, marks.Select(TroopMarkLook.ColorOf).Distinct().Count());
        Assert.AreEqual("effect_knockdown", TroopMarkLook.IconOf(EffectMark.Knockdown));
        Assert.AreEqual("#CF9332FF", TroopMarkLook.ColorOf(EffectMark.Knockdown));
    }

    [TestMethod]
    public void EachRole_HasAPicture()
    {
        foreach (TroopRoleFunction function in Enum.GetValues(typeof(TroopRoleFunction)))
            Assert.IsTrue(File.Exists(Picture(TroopMarkLook.IconOf(function))), $"{function}: {TroopMarkLook.IconOf(function)}.png is not in the module");
    }

    [TestMethod]
    public void ARolesPicture_IsNamedByTheIdOfTheData() => Assert.AreEqual("role_shock_cavalry", TroopMarkLook.IconOf(TroopRoleFunction.ShockCavalry));
}

[TestClass]
[TestCategory("RequiresGame")]
public class TroopMarksTests
{
    private static readonly ulong Mace = 1UL << (int)WeaponClass.Mace;
    private static readonly ulong Bow = 1UL << (int)WeaponClass.Bow;
    private static readonly StackRow Row = new StackRow { Step = 1f, Cap = 4f, Seconds = 6f };

    private static TraitSet All() => new TraitSet
    {
        Bleed = Row, Puncture = Row, Sunder = Row, Suppress = Row, Demoralize = Row, Slow = Row,
        Stun = new StunRow { Chance = 0.05f, WeaponClasses = new List<string> { "Mace" } },
        Poison = new PoisonRow { DamagePerSecond = 1.5f, Seconds = 8f },
        Unsteady = new UnsteadyRow { Chance = 0.2f, Morale = 5f, FearPercent = 25f, MeleePercent = 10f, Seconds = 6f },
        Wheels = new WheelsRow { Chance = 0.4f, MinSpeed = 5f, Near = 0.7f, Far = 1.6f, Length = 0.9f, Damage = 3f, CooldownSeconds = 3f },
    };

    private static TroopRoleDescriber Describer(TraitSet set, TaomSettings? settings = null)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Functions[TroopRoleFunction.Shock] = set;
        return new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()));
    }

    private static TroopRoleRuntime Runtime() =>
        new TroopRoleRuntime(Resolver(OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Shock)), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()), Substitute.For<IModLogger>(), new TroopRoleTelemetry());

    private static TroopMarkBook Book(TroopRoleRuntime runtime) => new TroopMarkBook(Describer(All()), new TroopRoleSettingsProvider(new TaomSettings()), runtime);

    private static TroopRoleSubject Troop(ulong weapons, string id = "t") => new TroopRoleSubject(id, "c", HumanRaceId, isHero: false, weapons);

    private static EffectMark[] Marks(TraitSet set, ulong weapons, TaomSettings? settings = null) =>
        Describer(set, settings).Marks(Troop(weapons)).Select(m => m.Key).ToArray();

    [TestMethod]
    public void ATroopWithEveryEffect_HasEachMarkOnce_InTheOrderOfTheMarks() =>
        CollectionAssert.AreEqual(Enum.GetValues(typeof(EffectMark)), Marks(All(), Mace | Bow));

    [TestMethod]
    public void AMarkThatNeedsAWeapon_IsNotShownWithoutIt()
    {
        CollectionAssert.AreEqual(new[] { EffectMark.Bleed, EffectMark.Puncture, EffectMark.Sunder, EffectMark.Stun, EffectMark.Slow, EffectMark.Demoralize, EffectMark.Knockdown, EffectMark.Unsteady }, Marks(All(), Mace), "poison and suppressing fire need a missile");
        CollectionAssert.DoesNotContain(Marks(All(), Bow), EffectMark.Stun, "the stun needs a mace");
    }

    [TestMethod]
    public void EachMarksLine_IsALineOfTheTroopPage()
    {
        var describer = Describer(All());
        var page = describer.TraitLines(Troop(Mace | Bow)).Select(l => l.ToString()).ToArray();
        var marks = describer.Marks(Troop(Mace | Bow));

        Assert.AreEqual(TroopMarkLook.Marks, marks.Count);
        foreach (var mark in marks)
            CollectionAssert.Contains(page, mark.Value.ToString(), mark.Key.ToString());
    }

    [TestMethod]
    public void WithTheRoleEffectsOff_NoMarkStays_IncludingPoison() =>
        Assert.AreEqual(0, Marks(All(), Mace | Bow, new TaomSettings { EnableRoleEffects = false }).Length);

    [TestMethod]
    public void PoisonBlade_ShowsThePoisonMark_EvenWithoutAMissileWeapon_AndPrefersStrikesOverMissiles()
    {
        var bladeOnly = new TraitSet { PoisonBlade = new PoisonRow { DamagePerSecond = 1.5f, Seconds = 8f } };
        var both = new TraitSet { Poison = new PoisonRow { DamagePerSecond = 2f, Seconds = 10f }, PoisonBlade = new PoisonRow { DamagePerSecond = 1.5f, Seconds = 8f } };

        var bladeMark = Describer(bladeOnly).Marks(Troop(Mace)).Single();
        Assert.AreEqual((EffectMark.Poison, "Poisoned strikes: 1.5 damage a second for 8 s"), (bladeMark.Key, bladeMark.Value.ToString()));

        var bothMark = Describer(both).Marks(Troop(Mace | Bow)).Single();
        Assert.AreEqual((EffectMark.Poison, "Poisoned strikes: 1.5 damage a second for 8 s"), (bothMark.Key, bothMark.Value.ToString()));
    }

    [TestMethod]
    public void WithTheRolesOff_OrForATroopWithoutEffects_NothingIsShown()
    {
        Assert.AreEqual(0, Marks(All(), ulong.MaxValue, new TaomSettings { EnableTroopRoles = false }).Length);
        Assert.AreEqual(0, Marks(new TraitSet(), ulong.MaxValue).Length);
        Assert.AreEqual(0, Describer(All()).Marks(Troop(ulong.MaxValue, "nobody")).Count);
    }

    [TestMethod]
    public void TheFunction_IsTheRoles_AndNullWithoutOne()
    {
        Assert.AreEqual(TroopRoleFunction.Shock, Describer(All()).FunctionOf(Troop(0UL)));
        Assert.IsNull(Describer(All(), new TaomSettings { EnableTroopRoles = false }).FunctionOf(Troop(0UL)));
    }

    [TestMethod]
    public void ABattlesCard_HasTheRoleItsPictureAndTheMarks_AndNoneForATroopWithoutARole()
    {
        var runtime = Runtime();
        var book = Book(runtime);
        runtime.GoLive();
        runtime.EffectsLive = true;

        var card = book.Build(Troop(Mace))!;

        Assert.AreEqual(TroopRoleFunction.Shock, card.Function);
        Assert.AreEqual("role_shock", card.RoleIcon);
        Assert.AreEqual("Medium Shock Infantry", card.RoleName);
        CollectionAssert.AreEqual(Marks(All(), Mace), card.Marks.ToArray());
        Assert.IsNull(book.Of(null));
        Assert.IsNull(new TroopMarkBook(Describer(All(), new TaomSettings { EnableTroopRoles = false }), new TroopRoleSettingsProvider(new TaomSettings()), runtime).Build(Troop(Mace)));
    }

    [TestMethod]
    public void ABattleWithoutTheEffects_ShowsNoMark_AndTheCardsFollowAStop()
    {
        var runtime = Runtime();
        var book = Book(runtime);
        var troop = new BasicCharacterObject { StringId = "t", Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };
        runtime.GoLive();
        runtime.EffectsLive = true;
        var acting = book.Of(troop)!;
        Assert.AreNotEqual(0, acting.Marks.Count);

        runtime.EffectsLive = false;

        Assert.AreNotSame(acting, book.Of(troop), "the effects stood down in the battle");
        Assert.AreEqual(0, book.Of(troop)!.Marks.Count);
        Assert.AreEqual(0, book.Build(Troop(Bow))!.Marks.Count, "poison acts only while Role Effects are live");
    }

    [TestMethod]
    public void WhereTheRolesDoNotAct_ACardNamesTheRole_AndShowsNoMark()
    {
        var card = Book(Runtime()).Build(Troop(Mace))!;

        Assert.AreEqual("Medium Shock Infantry", card.RoleName);
        Assert.AreEqual(0, card.Marks.Count, "a town, the arena or a tournament: his hits leave nothing there");
    }

    [TestMethod]
    public void TheGeneralOfASide_IsACommander_AndEveryOtherHeroACaptain()
    {
        var book = Book(Runtime());

        Assert.AreEqual(TroopRoleFunction.Captain, book.Build(new TroopRoleSubject("h", "c", HumanRaceId, isHero: true))!.Function);
        Assert.AreEqual(TroopRoleFunction.Commander, book.Build(new TroopRoleSubject("h", "c", HumanRaceId, isHero: true, isCommander: true))!.Function);
    }

    [TestMethod]
    public void ATroopsCard_IsBuiltOnce_AndAgainAfterTheBattleStarts()
    {
        var runtime = Runtime();
        var book = Book(runtime);
        var troop = new BasicCharacterObject { StringId = "t", Race = HumanRaceId, Culture = new BasicCultureObject { StringId = "c" } };

        var first = book.Of(troop);
        Assert.IsNotNull(first);
        Assert.AreSame(first, book.Of(troop));

        runtime.GoLive();
        var live = book.Of(troop);
        Assert.AreNotSame(first, live);
        Assert.AreSame(live, book.Of(troop));
    }

    [TestMethod]
    public void ABattlesStartAndItsEnd_EachMakeTheCardsOfBeforeOutOfDate()
    {
        var runtime = Runtime();
        var before = runtime.Epoch;
        runtime.GoLive();
        var live = runtime.Epoch;
        runtime.Clear();

        Assert.AreNotEqual(before, live);
        Assert.AreNotEqual(live, runtime.Epoch);
        var source = RepoPaths.ReadSource("Main/Features/TroopRoles/TroopMarkBook.cs", stripComments: true);
        StringAssert.Contains(source, "_epoch == _runtime.Epoch && ", "a hero's weapons, and his id in the next campaign, are another man's");
        StringAssert.Contains(source, "var commander = character.IsHero && _runtime.IsGeneral(character);");
        StringAssert.Contains(source, "_cards.Clear();");
    }
}
