using System;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// The traits of troop roles (docs/features/troop-roles.md): the damage traits (charge impact, bonus against riders and
/// races, weakness to weapon classes, the missile ward and armour piercing) and the rally aura's arithmetic. Pure:
/// numbers and flags in, a number or a verdict out, so any thread may call it. The hooks read the engine's blow, take
/// the random rolls and decide which blows are not asked at all (a shield-blocked blow, a fall; a horse charge asks <see cref="RamDamage"/> alone).
/// Percents are percent more damage: a trait adds its percent to the others of its own kind and multiplies the damage
/// once; the three kinds multiply together.
/// </summary>
public class TroopRoleService
{
    /// <summary>The damage after the attacker's charge impact, bonus against the victim and might, and the victim's weakness and resist. No dynamic rule is asked.</summary>
    public float ScaleDamage(TroopTraits attacker, TroopTraits victim, in TroopBlow blow, float damage) =>
        ScaleDamage(attacker, victim, in blow, damage, out _);

    /// <summary>
    /// The same damage, and which of the rules changed it, for the in-game check counts. No dynamic rule is asked. A <paramref name="ragePercent"/> above
    /// zero (#1652 slice 6, a culture's rage after its leader's fall) joins the attacker's might percent for a melee blow, and so does an
    /// <paramref name="auraMeleePercent"/> (#1652 slice 7, a melee aura in reach of the attacker). An <paramref name="auraChargePercent"/> joins the damage percent of
    /// the attacker's charge impact, so it does nothing for an attacker that has none. A <paramref name="banePercent"/> (#1652 slice 8, the weapon's bane against the
    /// victim's race, read by the hook) is one more factor after might and resist. A percent that is not a positive number is none. The attacker's set spear and reach (#1652 slice 10,
    /// <see cref="SpearRules"/>) are the last two factors, after the bane and before the clamp: they stack with the bonus against riders by multiplication.
    /// A <paramref name="mountWeakPercent"/> (#1670 slice 3, the weakness of the animals of the mount's rider, <see cref="MountWeaknessPercent"/>) is one more factor for a missile at a mount.
    /// </summary>
    public float ScaleDamage(TroopTraits attacker, TroopTraits victim, in TroopBlow blow, float damage, out DamageRules applied, float ragePercent = 0f,
        float auraMeleePercent = 0f, float auraChargePercent = 0f, float banePercent = 0f, float mountWeakPercent = 0f) =>
        Scale(attacker, victim, in blow, default, default, dynamic: false, damage, ragePercent, auraMeleePercent, auraChargePercent, banePercent, mountWeakPercent, out applied);

    /// <summary>
    /// The same, with the dynamic rules (#1652 slice 3) of both profiles asked of their own inputs: a holding rule's might joins the attacker's
    /// percent and its resist the victim's, before the clamp. The hook calls this only when one of the two profiles has a dynamic rule.
    /// </summary>
    public float ScaleDamage(TroopTraits attacker, TroopTraits victim, in TroopBlow blow, in DynamicInputs attackerInputs, in DynamicInputs victimInputs,
        float damage, out DamageRules applied, float ragePercent = 0f, float auraMeleePercent = 0f, float auraChargePercent = 0f, float banePercent = 0f,
        float mountWeakPercent = 0f) =>
        Scale(attacker, victim, in blow, in attackerInputs, in victimInputs, dynamic: true, damage, ragePercent, auraMeleePercent, auraChargePercent, banePercent, mountWeakPercent, out applied);

    /// <summary>
    /// The damage of a war machine's horse charge (#1670 slice 3): the engine's charge damage times one plus the ram percent of the mount's rider. The hook
    /// asks it only for a horse charge that hit an agent and was not blocked, from a mount; a rider with no ram, and a mount that is no war machine's (review
    /// L5-1: a crewman who took a plain horse), leave the damage as it was.
    /// </summary>
    public float RamDamage(TroopTraits rider, bool mountIsWarMachine, float damage) =>
        mountIsWarMachine && IsBoost(rider.RamChargePercent) ? damage * (1f + rider.RamChargePercent / 100f) : damage;

