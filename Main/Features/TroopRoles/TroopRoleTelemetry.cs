using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using TAOM.Core.Collections;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// One mission's counts for the check lines (#1649). The damage hooks run on any thread, so every count is one Interlocked
/// add: no string, no log and no allocation on a hot path. <see cref="Reset"/> runs when a mission ends, so one mission's
/// numbers never reach the next; the mission serial survives it, because the end lines are written under the key their mission
/// began with. A singleton, like the runtime that holds it. The range probe of #1680 is the one value that is no count: the mission's main thread writes it
/// (when the gate opens, or when a longbowman built after it is probed) and reads it at the end, so it takes no lock.
/// </summary>
public sealed class TroopRoleTelemetry
{
    /// <summary>The formation classes the slot counts keep: more than the engine's own enum has.</summary>
    public const int SlotCount = 16;

    private readonly long[] _slots = new long[SlotCount];
    private readonly long[] _counts = new long[(int)Counter.Last + 1];
    private readonly HashSet<object> _assigned = new HashSet<object>(ReferenceIdentity.Instance);
    private int _formationGate;
    private int _missionSerial;
    private long _driftMilli;
    private long _swayTotalTicks;
    private long _swaySlowestTicks;
    private long _effectTotalTicks;
    private long _effectSlowestTicks;
    private bool _rangeProbed;
    private bool _rangeOwed;
    private bool _rangeGained;
    private float _rangeBefore;
    private float _rangeAfter;
    private float _rangePercent;
    private float _rangeSpread;
    private float _rangeSpeed;

    /// <summary>The scalar counts, each one slot of <see cref="_counts"/>, so <see cref="Reset"/> clears them in one loop. Keep <c>Last</c> the final member.</summary>
    private enum Counter
    {
        Calls,
        Scaled,
        Charge,
        Bonus,
        Weak,
        Might,
        Resist,
        Dynamic,
        Bane,
        NerveHeld,
        KnockResisted,
        StaggerResisted,
        FearResisted,
        SwayDeaths,
        DriftVisits,
        LeaderPasses,
        Shaken,
        RageBlows,
        AuraMeleeBlows,
        AuraChargeBlows,
        AuraStaminaBoosts,
        WardRolls,
        Warded,
        KnockdownRolls,
        Knockdowns,
        Pierced,
        Marksman,
        Placed,
        RoutedBack,
        SetBlows,
        NonTipBlows,
        RearRolls,
        Rears,
        ReachKnockbacks,
        ReachThrusts,
        ReachAsks,
        AiBraces,
        AiScreens,
        AiRings,
        Ram,
        MountWeak,
        ShieldBreaks,
        Sundered,
        SunderBolts,
        StunRolls,
        StunsWon,
        Stuns,
        SuppressArrows,
        SuppressShields,
        Punctures,
        PunctureBolts,
        CareerHits,
        ChargedRolls,
        ChargedWon,
        ChargedWeaker,
        TerrorDeaths,
        ChargesHeld,
        BlocksHeld,
        FrenzySwings,
        RecklessBlows,
        PoisonHits,
        PoisonBlades,
        Crushes,
        HoldNoWall,
        HoldDetached,
        HoldMounted,
        HoldBeast,
        WallOpen,
        WallDetached,
        WallNoShield,
        WallMounted,
        RageUnlanded,
        RageBlocked,
        RageOther,
        CareerNoRows,
        CareerNoLeader,
        CareerNoCareer,
        CareerNoTheme,
        CareerFault,
        Last = CareerFault,
    }

    /// <summary>The key of this mission's check lines: each battle writes its own.</summary>
    public string MissionKey { get; private set; } = "m0";

    /// <summary>Main thread, at a mission's first tick.</summary>
    public string BeginMission() => MissionKey = "m" + Interlocked.Increment(ref _missionSerial).ToString(CultureInfo.InvariantCulture);

    /// <summary>An entry to the damage hook while the gate is open.</summary>
    public void CountCall() => Count(Counter.Calls);

