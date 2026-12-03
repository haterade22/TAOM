using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.CoopInterop;
using TAOM.Tests.Infrastructure;
using TAOM.Features.ShadowfaxScreens.Party;

namespace TAOM.Tests.Features.CoopInterop;

/// <summary>
/// #370 — makes "did anyone consider co-op?" un-skippable at build time.
///
/// A TAOM prefix that returns <c>bool</c> can skip a vanilla method entirely. When that method
/// mutates campaign state a co-op host replicates, and TAOM's condition can evaluate differently on
/// two peers, the result is not a crash — it is two campaigns that disagree and two saves that are
/// both wrong. That is exactly how the diplomacy veto (D1) survived unnoticed for months: nothing
/// forced the question to be asked.
///
/// So every bool-returning prefix must be classified here. Adding one without classifying it fails
/// this test. The classification is a judgement, not a rubber stamp — read
/// <see cref="CoopVeto"/> before choosing one.
/// </summary>
[TestClass]
public class CoopVetoClassificationTests
{
    private enum CoopVeto
    {
        /// <summary>
        /// Skips a replicated campaign-state mutation AND its condition can differ between peers —
        /// because it reads TAOM `SyncData` state the co-op mod does not replicate, or shipped
        /// config the two players could have edited differently. Must defer under co-op
        /// (`ICoopPresenceProvider`).
        /// </summary>
        GatedForCoop,

        /// <summary>
        /// Reviewed and found safe to keep enforcing under co-op: either it does not skip a
        /// replicated campaign-state mutation, or its condition derives only from state both peers
        /// provably agree on. The reason string must say which.
        /// </summary>
        ReviewedSafe,

        /// <summary>Wiring is commented out; re-classify when it is revived.</summary>
        Parked,
    }

    private sealed class Disposition
    {
        public Disposition(CoopVeto veto, string reason) { Veto = veto; Reason = reason; }
        public CoopVeto Veto { get; }
        public string Reason { get; }
    }