    /// <summary>
    /// The weakness percent of a blow (#1670 slice 3): the percent of the rider whose mount was hit, for a missile at a war machine's mount alone (review L5-1);
    /// zero for any other blow and any other mount.
    /// </summary>
    public float MountWeaknessPercent(TroopTraits rider, bool victimIsMount, bool missile, bool mountIsWarMachine) =>
        victimIsMount && missile && mountIsWarMachine ? rider.MountWeaknessPercent : 0f;

    /// <summary>
    /// The damage a blocked blow does to the shield (#1675): the engine's shield damage times one plus the attacker's shield break percent, for a melee blow.
    /// A missile, an attacker with no shield break, and a damage that is not above zero leave the damage as it was.
    /// </summary>
    public float ShieldDamage(TroopTraits attacker, bool melee, float damage) =>
        melee && damage > 0f && IsBoost(attacker.ShieldBreakPercent) ? damage * (1f + attacker.ShieldBreakPercent / 100f) : damage;

    private static float Scale(TroopTraits attacker, TroopTraits victim, in TroopBlow blow, in DynamicInputs attackerInputs, in DynamicInputs victimInputs,
        bool dynamic, float damage, float ragePercent, float auraMeleePercent, float auraChargePercent, float banePercent, float mountWeakPercent, out DamageRules applied)
    {
        var auraCharge = blow.Melee && IsBoost(auraChargePercent) ? auraChargePercent : 0f;
        var chargeBase = ChargeDamageFactor(attacker.Charge, in blow, 0f);
        var charge = auraCharge == 0f ? chargeBase : ChargeDamageFactor(attacker.Charge, in blow, auraCharge);
        var bonus = BonusPercent(attacker.BonusVs, in blow);
        var weak = WeaknessPercent(victim.WeakTo, in blow);
        var mightExtra = dynamic && attacker.HasDynamic ? DynamicMightPercent(attacker, in attackerInputs, blow.Melee) : 0f;
        var rage = blow.Melee && ragePercent > 0f ? ragePercent : 0f;
        var aura = blow.Melee && IsBoost(auraMeleePercent) ? auraMeleePercent : 0f;
        var mightWithoutBoosts = MightFactor(attacker.Might, mightExtra, in blow);
        var mightWithAura = aura == 0f ? mightWithoutBoosts : MightFactor(attacker.Might, mightExtra + aura, in blow);
        var might = rage == 0f ? mightWithAura : MightFactor(attacker.Might, mightExtra + aura + rage, in blow);
        var resistExtraType = 0f;
        var resistExtraMissile = 0f;
        if (dynamic && victim.HasDynamic && !blow.VictimIsMount)
            DynamicResistPercents(victim, in victimInputs, blow.DamageType, out resistExtraType, out resistExtraMissile);
        var resist = ResistFactor(victim.Resist, resistExtraType, resistExtraMissile, in blow);
        var changedByRule = (mightExtra != 0f && mightWithoutBoosts != MightFactor(attacker.Might, 0f, in blow))
            || ((resistExtraType != 0f || resistExtraMissile != 0f) && resist != ResistFactor(victim.Resist, 0f, 0f, in blow));
        var changedByRage = might != mightWithAura;
        var bane = !blow.VictimIsMount && IsBoost(banePercent) ? 1f + banePercent / 100f : 1f;
        var spear = SpearRules.DamageFactor(attacker.SetSpear, in blow);
        var nonTip = SpearRules.NonTipFactor(attacker.Reach, in blow);
        var mountWeak = blow.VictimIsMount && !blow.Melee && IsBoost(mountWeakPercent) ? 1f + mountWeakPercent / 100f : 1f;
        applied = (chargeBase != 1f ? DamageRules.Charge : DamageRules.None)
            | (charge != chargeBase ? DamageRules.AuraCharge : DamageRules.None)
            | (mightWithAura != mightWithoutBoosts ? DamageRules.AuraMelee : DamageRules.None)
            | (bonus != 0f ? DamageRules.Bonus : DamageRules.None)
            | (weak != 0f ? DamageRules.Weak : DamageRules.None)
            | (mightWithoutBoosts != 1f ? DamageRules.Might : DamageRules.None)
            | (resist != 1f ? DamageRules.Resist : DamageRules.None)
            | (changedByRule ? DamageRules.Dynamic : DamageRules.None)
            | (changedByRage ? DamageRules.Rage : DamageRules.None)
            | (bane != 1f ? DamageRules.Bane : DamageRules.None)
            | (spear != 1f ? DamageRules.SetSpear : DamageRules.None)
            | (nonTip != 1f ? DamageRules.NonTip : DamageRules.None)
            | (mountWeak != 1f ? DamageRules.MountWeak : DamageRules.None);
        var scaled = damage * (charge * (1f + bonus / 100f) * (1f + weak / 100f)) * might * resist * bane * spear * nonTip * mountWeak;
        return scaled < 0f && (might != 1f || resist != 1f || bane != 1f || spear != 1f || nonTip != 1f || mountWeak != 1f) ? 0f : scaled;
    }