    /// <summary>A blow the traits looked at: it counts once if its damage changed, and once for each rule that changed it (might, resist and a dynamic rule included).</summary>
    public void CountBlow(DamageRules applied, bool changed)
    {
        if (changed)
            Count(Counter.Scaled);
        if ((applied & DamageRules.Charge) != 0)
            Count(Counter.Charge);
        if ((applied & DamageRules.Bonus) != 0)
            Count(Counter.Bonus);
        if ((applied & DamageRules.Weak) != 0)
            Count(Counter.Weak);
        if ((applied & DamageRules.Might) != 0)
            Count(Counter.Might);
        if ((applied & DamageRules.Resist) != 0)
            Count(Counter.Resist);
        if ((applied & DamageRules.Dynamic) != 0)
            Count(Counter.Dynamic);
        if ((applied & DamageRules.Rage) != 0)
            Count(Counter.RageBlows);
        if ((applied & DamageRules.AuraMelee) != 0)
            Count(Counter.AuraMeleeBlows);
        if ((applied & DamageRules.AuraCharge) != 0)
            Count(Counter.AuraChargeBlows);
        if ((applied & DamageRules.Bane) != 0)
            Count(Counter.Bane);
        if ((applied & DamageRules.SetSpear) != 0)
            Count(Counter.SetBlows);
        if ((applied & DamageRules.NonTip) != 0)
            Count(Counter.NonTipBlows);
        if ((applied & DamageRules.Ram) != 0)
            Count(Counter.Ram);
        if ((applied & DamageRules.MountWeak) != 0)
            Count(Counter.MountWeak);
    }

    /// <summary>
    /// A stamina recovery aura changed the rate Stamina asked about (#1652 slice 7): one Interlocked add, from the main thread's look at a soldier at rest. It counts looks,
    /// not recoveries: Stamina's own pause after an action and its bands still apply to the look.
    /// </summary>
    public void CountStaminaBoost() => Count(Counter.AuraStaminaBoosts);

    /// <summary>
    /// A per-death call the morale model answered with a loss or a gain a sway row changed (#1652 slice 5). The engine can ask from any thread, so this is one
    /// interlocked add. It counts calls, not soldiers: one death moves up to ten soldiers' morale.
    /// </summary>
    public void CountSwayDeath() => Count(Counter.SwayDeaths);

    /// <summary>A per-death call whose morale loss a killer's terror raised (#1720). Any thread may call it, so this is one interlocked add.</summary>
    public void CountTerrorDeath() => Count(Counter.TerrorDeaths);

    /// <summary>A melee strike on a body whose damage a reckless beast raised. Any thread may call it, so this is one interlocked add.</summary>
    public void CountRecklessBlow() => Count(Counter.RecklessBlows);

    /// <summary>A poisoning hit that the effect inbox took: <paramref name="blade"/> is true for a melee strike or spider bite, false for a missile. Any thread.</summary>
    public void CountPoison(bool blade) => Count(blade ? Counter.PoisonBlades : Counter.PoisonHits);

    /// <summary>
    /// A soldier whose morale the drift changed (#1652 slice 5), and by how much (signed, in morale points). The sum is kept in thousandths of a point.
    /// A change that is not a finite number counts nothing.
    /// </summary>
    public void CountDriftVisit(float change)
    {
        if (float.IsNaN(change) || float.IsInfinity(change))
            return;
        Count(Counter.DriftVisits);
        Interlocked.Add(ref _driftMilli, (long)Math.Round(change * 1000.0));
    }

    /// <summary>A chieftain pass started: one for a team whose general fell, once per team per mission (#1652 slice 6).</summary>
    public void CountLeaderPass() => Count(Counter.LeaderPasses);

    /// <summary>A soldier who lost morale in a chieftain pass (#1652 slice 6).</summary>
    public void CountShaken() => Count(Counter.Shaken);

    /// <summary>
    /// The sway work of one frame that visited a soldier, in stopwatch ticks, for the check line's timing (drift visits and chieftain visits together).
    /// Main thread only, like the rally pulse's timing; the slowest is the largest frame.
    /// </summary>
    public void NoteSwayFrame(long ticks)
    {
        if (ticks < 0)
            return;
        Interlocked.Add(ref _swayTotalTicks, ticks);
        if (ticks > Interlocked.Read(ref _swaySlowestTicks))
            Interlocked.Exchange(ref _swaySlowestTicks, ticks);
    }

    /// <summary>The role effects' work of one frame that had some, in stopwatch ticks (#1690). Main thread only, as the sway's.</summary>
    public void NoteEffectFrame(long ticks)
    {
        if (ticks < 0)
            return;
        Interlocked.Add(ref _effectTotalTicks, ticks);
        if (ticks > Interlocked.Read(ref _effectSlowestTicks))
            Interlocked.Exchange(ref _effectSlowestTicks, ticks);
    }

