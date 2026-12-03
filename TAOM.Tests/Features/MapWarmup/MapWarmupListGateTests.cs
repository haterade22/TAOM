using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client.Features.MapWarmup;
using TAOM.Core.Infrastructure;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.MapWarmup;

/// <summary>Binding gate checking that <c>Main/_Module/ModuleData/map_warmup.txt</c> resolves cleanly and triggers no unallowed static initialisers (#1714, docs/features/map-warmup.md).</summary>
[TestClass]
public class MapWarmupListGateTests
{
    private const double MinimumResolvedShare = 0.95;
    internal const string AllowFile = "map_warmup_allow.txt";
    private const int MaxInlineCalleeIlBytes = 32;
    private static readonly string ListPath = RepoPaths.RepoPath("Main", "_Module", "ModuleData", MapWarmupHost.ListFile);
    private static readonly string AllowPath = RepoPaths.RepoPath("Main", "_Module", "ModuleData", AllowFile);
    private static bool _gameLoaded;
    private static IReadOnlyList<WarmupEntry> _entries = new WarmupEntry[0];
    private static MapWarmupHost _host = null!;
    private static Dictionary<WarmupEntry, IReadOnlyList<MethodBase>> _resolved = new Dictionary<WarmupEntry, IReadOnlyList<MethodBase>>();

    [ClassInitialize]
    public static void Init(TestContext _)
    {
        _gameLoaded = GameAssemblies.EnsureLoaded();
        _entries = WarmupListParser.Parse(File.Exists(ListPath) ? File.ReadAllLines(ListPath) : new string[0]);
        if (_gameLoaded)
            LoadListedModuleAssemblies(_entries);
        _host = new MapWarmupHost(Substitute.For<IPathService>());
        if (_gameLoaded)
            _resolved = _entries.ToDictionary(e => e, e => _host.Resolve(e));
    }

    private static void LoadListedModuleAssemblies(IReadOnlyList<WarmupEntry> entries)
    {
        var loaded = new HashSet<string>(
            AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => !a.IsDynamic)
                .Select(a => a.GetName().Name ?? ""),
            StringComparer.OrdinalIgnoreCase);
        var searchDirs = new List<string> { AppDomain.CurrentDomain.BaseDirectory };
        if (!string.IsNullOrEmpty(GameAssemblies.GameDir) && !string.IsNullOrEmpty(GameAssemblies.BinFolder))
        {
            searchDirs.Add(Path.Combine(GameAssemblies.GameDir, "Modules", "BirthAndDeath", "bin", GameAssemblies.BinFolder));
            searchDirs.Add(Path.Combine(GameAssemblies.GameDir, "Modules", "TAOM.Dependencies", "bin", GameAssemblies.BinFolder));
        }
        searchDirs.Add(RepoPaths.RepoPath("Dependencies", "_Module", "bin", "Win64_Shipping_Client"));

