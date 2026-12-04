using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>Main-menu option installation, idempotency, visibility gating and setup prompt trigger.</summary>
[TestClass]
public class BoardMenuEntryTests
{
    private const string ValidCatalogJson = @"{
        ""maps"": [ { ""scene"": ""field"", ""name"": ""{=FIELD}Field"" } ],
        ""kingdoms"": [ { ""culture"": ""gondor"", ""name"": ""{=GON}Gondor"" } ]
    }";

    private string _tempRoot = null!;

    [TestInitialize]
    public void SetUp()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "taom_board_menu_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [TestMethod]
    public void Install_WhenNotPresent_AddsOptionWithExpectedKeysAndOrder()
    {
        var menu = new FakeBoardMenu();

        Entry(menu, ValidCatalogJson, isDedicated: false).Install();

        Assert.AreEqual(1, menu.Options.Count);
        var option = menu.Options[BoardMenuEntry.OptionId];
        Assert.AreEqual("{=TAOM_BIS_MenuOption}The Board Is Set", option.Label);
        StringAssert.StartsWith(option.Hint, "{=TAOM_BIS_MenuHint}");
        Assert.AreEqual(102, option.Order);
    }

    [TestMethod]
    public void Install_CalledTwice_AddsOptionOnlyOnce()
    {
        var menu = new FakeBoardMenu();
        var entry = Entry(menu, ValidCatalogJson, isDedicated: false);

        entry.Install();
        entry.Install();

        Assert.AreEqual(1, menu.AddCalls);
    }

    [TestMethod]
    public void Install_WhenOptionAlreadyExists_LeavesExistingOptionAlone()
    {
        var menu = new FakeBoardMenu();
        menu.AddOption(BoardMenuEntry.OptionId, "existing", "hint", 1, () => false, () => { });

        Entry(menu, ValidCatalogJson, isDedicated: false).Install();

        Assert.AreEqual(1, menu.AddCalls);
        Assert.AreEqual("existing", menu.Options[BoardMenuEntry.OptionId].Label);
    }

    [TestMethod]
    public void IsHidden_NotDedicatedAndCatalogHasContent_ReturnsFalse()
    {
        var menu = new FakeBoardMenu();
        Entry(menu, ValidCatalogJson, isDedicated: false).Install();

        Assert.IsFalse(menu.Options[BoardMenuEntry.OptionId].IsHidden());
    }

    [TestMethod]
    public void IsHidden_DedicatedServer_ReturnsTrue()
    {
        var menu = new FakeBoardMenu();
        Entry(menu, ValidCatalogJson, isDedicated: true).Install();

        Assert.IsTrue(menu.Options[BoardMenuEntry.OptionId].IsHidden());
    }

    [TestMethod]
    public void IsHidden_CatalogMissingMapsOrKingdoms_ReturnsTrue()
    {
        var noMaps = new FakeBoardMenu();
        Entry(noMaps, @"{ ""maps"": [], ""kingdoms"": [ { ""culture"": ""gondor"" } ] }", isDedicated: false).Install();
        var noKingdoms = new FakeBoardMenu();
        Entry(noKingdoms, @"{ ""maps"": [ { ""scene"": ""field"" } ], ""kingdoms"": [] }", isDedicated: false).Install();
        var missingFile = new FakeBoardMenu();
        Entry(missingFile, null, isDedicated: false).Install();

        Assert.IsTrue(noMaps.Options[BoardMenuEntry.OptionId].IsHidden());
        Assert.IsTrue(noKingdoms.Options[BoardMenuEntry.OptionId].IsHidden());
        Assert.IsTrue(missingFile.Options[BoardMenuEntry.OptionId].IsHidden());
    }

    [TestMethod]
    public void OnChosen_OptionSelected_BeginsSetupPromptFlow()
    {
        var menu = new FakeBoardMenu();
        Entry(menu, ValidCatalogJson, isDedicated: false).Install();

        menu.Options[BoardMenuEntry.OptionId].OnChosen();

        Assert.AreEqual(1, menu.Prompts.Count);
        Assert.AreEqual("{=TAOM_BIS_Ask_Own_Title}Choose Your Kingdom", menu.Prompts[0].Title);
        Assert.AreEqual(1, menu.Prompts[0].Choices.Count);
        Assert.AreEqual("gondor", menu.Prompts[0].Choices[0].Id);
    }

    private BoardMenuEntry Entry(FakeBoardMenu menu, string? catalogJson, bool isDedicated)
    {
        var dir = Path.Combine(_tempRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        if (catalogJson != null)
        {
            var dataDir = Path.Combine(dir, "board_is_set");
            Directory.CreateDirectory(dataDir);
            File.WriteAllText(Path.Combine(dataDir, "board.json"), catalogJson);
        }

        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(dir);
        var logger = Substitute.For<IModLogger>();
        var catalog = new BoardCatalog(paths, logger);
        var prompt = new BoardSetupPrompt(catalog, menu, Substitute.For<IBoardGameManagerFactory>(), logger);
        var dedicated = Substitute.For<TAOM.Features.CoopInterop.IDedicatedServerProvider>();
        dedicated.IsDedicatedServer.Returns(isDedicated);
        return new BoardMenuEntry(menu, catalog, prompt, dedicated);
    }

    private sealed class FakeBoardMenu : IBoardMenuAdapter
    {
        public int AddCalls { get; private set; }

        public Dictionary<string, (string Label, string Hint, int Order, Func<bool> IsHidden, Action OnChosen)> Options { get; } = new();

        public List<(string Title, string Description, IReadOnlyList<BoardChoice> Choices, Action<string> OnPicked)> Prompts { get; } = new();

        public bool HasOption(string id) => Options.ContainsKey(id);

        public void AddOption(string id, string label, string hint, int orderIndex, Func<bool> isHidden, Action onChosen)
        {
            AddCalls++;
            Options[id] = (label, hint, orderIndex, isHidden, onChosen);
        }

        public void Choose(string title, string description, IReadOnlyList<BoardChoice> choices, Action<string> onPicked) =>
            Prompts.Add((title, description, choices, onPicked));

        public void Notify(string message)
        {
        }

        public void EndGame()
        {
        }
    }
}