    /// <summary>A blow met less armour because its victim was dented (#1690).</summary>
    public void CountSundered() => Count(Counter.Sundered);

    /// <summary>A missile with a dent went into the effect inbox (#1690). The main thread may still refuse the victim.</summary>
    public void CountSunderBolt() => Count(Counter.SunderBolts);

    /// <summary>A missile of a suppressing role went into the effect inbox (#1690), from a man's body or from his shield. The main thread may still refuse him.</summary>
    public void CountSuppressed(bool onShield)
    {
        Count(Counter.SuppressArrows);
        if (onShield)
            Count(Counter.SuppressShields);
    }

    /// <summary>A hit with a puncture went into the effect inbox (#1690), melee or missile. The main thread may still refuse the victim.</summary>
    public void CountPuncture(bool missile)
    {
        Count(Counter.Punctures);
        if (missile)
            Count(Counter.PunctureBolts);
    }

    /// <summary>A hit that a career's share adds to went into the effect inbox (#1690 slice 5): the hero's own or a soldier's of his party. Counts hits the inbox took, as <see cref="CountSuppressed"/> does.</summary>
    public void CountCareerHit() => Count(Counter.CareerHits);

    /// <summary>A roll drawn for a rider's unsteady trait (#1719), and whether it won.</summary>
    public void CountChargedRoll(bool won)
    {
        Count(Counter.ChargedRolls);
        if (won)
            Count(Counter.ChargedWon);
    }

    /// <summary>A melee blow whose damage an Unsteadied attacker dealt weaker (#1719).</summary>
    public void CountChargedWeaker() => Count(Counter.ChargedWeaker);

    /// <summary>A stun roll (#1690): whether it won, and whether the blow was also hard enough to knock the man down.</summary>
    public void CountStunRoll(bool won, bool stunned)
    {
        Count(Counter.StunRolls);
        if (won)
            Count(Counter.StunsWon);
        if (stunned)
            Count(Counter.Stuns);
    }

    /// <summary>
    /// The nerve hook answered true: the engine found a troop under 0.01 morale and not retreating, and he was kept from panicking. The engine then sets
    /// his morale to 0.01 (CommonAIComponent.cs:84-93) and asks again only when it falls below the floor again, so this counts drops to the floor that
    /// were held, not ticks and not troops.
    /// </summary>
    public void CountNerve() => Count(Counter.NerveHeld);

    /// <summary>
    /// A troop's resistance changed the value the engine reads for a knockdown, a knock-back or a dismount (#1652 slice 4): one count for the three, each time a
    /// stat model asked and the answer differed from the engine's own. It counts asks, not decisions: the engine may ask and then not use the value.
    /// </summary>
    public void CountKnock() => Count(Counter.KnockResisted);

    /// <summary>A troop's stagger resistance changed the threshold the engine read for a blow (#1652 slice 4).</summary>
    public void CountStaggerResist() => Count(Counter.StaggerResisted);

    /// <summary>A troop's fear resistance scaled one fear drain on him: a dread pulse, an ability, suppress, demoralize or unsteady (#1652 slice 4, every fear since #1719). The drain may then be zero for another reason.</summary>
    public void CountFear() => Count(Counter.FearResisted);

    public void CountWardRoll(bool warded)
    {
        Count(Counter.WardRolls);
        if (warded)
            Count(Counter.Warded);
    }

    public void CountKnockdownRoll(bool knockedDown)
    {
        Count(Counter.KnockdownRolls);
        if (knockedDown)
            Count(Counter.Knockdowns);
    }

    public void CountPierced() => Count(Counter.Pierced);

    public void CountShieldBreak() => Count(Counter.ShieldBreaks);

    /// <summary>A horse charge whose weight a shieldbearer in a Shield Wall or a Square took: Branch A is off for it, and Branch B may still floor him.</summary>
    public void CountChargeHeld() => Count(Counter.ChargesHeld);

    /// <summary>A crushing swing that a foot soldier's <c>holdBlock</c> turned into a held block (#1727). Thread-safe.</summary>
    public void CountBlockHeld() => Count(Counter.BlocksHeld);

    /// <summary>A wounded berserker's swing that <c>frenzy</c> marked as crushing through (#1727). Thread-safe.</summary>
    public void CountFrenzySwing() => Count(Counter.FrenzySwings);

