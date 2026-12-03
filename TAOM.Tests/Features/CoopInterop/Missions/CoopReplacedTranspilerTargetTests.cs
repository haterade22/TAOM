using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.CoopInterop.Missions;

/// <summary>
/// Harmony skips the whole method body, transpiled or not, when a prefix returns false. So a TAOM transpiler on an
/// engine method that BannerlordCoop replaces with such a prefix does nothing in co-op, with no error. This compares
/// both lists from the installed DLLs; each shared method needs a line below that says what TAOM does in co-op.
/// </summary>
[TestClass]
[TestCategory("LiveInstall")]
public class CoopReplacedTranspilerTargetTests
{
    private const BindingFlags Declared =
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<string, string> Reviewed = new()
    {
        ["TaleWorlds.CampaignSystem.Siege.BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical"] =
            "Patch184_CoopSiegeClock swaps the same read in Coop's AiSiegeAssaultReadiness",
    };

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void EveryTaomTranspilerTargetThatCoopReplaces_HasAReviewedAnswer()
    {
        using var coop = InstalledCoop.Load(out var skipReason);
        if (coop == null)
            Assert.Inconclusive(skipReason);

        var ours = TaomTranspilerTargets();
        var theirs = new HashSet<string>(coop!.Assemblies.SelectMany(TypesOf).SelectMany(Replaced));
        Assert.IsTrue(ours.Count > 10, $"only {ours.Count} TAOM transpiler targets found");
        Assert.IsTrue(theirs.Count > 50, $"only {theirs.Count} methods with a Coop bool prefix found");

        var shared = ours.Where(theirs.Contains).OrderBy(t => t).ToList();

        CollectionAssert.AreEqual(Reviewed.Keys.OrderBy(t => t).ToList(), shared,
            "Shared targets: " + string.Join(", ", shared) + ". Read Coop's prefix, then add or remove the line above.");
    }

    private static HashSet<string> TaomTranspilerTargets()
    {
        var targets = new HashSet<string>();
        foreach (var type in HarmonyPatchBindingTests.DiscoverPatchTypes(out _))
        {
            if (!type.GetMethods(Declared).Any(m => m.Name == "Transpiler" || m.GetCustomAttributes(typeof(HarmonyTranspiler), false).Any()))
                continue;
            if (type.GetMethod("TargetMethod", Declared)?.Invoke(null, null) is MethodBase target)
                targets.Add(Key(target.DeclaringType!, target.Name));
            else if (type.GetMethod("TargetMethods", Declared)?.Invoke(null, null) is IEnumerable<MethodBase> many)
                targets.UnionWith(many.Select(m => Key(m.DeclaringType!, m.Name)));
            else
            {
                var (declaringType, name, kind, _) = HarmonyPatchBindingTests.MergeSpec(type);
                if (declaringType != null)
                    targets.Add(Key(declaringType, NameOf(name, kind ?? MethodType.Normal)));
            }
        }
        return targets;
    }

    private static IEnumerable<Type> TypesOf(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null); }
    }

    private static IEnumerable<string> Replaced(Type patchType)
    {
        var onType = Specs(patchType);
        foreach (var method in patchType.GetMethods(Declared).Where(m => m.Name == "Prefix" || Has(m, "HarmonyPrefix")))
        {
            if (method.ReturnType != typeof(bool))
                continue;
            var specs = onType.Concat(Specs(method)).ToList();
            var declaringType = specs.Select(s => s.Type).LastOrDefault(t => t != null);
            var name = specs.Select(s => s.Name).LastOrDefault(n => n != null);
            if (declaringType != null)
                yield return Key(declaringType, NameOf(name, (MethodType)(specs.Select(s => s.Kind).LastOrDefault(k => k != null) ?? 0)));
        }
    }

    private static List<(Type? Type, string? Name, int? Kind)> Specs(MemberInfo member)
    {
        var specs = new List<(Type?, string?, int?)>();
        foreach (var data in member.GetCustomAttributesData().Where(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch"))
        {
            var args = data.ConstructorArguments;
            specs.Add((args.Select(a => a.Value).OfType<Type>().FirstOrDefault(),
                args.Select(a => a.Value).OfType<string>().FirstOrDefault(),
                args.Where(a => a.ArgumentType.FullName == "HarmonyLib.MethodType").Select(a => (int?)a.Value).FirstOrDefault()));
        }
        return specs;
    }

    private static bool Has(MemberInfo member, string attribute) =>
        member.GetCustomAttributesData().Any(a => a.AttributeType.FullName == "HarmonyLib." + attribute);

    private static string NameOf(string? name, MethodType kind) => kind switch
    {
        MethodType.Getter => "get_" + name,
        MethodType.Setter => "set_" + name,
        MethodType.Constructor => ".ctor",
        MethodType.StaticConstructor => ".cctor",
        _ => name ?? "",
    };

    private static string Key(Type type, string name) => type.FullName + "." + name;
}