    /// <summary>
    /// True when the troop's morale can never make him panic: his profile holds nerve unconditionally, or a dynamic rule that carries it
    /// holds now. The morale model asks this on a worker thread, only while his morale is under 0.01 and he is not retreating.
    /// </summary>
    public bool HoldsNerve(TroopTraits traits, in DynamicInputs inputs)
    {
        if (traits.HoldsNerve)
            return true;
        var rules = traits.DynamicRules;
        for (var i = 0; i < rules.Length; i++)
            if (rules[i].HoldNerve && rules[i].Condition.Holds(in inputs))
                return true;
        return false;
    }

    /// <summary>
    /// True when the defender's block holds against a man's crush-through swing (#1727): his profile holds block unconditionally,
    /// or a dynamic rule carrying <c>holdBlock</c> holds now.
    /// </summary>
    public bool HoldsBlock(TroopTraits traits, in DynamicInputs inputs)
    {
        if (traits.HoldsBlock)
            return true;
        var rules = traits.DynamicRules;
        for (var i = 0; i < rules.Length; i++)
            if (rules[i].HoldBlock && rules[i].Condition.Holds(in inputs))
                return true;
        return false;
    }

    /// <summary>True when the attacker's frenzy acts (#1727): his health is strictly under that share of his health limit.</summary>
    public bool FrenzyCrushes(TroopTraits attacker, float health, float healthLimit)
    {
        if (attacker.Frenzy == null || !(healthLimit > 0f) || float.IsInfinity(healthLimit) || !(health >= 0f) || float.IsInfinity(health))
            return false;
        return health / healthLimit < attacker.Frenzy.BelowHealthPercent / 100f;
    }

    /// <summary>
    /// True when a charging attacker knocks the victim down: the roll is under the knockdown chance times how far up the
    /// charge speed is. Null otherwise, which leaves the decision to the next rule; it never says no.
    /// </summary>
    public bool? ChargeKnockdown(TroopTraits attacker, float speed, float roll, float victimKnockdownResistPercent)
    {
        var charge = attacker.Charge;
        if (charge == null || !CanKnockDown(attacker))
            return null;
        return roll < charge.KnockdownChance * ChargeScale(charge, speed) * KnockdownShare(victimKnockdownResistPercent) ? true : (bool?)null;
    }

    /// <summary>
    /// The share of a charge's knockdown chance a victim's knockdown resist leaves: one for none, half for 50, none for 100 or more, and up to twice for a
    /// negative resist. The roll answers before the engine's own rule, which is where the engine reads the victim's knockdown resistance, so without this
    /// share a heavy troop's resist never counted against a role charge (outside review of 2026-11-29). A percent that is not a number changes nothing.
    /// </summary>
    internal static float KnockdownShare(float victimKnockdownResistPercent)
    {
        if (!(victimKnockdownResistPercent > 0f || victimKnockdownResistPercent < 0f))
            return 1f;
        var share = 1f - victimKnockdownResistPercent / 100f;
        return share < 0f ? 0f : share > 2f ? 2f : share;
    }

