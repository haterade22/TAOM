using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.MountAndBlade.ViewModelCollection;
using TaleWorlds.MountAndBlade.ViewModelCollection.Missions.Interaction;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.BattleHud.Widgets;
using TAOM.Features.FactionMap.Widgets;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.BattleHud;

// Issue #1722: the markup, the engine facts it stands on and the wiring. The look itself is checked in the game.
[TestClass]
[TestCategory("RequiresGame")]
public class CrosshairRolePrefabTests
{
    private const string NativeAgentFocus = @"Modules\Native\GUI\Prefabs\Mission\AgentFocus.xml";
    private const string Mixin = "Client/Features/BattleHud/UI/MissionAgentStatusBattleHudMixin.cs";

    [ClassInitialize]
    public static void Init(TestContext _)
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game install unavailable: " + string.Join("; ", GameAssemblies.Diagnostics));
    }

    private static XmlElement Markup() => new CrosshairRolePrefab().GetDocument().DocumentElement!;

    private static XmlElement[] All() => Markup().SelectNodes("descendant-or-self::*")!.OfType<XmlElement>().Where(e => e.Name != "Children").ToArray();

    private static XmlElement Plate() => All().Single(e => e.GetAttribute("Id") == "TaomTargetRolePlate");

    [TestMethod]
    public void EveryBinding_ResolvesOnTheEnginesViewModelOrTheMixin()
    {
        var (failures, count) = PrefabBindingWalker.Walk(
            Markup(), typeof(AgentInteractionInterfaceVM), null, typeof(MissionAgentStatusVM), typeof(MissionAgentStatusBattleHudMixin));

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
        Assert.AreEqual(4 + 4 + TroopMarkLook.Marks, count, "three conditions, the step back, four values and the marks");
    }

    [TestMethod]
    public void ThePlate_StandsUnderTheThreeConditionsOfTheName()
    {
        var conditions = Plate().SelectNodes("ancestor::*[@IsVisible or @IsHidden]")!.OfType<XmlElement>()
            .Select(e => e.GetAttribute("IsVisible") + e.GetAttribute("IsHidden")).ToArray();

        CollectionAssert.AreEquivalent(new[] { "@DisplayInteractionText", "@HasForcedMessages", "@IsActive" }, conditions);
        Assert.AreEqual(CrosshairRoleLine.PlateHeight, float.Parse(Plate().GetAttribute("SuggestedHeight"), CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void ThePlate_TakesNoClicks()
    {
        foreach (var element in All())
            Assert.AreEqual("true", element.GetAttribute("DoNotAcceptEvents"), element.Name);
    }

    [TestMethod]
    public void EachMark_HasItsOwnWidget_InTheOrderOfTheMarks_WithAFixedPicture()
    {
        var widgets = All().Where(e => e.Name == nameof(FactionImageWidget)).ToArray();
        var marks = Enum.GetValues(typeof(EffectMark)).Cast<EffectMark>().ToArray();

        CollectionAssert.AreEqual(marks.Select(TroopMarkLook.IconOf).ToArray(), widgets.Select(w => w.GetAttribute("ImageId")).ToArray());
        CollectionAssert.AreEqual(marks.Select(m => "@HudTarget" + m).ToArray(), widgets.Select(w => w.GetAttribute("IsVisible")).ToArray());
        Assert.IsTrue(widgets.All(w => w.GetAttribute("SuggestedWidth") == "24" && w.GetAttribute("SuggestedHeight") == "24" && w.GetAttribute("MarginLeft") == "4"));
    }

    [TestMethod]
    public void TheRolesPicture_IsTintedAndTakesTheRole()
    {
        var picture = All().Single(e => e.Name == nameof(TaomTroopRoleWidget));

        Assert.AreEqual("@HudTargetRole", picture.GetAttribute("Role"));
        Assert.AreEqual("#E6CC8CFF", picture.GetAttribute("Color"));
    }

    [TestMethod]
    public void TheEnginesFocusField_Binds()
    {
        Assert.IsNotNull(MissionAgentStatusBattleHudMixin.BindFocusedObject(), "AgentInteractionInterfaceVM._currentFocusedObject moved: the line is off");
    }

    [TestMethod]
    [DataRow(nameof(EffectMark.Bleed))]
    [DataRow(nameof(EffectMark.Puncture))]
    [DataRow(nameof(EffectMark.Poison))]
    [DataRow(nameof(EffectMark.Sunder))]
    [DataRow(nameof(EffectMark.Stun))]
    [DataRow(nameof(EffectMark.Slow))]
    [DataRow(nameof(EffectMark.Suppress))]
    [DataRow(nameof(EffectMark.Demoralize))]
    [DataRow(nameof(EffectMark.Knockdown))]
    [DataRow(nameof(EffectMark.Unsteady))]
    public void TheMixin_GivesEachMarkToItsOwnValue(string mark)
    {
        StringAssert.Contains(Crosshair(), $"HudTarget{mark} = _targetLine.Has(EffectMark.{mark});");
        StringAssert.Contains(Crosshair(), $"HudTarget{mark} {{ get => _hudTarget{mark}; set => SetField(ref _hudTarget{mark}, value, nameof(HudTarget{mark})); }}");
    }

    [TestMethod]
    public void TheMixin_RefreshesTheLineEachTick_AndNeverInTheSeatOrWithoutAPlayer()
    {
        StringAssert.Contains(Squeeze(RepoPaths.ReadSource(Mixin, stripComments: true)), "RefreshTarget(vm); }");
        StringAssert.Contains(Crosshair(), "focus.IsActive && !SeatPresence.IsSeated && Mission.Current?.MainAgent != null");
        StringAssert.Contains(Crosshair(), "if (_targetLine.IsNewTarget(target)) ShowTarget(target as Agent);");
        StringAssert.Contains(Crosshair(), "agent != null && agent.IsHuman ? agent.Character : null");
    }

    [TestMethod]
    public void TheRolesWidget_GivesEveryPictureBack_AndReadsNoDiskAtAChangeOfTheRole()
    {
        var src = Squeeze(RepoPaths.ReadSource("Client/Features/BattleHud/Widgets/TaomTroopRoleWidget.cs", stripComments: true));
        var setter = Regex.Match(src, "public int Role .*?(?=protected override)").Value;
        var leave = src.Substring(src.IndexOf("protected override void OnDisconnectedFromRoot()", StringComparison.Ordinal));

        StringAssert.Contains(setter, "ShowPicture();");
        Assert.IsFalse(setter.Contains("Hold()") || setter.Contains("Acquire"), setter);
        StringAssert.Contains(leave.Substring(0, leave.IndexOf("private void Hold()", StringComparison.Ordinal)), "RuntimeSpriteFactory.Release(file);");
        Assert.AreEqual(1, Regex.Matches(src, Regex.Escape("RuntimeSpriteFactory.Acquire(")).Count);
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void TheInstalledPrefab_HasTheOneRoot_AndTheRowsThePlateIsMeasuredFrom()
    {
        var path = Path.Combine(GameAssemblies.GameDir, NativeAgentFocus);
        if (!File.Exists(path))
            Assert.Inconclusive("AgentFocus.xml not found at " + path);
        var doc = new XmlDocument();
        doc.Load(path);
        var extension = CustomAttributeData.GetCustomAttributes(typeof(CrosshairRolePrefab)).Single(a => a.AttributeType.Name == "PrefabExtensionAttribute");

        Assert.AreEqual("AgentFocus", extension.ConstructorArguments[0].Value);
        var roots = doc.SelectNodes((string)extension.ConstructorArguments[1].Value!)!.OfType<XmlElement>().ToArray();
        Assert.AreEqual(1, roots.Length);
        var text = roots[0].ChildNodes.OfType<XmlElement>().First();
        Assert.AreEqual("@DisplayInteractionText", text.GetAttribute("IsVisible"));
        Assert.AreEqual("-40", text.GetAttribute("PositionYOffset"));
        Assert.AreEqual("Bottom", text.GetAttribute("VerticalAlignment"));
        Assert.AreEqual("@HasForcedMessages", ((XmlElement)text.SelectSingleNode("descendant::ListPanel[@DataSource='{PrimaryInteractionMessages}']/ancestor::Widget[1]")!).GetAttribute("IsHidden"));
        Assert.AreEqual("@IsActive", ((XmlElement)text.SelectSingleNode("descendant::ListPanel[@DataSource='{PrimaryInteractionMessages}']")!).GetAttribute("IsVisible"));
        Assert.AreEqual("42", ((XmlElement)text.SelectSingleNode("descendant::ListPanel[@DataSource='{PrimaryInteractionMessages}']/descendant::ListPanel[@MinHeight]")!).GetAttribute("MinHeight"));
    }

    private static string Crosshair() => Squeeze(RepoPaths.ReadSource(Mixin.Replace(".cs", ".Crosshair.cs"), stripComments: true));

    private static string Squeeze(string text) => Regex.Replace(text, @"\s+", " ");
}
