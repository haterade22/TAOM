using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TAOM.Dependencies.Foundation;

/// <summary>
/// The pure decisions behind <see cref="PatchShield"/> (which targets to skip, which owners never
/// to unpatch, when to install, and the shield-pass log line), extracted so they can be tested
/// without Harmony or a running game. PatchShield keeps the plumbing; this keeps the policy.
/// </summary>
public static class PatchShieldPolicy
{
    /// <summary>
    /// Harmony owner-id prefixes PatchShield must never unpatch.
    ///
    /// Codex review 2026-05-27 S1 (HIGH): expanded from "TAOM" only to the full infrastructure
    /// owner set. Vendored BUTR/MCM Harmony ids ("Bannerlord.ButterLib.SaveSystem",
    /// "MCM.UI.Adapter.MCMv5", …) do NOT start with "TAOM" — the prior filter would have unpatched
    /// the entire BUTR stack on the first MissingMethodException, breaking every dependent mod.
    /// Mirrors the vendored DLLs in Dependencies/_Module/bin/Win64_Shipping_Client/ plus
    /// Lib.Harmony's own runtime types.
    ///
    /// "TAOM" covers the ids that start with it: the shields, the shim and the Harmony guard
    /// ("TAOM.Dependencies.Foundation.*", "TAOM.HarmonyGuard") and the feature patches that create
    /// their own Harmony instance ("TAOM.Realms.*", "taom.factionui.campaign-time") and the crash
    /// guards that CrashGuardHarmony applies under "TAOM.CrashGuards" (Patch143). It does NOT
    /// cover TAOM's other patch categories, which run under "com.taom.mod": after a missing-API exception
    /// the rescue strips every unprotected owner's prefixes, postfixes and transpilers on that
    /// method, TAOM's included, whichever owner's patch threw (finalizers stay). Decision D13
    /// (plans/_audit/2026-10-02-perf/DECISIONS.md) is to strip only the owner that threw and
    /// then protect "com.taom.mod"; that plan is owed. Until it lands, do not add the id here
    /// alone: a protected owner whose patch cannot load is swallowed on every call for the rest of
    /// the session. PatchShieldPolicyTests pins today's state (#1155).
    /// </summary>
    public static readonly IReadOnlyList<string> CompiledProtectedOwnerPrefixes = new[]
    {
        "TAOM",
        "Bannerlord.ButterLib",
        "butterlib.",
        "Bannerlord.UIExtenderEx",
        // The id UIExtenderEx ACTUALLY registers. Verified 2026-07-31 against the vendored
        // Bannerlord.UIExtenderEx 2.13.2 source: it creates exactly two Harmony instances —
        // `bannerlord.uiextender.ex` (UIExtender.cs:28) and
        // `bannerlord.uiextender.ex.viewmodels.<module>` (ViewModelComponent.cs:50), the latter
        // being `bannerlord.uiextender.ex.viewmodels.TAOM` for us. Neither starts with
        // "Bannerlord.UIExtenderEx" — the real ids put a dot between "uiextender" and "ex" — so
        // that entry above matches nothing, and without this line PatchShield's rescue path would
        // happily unpatch TAOM's OWN UI mixins (CharacterDeveloperVM, MapInfoVM, …) after an
        // engine bump. This one prefix covers both ids.
        "bannerlord.uiextender.ex",
        "Bannerlord.MBOptionScreen",
        "Bannerlord.ModuleLoader",
        "Bannerlord.MCM",
        "bannerlord.mcm.",
        "MCM",
        "MCMv5",
        "MCM.UI.Adapter",
        "BUTR.",
        "HarmonyLib.",
        "0Harmony",
        // BannerlordCoop's four Harmony owner ids, read from its decompiled source 2026-08-01:
        // "Bannerlord.Coop" (GameInterfaceModule.HarmonyId — carries every explicit patch plus the
        // whole AutoSync transpiler engine), "Coop.UILoading" (CoopMod.cs:97), "Coop.BootFix"
        // (BootPatches.cs:58) and "CoopAutoRegistryFactory" (AutoRegistryFactory.cs:18, declared but
        // never used to patch). Listed explicitly rather than as a bare "Coop" prefix so the entry
        // stays self-documenting and cannot swallow an unrelated mod whose id merely starts "Coop".
        //
        // Belt-and-braces only: ShouldUnpatchForeignOwners already disables the strip path outright
        // whenever a co-op module is active. This matters for the window where the module-list probe
        // has not yet succeeded. Internals: docs/research/bannerlordcoop-internals.md
        "Bannerlord.Coop",
        "Coop.UILoading",
        "Coop.BootFix",
        "CoopAutoRegistryFactory",
    };

