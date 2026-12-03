using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Composition;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Composition;

/// <summary>
/// A Harmony patch class takes effect only when something applies its category. A class with no category, and a
/// category that nothing applies, compile, pass every unit test and do nothing in the game. A category is applied by a
/// feature module's <see cref="TaomFeatureModule.PatchCategories"/>, by SubModule, or by an installer that gets the
/// apply step as a <c>Func&lt;string, bool&gt;</c>. The string is read from compiled code, so a constant counts.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class PatchCategoryApplicationTests
{
    private const int MinimumPatchClasses = 200;

    /// <summary>Patch classes applied one by one with <c>CreateClassProcessor(typeof(X))</c>. A stale entry fails.</summary>
    private static readonly string[] AppliedByHand = { "CampaignTimeHintPatch" };

    /// <summary>Categories no shipped code applies, with the reason. A stale entry fails.</summary>
    private static readonly Dictionary<string, string> NotAppliedOnPurpose = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Patch21_ShaderPrecompilation"] = "parked 2026-09-25, docs/features/shader-precompilation.md",
        ["Patch54_NavalTravelBoatVisual"] = "parked 2026-06-26, docs/features/naval-travel.md (#120, #296)",
        ["Patch57_NavalAtSeaLandRescueGuard"] = "parked 2026-06-26, docs/features/naval-travel.md (#120, #296)",
    };

    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static void RequireGame()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");
    }

    private static List<(Type Type, string? Category)> PatchClasses()
    {
        var found = new List<(Type, string?)>();
        foreach (var type in TaomAssemblies.All.SelectMany(AccessTools.GetTypesFromAssembly))
        {
            var attributes = HarmonyMethodExtensions.GetFromType(type);
            if (attributes.Count > 0)
                found.Add((type, HarmonyMethod.Merge(attributes).category));
        }
        return found;
    }

    private static IEnumerable<string> StringsIn(MethodBase method)
    {
        // Harmony cannot read an open generic method; none of them applies a category.
        if (method.ContainsGenericParameters || method.GetMethodBody() == null) return Enumerable.Empty<string>();
        return PatchProcessor.ReadMethodBody(method)
            .Where(i => i.Key == OpCodes.Ldstr)
            .Select(i => (string)i.Value);
    }

    private static IEnumerable<MethodBase> MethodsOf(Type type) =>
        AccessTools.GetDeclaredMethods(type).Cast<MethodBase>()
            .Concat(AccessTools.GetDeclaredConstructors(type))
            .Concat(type.GetNestedTypes(AccessTools.all).SelectMany(MethodsOf));

    /// <summary>The strings in the code that can apply a category: SubModule, and each method that is handed the apply step.</summary>
    private static HashSet<string> StringsInApplyingCode()
    {
        var handedTheApplyStep = AccessTools.GetTypesFromAssembly(typeof(IoC).Assembly)
            .SelectMany(AccessTools.GetDeclaredMethods)
            .Where(m => m.GetParameters().Any(p => p.ParameterType == typeof(Func<string, bool>) && p.Name == "tryPatchCategory"));
        return new HashSet<string>(
            MethodsOf(typeof(SubModule)).Concat(handedTheApplyStep).SelectMany(StringsIn), StringComparer.Ordinal);
    }

    private static List<string> DeclaredByModules() =>
        FeatureModules.All.Where(m => m.ParkedReason == null).SelectMany(m => m.PatchCategories.Select(d => d.Category)).ToList();

    /// <summary>The categories with a patch class and no code that applies them.</summary>
    internal static List<string> Unapplied(IEnumerable<string> categories, ICollection<string> byModules, ICollection<string> inCode) =>
        categories.Distinct().Where(c => !byModules.Contains(c) && !inCode.Contains(c)).OrderBy(c => c, StringComparer.Ordinal).ToList();

    [TestMethod]
    public void Unapplied_NamesOnlyTheCategoryNoRouteApplies()
    {
        var unapplied = Unapplied(new[] { "ByModule", "InCode", "Forgotten", "Forgotten" }, new[] { "ByModule" }, new[] { "InCode" });

        CollectionAssert.AreEqual(new[] { "Forgotten" }, unapplied);
    }

    [TestMethod]
    public void EveryPatchClass_HasACategory_UnlessItIsAppliedByHand()
    {
        RequireGame();
        var classes = PatchClasses();
        Assert.IsTrue(classes.Count >= MinimumPatchClasses, $"found only {classes.Count} patch classes: the scan is broken");

        var withoutCategory = classes.Where(c => string.IsNullOrEmpty(c.Category)).Select(c => c.Type.Name)
            .OrderBy(n => n, StringComparer.Ordinal).ToList();

        CollectionAssert.AreEqual(AppliedByHand, withoutCategory,
            "A patch class without [HarmonyPatchCategory] is never applied by the category index. Found: " + string.Join(", ", withoutCategory));
        var source = string.Join("\n", RepoPaths.CSharpFiles().Select(f => RepoPaths.StripComments(RepoPaths.Text(f))));
        foreach (var name in AppliedByHand)
            StringAssert.Matches(source, new Regex(@"CreateClassProcessor\s*\(\s*typeof\s*\(\s*" + name + @"\s*\)\s*\)\s*\.Patch\s*\("));
    }

    [TestMethod]
    public void EveryPatchCategory_IsAppliedByAModuleOrByTheApplyingCode()
    {
        RequireGame();
        var categories = PatchClasses().Where(c => !string.IsNullOrEmpty(c.Category)).Select(c => c.Category!).ToList();

        var unapplied = Unapplied(categories, DeclaredByModules(), StringsInApplyingCode());

        CollectionAssert.AreEqual(NotAppliedOnPurpose.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(), unapplied,
            "These categories have patch classes and nothing applies them, so the patches do nothing in the game: "
            + string.Join(", ", unapplied) + ". Declare the category in the feature's module (PatchCategories).");
    }

    // PatchCategoryIndex.Apply does nothing for an unknown category, so a misspelled name fails in silence.
    [TestMethod]
    public void EveryAppliedCategory_HasAPatchClass()
    {
        RequireGame();
        var categories = new HashSet<string>(
            PatchClasses().Where(c => !string.IsNullOrEmpty(c.Category)).Select(c => c.Category!), StringComparer.Ordinal);
        var subModule = RepoPaths.ReadSource("Main/SubModule.cs", stripComments: true);
        var literals = Regex.Matches(subModule, @"TryPatchCategory\(\s*""([^""]+)""\s*\)").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        Assert.IsTrue(literals.Count > 50, $"found only {literals.Count} TryPatchCategory calls: the scan is broken");

        // SubModule and the installers also hold categories in arrays and constants.
        var named = StringsInApplyingCode().Where(s => Regex.IsMatch(s, @"^Patch\d+[A-Za-z]*_\w+$"));

        var empty = DeclaredByModules().Concat(literals).Concat(named).Where(c => !categories.Contains(c)).Distinct().ToList();

        Assert.AreEqual(0, empty.Count, "Applied, but no patch class has this category: " + string.Join(", ", empty));
    }
}
