using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Dependencies.Foundation;

namespace TAOM.Dependencies;

/// <summary>
/// Pre-Native module that provides Harmony (forked) and UIExtenderEx patches.
/// Must load before Native so patches are in place before any prefabs/brushes are loaded.
/// </summary>
public class SubModule : MBSubModuleBase
{
    private const string GuardHarmonyId = "TAOM.HarmonyGuard";

    static SubModule()
    {
        InstallAssemblyResolveHandler();

        // GameNetwork.IsDedicatedServer is the engine's build constant (server DLL true, client DLL false).
        // A throw here is a CriticalError that ends the dedicated server at exit 5, and
        // TaleWorlds.Engine.GauntletUI does not resolve when this module loads (the co-op stage ships
        // it later, in the Coop module's bin). The UI work sits in a NoInlining helper
        // because the JIT fails a method that names an unresolvable type before its first line runs.
        if (GameNetwork.IsDedicatedServer)
            EarlyLog.Info("[TAOM.Dependencies] Static init: server host, skipping UI setup");
        else
            ConfigureGauntletPrefabs();
    }

    /// <summary>
    /// The engine constructs every submodule before it runs any OnSubModuleLoad, and a TAOM that does not
    /// fit this game version aborts the game in between. So the version warning runs here (GameVersionNotice).
    /// </summary>
    public SubModule()
    {
        GameVersionNotice.ShowOnceIfMismatched();
        SettingsFileNotice.ShowOnceIfUnreadable();
        Dinen.InstallIfEditor();
    }

    /// <summary>Client only. Holds every TaleWorlds.Engine.GauntletUI reference of the static constructor.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ConfigureGauntletPrefabs()
    {
        EarlyLog.Info("[TAOM.Dependencies] Static init: loading TaleWorlds.Engine.GauntletUI");
        Assembly.Load("TaleWorlds.Engine.GauntletUI");

        TaleWorlds.Engine.GauntletUI.UIConfig.DoNotUseGeneratedPrefabs = true;
        EarlyLog.Info("[TAOM.Dependencies] Static init: DoNotUseGeneratedPrefabs = true");
    }

    /// <summary>
    /// BetaDeps parity (DR3 Phase 4 — 2026-05-25): list expanded from 4 to 22 simple
    /// names so that any third-party mod's bundled Microsoft.Extensions.* / Serilog /
    /// MonoMod.* / System.* copy gets redirected to OUR loaded version. Without this,
    /// a consumer mod that ships its own Newtonsoft.Json v12 could shadow ours at JIT
    /// time and break serialisation. List mirrors BetaDeps.Foundation.AssemblyVersionShim.
    /// </summary>
    internal static readonly string[] RedirectedSimpleNames =
    {
        // BUTR stack (original 4)
        "0Harmony",
        "MCMv5",
        "Bannerlord.UIExtenderEx",
        "Bannerlord.ButterLib",
        "Bannerlord.Harmony",
        // Microsoft.Extensions family (ButterLib's DI substrate)
        "Microsoft.Extensions.Logging.Abstractions",
        "Microsoft.Extensions.DependencyInjection",
        "Microsoft.Extensions.DependencyInjection.Abstractions",
        "Microsoft.Extensions.Options",
        "Microsoft.Extensions.Primitives",
        // Logging
        "Serilog.Extensions.Logging",
        // Harmony's transitive deps (if they ship as separate DLLs alongside Lib.Harmony 2.4.2)
        "Mono.Cecil",
        "MonoMod.Core",
        "MonoMod.Utils",
        // System.* polyfills (NET 4.7.2 sometimes resolves these differently across mods)
        "System.Threading.Tasks.Extensions",
        "System.ValueTuple",
        // JSON
        "Newtonsoft.Json",

        // ---------------------------------------------------------------------------------------
        // DELIBERATELY ABSENT (2026-08-01) — do not re-add without reading this.
        //
        //   Serilog, System.Buffers, System.Memory, System.Numerics.Vectors,
        //   System.Runtime.CompilerServices.Unsafe
        //
        // RedirectBundledDependencies below matches on SIMPLE NAME ONLY and returns the first
        // already-loaded assembly with that name, discarding requested.Version entirely. That is
        // safe while TAOM's copy is the newest one in the process. BannerlordCoop breaks the
        // assumption: it ships all five at HIGHER versions than we do (measured 2026-08-01 with
        // Reflection.AssemblyName over both bin folders):
        //
        //   Serilog                                 ours 2.0.0.0  coop 4.2.0.0
        //   System.Runtime.CompilerServices.Unsafe  ours 4.0.4.1  coop 6.0.1.0
        //   System.Memory                           ours 4.0.1.1  coop 4.0.2.0
        //   System.Buffers                          ours 4.0.3.0  coop 4.0.4.0
        //   System.Numerics.Vectors                 ours 4.1.4.0  coop 4.1.5.0
        //
        // Keeping them meant handing Coop's 4.x Serilog callers our 2.0 assembly — a
        // MissingMethodException at a random later point, attributed to neither mod.
        //
        // A version comparison is NOT a valid alternative: GameInterface's AutoSyncBuilder calls
        // Assembly.Load("System.Numerics.Vectors") with a BARE PARTIAL NAME, so requested.Version
        // is null and there is nothing to compare against. Nor can this be gated on CoopPresence —
        // the handler installs from a static cctor, long before any module-list probe can run.
        //
        // These five were speculative "BetaDeps parity" additions, never added in response to an
        // observed failure; the load-bearing original four are the BUTR stack above. Dropping them
        // restores ordinary CLR resolution, which already handles them (all are strong-named, so
        // the binder matches on full identity and two versions coexist happily).
        //
        // Pinned by AssemblyRedirectListTests. Evidence: docs/research/bannerlordcoop-internals.md
        // ---------------------------------------------------------------------------------------
    };

