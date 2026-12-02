using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.FirstUseHints;
using TAOM.Features.FirstUseHints.Hooks;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.FirstUseHints;

/// <summary>
/// #882 wiring. The tour state is reset in <c>FirstUseHintsBehavior</c>'s constructor, so it holds only while the module
/// builds a fresh behavior inside the declaration's factory, which the runner calls once per campaign start. The other
/// pins are contracts with the vanilla tutorial system that a build cannot see: the id on a client step's
/// <c>[Tutorial]</c> attribute, the two text rows the bubble reads by that id, and the widget id a step highlights.
/// </summary>
[TestClass]
public class FirstUseHintsWiringTests
{
    private const string ModulePath = "Main/Features/FirstUseHints/FirstUseHintsModule.cs";
    private const string StepsPath = "Client/Features/FirstUseHints/CareerHints.cs";
    private const string StringsPath = "Main/_Module/ModuleData/taom_module_strings.xml";
    private const string ThemedCharacterPath = "Main/_Module/GUI/PreFabs/FactionUI/TAOMCharacterDeveloper.xml";
    private const string VanillaCareerButtonPath = "Client/Features/CareerSystem/UI/CareerButtonPrefab.cs";
    private const string AdapterPath = "Client/Features/FirstUseHints/TutorialSystemAdapter.cs";

    private static readonly Regex InlinePerCampaign =
        new Regex(@"CampaignBehaviorDecl\.Of\(\s*r\s*=>\s*new\s+FirstUseHintsBehavior\(");

    private static readonly Regex AnyConstruction = new Regex(@"new\s+FirstUseHintsBehavior\(");

    private static string FullPath(string relative) => RepoPaths.RepoPath(relative.Split('/'));

    private static bool IsBuiltInlinePerCampaign(string source) =>
        InlinePerCampaign.Matches(source).Count == 1 && AnyConstruction.Matches(source).Count == 1;

    [TestMethod]
    public void FeatureModules_ListTheModuleOnce()
    {
        Assert.AreEqual(1, FeatureModules.All.OfType<FirstUseHintsModule>().Count(),
            "FirstUseHintsModule must be listed exactly once in Main/Composition/FeatureModules.cs");
    }

    [TestMethod]
    public void Module_OwnsSaveData_SoAFaultFailsClosed() => Assert.IsTrue(new FirstUseHintsModule().OwnsSaveData);

    [TestMethod]
    public void Module_BuildsTheBehaviorInlineAsTheFactoryBody()
    {
        var src = RepoPaths.ReadSource(ModulePath, stripComments: true);

        Assert.IsTrue(IsBuiltInlinePerCampaign(src),
            "FirstUseHintsModule must build FirstUseHintsBehavior with new as the CampaignBehaviorDecl factory's body, "
            + "exactly once: its constructor is the per-campaign reset of the tour.");
    }

    [DataTestMethod]
    [DataRow("CampaignBehaviorDecl.Of(r => _cached ??= new FirstUseHintsBehavior(a, b)),")]
    [DataRow("private static readonly FirstUseHintsBehavior Shared = new FirstUseHintsBehavior(a, b); CampaignBehaviorDecl.Of(r => Shared),")]
    [DataRow("CampaignBehaviorDecl.Of(r => new FirstUseHintsBehavior(a, b)), var x = new FirstUseHintsBehavior(a, b);")]
    public void InlinePin_RejectsACachedOrSharedBehavior(string source) =>
        Assert.IsFalse(IsBuiltInlinePerCampaign(source));

    [TestMethod]
    public void HintIds_AreUnique()
    {
        Assert.AreEqual(HintIds.All.Count, HintIds.All.Distinct().Count());
    }

    [TestMethod]
    public void EveryHintId_HasOneClientStepWithThatTutorialAttribute()
    {
        var src = RepoPaths.ReadSource(StepsPath, stripComments: true);
        var attributed = Regex.Matches(src, @"\[Tutorial\(HintIds\.(\w+)\)\]").Cast<Match>()
            .Select(m => (string)typeof(HintIds).GetField(m.Groups[1].Value)!.GetRawConstantValue()!)
            .OrderBy(id => id).ToList();

        CollectionAssert.AreEqual(HintIds.All.OrderBy(id => id).ToList(), attributed,
            "GauntletTutorialSystem maps a listed CampaignTutorial to a step by the [Tutorial] id: a hint id with no "
            + "step never shows, and it stays pending for the whole campaign.");
    }

    [TestMethod]
    public void EveryHintId_HasItsTitleAndDescriptionRows()
    {
        var ids = XDocument.Load(FullPath(StringsPath)).Descendants("string")
            .Select(s => (string?)s.Attribute("id")).ToList();

        foreach (var hint in HintIds.All)
        {
            // TutorialItemVM.RefreshValues reads both rows with GameTexts.FindText(<id>, <tutorial id>).
            CollectionAssert.Contains(ids, "str_campaign_tutorial_title." + hint);
            CollectionAssert.Contains(ids, "str_campaign_tutorial_description." + hint);
        }
    }

