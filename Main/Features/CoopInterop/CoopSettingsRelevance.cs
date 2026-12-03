using System;
using System.Collections.Generic;
using System.Reflection;

namespace TAOM.Features.CoopInterop;

/// <summary>
/// Which MCM settings can make two co-op peers simulate differently.
/// </summary>
/// <remarks>
/// TAOM's settings live in a per-user file outside the save and are read live by the feature
/// providers. No co-op mod syncs them, so two peers holding different values compute different
/// outcomes — battle autocalc, bandit density, AI army targeting, desertion — with nothing said.
/// <see cref="SettingsFingerprint"/> exists to say it; this type decides what it looks at.
///
/// <para>Names here are matched across all four settings classes TAOM ships — <c>TaomSettings</c>
/// plus the <c>BattleLoadDiagnostics</c>, <c>BlowDiagnostics</c> and <c>CrashReport</c> pages —
/// because <see cref="SettingsFingerprint.ComputeAcross"/> reads all four. Every property on the
/// three diagnostics pages is excluded today, so they contribute nothing to any hash; naming them
/// is what makes a simulation-affecting setting added to one of them later show up instead of
/// being silently invisible. <c>SettingsFingerprintTests</c> fails if a name here stops matching
/// a real property, so this list cannot rot into decoration.</para>
///
/// <para><b>Include by default.</b> A property is relevant unless it is named here. A new
/// gameplay knob is therefore covered the day it is added, which is the safe direction: the
/// cost of a missing exclusion is one spurious mismatch line, the cost of a missing inclusion
/// is a silent divergence, and only the second one corrupts a campaign.</para>
///
/// <para><b>Four reasons to exclude, and no others.</b> Instrumentation changes what is
/// written to a log, never what is computed. Player-local convenience is invoked BY a player —
/// the co-op layer replicates the result of the click, so two thresholds do not diverge two
/// simulations. Presentation is pixels. An action button is a click, not a value two peers can
/// hold differently. Anything that survives those four tests stays in, including knobs that look
/// cosmetic: a nameplate is presentation, a party-size divisor is not, and the boundary is
/// whether a peer's campaign or battle math reads it.</para>
///
/// <para>Derived by tracing every setting to the feature that consumes it and asking whether
/// that feature ships a GameModel, a CampaignBehavior, a MissionBehavior or a Harmony patch.
/// The <c>*Debug</c> / <c>*Diagnostics</c> entries below are the ones that trap: most are filed
/// inside gameplay groups — <c>SmartCavalryDebug</c> sits under Battle Tactics — so tracing by
/// group would count them as simulation because their feature computes. They gate log lines.</para>
/// </remarks>
public static class CoopSettingsRelevance
{
    /// <summary>MCM base-class members: settings identity, not settings.</summary>
    private static readonly HashSet<string> Infrastructure = new HashSet<string>(StringComparer.Ordinal)
    {
        "Id", "DisplayName", "FolderName", "FormatType", "SubFolder", "SubGroupDelimiter",
    };