        foreach (var dll in FindExtraModuleDlls(entries.Select(e => e.Assembly), loaded, searchDirs))
        {
            try { Assembly.LoadFrom(dll); }
            catch (Exception) { }
        }
    }

    internal static IEnumerable<string> FindExtraModuleDlls(
        IEnumerable<string> assemblyNames,
        ISet<string> loadedNames,
        IEnumerable<string> searchDirs)
    {
        var dirs = searchDirs.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d)).ToList();
        foreach (var name in assemblyNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(name)
                || string.Equals(name, "TaleWorlds.Native", StringComparison.OrdinalIgnoreCase)
                || loadedNames.Contains(name))
                continue;
            foreach (var dir in dirs)
            {
                var candidate = Path.Combine(dir, name + ".dll");
                if (File.Exists(candidate))
                {
                    yield return candidate;
                    break;
                }
            }
        }
    }

    private static void RequireGame()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("The game install did not load: " + string.Join("; ", GameAssemblies.Diagnostics));
    }

    private static string Names(IEnumerable<string> names) =>
        string.Join(Environment.NewLine + "  ", names.Take(20)) + (names.Count() > 20 ? Environment.NewLine + "  ... and " + (names.Count() - 20) + " more" : "");

    [TestMethod]
    [TestCategory("BindingVerification")]
    [TestCategory("RequiresGameIL")]
    public void List_NamesResolveAgainstTheInstalledEngineAndBuiltTaom()
    {
        RequireGame();
        AssertResolvedShare(_entries, _resolved);
    }

    internal static void AssertResolvedShare(IReadOnlyList<WarmupEntry> entries, IReadOnlyDictionary<WarmupEntry, IReadOnlyList<MethodBase>> resolved)
    {
        if (entries.Count == 0)
            return;

        var missing = entries.Where(e => resolved[e].Count == 0).Select(e => $"{e.Assembly}: {e}").ToList();
        var share = 1.0 - (double)missing.Count / entries.Count;

        Assert.IsTrue(share >= MinimumResolvedShare,
            $"{entries.Count - missing.Count} of {entries.Count} names resolve ({share:P1}, the floor is {MinimumResolvedShare:P0}), so the engine or TAOM changed under the list. "
            + "Filter it again: python tools/map_warmup_list.py refilter --out Main/_Module/ModuleData/map_warmup.txt. First missing:"
            + Environment.NewLine + "  " + Names(missing));
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    [TestCategory("RequiresGameIL")]
    public void List_NoNameIsGeneric()
    {
        RequireGame();
        AssertNoGenericNames(_entries, _resolved);
    }

    internal static void AssertNoGenericNames(IReadOnlyList<WarmupEntry> entries, IReadOnlyDictionary<WarmupEntry, IReadOnlyList<MethodBase>> resolved)
    {
        if (entries.Count == 0)
            return;

        var generic = entries.Where(e => resolved[e].Any(m => m.IsGenericMethodDefinition || m.DeclaringType?.IsGenericTypeDefinition == true))
            .Select(e => e.ToString()).ToList();

        Assert.AreEqual(0, generic.Count,
            "PrepareMethod needs type arguments for a generic method, so these names compile nothing. Filter the list again (python tools/map_warmup_list.py refilter):"
            + Environment.NewLine + "  " + Names(generic));
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    [TestCategory("RequiresGameIL")]
    public void List_NoBodyReadsAStaticFieldOfATypeWithAnInitialiser()
    {
        RequireGame();
        var allowed = File.Exists(AllowPath) ? ParseAllowList(File.ReadAllLines(AllowPath)) : new HashSet<string>(StringComparer.Ordinal);
        AssertNoInitialiserHits(_entries, _resolved, allowed);
    }

    internal static void AssertNoInitialiserHits(
        IReadOnlyList<WarmupEntry> entries,
        IReadOnlyDictionary<WarmupEntry, IReadOnlyList<MethodBase>> resolved,
        ISet<string> allowed)
    {
        if (entries.Count == 0)
            return;
        var reads = new List<string>();
        var unreadable = new List<string>();
        var scanned = 0;
        foreach (var entry in entries)
        {
            foreach (var method in resolved[entry].Where(m => !m.IsAbstract && !m.ContainsGenericParameters))
            {
                var owner = method.DeclaringType;
                if (owner != null && OwnTypeHit(owner, allowed, IsTaomAssembly(owner.Assembly)))
                    reads.Add($"{entry} has own initialiser on {TypeKey(GenericDefOrSelf(owner))}");

                if (method.GetMethodBody() == null)
                    continue;
                scanned++;
                var hit = FindBodyHit(method, allowed, unreadable, entry.ToString());
                if (hit != null)
                    reads.Add($"{entry} {hit}");
            }
        }

        Assert.IsTrue(scanned > entries.Count / 2, "Only " + scanned + " bodies were read for " + entries.Count + " names.");
        Assert.AreEqual(0, unreadable.Count, "bodies that cannot be read cannot be vouched for:" + Environment.NewLine + "  " + Names(unreadable));
        Assert.AreEqual(0, reads.Count,
            "preparing these methods can run a static initialiser before the game is ready for it (docs/reviews/lessons/harmony-il.md). Filter the list again (python tools/map_warmup_list.py refilter) or audit and allowlist safe types in " + AllowFile + ":"
            + Environment.NewLine + "  " + Names(reads));
    }

    private static bool IsStaticFieldAccess(OpCode op) => op == OpCodes.Ldsfld || op == OpCodes.Ldsflda || op == OpCodes.Stsfld;

    private static bool IsCall(OpCode op) => op == OpCodes.Call || op == OpCodes.Callvirt || op == OpCodes.Newobj;

    private static Type GenericDefOrSelf(Type type) =>
        type.IsGenericType && !type.IsGenericTypeDefinition ? type.GetGenericTypeDefinition() : type;

    private static string TypeKey(Type type) => type.FullName ?? type.Name;

    private static bool IsExemptType(Type type)
    {
        var name = TypeKey(type);
        return name.Contains("<>c") || name.Contains("<>O") || name.Contains("<PrivateImpl")
            || name.StartsWith("System.", StringComparison.Ordinal);
    }

    internal static bool IsTaomAssembly(Assembly assembly)
    {
        var name = assembly.GetName().Name ?? "";
        return string.Equals(name, "TAOM", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "TAOM.Client", StringComparison.OrdinalIgnoreCase);
    }

    internal static HashSet<string> ParseAllowList(IEnumerable<string> lines)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal);
        var lineNumber = 0;
        foreach (var raw in lines)
        {
            lineNumber++;
            var line = raw.TrimEnd('\r', '\n');
            if (line.Trim().Length == 0 || line[0] == '#')
                continue;

            var parts = line.Split(new[] { '\t' }, 2);
            if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
                throw new FormatException($"{AllowFile}:{lineNumber} must be <type><TAB><reason>: {line}");

            allowed.Add(parts[0].Trim());
        }

        return allowed;
    }

    // A compiler closure class (<>c, <>O) and <PrivateImplementationDetails> are filled by the compiler's own code; System types are the framework's.
    internal static bool HasInitialiser(FieldInfo field) => HasInitialiser(field.DeclaringType);

    internal static bool HasInitialiser(Type? type)
    {
        if (type == null)
            return false;
        var def = GenericDefOrSelf(type);
        if (def.TypeInitializer == null)
            return false;
        return !IsExemptType(def);
    }

    internal static bool OwnTypeHit(Type? owner, ISet<string> allowed, bool includeBeforeFieldInit)
    {
        if (owner == null)
            return false;
        var def = GenericDefOrSelf(owner);
        if (def.TypeInitializer == null || IsExemptType(def))
            return false;
        var isPrecise = (def.Attributes & TypeAttributes.BeforeFieldInit) == 0;
        if (!isPrecise && !includeBeforeFieldInit)
            return false;
        return !allowed.Contains(TypeKey(def));
    }

    internal static string? StaticFieldHit(object? operand, ISet<string> allowed)
    {
        if (operand is not FieldInfo field || field.DeclaringType == null)
            return "an unresolved static field";
        var def = GenericDefOrSelf(field.DeclaringType);
        if (!HasInitialiser(def) || allowed.Contains(TypeKey(def)))
            return null;
        return TypeKey(def) + "." + field.Name;
    }

    internal static string? FindBodyHit(MethodBase method, ISet<string> allowed, List<string> unreadable, string label)
    {
        List<KeyValuePair<OpCode, object>> body;
        try
        {
            body = PatchProcessor.ReadMethodBody(method).ToList();
        }
        catch (Exception ex)
        {
            unreadable.Add($"{label} - {ex.GetType().Name}: {ex.Message}");
            return null;
        }

        foreach (var ins in body)
        {
            if (!IsStaticFieldAccess(ins.Key))
                continue;
            var hit = StaticFieldHit(ins.Value, allowed);
            if (hit != null)
                return "reads " + hit;
        }

        foreach (var ins in body)
        {
            if (!IsCall(ins.Key) || ins.Value is not MethodBase callee || callee.IsAbstract)
                continue;
            var calleeOwner = callee.DeclaringType;
            if (calleeOwner == null || (calleeOwner.FullName ?? calleeOwner.Name).StartsWith("System.", StringComparison.Ordinal))
                continue;
            var calleeIl = callee.GetMethodBody()?.GetILAsByteArray();
            if (calleeIl == null || calleeIl.Length > MaxInlineCalleeIlBytes)
                continue;

            List<KeyValuePair<OpCode, object>> calleeIns;
            try
            {
                calleeIns = PatchProcessor.ReadMethodBody(callee).ToList();
            }
            catch (Exception ex)
            {
                unreadable.Add($"{label} -> {TypeKey(calleeOwner)}.{callee.Name} - {ex.GetType().Name}: {ex.Message}");
                continue;
            }

            foreach (var cins in calleeIns)
            {
                if (!IsStaticFieldAccess(cins.Key))
                    continue;
                var hit = StaticFieldHit(cins.Value, allowed);
                if (hit != null)
                    return $"calls {TypeKey(calleeOwner)}.{callee.Name} which reads {hit}";
            }
        }

        return null;
    }

    [TestMethod]
    public void HasInitialiser_TypeWithAStaticConstructor_IsTrue()
    {
        Assert.IsTrue(HasInitialiser(typeof(WithInitialiser).GetField(nameof(WithInitialiser.Value))!));
    }

    [TestMethod]
    public void HasInitialiser_TypeWithoutOne_IsFalse()
    {
        Assert.IsFalse(HasInitialiser(typeof(WithoutInitialiser).GetField(nameof(WithoutInitialiser.Value))!));
    }

    [TestMethod]
    public void HasInitialiser_FrameworkType_IsFalse()
    {
        Assert.IsFalse(HasInitialiser(typeof(string).GetField(nameof(string.Empty))!));
    }

    [TestMethod]
    public void HasInitialiser_CompilerClosureClass_IsFalse()
    {
        Func<int> closure = () => _closureSentinel;
        var closureType = closure.Method.DeclaringType!;
        var field = closureType.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault();

        Assert.IsNotNull(field, "the compiler's closure class has a static singleton field");
        Assert.IsNotNull(closureType.TypeInitializer, "and a static constructor, which is what the exemption is for");
        Assert.IsFalse(HasInitialiser(field!));
    }

    [TestMethod]
    public void ReadMethodBody_StaticFieldRead_IsSeenThroughTheScanner()
    {
        var read = typeof(MapWarmupListGateTests).GetMethod(nameof(ReadsAnInitialisedStatic), BindingFlags.Static | BindingFlags.NonPublic)!;

        var seen = PatchProcessor.ReadMethodBody(read).Where(i => IsStaticFieldAccess(i.Key)).Select(i => i.Value).OfType<FieldInfo>().Any(HasInitialiser);

        Assert.IsTrue(seen);
    }

    [TestMethod]
    public void OwnTypeHit_ExplicitStaticCtorIsHitEverywhere_BeforeFieldInitOnlyForTaom()
    {
        var empty = new HashSet<string>(StringComparer.Ordinal);

        Assert.IsTrue(OwnTypeHit(typeof(WithPreciseConstructor), empty, includeBeforeFieldInit: false));
        Assert.IsTrue(OwnTypeHit(typeof(WithPreciseConstructor), empty, includeBeforeFieldInit: true));
        Assert.IsFalse(OwnTypeHit(typeof(WithInitialiser), empty, includeBeforeFieldInit: false));
        Assert.IsTrue(OwnTypeHit(typeof(WithInitialiser), empty, includeBeforeFieldInit: true));
        Assert.IsFalse(OwnTypeHit(typeof(WithoutInitialiser), empty, includeBeforeFieldInit: true));
    }

    [TestMethod]
    public void AllowList_ExemptsOwnTypeAndStaticFieldReads()
    {
        var allowed = ParseAllowList(new[]
        {
            "# comment",
            "",
            TypeKey(typeof(WithInitialiser)) + "\tpure constant table",
            TypeKey(typeof(WithPreciseConstructor)) + "\tpure constant table",
        });

        Assert.IsFalse(OwnTypeHit(typeof(WithPreciseConstructor), allowed, includeBeforeFieldInit: false));
        Assert.IsFalse(OwnTypeHit(typeof(WithInitialiser), allowed, includeBeforeFieldInit: true));
        Assert.IsNull(StaticFieldHit(typeof(WithInitialiser).GetField(nameof(WithInitialiser.Value)), allowed));
    }

    [TestMethod]
    public void ParseAllowList_MissingReasonOrTab_Throws()
    {
        Assert.ThrowsException<FormatException>(() => ParseAllowList(new[] { "TAOM.Foo" }));
        Assert.ThrowsException<FormatException>(() => ParseAllowList(new[] { "TAOM.Foo\t   " }));
        Assert.ThrowsException<FormatException>(() => ParseAllowList(new[] { "\treason only" }));
    }

    [TestMethod]
    public void AllowList_ShippedFile_ExistsAndParsesEmpty()
    {
        Assert.IsTrue(File.Exists(AllowPath), AllowFile + " must ship beside map_warmup.txt");
        Assert.AreEqual(0, ParseAllowList(File.ReadAllLines(AllowPath)).Count);
    }

    [TestMethod]
    public void StaticFieldHit_ConstructedGeneric_ChecksGenericDefinition_AndUnresolvedIsAHit()
    {
        var empty = new HashSet<string>(StringComparer.Ordinal);
        var initRead = typeof(MapWarmupListGateTests).GetMethod(nameof(ReadsGenericInitialisedStatic), BindingFlags.Static | BindingFlags.NonPublic)!;
        var plainRead = typeof(MapWarmupListGateTests).GetMethod(nameof(ReadsGenericPlainStatic), BindingFlags.Static | BindingFlags.NonPublic)!;

        var hit = FindBodyHit(initRead, empty, new List<string>(), nameof(ReadsGenericInitialisedStatic));
        Assert.IsNotNull(hit);
        StringAssert.Contains(hit, TypeKey(typeof(GenericWithInitialiser<>)));
        Assert.IsNull(FindBodyHit(plainRead, empty, new List<string>(), nameof(ReadsGenericPlainStatic)));
        Assert.IsNotNull(StaticFieldHit(null, empty), "an unresolved static field operand must not pass silently");
    }

    [TestMethod]
    public void FindBodyHit_FollowsCalleesUpTo32BytesOneLevelDeepOnly()
    {
        var empty = new HashSet<string>(StringComparer.Ordinal);
        var small = typeof(MapWarmupListGateTests).GetMethod(nameof(SmallCalleeReadsInitialised), BindingFlags.Static | BindingFlags.NonPublic)!;
        var big = typeof(MapWarmupListGateTests).GetMethod(nameof(BigCalleeReadsInitialised), BindingFlags.Static | BindingFlags.NonPublic)!;
        Assert.IsTrue(small.GetMethodBody()!.GetILAsByteArray()!.Length <= MaxInlineCalleeIlBytes);
        Assert.IsTrue(big.GetMethodBody()!.GetILAsByteArray()!.Length > MaxInlineCalleeIlBytes);

        var callsSmall = typeof(MapWarmupListGateTests).GetMethod(nameof(CallsSmallCallee), BindingFlags.Static | BindingFlags.NonPublic)!;
        var callsBig = typeof(MapWarmupListGateTests).GetMethod(nameof(CallsBigCallee), BindingFlags.Static | BindingFlags.NonPublic)!;
        var callsTwoLevels = typeof(MapWarmupListGateTests).GetMethod(nameof(CallsTwoLevelsDeep), BindingFlags.Static | BindingFlags.NonPublic)!;

        var smallHit = FindBodyHit(callsSmall, empty, new List<string>(), nameof(CallsSmallCallee));
        Assert.IsNotNull(smallHit);
        StringAssert.Contains(smallHit, nameof(WithInitialiser));
        Assert.IsNull(FindBodyHit(callsBig, empty, new List<string>(), nameof(CallsBigCallee)));
        Assert.IsNull(FindBodyHit(callsTwoLevels, empty, new List<string>(), nameof(CallsTwoLevelsDeep)));
    }

    [TestMethod]
    public void EmptyList_OffSwitch_PassesAllThreeGateChecksCleanly()
    {
        var empty = new WarmupEntry[0];
        var resolved = new Dictionary<WarmupEntry, IReadOnlyList<MethodBase>>();
        var allowed = new HashSet<string>(StringComparer.Ordinal);

        AssertResolvedShare(empty, resolved);
        AssertNoGenericNames(empty, resolved);
        AssertNoInitialiserHits(empty, resolved, allowed);
    }

    [TestMethod]
    public void FindExtraModuleDlls_FindsListedUnloadedModulesInOrder_AndSkipsLoadedUnlistedAndNative()
    {
        var root = Path.Combine(Path.GetTempPath(), "TAOM_WarmupDllTest_" + Path.GetRandomFileName());
        try
        {
            var binDir = Path.Combine(root, "bin");
            var birthDir = Path.Combine(root, "BirthAndDeath");
            var depsDir = Path.Combine(root, "TAOM.Dependencies");
            Directory.CreateDirectory(binDir);
            Directory.CreateDirectory(birthDir);
            Directory.CreateDirectory(depsDir);
            File.WriteAllBytes(Path.Combine(binDir, "Bannerlord.UIExtenderEx.dll"), new byte[0]);
            File.WriteAllBytes(Path.Combine(depsDir, "Bannerlord.UIExtenderEx.dll"), new byte[0]);
            File.WriteAllBytes(Path.Combine(depsDir, "Bannerlord.ButterLib.dll"), new byte[0]);
            File.WriteAllBytes(Path.Combine(birthDir, "BirthAndDeath.dll"), new byte[0]);
            File.WriteAllBytes(Path.Combine(depsDir, "Unlisted.dll"), new byte[0]);
            File.WriteAllBytes(Path.Combine(binDir, "TaleWorlds.Native.dll"), new byte[0]);
            File.WriteAllBytes(Path.Combine(depsDir, "AlreadyLoaded.dll"), new byte[0]);

            var loaded = new HashSet<string>(new[] { "AlreadyLoaded" }, StringComparer.OrdinalIgnoreCase);
            var found = FindExtraModuleDlls(
                new[] { "Bannerlord.UIExtenderEx", "Bannerlord.ButterLib", "BirthAndDeath", "Bannerlord.ButterLib", "AlreadyLoaded", "TaleWorlds.Native", "Missing" },
                loaded,
                new[] { binDir, birthDir, depsDir }).ToList();

            CollectionAssert.AreEqual(
                new[]
                {
                    Path.Combine(binDir, "Bannerlord.UIExtenderEx.dll"),
                    Path.Combine(depsDir, "Bannerlord.ButterLib.dll"),
                    Path.Combine(birthDir, "BirthAndDeath.dll"),
                },
                found);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    private static readonly int _closureSentinel = 1;

    private static int ReadsAnInitialisedStatic() => WithInitialiser.Value;

    private static int ReadsGenericInitialisedStatic() => GenericWithInitialiser<int>.Value;

    private static int ReadsGenericPlainStatic() => GenericWithoutInitialiser<int>.Value;

    private static int SmallCalleeReadsInitialised() => WithInitialiser.Value;

    private static int CallsSmallCallee() => SmallCalleeReadsInitialised();

    private static int MiddleCallee() => SmallCalleeReadsInitialised();

    private static int CallsTwoLevelsDeep() => MiddleCallee();

    private static int BigCalleeReadsInitialised(int x)
    {
        var a = x + 1;
        var b = a * 3 + x;
        var c = b * 5 + a;
        var d = c * 7 + b;
        var e = d * 11 + c;
        var f = e * 13 + d;
        return f + WithInitialiser.Value;
    }

    private static int CallsBigCallee() => BigCalleeReadsInitialised(1);

    private static class WithInitialiser
    {
        public static readonly int Value = Compute();

        private static int Compute() => 7;
    }

    private static class WithPreciseConstructor
    {
        public static int Value;

        static WithPreciseConstructor() => Value = 3;
    }

    private static class WithoutInitialiser
    {
        public static int Value;
    }

    private static class GenericWithInitialiser<T>
    {
        public static readonly int Value = Compute();

        private static int Compute() => 7;
    }

    private static class GenericWithoutInitialiser<T>
    {
        public static int Value;
    }
}
