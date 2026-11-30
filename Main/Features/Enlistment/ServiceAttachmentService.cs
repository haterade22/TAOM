using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.Enlistment.Domain;

namespace TAOM.Features.Enlistment;

public class ServiceAttachmentService : IServiceAttachmentService
{
    private readonly IMobilePartyAttachmentAdapter _attachment;
    private readonly IGameMenuAdapter _gameMenu;
    private readonly IRealTimeProvider _realTime;
    private readonly IModLogger _logger;

    public ServiceAttachmentService(
        IMobilePartyAttachmentAdapter attachment,
        IGameMenuAdapter gameMenu,
        IRealTimeProvider realTime,
        IModLogger logger)
    {
        _attachment = attachment;
        _gameMenu = gameMenu;
        _realTime = realTime;
        _logger = logger;
    }

    /// <summary>
    /// How long a placement is protected from the exit sweep. Calibrated from a live log where
    /// 1 campaign hour ran in about 3 real seconds under the wait menu's UnstoppableFastForward,
    /// so 6 hours is roughly 18 real seconds of standing still: long enough to read the screen,
    /// short enough that the player is not left behind meaningfully. Measured in real time as well (#578):
    /// the placement is held until BOTH 6 campaign hours and 18 real seconds (6 x 3.33 x 0.9, via EnlistmentRealTime) have passed, so a high
    /// Extra Fast Forward multiplier cannot shrink the stop to a blink.
    /// </summary>
    public const double SettlementDwellHours = 6.0;

    public event System.Action<string> ColumnEnteredSettlement;

    public event System.Action ColumnLeftSettlement;

    /// <summary>Campaign hour of the last successful placement. Session state; see IsWithinSettlementDwell.</summary>
    private double? _settlementEntryHours;

    private double _settlementEntryRealSeconds;

    /// <summary>
    /// Set by the follow path so the dwell can be measured. Taken as a parameter rather than read
    /// from CampaignTime here, because this service is pure of engine clocks and its tests depend
    /// on that.
    /// </summary>
    public void StampSettlementEntry(double nowHours)
    {
        _settlementEntryHours = nowHours;
        _settlementEntryRealSeconds = _realTime.ElapsedSeconds;
    }

    public bool IsWithinSettlementDwell(double nowHours) =>
        _settlementEntryHours.HasValue
        && (nowHours - _settlementEntryHours.Value < SettlementDwellHours
            || _realTime.ElapsedSeconds - _settlementEntryRealSeconds < EnlistmentRealTime.Seconds(SettlementDwellHours));

    public void ResetForNewSession()
    {
        _settlementEntryHours = null;
        _attachment.InvalidateCommanderCache();   // the adapter's cached commander MobileParty
    }