    /// <summary>True when the attacker's charge has a knockdown chance above zero; the hook draws no roll and reads no speed for any other.</summary>
    public bool CanKnockDown(TroopTraits attacker) => attacker.Charge != null && attacker.Charge.KnockdownChance > 0f;

    /// <summary>
    /// At or above this a resistance is not a number any rule should scale: the engine answers <c>float.MaxValue</c> for an agent that is not
    /// human (<c>SandboxAgentStatCalculateModel.GetKnockDownResistance</c> and its siblings), and a percent must neither turn that into a finite
    /// value nor overflow it. A real resistance is a fraction of a few, so the limit is far above any.
    /// </summary>
    public const float UnboundedResistance = 1e30f;

    /// <summary>The most a fear factor may be: dread drains at most twice as much. Below zero would restore morale.</summary>
    public const float MaxFearFactor = 2f;

    /// <summary>
    /// A knock, knock-back or dismount resistance raised by the troop's percent (#1652 slice 4): the engine floors a man when
    /// <c>damage &gt;= max health x Max(0, resistance - penetration)</c> (<c>MissionCombatMechanicsHelper.DecideCombatEffect</c>), and this is the
    /// resistance it reads, so +100 doubles it and -50 halves it, as <c>RaceAbilityService.Times</c> does. The percent is held to
    /// the row's range first, which keeps the factor between a tenth and four, so the result is never zero, negative or infinite. A percent that is
    /// not a number, or a resistance that is not above zero, or at the engine's <c>float.MaxValue</c> for a non-human, is returned as it was.
    /// </summary>
    public float ScaleResistance(float resistance, float percent)
    {
        if (!(resistance > 0f && resistance < UnboundedResistance) || float.IsNaN(percent) || percent == 0f)
            return resistance;
        return resistance * (1f + Math.Max(TraitValidator.ShockMin, Math.Min(TraitValidator.ShockMax, percent)) / 100f);
    }

    /// <summary>
    /// The stagger threshold raised by the troop's percent: a blow whose damage is at most the threshold does not flinch the man
    /// (<c>MissionCombatMechanicsHelper.DecideAgentShrugOffBlow</c>), so a higher threshold is harder to stagger. The same arithmetic and the same
    /// guards as <see cref="ScaleResistance"/>; a threshold of zero stays zero, because a percent of nothing is nothing.
    /// </summary>
    public float ScaleStaggerThreshold(float threshold, float percent) => ScaleResistance(threshold, percent);

    /// <summary>
    /// What every fear drain of TAOM (through <c>CareerTroopHooks.VictimFearFactor</c>) and his loss when the general falls are multiplied by: one less his fear percent, held to 0 to <see cref="MaxFearFactor"/>.
    /// A resistance of 100 or more is no drain and never a gain; a percent that is not a number is no change.
    /// </summary>
    public float FearFactor(float percent)
    {
        if (float.IsNaN(percent) || percent == 0f)
            return 1f;
        return Math.Max(0f, Math.Min(MaxFearFactor, 1f - percent / 100f));
    }

    /// <summary>
    /// What a role's drain on morale (#1690) is multiplied by for the man's rank, where the engine left it out. Both morale models divide by <c>Max(1, GetMoraleResistance())</c>:
    /// a campaign soldier answers <c>0.5 x tier + 1</c> and a hero more, but a Custom Battle's character answers 1 whatever his rank. An answer above 1 was divided by already;
    /// for any other the soldier's rule applies here, so a drain is as strong in a Custom Battle as in a campaign.
    /// </summary>
    public float RankFactor(float engineResistance, int tier) =>
        engineResistance > 1f ? 1f : 1f / (0.5f * Math.Max(0, tier) + 1f);