    /// <summary>A crushing verdict the held-block hook saw with its gate open (#1727), on any man. One swing may ask for more than one verdict. Thread-safe.</summary>
    public void CountCrush() => Count(Counter.Crushes);

    /// <summary>A crushing verdict that <c>holdBlock</c> did not hold on a man who can hold his block, by why (#1727). Thread-safe.</summary>
    public void CountHoldMiss(HoldMiss miss) => Count(miss switch
    {
        HoldMiss.Detached => Counter.HoldDetached,
        HoldMiss.Mounted => Counter.HoldMounted,
        HoldMiss.Beast => Counter.HoldBeast,
        _ => Counter.HoldNoWall,
    });

    /// <summary>A suppressing missile that no shield wall shut out, by why (#1719). A shut-out one is the effect store's own count, so <see cref="WallState.Walled"/> counts nothing here. Thread-safe.</summary>
    public void CountWallMiss(WallState state)
    {
        if (state != WallState.Walled)
            Count(state switch { WallState.Mounted => Counter.WallMounted, WallState.Detached => Counter.WallDetached, WallState.NoShield => Counter.WallNoShield, _ => Counter.WallOpen });
    }

    /// <summary>A melee damage-model call of a raging beast that was no landed strike, by why (#1719). Thread-safe.</summary>
    public void CountRageMiss(RageMiss miss) => Count(miss switch { RageMiss.Unlanded => Counter.RageUnlanded, RageMiss.Blocked => Counter.RageBlocked, _ => Counter.RageOther });

    /// <summary>A man no career led at his spawn, by why (#1690 slice 5). Main thread, once for each man.</summary>
    public void CountCareerMiss(CareerMiss miss) => Count(miss switch
    {
        CareerMiss.NoRows => Counter.CareerNoRows,
        CareerMiss.NoLeader => Counter.CareerNoLeader,
        CareerMiss.NoCareer => Counter.CareerNoCareer,
        CareerMiss.NoTheme => Counter.CareerNoTheme,
        _ => Counter.CareerFault,
    });

    public void CountMarksman() => Count(Counter.Marksman);

    /// <summary>True until a soldier's range was seen to grow (#1680): neither the walk at the gate nor the probe queue reads a further soldier after that. Main thread.</summary>
    public bool WantsRangeProbe => !_rangeGained;

    /// <summary>
    /// One longbowman's native range before and after a stat update (#1680), at the gate or in the probe of a soldier built after it, his range percent, the sum of his <c>WeaponInaccuracy</c> and
    /// <c>AiShooterError</c> after it and his weapon's missile speed. The first soldier whose range grew is kept and nothing replaces him; until one has, the
    /// first soldier read stands, so a mission in which every longbowman is on his bow's speed floor still has numbers to show. A soldier who was owed a gain
    /// and got none replaces a kept soldier on his speed floor, so the check can fail. Main thread.
    /// </summary>
    public void NoteRange(float before, float after, float percent, float spreadSum, float missileSpeed)
    {
        var gained = MarksmanMath.Gained(before, after);
        var owed = MarksmanMath.ReachFactor(spreadSum * (1f + percent / 100f), percent, missileSpeed) > MarksmanMath.GainStep;
        if (_rangeGained || (_rangeProbed && !gained && (_rangeOwed || !owed)))
            return;
        _rangeProbed = true;
        _rangeOwed = owed;
        _rangeGained = gained;
        _rangeBefore = before;
        _rangeAfter = after;
        _rangePercent = percent;
        _rangeSpread = spreadSum;
        _rangeSpeed = missileSpeed;
    }

    /// <summary>A roll drawn for a set spear's chance to rear a mount (#1652 slice 10), and whether it reared him. Every condition held when it was drawn.</summary>
    public void CountRearRoll(bool rears)
    {
        Count(Counter.RearRolls);
        if (rears)
            Count(Counter.Rears);
    }

    /// <summary>
    /// A knock-back decision in which a reach raised the engine's penetration (#1652 slice 10). It counts decisions, not men pushed: the seam answers before the engine compares
    /// the damage with the victim's resistance, and nothing at the seam sees the result.
    /// </summary>
    public void CountReachKnockback() => Count(Counter.ReachKnockbacks);