    // Issue #331 round 2 (2026-07-09, measured): NEVER shield the Gauntlet/2D UI layer.
    // Until plan 034 the shield finalizer took __originalMethod, so Harmony's generated wrapper paid
    // a MethodBase.GetMethodFromHandle on EVERY CALL, inside the try/catch any finalizer adds (about
    // 63 ns per call more than a finalizer without it, 1,145 ns with eight threads contending, and 241
    // bytes allocated, in an optimized build; 64 and 1,305 ns in a Debug build; measured on .NET
    // Framework 4.8.1 with Harmony 2.4.2, plan 034). The finalizer now
    // takes only __exception. Plan 034's benchmark, with a stand-in finalizer of that shape on a trivial
    // patched method, measured 5.4 ns per call in a Debug build (what players run) against 1.9 ns with
    // the postfix alone: about 3.5 ns more (1.3 against 0.7 ns optimized). The shipped finalizers were
    // not benchmarked themselves. This comment is where those figures are stated; other comments and docs
    // point here. This exclusion was decided under the old cost and stands. The
    // Gauntlet prefab system contains per-widget-recursion methods that
    // UIExtenderEx patches (WidgetFactory.IsCustomType prefix, WidgetTemplate.OnRelease blank-transpiler);
    // a tournament's accumulated template tree calls them ~2 MILLION times at release,
    // so the shield tax amplified a milliseconds-scale teardown into a measured 104-109s
    // frozen exit (+8,276 gen0 GCs, invariant across sessions; stack-sampled proof in
    // docs/reviews/rca-tournament-exit-hang-2026-07-06.md round 2). Shield value there
    // is nil anyway: the only patcher of that layer is BUTR's own UIExtenderEx.
    public static readonly IReadOnlyList<string> ExcludedTargetNamespacePrefixes = new[]
    {
        "TaleWorlds.GauntletUI",
        "TaleWorlds.TwoDimension",
        // Round-2 compat review (2026-07-10): TAOM's own Patch38 target
        // (SettlementNameplateWidget.DetermineTargetAlphaValue, ~3000 calls/sec on the
        // campaign map) lives here and was silently paying the shield tax every frame.
        // Same rationale as above: hot widget/view layer, shield value nil.
        "TaleWorlds.MountAndBlade.GauntletUI",
        // Plan 007 (2026-09-23, measured from diag.log): the engine's native-to-managed callback
        // shims, ManagedCallbacks.{Library,Core,Engine}CallbacksGenerated. TAOM's own
        // Native2ManagedPatcher wraps the 16 allowlisted shims (plan 006, Native2ManagedTargets) with
        // a finalizer that, on its normal path, swallows the exception
        // (CrashReportPatchHelper.HandleAndSwallow). When capture is off, on re-entry, or when the
        // crash service is unresolved or throws, it hands the exception back with its throw site
        // kept (HandBack, RethrowStackPreserver). The other 231 shims carry no TAOM finalizer, so
        // on those nothing swallows the missing-API trinity.
        // Shielding them again cost one Harmony.Patch each at the first game start (about 46 s of a
        // 69 s pass 2 on a machine paying 186 ms per Patch) and stacked an __originalMethod wrapper
        // on engine callback hot paths: the #331 hot-layer rationale. Rescue value is nil in
        // practice: the known patches on the shims are TAOM's finalizers and ButterLib BEW's blank
        // transpilers on three tick shims (a protected owner); a third-party prefix, postfix or
        // transpiler on a shim loses the rescue.
        // The prefix is the whole namespace, not only the three shims: it also holds the engine's
        // 79 managed-to-native ScriptingInterfaceOf* wrappers plus CallbackManager and
        // ScriptingInterfaceObjects (88 classes in v1.5.3), which Native2Managed does NOT wrap.
        // They are excluded on the #331 per-call rationale alone, so a third-party patch on one of
        // them gets no shield. PatchShieldPolicyTests pins the shim half against the installed DLLs.
        "ManagedCallbacks",
    };

