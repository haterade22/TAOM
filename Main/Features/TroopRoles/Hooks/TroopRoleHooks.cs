using System;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// What the shared models, and Stamina, ask of the troop roles, one call per seam so each model body stays a one-line
/// delegate (gamemodels.md rule 4). The engine calls these from any thread. Until TroopRolesModule sets <see cref="Runtime"/>,
/// and while no mission has opened the gate, a call costs one static read and one volatile flag and answers the input
/// unchanged (<see cref="TroopRoleProfile.None"/> for a profile). A hot path takes no settings read and logs nothing; while the gate
/// is open it adds one Interlocked count per event to <see cref="TroopRoleTelemetry"/>, which the mission end turns into the check lines.
/// The damage hooks read the engine's blow, decline the blows no trait covers (a shield-blocked blow, a fall, and a horse
/// charge for every trait but a war machine's ram, which ScaleDamage asks first: RamCharge), and leave the arithmetic to <see cref="TroopRoleService"/>. Blows written outside the damage model
/// (DamageCalculated set by a creature attack, a ford, Long Defeat or a cheat) never reach these hooks outside a Fords of War match, where FordsScriptedBlows sends them through the model; a war beast's trample asks <see cref="TrampleCharge"/> itself.
/// </summary>
public static partial class TroopRoleHooks
{
    internal static TroopRoleRuntime? Runtime { get; set; }

    public static TroopRoleProfile ProfileOf(BasicCharacterObject? character)
    {
        var runtime = Runtime;
        return runtime == null || !runtime.Live ? TroopRoleProfile.None : runtime.ProfileOf(character);
    }