    /// <summary>Instrumentation — gates a log line, never a computation.</summary>
    private static readonly HashSet<string> Instrumentation = new HashSet<string>(StringComparer.Ordinal)
    {
        "BattleActionBarDebug", "CompanionRolesDebug", "EnableSiegePropDiagnostics",
        "FormationPresetsDebug", "MixedFormationsDebug", "SiegeDismountDebug",
        "SiegePropDiagnosticsVerbose", "SmartCavalryDebug", "FiefManagementDebug",
        "EquipPresetsDebug", "QuickActionsDebug", "RaceAbilityDebugLog",
        "EnableBattleLoadDiagnostics", "EnableBlowDiagnostics", "EnableCrashCapture",
        "EnableNativeToManagedCapture", "SuspendButterLibHandler", "WriteCrashBundle",
        // Whether a throw out of a mission start call is survived (Patch103): crash containment, filed here with
        // EnableCrashCapture and EnableNativeToManagedCapture, which also change what runs after an exception. None of the
        // four reasons above fits the three exactly (a peer with it off reloads and may run the throwing start in full);
        // reclassifying all three is a co-op doctrine change left to the maintainer (2026-10-08 review).
        "SurviveMissionStartFailures",
        // The skeleton buffer watch (docs/features/skeleton-buffer-guard.md): a log line and one on-screen warning. The guard
        // beside it is Presentation.
        "SkeletonBufferWatch",
        "EnableMemorySampler", "MemorySampleIntervalSeconds",
        "EnableExitStallSampler", "EnableMissionTickStallSampler",
        "ThrowOnNextApplicationTick", "ThrowOnNextMissionTick", "ThrowOnNextMissionAfterStart",
        // Each is read by exactly one *DiagnosticsSettingsProvider whose only job is gating a
        // trace — [EnlistDiag] and [FieldCommission] respectively. Their feature switches
        // (EnableEnlistment, EnableFieldCommission) are gameplay and stay relevant; these two
        // are the log half of the same pair, which is the trap this list exists for.
        "EnableEnlistmentTrace", "EnableFieldCommissionDiagnostics",
        // The doctrine status line, the [MissionPerf] heartbeat and the load-time stamps;
        // EnableCultureDoctrine itself changes which tactics an AI team can pick and stays relevant.
        "CultureDoctrineDebug", "EnableMissionPerfHeartbeat", "EnableLoadTimeStamps",
        // Fell Foes (docs/features/fell-foes.md): the debug log writes a [FellFoes] line and gates nothing else. The other
        // eight are kept by include-by-default: Fell Foes stands down in co-op, so a mismatch on them is a spurious line.
        "FellFoesDebug",
        // Lost Footing (docs/features/lost-footing.md): the census writes [LostFooting] lines and reads the battle, never changes it.
        "LostFootingCensus",
        // The Patch97 tick profiler and its two knobs (2026-10-02): log lines, never a computation.
        "EnableTickProfiler", "TickProfilerTopN", "HitchThresholdMs",
        // The Patch98 hitch probe (2026-10-02): log lines, never a computation
        "EnableHitchProbe",
        // The Patch101 campaign map profiler's toggle (2026-10-03): log lines, never a computation.
        "EnableMapProfiler",
        // The [AnimMem] clip memory probe; it reads, never changes, the engine.
        "EnableAnimMemoryProbe",
        // The war elephant howdah's [Howdah] diagnostics lines (#627); gates logging, never the platform.
        "EnableHowdahDiagnostics",
        // The [AnimVariety] swing alternative probe (docs/features/animation-variety.md): counts swings and hit timing, logs
        // them, changes nothing in the game.
        "EnableSwingAlternativeProbe",
        // Shadowfax Screens: the [ScreenOpen] timer lines (docs/features/shadowfax-screens.md); log lines only.
        "LogScreenOpenTimes",
        // The bug report offer after an unexpected end (docs/features/crash-report.md): a main-menu notice, never a computation.
        "OfferBugReportAfterUnexpectedEnd",
        // The co-op load order warning (docs/features/coop-compat.md): it gates log lines and one notice to the joining
        // player, never a computation, and only the co-op server's value is read, so a client holding another value changes nothing.
        "CoopLoadOrderWarning",
    };

    /// <summary>
    /// Action buttons: a click, not a value.
    ///
    /// A <c>[SettingPropertyButton]</c> is a <c>System.Action</c> that MCM renders as a button. It
    /// satisfies the get/set test, so include-by-default counts it as a simulation-relevant
    /// setting, and it renders through <c>Object.ToString()</c> as the constant "System.Action" —
    /// deterministic, so it never moves a hash, but it is not a setting and inflates the count by
    /// pretending to be one. Two peers cannot hold different values for it; one of them presses it.
    /// </summary>
    private static readonly HashSet<string> ActionButtons = new HashSet<string>(StringComparer.Ordinal)
    {
        "RebuildDistanceCacheAction", "ApplyRecommendedBattleSettingsAction", "MakeBugReportAction",
        "StartInterfaceTourAction",
    };

