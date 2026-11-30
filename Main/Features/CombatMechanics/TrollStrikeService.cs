using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TAOM.Core.Validation;
using TAOM.Features.CombatMechanics.Domain;

namespace TAOM.Features.CombatMechanics;

/// <summary>
/// Troll Strikes: a listed troll's weapon blows cannot be blocked, sweep through several enemies, deal a fixed damage and
/// send them flying (docs/features/combat-mechanics.md, "Troll Strikes"). The engine scales each hit of a swing by the
/// momentum the hit before left (MissionCombatMechanicsHelper.cs:685) and asks for it once with isCrushThrough when a block
/// was crushed and once after every hit (Mission.cs:5381, 5429, v1.5.7), so the sweep rides the momentum. The damage does not:
/// the engine's own number for a troll's blow was far below what a troll should deal, so a strike on a body is a rolled fixed
/// damage, and a crushed block the engine's own blow never follows is followed by a blow the mission side registers.
/// </summary>
public sealed class TrollStrikeService : ITrollStrikeService
{
    /// <summary>How long a crushed block or a delivered follow-through is remembered: about one swing.</summary>
    private const float BlockMemorySeconds = 1f;

    /// <summary>Two events of one swing lie closer together than this; a later one starts a new swing.</summary>
    private const float SwingWindowSeconds = 1f;

    /// <summary>The throws nobody took (a mission whose logic does not tick) are dropped past this many.</summary>
    private const int MaxPendingThrows = 64;

    private static readonly string[] SettlementSuffixes =
    {
        "_settlement_fast",
        "_settlement_slow",
        "_settlement",
    };

    /// <summary>
    /// One swing's state. Native hands the momentum we returned back to the next call of the same swing
    /// (Mission.MeleeHitCallback's ref float), so an incoming value equal to <see cref="LastCarried"/> is the swing's next event.
    /// </summary>
    private sealed class Chain
    {
        public float LastCarried;
        public float BeforeCrush;
        public int Hits;

        /// <summary>Mission time of the swing's last event: a weapon block crushed at momentum 1 hands 1 on, which the next swing also starts with.</summary>
        public float LastTime;

        /// <summary>The blocker the swing last crushed, already counted as a target, so his own body blow is not counted again.</summary>
        public object? CrushedVictim;
    }

    /// <summary>A block a troll crushed: waiting for the engine's blow, or already followed by ours (<see cref="Served"/>).</summary>
    private sealed class CrushedBlock
    {
        public object Attacker = null!;
        public object Victim = null!;
        public bool Shield;
        public bool Served;
        public float Time;
    }

    private static readonly ConditionalWeakTable<object, Chain>.CreateValueCallback NewChain = _ => new Chain();

    private readonly ICombatMechanicsSettingsProvider _settings;
    private readonly IRaceCombatModifiersResolver _raceModifiers;
    private readonly HashSet<string> _monsterIds;
    private readonly HashSet<string> _immuneVictimIds;
    private readonly bool _unblockable;
    private readonly float _shieldCrushMultiplier;
    private readonly float _weaponCrushMultiplier;
    private readonly bool _sweepEnabled;
    private readonly int _maxTargets;
    private readonly float _carryFactor;
    private readonly float _momentumFloor;
    private readonly bool _knockdownEnabled;
    private readonly int _knockdownMinDamage;
    private readonly bool _shieldBlockerKnockedDown;
    private readonly bool _dismountRiders;
    private readonly int _minDamage;
    private readonly int _maxDamage;
    private readonly bool _fixedDamage;
    private readonly float _shieldBearerShare;
    private readonly float _shieldDamageShare;
    private readonly bool _followThrough;
    private readonly float _followThroughDelay;
    private readonly ConditionalWeakTable<object, Chain> _chains = new ConditionalWeakTable<object, Chain>();
    private readonly List<CrushedBlock> _blocks = new List<CrushedBlock>();
    private readonly List<TrollThrowRequest> _throws = new List<TrollThrowRequest>();
    private readonly bool _throwAnimation;