    [TestMethod]
    public void CareerButtonHint_HighlightsAnIdBothCharacterScreensCarry()
    {
        var steps = RepoPaths.ReadSource(StepsPath, stripComments: true);
        var themed = XDocument.Load(FullPath(ThemedCharacterPath));
        var vanillaButton = RepoPaths.ReadSource(VanillaCareerButtonPath, stripComments: true);

        StringAssert.Contains(steps, "HighlightedVisualElementID = HintIds.CareerButtonWidgetId");
        Assert.AreEqual(1, themed.Descendants().Count(e => (string?)e.Attribute("Id") == HintIds.CareerButtonWidgetId),
            "ElementNotificationWidget finds its target by widget Id: the themed character page needs the button under this Id");
        StringAssert.Contains(vanillaButton, "Id=\\\"" + HintIds.CareerButtonWidgetId + "\\\"");
    }

    [TestMethod]
    public void ThemedCharacterPage_CarriesTheHighlightFrameBoundToTheNativeScreen()
    {
        var themed = XDocument.Load(FullPath(ThemedCharacterPath));

        var frame = themed.Descendants("ElementNotificationWidget").Single();

        // CharacterScreenVM wraps the vanilla CharacterDeveloperVM as Native; that view model owns TutorialNotification.
        // Two plain steps, as the Career button and the vanilla page each bind one of them already.
        Assert.AreEqual("{Native}", (string?)frame.Parent!.Parent!.Attribute("DataSource"));
        Assert.AreEqual("{TutorialNotification}", (string?)frame.Attribute("DataSource"));
        Assert.AreEqual("@ElementID", (string?)frame.Attribute("ElementID"));
        Assert.AreEqual("TutorialFrameWidget", (string?)frame.Attribute("TutorialFrameWidget"));
        Assert.AreEqual("TutorialFrameWidget",
            (string?)frame.Descendants("TutorialHighlightItemBrushWidget").Single().Attribute("Id"));
    }

    [TestMethod]
    public void EveryStep_DerivesFromTutorialItemBaseAndHasAPublicParameterlessConstructor()
    {
        // GauntletTutorialSystem.RegisterTutorialTypes keeps a type that derives from TutorialItemBase, carries
        // [Tutorial(id)] and answers GetConstructor(Type.EmptyTypes), which finds a public constructor only; a miss
        // drops the step with a failed assert and no other sign. A source pin, because the test host does not load
        // SandBox.GauntletUI, so reflection over TAOM.Client cannot see these types.
        var src = RepoPaths.ReadSource(StepsPath, stripComments: true);

        var steps = Regex.Matches(src, @"\[Tutorial\(HintIds\.\w+\)\]\s*internal sealed class (\w+) : TutorialItemBase\b");

        Assert.AreEqual(HintIds.All.Count, steps.Count, "every [Tutorial] class must derive from TutorialItemBase directly");
        foreach (Match step in steps)
        {
            StringAssert.Matches(src, new Regex(@"\n    public " + step.Groups[1].Value + @"\(\)\s*\{"),
                step.Groups[1].Value + " needs a public parameterless constructor");
        }
    }

    [TestMethod]
    public void ClientSubModule_OnGameEnd_UnloadsTheTutorialSystemBeforeAnyOtherCall()
    {
        var src = Regex.Replace(RepoPaths.ReadSource("Client/ClientSubModule.cs", stripComments: true), @"\s+", " ");

        // The system listens on the ended game's event manager, which Game.Destroy clears after this hook: a system left
        // running would tick against a game that is gone. A call before the unload that threw would skip it.
        StringAssert.Contains(src,
            "public override void OnGameEnd(Game game) { base.OnGameEnd(game); Features.FirstUseHints.TutorialSystemAdapter.OnGameEnd();");
    }

    [TestMethod]
    public void CareerPageHint_ForgetsItsSightingWhenItLeavesTheList()
    {
        var src = RepoPaths.ReadSource(StepsPath, stripComments: true);
        var page = src.Substring(src.IndexOf("class CareerPageHint", StringComparison.Ordinal));
        page = page.Substring(0, page.IndexOf("[Tutorial(", StringComparison.Ordinal));

        // GauntletTutorialSystem calls OnDeactivate when a step is no longer listed, which is what a dismissed hint is.
        // Without the reset, a tour started again completes the page hint before the player has seen the page.
        StringAssert.Contains(page, "public override void OnDeactivate() => _latch.Reset();");
    }

    [TestMethod]
    public void CareerAbilityHint_ShowsOnlyInABattle()
    {
        var src = RepoPaths.ReadSource(StepsPath, stripComments: true);

        StringAssert.Matches(src, new Regex(
            @"private bool KeyIsBoundForACareerHero\(\)\s*\{\s*if \(Mission\.Current\?\.Mode != MissionMode\.Battle \|\|"));
    }

    [TestMethod]
    [DataRow("CareerButtonHint", "true")]
    [DataRow("CareerPageHint", "true")]
    [DataRow("CareerAbilityHint", "false")]
    public void Step_MouseRequired_MatchesVanillaForItsContext(string step, string expected)
    {
        StringAssert.Contains(StepBody(step), "MouseRequired = " + expected + ";",
            step + ": TutorialItemPanel.xml shows the bubble's close button and hint check box only when RequiresMouse is "
            + "true. Vanilla's screen steps set MouseRequired, its mission steps do not.");
    }

