using Culture = System.Globalization.CultureInfo;
using TAOM.Adapters;

namespace TAOM.Features.AgentCapacity;

/// <summary>The agent capacity log lines and outcome details, built in one place so the tests pin their wording.</summary>
internal static class AgentCapacityLines
{
    internal const string Tag = "[AgentCapacity]";

    /// <summary>The outcome id: once per process, key "".</summary>
    internal const string OutcomeId = "taom.agentcap.apply";

    internal const string SettingOff = Tag + " off: setting is Off; engine capacity stays 2,040";

    internal const string BreakerSkipped = Tag + " off: the previous launch stopped during the engine change; skipped for this launch";

    /// <summary>The breaker inquiry's title and text, and the exit box's, as <c>{=key}default</c>; the adapter resolves them.</summary>
    internal const string BreakerTitle = "{=taom_agentcap_breaker_title}Engine Agent Limit";

    internal const string BreakerText =
        "{=taom_agentcap_breaker_text}The change to the game engine did not finish last time, so Engine Agent Limit is off for this launch. "
        + "The next launch tries again. Set it to Off in the TAOM settings to stop the tries.";

    internal const string ExitTitle = "{=taom_agentcap_exit_title}TAOM";

    internal const string ExitText =
        "{=taom_agentcap_exit_text}TAOM could not finish a change to the game engine. The game must close now. "
        + "Start it again; if this repeats, set Engine Agent Limit to Off and send the TAOM log.";

    /// <summary>A gate that is not met: <c>off: &lt;words&gt;</c>.</summary>
    internal static string Off(string words) => $"{Tag} off: {words}";

    internal static string UnknownBuild(string hashPrefix) =>
        $"{Tag} off: TaleWorlds.Native.dll {hashPrefix} has no site list; engine capacity stays 2,040";

    internal static string SitesDiffer(int differing, int sites, string where, int firstRva) =>
        string.Format(Culture.InvariantCulture, "{0} off: {1} of {2} sites differ in {3}, first at RVA {4:X}",
            Tag, differing, sites, where, firstRva);

    internal static string BusyOnAllAttempts(int attempts, NativeBarrierOutcome o) =>
        string.Format(Culture.InvariantCulture,
            "{0} off: thread {1} was inside the engine code being changed (RVA {2:X}, {3}) on all {4} attempts",
            Tag, o.BusyThreadId, o.BusyRva, o.BusyOnStack ? "stack" : "rip", attempts);

    internal static string BarrierFailed(int attempts, NativeBarrierOutcome o) =>
        string.Format(Culture.InvariantCulture,
            "{0} off: the thread barrier failed ({1}, {2} threads, pass {3}) on all {4} attempts",
            Tag, o.Result, o.ThreadsHeld, o.Passes, attempts);

    internal static string BarrierFailedOnce(NativeBarrierOutcome o) =>
        string.Format(Culture.InvariantCulture, "{0} off: the thread barrier failed ({1}, {2} threads, pass {3})",
            Tag, o.Result, o.ThreadsHeld, o.Passes);

    internal static string PreflightChanged(int firstRva) =>
        string.Format(Culture.InvariantCulture,
            "{0} off: the engine bytes changed after the preflight, first at RVA {1:X}; nothing was written", Tag, firstRva);

    internal static string RolledBack(int firstRva) =>
        string.Format(Culture.InvariantCulture,
            "{0} off: a write failed at RVA {1:X}; the engine bytes were restored and verified", Tag, firstRva);

    internal static string On(int n, int regions, int pages, NativeBarrierOutcome o, int attempt) =>
        string.Format(Culture.InvariantCulture, "{0} on: N={1}, {2} regions on {3} pages, {4} threads held for {5} ms, attempt {6}",
            Tag, n, regions, pages, o.ThreadsHeld, Milliseconds(o.ElapsedTicks), attempt);

    internal static string OnRolledForward(int n, int firstRva) =>
        string.Format(Culture.InvariantCulture,
            "{0} on: N={1} after a failed write at RVA {2:X} was completed and verified", Tag, n, firstRva);

    internal static string Poisoned(int firstRva) =>
        string.Format(Culture.InvariantCulture,
            "{0} engine code is half changed after a failed write at RVA {1:X}; the game must close", Tag, firstRva);

    internal static string PagesNotRestored(int pages) =>
        string.Format(Culture.InvariantCulture, "{0} {1} pages could not get their old protection back", Tag, pages);

    internal static string AdapterWarning(string text) => $"{Tag} {text}";

    internal static string ManagedMismatch(int managed, int n) =>
        string.Format(Culture.InvariantCulture, "{0} managed capacity reads {1}, not {2}", Tag, managed, n);

    internal static string Failed(string what) => $"{Tag} off: {what}";

    internal static string Marker(int n, string hashPrefix) =>
        string.Format(Culture.InvariantCulture, "hash={0} n={1}", hashPrefix, n);

    internal static string Milliseconds(long ticks) =>
        (ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency).ToString("0.0", Culture.InvariantCulture);

    internal static string PassDetail(int n, int regions, int pages, NativeBarrierOutcome o, int attempts, int managed) =>
        string.Format(Culture.InvariantCulture, "n={0} regions={1} pages={2} threads={3} passes={4} attempts={5} ms={6} managed={7}",
            n, regions, pages, o.ThreadsHeld, o.Passes, attempts, Milliseconds(o.ElapsedTicks), managed);

    internal static string Reason(string reason) => "reason=" + reason;
}