    /// <summary>
    /// Simple names deliberately excluded from <see cref="RedirectedSimpleNames"/> because a known
    /// co-op mod ships them at a higher version and our version-blind redirect would down-shim it.
    /// Exposed for the regression test that stops them being re-added.
    /// </summary>
    internal static readonly string[] DeliberatelyNotRedirected =
    {
        "Serilog",
        "System.Buffers",
        "System.Memory",
        "System.Numerics.Vectors",
        "System.Runtime.CompilerServices.Unsafe",
    };

    private static int _assemblyResolveInstalled;

    /// <summary>
    /// Installs the AssemblyResolve handler exactly once across the AppDomain. Safe
    /// to call from anywhere; subsequent calls are no-ops. Used by both the
    /// SubModule static cctor (when TAOM.Dependencies loads in normal order) AND by
    /// the four AliasStubSubModule ctors (which fire earlier when the stub modules
    /// are constructed before our main SubModule). BetaDeps parity (DR3 Phase 4).
    /// </summary>
    public static void InstallAssemblyResolveHandler()
    {
        DiagLog.Log("Dependencies", "InstallAssemblyResolveHandler: entered");
        if (Interlocked.CompareExchange(ref _assemblyResolveInstalled, 1, 0) != 0)
        {
            DiagLog.Log("Dependencies", "InstallAssemblyResolveHandler: already installed, returning");
            return;
        }
        try
        {
            AppDomain.CurrentDomain.AssemblyResolve += RedirectBundledDependencies;
            DiagLog.Log("Dependencies", $"InstallAssemblyResolveHandler: hook registered for {RedirectedSimpleNames.Length} simple names");
            EarlyLog.Info($"[TAOM.Dependencies] AssemblyResolve installed for {RedirectedSimpleNames.Length} simple names");
        }
        catch (Exception ex)
        {
            DiagLog.LogCaught("Dependencies", "InstallAssemblyResolveHandler", ex);
            EarlyLog.Error($"[TAOM.Dependencies] InstallAssemblyResolveHandler failed: {ex.Message}");
        }
    }