    [TestMethod]
    public void CareerButtonHint_ClearsItsHighlightWhileTheCharacterPageStillListens()
    {
        var body = Regex.Replace(StepBody("CareerButtonHint"), @"\s+", " ");

        StringAssert.Contains(body, "public override void OnTutorialContextChanged(TutorialContextChangedEvent obj)",
            "the page's deactivate sends the context change before its finalize unregisters the view model; the system "
            + "resets the step only on its next tick, too late to move the frame back, so the arrow keeps a dead frame");
        StringAssert.Contains(body, "new TutorialNotificationElementChangeEvent(string.Empty)");
    }

    [TestMethod]
    public void CareerAbilityHint_CompletesAfterItsTimeOnScreen()
    {
        var body = StepBody("CareerAbilityHint");

        StringAssert.Contains(body, "if (_onScreen.Seconds < ShownSeconds && !CareerHintState.AbilityWasUsed())",
            "a mission bubble has no close button, so without a time limit it shows in every battle until the ability is used");
        StringAssert.Matches(body, new Regex(@"return false;\s*_onScreen\.Reset\(\);\s*return true;"),
            "a completed step leaves the list with no OnDeactivate, so the completion resets the timer itself");
        StringAssert.Contains(body, "public override void OnDeactivate() => _onScreen.Reset();");
        StringAssert.Contains(body, "_onScreen.Mark(Mission.Current!, Mission.Current!.CurrentTime);",
            "without the mark in the activation test the count never moves and the time limit never fires");
    }

    [TestMethod]
    public void TutorialSystemAdapter_LoadsEveryAssemblysTypesBeforeTheStart()
    {
        var src = Regex.Replace(RepoPaths.ReadSource(AdapterPath, stripComments: true), @"\s+", " ");
        var check = src.IndexOf("if (!EveryTypeLoads()) return false;", StringComparison.Ordinal);
        var start = src.IndexOf("GauntletTutorialSystem.OnInitialize();", StringComparison.Ordinal);

        Assert.IsTrue(check >= 0 && start > check,
            "the system adds its layer before RegisterTutorialTypes calls GetTypes with no catch; a throw there leaves a "
            + "half-built system that throws on every frame, so the adapter must load the same types first");
        StringAssert.Contains(src, "ModuleHelper.GetActiveGameAssemblies()");
        StringAssert.Contains(src, ".GetTypes()");
    }

    private static string StepBody(string step)
    {
        var src = RepoPaths.ReadSource(StepsPath, stripComments: true);
        var start = src.IndexOf("class " + step + " ", StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, step + " is not in " + StepsPath);
        var end = src.IndexOf("[Tutorial(", start, StringComparison.Ordinal);
        if (end < 0)
            end = src.IndexOf("internal static class CareerHintState", start, StringComparison.Ordinal);
        return end > start ? src.Substring(start, end - start) : src.Substring(start);
    }

    private static Container ContainerWithTheModule()
    {
        var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IOutcomeLog>());
        container.RegisterInstance(Substitute.For<IInquiryAdapter>());
        container.RegisterInstance(Substitute.For<ICoopSessionProvider>());
        container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
        new FirstUseHintsModule().RegisterServices(container);
        return container;
    }

    [TestMethod]
    public void Module_RegistersEveryServiceItsOwnServiceNeeds()
    {
        // The five instances above are registered by other features in production (IoC.cs, CoopInteropIoC, EnlistmentIoC).
        var errors = ContainerWithTheModule().Validate(typeof(FirstUseHintsService));

        Assert.AreEqual(0, errors.Length, string.Join("; ", errors.Select(e => e.Value.Message)));
    }

    [TestMethod]
    public void Module_WithNoClient_ResolvesTheNullTutorialAdapter()
    {
        Assert.IsInstanceOfType(ContainerWithTheModule().Resolve<ITutorialSystemAdapter>(), typeof(NullTutorialSystemAdapter));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Module_BehaviorFactory_BuildsTheBehaviorFromTheContainer()
    {
        var behavior = new FirstUseHintsModule().CampaignBehaviors.Single().Create(ContainerWithTheModule());

        Assert.IsInstanceOfType(behavior, typeof(FirstUseHintsBehavior));
    }

    [TestMethod]
    public void TaomSettings_StartButton_StartsTheTour()
    {
        var src = RepoPaths.ReadSource("Main/Features/TaomSettings.cs", stripComments: true);

        StringAssert.Matches(src, new Regex(
            @"\[SettingPropertyButton\(""(\{=[A-Za-z0-9_]+\})?Start the Interface Tour""[\s\S]*?public System\.Action StartInterfaceTourAction \{ get; set; \} = static \(\) =>\s*\{\s*try\s*\{\s*TAOM\.IoC\.Resolve<TAOM\.Features\.FirstUseHints\.FirstUseHintsService>\(\)\.StartTourFromSettings\(\);"));
    }
}
