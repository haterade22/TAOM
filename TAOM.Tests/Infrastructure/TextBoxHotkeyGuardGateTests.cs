using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.Infrastructure;

/// <summary>
/// A text box on a screen that polls hotkeys must stop those keys while the player types: Gauntlet gives the typed
/// letters to the focused EditableTextWidget and to the screen's hotkey poll in the same frame, and the engine blocks
/// nothing (v1.5.7 ScreenLayer.ProcessEvents, GauntletLayer.IsFocusedOnInput only reports). Vanilla guards by hand
/// where it has a box (GauntletInventoryScreen.OnFrameTick :45, CustomBattleScreen.OnFrameTick :80). TAOM missed it
/// twice: the supply order screen (docs/reviews/rca-supply-search-2026-09-13.md) and the party screen search
/// (docs/reviews/rca-party-troop-search-2026-12-04.md, #1731: typing "axe" gave away the whole party).
/// So every TAOM prefab with a text box (an EditableTextWidget or a subclass) names, here, what stops its screen's keys. A new box fails this
/// test until its author answers that question.
/// </summary>
[TestClass]
public class TextBoxHotkeyGuardGateTests
{
    private static readonly Dictionary<string, string> Guards = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CustomBattle/ArmyComposition.xml"] =
            "an IntegerInputTextWidget inside vanilla's CustomBattleScreen (CustomBattleScreen.xml <ArmyComposition>), which " +
            "returns on _gauntletLayer.IsFocusedOnInput() (v1.5.7 :80)",
        ["CustomBattle/CustomBattleScreen.xml"] =
            "vanilla's own box: CustomBattleScreen.OnFrameTick returns on _gauntletLayer.IsFocusedOnInput() (v1.5.7 :80)",
        ["CustomBattle/Muster/TcbMuster.xml"] =
            "TAOM's TcbLayer on vanilla's CustomBattleScreen is the focus layer (CustomBattleScreen_OnInitialize_Patch), so " +
            "only it gets key input (ScreenManager: InputType.Key goes to the first layer that passes FocusTest), and no " +
            "TAOM code reads keys from it",
        ["FactionUI/TAOMClanNaming.xml"] =
            "vanilla CharacterCreationClanNamingStageView reads only Exit and Confirm, as for vanilla's own name box there",
        ["FactionUI/TAOMEncyclopediaBar.xml"] =
            "TAOM's theme of vanilla's encyclopedia bar (CampaignPresentation.Bind); vanilla EncyclopediaData.OnTick reads key " +
            "39 and the tab keys only while !IsFocusedOnInput() (v1.5.7 :96, :108), and Exit stays live as for vanilla's box",
        ["FactionUI/TAOMReviewStage.xml"] =
            "vanilla CharacterCreationReviewStageView reads only Exit and Confirm, as for vanilla's own name box there",
        ["Party/PartyScreen.xml"] =
            "Patch192 (" + nameof(TAOM.Features.PartySearch.Hooks.GauntletPartyScreen_OnFrameTick_PartySearch_Patch) +
            ") turns the layer's keys off for the frame while IsFocusedOnInput (#1731)",
        ["SupplyLines/TaomSupplyOrderScreen.xml"] =
            "GauntletSupplyOrderScreen.OnFrameTick returns on _gauntletLayer.IsFocusedOnInput() (#587)",
    };

    /// <summary>
    /// An EditableTextWidget or a subclass by name (TAOM's FrontEndEditableTextWidget, vanilla's IntegerInputTextWidget):
    /// GauntletLayer.IsFocusedOnInput is <c>FocusedWidget is EditableTextWidget</c> (v1.5.7 :276), so a subclass counts.
    /// </summary>
    private static readonly Regex TextBox = new(@"<\w*(EditableText|InputText)Widget\b");

    [TestMethod]
    public void EveryPrefabWithATextBox_NamesWhatStopsItsScreensHotkeys()
    {
        var root = RepoPaths.RepoPath("Main", "_Module", "GUI");
        var withBox = Directory.EnumerateFiles(root, "*.xml", SearchOption.AllDirectories)
            .Where(f => TextBox.IsMatch(File.ReadAllText(f)))
            .Select(f => PrefabKey(root, f))
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Assert.IsTrue(withBox.Count > 0, "The scan found no text box under " + root);
        var unlisted = withBox.Where(k => !Guards.ContainsKey(k)).ToList();
        var gone = Guards.Keys.Where(k => !withBox.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList();

        CollectionAssert.AreEqual(new string[0], unlisted.ToArray(),
            "A prefab has a text box with no recorded hotkey guard. Read the hosting screen's OnFrameTick (or Tick): if it " +
            "polls keys, return while the layer IsFocusedOnInput, then add a row here.");
        CollectionAssert.AreEqual(new string[0], gone.ToArray(),
            "A listed prefab no longer has a text box, or moved: remove or rename its row.");
    }

    [TestMethod]
    public void PrefabKey_IsTheSlashPathUnderPrefabs()
    {
        var root = Path.Combine("C:", "r", "GUI");
        Assert.AreEqual("Party/PartyScreen.xml",
            PrefabKey(root, Path.Combine(root, "PreFabs", "Party", "PartyScreen.xml")));
    }

    private static string PrefabKey(string guiRoot, string file)
    {
        var rel = file.Substring(guiRoot.Length).TrimStart('\\', '/').Replace('\\', '/');
        var slash = rel.IndexOf('/');
        return slash < 0 ? rel : rel.Substring(slash + 1);
    }
}
