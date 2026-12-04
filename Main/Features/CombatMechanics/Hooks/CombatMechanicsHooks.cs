using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TAOM.Features.CareerSystem.Abilities;
using TAOM.Features.CareerSystem.Hooks;
using TAOM.Features.CombatMechanics.Domain;
using TAOM.Features.RaceAbilities.Hooks;

namespace TAOM.Features.CombatMechanics.Hooks;

/// <summary>
/// What the damage models (<c>TaomCombatMechanicsModel</c> in the campaign, <c>TaomCustomBattleDamageModel</c> in Custom Battle) ask of the six combat services, one call per seam so
/// each override there stays base plus a delegate (gamemodels.md rule 4; ADR-002's 150 lines, #737). Each method turns the
/// engine's arguments into the primitives or context its service takes and returns the service's answer; the model keeps
/// the order the features run in. Three gates live here rather than in a service: <see cref="ChargeKnockdown"/> and
/// <see cref="ShieldBashKnockdown"/> each decline a hit that is not their kind before they build a context, and
/// <see cref="HorseChargePenetration"/> applies the charge toggle to the engine's own fall-through. Troll Strikes (2026-11-23) added
/// a seventh service and one more gate, in <see cref="RaceDamageTaken"/>: a hit a shield stopped keeps its damage. The services keep every
/// other decision, the NaN gates included. Like the model it came from, it holds only the service references and a read-only
/// enum-name cache.
/// </summary>
public sealed class CombatMechanicsHooks
{
    // Enum-name cache: WeaponClass.ToString() allocates per call and the missile-flag /
    // shield-damage paths run per missile hit (Mission.MissileHitCallback) / per shield hit.
    private static readonly Dictionary<WeaponClass, string> WeaponClassNames = BuildWeaponClassNames();

    private readonly ICrushThroughService _crushThroughService;
    private readonly IChargeKnockdownService _chargeKnockdownService;
    private readonly ICreatureCombatService _creatureCombatService;
    private readonly IShieldPenetrationService _shieldPenetrationService;
    private readonly IShieldBashKnockdownService _shieldBashKnockdownService;
    private readonly ICareerAgentStatService _careerAgentStatService;
    private readonly ICombatMechanicsSettingsProvider _settingsProvider;
    private readonly ICleavingBlowService _cleavingBlowService;
    private readonly TAOM.Features.BlowDiagnostics.IBlowDiagnosticService _blowDiagnostics;
    private readonly ITrollStrikeService _trollStrikeService;
    private readonly IRaceCombatModifiersResolver _raceModifiers;

    public CombatMechanicsHooks(
        ICrushThroughService crushThroughService,
        IChargeKnockdownService chargeKnockdownService,
        ICreatureCombatService creatureCombatService,
        IShieldPenetrationService shieldPenetrationService,
        IShieldBashKnockdownService shieldBashKnockdownService,
        ICareerAgentStatService careerAgentStatService,
        ICombatMechanicsSettingsProvider settingsProvider,
        ICleavingBlowService cleavingBlowService,
        TAOM.Features.BlowDiagnostics.IBlowDiagnosticService blowDiagnostics,
        ITrollStrikeService trollStrikeService,
        IRaceCombatModifiersResolver raceModifiers)
    {
        _crushThroughService = crushThroughService;
        _chargeKnockdownService = chargeKnockdownService;
        _creatureCombatService = creatureCombatService;
        _shieldPenetrationService = shieldPenetrationService;
        _shieldBashKnockdownService = shieldBashKnockdownService;
        _careerAgentStatService = careerAgentStatService;
        _settingsProvider = settingsProvider;
        _cleavingBlowService = cleavingBlowService;
        _blowDiagnostics = blowDiagnostics;
        _trollStrikeService = trollStrikeService;
        _raceModifiers = raceModifiers;
    }

