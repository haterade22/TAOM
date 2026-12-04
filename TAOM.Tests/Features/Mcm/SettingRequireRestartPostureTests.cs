using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.BattleLoadDiagnostics;
using TAOM.Features.BlowDiagnostics;
using TAOM.Features.CrashReport;

namespace TAOM.Tests.Features.Mcm;

/// <summary>
/// MCM's <c>BaseSettingPropertyAttribute</c> constructor defaults <c>requireRestart</c> to TRUE. With
/// it true, pressing Done on a changed setting raises "Game Needs to Restart"; Yes saves and quits,
/// and Cancel is an EMPTY delegate followed by <c>return</c> (decompiled
/// <c>ModOptionsVM.ExecuteDone</c>, MBOptionScreen v1.4.5), so the change is never written to
/// <c>TAOM.json</c>. It still applies for the rest of the session because the undo stack writes
/// through to the live instance as the slider moves, which is exactly what makes it look like it
/// took, until the next launch reverts it. Player-reported for Troop Weight 2026-09-06 and for
/// Bandit Scaling 2026-09-11 (#559).
///
/// Every TAOM setting outside the allowlist is read live through its settings instance, so the honest posture
/// is <c>RequireRestart = false</c> everywhere, and a new setting that omits the flag is a bug this
/// test catches. The allowlist holds the exceptions, each with its reason: the four settings a
/// Harmony category is gated on at apply time, <c>EnableTickProfiler</c> (Patch97), <c>EnableHitchProbe</c> (Patch98),
/// <c>EnableMapProfiler</c> (Patch101) and <c>MarshalSpacingRepair</c> (Patch141), each read once per process, <c>SkeletonBufferGuard</c> and <c>MotionMatrixFix</c>, each read once at the first main menu.
/// Note that no MCM setting can gate anything in OnSubModuleLoad:
/// <c>GlobalSettings&lt;T&gt;.Instance</c> is null
/// until MCM's own OnBeforeInitialModuleScreenSetAsRoot, which is why the two CrashReport toggles
/// left this list on 2026-09-24 and are read at capture time instead.
///
/// MCMv5.dll is a runtime-only dependency of the test project, so the attribute is read by name
/// rather than by type, the same way MCM's own <c>BasePropertyDefinitionWrapper</c> reads it.
/// </summary>
[TestClass]
public class SettingRequireRestartPostureTests
{
    private static readonly IReadOnlyDictionary<string, string> RestartAllowlist = new Dictionary<string, string>
    {
        [$"{nameof(BattleLoadDiagnosticsSettings)}.{nameof(BattleLoadDiagnosticsSettings.EnableTickProfiler)}"] = "Read at the first game init, where Patch97 installs or is skipped: turning it on needs a restart (turning it off applies from the next mission)",
        [$"{nameof(BattleLoadDiagnosticsSettings)}.{nameof(BattleLoadDiagnosticsSettings.EnableHitchProbe)}"] = "Read at the first game init, where Patch98 installs or is skipped: turning it on needs a restart (turning it off applies from the next mission while the tick profiler is off)",
        [$"{nameof(BattleLoadDiagnosticsSettings)}.{nameof(BattleLoadDiagnosticsSettings.EnableMapProfiler)}"] = "Read at the first game init, where Patch101 installs or is skipped: turning it on needs a restart (turning it off applies from the next campaign session)",
        [$"{nameof(TaomSettings)}.{nameof(TaomSettings.MarshalSpacingRepair)}"] = "Read once, when Patch141's category applies at the first mission: it decides whether the spacing transpilers go on seven engine methods, so a change needs a restart",
        [$"{nameof(CrashReportSettings)}.{nameof(CrashReportSettings.SkeletonBufferGuard)}"] = "Read once, at the first main menu, where the guard rewrites 13 bytes at each of up to two sites in engine code or does not: the write is never undone, so turning it on or off needs a restart (docs/features/skeleton-buffer-guard.md)",
        [$"{nameof(CrashReportSettings)}.{nameof(CrashReportSettings.MotionMatrixFix)}"] = "Read once, at the first main menu, where the fix rewrites two blocks (39 changed bytes in a 139-byte site) of engine code or does not: the write is never undone, so turning it on or off needs a restart (docs/features/motion-matrix-fix.md)",
        [$"{nameof(TaomSettings)}.{nameof(TaomSettings.NativeAgentCapacity)}"] = "Read once, at the first main menu, where the engine capacity patch rewrites engine code or does not: it is never undone while the game runs, so a change needs a restart (docs/features/native-agent-capacity.md)",
    };

    private static readonly Type[] SettingsClasses =
    {
        typeof(TaomSettings),
        typeof(BattleLoadDiagnosticsSettings),
        typeof(CrashReportSettings),
        typeof(BlowDiagnosticsSettings),
    };

    [TestMethod]
    public void EveryValueSetting_IsReadLive_SoRequireRestartIsFalse()
    {
        var offenders = new List<string>();
        var seen = 0;

        foreach (var type in SettingsClasses)
        foreach (var (property, attribute) in ValueSettingAttributes(type))
        {
            seen++;
            var requireRestart = ReadRequireRestart(attribute);
            if (!requireRestart) continue;
            if (RestartAllowlist.ContainsKey($"{type.Name}.{property.Name}")) continue;
            offenders.Add($"{type.Name}.{property.Name}");
        }

        Assert.IsTrue(seen > 200, $"expected to see every TAOM setting, saw {seen}; the attribute filter is wrong");
        Assert.AreEqual(0, offenders.Count,
            "These settings omit RequireRestart = false, so MCM prompts for a restart and discards the change on Cancel:\n  "
            + string.Join("\n  ", offenders));
    }

    [TestMethod]
    public void RestartAllowlist_NamesOnlyRealSettings_ThatStillRequireRestart()
    {
        // Keyed by "Class.Property": a same-named property on another class must not inherit an
        // exemption (the first cut keyed on the bare name; deep-review 2026-09-11, second pass).
        var all = SettingsClasses
            .SelectMany(type => ValueSettingAttributes(type).Select(pair => ($"{type.Name}.{pair.Item1.Name}", pair.Item2)))
            .ToDictionary(pair => pair.Item1, pair => pair.Item2);

        foreach (var entry in RestartAllowlist)
        {
            Assert.IsTrue(all.TryGetValue(entry.Key, out var attribute),
                $"allowlist names '{entry.Key}', which is no longer a setting: remove the entry ({entry.Value})");
            Assert.IsTrue(ReadRequireRestart(attribute),
                $"allowlist names '{entry.Key}', which already has RequireRestart = false: remove the entry ({entry.Value})");
        }
    }

    private static IEnumerable<(PropertyInfo, Attribute)> ValueSettingAttributes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            foreach (var attribute in property.GetCustomAttributes())
            {
                var name = attribute.GetType().Name;
                if (!name.StartsWith("SettingProperty", StringComparison.Ordinal)) continue;
                // The group attribute carries no RequireRestart; a button has no value to persist.
                if (name == "SettingPropertyGroupAttribute" || name == "SettingPropertyButtonAttribute") continue;
                yield return (property, attribute);
            }
        }
    }

    private static bool ReadRequireRestart(Attribute attribute)
    {
        var prop = attribute.GetType().GetProperty("RequireRestart", BindingFlags.Public | BindingFlags.Instance);
        Assert.IsNotNull(prop, $"{attribute.GetType().FullName} has no RequireRestart property; MCM's attribute shape changed");
        return (bool)prop.GetValue(attribute);
    }
}