    /// <summary>
    /// The stamina multipliers of a troop's role, for Stamina's enrolment of a soldier (<c>StaminaHooks.RoleMultipliers</c>):
    /// null while the gate is closed, for a troop with no stamina trait and for a character that is not there.
    /// </summary>
    public static (float pool, float regen)? StaminaOf(BasicCharacterObject? character)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live)
            return null;
        var stamina = runtime.ProfileOf(character).Traits.Stamina;
        return stamina == null ? ((float pool, float regen)?)null : (stamina.Pool, stamina.Regen);
    }

    /// <summary>
    /// ApplyDamageAmplifications: charge impact, bonus against the victim, might, the victim's weakness and resist, on a blow that did damage to an agent.
    /// A profile that has a dynamic rule (#1652 slice 3) has the rule's inputs read from the blow's AttackInformation, with no native call and no
    /// scan; every other profile takes the slice 1 path, after one flag test. An attacker of a culture whose rage holds (#1652 slice 6, <see cref="RageOf"/>)
    /// adds the rage's percent to his might; the profile of any other culture pays one reference test for it. A melee or charge aura in reach of the attacker
    /// (#1652 slice 7, <see cref="AuraBoostsOf"/>) adds its percent too: one bool test per kind while no aura source of that kind exists, a few array reads otherwise.
    /// A weapon's bane against the victim's race (#1652 slice 8, <see cref="BaneOf"/>) is one more factor: one bool test while the data has no bane rule.
    /// A still spearman's set spear and a reach's non-tip percent (#1652 slice 10, <c>BlowOf</c>) are two more factors in the service, read from the same blow; a profile with neither pays nothing.
    /// A horse charge takes its own branch (#1670 slice 3, <see cref="RamCharge"/>) before the decline, which still holds it for every other trait. A missile at a mount reads the
    /// mount's rider's profile before the early return, because it takes the weakness of his animals even when no other trait is in play; a melee blow reads it after. The
    /// mount's own item is read (review L5-1) only when the victim is a mount whose rider has a weakness: the weakness is a war machine's mount's, never a plain horse's.
    /// </summary>
    public static float ScaleDamage(in AttackInformation attack, in AttackCollisionData collision, float damage)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live)
            return damage;
        runtime.Telemetry.CountCall();
        if (collision.IsHorseCharge)
            return RamCharge(runtime, in attack, in collision, damage);
        if (attack.IsVictimAgentNull || Declined(in collision))
            return damage;
        var attackerProfile = runtime.ProfileOf(AttackerCharacter(in attack));
        var attacker = attackerProfile.Traits;
        if (attacker.Reach != null)
            NoteReachThrust(runtime, attacker, in attack, in collision, WeaponBitOf(in attack));
        var victimProfile = attack.IsVictimAgentMount ? TroopRoleProfile.None : runtime.ProfileOf(attack.VictimAgentCharacter);
        var victim = victimProfile.Traits;
        var beastProfile = attack.IsVictimAgentMount && collision.IsMissile ? runtime.ProfileOf(attack.VictimRiderAgentCharacter) : victimProfile;
        var warMachine = attack.IsVictimAgentMount && collision.IsMissile && beastProfile.Traits.MountWeaknessPercent > 0f && runtime.IsWarMachineMount(attack.VictimAgent);
        var mountWeak = runtime.Service.MountWeaknessPercent(beastProfile.Traits, attack.IsVictimAgentMount, collision.IsMissile, warMachine);
        var rage = RageOf(runtime, attackerProfile.Sway, in attack, in collision);
        AuraBoostsOf(runtime, in attack, out var auraMelee, out var auraCharge);
        var bane = BaneOf(runtime, in attack);
        var unsteady = UnsteadyMeleeOf(runtime, in attack, in collision);
        if (!attacker.HasAttackerTraits && !victim.HasVictimTraits && rage == 0f && auraMelee == 0f && bane == 0f && mountWeak == 0f)
            return ApplyUnsteadyDamage(runtime, damage, unsteady, Landed(in collision));
        if (attack.IsVictimAgentMount && !collision.IsMissile)
            beastProfile = runtime.ProfileOf(attack.VictimRiderAgentCharacter);
        var blow = BlowOf(in attack, in collision, WeaponBitOf(in attack), beastProfile.Function == TroopRoleFunction.Beast);
        DamageRules applied;
        float scaled;
        if (attacker.HasDynamic || victim.HasDynamic)
        {
            var attackerInputs = attacker.HasDynamic ? AttackerInputs(runtime, in attack, in blow) : default;
            var victimInputs = victim.HasDynamic ? VictimInputs(runtime, in attack) : default;
            scaled = runtime.Service.ScaleDamage(attacker, victim, in blow, in attackerInputs, in victimInputs, damage, out applied, rage, auraMelee, auraCharge, bane, mountWeak);
        }
        else
        {
            scaled = runtime.Service.ScaleDamage(attacker, victim, in blow, damage, out applied, rage, auraMelee, auraCharge, bane, mountWeak);
        }
        var landed = Landed(in collision);
        if (landed)
            runtime.Telemetry.CountBlow(applied, scaled != damage);
        return ApplyUnsteadyDamage(runtime, scaled, unsteady, landed);
    }

    /// <summary>
    /// The attacker's inputs for his dynamic rules, all from the blow: his team (a mount has none, so a mount's blow takes its rider's formation's
    /// team), his formation, his speed as <see cref="BlowOf"/> reads it, and his hit point rate. The rate in the blow is the mount's own when
    /// a horse strikes, so it is left unread then and a health rule does not hold.
    /// </summary>
    private static DynamicInputs AttackerInputs(TroopRoleRuntime runtime, in AttackInformation attack, in TroopBlow blow)
    {
        var team = attack.IsAttackerAgentMount ? attack.AttackerFormation?.Team : attack.AttackerAgent?.Team;
        return InputsFor(runtime, team?.TeamIndex ?? -1, FormationOf(attack.AttackerFormation), blow.AttackerSpeed,
            attack.IsAttackerAgentMount ? float.NaN : attack.AttackerHitPointRate);
    }

    /// <summary>The victim's inputs for his dynamic rules, from the blow. The victim is never a mount here: a mount takes no resist.</summary>
    private static DynamicInputs VictimInputs(TroopRoleRuntime runtime, in AttackInformation attack)
    {
        var velocity = attack.VictimAgentMovementVelocity;
        return InputsFor(runtime, attack.VictimAgent?.Team?.TeamIndex ?? -1, FormationOf(attack.VictimFormation),
            attack.DoesVictimHaveMountAgent ? Math.Abs(velocity.y) : velocity.Length, attack.VictimHitPointRate);
    }

    /// <summary>The team's row of the board joined to what was read of the troop. A team index of -1 (no team) or one the board has no row for is the unknown team.</summary>
    internal static DynamicInputs InputsFor(TroopRoleRuntime runtime, int teamIndex, in FormationReading formation, float speed, float healthRate) =>
        new DynamicInputs(runtime.Board.Read(teamIndex), formation, speed, healthRate);

    /// <summary>A formation's shield wall flag, its braced flag (a square or a circle) and its unit count: two managed reads, no allocation.</summary>
    private static FormationReading FormationOf(Formation? formation) =>
        formation == null
            ? default
            : ReadingOf(formation.ArrangementOrder.OrderEnum, formation.CountOfUnits);

    private static FormationReading ReadingOf(ArrangementOrder.ArrangementOrderEnum arrangement, int count) =>
        new FormationReading(true, arrangement == ArrangementOrder.ArrangementOrderEnum.ShieldWall, count,
            arrangement == ArrangementOrder.ArrangementOrderEnum.Square || arrangement == ArrangementOrder.ArrangementOrderEnum.Circle);

    /// <summary>
    /// CanPanicDueToMorale of both TAOM morale models (#1652 slice 3, Last Stand): true when the troop's profile holds nerve now. The engine asks
    /// it from CommonAIComponent.OnTickParallel, on a worker thread, only while the agent's morale is under 0.01 and he is not retreating, so a
    /// troop with no nerve trait costs one flag test and nothing else. The answer is read from the agent's profile, team, formation and, for a
    /// rule that asks it, his speed; nothing is written but the interlocked count of true answers. Dynamic rules read the team board.
    /// </summary>
    public static bool HoldsNerve(Agent? agent)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || agent == null)
            return false;
        if (IsFearless(agent))
        {
            runtime.Telemetry.CountNerve();
            return true;
        }
        var traits = runtime.ProfileOf(agent.Character).Traits;
        if (!traits.CanHoldNerve)
            return false;
        var inputs = traits.HoldsNerve ? default : NerveInputs(runtime, traits, agent);
        return Nerve(runtime, traits, in inputs);
    }

    /// <summary>The agent's inputs for a dynamic nerve rule. The native speed is read only when a rule of the profile asks for it.</summary>
    private static DynamicInputs NerveInputs(TroopRoleRuntime runtime, TroopTraits traits, Agent agent)
    {
        var speed = (traits.DynamicNeeds & DynamicNeeds.Speed) != 0 ? SpeedOf(agent) : float.NaN;
        var health = agent.HealthLimit > 0f ? agent.Health / agent.HealthLimit : float.NaN;
        return InputsFor(runtime, agent.Team?.TeamIndex ?? -1, FormationOf(agent.Formation), speed, health);
    }

    /// <summary>The service's answer, with the count of the true ones.</summary>
    internal static bool Nerve(TroopRoleRuntime runtime, TroopTraits traits, in DynamicInputs inputs)
    {
        var held = runtime.Service.HoldsNerve(traits, in inputs);
        if (held)
            runtime.Telemetry.CountNerve();
        return held;
    }

    /// <summary>
    /// DecideAgentKnockedDownByBlow: a charging soldier's melee blow, true or no opinion. The engine also asks it from
    /// Mission.ChargeDamageCallback (Mission.cs:6122), for any victim; that call carries a horse charge, which is declined
    /// (<c>AttackCollisionData.IsHorseCharge</c> is a charge velocity above zero), so a mount attacker never knocks down and
    /// a mount's rider stands for it.
    /// A blow already shrugged off is not knocked down, and neither is one that did no damage (5 of 137 asks in run 20261129-164947; the same run
    /// showed that the engine never asks about a parried or blocked blow). The victim's knockdown resist lowers the chance, because a true answer here comes before the
    /// engine's rule that reads his resistance.
    /// </summary>
    public static bool? ChargeKnockdown(Agent? attackerAgent, Agent? victimAgent, in AttackCollisionData collision, in Blow blow)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || attackerAgent == null || collision.IsMissile || Declined(in collision)
            || (blow.BlowFlag & BlowFlags.ShrugOff) != 0 || blow.InflictedDamage <= 0)
            return null;
        var soldier = attackerAgent.IsMount ? attackerAgent.RiderAgent : attackerAgent;
        var traits = runtime.ProfileOf(soldier?.Character).Traits;
        if (!runtime.Service.CanKnockDown(traits))
            return null;
        var resist = runtime.ProfileOf(victimAgent?.Character).Traits.ShockResist;
        var knockedDown = runtime.Service.ChargeKnockdown(traits, SpeedOf(soldier!), MBRandom.RandomFloat, resist?.KnockdownPercent ?? 0f);
        runtime.Telemetry.CountKnockdownRoll(knockedDown == true);
        return knockedDown;
    }

    /// <summary>IsDamageIgnored: a missile at a victim on foot, with a shield in his hand and a ward chance. The roll is drawn only then.</summary>
    public static bool WardsMissile(in AttackInformation attack, in AttackCollisionData collision)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || !collision.IsMissile || attack.IsVictimAgentNull || attack.IsVictimAgentMount || Declined(in collision))
            return false;
        var victim = runtime.ProfileOf(attack.VictimAgentCharacter).Traits;
        if (!(victim.MissileWardChance > 0f))
            return false;
        var shield = attack.VictimShield;
        var shieldInHand = !shield.IsEmpty && shield.CurrentUsageItem.IsShield;
        var warded = runtime.Service.WardsMissile(victim, shieldInHand, MBRandom.RandomFloat);
        if (shieldInHand)
            runtime.Telemetry.CountWardRoll(warded);
        return warded;
    }

    /// <summary>CalculateAdjustedArmorForBlow: the armour the blow meets, less the attacker's piercing share. The engine hands over the attacker's own character, null for a mount.</summary>
    public static float PierceArmor(BasicCharacterObject? attackerCharacter, float armor)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live)
            return armor;
        var pierced = runtime.Service.PierceArmor(runtime.ProfileOf(attackerCharacter).Traits, armor);
        if (pierced < armor)
            runtime.Telemetry.CountPierced();
        return pierced;
    }

    private static bool Declined(in AttackCollisionData collision) =>
        collision.AttackBlockedWithShield || collision.IsFallDamage || collision.IsHorseCharge;

    /// <summary>
    /// Whether a damage call is one the counts take (#1735): a missile, or a melee call that struck an agent. A crush-through contact that touches no agent
    /// asks the damage model (v1.5.7 Mission.cs:5387) and makes no blow (5422); in the troll battles of 2026-12-04 each such call carried
    /// <c>CombatCollisionResult.None</c>. Such a call still scales but is not counted. The collision result of a missile is not read: it is counted as before.
    /// </summary>
    internal static bool Landed(in AttackCollisionData collision) =>
        collision.IsMissile || collision.CollisionResult == CombatCollisionResult.StrikeAgent;

    /// <summary>The engine's own pairing, as CustomAgentApplyDamageModel reads it: a mount's blow is its rider's.</summary>
    private static BasicCharacterObject? AttackerCharacter(in AttackInformation attack) =>
        attack.IsAttackerAgentMount ? attack.AttackerRiderAgentCharacter : attack.AttackerAgentCharacter;

    /// <summary>The attacker's weapon class as its bit, zero for a bare hand.</summary>
    private static ulong WeaponBitOf(in AttackInformation attack)
    {
        var usage = attack.AttackerWeapon.CurrentUsageItem;
        return usage == null ? 0UL : 1UL << (int)usage.WeaponClass;
    }

    /// <summary>
    /// The blow as the damage arithmetic reads it, from the attack information alone. The victim's speed is the forward part of <c>AttackInformation.VictimAgentMovementVelocity</c>, which is the
    /// <c>MovementVelocity</c> of the agent hit (AttackInformation.cs:281): the rider's own field for a man on a horse, the horse's for a hit on the horse. The engine reads the <c>y</c> of a rider's as his
    /// speed along the mount's heading (MissionCombatMechanicsHelper.cs:410). The non-tip thrust is the engine's own case (MissionCombatMechanicsHelper.cs:687-695): not a hit with another bone, a
    /// thrust that missed with the tip, and (declined above) not blocked by a shield. No native call.
    /// </summary>
    internal static TroopBlow BlowOf(in AttackInformation attack, in AttackCollisionData collision, ulong weaponClassBit, bool victimIsBeast = false)
    {
        var velocity = attack.AttackerAgentMovementVelocity;
        var victim = attack.VictimAgentCharacter;
        var thrust = !collision.IsMissile && collision.StrikeType == (int)StrikeType.Thrust;
        return new TroopBlow(
            attackerSpeed: attack.DoesAttackerHaveMountAgent ? Math.Abs(velocity.y) : velocity.Length,
            melee: !collision.IsMissile,
            victimMounted: attack.IsVictimAgentMount || attack.DoesVictimHaveMountAgent,
            victimIsMount: attack.IsVictimAgentMount,
            victimRaceId: victim == null ? -1 : victim.Race,
            weaponClassBit: weaponClassBit,
            thrust: thrust,
            damageType: collision.DamageType,
            attackerMounted: attack.DoesAttackerHaveMountAgent,
            victimSpeed: attack.VictimAgentMovementVelocity.y,
            nonTipThrust: thrust && !collision.ThrustTipHit && !MissionCombatMechanicsHelper.IsCollisionBoneDifferentThanWeaponAttachBone(in collision, attack.WeaponAttachBoneIndex),
            victimIsBeast: victimIsBeast);
    }

    /// <summary>The same reading as <see cref="BlowOf"/> takes from the attack information, taken from the agent: a rider's forward speed, a man on foot's speed.</summary>
    private static float SpeedOf(Agent soldier)
    {
        var velocity = soldier.MovementVelocity;
        return soldier.HasMount ? Math.Abs(velocity.y) : velocity.Length;
    }
}