    /// <summary>True when a missile aimed at the victim is ignored: a shield in his hand and a roll under his ward chance.</summary>
    public bool WardsMissile(TroopTraits victim, bool shieldInHand, float roll) =>
        shieldInHand && victim.MissileWardChance > 0f && roll < victim.MissileWardChance;

    /// <summary>The victim's armour after the attacker ignores his share of it.</summary>
    public float PierceArmor(TroopTraits attacker, float armor) =>
        attacker.ArmorPiercingShare > 0f ? armor * (1f - Math.Min(1f, attacker.ArmorPiercingShare)) : armor;

    /// <summary>The armour left to a man who lost this percent of it to dents (#1690), never less than half.</summary>
    public float SunderArmor(float armor, float lostPercent) =>
        lostPercent > 0f ? armor * (1f - Math.Min(EffectLimits.SunderCapMax, lostPercent) / 100f) : armor;

    /// <summary>The speed a mount has left once its slow (#1690 slice 3) is taken off it; its own speed with none.</summary>
    public float SlowedSpeed(float speed, float lostPercent) =>
        lostPercent > 0f ? speed * (1f - Math.Min(EffectLimits.SlowCapMax, lostPercent) / 100f) : speed;

    /// <summary>The extra fear multiplier on an Unsteadied man (#1719): one plus his fear percent over a hundred, held to <see cref="EffectLimits.UnsteadyFearPercentMax"/>; one with none.</summary>
    public float UnsteadyFearFactor(float fearPercent) =>
        fearPercent > 0f ? 1f + Math.Min(EffectLimits.UnsteadyFearPercentMax, fearPercent) / 100f : 1f;

    /// <summary>The melee damage left to an Unsteadied attacker (#1719): less his melee percent, held to <see cref="EffectLimits.UnsteadyMeleePercentMax"/>; unchanged with none.</summary>
    public float UnsteadyMeleeDamage(float damage, float meleePercent) =>
        damage > 0f && meleePercent > 0f ? damage * (1f - Math.Min(EffectLimits.UnsteadyMeleePercentMax, meleePercent) / 100f) : damage;

    /// <summary>The part of the engine's own knockdown damage that a stun needs (#1690).</summary>
    public const float StunDamageShare = 0.25f;

    /// <summary>
    /// True when a blow whose stun roll won is hard enough to knock the man down (#1690). The engine's rule asks for damage of at least
    /// <c>max health x (resistance - the weapon's penetration)</c> (<c>MissionCombatMechanicsHelper.DecideCombatEffect</c>); a stun asks for <see cref="StunDamageShare"/> of
    /// <c>max health x resistance</c>, so a scratch floors nobody and a resistance that a race, an ability or a role raised counts in full. A number that is not one lands nothing.
    /// </summary>
    public bool StunLands(float inflictedDamage, float healthLimit, float knockDownResistance) =>
        inflictedDamage >= healthLimit * Math.Max(0f, knockDownResistance) * StunDamageShare;

    /// <summary>
    /// The farthest a rally reaches. Past 15 m the engine's nearby-agent query stops using its proximity grid and walks
    /// every agent in the mission (docs/reviews/lessons/adapters-taleworlds-api.md, "Before stating an engine call has no
    /// limit"), so a larger radius in the data is cut to this.
    /// </summary>
    public const float MaxRallyRadius = AuraLimits.MaxRadius;

    /// <summary>The radius a rally uses: the trait's, up to <see cref="MaxRallyRadius"/>; zero for one that is not a positive number.</summary>
    public float RallyRadius(RallyAuraTrait rally) =>
        rally.Radius > 0f ? Math.Min(rally.Radius, MaxRallyRadius) : 0f;