    // Keyed by type name (TAOM convention: one patch class per file, same name).
    private static readonly Dictionary<string, Disposition> Registry = new()
    {
        // --- Deferred under co-op ------------------------------------------------------------
        ["DeclareWarAction_ApplyInternal_Patch"] = new(CoopVeto.GatedForCoop,
            "Skips a war declaration. Condition is static config (_permanentRelationships, alignment), " +
            "so identical installs agree — but mismatched TAOM versions or edited configs do not."),
        ["Patch187_WarVotes"] = new(CoopVeto.GatedForCoop,
            "Postpones an AI kingdom's call-to-war vote by some campaign ticks (#1697). The prefix returns true while " +
            "ICoopSessionProvider.IsSessionActive or ShouldDeferToHost holds, so in a co-op session AddDecision runs at once on every peer."),
        ["Patch172_BattleGearLoot"] = new(CoopVeto.GatedForCoop,
            "Replaces the player's body loot for one fallen enemy. It skips vanilla only behind BattleGearLootService.Applies, which " +
            "needs the switch on and the single-player predicate (no session, no defer, no dedicated server, authority), so in a " +
            "co-op session vanilla's loot runs on every peer."),
        ["Patch173_OrphanedBattleEncounter"] = new(CoopVeto.GatedForCoop,
            "Crash guard (#1458). It skips the player's encounter with a party still attached to a finalized map event, after it " +
            "finishes that event with the orphaned battle sweep. OrphanedBattleService.FinishBeforeEncounter returns false while " +
            "ICoopSessionProvider.IsSessionActive or ShouldDeferToHost holds, so in a co-op session vanilla's encounter runs on every peer."),
        ["MakePeaceAction_ApplyInternal_Patch"] = new(CoopVeto.GatedForCoop,
            "Skips a peace. Condition reads IsWarOfTheRingActive -> WarOfTheRingService.CurrentPhase, " +
            "persisted as the WarOfTheRing_CurrentPhase SyncData key, which BT never replicates. " +
            "This is the confirmed divergence, not a hypothetical one."),
        ["AllianceCampaignBehavior_EndAlliance_Patch"] = new(CoopVeto.GatedForCoop,
            "Skips an alliance end. Static-config condition, same peer-mismatch exposure as war."),
        ["AllianceCampaignBehavior_StartCallToWarAgreement_Patch"] = new(CoopVeto.GatedForCoop,
            "Skips a call-to-war agreement whose war the phase forbids or a refusal row names. Delegates to ShouldPreventCallToWar, " +
            "which defers to the host under co-op; the condition reads WarOfTheRingService.CurrentPhase, the " +
            "same unreplicated SyncData as the peace veto."),
        ["AllianceCampaignBehavior_OnCallToWarAgreementProposedByPlayerKingdom_Patch"] = new(CoopVeto.GatedForCoop,
            "Skips the player kingdom's call-to-war offer (a map notice for a one-clan kingdom) for a war the " +
            "rule refuses. Delegates to ShouldPreventCallToWar, which defers to the host under co-op; " +
            "the same unreplicated WarOfTheRingService.CurrentPhase."),
        ["ProposeCallToWarAgreementDecision_IsAllowed_Patch"] = new(CoopVeto.GatedForCoop,
            "Cancels a call-to-war ballot for a war the rule refuses. Delegates to ShouldPreventCallToWar, " +
            "which defers to the host under co-op; the same unreplicated WarOfTheRingService.CurrentPhase."),
        ["AcceptCallToWarAgreementDecision_IsAllowed_Patch"] = new(CoopVeto.GatedForCoop,
            "The called kingdom's side of the same ballot; same hook, same host deferral."),
        ["Patch150_ConformityTick_Prefix"] = new(CoopVeto.GatedForCoop,
            "Alignment desertion (#1189): skips RecruitPrisonersCampaignBehavior.GenerateConformityForTroop, a replicated " +
            "mutation (prisoner XP), for a stack the recruit guard blocks. The guard reads per-peer MCM switches, which no " +
            "co-op mod exchanges. The prefix runs vanilla while ICoopSessionProvider.ShouldDeferToHost holds."),
        ["Patch158_AiMercenaryHire_Prefix"] = new(CoopVeto.GatedForCoop,
            "Alignment desertion tavern hire (#1189 item 1): skips RecruitmentCampaignBehavior.ApplyRecruitMercenary, a " +
            "replicated mutation (roster, gold, town mercenary count), for a troop the recruit guard blocks. The guard reads " +
            "per-peer MCM switches, so the prefix runs vanilla while ICoopSessionProvider.ShouldDeferToHost holds."),
        ["Patch157_RecruitSlotHint_Prefix"] = new(CoopVeto.ReviewedSafe,
            "Alignment desertion recruit hint (#1189): skips RecruitVolunteerTroopVM.ExecuteBeginHint, which only " +
            "shows a tooltip on this peer's screen. Nothing it skips changes campaign state."),
        ["Patch118_ProjectStewardXp"] = new(CoopVeto.GatedForCoop,
            "Seasoned Hosts (#890): skips DefaultSkillLevelingManager.OnSettlementProjectFinished, a replicated " +
            "mutation (1000 Steward XP on a hero's developer). The condition is a per-peer MCM switch, which no " +
            "co-op mod exchanges, so two peers can hold different values. SeasonedHostsService.SkipsProjectStewardXp " +
            "returns false while ICoopSessionProvider.ShouldDeferToHost, so a co-op client, and every peer when the " +
            "role is unprobeable, runs vanilla and the host's grant is the only one."),

        // --- Reviewed, safe to keep enforcing ------------------------------------------------
        ["Patch189_LoadingPictureLoad"] = new(CoopVeto.ReviewedSafe,
            "Sprite sheets on demand (#1712): skips GauntletDefaultLoadingWindowManager.LoadImage, which only loads a texture for " +
            "this peer's loading screen and names the picture. The prefix gives the same name. Nothing it skips changes campaign state."),
        ["SupplyCaravanEncounterPatch"] = new(CoopVeto.ReviewedSafe,
            "Player-local UI redirect, the caravan sibling of RefugeEncounterPatch: when the LOCAL " +
            "player bumps a supply caravan (the condition checks the component, not the owner, so a co-op " +
            "guest meeting the host's caravan gets the same menu with guest wording, #1086), the meeting conversation (which would strike a " +
            "stranger dialog off a Leader-less roster) is replaced by a one-option menu whose Leave runs the " +
            "Finish+hold teardown vanilla's leave path runs. DoMeeting only runs for the local " +
            "player's encounter, the condition reads the encountered party's component type " +
            "(replicated party state, identical on every peer), and no shared campaign mutation is " +
            "skipped."),
        ["RefugeEncounterPatch"] = new(CoopVeto.ReviewedSafe,
            "Player-local UI redirect: when the LOCAL player clicks their own refuge, the meeting " +
            "conversation is swapped for the refuge menu. DoMeeting only runs for the local player's " +
            "encounter, the skipped body is presentation (conversation UI), and the condition reads " +
            "the local refuge book and enlistment state. While ShouldDeferToHost holds (a co-op guest, " +
            "whose book holds other players' refuges, #1086) it returns true before any check, so a " +
            "guest never reaches the menu's writes. No shared campaign mutation is skipped."),
        ["Patch84_ParticipantMenuGuard"] = new(CoopVeto.ReviewedSafe,
            "Crash guard over a pure-presentation method. The skipped body " +
            "(menu_settlement_taken_player_participant_on_init) only sets menu text variables and a " +
            "background mesh — it mutates no campaign state at all, replicated or otherwise — and it " +
            "is skipped ONLY when vanilla would throw an NRE on its own null _besiegerParty. Each " +
            "peer runs its own menu inits off its own behaviour instance, so there is nothing for " +
            "two peers to disagree about. Gating it under co-op would restore the crash."),
        ["Patch84_ArmyMemberMenuGuard"] = new(CoopVeto.ReviewedSafe,
            "Same as its participant sibling: menu_settlement_taken_player_army_member_on_init sets " +
            "text variables and a background mesh only, the prefix returns false solely on the null " +
            "_besiegerParty path vanilla cannot survive, and menu text is per-peer presentation."),
        ["Patch143_EmptyMeetingGuard"] = new(CoopVeto.ReviewedSafe,
            "Crash guard (#1099). It replaces only a meeting whose partner has no speaker, which would throw on every peer. " +
            "It reads the encounter and rosters and no TAOM SyncData or MCM value, and its Leave option is vanilla's own exit."),
        ["Patch170_HalfFinishedEncounterRepair"] = new(CoopVeto.ReviewedSafe,
            "Save repair. The prefix always returns true, so it skips nothing: it runs the side-end step and the component finish of vanilla's finish first (AfterSiegeCompleted, and on a blockade FinalizeSiegeEvent, which vanilla fires itself at the same point), " +
            "and only on a finalized map event that still holds parties or lost its component back-reference, a state a healthy " +
            "game never reaches. It reads no TAOM SyncData or MCM value, and its service stands down when ICoopSessionProvider.ShouldDeferToHost holds."),
        ["Patch179_DistributeAllTroops"] = new(CoopVeto.ReviewedSafe,
            "Client-only UI (#1649). It skips the Order of Battle screen's re-deal of the troops of one local client's own deployment screen, which writes no campaign " +
            "state and replicates nothing. It skips only while SpawnAssignmentRuntime.PlayerFormationsActive holds, and that is false while a co-op session runs or ShouldDeferToHost holds, so a co-op " +
            "screen always keeps vanilla's deal."),
        ["Patch179_LoadSavedLayout"] = new(CoopVeto.ReviewedSafe,
            "Client-only UI (#1649). It skips the screen's restore of last battle's saved layout (card classes, weights, filters, captains) on one local client's own deployment screen; " +
            "the layout it would restore is read, never written, here. The same PlayerFormationsActive gate is false " +
            "while a co-op session runs or ShouldDeferToHost holds, so a co-op screen always loads the saved layout."),
        ["Patch179_SaveLayout"] = new(CoopVeto.ReviewedSafe,
            "Client-only UI (#1649). It skips the screen's write of the deployment cards into the player's saved Order of Battle layout, on one local client's own deployment screen, " +
            "so a role battle leaves that layout as it was. The write is local campaign-behavior data that vanilla itself keeps per client, and nothing replicates it. The same PlayerFormationsActive " +
            "gate is false while a co-op session runs or ShouldDeferToHost holds, so a co-op screen always saves as vanilla does."),
        ["Patch160_LoadRetryStop"] = new(CoopVeto.ReviewedSafe,
            "Hang guard (#1429). It skips only step 3 of this process's own saved-game load after that step already threw " +
            "and consumed its LoadResult, a retry that cannot succeed. The campaign has not finished loading and no session " +
            "has started, so nothing replicated is skipped; it reads the game manager's own load state and no TAOM SyncData or MCM value."),
        ["Patch161_SceneTableauNullSceneGuard"] = new(CoopVeto.ReviewedSafe,
            "Crash guard (#1429), client-only UI. It skips a scene widget's render texture while the widget has no scene; " +
            "the scene's own tableau makes it later. A Gauntlet texture is per-peer presentation, never campaign state."),
        ["Patch163_CampaignTierBadge"] = new(CoopVeto.ReviewedSafe,
            "Display fix (#1444), client-only UI. It replaces only the empty tier badge native returns above tier 7 with the tier 7 " +
            "glyph; tiers 1 to 7 run native. The badge is a per-peer view model, never campaign state, and it reads no TAOM SyncData or MCM value."),
        ["Patch163_CustomBattleTierBadge"] = new(CoopVeto.ReviewedSafe,
            "Display fix (#1444), client-only UI in custom battle, which has no campaign and no co-op session. It replaces only the " +
            "badge of a troop above tier 7; the rest runs native."),
        ["Patch142_SallyOutEmptyPartyGuard"] = new(CoopVeto.ReviewedSafe,
            "Crash guard (#1099). It stops a sally-out check only when the besieger leader is in the main party's " +
            "map event and has nobody left; the live-battle branch still runs. It reads only " +
            "map events and rosters and no TAOM SyncData or MCM value. BannerlordCoop clients return before the target, " +
            "so only the server runs it."),
        ["MBMusicManagerActivateMenuModePatch"] = new(CoopVeto.ReviewedSafe,
            "Patch95_FactionUI (#704): skips PsaiCore.MenuModeEnter, the main-menu music theme, while " +
            "the themed menu video plays its own audio. Music is each peer's own audio output; the " +
            "skipped body touches no campaign state, and it runs only on the main menu, before any " +
            "campaign exists to replicate."),
        ["Patch87_ReturnToArmy"] = new(CoopVeto.ReviewedSafe,
            "Skips only GameMenu.SwitchToMenu(\"army_wait_at_settlement\"), per-peer presentation: " +
            "the village branch that leaves the settlement is never skipped (Decide returns " +
            "RunVanilla for a village). What runs instead is the player's own vanilla \"Leave\" " +
            "sequence on the LOCAL main party, the same calls clicking Leave makes, so it reaches " +
            "the co-op mod's existing LeaveSettlementAction interception exactly as vanilla Leave " +
            "does (CoopNightly LeaveSettlementActionPatches). The condition reads MainParty.Army, " +
            "AttachedTo and CurrentSettlement.IsVillage, engine fields the co-op mod registers for " +
            "sync, and no TAOM SyncData or config. Replication is asynchronous, so this is a " +
            "same-integration-as-vanilla argument, not a claim of identical snapshots; two-peer " +
            "execution is UNVERIFIED (Codex review 98)."),
        ["MobilePartyVisual_OnOpenEncyclopedia_HiddenHosts_Patch"] = new(CoopVeto.ReviewedSafe,
            "Patch105 (#846): client-side UI. The prefix skips the encyclopedia hotkey (game key 67, pressed with the cursor on " +
            "a party) that opens a lord party's leader page when the party is past nine tenths of its spotting reach. " +
            "Opening an encyclopedia page mutates no campaign state, so there " +
            "is no replicated mutation to skip, and a peer that sees the page open or not affects nothing the other " +
            "simulates. Every other outcome (toggle off, not at the horizon, any error) returns true and vanilla runs. " +
            "The toggle is classified as presentation in CoopSettingsRelevance."),
        ["DefaultNotificationsCampaignBehavior_OnRelationChanged_Patch"] = new(CoopVeto.ReviewedSafe,
            "Patch107: client-side message. The prefix replaces DefaultNotificationsCampaignBehavior.OnRelationChanged, a " +
            "HeroRelationChanged listener whose only effect is one quick-information line on this client, with another " +
            "line naming the lord instead of his clan. It reads its arguments and the relation, and writes nothing to " +
            "campaign state, so there is no replicated mutation to skip and nothing for two peers to disagree about; " +
            "a peer that differs only shows its own player a different sentence. Every other outcome (feature off, " +
            "a change vanilla would not show, any fault) returns true and runs vanilla whole."),
        ["SettlementNameplatesVM_Update_NameplateCull_Patch"] = new(CoopVeto.ReviewedSafe,
            "Patch104: client-side UI. The prefix replaces SettlementNameplatesVM.Update, the campaign map's per-frame " +
            "nameplate refresh, with the same update over the plates that are hidden-and-staying-hidden left out. The " +
            "view model feeds widgets on this client only: it reads settlement state, the camera and the visual " +
            "tracker, and writes nothing to campaign state, so there is no replicated mutation to skip and nothing for " +
            "two peers to disagree about. Every other outcome (toggle off, cull unavailable, any error) returns true " +
            "and runs vanilla whole. The toggle is presentation in CoopSettingsRelevance."),
        ["PartyCharacterVM_GetCharacterCode_ShadowfaxParty_Patch"] = new(CoopVeto.ReviewedSafe,
            PartyFastOpenCalls.PatchCategory + ": client-side UI. Returns false only on a per-screen cache hit, handing back the " +
            "CharacterCode vanilla built earlier for the same character, troop type and side; the code feeds a portrait " +
            "image id and mutates no campaign state, so there is nothing replicated to skip. Under co-op the roster refresher " +
            "calls the screen's OnReset, which rebuilds rows through the same hook, so codes stay correct for the " +
            "current roster. The toggle is presentation."),
        ["QuestItemVM_PopulateQuestLog_QuestLogPatch"] = new(CoopVeto.ReviewedSafe,
            "Quest Log Fast Open (#854): client-side UI. The prefix skips QuestItemVM.PopulateQuestLog, which only adds " +
            "QuestStageVM view models to a finished quest's list inside the QuestsVM constructor; it reads journal logs and " +
            "writes no campaign state, so there is no replicated mutation to skip. A skipped item is built when it is " +
            "selected, and every other outcome (toggle off, adapter unbound, replay, disarmed) returns true and runs vanilla. " +
            "The toggle is presentation in CoopSettingsRelevance."),
        ["Patch140_OrderFlagGetCollidedEntity"] = new(CoopVeto.ReviewedSafe,
            "Seat of Seeing (build-spec 5.8): client-side view code. The prefix replaces OrderFlag.GetCollidedEntity only while the " +
            "player's own view is in the Seat (SeatPresence, set by this peer's view on its own key press), and returns true " +
            "at its first statement otherwise. It casts a ray to find which orderable entity the cursor or screen centre " +
            "points at and writes nothing to campaign or battle state, so there is no replicated mutation to skip. The Seat " +
            "is presentation in CoopSettingsRelevance, and a session gives the Seat the camera and its kind's orders, with no hand-off " +
            "and no mission time."),
        ["MarshalOrderCapturePatch"] = new(CoopVeto.ReviewedSafe,
            "Marshal's Word (build-spec 5.2): prefixes on the six OrderController order methods that skip vanilla only while this peer's " +
            "own queue key is down with the panel open, and only for the player's own controller (MarshalHooks.PlayerController). The " +
            "order is stored as a step and issued again later on the team's master controller, so it is delayed, and a step that cannot run is logged as dropped; " +
            "no replicated campaign state is skipped. The session is off whenever a network session is active (the engine's or a co-op one), so a co-op peer never " +
            "reaches the prefix with IsLive set, and every fault answers false so vanilla runs the order."),
        ["MarshalArrayPatch"] = new(CoopVeto.ReviewedSafe,
            "Marshal's Word (build-spec 6.1): replaces the layout arithmetic of OrderController.SimulateNewOrderWithPositionAndDirectionAux " +
            "and writes the same outputs, so vanilla's commit code (Move, facing, width, events) still runs. It takes over only while " +
            "MarshalHooks.IsLive and the Keep the Array setting hold, for two or more companies of the player's team in a non-deployment " +
            "vertical layout, and returns true otherwise. The session is off in a network session. A throw latches the takeover off " +
            "for the mission and vanilla runs. The positions it computes are a player's own order, not replicated campaign state."),
        ["MarshalSquareArrangementPatch"] = new(CoopVeto.ReviewedSafe,
            "Marshal's Word (build-spec 9.1): the prefix on ArrangementOrder.GetArrangement replaces the arrangement a Square order builds with the engine's plain SquareFormation " +
            "only while MarshalHooks.IsLive and the Hollow Square setting hold, for a formation of the player's own team that is not under AI control, and returns true at its first " +
            "tests otherwise. The session is off whenever a network session is active (the engine's or a co-op one), so a co-op peer never reaches the replacement, and the " +
            "arrangement is a layout of this machine's own company, not replicated campaign state."),
        ["MarshalSquareReapplyPatch"] = new(CoopVeto.ReviewedSafe,
            "Marshal's Word (build-spec 9.1): the prefix on Formation.ReapplyFormOrder skips vanilla only for a formation whose arrangement is exactly the plain SquareFormation, which only " +
            "the live session's Square prefix builds, and keeps the square's side in the custom width where vanilla would copy its perimeter. Every other arrangement returns true at once. " +
            "The write is the same SetFormOrder call vanilla makes, on the formation it was given, and no replicated campaign state is skipped."),
        ["MarshalSquareWidthPatch"] = new(CoopVeto.ReviewedSafe,
            "Marshal's Word (build-spec 9.1): the prefix on Formation.CalculateDesiredWidth answers only for a formation whose arrangement is exactly the plain SquareFormation, which " +
            "only the live session's Square prefix builds, and returns the square's own side clamped to its bounds. Every other arrangement returns true at once. It reads the formation it " +
            "was given and writes nothing, so no replicated campaign state is skipped."),
        ["Patch140_CrosshairHitMarker"] = new(CoopVeto.ReviewedSafe,
            "Seat of Seeing (build-spec 6.4): client-side view code. The prefix skips CrosshairVM.ShowHitMarker only while the player's own view is in the Seat (SeatPresence, set by this peer's view on its own key press), and returns true otherwise. The method only flips three flags on a view model that draws a hit marker, so there is no replicated mutation to skip. The Seat is presentation in CoopSettingsRelevance."),
        ["Patch140_CtrlNumberTransfer"] = new(CoopVeto.ReviewedSafe,
            "Seat of Seeing (design section 3, PR 4): client-side input code. The prefix skips MissionOrderVM.OnTroopFormationSelected only while the command mouse is live (SeatPresence.CommandMouse, raised by this peer's own session, and never in a network session, engine's or co-op: SeatCommandRule.IsLive) and Left Control is down on this peer, and returns true otherwise. The original selects a company in the order panel; the skip stores a request that this peer's own mission tick turns into the transfer popup's own order (OrderController.SetOrderWithFormationAndNumber), on the player's own order controller, which the mission already replicates. It skips no campaign state. The Seat is presentation in CoopSettingsRelevance."),
        ["Patch140_EquipmentViewDropTick"] = new(CoopVeto.ReviewedSafe,
            "Seat of Seeing (build-spec 6.4): client-side view code. The prefix skips the equipment controller view's DropWeaponTick only while the player's own view is in the Seat, so the drop key (game key 22) does not drop a weapon from the air; otherwise it returns true. The tick reads this peer's input and acts on this peer's own main agent (the original ends in Agent.HandleDropWeapon, or on a client in a DropWeapon network message), and the Seat removes the press, not engine work. It also clears the view's pending press and hold time, which the view clears only in its else branch. The Seat is presentation in CoopSettingsRelevance."),
        ["Patch140_EquipmentViewEquipTick"] = new(CoopVeto.ReviewedSafe,
            "Seat of Seeing (build-spec 6.4): client-side view code. The prefix skips the equipment controller view's EquipWeaponTick only while the player's own view is in the Seat, so the equip key (game key 13) does not act from the air; otherwise it returns true. The tick reads this peer's input and acts on this peer's own main agent, and the Seat is presentation in CoopSettingsRelevance."),
        ["Patch140_RangedSiegeInput"] = new(CoopVeto.ReviewedSafe,
            "Seat of Seeing (build-spec 8.2): client-side view code. The prefix skips RangedSiegeWeaponView.HandleUserInput only while the hero fights on in the Seat (SeatPresence.HeroFightsOn, raised and lowered by this peer's own session from its own mission tick), and returns true otherwise. The method reads this peer's input, sets the view's custom camera when the pilot is the main agent, locks the main agent's look direction and gives the siege weapon its aim; it writes no campaign state. The hand-off is policy-denied in a network session, the engine's or a co-op one (SeatMissionPolicy.FightOn), so the gate never rises under co-op, and that is what keeps the weapon and look-lock writes out of a session."),
        ["Patch86_HideoutAssaultBossFight"] = new(CoopVeto.ReviewedSafe,
            "Replaces MapEventHelper.GetPriorityListForHideoutMission, a pure roster-ORDERING " +
            "function for the local hideout mission: it decides which troops spawn in phase 1 and " +
            "which stand with the boss, and mutates no campaign state. The campaign-side roster " +
            "trim runs earlier through the GameModel value, not through this prefix, and the only " +
            "input the peers could disagree on (Hideout Boss Bodyguards) is a fingerprinted " +
            "simulation-relevant setting. Gating it would restore the boss + everyone fight."),
        ["Patch86_HideoutAmbushBossFight"] = new(CoopVeto.ReviewedSafe,
            "Returns true always: it trims a MissionLogic instance list and rewrites an int the " +
            "original then reads. Mission-local state on the peer running the hideout, no " +
            "campaign mutation skipped."),
        ["AllianceCampaignBehavior_AddAllianceDecision_Patch"] = new(CoopVeto.ReviewedSafe,
            "Dedup guard, not a policy veto: skips queuing a start-alliance decision for a pair that " +
            "is already allied. Condition is Kingdom.IsAllyWith — replicated vanilla state, so both " +
            "peers compute the same answer. Gating it would restore the decision-queue saturation " +
            "it exists to prevent."),
        ["TakePrisonerAction_Apply_Patch"] = new(CoopVeto.ReviewedSafe,
            "Does skip a replicated campaign-state mutation (a hero entering a captor's " +
            "PrisonRoster), so what carries it matters: the condition is lore-fixed identity. Who " +
            "is protected comes from the compiled NazgulRegistry roster plus a shipped hero/race " +
            "list, and the FaceGen race id it reads is shipped character data, so every peer " +
            "computes the same answer from the same files. A co-op player's hero is never vetoed " +
            "(#1139): the player test is IPlayerControlQuery, Coop's own registry, and Coop runs " +
            "the battle capture on its server only. The alternative was deferring to the " +
            "host, which was rejected because the sibling battle seam " +
            "(Hero_CanBecomePrisoner_Patch) is a postfix on a query and cannot be host-gated " +
            "without making Sauron capturable in a fief but not in a field battle. An edited " +
            "config or mismatched TAOM version diverges here, which is the same exposure every " +
            "other shipped-data mechanic in TAOM already carries."),
        ["TraitLevelingHelper_OnBloodFeudStarted_Patch"] = new(CoopVeto.ReviewedSafe,
            "Skips the vanilla trait penalty for starting a blood feud (v1.5.x successor of " +
            "OnLordExecuted). Condition is AlignmentService.ResolveSide over the shipped " +
            "kingdom/culture->alignment table, no campaign state, so peers agree."),
        ["BesiegerCamp_GetSiegeCampPartyPosition_Patch"] = new(CoopVeto.ReviewedSafe,
            "Position override driven by static siege-camp config; deterministic across peers."),
        ["PartyBaseHelper_HasFeat_Patch"] = new(CoopVeto.ReviewedSafe,
            "A query, not a mutation — replaces a throwing vanilla body. Answer derives from static " +
            "culture-feat config."),
        ["Clan_UpdateBannerColorsAccordingToKingdom_Patch"] = new(CoopVeto.ReviewedSafe,
            "Cosmetic only (banner colours). Condition is __instance != Clan.PlayerClan, which IS " +
            "per-peer — each player has their own clan — but the divergence is confined to banner " +
            "tint and is inherent to co-op having two player clans. Since v2.0.42 it also skips the " +
            "repaint on a co-op client inside Clan.PreAfterLoad: that repaint mutates the Banner objects " +
            "in place, locally, and skipping it keeps the client equal to the server's saved banners."),
        ["PartyScreenLogic_AddCommand_Patch"] = new(CoopVeto.ReviewedSafe,
            "Blocks or clamps an upgrade, or outside a co-op session a party-screen prisoner recruit " +
            "(#563), the local player cannot afford. Reads _taom_specialResources, which is TAOM campaign state, but it gates " +
            "the acting player's OWN party screen, and each peer owns its own resources."),
        ["RecruitmentVM_ExecuteDone_Patch"] = new(CoopVeto.ReviewedSafe,
            "The commit-boundary twin of PartyScreenLogic_AddCommand_Patch: skips the local player's " +
            "OWN recruit-screen commit when the cart is unaffordable in their special resource, the " +
            "verdict the greyed Done button already shows (the Confirm hotkey bypasses the button, " +
            "#600). Each peer owns its resources and its recruit screen; nothing replicated is " +
            "decided here."),
        ["Patch71_HeroResetEquipmentsGuard"] = new(CoopVeto.ReviewedSafe,
            "Does skip a replicated campaign-state mutation (a fired wanderer's equipment reset), " +
            "so the second half of the question is what carries it: the condition is whether the " +
            "hero's Template supplies battle, civilian and stealth equipment, which derives ONLY " +
            "from shipped troop XML and the culture's stealth roster. Not player-editable config, " +
            "no SyncData, no campaign state, no MBRandom anywhere in the path — Template.First*" +
            "Equipment is a first-match over a static roster, and the fill is a straight 12-slot " +
            "copy out of it. Two peers on the same install compute the same answer and write the " +
            "same 12 slots. Gating it under co-op would restore the NRE that #486 is about, on " +
            "whichever peer fires the companion."),
        ["Patch34_SellAllItemsMenu"] = new(CoopVeto.ReviewedSafe,
            "Player-local inventory UI action."),
        ["Patch36_GameStateScreenManager"] = new(CoopVeto.ReviewedSafe,
            "Screen routing for TAOM's fief-management state. UI only."),
        ["KingdomDecisionsVM_RefreshWith_Patch"] = new(CoopVeto.ReviewedSafe,
            "Declines to BUILD a kingdom decision window for a ballot vanilla has already " +
            "invalidated. RefreshWith is a view model, and its one campaign-mutating branch " +
            "(IsSingleClanDecision, which runs StartElection then ApplySelection) mutates nothing " +
            "on the ballots this skips: StartElection sets IsCancelled for exactly the ShouldBeCancelled " +
            "case the prefix keys on, and ApplySelection is a no-op when IsCancelled. So the skipped " +
            "vanilla work is popup construction plus an election that applies nothing. The verdict " +
            "can differ between peers (ShouldBeCancelled short-circuits on ProposerClan == PlayerClan, " +
            "which is peer-local), but each peer already owns its own Kingdom screen and the outcome " +
            "is only whether that peer sees a dead window it could never close."),
        ["DecisionItemBaseVM_ExecuteDone_Patch"] = new(CoopVeto.ReviewedSafe,
            "Patch80 seam E (#550). Skips DecisionItemBaseVM.ExecuteDone unless the window is active " +
            "and its election is over. ExecuteDone is view-model only: it hides the popup, shows the " +
            "outcome inquiry, clears the concluded listener and, on OK, runs OnDecisionOver, which " +
            "refreshes the kingdom screen and re-arms the decision queue. The election was already " +
            "applied by whoever fired KingdomDecisionConcluded; nothing campaign-side is skipped. The " +
            "two reads are peer-local view-model flags, and the only call this ever declines is the " +
            "popup widget's late FinalDone after seam D closed the window early."),
        ["Patch58_SkipCampaignIntro"] = new(CoopVeto.ReviewedSafe,
            "New-game intro skip, before any session exists."),
        ["Campaign_InitializeScenes_Patch"] = new(CoopVeto.ReviewedSafe,
            "Startup scene-table load. Process init, identical on both peers."),
        ["MBMapScene_GetBattleSceneIndexMap_Patch"] = new(CoopVeto.ReviewedSafe,
            "Startup battle-scene index map. Process init."),
        ["MBTextManager_GetLocalizedText_Patch"] = new(CoopVeto.ReviewedSafe,
            "String lookup. Presentation only."),
        ["ActionSetCode_GenerateActionSetNameWithSuffix_Patch"] = new(CoopVeto.ReviewedSafe,
            "Animation action-set naming. Presentation only."),
        ["CharacterSpawner_InitWithCharacter_Patch"] = new(CoopVeto.ReviewedSafe,
            "Character visual spawn. Presentation only."),
        ["Banner_GetFirstIconColor_Patch"] = new(CoopVeto.ReviewedSafe,
            "Banner icon colour. Presentation only."),
        ["Mission_SpawnAgent_Patch"] = new(CoopVeto.ReviewedSafe,
            "Mission-scoped agent spawn. Not campaign state."),
        ["BannerBearerLogic_SpawnBannerBearer_Patch"] = new(CoopVeto.ReviewedSafe,
            "Mission-scoped reinforcement bearer spawn + AV guard. Not campaign state."),
        ["Agent_CheckToDropFlaggedItem_Guard_Patch"] = new(CoopVeto.ReviewedSafe,
            "Mission-scoped flagged-item drop on an Agent — not campaign state, and the condition " +
            "reads only that agent's own equipment, which vanilla replicates. NOT claimed: that " +
            "the outcome is always identical. There is one documented divergence (see " +
            "DropFlaggedItemGuard) — a wielded DropOnAnyAction item in one slot plus a phantom " +
            "index in the other means vanilla drops the good item before throwing and the skip " +
            "drops nothing. Safe anyway: censused 2026-08-10 across every installed module, all 41 " +
            "items carrying DropOnAnyAction are Type=\"Thrown\" consumables — siege ammunition " +
            "(boulder/pot/grapeshot, plus NavalDLC ballista+mangonel variants) and one naval " +
            "boarding hook. No armour, shield, banner or melee weapon carries it, and TAOM, " +
            "TAOM_Map and LOTRLOME_Armory ship none at all. Reaching the divergence needs an agent " +
            "holding thrown siege ammo while ALSO in the not-yet-built state that triggers the " +
            "NRE — and vanilla is already throwing there."),
        ["Patch30_FormationGetOrderPositionOfUnit"] = new(CoopVeto.ReviewedSafe,
            "Mission-scoped formation positioning. Not campaign state."),
        ["MissionAgentHandler_SpawnDefaultLocationCharacter_HallSeats_Patch"] = new(CoopVeto.ReviewedSafe,
            "Hall Seats: skips building one lord's agent in the local lord's hall mission. Presentation/spawn only; the location character, the hero and every campaign field are untouched."),
        ["GuardsCampaignBehavior_GetSuitableSpear_Patch"] = new(CoopVeto.ReviewedSafe,
            "Settlement-guard equipment selection at spawn. Presentation/spawn only."),
        ["GuardsCampaignBehavior_TakeGuardAgentData_Patch"] = new(CoopVeto.ReviewedSafe,
            "Settlement-guard roster selection at spawn. Presentation/spawn only."),
        ["CustomBattleData_Characters_Patch"] = new(CoopVeto.ReviewedSafe,
            "Custom Battle setup. No campaign."),
        ["CustomBattleData_Factions_Patch"] = new(CoopVeto.ReviewedSafe,
            "Custom Battle setup. No campaign."),
        ["CustomBattleSideVM_OnCharacterSelection_Patch"] = new(CoopVeto.ReviewedSafe,
            "Custom Battle UI null-guard. No campaign."),
        ["CustomBattleSideVM_UpdateCharacterVisual_Patch"] = new(CoopVeto.ReviewedSafe,
            "Custom Battle UI null-guard. No campaign."),

        // Character creation (added 2026-08-01 alongside the BannerlordCoop interop work). All four
        // act only on CharacterCreationManager / its NarrativeMenu visual characters — they set a
        // __result list of NarrativeMenuCharacterArgs, strip non-human preview meshes, or advance the
        // CC menu cursor. None touches a replicated campaign object. Independently, BannerlordCoop's
        // CallOriginalPolicy treats character creation as an unsynced state (its ISyncPolicy only
        // reports CampaignState/MissionState as syncing), so no peer replication is in flight here.
        ["CharacterCreationCampaignBehavior_GetYouthMenuArgs_Patch"] = new(CoopVeto.ReviewedSafe,
            "Builds the CC youth-menu preview character list when the culture's CC roster has no " +
            "horse (Erebor et al). Condition derives from shipped culture equipment data; the write " +
            "is a local UI preview list, not campaign state."),
        ["CharacterCreationCampaignBehavior_GetAdultMenuArgs_Patch"] = new(CoopVeto.ReviewedSafe,
            "Same no-horse NRE guard for the adult menu. Local CC preview only."),
        ["CharacterCreationCampaignBehavior_GetAgeSelectionMenuArgs_Patch"] = new(CoopVeto.ReviewedSafe,
            "Same no-horse NRE guard for the age-selection menu. Local CC preview only."),
        ["CharacterCreationNarrativeStageView_SpawnNonHuman_Patch"] = new(CoopVeto.ReviewedSafe,
            "Skips spawning a narrative-menu mount preview entity when vanilla would throw on a missing " +
            "spawn point, item, horse monster or mount key (NRE guard audit 2026-10-27). The skipped body " +
            "builds a local scene entity in the CC view; no campaign object involved."),
        ["TrySwitchToNextMenu_Patch"] = new(CoopVeto.ReviewedSafe,
            "Advances the CC narrative menu when SelectedOptions has no entry for the current menu " +
            "(vanilla throws KeyNotFoundException for custom cultures with no valid option). Reads " +
            "and writes only CharacterCreationManager cursor state, and preserves vanilla's " +
            "ModifyMenuCharacters side effect. No campaign object involved."),

        // Enlistment (#375, Patch66). All four suppress a vanilla CONVERSATION LINE for the local
        // player while enlisted. The condition is IEnlistmentStateQuery.IsEnlisted — TAOM SyncData
        // state that BannerlordCoop does not replicate — but it is inherently per-peer: only the
        // enlisted player's own dialogue options change, and a conversation is a local UI flow, not
        // a replicated campaign mutation. Gating them under co-op would let an enlisted client be
        // recruited into a second army mid-service, which is the state-shatter they exist to prevent.
        ["LordConversationsJoinArmyConditionPatch"] = new(CoopVeto.ReviewedSafe,
            "Hides 'join my army' for the enlisted player. Local dialogue option; per-peer by design."),
        ["LordConversationsJoinArmyClickableConditionPatch"] = new(CoopVeto.ReviewedSafe,
            "Same line's clickable/hint variant. Local dialogue option; per-peer by design."),
        ["LordConversationsAllyThanksMeetConditionPatch"] = new(CoopVeto.ReviewedSafe,
            "Suppresses the post-battle ally-thanks line that would fire after every commander " +
            "battle during service. Local dialogue only."),
        ["LordConversationsAllyThanksConditionPatch"] = new(CoopVeto.ReviewedSafe,
            "Second ally-thanks variant. Local dialogue only."),
        ["LordConversations_SponsorCallToWarClickable_Patch"] = new(CoopVeto.ReviewedSafe,
            "Greys out the lord dialogue's sponsor-a-call-to-war option for a call the rule refuses (#1350). Local dialogue " +
            "option, no campaign mutation; GetCallToWarRefusalText also returns null under a co-op host, so the option stays live."),
        ["LordConversations_SponsorCallToWarConsequence_Patch"] = new(CoopVeto.ReviewedSafe,
            "Replaces the sponsor option's consequence with the same two vanilla calls for the clicked kingdom (#1350). The " +
            "condition reads only the local conversation, and the mutation still goes through StartCallToWarAgreement, where " +
            "Coop's prefix and TAOM's host-deferring veto run as before."),
        ["PreloadHelper_WaitForMeshesToBeLoaded_Patch"] = new(CoopVeto.ReviewedSafe,
            "Patch90 (#601). Never returns false: vanilla's wait always runs. Before it does, the " +
            "prefix removes collision-body names that no loaded tpac ships from this peer's own " +
            "PreloadHelper set, which is view-layer scratch state built per mission load and " +
            "never replicated. Each peer resolves against its own install; a peer whose Armory " +
            "copy carries the bad pair would otherwise freeze on that load, so gating the guard " +
            "under co-op would restore the hang on exactly the peer that needs it."),

        // Creature Bandits (#692, Patch93/Patch94). The condition everywhere is the creature
        // fingerprint or the troop id. For a SpawnMonster agent that is host-local, not replicated:
        // CreateFreeMountAgent carries only the index, item, harness and frame, and the Character,
        // the team (SetTeam sync: false) and the flags are never sent. TAOM is ModuleCategory
        // Singleplayer (SubModule.xml), so no replicated mission runs Patch93; the skipped bodies are
        // mission agent state or map presentation.
        ["Patch93_CreatureBanditSpawn"] = new(CoopVeto.ReviewedSafe,
            "Mission-scoped agent spawn, the Mission_SpawnAgent_Patch class: a creature troop on the " +
            "enemy side of a field battle spawns as a riderless creature instead of its husk. The " +
            "condition reads the troop id, the side and the mission type. Not campaign state."),
        ["Patch93_CreatureBanditNoPanic"] = new(CoopVeto.ReviewedSafe,
            "Skips CommonAIComponent.OnHit, whose only work is panicking a riderless AI mount, for a " +
            "creature bandit. Mission-scoped agent AI state; not campaign state."),
        ["Patch93_CreatureBanditPrimaryWieldGuard"] = new(CoopVeto.ReviewedSafe,
            "Answers None for a creature bandit's primary wield index instead of reading a native " +
            "weapon state that route A did not allocate. Mission-scoped read; not campaign state."),
        ["Patch93_CreatureBanditOffhandWieldGuard"] = new(CoopVeto.ReviewedSafe,
            "Answers None for a creature bandit's offhand wield index. Mission-scoped read; not " +
            "campaign state."),
        ["Patch93_CreatureBanditMissileRangeGuard"] = new(CoopVeto.ReviewedSafe,
            "Answers 0 for a creature bandit's missile range. Mission-scoped read; not campaign state."),
        ["Patch94_CreatureBroodMapIcon"] = new(CoopVeto.ReviewedSafe,
            "Skips the rider visual of a spider brood's campaign-map icon. Each peer builds its own " +
            "party visuals; presentation only."),
        ["Patch96_TournamentJoinChoices"] = new(CoopVeto.ReviewedSafe,
            "Delays the local player's own tournament Join until they pick a prize and a skill, then " +
            "re-enters vanilla's whole Join consequence unchanged; closing a dialog is the same as not " +
            "clicking Join. Reads no other peer's state and skips no mutation for good. A co-op guest " +
            "(ShouldDeferToHost) is re-entered at once with no prize swap, which would write the town's " +
            "shared tournament (#1086)."),
        ["Patch102_StartSiegeMissionPicker"] = new(CoopVeto.ReviewedSafe,
            "Siege Forces (#734): delays the local player's own wall-battle Attack until he picks his troops on " +
            "vanilla's Manage Troops screen, then re-enters vanilla's whole StartSiegeMission unchanged. A cancel " +
            "skips that mission open and leaves the state vanilla's own lord's hall cancel leaves, because the " +
            "Attack consequence still runs StartAttackMission and BeginWait after the prefix returns false " +
            "(MenuHelper.EncounterAttackConsequence, v1.5.3 :405-406). It offers nothing under co-op: the service " +
            "returns false, so the prefix returns true and vanilla runs, when a co-op session is live, when the " +
            "host decides for this peer (ShouldDeferToHost, which also covers co-op mods TAOM cannot probe) and on " +
            "a dedicated server, each read live. Reads no other peer's state."),
        ["MBObjectManager_CreateMergedXmlFile_Patch"] = new(CoopVeto.ReviewedSafe,
            "Patch99: replaces the engine's module-XML merge loop with one proven byte-identical on every " +
            "type of the live install. Each peer merges its own module files during game init, before any " +
            "session state exists, and on that module set gets the document the engine would have built; it stands aside for " +
            "foreign patches and re-runs the engine's own merge on any exception."),

        // --- Parked --------------------------------------------------------------------------
        ["Patch57_NavalAtSeaLandRescueGuard"] = new(CoopVeto.Parked,
            "NavalTravel is PARKED (#120/#296) and the category is commented out in SubModule.cs. " +
            "It moves parties on the campaign map — re-classify before reviving."),
        ["Patch168_NavalLandPathfindGuard"] = new(CoopVeto.ReviewedSafe,
            "Replaces a native call that always crashes without NavalDLC. It runs only on the authority: " +
            "Coop skips PartiesThink and the AI think events on clients."),

        // --- Mission start (#1028) ----------------------------------------------------------
        ["Mission_AddMissionBehavior_MissionStartGuard_Patch"] = new(CoopVeto.ReviewedSafe,
            "Mission.AddMissionBehavior is skipped only while this peer's own Mission.AfterStart is running its " +
            "EarlyStart or AfterStart call (a thread-static window, so another thread or another mission is never " +
            "touched), and the queued behaviour is added through the engine's own method when AfterStart ends. The " +
            "mission behaviour list is a local object of one mission start, not replicated campaign state, so no " +
            "campaign mutation is skipped. The window opens on the same call on every peer, and a peer whose " +
            "\"Survive Mission Start Failures\" switch differs only keeps the engine's add, which on a mod that adds " +
            "during the walk is the loop of #1028: crash containment, classified as instrumentation in " +
            "CoopSettingsRelevance, like the guard's other behaviour."),
        ["Patch147_CaravanTemplateGuard"] = new(CoopVeto.ReviewedSafe,
            "Skips CaravansCampaignBehavior.SpawnCaravan only when vanilla's own template pick fails (#482). " +
            "Vanilla throws a NullReferenceException at that point, before CreateCaravanParty, so the skip drops " +
            "no replicated mutation: no caravan is made either way. The condition reads the hero's culture " +
            "templates, saved RandomValue, Power and current settlement, all campaign state, and no TAOM setting. " +
            "Under BannerlordCoop both callers (DailyTickHero, OnNewGameCreatedPartialFollowUpEndEvent) run on the " +
            "server only (DisableCaravansCampaignBehaviorPatch), so no client reaches the prefix."),
        ["LadderQueueScorePatch"] = new(CoopVeto.ReviewedSafe,
            "Skips LadderQueueManager.GetScoreForAddingAgentToQueueIndex (#1693) only for a slot the same search has " +
            "already scored, and returns that score. The method is a pure computation on the queue, so no state is " +
            "left unwritten and the slot chosen is the engine's on every peer."),
        ["Patch178_RecoverReward"] = new(CoopVeto.ReviewedSafe,
            "Replaces BattleWreckageCampaignBehavior.ApplyRecoverTroopsReward (#1644), reached only from the player's " +
            "wreckage menu. BannerlordCoop prefixes BattleWreckageCampaignBehavior.RegisterEvents to return false on " +
            "every peer (BattleWreckageCampaignBehaviorPatches), so the behavior never runs in co-op and no peer " +
            "reaches the prefix."),
    };

