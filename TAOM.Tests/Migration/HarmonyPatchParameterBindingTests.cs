using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.Migration;

/// <summary>
/// Harmony binds the parameters of a prefix, postfix or finalizer by name. A name or a type that the target does not have
/// makes the whole category fail while it is applied, and TAOM logs that and goes on, so the feature is silently off.
/// <see cref="HarmonyPatchBindingTests"/> proves the target, <see cref="HarmonyFieldInjectionNamingTests"/> the fields.
/// </summary>
[TestClass]
public class HarmonyPatchParameterBindingTests
{
    private static readonly string[] BoundKinds = { "Prefix", "Postfix", "Finalizer" };
    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static string? KindOf(MethodInfo method) =>
        BoundKinds.FirstOrDefault(k => method.Name == k
            || method.GetCustomAttributes(inherit: false).Any(a => a.GetType().Name == "Harmony" + k));

    private static Type Plain(Type type) => type.IsByRef ? type.GetElementType()! : type;

    /// <summary>Why Harmony cannot bind this parameter on this target, or null.</summary>
    internal static string? Problem(MethodInfo patch, string kind, ParameterInfo parameter, MethodBase target)
    {
        var name = parameter.Name ?? "";
        var type = Plain(parameter.ParameterType);
        if (name == "__instance")
            return target.IsStatic ? "the target is static" : type.IsAssignableFrom(target.DeclaringType) ? null : $"the instance is {target.DeclaringType}";
        if (name == "__result")
        {
            var result = (target as MethodInfo)?.ReturnType ?? typeof(void);
            return result == typeof(void) ? "the target returns nothing" : type.IsAssignableFrom(Plain(result)) ? null : $"the result is {result}";
        }
        if (name == "__state" || name == "__originalMethod" || name == "__args" || name == "__runOriginal" || name == "__exception" || name == "__resultRef")
            return null;
        if (name.StartsWith("___", StringComparison.Ordinal) || typeof(Delegate).IsAssignableFrom(type) && type.GetCustomAttributes(false).OfType<HarmonyDelegate>().Any())
            return null;
        // A postfix that returns a value gets the result so far in its first parameter, under any name.
        if (kind == "Postfix" && patch.ReturnType != typeof(void) && parameter.Position == 0)
            return null;

        var renamed = parameter.GetCustomAttributes(false).OfType<HarmonyArgument>().Select(a => a.OriginalName).FirstOrDefault(n => n != null);
        var arguments = target.GetParameters();
        var argument = name.StartsWith("__", StringComparison.Ordinal) && int.TryParse(name.Substring(2), out var index)
            ? arguments.ElementAtOrDefault(index)
            : arguments.FirstOrDefault(a => a.Name == (renamed ?? name));
        if (argument == null)
            return "the target has only (" + string.Join(", ", arguments.Select(a => a.Name)) + ")";
        var actual = Plain(argument.ParameterType);
        return type.IsAssignableFrom(actual) || actual.IsEnum && type == Enum.GetUnderlyingType(actual) ? null : $"the target's parameter is {actual}";
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void EveryPatchMethodParameter_BindsOnItsTargets()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        var failures = new List<string>();
        var bound = 0;
        var previousClient = TAOM.Composition.ClientComposition.Current;
        TAOM.Composition.ClientComposition.Current = new TAOM.Client.TaomClientComposition();
        try
        {
            foreach (var type in HarmonyPatchBindingTests.DiscoverPatchTypes(out _))
            {
                var ofClass = HarmonyPatchBindingTests.ResolveTarget(type).targets;
                foreach (var method in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var kind = KindOf(method);
                    if (kind == null) continue;
                    var targets = HarmonyPatchBindingTests.HasOwnTarget(method)
                        ? HarmonyPatchBindingTests.ResolveSpec(HarmonyPatchBindingTests.MergeSpec(type, method)).targets
                        : ofClass;
                    foreach (var parameter in method.GetParameters())
                        foreach (var target in targets)
                        {
                            bound++;
                            var problem = Problem(method, kind, parameter, target);
                            if (problem != null)
                                failures.Add($"{type.Name}.{method.Name}: '{parameter.Name}' on {target.DeclaringType?.Name}.{target.Name}: {problem}");
                        }
                }
            }
        }
        finally
        {
            TAOM.Composition.ClientComposition.Current = previousClient;
        }

        Assert.IsTrue(bound > 500, $"only {bound} parameters checked: the scan is broken");
        Assert.AreEqual(0, failures.Count, "Harmony cannot bind these, so their category fails and the feature is off:\n" + string.Join("\n", failures));
    }

    private class Subject
    {
        public int Wave(string name, int count) => count;
        public static void Still() { }
    }

    private static void Prefix(Subject __instance, string name, ref int count, int __1, object __0, int __result) { }
    private static void Wrong(string nam, string count, int __2) { }
    private static void OnStatic(Subject __instance, int __result) { }

    [TestMethod]
    public void Problem_NamesWhatHarmonyCannotBind()
    {
        string?[] Of(string method, string target) => typeof(HarmonyPatchParameterBindingTests)
            .GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.GetParameters()
            .Select(p => Problem((MethodInfo)p.Member, "Prefix", p, typeof(Subject).GetMethod(target)!)).ToArray();

        CollectionAssert.AreEqual(new string?[6], Of(nameof(Prefix), nameof(Subject.Wave)));
        Assert.IsTrue(Of(nameof(Wrong), nameof(Subject.Wave)).All(p => p != null));
        Assert.IsTrue(Of(nameof(OnStatic), nameof(Subject.Still)).All(p => p != null));
    }
}