    /// <summary>
    /// The morale one rally pulse gives one ally: the rate times the seconds since the source last pulsed, never past the
    /// ceiling, so an ally at or above the ceiling gets nothing and one just under it gets the rest of the way. Zero for
    /// the source itself (the engine's nearby-ally query includes its own centre), for an ally this round has already
    /// rallied (overlapping sources do not stack), and for any value that is not a usable number. A morale below zero is
    /// the engine's answer for an agent with no morale component, not a morale. Each test is a positive requirement, so a
    /// value that is not a number fails it.
    /// </summary>
    public float RallyGain(RallyAuraTrait rally, bool isSource, bool alreadyRallied, float morale, float elapsed) =>
        MoraleGain(rally.MoralePerSecond, rally.Ceiling, isSource, alreadyRallied, morale, elapsed);

    /// <summary>
    /// The rule of <see cref="RallyGain"/> for any morale aura (#1652 slice 7): <paramref name="perSecond"/> is the rally's rate or an aura's strength after its growth, and
    /// the ceiling is the row's own. One morale source gives to an ally in a round: an ally already rallied this round gets nothing from a second source, a stronger one
    /// included, so the first source to reach him decides.
    /// </summary>
    public float MoraleGain(float perSecond, float ceiling, bool isSource, bool alreadyRallied, float morale, float elapsed)
    {
        if (isSource || alreadyRallied)
            return 0f;
        if (!(perSecond > 0f) || !(elapsed > 0f) || !(morale >= 0f) || !(morale < ceiling))
            return 0f;
        return Math.Min(perSecond * elapsed, ceiling - morale);
    }

    /// <summary>
    /// The factor a stamina recovery aura puts on a soldier's recovery rate (#1652 slice 7): one plus the percent over a hundred, so 25 percent faster is 1.25.
    /// One for a percent that is not a positive finite number. Stamina holds the factor to its own range again.
    /// </summary>
    public float RegenFactor(float percent) => percent > 0f && !float.IsInfinity(percent) ? 1f + percent / 100f : 1f;

    /// <summary>The damage factor of a charge: its damage percent plus an aura's <paramref name="extraPercent"/>, along the charge curve. One for no charge trait.</summary>
    private static float ChargeDamageFactor(ChargeImpactTrait? charge, in TroopBlow blow, float extraPercent) =>
        charge == null || !blow.Melee ? 1f : 1f + (charge.DamagePercent + extraPercent) / 100f * ChargeScale(charge, blow.AttackerSpeed);

    /// <summary>
    /// The charge of an attack that writes its own damage (a war beast's trample): one for no charge trait or a speed under the minimum, one plus the
    /// damage percent over a hundred from the full speed, a straight line between.
    /// </summary>
    public float ChargeFactor(TroopTraits attacker, float speed) =>
        attacker.Charge == null ? 1f : 1f + attacker.Charge.DamagePercent / 100f * ChargeScale(attacker.Charge, speed);

    /// <summary>An aura's percent counts only as a positive number that is not infinite.</summary>
    private static bool IsBoost(float percent) => percent > 0f && !float.IsInfinity(percent);

    /// <summary>Zero at the minimum speed or below, one at the full speed or above, a straight line between. A speed that is not a number is zero.</summary>
    private static float ChargeScale(ChargeImpactTrait charge, float speed)
    {
        if (!(speed > charge.MinSpeed))
            return 0f;
        return speed >= charge.FullSpeed ? 1f : (speed - charge.MinSpeed) / (charge.FullSpeed - charge.MinSpeed);
    }

    /// <summary>The mounted percent for a rider or a mount, and the race percent for a victim that is not a mount (a mount is not of its rider's race).</summary>
    private static float BonusPercent(BonusVsTrait? bonus, in TroopBlow blow)
    {
        if (bonus == null)
            return 0f;
        var percent = blow.VictimMounted ? bonus.MountedPercent : 0f;
        if (blow.VictimIsBeast && bonus.BeastPercent > percent)
            percent = bonus.BeastPercent;
        if (!blow.VictimIsMount && bonus.RacePercents.TryGetValue(blow.VictimRaceId, out var race))
            percent += race;
        return percent;
    }