    public AttachmentAssessment Assess(
        EnlistmentState state, CommanderSnapshot commander, PlayerPresenceSnapshot player,
        bool onTownLeave)
    {
        if (state != EnlistmentState.EnlistedAttached && state != EnlistmentState.EnlistedBattle)
            return new AttachmentAssessment(AttachmentStatus.Blocked, AttachmentBlockReason.NotInAttachableState);

        if (player.IsCaptive)
            return new AttachmentAssessment(AttachmentStatus.Blocked, AttachmentBlockReason.PlayerCaptive);

        // THE PRESENCE HOLD (#577). A live PlayerEncounter in EnlistedBattle is the battle itself,
        // its loot and aftermath window, or the join gap between EnsureEncounterAgainst and
        // JoinBattle. The trap is any moment with the encounter open and the party in no map event
        // yet or any more: the join gap, and the inside of `PlayerEncounter.Finish` after
        // `FinalizeEvent` (where #577's reconcile ran, raised by our own army leave). That reads as
        // "no battle anywhere" to every rule below and used to fall through to AttachRequired. A park clears AttachedTo,
        // which pulls an active party off its MapEventSide (MobileParty.SetAttachedToInternal),
        // and "Send troops" then indexes BattleSimulation.SelectedTroops[-1]. The engine owns the
        // party until the encounter closes, exactly as it does in captivity.
        //
        // ORDER IS LOAD-BEARING. Below captivity: vanilla owns a captive's party outright. Above
        // commander fitness: a commander killed in this very battle would otherwise reach the
        // discharge (RestorePresence, LeaveArmy, ClearArmyAttachment) from inside
        // PlayerEncounter.Finish when the re-entrant "army left" edge fires; the discharge waits one
        // tick for the encounter to close. Above the settlement exit so an exit-and-park cannot run
        // either. Keyed on EnlistedBattle, not on the encounter alone: since #510 every settlement
        // placement opens an encounter deliberately, so an open encounter while Attached is ordinary.
        // The reconciler's BreakStaleBattleLatch runs BEFORE this assessment and stays the only
        // deliberate exit from the shape (#551).
        if (state == EnlistmentState.EnlistedBattle && player.HasPlayerEncounter)
            return new AttachmentAssessment(AttachmentStatus.Blocked, AttachmentBlockReason.BattleEncounterOpen);

        if (commander == null || !commander.IsFit)
        {
            return new AttachmentAssessment(AttachmentStatus.Blocked, AttachmentBlockReason.CommanderPartyMissing);
        }

        var playerSettlement = player.SettlementId;
        var commanderSettlement = commander.PartyIsInSettlement ? commander.SettlementId : null;
        var playerIsSomewhere = !string.IsNullOrEmpty(playerSettlement);
        var sameSettlement = playerIsSomewhere
            && !string.IsNullOrEmpty(commanderSettlement)
            && string.Equals(playerSettlement, commanderSettlement, System.StringComparison.Ordinal);

        // ORDER IS LOAD-BEARING: above the battle branch, deliberately. Joining a map event while
        // CurrentSettlement still points at some OTHER settlement puts the party in two places at
        // once, and MapEvent.AddInvolvedPartyInternal rewrites a siege ASSAULT to SiegeOutside off
        // that field for a joining defender — turning an assault on the walls into a field fight
        // for every participant. Being inside the settlement the commander is defending is the
        // CORRECT state and is exempt; being inside a different one is not.
        // SHORE LEAVE SUSPENDS THE EXIT SWEEP, and this clause is the whole of #512. Without the
        // `!onTownLeave` term the reconciler drags the player out of the town the moment the
        // commander walks out of it, so a pass lasted about two real seconds at wait-menu speed and
        // the feature never once did what it promised. The pass ends when the PLAYER leaves the
        // settlement, which TownLeavePolicy.ShouldRevokeLeave already implements correctly.
        //
        // ORDERING, both halves load-bearing and both pinned by tests:
        //   - This sits BELOW the commander-fitness block above, so a dead or captured commander
        //     still reaches Blocked. A pass must never outrank losing your commander.
        //   - It sits ABOVE the battle branch for the reason the original comment gives, and the
        //     `onTownLeave` term does not change that: falling through on a pass reaches
        //     PartyIsInMapEvent next, so a commander battle still raises BattleJoinRequired. A
        //     soldier on leave is still enlisted.
        if (playerIsSomewhere && !sameSettlement && !onTownLeave)
            return new AttachmentAssessment(AttachmentStatus.SettlementExitRequired);

        // #831: a raid, forced supplies or forced volunteers the commander is running is not a battle
        // to join, so it falls through to the march rules (no BattleJoinRequired, no retry budget).
        // "No pending flag" holds for Assess and the pump; OnPartyJoinedRunningMapEvent still arms
        // PendingCommanderAttachment when the commander starts a raid, and that flag is inert because
        // its only reader sits behind the joinable gate (ServiceMaintenanceService.TryRequestBattleJoin);
        // that holds only while the raid stays uncontested, since a relief lord (#954) opens the gate.
        // On the defender side a raid is a real fight and still joins.
        if (VillageActionJoinPolicy.IsJoinableBattle(
                commander.PartyIsInMapEvent, commander.PartyIsRaiding))
        {
            // Same-event verification is the battle service's job; here "player is in some
            // map event" while the commander fights means there is nothing to attach.
            return player.IsInMapEvent
                ? new AttachmentAssessment(AttachmentStatus.Attached)
                : new AttachmentAssessment(AttachmentStatus.BattleJoinRequired);
        }

        // This verdict also covers the commander's own raid (#831) when the player is in some other map
        // event; the reconciler takes no action on it (EnlistmentReconciler, PlayerInForeignMapEvent case).
        if (player.IsInMapEvent)
            return new AttachmentAssessment(AttachmentStatus.Blocked, AttachmentBlockReason.PlayerInForeignMapEvent);

        // Already inside with him: correct, and NOT parked — the party is deliberately active and
        // visible, pinned to the gate. Returning AttachRequired here would re-park the player back
        // outside every hour, which is the same "standing at the gate" bug with extra steps.
        if (sameSettlement)
            return new AttachmentAssessment(AttachmentStatus.Attached);

        // On a pass and standing in a settlement: stay. Reached only when the commander is
        // somewhere else entirely, since sameSettlement returned Attached just above. Placed here
        // rather than earlier so every fitness and battle rule got its say first.
        if (onTownLeave && playerIsSomewhere)
            return new AttachmentAssessment(AttachmentStatus.Attached);

        // A pass still held out here is one the player has already walked out of, and the pump
        // has not revoked yet: vanilla's town "Leave" stops time, and the hourly reconcile can run
        // before the pump's next expensive pass. Following now would put the player back inside
        // with the pass held, and ShouldRevokeLeave only revokes for a player outside, so the pass
        // branch above would keep him in that town after the column marches, until a battle
        // changes the state. Park instead; the pump revokes the pass, and the next pass follows.
        if (!string.IsNullOrEmpty(commanderSettlement) && !onTownLeave)
            return new AttachmentAssessment(AttachmentStatus.SettlementFollowRequired);

        return player.LooksParked
            ? new AttachmentAssessment(AttachmentStatus.Attached)
            : new AttachmentAssessment(AttachmentStatus.AttachRequired);
    }