    // The crush context (two skill lookups and a roll) is built only when the model asks, after RaceAbilityHooks and frenzy.
    public bool? CrushThrough(Agent attackerAgent, Agent defenderAgent, float totalAttackEnergy, Agent.UsageDirection attackDirection, StrikeType strikeType, WeaponComponentData defendItem, bool isPassiveUsageHit)
        => _crushThroughService.DecideCrushThrough(BuildCrushThroughContext(attackerAgent, defenderAgent, totalAttackEnergy, attackDirection, strikeType, defendItem, isPassiveUsageHit));

    public float? CleaveMomentum(Agent attacker, float originalMomentum, in AttackCollisionData collisionData)
        => _creatureCombatService.CalculateCleaveMomentum(attacker?.Monster?.StringId, originalMomentum, collisionData.IsColliderAgent);

    /// <summary>
    /// The creature cleave's forced slice-through, or a Troll Strikes sweep's. A troll's weapon also passes the blocked collision
    /// of a block it crushed (the blow carries the engine's CrushThrough flag, Mission.cs:5604): the engine's own answer for a
    /// blocked collision is Bounced (MissionCombatMechanicsHelper.cs:126-130), which would end the swing on the crushed block.
    /// </summary>
    public MeleeCollisionReaction CollisionReaction(Agent attacker, float momentumRemaining, in Blow registeredBlow, in AttackCollisionData collisionData, MeleeCollisionReaction colReaction)
        => _creatureCombatService.ShouldForceSliceThrough(attacker?.Monster?.StringId, momentumRemaining, collisionData.IsColliderAgent, collisionData.InflictedDamage)
           || _trollStrikeService.ShouldSliceThrough(attacker?.Monster?.StringId, momentumRemaining, collisionData.IsColliderAgent, collisionData.AttackBlockedWithShield, collisionData.InflictedDamage,
               crushedBlock: (registeredBlow.BlowFlag & BlowFlags.CrushThrough) != 0 && IsBlockedCollision(in collisionData))
            ? MeleeCollisionReaction.SlicedThrough
            : colReaction;

    private static bool IsBlockedCollision(in AttackCollisionData collisionData)
        => collisionData.CollisionResult == CombatCollisionResult.Blocked || collisionData.CollisionResult == CombatCollisionResult.Parried;

    // Cleaving Blows. The crush call carries a default Blow and keeps vanilla's 0.3. A non-collider, an alternative attack and a
    // hit without damage never qualify, and neither does an attacker whose kind is off (no controller match, the feature off, or
    // an AI swing with the AI switch off): all decline from field and setting reads, before the context's bone lookup, passive
    // attack read and skill reads.
    public float? CleavingBlowMomentum(float originalMomentum, in Blow b, in AttackCollisionData collisionData, Agent attacker, Agent victim, in MissionWeapon attackerWeapon, bool isCrushThrough)
    {
        if (isCrushThrough || attacker == null || !collisionData.IsColliderAgent || collisionData.IsAlternativeAttack || b.InflictedDamage <= 0)
            return null;

        var kind = CleaveKindOf(attacker);
        if (!CleaveKindMayApply(kind))
            return null;

        var context = BuildCleavingBlowContext(kind, in b, in collisionData, attacker, victim, in attackerWeapon);
        // Owed in game: does a kill read the victim's skill as 0 (his weapon already dropped)? The service ignores the skill term on a kill.
        if (context.IsFatal && _blowDiagnostics.IsEnabled)
            _blowDiagnostics.LogCleaveFatalSkill(context.AttackerWeaponSkill, context.VictimWeaponSkill);
        return _cleavingBlowService.CalculateMomentum(in context, originalMomentum);
    }

    public MeleeCollisionReaction CleavingBlowReaction(in Blow registeredBlow, in AttackCollisionData collisionData, Agent attacker, Agent defender, in MissionWeapon attackerWeapon, float momentumRemaining, MeleeCollisionReaction colReaction)
    {
        if (attacker == null || !(momentumRemaining > 0f) || !collisionData.IsColliderAgent || collisionData.IsAlternativeAttack || registeredBlow.InflictedDamage <= 0)
            return colReaction;

        var kind = CleaveKindOf(attacker);
        if (!CleaveKindMayApply(kind))
            return colReaction;

        var context = BuildCleavingBlowContext(kind, in registeredBlow, in collisionData, attacker, defender, in attackerWeapon);
        return _cleavingBlowService.ShouldSliceThrough(in context, momentumRemaining) ? MeleeCollisionReaction.SlicedThrough : colReaction;
    }