    /// <summary>
    /// The attacker's factor: one plus his melee percent for a melee blow, his missile percent for a missile, never below zero. A dynamic
    /// <paramref name="extra"/> is added to the percent first, and the sum is held to the range of one row.
    /// </summary>
    private static float MightFactor(MightTrait? might, float extra, in TroopBlow blow)
    {
        var percent = might == null ? 0f : blow.Melee ? might.MeleePercent : might.MissilePercent;
        if (extra != 0f)
            percent = Math.Max(TraitValidator.MightMin, Math.Min(TraitValidator.MightMax, percent + extra));
        return percent == 0f ? 1f : Math.Max(0f, 1f + percent / 100f);
    }

    /// <summary>The sum of the might percents of the dynamic rules that hold, for this kind of blow.</summary>
    private static float DynamicMightPercent(TroopTraits traits, in DynamicInputs inputs, bool melee)
    {
        var sum = 0f;
        var rules = traits.DynamicRules;
        for (var i = 0; i < rules.Length; i++)
        {
            var might = rules[i].Might;
            if (might == null)
                continue;
            var percent = melee ? might.MeleePercent : might.MissilePercent;
            if (percent != 0f && rules[i].Condition.Holds(in inputs))
                sum += percent;
        }
        return sum;
    }

    /// <summary>The sums of the resist percents of the dynamic rules that hold: the blow's damage type, and any missile.</summary>
    private static void DynamicResistPercents(TroopTraits traits, in DynamicInputs inputs, int damageType, out float typePercent, out float missilePercent)
    {
        typePercent = 0f;
        missilePercent = 0f;
        var rules = traits.DynamicRules;
        for (var i = 0; i < rules.Length; i++)
        {
            var resist = rules[i].Resist;
            if (resist == null)
                continue;
            var type = TypePercent(resist, damageType);
            if ((type != 0f || resist.MissilePercent != 0f) && rules[i].Condition.Holds(in inputs))
            {
                typePercent += type;
                missilePercent += resist.MissilePercent;
            }
        }
    }

    /// <summary>
    /// The victim's factor, for a victim that is not a mount: one less his percent of the blow's damage type, times one less his missile
    /// percent when the blow is a missile. Each is never below zero; a blow with no known damage type takes the missile percent only. A dynamic
    /// extra is added to its own percent first, and the sum is held to the range of one row.
    /// </summary>
    private static float ResistFactor(ResistTrait? resist, float extraType, float extraMissile, in TroopBlow blow)
    {
        if (blow.VictimIsMount || (resist == null && extraType == 0f && extraMissile == 0f))
            return 1f;
        var factor = LessBy(Held(resist == null ? 0f : TypePercent(resist, blow.DamageType), extraType));
        return blow.Melee ? factor : factor * LessBy(Held(resist == null ? 0f : resist.MissilePercent, extraMissile));
    }

    private static float Held(float percent, float extra) =>
        extra == 0f ? percent : Math.Max(TraitValidator.ResistMin, Math.Min(TraitValidator.ResistMax, percent + extra));

    private static float TypePercent(ResistTrait resist, int damageType)
    {
        if (damageType == (int)DamageTypes.Cut)
            return resist.CutPercent;
        if (damageType == (int)DamageTypes.Pierce)
            return resist.PiercePercent;
        return damageType == (int)DamageTypes.Blunt ? resist.BluntPercent : 0f;
    }

    private static float LessBy(float percent) => percent == 0f ? 1f : Math.Max(0f, 1f - percent / 100f);

    /// <summary>The sum of the percents of every rule that covers the weapon, for a victim that is not a mount.</summary>
    private static float WeaknessPercent(WeakToRule[] rules, in TroopBlow blow)
    {
        if (blow.VictimIsMount)
            return 0f;
        var percent = 0f;
        for (var i = 0; i < rules.Length; i++)
            if ((rules[i].WeaponClassMask & blow.WeaponClassBit) != 0 && (!rules[i].ThrustOnly || blow.Thrust))
                percent += rules[i].Percent;
        return percent;
    }
}