    /// <summary>A melee polearm thrust by a troop with a reach on a man on foot, seen by the damage hook (#1652 slice 10). It says whether a thrust the reach could act on happened at all.</summary>
    public void CountReachThrust() => Count(Counter.ReachThrusts);

    /// <summary>The engine asked for the knock-back penetration of a troop with a reach and a polearm, before the thrust and tip tests (#1652 slice 10).</summary>
    public void CountReachAsk() => Count(Counter.ReachAsks);

    /// <summary>An AI formation set its spears against a charge (#1652): one for each time a formation went into the square.</summary>
    public void CountAiBrace() => Count(Counter.AiBraces);

    /// <summary>An AI spear formation began to screen a friendly ranged formation from enemy horse (#1652).</summary>
    public void CountAiScreen() => Count(Counter.AiScreens);

    /// <summary>An AI spear formation closed a ring round the friends it screens (#1652): one for each ring formed, so a screen count says ring or line.</summary>
    public void CountAiRing() => Count(Counter.AiRings);

    /// <summary>
    /// A troop the spawn model placed by role, in this formation class index; an index out of range is not counted. The engine
    /// asks for one troop's formation more than once (the deployment plan, then the spawn), so a troop counts the first time only.
    /// </summary>
    public void CountPlaced(object troop, int slot)
    {
        if ((uint)slot >= (uint)SlotCount || !FirstTime(troop))
            return;
        Count(Counter.Placed);
        Interlocked.Increment(ref _slots[slot]);
    }

    /// <summary>An AI troop put back in the formation a doctrine routed it to, after the engine's own answer.</summary>
    public void CountRoutedBack(object troop)
    {
        if (FirstTime(troop))
            Count(Counter.RoutedBack);
    }

    private void Count(Counter counter) => Interlocked.Increment(ref _counts[(int)counter]);

    private long Read(Counter counter) => Interlocked.Read(ref _counts[(int)counter]);

    private bool FirstTime(object troop)
    {
        lock (_assigned)
            return _assigned.Add(troop);
    }

    public void NoteFormationGate(PlayerFormationGate gate) => Volatile.Write(ref _formationGate, (int)gate);

