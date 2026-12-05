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

    private static XmlElement RoleRow() => All().Single(e => e.GetAttribute("Id") == "TaomTargetRoleRow");

    private static XmlElement EffectsRow() => All().Single(e => e.GetAttribute("Id") == "TaomTargetEffectsRow");

    [TestMethod]
    public void EveryBinding_ResolvesOnTheEnginesViewModelOrTheMixin()
    {
        var (failures, count) = PrefabBindingWalker.Walk(
            Markup(), typeof(AgentInteractionInterfaceVM), null, typeof(MissionAgentStatusVM), typeof(MissionAgentStatusBattleHudMixin));

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
        Assert.AreEqual(4 + 4 + TroopMarkLook.Marks + 1 + (HeldEffect.Kinds + 2) * 2, count,
            "three conditions, the step back, four values, the marks, the effects row, five held-effect slots and two fear slots");
    }

    [TestMethod]
    public void ThePlate_StandsUnderTheThreeConditionsOfTheName()
    {
        var conditions = Plate().SelectNodes("ancestor::*[@IsVisible or @IsHidden]")!.OfType<XmlElement>()
            .Select(e => e.GetAttribute("IsVisible") + e.GetAttribute("IsHidden")).ToArray();

        CollectionAssert.AreEquivalent(new[] { "@DisplayInteractionText", "@HasForcedMessages", "@IsActive" }, conditions);
        Assert.AreEqual("CoverChildren", Plate().GetAttribute("HeightSizePolicy"));
        Assert.AreEqual(CrosshairRoleLine.PlateHeight, float.Parse(RoleRow().GetAttribute("SuggestedHeight"), CultureInfo.InvariantCulture));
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
        var widgets = RoleRow().SelectNodes("descendant::FactionImageWidget")!.OfType<XmlElement>().ToArray();
        var marks = Enum.GetValues(typeof(EffectMark)).Cast<EffectMark>().ToArray();

        CollectionAssert.AreEqual(marks.Select(TroopMarkLook.IconOf).ToArray(), widgets.Select(w => w.GetAttribute("ImageId")).ToArray());
        CollectionAssert.AreEqual(marks.Select(m => "@HudTarget" + m).ToArray(), widgets.Select(w => w.GetAttribute("IsVisible")).ToArray());
        Assert.IsTrue(widgets.All(w => w.GetAttribute("SuggestedWidth") == "24" && w.GetAttribute("SuggestedHeight") == "24" && w.GetAttribute("MarginLeft") == "4"));
    }

    [TestMethod]
    public void ActiveEffectsRow_HasSevenSlots_FiveHeldEffectsThenSuppressAndDemoralize()
    {
        var frame = Plate().SelectNodes("Children/Widget[@Sprite='WhiteFrame_9']")!.OfType<XmlElement>().Single();
        var stack = frame.SelectNodes("Children/ListPanel")!.OfType<XmlElement>().Single();
        var rows = stack.SelectNodes("Children/ListPanel")!.OfType<XmlElement>().ToArray();

        Assert.AreEqual("CoverChildren", frame.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual("VerticalTopToBottom", stack.GetAttribute("StackLayout.LayoutMethod"));
        CollectionAssert.AreEqual(new[] { "TaomTargetRoleRow", "TaomTargetEffectsRow" }, rows.Select(r => r.GetAttribute("Id")).ToArray());

        var effectsRow = EffectsRow();
        Assert.AreEqual("Fixed", effectsRow.GetAttribute("HeightSizePolicy"));
        Assert.AreEqual(CrosshairRoleLine.EffectsRowHeight, float.Parse(effectsRow.GetAttribute("SuggestedHeight"), CultureInfo.InvariantCulture));
        Assert.AreEqual("@HudTargetHasEffects", effectsRow.GetAttribute("IsVisible"));

        var slots = effectsRow.SelectNodes("Children/ListPanel")!.OfType<XmlElement>().ToArray();
        var kinds = Enum.GetValues(typeof(HeldEffectKind)).Cast<HeldEffectKind>().ToArray();
        var fearMarks = new[] { EffectMark.Suppress, EffectMark.Demoralize };
        Assert.AreEqual(kinds.Length + fearMarks.Length, slots.Length);

        for (var i = 0; i < kinds.Length; i++)
        {
            var kind = kinds[i];
            var slot = slots[i];
            Assert.AreEqual("@HudTargetHeld" + kind, slot.GetAttribute("IsVisible"));
            Assert.AreEqual("true", slot.GetAttribute("DoNotAcceptEvents"));

            var icon = slot.SelectNodes("Children/FactionImageWidget")!.OfType<XmlElement>().Single();
            Assert.AreEqual(EffectBarModel.ImageIdOf(kind), icon.GetAttribute("ImageId"));
            Assert.AreEqual("", icon.GetAttribute("Color"), "held effect icons draw untinted");
            Assert.AreEqual("true", icon.GetAttribute("DoNotAcceptEvents"));

            var seconds = slot.SelectNodes("Children/TextWidget")!.OfType<XmlElement>().Single();
            Assert.AreEqual($"@HudTargetHeld{kind}Seconds", seconds.GetAttribute("Text"));
            Assert.AreEqual("Mission.MainAgentHUD.TakenDamageFeed.Text", seconds.GetAttribute("Brush"));
            Assert.AreEqual("18", seconds.GetAttribute("Brush.FontSize"));
            Assert.AreEqual(EffectBarModel.NameColorOf(kind), seconds.GetAttribute("Brush.FontColor"));
            Assert.AreEqual("true", seconds.GetAttribute("DoNotAcceptEvents"));
        }

        for (var i = 0; i < fearMarks.Length; i++)
        {
            var mark = fearMarks[i];
            var slot = slots[kinds.Length + i];
            Assert.AreEqual("@HudTargetHeld" + mark, slot.GetAttribute("IsVisible"));
            Assert.AreEqual("true", slot.GetAttribute("DoNotAcceptEvents"));

            var icon = slot.SelectNodes("Children/FactionImageWidget")!.OfType<XmlElement>().Single();
            Assert.AreEqual(TroopMarkLook.IconOf(mark), icon.GetAttribute("ImageId"));
            Assert.AreEqual("", icon.GetAttribute("Color"), "held fear icons draw untinted");
            Assert.AreEqual("true", icon.GetAttribute("DoNotAcceptEvents"));

            var seconds = slot.SelectNodes("Children/TextWidget")!.OfType<XmlElement>().Single();
            Assert.AreEqual("@HudTargetHeldFearSeconds", seconds.GetAttribute("Text"));
            Assert.AreEqual("Mission.MainAgentHUD.TakenDamageFeed.Text", seconds.GetAttribute("Brush"));
            Assert.AreEqual("18", seconds.GetAttribute("Brush.FontSize"));
            Assert.AreEqual(TroopMarkLook.ColorOf(mark), seconds.GetAttribute("Brush.FontColor"));
            Assert.AreEqual("true", seconds.GetAttribute("DoNotAcceptEvents"));
        }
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
    public void TheMixin_RefreshesTargetEffectsThroughEffectBarModel_AndResetsOnNewTarget()
    {
        StringAssert.Contains(Crosshair(), "private readonly EffectBarModel _targetEffects = new EffectBarModel();");
        StringAssert.Contains(Crosshair(), "private readonly TargetFearState _targetFear = new TargetFearState();");
        StringAssert.StartsWith(Method("ShowTarget"), "private void ShowTarget(Agent? agent) { _targetEffects.Reset(); _targetFear.Reset();");

        var refresh = Method("RefreshTarget");
        StringAssert.Contains(refresh, "if (_targetLine.Shown) { RefreshTargetEffects(target as Agent); "
            + "HudTargetOffset = CrosshairRoleLine.OffsetFor(focus!.PrimaryInteractionMessages[1].Message, _hudTargetHasEffects); }");
        StringAssert.Contains(refresh, "else if (_hudTargetHasEffects) { HudTargetHasEffects = false; }");

        var effects = Method("RefreshTargetEffects");
        StringAssert.Contains(effects, "if (mission == null) { _targetEffects.Reset(); _targetFear.Reset(); if (_hudTargetHasEffects) HudTargetHasEffects = false; return; }");
        var read = effects.IndexOf("TroopRoleHooks.EffectsOn(agent, _targetEffectBuffer)", StringComparison.Ordinal);
        var readFear = effects.IndexOf("TroopRoleHooks.FearOn(agent, out var fearMark, out var fearLeft)", StringComparison.Ordinal);
        var idle = effects.IndexOf("if (count == 0 && !_targetEffects.AnyVisible && !hasFear && !_targetFear.IsVisible) { if (_hudTargetHasEffects) HudTargetHasEffects = false; return; }", StringComparison.Ordinal);
        var refreshRows = effects.IndexOf("_targetEffects.Refresh(_targetEffectBuffer, count, mission.CurrentTime); _targetFear.Refresh(hasFear, fearMark, fearLeft); HudTargetHasEffects = _targetEffects.AnyVisible || _targetFear.IsVisible;", StringComparison.Ordinal);
        Assert.IsTrue(read >= 0 && readFear > read && idle > readFear && refreshRows > idle, "read the effects and fear, return while none is held or shown, then refresh the rows: " + effects);
        StringAssert.Contains(effects, "HudTargetHeldSuppress = _targetFear.IsSuppress; HudTargetHeldDemoralize = _targetFear.IsDemoralize; HudTargetHeldFearSeconds = _targetFear.SecondsText;");
        StringAssert.Contains(Crosshair(), "public bool HudTargetHeldSuppress { get => _hudTargetHeldSuppress; set => SetField(ref _hudTargetHeldSuppress, value, nameof(HudTargetHeldSuppress)); }");
        StringAssert.Contains(Crosshair(), "public bool HudTargetHeldDemoralize { get => _hudTargetHeldDemoralize; set => SetField(ref _hudTargetHeldDemoralize, value, nameof(HudTargetHeldDemoralize)); }");
        StringAssert.Contains(Crosshair(), "public string HudTargetHeldFearSeconds { get => _hudTargetHeldFearSeconds; set => SetField(ref _hudTargetHeldFearSeconds, value, nameof(HudTargetHeldFearSeconds)); }");
    }

    [DataTestMethod]
    [DynamicData(nameof(HeldKinds), DynamicDataSourceType.Method)]
    public void TheMixin_SetsEachHeldKindsIconAndSeconds_FromItsOwnRow(string kind)
    {
        var local = char.ToLowerInvariant(kind[0]) + kind.Substring(1);
        StringAssert.Contains(Method("RefreshTargetEffects"),
            $"var {local} = _targetEffects.Row(HeldEffectKind.{kind}); HudTargetHeld{kind} = {local}.IsVisible; HudTargetHeld{kind}Seconds = {local}.SecondsText;");
        StringAssert.Contains(Crosshair(), $"public bool HudTargetHeld{kind} {{ get => _hudTargetHeld{kind}; set => SetField(ref _hudTargetHeld{kind}, value, nameof(HudTargetHeld{kind})); }}");
        StringAssert.Contains(Crosshair(), $"public string HudTargetHeld{kind}Seconds {{ get => _hudTargetHeld{kind}Seconds; set => SetField(ref _hudTargetHeld{kind}Seconds, value, nameof(HudTargetHeld{kind}Seconds)); }}");
    }

    private static System.Collections.Generic.IEnumerable<object[]> HeldKinds() =>
        Enum.GetNames(typeof(HeldEffectKind)).Select(name => new object[] { name });

    /// <summary>One method of the crosshair part, squeezed, from its signature to the next member.</summary>
    private static string Method(string name)
    {
        var src = Crosshair();
        var start = src.IndexOf("private void " + name + "(", StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, name + " not found");
        var next = Regex.Match(src.Substring(start + 1), @" (?:(?:private|public|internal)\b|\[DataSourceProperty\])");
        return next.Success ? src.Substring(start, next.Index + 1) : src.Substring(start);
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