    // Scans SOURCE, not the loaded assembly, and that is deliberate.
    //
    // The first version of this test reflected over typeof(SubModule).Assembly. It under-reported
    // by four: a patch class whose signature references a View/Engine type that cannot load in the
    // test host comes back null from ReflectionTypeLoadException.Types and vanishes from the scan —
    // and those engine-coupled patches are precisely the ones most worth classifying. A scan that
    // silently misses the risky half is worse than no scan, because it reads as coverage.
    // The access modifier is OPTIONAL: several patches declare `static bool Prefix(` with no
    // modifier at all (implicitly private — Harmony does not care). Requiring one silently missed
    // four classes, three of which share a single file.
    private static readonly Regex BoolPrefixPattern = new(
        @"(?:(?:public|private|internal|protected)\s+)?static\s+bool\s+Prefix\s*\(",
        RegexOptions.Compiled);

    // Anchored to line start, and applied only after comments are stripped — otherwise the prose
    // "one patch class per file" in a doc comment parses as a class declaration named "per".
    private static readonly Regex ClassDeclPattern = new(
        @"^\s*(?:(?:public|private|internal|protected|static|sealed|partial|abstract)\s+)*class\s+(\w+)",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static readonly Regex CommentPattern = new(
        @"/\*.*?\*/|//[^\n]*", RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>
    /// Blanks comments while preserving BOTH length and newlines — offsets stay comparable between
    /// the class and prefix scans, and the multiline `^` anchor still sees real line starts.
    /// </summary>
    private static string StripComments(string source) =>
        CommentPattern.Replace(source, m => Regex.Replace(m.Value, "[^\n]", " "));

    /// <summary>
    /// Names of every CLASS declaring a bool-returning Harmony prefix.
    ///
    /// Keyed on the class, not the file: `CharacterCreationCampaignBehavior_GetYouthMenuArgs_Patch.cs`
    /// holds three separate patch classes, and file-name keying silently collapsed them to one.
    /// Each prefix is attributed to the nearest preceding `class` declaration.
    /// </summary>
    private static IReadOnlyList<string> BoolPrefixSources()
    {
        var names = new List<string>();

        foreach (var path in RepoPaths.CSharpFiles())
        {
            var text = StripComments(File.ReadAllText(path));
            if (!BoolPrefixPattern.IsMatch(text)) continue;

            var classes = ClassDeclPattern.Matches(text)
                .Cast<Match>()
                .Select(m => (Index: m.Index, Name: m.Groups[1].Value))
                .OrderBy(c => c.Index)
                .ToList();

            foreach (Match prefix in BoolPrefixPattern.Matches(text))
            {
                var owner = classes.LastOrDefault(c => c.Index < prefix.Index);
                names.Add(owner.Name ?? Path.GetFileNameWithoutExtension(path));
            }
        }

        return names.Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
    }

    [TestMethod]
    public void EveryBoolPrefix_HasACoopDisposition()
    {
        var found = BoolPrefixSources().ToList();

        Assert.AreNotEqual(0, found.Count, "reflection found no bool-returning prefixes — scan is broken");

        var unclassified = found.Where(n => !Registry.ContainsKey(n)).ToList();

        Assert.AreEqual(0, unclassified.Count,
            "These prefixes can skip a vanilla method but carry no co-op disposition:\n  " +
            string.Join("\n  ", unclassified) +
            "\n\nAdd each to CoopVetoClassificationTests.Registry. Ask: can this skip a campaign-state " +
            "mutation the co-op host replicates, AND can my condition evaluate differently on two " +
            "peers? If yes -> gate it on ICoopPresenceProvider and mark GatedForCoop. If no -> mark " +
            "ReviewedSafe and say why in the reason string.");
    }

    [TestMethod]
    public void Registry_HasNoStaleEntries()
    {
        var found = new HashSet<string>(BoolPrefixSources(), StringComparer.Ordinal);
        var stale = Registry.Keys.Where(k => !found.Contains(k)).OrderBy(k => k).ToList();

        Assert.AreEqual(0, stale.Count,
            "Registry entries with no matching prefix (renamed or deleted?):\n  " +
            string.Join("\n  ", stale));
    }

    // --- The blind spot this test originally had (#370, deep review 2026-08-01) ----------------
    //
    // The first version scanned ONLY bool-returning Harmony prefixes. That is not where the veto
    // surface ends: the same three diplomacy rules are ALSO reachable through GameModel overrides
    // (TaomKingdomDecisionPermissionModel via DeclareWarDecision.IsAllowed /
    // MakePeaceKingdomDecision.IsAllowed, and TaomDiplomacyModel.IsAtConstantWar). A GameModel is
    // registered with campaignStarter.AddModel, not [HarmonyPatch], so it could never appear in the
    // registry above — the mechanism built to make "did anyone consider co-op?" un-skippable was
    // structurally blind to half the answer, and three ungated sites shipped behind it.
    //
    // So: any type reading one of the divergence-prone diplomacy rules must also read the co-op
    // flag. This is a coarse source check on purpose — it cannot prove the gate is CORRECT, only
    // that the author was forced to think about it. Correctness is pinned by the per-hook tests.

    // Predicates a veto CONSULTS...
    private static readonly string[] DivergenceProneRules =
    {
        "IsWarAllowed",
        "GetWarVeto",
        "GetDeclareWarScorePenalty",
        "ShouldBlockPeace",
        "IsAllianceDecisionAllowed",
    };

    // ...and mutators a path INVOKES without consulting anything. The first version of this test
    // scanned only the predicates, and that is precisely how `DiplomacyBehavior` hid: its
    // OnSessionLaunched calls EnforcePermanentAlliances, which reaches MakePeace/StartAlliance
    // straight from TAOM config and touches none of the three predicates. Codex found it (P1) after
    // this test had already passed over it. A divergence surface is not only "decisions that read
    // drifting state" — it is also "writes that happen on every peer". WarOfTheRingBehavior's
    // war-declaring entry points are listed too (CheckPhaseTransition, ReconcileDeclaredWars, #772).
    private static readonly string[] DivergenceProneMutators =
    {
        "EnforcePermanentAlliances",
        "EstablishInitialAlliances",
        "ReconcileDeclaredWars",
        "CheckPhaseTransition",
        "EndWarsForbiddenByPhase",
        // #765: the War Chronicle's world-writing entry points (effects, focus, momentum, saved event rows).
        "LaunchChronicle",
        "RunChronicleDay",
        "OnTargetOwnerChanged",
        "OnTargetBesieged",
        "OpenChronicleEventNow",
        // Matches nothing today: its only caller, ChronicleOutcomeService.Apply, is a *Service file, which
        // the scan below skips. That call is gated transitively: Apply runs only from ChronicleService.Resolve,
        // reached through the entries above, which run behind WarChronicleEventsBehavior's IsAuthority and
        // MayWriteSaveBackedState gate or taom.chronicle_open's IsAuthority refusal. The entry catches a future
        // direct caller outside a *Service file.
        "TryAwardScripted",
    };

    [TestMethod]
    public void EveryConsumerOfADivergenceProneDiplomacyRule_AlsoReadsTheCoopFlag()
    {
        var offenders = new List<string>();

        foreach (var path in RepoPaths.CSharpFiles())
        {
            var text = StripComments(File.ReadAllText(path));
            var name = Path.GetFileNameWithoutExtension(path);

            // The rules' own declaring service + its interface are the definitions, not consumers.
            if (name.EndsWith("Service", StringComparison.Ordinal)
                || name.StartsWith("I", StringComparison.Ordinal) && name.EndsWith("Service", StringComparison.Ordinal))
                continue;
            if (name is "DiplomacyService" or "IDiplomacyService"
                or "WarOfTheRingService" or "IWarOfTheRingService")
                continue;

            var callsRule = DivergenceProneRules.Any(r => text.Contains("." + r + "("))
                            || DivergenceProneMutators.Any(m => text.Contains("." + m + "("));
            if (!callsRule) continue;

            // ShouldDeferToHost is the CORRECT token for shared-world decisions; IsCoopActive and
            // IsAuthority are accepted because other call sites legitimately use them, but see
            // ICoopSessionProvider — presence alone wrongly disables TAOM for a solo player who
            // merely has a co-op module enabled, and for the host itself.
            var readsCoop = text.Contains("ShouldDeferToHost")
                            || text.Contains("IsCoopActive")
                            || text.Contains("CoopPresence")
                            || text.Contains("IsAuthority");

            if (!readsCoop) offenders.Add(name);
        }

        Assert.AreEqual(
            0, offenders.Count,
            "These types decide on a divergence-prone diplomacy rule without reading any co-op " +
            "flag:\n  " + string.Join("\n  ", offenders) +
            "\n\nUnder co-op the host's diplomacy is authoritative. A veto that evaluates " +
            "differently on two peers desyncs the campaign silently. Gate on " +
            "ICoopPresenceProvider, or if the site genuinely cannot diverge, say why in a comment " +
            "naming the co-op flag so this check sees it.");
    }

    [TestMethod]
    public void EveryDisposition_HasANonEmptyReason()
    {
        var empty = Registry
            .Where(kv => string.IsNullOrWhiteSpace(kv.Value.Reason))
            .Select(kv => kv.Key)
            .ToList();

        Assert.AreEqual(0, empty.Count,
            "A disposition without a reason is a rubber stamp: " + string.Join(", ", empty));
    }

    [TestMethod]
    public void GatedVetoes_AreExactlyThePinnedSet()
    {
        // Pins the seven diplomacy gates (D1), Seasoned Hosts' Patch118 (#890) and Alignment Desertion's Patch150 and Patch158 (#1189). If a gate is removed, this fails
        // rather than the divergence silently returning; the failure mode is a corrupted co-op save, which no other test can catch.
        var gated = Registry
            .Where(kv => kv.Value.Veto == CoopVeto.GatedForCoop)
            .Select(kv => kv.Key)
            .OrderBy(k => k)
            .ToList();

        CollectionAssert.AreEqual(
            new[]
            {
                "AcceptCallToWarAgreementDecision_IsAllowed_Patch",
                "AllianceCampaignBehavior_EndAlliance_Patch",
                "AllianceCampaignBehavior_OnCallToWarAgreementProposedByPlayerKingdom_Patch",
                "AllianceCampaignBehavior_StartCallToWarAgreement_Patch",
                "DeclareWarAction_ApplyInternal_Patch",
                "MakePeaceAction_ApplyInternal_Patch",
                "Patch118_ProjectStewardXp",
                "Patch150_ConformityTick_Prefix",
                "Patch158_AiMercenaryHire_Prefix",
                "Patch172_BattleGearLoot",
                "Patch173_OrphanedBattleEncounter",
                "Patch187_WarVotes",
                "ProposeCallToWarAgreementDecision_IsAllowed_Patch",
            },
            gated.ToArray());
    }
}
