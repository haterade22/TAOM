using System.Collections.Generic;
using TAOM.Features.CombatMechanics.Domain;

namespace TAOM.Features.CombatMechanics;

/// <summary>
/// Troll Strikes: a listed troll's weapon blows cannot be blocked, sweep through several enemies, deal a fixed damage and
/// send them flying. Every verdict only adds: null or false leaves the hit to the rules that were there before.
/// </summary>
public interface ITrollStrikeService
{
    /// <summary>True when the feature is on and the Monster is a listed troll.</summary>
    bool Applies(string? attackerMonsterId);

    /// <summary>True when a listed troll's attack crushes through every block, shields included.</summary>
    bool CrushesEveryBlock(string? attackerMonsterId);

    /// <summary>
    /// The momentum left after this call, or null when the rule does not own it. On the crush-through call the momentum is
    /// scaled by the shield or weapon crush multiplier and the crushed block is remembered; after a hit it is the swing's
    /// momentum times the carry factor, or 0 once the swing has struck its target cap; a blocked collision of a swing that
    /// crushed a block hands the momentum on unchanged.
    /// </summary>
    float? CalculateMomentum(in TrollStrikeMomentumContext context, float originalMomentum);

    /// <summary>
    /// True when the weapon passes on: a sweep hit that did damage and left momentum, or (<paramref name="crushedBlock"/>)
    /// the blocked collision of a block the troll crushed.
    /// </summary>
    bool ShouldSliceThrough(string? attackerMonsterId, float momentumRemaining, bool isColliderAgent, bool blockedByShield, int inflictedDamage, bool crushedBlock = false);

    /// <summary>
    /// The damage of a listed troll's strike on a body: the rolled fixed damage, the shield bearer's share of it when the swing
    /// just crushed his shield, 0 for a man the follow-through already struck in this swing, else <paramref name="damage"/> unchanged.
    /// </summary>
    float StrikeDamage(in TrollStrikeDamageContext context, float damage);

    /// <summary>The damage a shield takes from a listed troll's strike: at least the configured share of its full hit points.</summary>
    float ShieldDamage(string? attackerMonsterId, float engineDamage, int shieldMaxHitPoints);

    /// <summary>True when the blow throws the victim back; null when the rule has no opinion.</summary>
    bool? DecideKnockBack(in TrollStrikeBlowContext context);

    /// <summary>True when the blow floors the victim; null when the rule has no opinion.</summary>
    bool? DecideKnockDown(in TrollStrikeBlowContext context);

    /// <summary>True when the blow unhorses a rider; null when the rule has no opinion.</summary>
    bool? DecideDismount(in TrollStrikeBlowContext context);

    /// <summary>True when the mission side plays the fall or the knock-back on a thrown man itself (<c>throwAnimation</c>).</summary>
    bool PlaysThrowAnimation { get; }

    /// <summary>
    /// Moves every throw the knock-back and knockdown verdicts granted since the last call into <paramref name="taken"/>. The
    /// caller plays the reaction on the men who are still standing. Main thread, once a mission tick.
    /// </summary>
    void TakeThrows(List<TrollThrowRequest> taken);

    /// <summary>
    /// Moves every crushed block that is due at <paramref name="now"/> into <paramref name="due"/> and forgets it; the caller
    /// registers the blows. Main thread, once a mission tick.
    /// </summary>
    void TakeDueFollowThroughs(float now, List<TrollFollowThrough> due);

    /// <summary>The damage of a follow-through blow, after the victim race's damage-taken row.</summary>
    int FollowThroughDamage(bool shield, float roll, int? victimRaceId);

    /// <summary>True when a follow-through blow of that damage floors the victim: never a shield bearer (by default) nor an immune Monster.</summary>
    bool FollowThroughFloors(bool shield, string? victimMonsterId, int damage, int? victimRaceId);

    /// <summary>True when the victim's Monster is never thrown by a troll.</summary>
    bool IsThrowImmune(string? victimMonsterId);

    /// <summary>Drops every remembered block and blow; agent objects must not outlive the mission.</summary>
    void Reset();
}