    /// <summary>Player-local convenience: the player acts, the co-op layer replicates the result.</summary>
    private static readonly HashSet<string> PlayerLocal = new HashSet<string>(StringComparer.Ordinal)
    {
        // Reeve's Ledger (#857): the +10K and -10K buttons write the world only behind ReevesLedgerService.MayWriteWorld, so the
        // switch is inert under co-op: the buttons are hidden and a click refuses. A peer holding a different value never
        // changes a running simulation.
        "EnableReserveSteps",
        "EnableBattleGearLoot", "BattleGearLootChancePercent",
        "EnableLargeBattles", "LargeBattleSlots",
        "EnableWandererSideTowns",
        // Camp work (#860): the men hunt, fell timber or fish from a raised camp. A work starts only behind the single-player
        // predicate (CampActivityService.GlobalBlock), and one already running when a shared campaign begins is cleared at the wait's
        // next tick with nothing paid, so a peer holding a different value never changes a running simulation.
        "CampActivityHours", "CampActivityYieldPerTenMen", "CampActivityYieldCap",
        // Rest healing and start in camp (#860): both are gated by the same single-player predicate, so a peer holding a different
        // value never changes a running simulation.
        "CampRestHealRegularsPerDay", "CampRestHealHeroesPerDay", "CampStartInCamp",
        // Watch-Silver and Tidings of the Lists (#859): each switch only gates a player's click, and every write (a fief's loyalty,
        // the player's gold) is behind the single-player predicate, so peers holding different values never compute differently.
        "EnableWatchSilver", "EnableTidingsOfTheLists",
        "EnableTeamPracticeFights",
        // Notable Services (#899): the switch only gates a player's click, and every write (the player's gold, a settlement's militia,
        // hearth or prosperity, met flags, tracker marks, relation, Roguery experience and the given rosters) is behind the
        // single-player predicate in NotableServicesService.
        "EnableNotableServices",
        // Cheat Menu (docs/features/cheat-menu.md): the button and every cheat refuse unless CoopSessionPolicy.IsSinglePlayerAuthority,
        // so a peer holding a different value never changes a running simulation.
        "EnableCheatMenu",
        // Inn Rounds (#901): the switch and the two scales only shape a player's click at the tavern keeper. Every write (the player's
        // gold, the town's coffers, the party's morale, the clan's renown, Charm experience, tracker marks) is behind the
        // single-player predicate in InnRoundsService, so a peer holding a different value never changes a running simulation.
        "EnableInnRounds", "InnRoundsMoraleScale", "InnRoundsRenownScale", "EnableTrainingWaves",
        "EnableQuickActions", "EnableInventorySearch", "QuickActionsShowConfirmation",
        "QuickActionsPlaySounds", "DamagedQualityDropdown", "DamagedThreshold",
        "UseCustomThreshold", "ExcludeDamagedHorses",
        "LowValueThreshold", "ExcludeLowValueFood",
        "ExcludeLowValueHorses", "ExcludeLowValueTradeGoods",
        "EnableEquipmentPresets", "MaxPresetsPerCharacter",
        // Whether YOUR inventory tints better items, and whether its filter starts ticked (Telchar's Mark,
        // #875). Display only: Take all on a filtered screen moves what the player sees, a player action.
        "EnableTelcharsMark", "TelcharsMarkShowOnlyUpgradesByDefault",
        // Whether YOUR smithing screen shows the Make Tools card (#910). The card is suppressed under co-op and a dedicated
        // server never loads Client, so no peer ever reads the switch.
        "SmithsMeasureMakeTools",
        // Whether YOUR Shift or Ctrl click in the smithy repeats a smelt or a refine (Many Hammers, #911). It gates only the
        // local player's own click, through the engine's own crafting calls; a co-op guest stands down (ShouldDeferToHost),
        // so peers holding different values never simulate differently.
        "ManyHammersBulkEnabled",
        // Whether YOUR client pops the shore-leave offer when the column halts. The pass it
        // offers is host-gated in EnlistmentWaitMenuPresenter.OfferTownLeave, so two peers
        // disagreeing about the prompt cannot make them simulate differently (#512).
        "OfferLeaveOnArrival",
        // Whether YOUR main menu offers to lower YOUR game options (#701). The options are the
        // player's own engine config, which co-op never compares; the corpse cleanup settings
        // beside it change battles and stay relevant.
        "ShowBattleSettingsAdvice",
        "EnableLightenTheHost", "LightenTheHostAgentThreshold", "LightenTheHostAnimationSampling",
        "LightenTheHostCharacterDetail", "LightenTheHostClothSimulation", "LightenTheHostRagdolls",
        "LightenTheHostParticleDetail", "LightenTheHostShadowType",
    };