    public TroopRoleSnapshot Snapshot()
    {
        var slots = new long[SlotCount];
        for (var i = 0; i < slots.Length; i++)
            slots[i] = Interlocked.Read(ref _slots[i]);
        return new TroopRoleSnapshot
        {
            Calls = Read(Counter.Calls),
            Scaled = Read(Counter.Scaled),
            Charge = Read(Counter.Charge),
            Bonus = Read(Counter.Bonus),
            Weak = Read(Counter.Weak),
            Might = Read(Counter.Might),
            Resist = Read(Counter.Resist),
            Dynamic = Read(Counter.Dynamic),
            Bane = Read(Counter.Bane),
            Ram = Read(Counter.Ram),
            MountWeak = Read(Counter.MountWeak),
            SetBlows = Read(Counter.SetBlows),
            NonTipBlows = Read(Counter.NonTipBlows),
            RearRolls = Read(Counter.RearRolls),
            Rears = Read(Counter.Rears),
            ReachKnockbacks = Read(Counter.ReachKnockbacks),
            ReachThrusts = Read(Counter.ReachThrusts),
            ReachAsks = Read(Counter.ReachAsks),
            AiBraces = Read(Counter.AiBraces),
            AiScreens = Read(Counter.AiScreens),
            AiRings = Read(Counter.AiRings),
            NerveHeld = Read(Counter.NerveHeld),
            KnockResisted = Read(Counter.KnockResisted),
            StaggerResisted = Read(Counter.StaggerResisted),
            FearResisted = Read(Counter.FearResisted),
            SwayDeaths = Read(Counter.SwayDeaths),
            TerrorDeaths = Read(Counter.TerrorDeaths),
            RecklessBlows = Read(Counter.RecklessBlows),
            PoisonHits = Read(Counter.PoisonHits),
            PoisonBlades = Read(Counter.PoisonBlades),
            DriftVisits = Read(Counter.DriftVisits),
            DriftSum = Interlocked.Read(ref _driftMilli) / 1000.0,
            LeaderPasses = Read(Counter.LeaderPasses),
            Shaken = Read(Counter.Shaken),
            RageBlows = Read(Counter.RageBlows),
            AuraMeleeBlows = Read(Counter.AuraMeleeBlows),
            AuraChargeBlows = Read(Counter.AuraChargeBlows),
            AuraStaminaBoosts = Read(Counter.AuraStaminaBoosts),
            DriftSlowestMs = Interlocked.Read(ref _swaySlowestTicks) * 1000.0 / Stopwatch.Frequency,
            DriftTotalMs = Interlocked.Read(ref _swayTotalTicks) * 1000.0 / Stopwatch.Frequency,
            WardRolls = Read(Counter.WardRolls),
            Warded = Read(Counter.Warded),
            KnockdownRolls = Read(Counter.KnockdownRolls),
            Knockdowns = Read(Counter.Knockdowns),
            Pierced = Read(Counter.Pierced),
            ShieldBreaks = Read(Counter.ShieldBreaks),
            ChargesHeld = Read(Counter.ChargesHeld),
            BlocksHeld = Read(Counter.BlocksHeld),
            FrenzySwings = Read(Counter.FrenzySwings),
            Crushes = Read(Counter.Crushes),
            HoldNoWall = Read(Counter.HoldNoWall),
            HoldDetached = Read(Counter.HoldDetached),
            HoldMounted = Read(Counter.HoldMounted),
            HoldBeast = Read(Counter.HoldBeast),
            WallOpen = Read(Counter.WallOpen),
            WallDetached = Read(Counter.WallDetached),
            WallNoShield = Read(Counter.WallNoShield),
            WallMounted = Read(Counter.WallMounted),
            RageUnlanded = Read(Counter.RageUnlanded),
            RageBlocked = Read(Counter.RageBlocked),
            RageOther = Read(Counter.RageOther),
            CareerNoRows = Read(Counter.CareerNoRows),
            CareerNoLeader = Read(Counter.CareerNoLeader),
            CareerNoCareer = Read(Counter.CareerNoCareer),
            CareerNoTheme = Read(Counter.CareerNoTheme),
            CareerFault = Read(Counter.CareerFault),
            Sundered = Read(Counter.Sundered),
            SunderBolts = Read(Counter.SunderBolts),
            StunRolls = Read(Counter.StunRolls),
            StunsWon = Read(Counter.StunsWon),
            Stuns = Read(Counter.Stuns),
            SuppressArrows = Read(Counter.SuppressArrows),
            SuppressShields = Read(Counter.SuppressShields),
            Punctures = Read(Counter.Punctures),
            PunctureBolts = Read(Counter.PunctureBolts),
            CareerHits = Read(Counter.CareerHits),
            ChargedRolls = Read(Counter.ChargedRolls),
            ChargedWon = Read(Counter.ChargedWon),
            ChargedWeaker = Read(Counter.ChargedWeaker),
            EffectSlowestMs = Interlocked.Read(ref _effectSlowestTicks) * 1000.0 / Stopwatch.Frequency,
            EffectTotalMs = Interlocked.Read(ref _effectTotalTicks) * 1000.0 / Stopwatch.Frequency,
            MarksmanPasses = Read(Counter.Marksman),
            RangeProbed = _rangeProbed,
            RangeBefore = _rangeBefore,
            RangeAfter = _rangeAfter,
            RangePercent = _rangePercent,
            RangeSpread = _rangeSpread,
            RangeSpeed = _rangeSpeed,
            Placed = Read(Counter.Placed),
            Slots = slots,
            RoutedBack = Read(Counter.RoutedBack),
            FormationGate = (PlayerFormationGate)Volatile.Read(ref _formationGate),
        };
    }

    public void Reset()
    {
        for (var i = 0; i < _counts.Length; i++)
            Interlocked.Exchange(ref _counts[i], 0);
        for (var i = 0; i < _slots.Length; i++)
            Interlocked.Exchange(ref _slots[i], 0);
        Interlocked.Exchange(ref _driftMilli, 0);
        Interlocked.Exchange(ref _swayTotalTicks, 0);
        Interlocked.Exchange(ref _swaySlowestTicks, 0);
        Interlocked.Exchange(ref _effectTotalTicks, 0);
        Interlocked.Exchange(ref _effectSlowestTicks, 0);
        Volatile.Write(ref _formationGate, (int)PlayerFormationGate.Unknown);
        _rangeProbed = _rangeGained = _rangeOwed = false;
        _rangeBefore = _rangeAfter = _rangePercent = _rangeSpread = _rangeSpeed = 0f;
        lock (_assigned)
            _assigned.Clear();
    }
}
