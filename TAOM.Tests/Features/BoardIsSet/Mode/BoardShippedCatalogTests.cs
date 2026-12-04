using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>
/// The shipped board.json: the launcher refuses a culture the game does not have only when a player picks it, and the balance gates play the troops of
/// <see cref="ShippedRoster"/>, not this list. So the two lists must name the same kingdoms, and every field and name must be one the game has.
/// </summary>
[TestClass]
public class BoardShippedCatalogTests
{
    private const string DefaultGameDir = @"E:\Steam\steamapps\common\Mount & Blade II Bannerlord";

    private static readonly Regex Key = new(@"^\{=([^}]+)\}", RegexOptions.CultureInvariant);

    private static (IReadOnlyList<BoardMap> Maps, IReadOnlyList<BoardChoice> Kingdoms, List<string> Warnings) Shipped()
    {
        var warnings = new List<string>();
        var (maps, kingdoms) = BoardCatalog.Parse(RepoPaths.Text(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "board_is_set", "board.json")), warnings.Add);
        return (maps, kingdoms, warnings);
    }

    [TestMethod]
    public void ShippedFile_ParsesWithNoWarning_AndOffersTheKingdomsTheBalanceGatesPlay()
    {
        var (maps, kingdoms, warnings) = Shipped();

        CollectionAssert.AreEqual(Array.Empty<string>(), warnings);
        Assert.IsTrue(maps.Count > 0);
        CollectionAssert.AreEquivalent(ShippedRoster.ByCulture.Keys.ToList(), kingdoms.Select(k => k.Id).ToList());
    }

    [TestMethod]
    public void ShippedFile_EveryNameKey_HasAnEnglishRow()
    {
        var (maps, kingdoms, _) = Shipped();
        var english = Directory.EnumerateFiles(RepoPaths.RepoPath("Main", "_Module", "ModuleData"), "*.xml", SearchOption.AllDirectories)
            .Where(f => f.IndexOf(Path.DirectorySeparatorChar + "Languages" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) < 0)
            .Select(File.ReadAllText).ToList();

        var missing = maps.Select(m => m.Name).Concat(kingdoms.Select(k => k.Label)).Select(n => Key.Match(n)).Where(m => m.Success).Select(m => m.Groups[1].Value)
            .Where(k => !english.Any(text => text.Contains("id=\"" + k + "\""))).ToList();

        CollectionAssert.AreEqual(Array.Empty<string>(), missing, "a name key with no English row shows its key");
    }

    [TestMethod]
    [TestCategory("LiveInstall")]
    public void ShippedFile_EveryField_IsASceneOfAnInstalledModule()
    {
        var env = Environment.GetEnvironmentVariable("BANNERLORD_GAME_DIR");
        var modules = Path.Combine(string.IsNullOrWhiteSpace(env) ? DefaultGameDir : env, "Modules");
        if (!Directory.Exists(Path.Combine(modules, "TAOM_Map")))
            Assert.Inconclusive("TAOM_Map not installed on this machine; the board's fields cannot be checked here.");

        var missing = Shipped().Maps.Select(m => m.Scene)
            .Where(scene => !Directory.EnumerateDirectories(modules).Any(m => File.Exists(Path.Combine(m, "SceneObj", scene, "scene.xscene")))).ToList();

        CollectionAssert.AreEqual(Array.Empty<string>(), missing, "a field with no scene in any installed module cannot open");
    }
}