    public TrollStrikeService(
        ICombatMechanicsConfigProvider configProvider,
        ICombatMechanicsSettingsProvider settings,
        IRaceCombatModifiersResolver raceModifiers)
    {
        _settings = settings;
        _raceModifiers = raceModifiers;

        var config = configProvider.GetConfig().TrollStrikes ?? new TrollStrikesConfig();

        _monsterIds = WithSettlementVariants(config.MonsterIds);
        _immuneVictimIds = WithSettlementVariants(config.KnockdownImmuneMonsterIds);
        _unblockable = config.Unblockable;
        _shieldCrushMultiplier = config.ShieldCrushDamageMultiplier;
        _weaponCrushMultiplier = config.WeaponCrushDamageMultiplier;
        _sweepEnabled = config.SweepEnabled;
        _maxTargets = config.MaxTargetsPerSwing;
        _carryFactor = config.MomentumCarryFactor;
        _knockdownEnabled = config.KnockdownEnabled;
        _knockdownMinDamage = config.KnockdownMinDamage;
        _shieldBlockerKnockedDown = config.ShieldBlockerKnockedDown;
        _dismountRiders = config.DismountRiders;
        _minDamage = Math.Max(config.MinDamage, 0);
        _maxDamage = Math.Max(config.MaxDamage, _minDamage);
        _fixedDamage = _maxDamage > 0;
        _shieldBearerShare = FiniteFloatValidator.IsFiniteInRange(config.ShieldBearerDamageShare, 0f, 1f) ? config.ShieldBearerDamageShare : 1f;
        _shieldDamageShare = FiniteFloatValidator.IsFiniteInRange(config.ShieldDamageShare, 0f, 1f) ? config.ShieldDamageShare : 0f;
        _followThrough = config.BlockFollowThrough;
        _throwAnimation = config.ThrowAnimation;
        _followThroughDelay = FiniteFloatValidator.IsFiniteInRange(config.BlockFollowThroughDelaySeconds, 0f, 1f) ? config.BlockFollowThroughDelaySeconds : 0f;
        _momentumFloor = MomentumOfTheLastAllowedTarget(_carryFactor, _maxTargets) * 0.999f;
    }

    public bool Applies(string? attackerMonsterId)
        => attackerMonsterId != null && _monsterIds.Contains(attackerMonsterId) && _settings.TrollStrikesEnabled;

    public bool CrushesEveryBlock(string? attackerMonsterId)
        => _unblockable && Applies(attackerMonsterId);

    /// <summary>
    /// A collision that did no damage to a body (a block, held or crushed, or a friend) keeps the momentum only for a swing
    /// that crushed a block; any other is left to the older rules.
    /// </summary>
    public float? CalculateMomentum(in TrollStrikeMomentumContext context, float originalMomentum)
    {
        bool momentumIsUsable = originalMomentum > 0f && !float.IsInfinity(originalMomentum);
        if (!momentumIsUsable || context.AttackerIdentity == null || context.IsAlternativeAttack || !Applies(context.AttackerMonsterId))
            return null;

        bool reachedTheBody = !context.IsCrushThrough && context.IsColliderAgent && !context.BlockedByShield && context.InflictedDamage > 0;
        if (reachedTheBody)
            ForgetBlockTheBlowReached(context.AttackerIdentity, context.VictimIdentity);

        bool blockedEvent = !context.IsCrushThrough && context.IsColliderAgent && !reachedTheBody;
        if (!context.IsCrushThrough && !blockedEvent && !(reachedTheBody && _sweepEnabled))
            return null;

        float crushed;
        bool followThroughOwed;
        var chain = _chains.GetValue(context.AttackerIdentity, NewChain);
        lock (chain)
        {
            bool inWindow = context.Now >= chain.LastTime && context.Now - chain.LastTime <= SwingWindowSeconds;
            bool sameSwing = inWindow && chain.LastCarried > 0f && originalMomentum == chain.LastCarried;
            bool crushPending = sameSwing && chain.BeforeCrush > 0f;
            if (blockedEvent)
                return crushPending ? originalMomentum : (float?)null;

            chain.LastTime = context.Now;
            if (!context.IsCrushThrough)
                return CountHit(chain, sameSwing, crushPending ? chain.BeforeCrush : originalMomentum, context.VictimIdentity);

            crushed = CrushBlock(chain, sameSwing, crushPending, context.DefendItemIsShield, originalMomentum, context.VictimIdentity, out followThroughOwed);
        }

        if (followThroughOwed)
            NoteCrushedBlock(context.AttackerIdentity, context.VictimIdentity, context.DefendItemIsShield, context.Now);
        return crushed;
    }