    public PlayerPresenceSnapshot GetPresence(string commanderHeroId = null) => _attachment.GetPresence(commanderHeroId);

    public bool EnsureParked(string commanderHeroId) => _attachment.ParkNear(commanderHeroId);

    public bool SyncPosition(string commanderHeroId) => _attachment.SyncPositionTo(commanderHeroId);

    public bool RestorePresence() => _attachment.RestorePresence();

    public bool SyncPositionCached(string commanderHeroId, string expectedCommanderPartyId) =>
        _attachment.SyncPositionCached(commanderHeroId, expectedCommanderPartyId);

    public PlayerPresenceFlags GetPresenceFlags() => _attachment.GetPresenceFlags();

    public bool ClearArmyAttachment() => _attachment.ClearArmyAttachment();

    /// <summary>
    /// ONE transaction, never separable: restore presence, move in, then assert the wait menu.
    /// A settlement placement WITHOUT the wait menu is the donor's crash state — the player
    /// reaches a vanilla settlement menu with no <c>PlayerEncounter</c>, and
    /// <c>game_menu_settlement_wait_on_init</c> opens by dereferencing
    /// <c>PlayerEncounter.EncounterSettlement</c>. Any step failing rolls the move back out.
    /// </summary>
    public bool FollowCommanderIntoSettlement(string commanderHeroId, string settlementId)
    {
        if (string.IsNullOrEmpty(settlementId))
            return false;

        // The engine skips inactive parties in settlement placement, so presence comes first —
        // the same ordering the battle path needs, for the same reason.
        if (!_attachment.RestorePresence())
        {
            _logger?.LogError($"[EnlistDiag] FOLLOW into '{settlementId}' aborted — could not restore presence first");
            return false;
        }

        if (!_attachment.MoveIntoSettlement(settlementId))
        {
            _logger?.LogError($"[EnlistDiag] FOLLOW into '{settlementId}' failed — re-parking outside instead");
            _attachment.ParkNear(commanderHeroId);
            return false;
        }

        if (!_gameMenu.EnsureMenuOpen(EnlistmentMenuService.ServiceWaitMenuId))
        {
            // MANDATORY rollback. Inside a settlement with no menu of ours is exactly the state
            // that crashes on the next vanilla settlement-menu init.
            _logger?.LogError($"[EnlistDiag] FOLLOW into '{settlementId}' could not open the service menu — leaving rather than sitting in a settlement with no menu");
            _attachment.LeaveSettlement();
            _attachment.ParkNear(commanderHeroId);
            return false;
        }

        _logger?.LogInfo($"[EnlistDiag] FOLLOW: entered '{settlementId}' with the commander's column");

        // AFTER the transaction has fully landed, never before: a listener will put a modal in
        // front of the player, and doing that mid-placement would pause the game over a
        // half-configured state. Subscriber throws are swallowed for the same reason the discharge
        // pipeline swallows its own: the placement has already succeeded and must report so.
        try
        {
            ColumnEnteredSettlement?.Invoke(settlementId);
        }
        catch (System.Exception ex)
        {
            _logger?.LogError($"[EnlistDiag] ColumnEnteredSettlement subscriber threw for '{settlementId}': {ex.Message}");
        }

        return true;
    }

    /// <summary>
    /// Leave a settlement the commander is not in, and go back to following. Runs before any
    /// battle join — see <see cref="AttachmentStatus.SettlementExitRequired"/>.
    /// </summary>
    public bool ExitSettlementForService(string commanderHeroId)
    {
        if (!_attachment.LeaveSettlement())
        {
            _logger?.LogError("[EnlistDiag] EXIT failed — the player is stuck inside a settlement the commander has left");
            return false;
        }

        _settlementEntryHours = null;
        _logger?.LogInfo("[EnlistDiag] EXIT: left the settlement to rejoin the column");

        // The stop is over once the player is out, whatever the re-park below does. A subscriber
        // throw is swallowed for the same reason as ColumnEnteredSettlement's: the exit has landed.
        try
        {
            ColumnLeftSettlement?.Invoke();
        }
        catch (System.Exception ex)
        {
            _logger?.LogError($"[EnlistDiag] ColumnLeftSettlement subscriber threw: {ex.Message}");
        }

        return _attachment.ParkNear(commanderHeroId);
    }
}
