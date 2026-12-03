using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace TAOM.Tests.Migration;

/// <summary>
/// Binding-verification gate for every Harmony patch in TAOM. Enumerates all <c>[HarmonyPatch]</c>
/// types in the TAOM assemblies (core and TAOM.Client) and resolves each one's target method against the *installed*
/// Bannerlord engine — exactly the resolution Harmony performs when it applies the patch at game
/// load. A renamed / moved / re-signatured engine method makes the resolution return null, which is
/// a silent no-op (or crash) in-game but a red test here.
///
/// This is the offline-checkable portion of the migration S6 smoke-test gate
/// (docs/migration/TRACKING.md S4 row "Runtime binding verification — ⏳ S6 smoke test"). It runs
/// under `dotnet test` with no game launch because TAOM.Tests references the v1.4.5 TaleWorlds DLLs
/// and pre-loads the SandBox/CustomBattle/StoryMode module assemblies (see GameAssemblies).
/// </summary>
[TestClass]
public class HarmonyPatchBindingTests
{
    private const BindingFlags StaticParameterless =
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    // Patches whose target lives in another mod (BannerlordCoop), so it is absent from this test host.
    private static readonly HashSet<Type> ThirdPartyTargetPatches = new HashSet<Type>
    {
        typeof(TAOM.Features.CoopInterop.Hooks.CoopRecruitAttributionPatch),
        typeof(TAOM.Features.CoopInterop.Hooks.CoopUpgradeChargePatch),
        typeof(TAOM.Features.SiegeClock.Hooks.CoopSiegeAssaultReadiness_Evaluate_Patch),
    };

    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void EveryHarmonyPatch_ResolvesTargetMethod_AgainstInstalledEngine()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));

        var patchTypes = DiscoverPatchTypes(out var typesFailedToLoad);

        // The game loaded, so a short discovery is a TAOM type-load failure: fail, never skip.
        if (patchTypes.Count < 30)
            Assert.Fail(
                $"Only {patchTypes.Count} [HarmonyPatch] types discovered (taleworlds-api-snapshot/patch-targets.md has the current count). " +
                $"{typesFailedToLoad} type(s) failed to load. This indicates an assembly-load problem, " +
                "not a genuine pass — investigate before trusting this gate.");

        // The floor above catches a collapse; this catches a handful of lost patch types that would pass it.
        Assert.AreEqual(0, typesFailedToLoad,
            "Patch types that failed to load are patches this gate never resolved: an assembly-load problem, not a pass.");

        var failures = new List<string>();
        // A client process fills the slot in ClientSubModule's constructor, long before patches apply; the
        // MapView profiler patch finds the TAOM.Client views through it (ADR-013, B4b), so fill it for this run.
        var previousClient = TAOM.Composition.ClientComposition.Current;
        TAOM.Composition.ClientComposition.Current = new TAOM.Client.TaomClientComposition();
        try
        {
            foreach (var t in patchTypes)
            {
                try
                {
                    var (ok, detail, _) = ResolveTarget(t);
                    if (!ok) failures.Add($"  {t.FullName}\n      → {detail}");
                }
                catch (Exception ex)
                {
                    var inner = (ex as TargetInvocationException)?.InnerException ?? ex;
                    failures.Add($"  {t.FullName}\n      → threw during resolution: {inner.GetType().Name}: {inner.Message}");
                }
            }
        }
        finally
        {
            TAOM.Composition.ClientComposition.Current = previousClient;
        }

        if (failures.Count > 0)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{failures.Count} of {patchTypes.Count} Harmony patches did not bind against the installed v1.4.5 engine.");
            sb.AppendLine("Each is a patch that would silently fail (or crash) at game load:");
            sb.AppendLine();
            foreach (var f in failures) sb.AppendLine(f);
            Assert.Fail(sb.ToString());
        }
    }

    // --- discovery ---

    // Shared with Patch37TargetShapeTests so the suite derives a patch target one way only.
    internal static List<Type> DiscoverPatchTypes(out int typesFailedToLoad)
    {
        var all = new List<Type>();
        typesFailedToLoad = 0;
        foreach (var assembly in TAOM.Tests.Infrastructure.TaomAssemblies.All)
        {
            try { all.AddRange(assembly.GetTypes()); }
            catch (ReflectionTypeLoadException ex)
            {
                typesFailedToLoad += ex.Types.Count(t => t == null);
                all.AddRange(ex.Types.Where(t => t != null));
            }
        }

        return all
            .Where(t => t != null && !t.Name.Contains('<')) // skip compiler-generated
            .Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), inherit: false).Any()
                        || HasStaticTargetMember(t, "TargetMethod")
                        || HasStaticTargetMember(t, "TargetMethods"))
            .OrderBy(t => t.FullName)
            .ToList();
    }

    private static bool HasStaticTargetMember(Type t, string name) =>
        t.GetMethod(name, StaticParameterless, binder: null, types: Type.EmptyTypes, modifiers: null) != null;

    // --- resolution (mirrors Harmony's own target discovery) ---

    private static readonly MethodBase[] NoTargets = new MethodBase[0];

    internal static (bool ok, string detail, MethodBase[] targets) ResolveTarget(Type patchType)
    {
        // 0. Only a patch on a third-party type (absent here) may opt out through Prepare(): Harmony skips
        //    it the same way. Every other patch falls through to the resolution checks below, so a
        //    Prepare() that returns false cannot hide a broken TaleWorlds binding.
        if (ThirdPartyTargetPatches.Contains(patchType))
        {
            var prepare = patchType.GetMethod("Prepare", StaticParameterless, null, Type.EmptyTypes, null);
            if (prepare != null && prepare.ReturnType == typeof(bool) && prepare.Invoke(null, null) is false)
                return (true, "third-party target absent: Prepare() skips the patch", NoTargets);
        }

        // 1. TargetMethods() — multi-target patches.
        var tms = patchType.GetMethod("TargetMethods", StaticParameterless, null, Type.EmptyTypes, null);
        if (tms != null)
        {
            if (!(tms.Invoke(null, null) is IEnumerable seq))
                return (false, "TargetMethods() returned null", NoTargets);
            var items = seq.Cast<object>().ToList();
            if (items.Count == 0) return (false, "TargetMethods() returned an empty sequence", NoTargets);
            if (items.Any(x => x == null)) return (false, "TargetMethods() contained a null entry (unresolved target)", NoTargets);
            var bodiless = items.OfType<MethodBase>().Where(m => !HasBody(m)).ToList();
            if (bodiless.Count > 0) return (false, "TargetMethods() named a target with no body (abstract or extern): " + string.Join(", ", bodiless.Select(Describe)), NoTargets);
            return (true, $"TargetMethods() → {items.Count} target(s)", items.OfType<MethodBase>().ToArray());
        }

        // 2. TargetMethod() — single explicit target (private methods, types resolved by name, etc.)
        var tm = patchType.GetMethod("TargetMethod", StaticParameterless, null, Type.EmptyTypes, null);
        if (tm != null)
        {
            if (!(tm.Invoke(null, null) is MethodBase mb))
                return (false, "TargetMethod() returned null — target not found in the installed engine", NoTargets);
            if (!HasBody(mb)) return (false, $"TargetMethod() → {Describe(mb)} has no body (abstract or extern); Harmony cannot patch it", NoTargets);
            return (true, $"TargetMethod() → {Describe(mb)}", new[] { mb });
        }

        // 3. Attribute-based. Harmony merges the class attributes with those of each patch method, so a class whose
        //    methods name their own targets has several.
        var own = patchType.GetMethods(StaticMembers).Where(HasOwnTarget).ToList();
        if (own.Count == 0)
            return ResolveSpec(MergeSpec(patchType));
        var results = own.Select(m => ResolveSpec(MergeSpec(patchType, m))).ToList();
        var wrong = results.FirstOrDefault(r => !r.ok);
        return wrong.detail != null ? wrong : (true, string.Join("; ", results.Select(r => r.detail)), results.SelectMany(r => r.targets).ToArray());
    }

    private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    internal static bool HasOwnTarget(MethodInfo method) =>
        method.GetCustomAttributes(typeof(HarmonyPatch), inherit: false).Cast<HarmonyAttribute>().Any(a => a.info?.methodName != null || a.info?.declaringType != null);

    internal static (bool ok, string detail, MethodBase[] targets) ResolveSpec((Type declaringType, string methodName, MethodType? methodType, Type[] argTypes) spec)
    {
        var (declaringType, methodName, methodType, argTypes) = spec;
        if (declaringType == null)
            return (false, "indeterminate — no declaringType in any [HarmonyPatch] and no TargetMethod()", NoTargets);

        var mt = methodType ?? MethodType.Normal;
        MethodBase resolved;
        switch (mt)
        {
            case MethodType.Normal:
                if (methodName == null)
                    return (false, $"indeterminate — declaringType {declaringType.FullName} set but no methodName/methodType", NoTargets);
                resolved = AccessTools.Method(declaringType, methodName, argTypes);
                break;
            case MethodType.Getter:
                resolved = AccessTools.PropertyGetter(declaringType, methodName);
                break;
            case MethodType.Setter:
                resolved = AccessTools.PropertySetter(declaringType, methodName);
                break;
            case MethodType.Constructor:
                resolved = AccessTools.Constructor(declaringType, argTypes);
                break;
            case MethodType.StaticConstructor:
                resolved = AccessTools.Constructor(declaringType, argTypes, searchForStatic: true);
                break;
            default:
                return (true, $"skipped — MethodType.{mt} not statically verified", NoTargets);
        }

        if (resolved == null)
            return (false, $"{declaringType.FullName}.{methodName} ({mt}) did not resolve against the installed engine", NoTargets);
        if (!HasBody(resolved))
            return (false, $"{mt} → {Describe(resolved)} resolved but has no body (abstract or extern); Harmony cannot patch it. "
                          + "v1.5.0 made ClanPartyItemVM.UpdateProperties abstract this way: the override that does the work is on a subclass.", NoTargets);
        return (true, $"{mt} → {Describe(resolved)}", new[] { resolved });
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void AnAbstractEngineMethod_ResolvesButHasNoBody_SoTheGateRefusesIt()
    {
        // The v1.5.0 shape that motivated HasBody: the base row type's UpdateProperties resolves by name
        // and is abstract; a patch on it applies nothing and aborts its category.
        var abstractTarget = AccessTools.Method(
            typeof(TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.ClanPartyItemVM), "UpdateProperties");
        Assert.IsNotNull(abstractTarget, "ClanPartyItemVM.UpdateProperties no longer resolves; retarget this pin.");
        Assert.IsFalse(HasBody(abstractTarget), "ClanPartyItemVM.UpdateProperties grew a body; the TroopWeight patch could target it again.");
    }

    // Resolving is not patching: an abstract target resolves by name and then has nothing for Harmony
    // to rewrite. Harmony throws at apply time, which aborts the whole category.
    private static bool HasBody(MethodBase mb) => !mb.IsAbstract && mb.GetMethodBody() != null;

    internal static (Type declaringType, string methodName, MethodType? methodType, Type[] argTypes) MergeSpec(Type patchType, MethodInfo only = null)
    {
        var infos = new List<HarmonyMethod>();

        foreach (HarmonyAttribute a in patchType
                     .GetCustomAttributes(typeof(HarmonyPatch), inherit: false).Cast<HarmonyAttribute>())
            infos.Add(a.info);

        foreach (var m in patchType.GetMethods(BindingFlags.Static | BindingFlags.Instance |
                                               BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            if (only == null || m == only)
                foreach (HarmonyAttribute a in m.GetCustomAttributes(typeof(HarmonyPatch), inherit: false).Cast<HarmonyAttribute>())
                    infos.Add(a.info);

        Type declaringType = null;
        string methodName = null;
        MethodType? methodType = null;
        Type[] argTypes = null;

        foreach (var hm in infos)
        {
            if (hm == null) continue;
            if (hm.declaringType != null) declaringType = hm.declaringType;
            if (hm.methodName != null) methodName = hm.methodName;
            if (hm.methodType != null) methodType = hm.methodType;
            if (hm.argumentTypes != null) argTypes = hm.argumentTypes;
        }

        return (declaringType, methodName, methodType, argTypes);
    }

    private static string Describe(MethodBase mb) =>
        $"{mb.DeclaringType?.FullName}.{mb.Name}({string.Join(", ", mb.GetParameters().Select(p => p.ParameterType.Name))})";
}