    public bool ShouldSliceThrough(string? attackerMonsterId, float momentumRemaining, bool isColliderAgent, bool blockedByShield, int inflictedDamage, bool crushedBlock = false)
    {
        bool momentumRemains = momentumRemaining > 0f;
        if (!momentumRemains || !isColliderAgent)
            return false;

        bool passesTheCrushedBlock = crushedBlock && _unblockable;
        bool sweepsOn = _sweepEnabled && !blockedByShield && inflictedDamage > 0;
        return (passesTheCrushedBlock || sweepsOn) && Applies(attackerMonsterId);
    }

    /// <summary>A man the follow-through already struck takes nothing more from that troll while the block is remembered.</summary>
    public float StrikeDamage(in TrollStrikeDamageContext context, float damage)
    {
        if (!_fixedDamage || !(damage > 0f) || !Applies(context.AttackerMonsterId))
            return damage;

        bool shieldBearer = false;
        lock (_blocks)
        {
            var block = FindBlock(context.AttackerIdentity, context.VictimIdentity);
            bool remembered = block != null && IsRemembered(block, context.Now);
            if (remembered && block!.Served)
                return 0f;
            shieldBearer = remembered && block!.Shield;
        }

        float fixedDamage = shieldBearer ? Roll(context.Roll) * _shieldBearerShare : Roll(context.Roll);
        bool difficultyIsUsable = FiniteFloatValidator.IsFinite(context.DifficultyMultiplier) && context.DifficultyMultiplier > 0f;
        return difficultyIsUsable ? fixedDamage * context.DifficultyMultiplier : fixedDamage;
    }

    /// <summary>
    /// The share is rounded up, less a small margin: 0.3f is a hair above 0.3, so 200 x 0.3f would otherwise round up to 61.
    /// An engine value that is not a number takes the share.
    /// </summary>
    public float ShieldDamage(string? attackerMonsterId, float engineDamage, int shieldMaxHitPoints)
    {
        if (!(_shieldDamageShare > 0f) || shieldMaxHitPoints <= 0 || !Applies(attackerMonsterId))
            return engineDamage;

        float floor = (float)Math.Ceiling(shieldMaxHitPoints * _shieldDamageShare - 0.001f);
        return engineDamage >= floor ? engineDamage : floor;
    }

    public bool PlaysThrowAnimation => _throwAnimation;

    public bool? DecideKnockBack(in TrollStrikeBlowContext context)
    {
        if (!Throws(in context))
            return null;

        NoteThrow(in context, floored: false);
        return true;
    }

    public bool? DecideKnockDown(in TrollStrikeBlowContext context)
    {
        if (!Throws(in context) || !Floors(in context))
            return null;

        NoteThrow(in context, floored: true);
        return true;
    }

    public void TakeThrows(List<TrollThrowRequest> taken)
    {
        lock (_throws)
        {
            taken.AddRange(_throws);
            _throws.Clear();
        }
    }

    /// <summary>
    /// The engine unhorses a rider with any blow that would floor a man on foot, and never one the blow kills
    /// (MissionCombatMechanicsHelper.DecideAgentDismountedByBlow, :31 and :44), so the knockdown test decides both.
    /// </summary>
    public bool? DecideDismount(in TrollStrikeBlowContext context)
        => _dismountRiders && context.VictimSurvives && Throws(in context) && Floors(in context) ? true : (bool?)null;

    public void TakeDueFollowThroughs(float now, List<TrollFollowThrough> due)
    {
        lock (_blocks)
        {
            if (_blocks.Count == 0)
                return;

            bool active = _followThrough && _fixedDamage && _settings.TrollStrikesEnabled;
            for (int i = _blocks.Count - 1; i >= 0; i--)
            {
                var block = _blocks[i];
                if (!IsRemembered(block, now))
                {
                    _blocks.RemoveAt(i);
                    continue;
                }

                if (!active || block.Served || now - block.Time < _followThroughDelay)
                    continue;

                block.Served = true;
                block.Time = now;
                due.Add(new TrollFollowThrough(block.Attacker, block.Victim, block.Shield));
            }
        }
    }

    public int FollowThroughDamage(bool shield, float roll, int? victimRaceId)
    {
        float damage = shield ? Roll(roll) * _shieldBearerShare : Roll(roll);
        float taken = _raceModifiers.IncomingDamageMultiplier(victimRaceId);
        if (FiniteFloatValidator.IsFinite(taken) && taken > 0f)
            damage *= taken;

        return damage > 0f ? Math.Max((int)Math.Round(damage), 1) : 0;
    }