    /// <summary>Whether a patch target's declaring namespace is on the hot-layer exclusion list (ordinal prefix match).</summary>
    public static bool IsExcludedTargetNamespace(string? targetNamespace)
    {
        if (string.IsNullOrEmpty(targetNamespace)) return false;
        foreach (var prefix in ExcludedTargetNamespacePrefixes)
        {
            if (targetNamespace!.StartsWith(prefix, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    /// <summary>
    /// Method-level hot-target exclusion list: "&lt;FullTypeName&gt;.&lt;MethodName&gt;" entries for engine
    /// members whose declaring TYPE is not hot enough to exclude by namespace (Patch92's own targets sit
    /// in the otherwise-ordinary <c>TaleWorlds.MountAndBlade</c> namespace) but whose own call frequency
    /// made the per-call cost of the <c>__originalMethod</c> parameter PatchShield's finalizer took until
    /// plan 034 unacceptable: <c>Formation.get_UnitDiameter</c>
    /// runs per unit per formation-positioning query, and the order preview, the deployment placement and
    /// the spawn frames all walk every unit through <c>GetUnitPositionWithIndexAccordingToNewOrder</c>
    /// (three overloads, one entry covers all of them) and <c>GetUnitSpawnFrameWithIndex</c>. Same rationale
    /// as the namespace list's #331 (Gauntlet UI) and Patch38 (SettlementNameplateWidget) entries, applied
    /// at method granularity instead of namespace granularity. The three Mission tick entries are the exception:
    /// they stay for what a swallow would break, or as built, not for cost (see their comment). So are the three
    /// campaign-map and menu entries, which only the default-off map profiler patches (see theirs), and the load-time
    /// stamps, which are not hot but where a shield finalizer would change behaviour an observe-only TAOM patch
    /// promises to leave alone.
    ///
    /// PatchShield skips an excluded method for every owner, so a third-party patch on one of these methods
    /// also loses the rescue. Patch92BindingTests walks Patch92's real targets through
    /// <see cref="IsExcludedTargetMethod"/>, so a new or renamed target fails there rather than being shielded.
    /// </summary>
    public static readonly IReadOnlyList<string> ExcludedTargetMethods = new[]
    {
        "TaleWorlds.MountAndBlade.Formation.get_UnitDiameter",
        "TaleWorlds.MountAndBlade.Formation.GetUnitPositionWithIndexAccordingToNewOrder",
        "TaleWorlds.MountAndBlade.Formation.GetUnitSpawnFrameWithIndex",
        // Patch93's weapon-state guards (#692): read for every agent by AI, combat and UI, often on worker
        // threads. CreatureBanditsWiringTests.HotCreatureTargets_AreOnPatchShieldsExclusionList walks the real
        // targets through IsExcludedTargetMethod.
        "TaleWorlds.MountAndBlade.Agent.GetPrimaryWieldedItemIndex",
        "TaleWorlds.MountAndBlade.Agent.GetOffhandWieldedItemIndex",
        "TaleWorlds.MountAndBlade.Agent.GetMissileRange",
        // Patch93_CreatureBanditNoRout: CommonAIComponent.OnTickParallel asks it for every AI agent, horses
        // included, every 0.5 to 0.6 s on the TWParallel workers.
        "TaleWorlds.MountAndBlade.Mission.CanAgentRout",
        // Patch141_MarshalsWord's pace postfix (build-spec 6.4): GetDesiredSpeedInFormation is asked for every soldier of a company in the
        // hold state, on the AI thread and the workers, and it also runs inside AfterSetOrder on the main thread. MarshalPatchTests
        // .ThePaceTarget_IsOnPatchShieldsHotMethodList walks the real target through IsExcludedTargetMethod.
        "TaleWorlds.MountAndBlade.HumanAIComponent.GetDesiredSpeedInFormation",
        // Mission tick targets, trimmed by maintainer decision D13 (2026-10-03; lessons/harmony-il.md). Since plan 034
        // the shield's finalizer binds no __originalMethod and is cheap (the figures are in PatchShieldPolicy's ExcludedTargetNamespacePrefixes comment),
        // so an entry kept for cost alone no longer earns the rescue it gives up: Mission.OnTick and Mission.OnPreTick
        // (plan 028) and Mission.SpawnAgent (plan 041) came off this list and PatchShield wraps them again. That rescue
        // is by exception type only, so it also swallows a mission behaviour's missing-API exception (one raised from
        // OnTick, OnPreTick or SpawnAgent), and it strips every unprotected owner's prefixes, postfixes and
        // transpilers on the method, TAOM's own among them (on SpawnAgent: Patch23's colour prefix, Patch97's spawn
        // attribution transpiler and Patch98's prefix). Three entries stay, and for any owner's patch on them the
        // missing-API swallow and the strip of the offending patch are given up:
        //  - TickAgentsAndTeamsImp carries Patch91's bracket for every player, and a swallow there would skip
        //    the body that sets tickCompleted, so the next WaitTickCompletion would spin forever.
        //  - WaitTickCompletion runs once per frame on the main thread, and a swallow there would skip the wait
        //    loop, so OnPreMissionTick would overlap the running agent tick.
        //  - TickComponents runs once per ticking scene per frame, on a thread native picks, and carries
        //    Patch97's attribution transpiler when the profiler is on; it stays as built.
        // The first two stop a swallow only at their own method: their callers (OnPreTick for the wait, OnTick for the
        // synchronous agent tick) are shielded, so the exception is swallowed one level up. A throw in OnTick after it
        // clears tickCompleted and before the agent tick sets it again, swallowed by any catcher above it, still hangs
        // the next WaitTickCompletion, and no entry here prevents that (read from the decompile, not seen in a game;
        // Patch91b recovers it, docs/features/mission-tick-guard.md). Throw positions, catchers and the remedy:
        // docs/features/mission-perf-heartbeat.md, "PatchShield".
        // MissionTickProfilerBindingTests and HitchProbeBindingTests walk the real targets and pin both halves
        // of the split; PatchShieldPolicyTests pins it without the game.
        "TaleWorlds.MountAndBlade.Mission.TickAgentsAndTeamsImp",
        "TaleWorlds.MountAndBlade.Mission.WaitTickCompletion",
        "TaleWorlds.Engine.ManagedScriptHolder.TickComponents",
        // Per-frame campaign-map targets that only the Patch101 map profiler patches (2026-10-03),
        // unconditional like the entries above: with the profiler off no TAOM patch exists on them, but another
        // mod's patch on them loses the shield all the same. MapState.OnTick, Campaign.RealTick and
        // MapScreen.OnFrameTick, which Patch43, Patch89 and Patch36 patch for every player, keep the shield by
        // the maintainer's decision D13 (option B, 2026-10-03): their once-per-frame finalizer stays inside the
        // map profiler's numbers, and a swallow there also strips Patch101's pair on that method, which the
        // profiler finds at its next window or session start (MapSessionHooks.LostHooks) and stops measuring,
        // except on MapState.OnTick, whose strip removes the boundary that runs the window check, so there the
        // lines stop until the session end looks again.
        // Given up on the two below, for any owner: the swallow of a
        // missing-API exception thrown anywhere inside them (the tick-event listeners, the periodic and hourly
        // events of every mod's campaign behaviours); it unwinds to MapState.OnTick instead
        // (docs/features/map-perf-profiler.md, "PatchShield").
        // MapFrameProfilerBindingTests.ProfilerOnlyTargets_AreOnPatchShieldsExclusionList and
        // SharedMapTargets_StayUnderPatchShield walk the real targets.
        "TaleWorlds.CampaignSystem.Campaign.Tick",
        "TaleWorlds.CampaignSystem.CampaignEvents.Tick",
        // The menu probe's per-frame target (#1019): only the profiler patches GameMenuVM.OnFrameTick, so it is excluded like
        // the two above, for parity with the profiler off, when nothing TAOM patches it. A missing-API error thrown inside it
        // is then not caught here: it leaves through GauntletMenuBaseView.OnFrameTick and MenuViewContext.OnFrameTick, which
        // have no catch, into the shielded MapScreen.OnFrameTick (docs/features/map-perf-profiler.md, "PatchShield").
        // The ContextText setter beside it is Patch64's too and stays shielded.
        "TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.GameMenuVM.OnFrameTick",
        // The load-time stamps (docs/features/load-time-stamps.md): observe-only TAOM patches that run
        // once per XML type, or once per lifecycle event, per load, so they are not hot. A shield
        // finalizer here would swallow a missing-API exception that propagates today (ending a
        // dispatch early, or returning a null merged document) and add one Harmony.Patch per target
        // to every player's first game start. LoadTimeStampsBindingTests walks the real targets.
        "TaleWorlds.ObjectSystem.MBObjectManager.LoadXML",
        "TaleWorlds.ObjectSystem.MBObjectManager.CreateMergedXmlFile",
        // The load-time stamps' campaign-handler timing: one call per lifecycle event per load. A shield
        // swallow here would end the dispatch early and skip the remaining listeners and receivers.
        "TaleWorlds.CampaignSystem.CampaignEventDispatcher.OnNewGameCreated",
        "TaleWorlds.CampaignSystem.CampaignEventDispatcher.OnGameEarlyLoaded",
        "TaleWorlds.CampaignSystem.CampaignEventDispatcher.OnGameLoaded",
        "TaleWorlds.CampaignSystem.CampaignEventDispatcher.OnSessionStart",
        "TaleWorlds.CampaignSystem.CampaignEventDispatcher.OnAfterSessionStart",
        // Patch160's target (#1429): the override sets nextStep to None on its first line, and GameManagerBase reads None
        // from step 5 as "loading finished". A swallow here would open the map on a half-loaded campaign, and the unpatch
        // after it would strip Patch160's prefix. Patch160LoadRetryStopTests walks the real target. Only TaleWorlds
        // assemblies name the method (byte scan of the installed DLLs, 2026-11-17), so no mod loses the rescue.
        "SandBox.SandBoxGameManager.DoLoadingForGameManager",
    };

    /// <summary>Whether a patch target's declaring type + method name is on the hot-method exclusion list.</summary>
    public static bool IsExcludedTargetMethod(string? declaringType, string? name)
    {
        if (string.IsNullOrEmpty(declaringType) || string.IsNullOrEmpty(name)) return false;
        var key = declaringType + "." + name;
        foreach (var entry in ExcludedTargetMethods)
        {
            if (string.Equals(entry, key, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    /// <summary>
    /// The diag.log reason line PatchShield writes once per process for each patched method it skips
    /// because it is on <see cref="ExcludedTargetMethods"/>: which method, whose patches sit on it, and
    /// what the skip gives up.
    /// </summary>
    public static string FormatHotMethodSkip(string? declaringType, string? name, IEnumerable<string>? owners)
    {
        var ownerList = owners == null ? string.Empty : string.Join(", ", owners.Where(o => !string.IsNullOrEmpty(o)));
        return "not shielding " + declaringType + "." + name + " (ExcludedTargetMethods, a hot target), patched by "
            + (ownerList.Length == 0 ? "unknown" : ownerList)
            + ": a MissingMethod, MissingField or TypeLoad exception from a patch on it is not swallowed, and that patch is not stripped";
    }

    /// <summary>
    /// The diag.log line for one shield pass. "seen" counts every method the passes so far decided on,
    /// skipped ones included; "attached" counts the methods carrying PatchShield's finalizer, the
    /// real coverage (they were one conflated "total" before 2026-09-24). The timing
    /// suffix exists because diag.log ships in every crash bundle, and the per-attach cost of
    /// Harmony.Patch is not stable: one desktop has logged 1.6 to 2.1 ms per attach (2026-12), about 5 to
    /// 10 ms and about 186 ms (diag.log, 2026-06 to 2026-09), a swing that decides whether a pass costs
    /// about a second or tens of seconds of a player's loading screen.
    /// </summary>
    public static string FormatShieldPassSummary(int added, int alreadySeen, int skipped, int seenTotal, int attachedTotal, long elapsedMs)
    {
        var line = $"shield pass: +{added} new, {alreadySeen} already-seen, {skipped} skipped (seen: {seenTotal}, attached: {attachedTotal}) in {elapsedMs} ms";
        return added > 0
            ? line + " (" + ((double)elapsedMs / added).ToString("F1", CultureInfo.InvariantCulture) + " ms/attach)"
            : line + " (no new attaches)";
    }

    /// <summary>
    /// Unions the compiled defaults with any extra prefixes from <c>coop-modules.txt</c>. Union
    /// only, and blank entries are dropped: the config file must be incapable of REMOVING a
    /// compiled default, or a bad edit could unprotect the whole BUTR/MCM stack.
    /// </summary>
    public static IReadOnlyList<string> BuildEffectiveOwnerPrefixes(IEnumerable<string>? extraPrefixes)
    {
        var set = new HashSet<string>(CompiledProtectedOwnerPrefixes, StringComparer.OrdinalIgnoreCase);
        if (extraPrefixes != null)
        {
            foreach (var prefix in extraPrefixes)
            {
                if (!string.IsNullOrWhiteSpace(prefix)) set.Add(prefix.Trim());
            }
        }
        return set.ToList();
    }

    /// <summary>
    /// The owners the rescue strip acts on for one method: every owner with at least one prefix,
    /// postfix or transpiler there, once each (case-insensitive), blanks dropped. Finalizers are
    /// never stripped and are not passed, so an owner whose only patch there is a finalizer is not
    /// logged or counted as unpatched (#726).
    /// </summary>
    public static IReadOnlyCollection<string> OwnersToStrip(
        IEnumerable<string?>? prefixOwners,
        IEnumerable<string?>? postfixOwners,
        IEnumerable<string?>? transpilerOwners)
    {
        var owners = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddOwners(owners, prefixOwners);
        AddOwners(owners, postfixOwners);
        AddOwners(owners, transpilerOwners);
        return owners;
    }

    private static void AddOwners(HashSet<string> owners, IEnumerable<string?>? source)
    {
        if (source == null) return;
        foreach (var owner in source)
        {
            if (!string.IsNullOrEmpty(owner)) owners.Add(owner!);
        }
    }

    /// <summary>Case-insensitive prefix match of a Harmony owner id against the allowlist.</summary>
    public static bool IsProtectedOwner(string? owner, IEnumerable<string> protectedPrefixes)
    {
        if (string.IsNullOrEmpty(owner)) return false;
        if (protectedPrefixes == null) return false;

        foreach (var prefix in protectedPrefixes)
        {
            if (string.IsNullOrEmpty(prefix)) continue;
            if (owner!.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>
    /// Whether PatchShield may strip a non-allowlisted owner's patches after the missing-API
    /// trinity. FALSE whenever a co-op module is active.
    ///
    /// Why co-op inverts this: unpatching is an irreversible, mid-session, process-global mutation
    /// of another mod's patch set. Under a host-authoritative co-op mod, removing one peer's copy
    /// of a sync patch produces no crash at all — it produces a silent divergence between two
    /// campaigns, which corrupts both saves and cannot be diagnosed from a log. The crash it was
    /// trying to prevent is the strictly better outcome, because it is visible and recoverable.
    ///
    /// PatchShield's SWALLOW half — the part that actually keeps the session alive — is unaffected;
    /// only the strip is withheld, and the call site still logs what it would have done.
    /// </summary>
    public static bool ShouldUnpatchForeignOwners(bool coopActive) => !coopActive;

    /// <summary>
    /// Should PatchShield install at all?
    ///
    /// NO under co-op, and this is a PERFORMANCE decision, not a correctness one. Until plan 034 the
    /// shield finalizer took <c>__originalMethod</c>, so Harmony's generated wrapper paid a
    /// <c>MethodBase.GetMethodFromHandle</c> on EVERY CALL, inside the try/catch any finalizer adds (about
    /// 63 ns per call more than a finalizer without it, 1,145 ns with threads contending, and 241 bytes
    /// allocated; measured on .NET Framework 4.8.1 with Harmony 2.4.2, plan 034). That binding is what
    /// turned a millisecond tournament teardown into a measured 104 to 109 s freeze in #331 (its per-call
    /// time alone cannot explain the stall; see the plan 034 lesson in harmony-il.md), and
    /// co-op amplifies it far harder: BannerlordCoop's AutoSync transpiles every declared method and
    /// constructor of 43 campaign types (<c>MobileParty</c>, <c>Hero</c>, <c>Settlement</c>,
    /// <c>Clan</c>, <c>PartyBase</c>…), and those are the campaign hot path. Coop's <c>PatchAll</c>
    /// runs on connect, BEFORE TAOM's <c>OnGameInitializationFinished</c> pass, so pass 2 shields
    /// that entire surface. A player traced a co-op frame-rate collapse to exactly this, which
    /// answers the open question the 2026-08-01 deep review raised and could not measure. Plan 034
    /// removed the parameter: the finalizer now takes only <c>__exception</c>. Its benchmark, with a
    /// stand-in finalizer of that shape on a trivial patched method, measured 5.4 ns per call in a Debug
    /// build (what players run) against 1.9 ns with the postfix alone, about 3.5 ns more (1.3 against
    /// 0.7 ns optimized); the shipped finalizers were not benchmarked themselves. This skip was decided
    /// under the old cost and stands; whether to revisit it is a separate decision.
    ///
    /// Extending <c>ExcludedTargetNamespacePrefixes</c> instead would have been wrong: adding
    /// <c>TaleWorlds.CampaignSystem</c> there excludes nearly everything TAOM shields IN SOLO PLAY
    /// TOO, because that list is not co-op-scoped.
    ///
    /// WHAT THIS GIVES UP: the swallow half — surviving a <c>MissingMethodException</c> /
    /// <c>MissingFieldException</c> / <c>TypeLoadException</c> from engine drift. Under co-op that
    /// is the right trade and matches SaveShield, which already RETHROWS save-load faults for the
    /// same reason: a visible crash beats a silent divergence between two campaigns. The unpatch
    /// half was already withheld (see <see cref="ShouldUnpatchForeignOwners"/>), so this removes the
    /// remaining half rather than changing the policy's direction.
    ///
    /// KNOWN COST: a player with the co-op module merely ENABLED but playing solo also loses the
    /// shield, for no benefit — Coop only calls <c>PatchAll</c> on connect. That is unavoidable
    /// here. Install runs at <c>OnSubModuleLoad</c> / <c>OnGameInitializationFinished</c>, before
    /// any session can exist, so there is nothing session-scoped to read.
    /// </summary>
    /// <param name="coopActive">
    /// <c>CoopPresence.IsActive</c> — module presence, NOT session/role. Presence is the correct
    /// signal at a patch-application site and the ONLY co-op fact safe to read there: TAOM's late
    /// patch batch is a process one-shot and one of its transpilers is non-idempotent, so a gate
    /// that varied per session could never be undone or re-run. This deliberately does NOT use
    /// <c>ICoopSessionProvider</c>. The "presence is not authority" rule from the 2026-08-01 Codex
    /// review governs WORLD-STATE decisions; it does not apply to install-time gating, and the two
    /// look alike enough that this comment exists to stop the next reader "fixing" it.
    /// </param>
    public static bool ShouldInstall(bool coopActive, bool disabledByFlag)
        => !disabledByFlag && !coopActive;
}