    /// <summary>Presentation, and the clock BT already owns.</summary>
    private static readonly HashSet<string> Presentation = new HashSet<string>(StringComparer.Ordinal)
    {
        "InterfaceTourOffer",
        "ShowAllEncyclopediaCharacters", "EnableNameplateFade", "MapFigureScale",
        // #846: the counts are display only, the AI and every campaign rule keep the true numbers. The one write the
        // setting gates is the scout's Scouting XP, and only the authority grants it, from its own setting; a client
        // never grants (CoopSessionPolicy.MayWriteSaveBackedState), so peers disagreeing about the toggle cannot
        // make the simulation differ.
        "HiddenHostsEnabled",
        // Realms: whether YOUR lord party names and conversation speaker carry the lord's style and title. A name built on
        // each peer from the titles it holds; no campaign state is read for it or written.
        "RealmsTitleStyles",
        // Many Hammers (#911): whether YOUR smelting list leaves out the weapons you locked. A view filter on one client's
        // list; no campaign state is read or written.
        "ManyHammersHideLockedEnabled",
        // Seat of Seeing (S1 to S7): where YOUR camera is, whether it starts a battle in the Seat, whether it shows a cursor with the order panel and
        // whether the panel reopens after an order (a view toggle on this peer's own panel; the orders it gives are the vanilla panel's). The Seat lifts only this peer's
        // view; the hero stands fast by a controller gate on this client, and in a session the policy gives the camera and the
        // kind's orders (SeatMissionPolicy.cs), with no hand-off, no mission time and no take of a soldier. The last two settings write the hero's
        // controller and the player team's order owner, but only where the policy allows FightOn and TakeSoldier, which a network session never
        // does. SeatRiseWithPanel, the lift of the third-person view with the order panel open, writes only this peer's camera target offset. SeatEdgeScroll and SeatPanSpeed change only how fast this peer's own free camera flies. SeatCompanyCards shows a strip of cards on this peer's own screen from reads of its own companies, and the strip is off in a network session. SeatTimeButtons shows three buttons on this peer's own screen that press the time keys, which the Seat denies in a network session. No campaign state is read from any of these settings.
        "SeatEnabled", "BeginBattlesInSeat", "SeatCursorWithPanel", "SeatKeepPanelOpen", "SeatHeroFightsOn", "SeatTakeSoldierAfterFall", "SeatRiseWithPanel", "SeatEdgeScroll", "SeatPanSpeed", "SeatCommandMouse", "SeatCompanyCards", "SeatTimeButtons",
        // Marshal's Word (M1 to M4): richer orders for YOUR companies in a single-player battle. The session is off whenever a network
        // session is active (MarshalView.MayRun asks the network fact, the engine's session or a live co-op session), so no value reaches a co-op simulation, and the
        // orders it issues go through the same OrderController a player's click does. MarshalSpacingRepair is read once at patch time and the patch stays off
        // whenever co-op is present (MarshalSpacingPatch.Prepare), so no value of it reaches a co-op simulation either; MarshalStances and MarshalGuardRadius are read only by that session; MarshalKeepShape changes only how the player's own drag is laid out inside the same array prefix that is off whenever co-op is present; MarshalHollowSquare and MarshalThrowersFirst are read only by a live session, and only that session writes the table the two thrower patches read, so
        // with no session both answer as vanilla.
        "MarshalEnabled", "MarshalKeepArray", "MarshalKeepShape", "MarshalArriveTogether", "MarshalShowOutlines", "MarshalHollowSquare", "MarshalSpacingRepair", "MarshalThrowersFirst", "MarshalOrderArrows", "MarshalStances", "MarshalGuardRadius", "MarshalHoverOutline", "MarshalRangeArcs",
        "SupplyShowRouteVisual",
        // Whether YOUR game window pauses its input method outside text fields (#1447). A local window setting; no game state is read or written.
        "ImeGuardEnabled",
        "NameplateFadeFarDistance", "NameplateFadeNearDistance",
        "EnableNameplateRelationColors", "NameplateRelationTintStrength",
        "NameplateNeutralPlateOpacity", "NameplateRelationPlateOpacity",
        // Harvest Road (#912): the pop-up is drawn on this client; it raises vanilla's caravan notice event, which Coop
        // forwards to every client from the server, so the server's setting decides for all peers. No state is written.
        "EnableHarvestRoadNotices",
        // Bandit Voices (#900): the greeting is text drawn in the player's own conversation on this client. The feature reads the
        // meeting record and the encounter, writes nothing, and rolls on TAOM's own random source, never the shared stream.
        "EnableBanditGreetings",
        // Encounter Lines (Patch149): text drawn in the player's own conversation on this client, from conversation tags and
        // text variables; it writes no campaign state and rolls on TAOM's own random source.
        "EnableEncounterLines",
        "EnableShaderPrecompileScenePasses", "EnableShaderPrecompilation",
        // Inert on a co-op peer: TimeAccelerationService writes no multiplier while it defers to the co-op server
        // (ShouldDeferToHost), and the vanilla map bar's TimeAcceleration extensions carry [CoopSuppressedUi].
        "FastForwardMultiplier", "ExtraFastForwardMultiplier", "CtrlSpaceMultiplier",
        // Realm Borders (#698): meshes, labels and notices drawn on this client only. EnableRealmBorders also decides
        // whether Watchful Holds uses the province gate, which runs in singleplayer only, so it stays presentation here.
        "EnableRealmBorders", "RealmBordersHeraldicBands", "RealmBordersGildPlayerRealm",
        "RealmBordersWidthScale", "RealmBordersFadeStartDistance", "RealmBordersFullOpacityDistance",
        "RealmBordersDrawThroughTerrain", "RealmBordersNames", "RealmBordersCrossingNotices",
        "RealmBordersFillLands", "RealmBordersFillStrength", "RealmBordersBlendMode", "RealmBordersMaterial",
        "RealmBordersParchmentMap", "RealmBordersNameScale",
        // Menus & Loading Screens (#704): the main menu, its video and music, loading pictures and
        // skill icons, all drawn or played on this client only.
        "FrontEndCustomMainMenu", "FrontEndHideGameVersion", "FrontEndMenuVideo", "FrontEndMuteMenuMusic",
        "FrontEndCustomLoadingImages", "FrontEndSkillIcons",
        "FrontEndCustomFaceGen", "FrontEndCustomNarrativeStage", "FrontEndCustomReviewStage",
        "FrontEndCustomBannerEditor", "FrontEndCustomClanNaming", "FrontEndCustomOptionsStage",
        // Race Abilities: the war cry is a voice line, the wave line a log message and the glow an outline
        // and sparks, all on this client only. RaceAbilitiesEnabled stays in: it changes who fights how.
        "RaceAbilityWarCries", "RaceAbilityMessages", "RaceAbilityGlowEffects",
        // War Chronicle (#765): the event popups are drawn on this client only. The chronicle itself runs on
        // the host; WarChronicleEnabled and WarChronicleArmyFocus stay in.
        "WarChronicleAnnouncements",
        // Offer Story Missions (#1105): StoryOfferService.NextOffer opens no story offer in a co-op session, so no value of it
        // reaches a co-op simulation. The window's fate at its close does not read it.
        "WarChronicleStoryMissions",
        // The battle HUD colour option: the colours of this client's own health, mount and shield rings, nothing else.
        "BattleHudColourMode",
        // #1497: draws or hides the player's own stamina bar; stamina itself is EnableStamina.
        "ShowStaminaBar",
        // The faction picker shapes the local player's own character creation, which each peer runs
        // for themselves; the co-op layer replicates the hero that results, not the screen.
        "FrontEndFactionScreen",
        // Reeve's Ledger (#857): the town management window's title, two stat rows and two icon tooltips, drawn on this
        // client only. They read the fief and write nothing.
        "EnableReevesLedger",
        // Loremaster's Line (#877): a marker on the character screen's skill bar and one tooltip line. It reads the learning
        // rate and writes nothing.
        "EnableLoremastersLine",
        // Hall Seats (Patch148): which lords get an agent in this client's own lord's hall mission. It reads the hall and
        // writes no campaign state: the held-back lords keep their location.
        "EnableHallSeats",
        // Hearth Roll (#906): the red tint on a companion's row of the clan screen's Members list, drawn on this client only.
        "EnableUnhappyCompanionTint",
        // Prisoner Banners (#902): the clan and kingdom banners and the noble icon on a captive hero's party screen row, drawn on this client only.
        "PrisonerBannersEnabled",
        // Warden's Tally (#903): the held count, escape odds and boost lines added to a dungeon menu's text, drawn on this client only. It reads the odds the engine already uses and changes no rule.
        "WardensTallyEnabled",
        // Campaign map performance (Battle Load Diagnostics page, Map Performance): whether hidden settlement
        // nameplates are skipped each frame (Patch104), and whether a covered map releases its render targets and how
        // often (a layer-event handler, no patch). Both change what this client draws and how much graphics memory it holds, never the campaign.
        "CullHiddenNameplates", "ReleaseMapViewMemory", "MapViewReleaseInterval",
        // The skeleton buffer guard and the motion matrix fix: engine bytes this client rewrites to draw safely or cleanly. A peer
        // that differs draws a few wrong-looking frames or, with the guard off, freezes; neither makes two simulations differ.
        "SkeletonBufferGuard", "MotionMatrixFix",
        // Host Size Limit (docs/features/native-agent-capacity.md): the capacity of the engine's agent tables, patched once
        // at the first main menu. The apply service stands down when a co-op module is active, so no value of it reaches a
        // co-op simulation; a peer that differs only has a different single-player battle size.
        "NativeAgentCapacity",
        // Animation Variety (docs/features/animation-variety.md): the step size and gait set an orc or goblin warrior walks
        // with. The walk phase is the only thing they change, so a peer that differs draws different footfalls, never a different
        // fight. Applied per peer at spawn, with a draw seeded by the troop and its body seed.
        "EnableRandomStepSize", "GaitStepSizeMinFactor", "EnableRandomGaitSet",
        // Shadowfax Screens fast-open switches: how fast this client builds its own UI screens, never what they show
        // or the campaign state behind them.
        "ClanFastOpen", "InventoryFastOpen", "PartyFastOpen", "QuestLogFastOpen",
        "RealmColourGondor", "RealmColourRohan", "RealmColourDunland", "RealmColourIsengard", "RealmColourMordor", "RealmColourHarad", "RealmColourUmbar", "RealmColourShaghana", "RealmColourAbanissa", "RealmColourKhand", "RealmColourRhun", "RealmColourDale", "RealmColourErebor", "RealmColourRivendell", "RealmColourLothlorien", "RealmColourMirkwood", "RealmColourLindon", "RealmColourDolGuldur", "RealmColourGundabad", "RealmColourMistyMountainOrcs", "RealmColourGoblins", "RealmColourBlueCraig", "RealmColourArthedain", "RealmColourCardolan", "RealmColourRhudaur", "RealmColourEredLuin", "RealmColourAnduinVale", "RealmColourAngaladh", "RealmColourDorwinion", "RealmColourSouthRhovanion", "RealmColourYourRealm",
    };

    /// <summary>True when a difference in this property can make two peers simulate differently.</summary>
    public static bool IsSimulationRelevant(PropertyInfo property)
    {
        if (property == null) return false;
        // A setting round-trips through the MCM file; a computed member does not.
        if (!property.CanRead || !property.CanWrite) return false;
        if (property.GetIndexParameters().Length != 0) return false;
        return !IsExcluded(property.Name);
    }

    /// <summary>True when the name is on one of the four exclusion lists.</summary>
    public static bool IsExcluded(string propertyName) =>
        propertyName != null
        && (Infrastructure.Contains(propertyName)
            || Instrumentation.Contains(propertyName)
            || PlayerLocal.Contains(propertyName)
            || Presentation.Contains(propertyName)
            || ActionButtons.Contains(propertyName));

    /// <summary>Every excluded name, for the coverage test and for the docs table.</summary>
    public static IEnumerable<string> ExcludedNames()
    {
        foreach (var n in Infrastructure) yield return n;
        foreach (var n in Instrumentation) yield return n;
        foreach (var n in PlayerLocal) yield return n;
        foreach (var n in Presentation) yield return n;
        foreach (var n in ActionButtons) yield return n;
    }
}