    private static CleaveAttackerKind CleaveKindOf(Agent attacker)
        => attacker.IsPlayerControlled ? CleaveAttackerKind.Player
            : attacker.IsAIControlled ? CleaveAttackerKind.Ai : CleaveAttackerKind.None;

    // The two folded settings, read before any context is built. The service checks them again, so this is only the cheap decline.
    internal bool CleaveKindMayApply(CleaveAttackerKind kind)
        => kind == CleaveAttackerKind.Player ? _settingsProvider.CleavingBlowsEnabled
            : kind == CleaveAttackerKind.Ai && _settingsProvider.CleavingBlowsAiEnabled;

    public bool IsUnstoppable(Agent victimAgent, in AttackCollisionData collisionData)
        => _creatureCombatService.IsUnstoppable(victimAgent?.Monster?.StringId, collisionData.InflictedDamage);

    public float StaggerThreshold(Agent defenderAgent, float baseThreshold)
        => _creatureCombatService.ApplyStaggerThresholdMultiplier(GetRaceId(defenderAgent), baseThreshold);

    // Guard keeps the boundary extraction (incl. the stat-model resistance read) off the
    // ordinary melee path: the charge service only owns horse-charge verdicts. IsHorseCharge is
    // ChargeVelocity > 0f, so a NaN velocity is no charge, deliberately: the model routed it so before #737.
    public bool? ChargeKnockdown(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
    {
        if (!collisionData.IsHorseCharge)
            return null;

        var context = BuildChargeKnockdownContext(attackerAgent, victimAgent, in collisionData, in blow);
        return _chargeKnockdownService.DecideChargeKnockdown(in context);
    }

    // Hammerhand (#895). One cost gate: only an alternative attack (a bash or kick) between two characters may reach the two skill
    // reads and the roll. The toggle, the horse charge, the shield class, the humanoid test and the immunity verdict are the
    // service's. Fighters the engine did not give a character (unreachable: the melee callers dereference both) decline.
    public bool? ShieldBashKnockdown(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon)
    {
        if (!collisionData.IsAlternativeAttack || attackerAgent?.Character == null || victimAgent?.Character == null)
            return null;

        var context = BuildShieldBashContext(attackerAgent, victimAgent, in collisionData, attackerWeapon);
        return _shieldBashKnockdownService.Decide(in context);
    }

    // A ranged hero kit (#1361) names its shooters here; HeroAbilitiesModule sets it. Any thread reads it: model methods.
    internal static Func<Agent, bool>? ShooterPiercesShields { get; set; }

    /// <summary>A shield wall's defence against a Branch A horse charge; TroopRolesModule sets it. Any thread reads it: model methods.</summary>
    internal static Func<Agent, Agent, int, bool>? ShieldWallHoldsCharge { get; set; }

    private static readonly Func<object?, object?, int, bool> ShieldWallHoldsChargeAdapter = InvokeShieldWallHoldsCharge;

    private static bool InvokeShieldWallHoldsCharge(object? attacker, object? victim, int combinedWeight) =>
        attacker is Agent charger && victim is Agent target && ShieldWallHoldsCharge?.Invoke(charger, target, combinedWeight) == true;

    // The hero grant comes after the service, so the service's MCM switch (ShieldPenetrationService.cs:51) does not gate
    // it. Only CanPenetrateShield: the arrow passes one shield, never a second body.
    public WeaponFlags PenetrationFlags(Agent? attackerAgent, in MissionWeapon missileWeapon, WeaponFlags missileWeaponFlags)
    {
        var flags = (WeaponFlags)_shieldPenetrationService.ApplyPenetrationFlags(
            missileWeapon.Item?.StringId,
            GetWeaponClassName(missileWeapon.CurrentUsageItem),
            (ulong)missileWeaponFlags);
        return attackerAgent != null && ShooterPiercesShields?.Invoke(attackerAgent) == true
            ? flags | WeaponFlags.CanPenetrateShield
            : flags;
    }

    // With the flag, the engine passes a missile through an unbroken shield only when the final rounded damage is above
    // ShieldPenetrationOffset + ShieldPenetrationFactor x the shield's armour (Mission.cs:5836). That damage is
    // CalculateDamage's result (Mission.cs:6536-6538), and ApplyGeneralDamageModifiers is its last step
    // (AgentApplyDamageModel.cs:18), so a floor placed earlier would be cut by the reductions. The engine calls
    // CalculateDamage, and so this floor, only when its pre-model shield damage is above 0 (Mission.cs:6533-6534). Side
    // effect: the raised damage also wears the shield down, and it often breaks.
    public float ShieldPierceFloor(in AttackInformation attackInformation, in AttackCollisionData collisionData, float damage)
    {
        if (!collisionData.IsMissile || !collisionData.AttackBlockedWithShield)
            return damage;
        var attacker = attackInformation.AttackerAgent;
        if (attacker == null || ShooterPiercesShields?.Invoke(attacker) != true || attackInformation.VictimShield.IsEmpty)
            return damage;
        // TaleWorlds.Core's, the one Mission.cs:5836 reads (the campaign assembly has a type of the same name).
        var parameters = TaleWorlds.Core.ManagedParameters.Instance;
        return ShieldPierceMath.Floor(
            damage,
            parameters.GetManagedParameter(TaleWorlds.Core.ManagedParametersEnum.ShieldPenetrationOffset),
            parameters.GetManagedParameter(TaleWorlds.Core.ManagedParametersEnum.ShieldPenetrationFactor),
            attackInformation.VictimShield.GetGetModifiedArmorForCurrentUsage());
    }

    public float ShieldDamage(in AttackInformation attackInformation, float baseResult)
    {
        var weapon = attackInformation.AttackerWeapon;
        var usage = weapon.CurrentUsageItem;
        float result = _shieldPenetrationService.ApplyRuntimeFlagCorrection(
            weapon.Item?.StringId,
            GetWeaponClassName(usage),
            usage != null && (usage.WeaponFlags & WeaponFlags.CanPenetrateShield) != 0,
            baseResult);
        return TrollShieldDamage(in attackInformation, usage, result);
    }

    /// <summary>
    /// Troll Strikes: a shield that meets a listed troll's melee strike loses at least a share of its full hit points. A thrown
    /// rock arrives with its missile weapon as the attacker's weapon, so it keeps the engine's shield damage.
    /// </summary>
    private float TrollShieldDamage(in AttackInformation attackInformation, WeaponComponentData usage, float shieldDamage)
    {
        var monsterId = attackInformation.AttackerAgent?.Monster?.StringId;
        bool isMelee = usage == null || !(usage.IsConsumable || usage.IsRangedWeapon);
        if (!isMelee || attackInformation.VictimShield.IsEmpty || !_trollStrikeService.Applies(monsterId))
            return shieldDamage;

        float result = _trollStrikeService.ShieldDamage(monsterId, shieldDamage, attackInformation.VictimShield.ModifiedMaxHitPoints);
        if (_blowDiagnostics.IsEnabled)
            _blowDiagnostics.LogTrollStrike($"shield engine={shieldDamage:0.#} final={result:0.#} hp={attackInformation.VictimShield.HitPoints}/{attackInformation.VictimShield.ModifiedMaxHitPoints}");
        return result;
    }

    // The charge penetration for the engine's own Branch-B-style fall-through: the same
    // ChargeHorsePenetration getter ChargeKnockdownService's Branch B reads, so both use one number
    // (default 0.4 = vanilla SandBox). Gated so a tuned value doesn't survive the feature being toggled
    // off: "master off = exactly pre-feature behavior" (ChargeKnockdownEnabled folds the master).
    // Null when off, so the model asks base for vanilla's own value.
    public float? HorseChargePenetration()
        => _settingsProvider.ChargeKnockdownEnabled
            ? _settingsProvider.ChargeHorsePenetration
            : null;

    /// <summary>
    /// Troll Strikes: declines on the attacker's Monster id before any context is built. The engine's crush-through call
    /// carries a default Blow (Mission.cs:5381, v1.5.7), so what the defender blocks with is read off him.
    /// </summary>
    public float? TrollStrikeMomentum(float originalMomentum, in Blow b, in AttackCollisionData collisionData, Agent attacker, Agent victim, bool isCrushThrough)
    {
        var monsterId = attacker?.Monster?.StringId;
        if (!_trollStrikeService.Applies(monsterId))
            return null;

        var context = new TrollStrikeMomentumContext(
            attackerIdentity: attacker,
            attackerMonsterId: monsterId,
            isCrushThrough: isCrushThrough,
            defendItemIsShield: isCrushThrough && WieldsShield(victim),
            isColliderAgent: collisionData.IsColliderAgent,
            isAlternativeAttack: collisionData.IsAlternativeAttack,
            blockedByShield: collisionData.AttackBlockedWithShield,
            inflictedDamage: b.InflictedDamage,
            victimIdentity: victim,
            now: MissionTime());
        float? result = _trollStrikeService.CalculateMomentum(in context, originalMomentum);
        if (_blowDiagnostics.IsEnabled)
            _blowDiagnostics.LogTrollStrike($"momentum crushCall={isCrushThrough} in={originalMomentum:0.###} out={(result.HasValue ? result.Value.ToString("0.###") : "older rules")} result={collisionData.CollisionResult} shieldBlock={collisionData.AttackBlockedWithShield} collider={collisionData.IsColliderAgent} dmg={b.InflictedDamage} flags={b.BlowFlag} victim='{victim?.Name}'");
        return result;
    }

    /// <summary>
    /// Troll Strikes: a listed troll's melee strike on a body deals the rolled fixed damage (the shield bearer's after a crushed
    /// shield), in place of the engine's own number, whatever the armour. It sits in ApplyDamageScaling, so the victim's own
    /// reductions (a soldier standing fast, a troll's damage-taken row, a career passive) still apply after it. A hit a shield
    /// stopped is the shield's damage and is left alone, like a missile, a kick, a charge and a fall. The engine asks only for a
    /// hit whose damage is above 0 (Mission.cs:6533-6534), so a cancelled blow on a friend never reaches this.
    /// </summary>
    public float TrollStrikeDamage(in AttackInformation attackInformation, in AttackCollisionData collisionData, float damage)
    {
        bool isStrikeOnABody = collisionData.IsColliderAgent && !collisionData.AttackBlockedWithShield && !collisionData.IsMissile
            && !collisionData.IsHorseCharge && !collisionData.IsFallDamage && !collisionData.IsAlternativeAttack;
        var attacker = attackInformation.AttackerAgent;
        var monsterId = attacker?.Monster?.StringId;
        if (!isStrikeOnABody || attackInformation.IsVictimAgentNull || !_trollStrikeService.Applies(monsterId))
            return damage;

        var context = new TrollStrikeDamageContext(attacker, attackInformation.VictimAgent, monsterId, MBRandom.RandomFloat,
            attackInformation.CombatDifficultyMultiplier, MissionTime());
        float result = _trollStrikeService.StrikeDamage(in context, damage);
        if (_blowDiagnostics.IsEnabled)
            _blowDiagnostics.LogTrollStrike($"damage engine={damage:0.#} fixed={result:0.#} armHit={MissionCombatMechanicsHelper.IsCollisionBoneDifferentThanWeaponAttachBone(in collisionData, attackInformation.WeaponAttachBoneIndex)} result={collisionData.CollisionResult} progress={collisionData.AttackProgress:0.##} victim='{attackInformation.VictimAgent?.Name}'");
        return result;
    }

    private static float MissionTime() => Mission.Current?.CurrentTime ?? 0f;

    /// <summary>
    /// The engine asks for a knock-back and a knockdown only for a humanoid on foot, and for a dismount only for a rider,
    /// after it has set the blow's CrushThrough and ShrugOff flags (Mission.CreateMeleeBlow, Mission.cs:5604-5634, v1.5.7).
    /// </summary>
    public bool? TrollStrikeKnockBack(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
    {
        if (!TryBuildTrollStrikeBlow(attackerAgent, victimAgent, in collisionData, in blow, out var context))
            return null;

        bool? thrown = _trollStrikeService.DecideKnockBack(in context);
        if (_blowDiagnostics.IsEnabled)
            _blowDiagnostics.LogTrollStrike($"verdict knockBack={thrown == true} knockDown={_trollStrikeService.DecideKnockDown(in context) == true} dmg={collisionData.InflictedDamage} shrugOff={context.VictimShruggedOff} crushFlag={context.IsCrushThrough} result={collisionData.CollisionResult} victim='{victimAgent?.Name}'");
        return thrown;
    }

    public bool? TrollStrikeKnockDown(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
        => TryBuildTrollStrikeBlow(attackerAgent, victimAgent, in collisionData, in blow, out var context) ? _trollStrikeService.DecideKnockDown(in context) : null;

    public bool? TrollStrikeDismount(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
        => TryBuildTrollStrikeBlow(attackerAgent, victimAgent, in collisionData, in blow, out var context) ? _trollStrikeService.DecideDismount(in context) : null;

    /// <summary>
    /// The race table's damage-taken row, on every hit a raised shield did not stop: the engine runs shield damage through
    /// the same step (Mission.GetAttackCollisionResults calls CalculateDamage for a shield-blocked hit too), and that damage
    /// is the shield's. A mount has no Character and reads as no race.
    /// </summary>
    public float RaceDamageTaken(in AttackInformation attackInformation, in AttackCollisionData collisionData, float damage)
    {
        if (collisionData.AttackBlockedWithShield)
            return damage;

        float multiplier = _raceModifiers.IncomingDamageMultiplier(attackInformation.VictimAgentCharacter?.Race);
        return multiplier > 0f ? damage * multiplier : damage;
    }

    // Primitive extractors — pure boundary conversion, no decisions (parent-model idiom).

    private bool TryBuildTrollStrikeBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, in Blow blow, out TrollStrikeBlowContext context)
    {
        var monsterId = attackerAgent?.Monster?.StringId;
        if (victimAgent == null || !_trollStrikeService.Applies(monsterId))
        {
            context = default;
            return false;
        }

        context = new TrollStrikeBlowContext(
            attackerMonsterId: monsterId,
            victimMonsterId: victimAgent.Monster?.StringId,
            victimRaceId: GetRaceId(victimAgent),
            isMissile: collisionData.IsMissile,
            isHorseCharge: collisionData.IsHorseCharge,
            isAlternativeAttack: collisionData.IsAlternativeAttack,
            victimShruggedOff: (blow.BlowFlag & BlowFlags.ShrugOff) != 0,
            isCrushThrough: (blow.BlowFlag & BlowFlags.CrushThrough) != 0,
            victimWieldsShield: WieldsShield(victimAgent),
            inflictedDamage: collisionData.InflictedDamage,
            victimSurvives: victimAgent.Health - collisionData.InflictedDamage >= 1f,
            attackerIdentity: attackerAgent,
            victimIdentity: victimAgent,
            swingX: blow.SwingDirection.x,
            swingY: blow.SwingDirection.y,
            stoppedByShield: collisionData.AttackBlockedWithShield);
        return true;
    }

    /// <summary>The item the agent would block with is a shield.</summary>
    internal static bool WieldsShield(Agent agent)
        => CanWield(agent) && GetWieldedUsageItem(agent) is { IsShield: true };

    private CrushThroughContext BuildCrushThroughContext(Agent attackerAgent, Agent defenderAgent, float totalAttackEnergy, Agent.UsageDirection attackDirection, StrikeType strikeType, WeaponComponentData defendItem, bool isPassiveUsageHit)
    {
        var weapon = GetWieldedUsageItem(attackerAgent);
        return new CrushThroughContext(
            totalAttackEnergy,
            isSwing: strikeType == StrikeType.Swing,
            isOverhead: attackDirection == Agent.UsageDirection.AttackUp,
            isPassiveUsage: isPassiveUsageHit,
            hasMeleeWeapon: weapon != null && weapon.IsMeleeWeapon && !weapon.IsShield,
            defendItemIsShield: defendItem != null && defendItem.IsShield,
            attackerWeaponSkill: GetSkillValue(attackerAgent, weapon),
            defenderWeaponSkill: GetSkillValue(defenderAgent, defendItem),
            attackerRaceId: GetRaceId(attackerAgent),
            defenderRaceId: GetRaceId(defenderAgent),
            attackerMonsterId: attackerAgent?.Monster?.StringId,
            isAiControlled: attackerAgent != null && attackerAgent.IsAIControlled,
            randomRoll: MBRandom.RandomFloat);
    }

    private static CleavingBlowContext BuildCleavingBlowContext(CleaveAttackerKind kind, in Blow b, in AttackCollisionData collisionData, Agent attacker, Agent victim, in MissionWeapon attackerWeapon)
    {
        var usage = attackerWeapon.IsEmpty ? null : attackerWeapon.CurrentUsageItem;
        return new CleavingBlowContext(
            attackerIdentity: attacker,
            attackerKind: kind,
            attackerIsHuman: attacker.IsHuman,
            attackerIsMounted: attacker.HasMount,
            isSwing: b.StrikeType == StrikeType.Swing,
            isAlternativeAttack: collisionData.IsAlternativeAttack,
            isPassiveAttack: attacker.IsDoingPassiveAttack,
            isHorseCharge: collisionData.IsHorseCharge,
            isColliderAgent: collisionData.IsColliderAgent,
            blockedByShield: collisionData.AttackBlockedWithShield || collisionData.CollidedWithShieldOnBack,
            hitWithAnotherBone: MissionCombatMechanicsHelper.HitWithAnotherBone(in collisionData, attacker, in attackerWeapon),
            victimShruggedOff: (b.BlowFlag & BlowFlags.ShrugOff) != 0,
            isFatal: victim != null && victim.Health <= 0f,
            inflictedDamage: b.InflictedDamage,
            absorbedByArmor: b.AbsorbedByArmor,
            weaponClassName: GetWeaponClassName(usage),
            attackerWeaponSkill: GetSkillValue(attacker, usage),
            victimWeaponSkill: GetSkillValue(victim, CanWield(victim) ? GetWieldedUsageItem(victim) : null));
    }

    private static ChargeKnockdownContext BuildChargeKnockdownContext(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
    {
        return new ChargeKnockdownContext(
            isHorseCharge: collisionData.IsHorseCharge,
            chargeVelocity: collisionData.ChargeVelocity,
            chargerWeight: attackerAgent?.Monster?.Weight ?? 1,
            riderWeight: attackerAgent?.RiderAgent?.Monster?.Weight ?? 0,
            victimWeight: victimAgent?.Monster?.Weight ?? 1,
            victimRaceId: GetRaceId(victimAgent),
            victimMaxHealth: victimAgent?.HealthLimit ?? 1f,
            inflictedDamage: collisionData.InflictedDamage,
            // Null victim is unreachable per engine contract (all three DecideAgentKnockedDownByBlow
            // call sites deref the victim first) — 1f = neutral resistance, guarded for consistency.
            victimKnockDownResistance: victimAgent != null
                ? MissionGameModels.Current.AgentStatCalculateModel.GetKnockDownResistance(victimAgent)
                : 1f,
            chargerSpeedLimitForCharge: attackerAgent?.Monster?.RelativeSpeedLimitForCharge ?? float.MaxValue,
            hasShrugOffFlag: (blow.BlowFlag & BlowFlags.ShrugOff) != 0,
            hasKnockBackFlag: (blow.BlowFlag & BlowFlags.KnockBack) != 0,
            attackerIdentity: attackerAgent,
            victimIdentity: victimAgent,
            holdsAgainstCharge: ShieldWallHoldsCharge != null ? ShieldWallHoldsChargeAdapter : null);
    }

    // The immunities replace the ShrugOff blow flag, which vanilla sets on nearly every bash and kick: creature stagger immunity,
    // a live hero aura or hero-ability buff that shrugs off blows, and the hero career shrug-off passive (the test TaomAgentApplyDamageModel makes).
    private ShieldBashContext BuildShieldBashContext(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon)
    {
        var statModel = MissionGameModels.Current.AgentStatCalculateModel;
        return new ShieldBashContext(
            isAlternativeAttack: collisionData.IsAlternativeAttack,
            isHorseCharge: collisionData.IsHorseCharge,
            attackerWeaponIsNull: attackerWeapon == null,
            attackerWeaponIsShield: attackerWeapon != null && IsShieldClass(attackerWeapon),
            attackerIsHuman: attackerAgent.IsHuman,
            victimIsImmune: _creatureCombatService.IsUnstoppable(victimAgent.Monster?.StringId, collisionData.InflictedDamage)
                || RaceAbilityHooks.IsShruggingOff(victimAgent)
                || (victimAgent.IsHero && _careerAgentStatService.ShouldShrugOffBlow((victimAgent.Character as CharacterObject)?.HeroObject?.StringId)),
            attackerAthletics: statModel.GetEffectiveSkill(attackerAgent, DefaultSkills.Athletics),
            victimAthletics: statModel.GetEffectiveSkill(victimAgent, DefaultSkills.Athletics),
            victimRaceId: GetRaceId(victimAgent),
            victimAbilityResistanceFactor: RaceAbilityHooks.KnockDownResistance(victimAgent, 1f),
            victimIsPlayer: victimAgent.IsMainAgent,
            randomRoll: MBRandom.RandomFloat,
            // The career TroopKnockdownResistance counter (#769 E10) reaches a bash or kick only here: Hammerhand never asks
            // GetKnockDownResistance. The service applies the 1 + magnitude scale after its gates, so a declined bash is not counted.
            victimCareerResistanceScale: factor => CareerTroopHooks.KnockDownResistance(_careerAgentStatService, victimAgent, factor));
    }

    internal static bool IsShieldClass(WeaponComponentData weapon)
        => weapon.WeaponClass == WeaponClass.SmallShield || weapon.WeaponClass == WeaponClass.LargeShield;

    // Mirrors the engine's own wield resolution in DecideCrushedThrough (offhand, else primary —
    // SandboxAgentApplyDamageModel v1.5.4 :773-787).
    private static WeaponComponentData GetWieldedUsageItem(Agent agent)
    {
        if (agent == null) return null;
        var index = agent.GetOffhandWieldedItemIndex();
        if (index == EquipmentIndex.None) index = agent.GetPrimaryWieldedItemIndex();
        return index != EquipmentIndex.None ? agent.Equipment[index].CurrentUsageItem : null;
    }

    // A mount has no mission equipment, so its wield slots are never read; the same gate as vanilla's AttackInformation
    // (v1.5.7 :173) before it reads a victim's wielded item.
    private static bool CanWield(Agent agent)
        => agent != null && (agent.GetAgentFlags() & AgentFlag.CanWieldWeapon) != AgentFlag.None;

    private static int GetSkillValue(Agent agent, WeaponComponentData item)
    {
        if (agent?.Character == null || item?.RelevantSkill == null) return 0;
        return agent.Character.GetSkillValue(item.RelevantSkill);
    }

    private static int? GetRaceId(Agent agent)
        => agent?.Character != null ? agent.Character.Race : (int?)null;

    private static string GetWeaponClassName(WeaponComponentData usage)
        => usage != null && WeaponClassNames.TryGetValue(usage.WeaponClass, out var name) ? name : null;

    private static Dictionary<WeaponClass, string> BuildWeaponClassNames()
    {
        var map = new Dictionary<WeaponClass, string>();
        foreach (WeaponClass weaponClass in Enum.GetValues(typeof(WeaponClass)))
            map[weaponClass] = weaponClass.ToString();
        return map;
    }
}