    public bool FollowThroughFloors(bool shield, string? victimMonsterId, int damage, int? victimRaceId)
    {
        bool shieldKeepsHimUp = shield && !_shieldBlockerKnockedDown;
        if (!_knockdownEnabled || shieldKeepsHimUp || IsThrowImmune(victimMonsterId))
            return false;

        return damage >= _knockdownMinDamage * RaceResistance(victimRaceId);
    }

    public bool IsThrowImmune(string? victimMonsterId)
        => victimMonsterId != null && _immuneVictimIds.Contains(victimMonsterId);

    public void Reset()
    {
        lock (_blocks)
            _blocks.Clear();
        lock (_throws)
            _throws.Clear();
    }

    /// <summary>
    /// Remembers that the blow throws this man, for the mission side to play the fall or the knock-back itself. One entry per
    /// pair: the knockdown verdict, asked after the knock-back's, turns it into a fall.
    /// </summary>
    private void NoteThrow(in TrollStrikeBlowContext context, bool floored)
    {
        if (!_throwAnimation || context.AttackerIdentity == null || context.VictimIdentity == null)
            return;

        lock (_throws)
        {
            for (int i = 0; i < _throws.Count; i++)
            {
                if (!ReferenceEquals(_throws[i].Attacker, context.AttackerIdentity) || !ReferenceEquals(_throws[i].Victim, context.VictimIdentity))
                    continue;

                _throws[i] = new TrollThrowRequest(context.AttackerIdentity, context.VictimIdentity, floored || _throws[i].Floored, context.SwingX, context.SwingY);
                return;
            }

            if (_throws.Count >= MaxPendingThrows)
                _throws.Clear();
            _throws.Add(new TrollThrowRequest(context.AttackerIdentity, context.VictimIdentity, floored, context.SwingX, context.SwingY));
        }
    }

    /// <summary>
    /// The blocker is one of the swing's targets (the first in-game test showed eight blockers struck by one swing, because a
    /// crushed block counted for nothing). He is counted here, once, and his own body blow is not counted again. The swing's
    /// last target leaves no momentum; one past the cap is owed no follow-through. A second crush before any blow keeps the
    /// momentum from before the first. With the sweep off, or no victim known, nothing is counted.
    /// </summary>
    private float CrushBlock(Chain chain, bool sameSwing, bool crushPending, bool defendItemIsShield, float originalMomentum, object? victim, out bool followThroughOwed)
    {
        int hits = sameSwing ? chain.Hits : 0;
        bool counts = _sweepEnabled && victim != null;
        bool sameManAgain = sameSwing && ReferenceEquals(chain.CrushedVictim, victim);
        if (counts && !sameManAgain)
            hits++;

        chain.Hits = hits;
        chain.CrushedVictim = victim;
        followThroughOwed = !counts || hits <= _maxTargets;
        if (counts && hits >= _maxTargets)
        {
            chain.BeforeCrush = 0f;
            chain.LastCarried = 0f;
            return 0f;
        }

        float crushed = originalMomentum * (defendItemIsShield ? _shieldCrushMultiplier : _weaponCrushMultiplier);
        chain.BeforeCrush = crushPending ? chain.BeforeCrush : originalMomentum;
        chain.LastCarried = crushed;
        return crushed;
    }

    /// <summary>The swing ends at the target cap, or once the momentum is below what the last allowed target is hit with.</summary>
    private float CountHit(Chain chain, bool sameSwing, float swingMomentum, object? victim)
    {
        bool alreadyCounted = sameSwing && victim != null && ReferenceEquals(chain.CrushedVictim, victim);
        int hit = !sameSwing ? 1 : alreadyCounted ? chain.Hits : chain.Hits + 1;
        float next = swingMomentum * _carryFactor;
        bool aboveTheFloor = next >= _momentumFloor;
        if (hit >= _maxTargets || !aboveTheFloor)
            next = 0f;

        chain.Hits = hit;
        chain.BeforeCrush = 0f;
        chain.CrushedVictim = null;
        chain.LastCarried = next;
        return next;
    }