    private static Assembly? RedirectBundledDependencies(object sender, ResolveEventArgs args)
    {
        var requested = new AssemblyName(args.Name);
        foreach (var simpleName in RedirectedSimpleNames)
        {
            if (!string.Equals(requested.Name, simpleName, StringComparison.Ordinal))
                continue;

            foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (string.Equals(loaded.GetName().Name, simpleName, StringComparison.Ordinal))
                {
                    EarlyLog.Info($"[TAOM.Dependencies] AssemblyResolve: redirecting '{args.Name}' to loaded '{loaded.FullName}'");
                    return loaded;
                }
            }
        }
        return null;
    }

    protected override void OnSubModuleLoad()
    {
        base.OnSubModuleLoad();
        DiagLog.Log("Dependencies", "OnSubModuleLoad: entered");
        EarlyLog.Info($"[TAOM.Dependencies] Harmony forked v{typeof(Harmony).Assembly.GetName().Version} loaded from {typeof(Harmony).Assembly.Location}");
        DiagLog.Log("Dependencies", $"OnSubModuleLoad: Harmony assembly = {typeof(Harmony).Assembly.GetName().Name} v{typeof(Harmony).Assembly.GetName().Version} from {typeof(Harmony).Assembly.Location}");

        try
        {
            DiagLog.Log("Dependencies", "OnSubModuleLoad: applying Harmony guards");
            ApplyHarmonyGuards();
            DiagLog.Log("Dependencies", "OnSubModuleLoad: Harmony guards applied OK");
            EarlyLog.Info("[TAOM.Dependencies] UnpatchAll guard applied");
        }
        catch (Exception ex)
        {
            DiagLog.LogCaught("Dependencies", "OnSubModuleLoad/ApplyHarmonyGuards", ex);
            EarlyLog.Error($"[TAOM.Dependencies] Failed to apply Harmony guards: {ex.Message}");
        }

        Dinen.StopWarningDumps();

        DiagLog.Log("Dependencies", "OnSubModuleLoad: checking for duplicate Harmony");
        CheckForDuplicateHarmony();

        if (GameNetwork.IsDedicatedServer)
        {
            DiagLog.Log("Dependencies", "OnSubModuleLoad: server host, skipping UIExtenderEx");
            EarlyLog.Info("[TAOM.Dependencies] OnSubModuleLoad: server host, skipping UI setup");
        }
        else
        {
            try
            {
                DiagLog.Log("Dependencies", "OnSubModuleLoad: forcing UIExtenderEx static cctor");
                ForceUiExtenderStaticInit();
                DiagLog.Log("Dependencies", "OnSubModuleLoad: UIExtenderEx static cctor done");
                EarlyLog.Info("[TAOM.Dependencies] UIExtenderEx static cctor executed (system patches applied)");
            }
            catch (Exception ex)
            {
                DiagLog.LogCaught("Dependencies", "OnSubModuleLoad/UIExtenderEx", ex);
                EarlyLog.Error($"[TAOM.Dependencies] UIExtenderEx initialization failed: {ex.Message}");
            }
        }

        // DR3 Phase 4 C-series: install ALL the defensive shields here. Originally
        // CollectAssemblyTypesShim + RunEarlyPhase were
        // called from AliasStubSubModule.ctor, but observed 2026-05-27 — the launcher
        // never constructs AliasStubSubModule: no stub folder holds the DLL, and since #969
        // each stub's SubModule carries the IsNoRenderModeElement skip tag, so the engine
        // skips the entry instead of failing the lookup. OnSubModuleLoad fires for TAOM.Dependencies's
        // main SubModule deterministically, so all shields install from one known-working hook.
        DiagLog.Log("Dependencies", "OnSubModuleLoad: installing defensive shields");

        // RunEarlyPhase writes session-launching.marker for crash-loop detection. Was
        // supposed to fire from stub ctors (very early), now fires at OnSubModuleLoad
        // (~642ms later — acceptable; pre-OnSubModuleLoad crashes can't be diagnosed by
        // TAOM anyway since our code isn't loaded yet).
        try { DiagLog.Log("Dependencies", "OnSubModuleLoad: → IncompatibleModDetector.RunEarlyPhase"); IncompatibleModDetector.RunEarlyPhase(); }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "IncompatibleModDetector.RunEarlyPhase", ex); }

        // Probe for co-op modules BEFORE the shields install — PatchShield's unpatch path and
        // SaveShield's swallow policy both read CoopPresence. v1.5.5 Module.Initialize fills
        // ModuleHelper (Module.cs:301) before LoadSubModules (:307), so this read already sees the
        // active modules. The refresh at OnGameInitializationFinished only picks up a flag or
        // coop-modules.txt edit made after launch.
        try { DiagLog.Log("Dependencies", "OnSubModuleLoad: → CoopPresence.Refresh"); CoopPresence.Refresh(); }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "CoopPresence.Refresh", ex); }

        try { DiagLog.Log("Dependencies", "OnSubModuleLoad: → CollectAssemblyTypesShim.Install"); CollectAssemblyTypesShim.Install(); }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "CollectAssemblyTypesShim.Install", ex); EarlyLog.Error($"[TAOM.Dependencies] CollectAssemblyTypesShim.Install failed: {ex.Message}"); }

        try { DiagLog.Log("Dependencies", "OnSubModuleLoad: → PatchShield.Install (pass 1)"); PatchShield.Install(); }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "PatchShield.Install", ex); EarlyLog.Error($"[TAOM.Dependencies] PatchShield.Install failed: {ex.Message}"); }

        try { DiagLog.Log("Dependencies", "OnSubModuleLoad: → SaveShield.Install"); SaveShield.Install(); }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "SaveShield.Install", ex); EarlyLog.Error($"[TAOM.Dependencies] SaveShield.Install failed: {ex.Message}"); }

        // Trigger VersionProbe explicitly so the version is logged. Without this,
        // VersionProbe's lazy-detect via Major/Minor getters never fires (no consumer
        // touches it today). Observed 2026-05-27 — version probe silent in diag.log.
        try
        {
            DiagLog.Log("Dependencies", "OnSubModuleLoad: → VersionProbe (triggering detection)");
            var detected = VersionProbe.IsDetected;
            DiagLog.Log("Dependencies", $"OnSubModuleLoad: VersionProbe.IsDetected={detected} (Major={VersionProbe.Major}, Minor={VersionProbe.Minor}, Revision={VersionProbe.Revision})");
        }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "VersionProbe trigger", ex); }

        // Write a session summary to diag.log on process exit so users can see the
        // shield's swallow-counts even if no crash dump is produced.
        try
        {
            AppDomain.CurrentDomain.ProcessExit += (_, __) =>
            {
                try { PatchShield.WriteSessionSummary(); } catch { }
            };
            DiagLog.Log("Dependencies", "OnSubModuleLoad: ProcessExit hook for session summary registered");
        }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "ProcessExit hook", ex); EarlyLog.Error($"[TAOM.Dependencies] ProcessExit hook failed: {ex.Message}"); }

        DiagLog.Log("Dependencies", "OnSubModuleLoad: complete");
        EarlyLog.Info("[TAOM.Dependencies] OnSubModuleLoad complete");
    }

    /// <summary>
    /// Client only. Holds the UIExtenderEx reference of OnSubModuleLoad. Codex review 2026-05-22 (P1):
    /// `_ = typeof(UIExtender)` only fetches the Type object and does NOT execute the class's static
    /// constructor, where UIConfigPatch.Patch / ViewModelPatch.Patch / etc. are applied;
    /// RunClassConstructor forces it (idempotent).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ForceUiExtenderStaticInit() =>
        RuntimeHelpers.RunClassConstructor(typeof(Bannerlord.UIExtenderEx.UIExtender).TypeHandle);

    /// <summary>
    /// Runs at the end of every game initialisation, NOT at the main menu: the engine's
    /// MBGameManager.OnGameInitializationFinished fans out to every submodule from
    /// Campaign.OnInitialize (new or loaded campaign), CustomGame (custom battle) and EditorGame (the
    /// editor), inside that game's loading screen. Marks the launch successful (deletes the
    /// crash-loop marker and snapshots last-good-modlist.txt; a process that quits from the main
    /// menu without starting a game therefore leaves the marker behind, a known gap), then runs
    /// PatchShield pass 2, which the player waits through on that loading screen. Pass 2 reruns at
    /// every game start and attaches only what was patched since the last pass (TAOM shields its own GameInit batch with a pass right after it,
    /// so a later start mostly sees first-mission categories).
    /// </summary>
    public override void OnGameInitializationFinished(Game game)
    {
        base.OnGameInitializationFinished(game);
        DiagLog.Log("Dependencies", "OnGameInitializationFinished: entered (game start: campaign, custom battle or editor)");

        try { DiagLog.Log("Dependencies", "OnGameInitializationFinished: → MarkSessionLaunchSuccessful"); IncompatibleModDetector.MarkSessionLaunchSuccessful(); }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "MarkSessionLaunchSuccessful", ex); EarlyLog.Error($"[TAOM.Dependencies] MarkSessionLaunchSuccessful failed: {ex.Message}"); }

        // Second PatchShield pass — captures patches registered by mods that hook this
        // lifecycle event (after our OnSubModuleLoad).
        // Re-probe before pass 2. The active-module list was already filled before OnSubModuleLoad
        // (Module.cs:301 before :307), so this only picks up a flag or coop-modules.txt edit made
        // after launch.
        try { DiagLog.Log("Dependencies", "OnGameInitializationFinished: → CoopPresence.Refresh"); CoopPresence.Refresh(); }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "CoopPresence.Refresh pass2", ex); }

        try { DiagLog.Log("Dependencies", "OnGameInitializationFinished: → PatchShield.Install (pass 2)"); PatchShield.Install(); }
        catch (Exception ex) { DiagLog.LogCaught("Dependencies", "PatchShield.Install pass2", ex); EarlyLog.Error($"[TAOM.Dependencies] PatchShield.Install (post-init) failed: {ex.Message}"); }

        DiagLog.Log("Dependencies", "OnGameInitializationFinished: complete");
    }

    /// <summary>
    /// Runs when each mission starts, which is the nearest the engine gives a sub-module to a mission boundary (there
    /// is no mission-end callback). Writes the repeat counts PatchShield gathered since its last report, so a session
    /// that crashes keeps the counts up to its last mission start, not only the first line of each swallow
    /// (maintainer decision D6). The clean-exit summary still states the totals. Never throws.
    /// </summary>
    public override void OnBeforeMissionBehaviorInitialize(Mission mission)
    {
        base.OnBeforeMissionBehaviorInitialize(mission);
        PatchShield.WriteRepeatCheckpoint();
    }

    /// <summary>
    /// Arms the missing-TAOM notice (<see cref="MissingTaomNotice"/>): with War Sails ticked the launcher drops TAOM
    /// but still starts this module. The engine calls this hook with no try, on every tick while no state is active,
    /// so it only sets a flag. Not on the dedicated server, which has no menu.
    /// </summary>
    protected override void OnBeforeInitialModuleScreenSetAsRoot()
    {
        base.OnBeforeInitialModuleScreenSetAsRoot();
        if (!GameNetwork.IsDedicatedServer) MissingTaomNotice.Arm();
    }

    /// <summary>Shows the armed notice in the same frame, after every module's hook ran (Native's inquiry manager exists then). Never throws.</summary>
    protected override void OnApplicationTick(float dt)
    {
        base.OnApplicationTick(dt);
        MissingTaomNotice.Tick();
    }

    private static void ApplyHarmonyGuards()
    {
        var harmony = new Harmony(GuardHarmonyId);
        var unpatchAll = AccessTools.Method(typeof(Harmony), nameof(Harmony.UnpatchAll));
        harmony.Patch(unpatchAll, prefix: new HarmonyMethod(typeof(SubModule), nameof(UnpatchAllGuard)));
    }

    private static bool UnpatchAllGuard(string harmonyID)
    {
        if (harmonyID is null)
        {
            EarlyLog.Error("[TAOM.Dependencies] Blocked UnpatchAll(null) -- would wipe all Harmony patches globally");
            return false;
        }
        return true;
    }

    private static void CheckForDuplicateHarmony()
    {
        var harmonyAssembly = typeof(Harmony).Assembly;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (asm.GetName().Name == "0Harmony" && asm != harmonyAssembly)
            {
                EarlyLog.Error($"[TAOM.Dependencies] Another 0Harmony.dll detected: {asm.FullName} at {asm.Location}. May cause patching conflicts.");
                return;
            }
        }
        EarlyLog.Info("[TAOM.Dependencies] No duplicate Harmony assemblies detected");
    }
}
