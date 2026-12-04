using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.CustomBattles.Muster;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.UI;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Recruitment;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.TroopSelection;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Generic;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The role code and effect marks on the windows in which the player chooses men (#1722): recruitment screen and cart, the troop choice of a small fight, both lists of TAOM's Custom Battle
/// screen; and the role in the engine's troop tooltip. The bound properties and the sub-prefab are the party row's (<see cref="PartyTroopRoleRowTests"/>).
/// </summary>
[TestClass]
[DoNotParallelize]
public class TroopChoiceRoleTests
{
    private const string BaseMixinPath = "Client/Features/TroopRoles/UI/TroopRoleCardMixin.cs";
    private const string MixinsPath = "Client/Features/TroopRoles/UI/TroopChoiceRoleMixins.cs";
    private const string RolePrefabPath = "Main/_Module/GUI/PreFabs/Party/TaomPartyTroopRole.xml";
    private const string Muster = "Main/_Module/GUI/PreFabs/CustomBattle/Muster/";

    private static readonly (Type Mixin, Type ViewModel)[] Mixins =
    {
        (typeof(RecruitTroopRoleMixin), typeof(RecruitVolunteerTroopVM)), (typeof(TroopSelectionRoleMixin), typeof(TroopSelectionItemVM)),
        (typeof(MusterTroopRoleMixin), typeof(TcbTroopVM)), (typeof(MusterUnitRoleMixin), typeof(TcbUnitVM)),
    };

    private static XmlDocument Load(string path)
    {
        var doc = new XmlDocument();
        doc.Load(path);
        return doc;
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void EachMixin_IsBuiltOnTheSharedCard_OfItsOwnViewModel_WithoutARefresh_AndResolvesEveryBinding()
    {
        var root = (XmlElement)Load(RepoPaths.RepoPath(RolePrefabPath.Split('/'))).SelectSingleNode("/Prefab/Window/Widget")!;
        foreach (var (mixin, viewModel) in Mixins)
        {
            var attribute = mixin.GetCustomAttribute<ViewModelMixinAttribute>(inherit: false);
            Assert.IsNotNull(attribute, mixin.Name);
            Assert.IsNull(attribute!.RefreshMethodName, mixin.Name + ": the card is read once, as it is built");
            Assert.AreEqual(typeof(TroopRoleCardMixin<>).MakeGenericType(viewModel), mixin.BaseType, mixin.Name);
            var (failures, count) = PrefabBindingWalker.Walk(root, viewModel, mixin);
            Assert.AreEqual(0, failures.Count, mixin.Name + Environment.NewLine + string.Join(Environment.NewLine, failures));
            Assert.IsTrue(count >= 10, mixin.Name + ": the walk found only " + count + " bindings");
        }
    }

    private static readonly FieldInfo Container = typeof(TAOM.IoC).GetField("_container", BindingFlags.NonPublic | BindingFlags.Static)!;

    private static void WithDescriber(TaomSettings settings, Action check)
    {
        var saved = Container.GetValue(null);
        var container = new Container();
        container.RegisterInstance(Describer(settings));
        Container.SetValue(null, container);
        try
        {
            check();
        }
        finally
        {
            Container.SetValue(null, saved);
            container.Dispose();
        }
    }

    private static CharacterObject Character(string id, bool hero = false)
    {
        var character = (CharacterObject)FormatterServices.GetUninitializedObject(typeof(CharacterObject));
        character.StringId = id;
        var culture = (CultureObject)FormatterServices.GetUninitializedObject(typeof(CultureObject));
        culture.StringId = "c";
        ((BasicCharacterObject)character).Culture = culture;
        character.Race = HumanRaceId;
        if (hero)
        {
            var person = (Hero)FormatterServices.GetUninitializedObject(typeof(Hero));
            typeof(Hero).GetField("_battleEquipment", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(person, new Equipment());
            typeof(CharacterObject).GetField("_heroObject", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(character, person);
        }
        return character;
    }

    private static StringItemWithHintVM Icon() => new StringItemWithHintVM("General\\TroopTypeIcons\\icon", TextObject.GetEmpty());

    private static RecruitVolunteerTroopVM Volunteer(CharacterObject? character)
    {
        var card = (RecruitVolunteerTroopVM)FormatterServices.GetUninitializedObject(typeof(RecruitVolunteerTroopVM));
        card.Character = character;
        card.TypeIconData = Icon();
        return card;
    }

    private static TroopSelectionItemVM Choice(CharacterObject? character)
    {
        var card = (TroopSelectionItemVM)FormatterServices.GetUninitializedObject(typeof(TroopSelectionItemVM));
        typeof(TroopSelectionItemVM).GetProperty("Troop")!.SetValue(card, new TroopRosterElement(character));
        card.TypeIconData = Icon();
        return card;
    }

    private static T Row<T>(CharacterObject? character) where T : ViewModel
    {
        var row = (T)FormatterServices.GetUninitializedObject(typeof(T));
        typeof(T).GetField("<Troop>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(row, character);
        return row;
    }

    private static void AssertCard<T>(TroopRoleCardMixin<T> card, bool letters, string what) where T : ViewModel
    {
        Assert.AreEqual(letters, card.HasRoleCode, what + ": letters");
        Assert.AreEqual(letters, card.HasRoleMarks, what + ": marks");
        Assert.AreEqual(letters ? 1 : 0, card.RoleMarks.Count, what + ": the bleed");
        Assert.AreEqual(letters, card.HasAssassinCode, what + ": assassin mark");
        Assert.AreEqual(!letters, card.ShowTypeIcon, what + ": icon");
        if (letters)
            Assert.AreEqual("B", card.RoleCode, what);
    }

    /// <summary>Each card reads the character of its own view model: the same soldier gives the letters in all four windows, a hero, an empty place and a soldier without a role give none.</summary>
    [TestMethod]
    [TestCategory("RequiresGame")]
    public void EachCard_ReadsItsOwnTroop_AndGivesNothingForAHero_AnEmptyPlace_OrNoRole()
    {
        WithDescriber(new TaomSettings { EnableRoleEffects = true }, () =>
        {
            foreach (var (character, letters, what) in new[]
                     {
                         ((CharacterObject?)Character("t"), true, "soldier"), (Character("t", hero: true), false, "hero"), (null, false, "empty"), (Character("other"), false, "no role"),
                     })
            {
                var volunteer = Volunteer(character);
                AssertCard(new RecruitTroopRoleMixin(volunteer), letters, "recruitment, " + what);
                Assert.AreEqual(letters ? "" : Icon().Text, volunteer.TypeIconData.Text, "recruitment, " + what + ": the engine's icon");
                var choice = Choice(character);
                AssertCard(new TroopSelectionRoleMixin(choice), letters, "troop choice, " + what);
                Assert.AreEqual(letters ? "" : Icon().Text, choice.TypeIconData.Text, "troop choice, " + what + ": the engine's icon");
                AssertCard(new MusterTroopRoleMixin(Row<TcbTroopVM>(character)), letters, "available troops, " + what);
                AssertCard(new MusterUnitRoleMixin(Row<TcbUnitVM>(character)), letters, "chosen units, " + what);
            }
        });
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void WithTroopRolesOff_TheCardsAndTheirIconsStay()
    {
        WithDescriber(new TaomSettings { EnableTroopRoles = false }, () =>
        {
            var volunteer = Volunteer(Character("t"));
            AssertCard(new RecruitTroopRoleMixin(volunteer), letters: false, "off");
            Assert.AreEqual(Icon().Text, volunteer.TypeIconData.Text);
        });
    }

    private sealed class ProbeCard : TroopRoleCardMixin<RecruitVolunteerTroopVM>
    {
        internal ProbeCard(RecruitVolunteerTroopVM card, Func<RecruitVolunteerTroopVM, BasicCharacterObject?> read, Action<RecruitVolunteerTroopVM> hide)
            : base(card, read, nameof(ProbeCard), hide)
        {
        }
    }

    /// <summary>The icon goes last: a throw before it leaves the icon, and its own throw takes the letters away, so a card never shows neither of them.</summary>
    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AThrowInTheCard_LeavesTheIcon_AndNoLetters()
    {
        WithDescriber(new TaomSettings { EnableRoleEffects = true }, () =>
        {
            var hidden = 0;
            AssertCard(new ProbeCard(Volunteer(Character("t")), card => card.Character, _ => hidden++), letters: true, "plain");
            Assert.AreEqual(1, hidden);

            AssertCard(new ProbeCard(Volunteer(Character("t")), _ => throw new InvalidOperationException("read"), _ => hidden++), letters: false, "the read throws");
            Assert.AreEqual(1, hidden, "the icon stays");

            AssertCard(new ProbeCard(Volunteer(Character("t")), card => card.Character, _ => throw new InvalidOperationException("icon")), letters: false, "the icon throws");
        });
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Soldier_GivesTheSoldier_NoHero_AndNothingForAnEmptyPlace()
    {
        var soldier = (CharacterObject)FormatterServices.GetUninitializedObject(typeof(CharacterObject));
        var hero = (CharacterObject)FormatterServices.GetUninitializedObject(typeof(CharacterObject));
        typeof(CharacterObject).GetField("_heroObject", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(hero, FormatterServices.GetUninitializedObject(typeof(Hero)));

        Assert.AreSame(soldier, RecruitTroopRoleMixin.Soldier(soldier));
        Assert.IsNull(RecruitTroopRoleMixin.Soldier(hero));
        Assert.IsNull(RecruitTroopRoleMixin.Soldier(null));
    }

    /// <summary>Every engine window that draws the small weapon icon is on this list: with the letters, or with the reason why not.</summary>
    [TestMethod]
    [TestCategory("LiveInstall")]
    public void EachEnginePrefabThatDrawsTheWeaponIcon_IsKnown_AndEachPatchFindsItsPlace()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
        var files = new[] { "Native", "SandBox", "SandBoxCore", "StoryMode", "CustomBattle" }
            .Select(module => Path.Combine(GameAssemblies.GameDir, "Modules", module, "GUI", "Prefabs")).Where(Directory.Exists)
            .SelectMany(folder => Directory.GetFiles(folder, "*.xml", SearchOption.AllDirectories))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"\{(\.\.\\)?TypeIconData\}")).ToList();
        var withLetters = new[]
        {
            "EncyclopediaUnitTreeNodeItem", "GameMenuTroopSelection", "PartyTroopRecruitItem", "PartyTroopTuple", "PartyTroopTupleLeft", "PartyTroopUpgradeItem", "RecruitTroopPanel",
            "RecruitTroopPanelCart",
        };
        var without = new[] { "TroopTypeSelectionPopUp" }; // the engine's Custom Battle screen, which TAOM's own replaces
        CollectionAssert.AreEquivalent(withLetters.Concat(without).ToArray(), files.Select(f => Path.GetFileNameWithoutExtension(f)!).Distinct().ToArray());

        foreach (var (patch, document) in new[]
                 {
                     (typeof(RecruitPanelRolePrefab), new RecruitPanelRolePrefab().GetDocument()), (typeof(RecruitCartRolePrefab), new RecruitCartRolePrefab().GetDocument()),
                     (typeof(TroopSelectionRolePrefab), new TroopSelectionRolePrefab().GetDocument()),
                 })
        {
            var attribute = patch.GetCustomAttribute<PrefabExtensionAttribute>()!;
            var target = Load(files.Single(f => Path.GetFileNameWithoutExtension(f) == attribute.Movie)).SelectNodes(attribute.XPath!)!;
            Assert.AreEqual(1, target.Count, patch.Name);
            Assert.AreEqual(1, document.SelectNodes("descendant-or-self::TaomPartyTroopRole")!.Count, patch.Name);
            Assert.IsNull(document.SelectSingleNode("//*[@DataSource]"), patch.Name + ": the include binds the card's own view model");
        }
    }

    /// <summary>Over the portrait: the last child of the button, or the sibling right behind the picture. Any other place draws the letters under the opaque picture.</summary>
    [TestMethod]
    [TestCategory("RequiresGame")]
    public void EachPatch_StandsOverThePortrait()
    {
        foreach (var patch in new PrefabExtensionInsertPatch[] { new RecruitPanelRolePrefab(), new RecruitCartRolePrefab() })
        {
            Assert.AreEqual(InsertType.Child, patch.Type, patch.GetType().Name);
            Assert.AreEqual(int.MaxValue, patch.Index, patch.GetType().Name);
        }
        Assert.AreEqual(InsertType.Append, new TroopSelectionRolePrefab().Type);

        var box = new RecruitPanelRolePrefab().GetDocument().DocumentElement!;
        Assert.AreEqual("true", box.GetAttribute("DoNotAcceptEvents"));
        foreach (var margin in new[] { "MarginLeft", "MarginRight", "MarginTop", "MarginBottom" })
            Assert.AreEqual("5", box.GetAttribute(margin), margin + ": the volunteer's picture stands 5 units inside his button");
    }

    /// <summary>The letters stand in a box behind the portrait of the troop choice. A box of another size or place would leave the picture.</summary>
    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheBoxOfTheTroopChoice_HasTheSizeAndPlaceOfThePortrait()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
        var attribute = typeof(TroopSelectionRolePrefab).GetCustomAttribute<PrefabExtensionAttribute>()!;
        var folder = Path.Combine(GameAssemblies.GameDir, "Modules", "Native", "GUI", "Prefabs");
        var portrait = (XmlElement)Load(Directory.GetFiles(folder, attribute.Movie + ".xml", SearchOption.AllDirectories).Single()).SelectSingleNode(attribute.XPath!)!;
        var box = new TroopSelectionRolePrefab().GetDocument().DocumentElement!;
        foreach (var name in new[] { "WidthSizePolicy", "HeightSizePolicy", "SuggestedWidth", "SuggestedHeight", "MarginLeft", "MarginTop" })
            Assert.AreEqual(portrait.GetAttribute(name), box.GetAttribute(name), name);
        Assert.AreEqual("true", box.GetAttribute("DoNotAcceptEvents"), "a click on the portrait still reaches the card");
    }

    [TestMethod]
    public void TheCustomBattleLists_HoldTheLettersInThePortrait_OverItsRim()
    {
        foreach (var (file, list) in new[] { ("TcbMuster.xml", "{Troops}"), ("TcbArmyLeft.xml", "{Units}"), ("TcbArmyRight.xml", "{Units}") })
        {
            var doc = Load(RepoPaths.RepoPath((Muster + file).Split('/')));
            var includes = doc.SelectNodes("//TaomPartyTroopRole")!;
            Assert.AreEqual(1, includes.Count, file);
            var include = (XmlElement)includes[0]!;
            Assert.AreEqual(0, include.Attributes.Count, file);
            Assert.IsNotNull(include.SelectSingleNode("ancestor::ListPanel[@DataSource='" + list + "']"), file);
            Assert.AreEqual("ec_troop_card_rim", ((XmlElement)include.SelectSingleNode("preceding-sibling::*[1]")!).GetAttribute("Sprite"), file);
            var portrait = (XmlElement)include.ParentNode!.ParentNode!;
            Assert.AreEqual("84", portrait.GetAttribute("SuggestedWidth"), file + ": four marks of 18 with a gap of 2 begin at 6 and end at 84, the rim");
            Assert.AreEqual("53", portrait.GetAttribute("SuggestedHeight"), file + ": 20 of letters and 18 of marks");
        }
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void RoleName_NamesTheRole_AndNothingForAHero_NoOne_NoRole_TheSwitchOff_OrAThrow()
    {
        WithDescriber(new TaomSettings(), () =>
        {
            Assert.AreEqual("Light Berserker", TroopRoleWords.RoleName(Character("t")));
            Assert.IsNull(TroopRoleWords.RoleName(Character("t", hero: true)));
            Assert.IsNull(TroopRoleWords.RoleName(Character("other")));
            Assert.IsNull(TroopRoleWords.RoleName(null));
        });
        WithDescriber(new TaomSettings { EnableTroopRoles = false }, () => Assert.IsNull(TroopRoleWords.RoleName(Character("t"))));

        var saved = Container.GetValue(null);
        Container.SetValue(null, new Container());
        try
        {
            Assert.IsNull(TroopRoleWords.RoleName(Character("t")), "no describer in the container");
        }
        finally
        {
            Container.SetValue(null, saved);
        }
    }

    /// <summary>The lists get the words from the screen that opens them. A chosen unit keeps the engine's class: its field is too narrow for a role name.</summary>
    [TestMethod]
    public void TheListOfTroops_NamesTheRole_AndFallsBackToTheClass_AndAChosenUnitKeepsTheClass()
    {
        var source = RepoPaths.ReadSource("Client/Features/CustomBattles/Muster/TcbVM.cs", stripComments: true);
        var unit = source.IndexOf("public class TcbUnitVM", StringComparison.Ordinal);
        Assert.AreEqual(1, Regex.Matches(source.Substring(0, unit), Regex.Escape(".SetTextVariable(\"CLASS\", roleName?.Invoke(troop) ?? ClassName(troop.DefaultFormationClass))")).Count);
        Assert.AreEqual(1, Regex.Matches(source.Substring(0, unit), Regex.Escape("new TcbTroopVM(c, AddUnit,")).Count);
        StringAssert.Contains(source.Substring(0, unit), "ToString()) : null, _roleName);");
        Assert.AreEqual(2, Regex.Matches(source, Regex.Escape("Activate, kingdomBanners, roleName);")).Count, "both armies");
        StringAssert.Contains(source.Substring(unit), ".SetTextVariable(\"CLASS\", TcbTroopVM.ClassName(troop.DefaultFormationClass))");
        Assert.IsFalse(source.Substring(unit).Contains("roleName"));
        Assert.IsFalse(source.Contains("IoC."), "a view model resolves nothing");
        StringAssert.Contains(RepoPaths.ReadSource("Client/Features/CustomBattles/Muster/Hooks/CustomBattleScreen_OnInitialize_Patch.cs", stripComments: true),
            "new TcbVM(KingdomBanners(), TroopRoleWords.RoleName)");
    }

    /// <summary>UIExtenderEx hooks a target's OnFinalize, or the one of every view model when the target has none.</summary>
    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TaomsOwnRows_HaveTheirOwnOnFinalize()
    {
        foreach (var row in new[] { typeof(TcbTroopVM), typeof(TcbUnitVM) })
            Assert.AreEqual(row, row.GetMethod("OnFinalize", BindingFlags.Public | BindingFlags.Instance)!.DeclaringType, row.Name);
    }

    private static TroopRolesConfig Berserkers()
    {
        var config = OneTroop("t", TroopRoleWeight.Light, TroopRoleFunction.Berserker);
        config.Functions[TroopRoleFunction.Berserker] = new TraitSet { Bleed = new StackRow { Step = 1f, Cap = 5f, Seconds = 6f } };
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.Cultures["c"] = new CultureRow
        {
            Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Berserker] = TroopRoleTier.Legendary },
                new Dictionary<TroopRoleWeight, TroopRoleTier>(), TroopRoleTier.Legendary),
        };
        config.AssassinTraits = new TraitSet { Might = new MightRow { MeleePercent = 15f, MissilePercent = 15f } };
        config.Assassins.Add("t");
        return config;
    }

    private static TroopRoleDescriber Describer(TaomSettings settings) => new TroopRoleDescriber(Resolver(Berserkers()), new TroopRoleService(), new TroopRoleSettingsProvider(settings));

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TooltipRows_NameTheRole_TheAssassin_TheTiers_AndEachMark()
    {
        var troop = new TroopRoleSubject("t", "c", HumanRaceId, isHero: false);
        var describer = Describer(new TaomSettings { EnableRoleEffects = true });

        var rows = TroopRoleWords.TooltipRows(describer, troop);

        var expected = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(describer.RoleLabel().ToString(), describer.RoleName(troop)!.ToString()) };
        expected.Add(new KeyValuePair<string, string>("", describer.AssassinLine(troop)!.ToString()));
        expected.AddRange(describer.TierLines(troop).Select(line => new KeyValuePair<string, string>("", line.ToString())));
        expected.AddRange(describer.Marks(troop).Select(mark => new KeyValuePair<string, string>("", mark.Value.ToString())));
        CollectionAssert.AreEqual(expected, rows.ToList());
        Assert.AreEqual("Light Berserker", rows[0].Value);
        Assert.AreEqual(1, describer.Marks(troop).Count, "the bleed");
        Assert.AreEqual(4, rows.Count, "role, assassin, tier, bleed");

        Assert.AreEqual(3, TroopRoleWords.TooltipRows(Describer(new TaomSettings { EnableRoleEffects = false }), troop).Count, "no mark with the effects off");
        Assert.AreEqual(0, TroopRoleWords.TooltipRows(describer, new TroopRoleSubject("other", "c", HumanRaceId, isHero: false)).Count, "no role, no row");
    }

    /// <summary>The engine keeps one action for each tooltip type. Ours stands around it, whoever wrote it.</summary>
    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Register_KeepsTheRegisteredAction_AndItsMovie()
    {
        var before = InformationManager.RegisteredTypes.TryGetValue(typeof(CharacterObject), out var old);
        try
        {
            InformationManager.UnregisterTooltip<CharacterObject>();
            TroopTooltipRole.Register();
            Assert.IsFalse(InformationManager.RegisteredTypes.ContainsKey(typeof(CharacterObject)), "nothing to stand around");

            var calls = new List<object[]>();
            InformationManager.RegisterTooltip<CharacterObject, PropertyBasedTooltipVM>((_, args) => calls.Add(args), "SomeMovie");
            var engine = InformationManager.RegisteredTypes[typeof(CharacterObject)].OnRefreshData;
            TroopTooltipRole.Register();

            var registered = InformationManager.RegisteredTypes[typeof(CharacterObject)];
            Assert.AreNotSame(engine, registered.OnRefreshData);
            Assert.AreEqual("SomeMovie", registered.MovieName);
            Assert.AreEqual(typeof(PropertyBasedTooltipVM), registered.TooltipType);
            var args = new object[] { "not a troop" };
            ((Action<PropertyBasedTooltipVM, object[]>)registered.OnRefreshData)(null!, args);
            Assert.AreEqual(1, calls.Count);
            Assert.AreSame(args, calls[0], "the engine's part gets its own arguments");

            WithDescriber(new TaomSettings { EnableRoleEffects = true }, () =>
            {
                var troop = Character("t");
                foreach (var full in new[] { new object[] { troop }, new object[] { troop, true } })
                {
                    var rows = new PropertyBasedTooltipVM(typeof(CharacterObject), full).TooltipPropertyList;
                    Assert.AreSame(full, calls[calls.Count - 1]);
                    var words = TroopRoleWords.TooltipRows(Describer(new TaomSettings { EnableRoleEffects = true }), TroopRoleWords.SubjectOf(troop));
                    CollectionAssert.AreEqual(new[] { "" }.Concat(words.Select(row => row.Key)).ToArray(), rows.Select(row => row.DefinitionLabel).ToArray());
                    CollectionAssert.AreEqual(new[] { "" }.Concat(words.Select(row => row.Value)).ToArray(), rows.Select(row => row.ValueLabel).ToArray());
                    Assert.AreEqual(0, rows[1].PropertyModifier & (int)TooltipProperty.TooltipPropertyFlags.MultiLine, "the role stands beside its label");
                    Assert.IsTrue(rows.Skip(2).All(row => (row.PropertyModifier & (int)TooltipProperty.TooltipPropertyFlags.MultiLine) != 0), "a long line breaks");
                }
                Assert.AreEqual(0, new PropertyBasedTooltipVM(typeof(CharacterObject), new object[] { Character("t", hero: true) }).TooltipPropertyList.Count, "hero");
                Assert.AreEqual(0, new PropertyBasedTooltipVM(typeof(CharacterObject), new object[] { Character("other") }).TooltipPropertyList.Count, "no role");
            });
            WithDescriber(new TaomSettings { EnableTroopRoles = false },
                () => Assert.AreEqual(0, new PropertyBasedTooltipVM(typeof(CharacterObject), new object[] { Character("t") }).TooltipPropertyList.Count, "off"));
        }
        finally
        {
            InformationManager.UnregisterTooltip<CharacterObject>();
            if (before)
                InformationManager.RegisterTooltip<CharacterObject, PropertyBasedTooltipVM>((Action<PropertyBasedTooltipVM, object[]>)old.OnRefreshData, old.MovieName);
        }
    }

    [TestMethod]
    public void TheClient_RegistersTheTooltipOnce_AtTheFirstGameStart()
    {
        var source = RepoPaths.ReadSource("Client/ClientSubModule.cs", stripComments: true);
        Assert.AreEqual(1, Regex.Matches(source, Regex.Escape("TroopTooltipRole.Register();")).Count);
        var start = source.IndexOf("protected override void OnGameStart(", StringComparison.Ordinal);
        var body = source.Substring(start, source.IndexOf("public override void OnGameEnd(", start, StringComparison.Ordinal) - start);
        Assert.IsTrue(Regex.IsMatch(body, @"if \(_uiExtender != null\)\s*return;\s*_uiExtender = [\s\S]*TroopTooltipRole\.Register\(\);\s*\}\s*$"), "behind the return that ends every later game start");
    }
}