    /// <summary>
    /// Remembers the block, and first drops what is older than the memory, for a mission whose logic does not tick the
    /// follow-through (an arena). A block whose follow-through was already delivered stays as it is: one swing strikes a man once.
    /// </summary>
    private void NoteCrushedBlock(object attacker, object? victim, bool shield, float now)
    {
        if (victim == null)
            return;

        lock (_blocks)
        {
            for (int i = _blocks.Count - 1; i >= 0; i--)
            {
                if (!IsRemembered(_blocks[i], now))
                    _blocks.RemoveAt(i);
            }

            var block = FindBlock(attacker, victim);
            if (block == null)
            {
                _blocks.Add(new CrushedBlock { Attacker = attacker, Victim = victim, Shield = shield, Time = now });
                return;
            }

            if (block.Served)
                return;
            block.Shield = shield;
            block.Time = now;
        }
    }

    /// <summary>The engine's own blow landed on the blocker, so no follow-through is owed.</summary>
    private void ForgetBlockTheBlowReached(object attacker, object? victim)
    {
        if (victim == null)
            return;

        lock (_blocks)
        {
            var block = FindBlock(attacker, victim);
            if (block != null && !block.Served)
                _blocks.Remove(block);
        }
    }

    private CrushedBlock? FindBlock(object? attacker, object? victim)
    {
        if (attacker == null || victim == null)
            return null;

        foreach (var block in _blocks)
        {
            if (ReferenceEquals(block.Attacker, attacker) && ReferenceEquals(block.Victim, victim))
                return block;
        }

        return null;
    }

    /// <summary>A clock that ran backwards is a new mission.</summary>
    private static bool IsRemembered(CrushedBlock block, float now)
        => now >= block.Time && now - block.Time <= BlockMemorySeconds;

    private float Roll(float roll)
    {
        float share = FiniteFloatValidator.IsFinite(roll) ? Math.Min(Math.Max(roll, 0f), 1f) : 0.5f;
        return _minDamage + (_maxDamage - _minDamage) * share;
    }

    private bool Throws(in TrollStrikeBlowContext context)
    {
        bool isWeaponStrike = !context.IsMissile && !context.IsHorseCharge && !context.IsAlternativeAttack;
        if (!_knockdownEnabled || !isWeaponStrike || context.VictimShruggedOff || context.InflictedDamage <= 0 || context.StoppedByShield)
            return false;
        if (IsThrowImmune(context.VictimMonsterId))
            return false;

        return Applies(context.AttackerMonsterId);
    }

    private bool Floors(in TrollStrikeBlowContext context)
    {
        if (ShieldTookTheBlow(in context) && !_shieldBlockerKnockedDown)
            return false;

        return context.InflictedDamage >= _knockdownMinDamage * RaceResistance(context.VictimRaceId);
    }

    /// <summary>
    /// With both agents known, the service's own record of the crushed block answers; the engine's CrushThrough flag marks every
    /// later blow of a swing that crushed a block, so it is only the fallback.
    /// </summary>
    private bool ShieldTookTheBlow(in TrollStrikeBlowContext context)
    {
        if (context.AttackerIdentity == null || context.VictimIdentity == null)
            return context.IsCrushThrough && context.VictimWieldsShield;

        lock (_blocks)
        {
            var block = FindBlock(context.AttackerIdentity, context.VictimIdentity);
            return block != null && block.Shield;
        }
    }

    /// <summary>A race row of 0 means no resistance, as in the charge and Hammerhand rules; an unusable value reads as 1.</summary>
    private float RaceResistance(int? victimRaceId)
    {
        float resistance = _raceModifiers.Resolve(victimRaceId).KnockdownResistanceMultiplier;
        return FiniteFloatValidator.IsFinite(resistance) && resistance >= 0f ? resistance : 1f;
    }

    private static float MomentumOfTheLastAllowedTarget(float carryFactor, int maxTargets)
        => (float)Math.Pow(carryFactor, Math.Max(maxTargets - 1, 0));

    private static HashSet<string> WithSettlementVariants(List<string>? ids)
    {
        var expanded = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids ?? new List<string>())
        {
            var baseId = WithoutSettlementSuffix(id);
            if (baseId == null)
                continue;
            expanded.Add(baseId);
            foreach (var suffix in SettlementSuffixes)
                expanded.Add(baseId + suffix);
        }

        return expanded;
    }

    private static string? WithoutSettlementSuffix(string? monsterId)
    {
        if (string.IsNullOrEmpty(monsterId))
            return null;

        foreach (var suffix in SettlementSuffixes)
        {
            if (monsterId!.EndsWith(suffix, StringComparison.Ordinal))
                return monsterId.Substring(0, monsterId.Length - suffix.Length);
        }

        return monsterId;
    }
}
