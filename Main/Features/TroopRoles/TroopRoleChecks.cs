using System;
using System.Globalization;
using System.Text;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.TroopRoles;

/// <summary>
/// Troop roles' in-game check lines (#1649, docs/features/ingame-verdicts.md), read by tools/ingame_verdict.py. Each takes
/// plain numbers, so every pass, fail and skip branch has a unit test. The key is the mission's serial, so each battle writes
/// its own lines. <see cref="Armed"/> runs at the first tick; <see cref="AtMissionEnd"/> writes the other thirty-three once, from
/// counts the hooks kept with one Interlocked add each: nothing here runs on a hot path. An id has hyphens, not underscores,
/// because the outcome log accepts only <c>[a-z0-9]+(\.[a-z0-9-]+)+</c> and counts anything else as an error that writes nothing.
/// </summary>
public static class TroopRoleChecks
{
    public const string ArmedId = "taom.troop-roles.armed";
    public const string DamageId = "taom.troop-roles.damage";
    public const string WardId = "taom.troop-roles.ward";
    public const string KnockdownId = "taom.troop-roles.knockdown";
    public const string PierceId = "taom.troop-roles.pierce";
    public const string RallyId = "taom.troop-roles.rally";
    public const string FormationsId = "taom.troop-roles.formations";
    public const string GeneralId = "taom.troop-roles.general";
    public const string BoardId = "taom.troop-roles.board";
    public const string NerveId = "taom.troop-roles.nerve";
    public const string ResistId = "taom.troop-roles.resist";
    public const string SwayId = "taom.troop-roles.sway";
    public const string AuraId = "taom.troop-roles.aura";
    public const string PoisonId = "taom.troop-roles.poison";
    public const string SpearId = "taom.troop-roles.spear";
    public const string MarksmanId = "taom.troop-roles.marksman";
    public const string ShieldId = "taom.troop-roles.shield";
    public const string RangeId = "taom.troop-roles.range";
    public const string EffectsId = "taom.troop-roles.effects";
    public const string BleedId = "taom.troop-roles.bleed";
    public const string SunderId = "taom.troop-roles.sunder";
    public const string SlowId = "taom.troop-roles.slow";
    public const string ChargedId = "taom.troop-roles.charged";
    public const string StunId = "taom.troop-roles.stun";
    public const string MoraleId = "taom.troop-roles.morale";
    public const string CareerId = "taom.troop-roles.career";
    public const string WheelsId = "taom.troop-roles.wheels";
    public const string TerrorId = "taom.troop-roles.terror";
    public const string RecklessId = "taom.troop-roles.reckless";
    public const string WallsId = "taom.troop-roles.walls";
    public const string HoldsId = "taom.troop-roles.holds";
    public const string RageId = "taom.troop-roles.rage";
    public const string CareerLeadId = "taom.troop-roles.career-lead";
    public const string HeartenId = "taom.troop-roles.hearten";

    /// <summary>
    /// At a mission's first tick: whether the roles are live, and why not when they are not. <paramref name="profiles"/> is
    /// the number of rows the data files gave (troops, races and overrides). The pass line ends with the mission's static conditions
    /// (#1652): light, weather, ground and siege, each by its data-file name, <c>none</c> for one that was not read. A skip carries none.
    /// </summary>
    public static void Armed(IOutcomeLog log, string key, bool enabled, bool hasRows, bool missionEligible, int profiles, in MissionConditions conditions = default)
    {
        if (!enabled)
            log.Skip(ArmedId, key, "reason=toggle-off");
        else if (!hasRows)
            log.Skip(ArmedId, key, "reason=no-rows");
        else if (!missionEligible)
            log.Skip(ArmedId, key, "reason=gate-closed");
        else
            log.Pass(ArmedId, key, Text("armed=true profiles={0} light={1} weather={2} ground={3} siege={4}", profiles, ConditionNames.NameOf(conditions.Light),
                ConditionNames.NameOf(conditions.Weather), ConditionNames.NameOf(conditions.Ground), conditions.Siege ? "true" : "false"));
    }

    /// <summary>
    /// At a mission's end, when the gate was open: the thirty-three lines. A mission whose gate stayed shut writes none of them, so a
    /// mission with the switch off writes only the armed skip.
    /// </summary>
    public static void AtMissionEnd(IOutcomeLog log, string key, bool live, TroopRoleSnapshot s, Func<int, string> slotName)
    {
        if (!live)
            return;
        Damage(log, key, s);
        Ward(log, key, s.WardRolls, s.Warded);
        Knockdown(log, key, s.KnockdownRolls, s.Knockdowns);
        Pierce(log, key, s.Pierced);
        Shield(log, key, s.ShieldBreaks, s.ChargesHeld, s.BlocksHeld, s.FrenzySwings);
        Marksman(log, key, s.MarksmanPasses);
        Range(log, key, s);
        Rally(log, key, s.RallySources, s.RallyPulses, s.RallyAllies, s.RallyMorale, s.RallySlowestMs, s.RallySlowestAt, s.RallyTotalMs, s.RallyStoodDown, s.RallyFirstMs, s.RallyNearby);
        Formations(log, key, s.FormationGate, s.Placed, FormatSlots(s.Slots, slotName), s.RoutedBack);
        General(log, key, s.Commanders);
        Board(log, key, s.BoardTicks, s.BoardTeams, s.BoardMaxRatio, s.LeaderDeaths);
        Nerve(log, key, s.NerveHeld);
        Resist(log, key, s.KnockResisted, s.StaggerResisted, s.FearResisted);
        Sway(log, key, s);
        Aura(log, key, s);
        Poison(log, key, s);
        Spear(log, key, s);
        Effects(log, key, s);
        Bleed(log, key, s);
        Sunder(log, key, s);
        Stun(log, key, s);
        Morale(log, key, s);
        Career(log, key, s);
        Slow(log, key, s);
        Wheels(log, key, s);
        Charged(log, key, s);
        Terror(log, key, s.TerrorDeaths);
        Reckless(log, key, s);
        Walls(log, key, s);
        Holds(log, key, s);
        Rage(log, key, s);
        CareerLead(log, key, s);
        Hearten(log, key, s);
    }

    public static void Damage(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.Calls > 0)
            log.Pass(DamageId, key, Text("calls={0} seconds={1:0.0} scaled={2} charge={3} bonus={4} weak={5} might={6} resist={7} dynamic={8} bane={9} ram={10} mountweak={11}",
                s.Calls, s.Seconds, s.Scaled, s.Charge, s.Bonus, s.Weak, s.Might, s.Resist, s.Dynamic, s.Bane, s.Ram, s.MountWeak));
        else
            log.Skip(DamageId, key, "reason=no-blows");
    }

    /// <summary>More warded than rolled is a count that cannot be true, so it fails; the rest is pass or a skip with its reason.</summary>
    public static void Ward(IOutcomeLog log, string key, long rolls, long warded)
    {
        var detail = Text("rolls={0} warded={1}", rolls, warded);
        if (warded > rolls)
            log.Fail(WardId, key, detail);
        else if (rolls == 0)
            log.Skip(WardId, key, "reason=no-rolls");
        else if (warded == 0)
            log.Skip(WardId, key, "reason=none-warded");
        else
            log.Pass(WardId, key, detail);
    }

    /// <summary>More knocked down than rolled is a count that cannot be true, so it fails, as the ward line does.</summary>
    public static void Knockdown(IOutcomeLog log, string key, long rolls, long knockdowns)
    {
        if (knockdowns > rolls)
            log.Fail(KnockdownId, key, Text("rolls={0} knockdowns={1}", rolls, knockdowns));
        else if (knockdowns > 0)
            log.Pass(KnockdownId, key, Text("rolls={0} knockdowns={1}", rolls, knockdowns));
        else
            log.Skip(KnockdownId, key, rolls == 0 ? "reason=no-rolls" : "reason=none");
    }

    public static void Marksman(IOutcomeLog log, string key, long passes)
    {
        if (passes > 0)
            log.Pass(MarksmanId, key, Text("passes={0}", passes));
        else
            log.Skip(MarksmanId, key, "reason=none");
    }

    /// <summary>
    /// The longbowman's range (#1680), from one soldier's native range read before and after a stat update, at the gate or in the probe of a soldier built after it. It passes when the range grew, and
    /// the line carries his percent, the two ranges in metres, the gain and the gain the engine's rule gives for his numbers (<see cref="MarksmanMath.ReachFactor"/>),
    /// both in percent, his weapon's missile speed and the sum of his spread and AI shooter error after the update. With no growth it skips with
    /// <c>speed-cap</c> and the same numbers when that rule gives none (he is on his bow's speed floor), and fails when the rule gives a gain the game did
    /// not show, and with <c>stood-down</c> when a probe threw and the queue stood down for the mission. It skips with <c>none</c> when no longbowman was read (none with a missile weapon in hand at the gate, and none built later who drew his bow before the end while a place was free for his troop), and with <c>no-range</c> when a reading is no usable number.
    /// </summary>
    public static void Range(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.RangeStoodDown)
        {
            log.Fail(RangeId, key, "reason=stood-down");
            return;
        }

        if (!s.RangeProbed)
        {
            log.Skip(RangeId, key, "reason=none");
            return;
        }

        if (!Usable(s.RangeBefore) || !Usable(s.RangeAfter) || !Usable(s.RangeSpread) || !Usable(s.RangeSpeed))
        {
            log.Skip(RangeId, key, "reason=no-range");
            return;
        }

        var expected = MarksmanMath.ReachFactor(s.RangeSpread * (1f + s.RangePercent / 100f), s.RangePercent, s.RangeSpeed);
        var detail = Text("percent={0:0.0} before={1:0.0} after={2:0.0} gain={3:0.0} expected={4:0.0} speed={5:0} spread={6:0.00000}", s.RangePercent, s.RangeBefore,
            s.RangeAfter, NoNegativeZero(((double)s.RangeAfter / s.RangeBefore - 1d) * 100d, 1), NoNegativeZero((expected - 1d) * 100d, 1), s.RangeSpeed, s.RangeSpread);
        if (MarksmanMath.Gained(s.RangeBefore, s.RangeAfter))
            log.Pass(RangeId, key, detail);
        else if (!(expected > MarksmanMath.GainStep))
            log.Skip(RangeId, key, "reason=speed-cap " + detail);
        else
            log.Fail(RangeId, key, detail);
    }

    /// <summary>A reading the range line can use: a finite number above zero.</summary>
    private static bool Usable(float value) => value > 0f && !float.IsInfinity(value);

    public static void Pierce(IOutcomeLog log, string key, long pierced)
    {
        if (pierced > 0)
            log.Pass(PierceId, key, Text("pierced={0}", pierced));
        else
            log.Skip(PierceId, key, "reason=none");
    }

    public static void Shield(IOutcomeLog log, string key, long blows, long chargesHeld = 0, long blocksHeld = 0, long frenzySwings = 0)
    {
        if (blows > 0)
            log.Pass(ShieldId, key, Text("blows={0} charges_held={1} blocks_held={2} frenzy_swings={3}", blows, chargesHeld, blocksHeld, frenzySwings));
        else
            log.Skip(ShieldId, key, Text("reason=none charges_held={0} blocks_held={1} frenzy_swings={2}", chargesHeld, blocksHeld, frenzySwings));
    }

    /// <summary>
    /// The aura fails when it stood down after a throw, whatever else it did, because it then stopped for the mission. The pass
    /// line ends with the slowest pulsing frame in milliseconds, the seconds after the gate opened at which it ran, and the total of the frames
    /// in milliseconds, then the first pulsing frame on its own (the slowest excludes it) and the allies the queries returned in all.
    /// </summary>
    public static void Rally(IOutcomeLog log, string key, long sources, long pulses, long allies, double morale, double slowestMs, double slowestAt, double totalMs,
        bool stoodDown, double firstMs, long nearby)
    {
        var detail = Text("sources={0} pulses={1} allies={2} morale={3:0.0}", sources, pulses, allies, morale);
        if (stoodDown)
            log.Fail(RallyId, key, detail);
        else if (sources == 0)
            log.Skip(RallyId, key, "reason=no-sources");
        else if (allies == 0)
            log.Skip(RallyId, key, "reason=none-rallied");
        else
            log.Pass(RallyId, key, detail + Text(" slowest_ms={0:0.000} slowest_at={1:0.0} total_ms={2:0.0} first_ms={3:0.000} nearby={4}", slowestMs, slowestAt, totalMs, firstMs, nearby));
    }

    /// <summary>A troop placed by role passes whatever the last gate answer was; with none placed, the gate gives the reason.</summary>
    public static void Formations(IOutcomeLog log, string key, PlayerFormationGate gate, long placed, string slots, long routedBack)
    {
        if (placed > 0)
        {
            log.Pass(FormationsId, key, Text("placed={0} slots={1} routed_back={2}", placed, slots, routedBack));
            return;
        }

        switch (gate)
        {
            case PlayerFormationGate.ToggleOff:
                log.Skip(FormationsId, key, "reason=toggle-off");
                break;
            case PlayerFormationGate.NotGeneral:
                log.Skip(FormationsId, key, "reason=not-general");
                break;
            case PlayerFormationGate.NotBattle:
                log.Skip(FormationsId, key, "reason=not-battle");
                break;
            case PlayerFormationGate.NotSinglePlayer:
                log.Skip(FormationsId, key, "reason=not-single-player");
                break;
            default:
                log.Skip(FormationsId, key, Text("reason=none-with-role routed_back={0}", routedBack));
                break;
        }
    }

    public static void General(IOutcomeLog log, string key, long commanders)
    {
        if (commanders > 0)
            log.Pass(GeneralId, key, Text("commanders={0}", commanders));
        else
            log.Skip(GeneralId, key, "reason=none");
    }

    /// <summary>
    /// The team battle board's run (#1652 slice 3): the ticks it made, the teams it published, the largest ratio of enemy to own soldiers any
    /// team showed, and the generals whose death it applied. A mission whose board never ticked (no battle phase) skips.
    /// </summary>
    public static void Board(IOutcomeLog log, string key, long ticks, long teams, double maxRatio, long leaderDeaths)
    {
        if (ticks > 0)
            log.Pass(BoardId, key, Text("ticks={0} teams={1} max_ratio={2:0.00} leader_deaths={3}", ticks, teams, maxRatio, leaderDeaths));
        else
            log.Skip(BoardId, key, "reason=no-ticks");
    }

    /// <summary>The nerve hook's true answers (#1652 slice 3, Last Stand): one for each time the engine found a troop at the floor of his morale and he was kept from panicking.</summary>
    public static void Nerve(IOutcomeLog log, string key, long held)
    {
        if (held > 0)
            log.Pass(NerveId, key, Text("held={0}", held));
        else
            log.Skip(NerveId, key, "reason=none");
    }

    /// <summary>
    /// The resistances of #1652 slice 4: how many times a troop's knock resistance changed the value a knockdown, knock-back or dismount decision reads, a stagger
    /// resistance changed a blow's threshold, and a fear resistance scaled a fear drain (every drain since #1719, so the count does not show that a dread aura acted). Any count above zero passes with all three; none skips.
    /// </summary>
    public static void Resist(IOutcomeLog log, string key, long knock, long stagger, long fear)
    {
        if (knock > 0 || stagger > 0 || fear > 0)
            log.Pass(ResistId, key, Text("knock={0} stagger={1} fear={2}", knock, stagger, fear));
        else
            log.Skip(ResistId, key, "reason=none");
    }

    /// <summary>
    /// Morale sway (#1652 slices 5 and 6): the per-death calls a sway row changed, the soldiers the drift moved and the signed sum of its changes, the chieftain
    /// passes and the soldiers they shook, the blows a rage changed, and the timing of the sway work in the frames that touched a soldier. A per-death call, a
    /// drift visit, a chieftain pass or a rage blow passes. A skip says whether no culture in the data has a row (<c>no-sway</c>) or none changed anything (<c>none</c>).
    /// </summary>
    public static void Sway(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.SwayDeaths > 0 || s.DriftVisits > 0 || s.LeaderPasses > 0 || s.RageBlows > 0)
            log.Pass(SwayId, key, Text("deaths={0} drift_visits={1} drift_sum={2:0.0} leader_passes={3} shaken={4} rage_blows={5} drift_slowest_ms={6:0.000} drift_total_ms={7:0.0}",
                s.SwayDeaths, s.DriftVisits, NoNegativeZero(s.DriftSum, 1), s.LeaderPasses, s.Shaken, s.RageBlows, s.DriftSlowestMs, s.DriftTotalMs));
        else
            log.Skip(SwayId, key, s.SwayConfigured ? "reason=none" : "reason=no-sway");
    }

    /// <summary>
    /// The auras of #1652 slice 7 (a soldier's own aura rows and a banner bearer's): the sources that are not plain rally rows, how many of them carried a standard, the pulses
    /// that served them, the morale their morale rows gave, the blows a melee or a charge aura changed, the looks at which a stamina aura changed a recovery rate, the
    /// highest strength an aura grew to, and the timing of the shared pulse. The aura fails when the pulse stood down after a throw (the rally's line fails too: the pulse is one),
    /// skips with <c>no-sources</c> when no aura source existed, and otherwise passes.
    /// </summary>
    public static void Aura(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("sources={0} bearers={1} pulses={2} morale={3:0.0}", s.AuraSources, s.AuraBearers, s.AuraPulses, s.AuraMorale);
        if (s.RallyStoodDown)
            log.Fail(AuraId, key, detail);
        else if (!(s.AuraSources > 0))
            log.Skip(AuraId, key, "reason=no-sources");
        else
            log.Pass(AuraId, key, detail + Text(" melee_blows={0} charge_blows={1} stamina_boosts={2} max_strength={3:0.0} slowest_ms={4:0.000} total_ms={5:0.0} rows_dropped={6}",
                s.AuraMeleeBlows, s.AuraChargeBlows, s.AuraStaminaBoosts, s.AuraMaxStrength, s.AuraSlowestMs, s.AuraTotalMs, s.AuraRowsDropped));
    }

    /// <summary>
    /// Poisoning hits (missiles, melee strikes and spider bites): the missile and blade hits the effect inbox accepted, the victims started, the payments that
    /// lowered a health, the total health removed and the strongest rate. A stand-down of the effect store after a throw fails, whatever else it did; else any hit passes and none skips.
    /// </summary>
    public static void Poison(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.EffectsStoodDown)
            log.Fail(PoisonId, key, Text("reason=stood-down hits={0} blades={1}", s.PoisonHits, s.PoisonBlades));
        else if (s.PoisonHits > 0 || s.PoisonBlades > 0)
            log.Pass(PoisonId, key, Text("hits={0} blades={1} victims={2} ticks={3} health={4:0.0} max={5:0.0}", s.PoisonHits, s.PoisonBlades, s.PoisonVictims, s.PoisonTicks, s.PoisonHealth, s.PoisonMax));
        else
            log.Skip(PoisonId, key, "reason=none");
    }

    /// <summary>
    /// The two spear traits of #1652 slice 10: the blows a set spear raised, the rolls drawn for a rear and the rolls that reared, the polearm thrusts and the knock-back asks a reach met, the
    /// knock-back decisions it raised (decisions, not men pushed) and the non-tip thrusts it raised. ai_braces is the times an AI formation set its spears against a charge. A set blow, a reach knock-back or an AI brace passes. ai_screens is the times an AI spear formation began to screen friends. Otherwise it skips with the same nine counts:
    /// <c>none-fired</c> when a reach saw a thrust or an ask, <c>no-spear-blows</c> when it saw neither.
    /// </summary>
    public static void Spear(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var counts = Text("set_blows={0} rear_rolls={1} rears={2} reach_thrusts={3} reach_asks={4} reach_knockbacks={5} nontip_blows={6} ai_braces={7} ai_screens={8}",
            s.SetBlows, s.RearRolls, s.Rears, s.ReachThrusts, s.ReachAsks, s.ReachKnockbacks, s.NonTipBlows, s.AiBraces, s.AiScreens);
        if (s.SetBlows > 0 || s.ReachKnockbacks > 0 || s.AiBraces > 0 || s.AiScreens > 0)
            log.Pass(SpearId, key, counts);
        else
            log.Skip(SpearId, key, (s.ReachThrusts > 0 || s.ReachAsks > 0 ? "reason=none-fired " : "reason=no-spear-blows ") + counts);
    }

    /// <summary>
    /// The role effects as a whole (#1690): the hits the inbox took (a horse, a friend or a co-op puppet is refused after that), the hits a full inbox lost and the main-thread time, the numbers the cost bands of
    /// docs/features/role-effects.md are judged by. A tick that threw fails. A mission with the option off, or a data set without an effect, skips.
    /// </summary>
    public static void Effects(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.EffectsStoodDown)
            log.Fail(EffectsId, key, Text("reason=stood-down hits={0}", s.EffectHits));
        else if (!s.EffectsOn)
            log.Skip(EffectsId, key, "reason=effects-off");
        else if (s.EffectHits > 0)
            log.Pass(EffectsId, key, Text("hits={0} dropped={1} slowest_ms={2:0.000} total_ms={3:0.0}", s.EffectHits, s.EffectsDropped, s.EffectSlowestMs, s.EffectTotalMs));
        else
            log.Skip(EffectsId, key, "reason=no-hits");
    }

    /// <summary>The bleeds (#1690). A bleed that removed no health is named: the man died, or the battle ended, before his first second.</summary>
    public static void Bleed(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.BleedTicks > 0)
            log.Pass(BleedId, key, Text("victims={0} ticks={1} health={2:0.0} strongest={3:0.0} punctures={4} bolts={5}", s.BleedVictims, s.BleedTicks, s.BleedHealth, s.BleedMax, s.Punctures, s.PunctureBolts));
        else
            log.Skip(BleedId, key, s.BleedVictims > 0 ? Text("reason=none-paid victims={0}", s.BleedVictims) : "reason=none");
    }

    /// <summary>The dents (#1690): the men dented and the blows that met less armour for it.</summary>
    public static void Sunder(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.Sundered > 0)
            log.Pass(SunderId, key, Text("victims={0} blows={1} strongest={2:0.0} bolts={3}", s.SunderVictims, s.Sundered, s.SunderMax, s.SunderBolts));
        else
            log.Skip(SunderId, key, s.SunderVictims > 0 ? Text("reason=none-used victims={0}", s.SunderVictims) : "reason=none");
    }

    /// <summary>The stuns (#1690). More won than rolled, or more stunned than won, is a count that cannot be true, so it fails, as the ward line does.</summary>
    public static void Stun(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("rolls={0} won={1} stuns={2}", s.StunRolls, s.StunsWon, s.Stuns);
        if (s.StunsWon > s.StunRolls || s.Stuns > s.StunsWon)
            log.Fail(StunId, key, detail);
        else if (s.StunRolls == 0)
            log.Skip(StunId, key, "reason=no-rolls");
        else if (s.Stuns == 0)
            log.Skip(StunId, key, "reason=none-stunned " + detail);
        else
            log.Pass(StunId, key, detail);
    }

    /// <summary>The morale drains (#1690), by missiles and by melee hits: the men shaken, what they lost, and the suppressing missiles that the inbox took, with those a shield stopped.</summary>
    public static void Morale(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.MoraleTicks > 0)
            log.Pass(MoraleId, key, Text("victims={0} ticks={1} morale={2:0.0} strongest={3:0.0} missiles={4} shields={5} walled={6}",
                s.MoraleVictims, s.MoraleTicks, s.MoraleTaken, s.MoraleMax, s.SuppressArrows, s.SuppressShields, s.MoraleWalled));
        else if (s.MoraleVictims > 0)
            log.Skip(MoraleId, key, Text("reason=none-paid victims={0} walled={1}", s.MoraleVictims, s.MoraleWalled));
        else if (s.MoraleWalled > 0)
            log.Skip(MoraleId, key, Text("reason=walled walled={0}", s.MoraleWalled));
        else
            log.Skip(MoraleId, key, "reason=none");
    }

    /// <summary>
    /// The career innate (#1690 slice 5): the men a career led at their spawn, and the hits of theirs that the inbox took. Skipped with the effects off, with nobody led (a Custom Battle, or a party whose
    /// leader has no career) and when no man it led landed such a hit. A hit counts when the career's share has an effect for its kind: a share of wounds counts no arrow that its shooter's own role does not puncture with.
    /// </summary>
    public static void Career(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (!s.EffectsOn)
            log.Skip(CareerId, key, "reason=effects-off");
        else if (s.CareerHeroes + s.CareerTroops == 0)
            log.Skip(CareerId, key, "reason=no-career");
        else if (s.CareerHits == 0)
            log.Skip(CareerId, key, Text("reason=no-hits heroes={0} troops={1}", s.CareerHeroes, s.CareerTroops));
        else
            log.Pass(CareerId, key, Text("heroes={0} troops={1} hits={2}", s.CareerHeroes, s.CareerTroops, s.CareerHits));
    }

    /// <summary>The slowed mounts (#1690 slice 3): the mounts, the stat updates asked of the engine and the most one lost. A slow that never reached the engine is named: the mount died, or the battle ended, in the frame of the hit.</summary>
    public static void Slow(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (s.SlowRefreshes > 0)
            log.Pass(SlowId, key, Text("victims={0} refreshes={1} strongest={2:0.0}", s.SlowVictims, s.SlowRefreshes, s.SlowMax));
        else
            log.Skip(SlowId, key, s.SlowVictims > 0 ? Text("reason=none-built victims={0}", s.SlowVictims) : "reason=none");
    }

    /// <summary>The chariot wheel knockdowns (#1719): carts seen, rolls drawn, men floored and rolls resisted or refused. Fails on a stand-down or an impossible count.</summary>
    public static void Wheels(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("carts={0} rolls={1} floored={2} resisted={3}", s.WheelCarts, s.WheelRolls, s.WheelFloored, s.WheelResisted)
            + (s.WheelsRefused > 0 ? Text(" refused={0}", s.WheelsRefused) : "");
        if (s.WheelsStoodDown)
            log.Fail(WheelsId, key, "reason=stood-down " + detail);
        else if (s.WheelFloored > s.WheelRolls)
            log.Fail(WheelsId, key, detail);
        else if (!s.EffectsOn && s.WheelRolls == 0)
            log.Skip(WheelsId, key, "reason=effects-off");
        else if (s.WheelCarts == 0)
            log.Skip(WheelsId, key, "reason=no-carts");
        else if (s.WheelRolls == 0)
            log.Skip(WheelsId, key, "reason=no-rolls " + detail);
        else if (s.WheelFloored == 0)
            log.Skip(WheelsId, key, "reason=none-floored " + detail);
        else
            log.Pass(WheelsId, key, detail);
    }

    /// <summary>The men Unsteadied by riders (#1719). More won than rolled, or more shaken than won, fails; pass when men were shaken, skip otherwise.</summary>
    public static void Charged(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("rolls={0} won={1} shaken={2} morale={3:0.0} weaker={4}", s.ChargedRolls, s.ChargedWon, s.ChargedShaken, s.ChargedMorale, s.ChargedWeaker);
        if (s.ChargedWon > s.ChargedRolls || s.ChargedShaken > s.ChargedWon)
            log.Fail(ChargedId, key, detail);
        else if (s.ChargedRolls == 0)
            log.Skip(ChargedId, key, "reason=no-rolls");
        else if (s.ChargedShaken == 0)
            log.Skip(ChargedId, key, "reason=none-shaken " + detail);
        else
            log.Pass(ChargedId, key, detail);
    }

    /// <summary>Deaths whose morale loss a killer's terror raised (#1720): passes with the count, skips when no man with terror killed anybody.</summary>
    public static void Terror(IOutcomeLog log, string key, long deaths)
    {
        if (deaths > 0)
            log.Pass(TerrorId, key, Text("deaths={0}", deaths));
        else
            log.Skip(TerrorId, key, "reason=none");
    }

    /// <summary>Reckless beasts: kills, rolls, starts, extensions, ends, wall-battle starts that kept orders, and the landed strikes the rage raised. Fails on a stand-down or impossible count.</summary>
    public static void Reckless(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("kills={0} rolls={1} started={2} extended={3} ended={4} kept_orders={5} landed={6}",
            s.RecklessKills, s.RecklessRolls, s.RecklessStarted, s.RecklessExtended, s.RecklessEnded, s.RecklessKeptOrders, s.RecklessBlows);
        if (s.RecklessStoodDown)
            log.Fail(RecklessId, key, "reason=stood-down " + detail);
        else if (s.RecklessStarted > s.RecklessRolls)
            log.Fail(RecklessId, key, detail);
        else if (s.RecklessStarted > 0)
            log.Pass(RecklessId, key, detail);
        else if (s.RecklessKills == 0)
            log.Skip(RecklessId, key, "reason=none");
        else
            log.Skip(RecklessId, key, "reason=no-roll-won " + detail);
    }

    /// <summary>
    /// Where the suppressing missiles met the shield wall (#1719): those on an enemy man whose morale the effect store may change. The shut-out ones are the morale
    /// line's walled, and for each other one the line gives the first reason the wall let it through. It shows whether a battle had a wall under fire at all, so a morale-walled check that is not reached says why.
    /// </summary>
    public static void Walls(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("walled={0} open={1} detached={2} no_shield={3} mounted={4}", s.MoraleWalled, s.WallOpen, s.WallDetached, s.WallNoShield, s.WallMounted);
        if (s.MoraleWalled > 0)
            log.Pass(WallsId, key, detail);
        else if (s.WallOpen + s.WallDetached + s.WallNoShield + s.WallMounted == 0)
            log.Skip(WallsId, key, "reason=none");
        else
            log.Skip(WallsId, key, "reason=none-walled " + detail);
    }

    /// <summary>
    /// The crushing verdicts and the steady block (#1727): all crushing verdicts, the held ones (the shield line's blocks_held), and for each one that holdBlock did not
    /// hold on a man who can hold his block the reason. In a campaign a career's crush hold runs after and can still hold it. It shows whether a battle had a crush on a wall at all, so a shield.held check that is not reached says why.
    /// </summary>
    public static void Holds(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("crushes={0} held={1} no_wall={2} detached={3} mounted={4} beast={5}", s.Crushes, s.BlocksHeld, s.HoldNoWall, s.HoldDetached, s.HoldMounted, s.HoldBeast);
        if (s.BlocksHeld > 0)
            log.Pass(HoldsId, key, detail);
        else if (s.Crushes == 0)
            log.Skip(HoldsId, key, "reason=no-crushes");
        else
            log.Skip(HoldsId, key, "reason=none-held " + detail);
    }

    /// <summary>
    /// The melee calls of a raging beast (#1719): the landed strikes the rage raised (the reckless line's landed), and the calls that landed none, by why. Outside a
    /// Fords of War match a troll's Brute Force, slams and follow-through write their own damage outside the model and are not here.
    /// </summary>
    public static void Rage(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("landed={0} unlanded={1} blocked={2} other={3}", s.RecklessBlows, s.RageUnlanded, s.RageBlocked, s.RageOther);
        if (s.RecklessBlows > 0)
            log.Pass(RageId, key, detail);
        else if (s.RageUnlanded + s.RageBlocked + s.RageOther == 0)
            log.Skip(RageId, key, "reason=none");
        else
            log.Skip(RageId, key, "reason=none-landed " + detail);
    }

    /// <summary>
    /// The men a career led at their spawn (#1690 slice 5), and for each man it did not lead the reason. It shows why a career check that is not reached led
    /// nobody: a Custom Battle names every man no_leader.
    /// </summary>
    public static void CareerLead(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        if (!s.EffectsOn)
        {
            log.Skip(CareerLeadId, key, "reason=effects-off");
            return;
        }
        var detail = Text("heroes={0} troops={1} no_leader={2} no_career={3} no_theme={4} no_rows={5} fault={6}",
            s.CareerHeroes, s.CareerTroops, s.CareerNoLeader, s.CareerNoCareer, s.CareerNoTheme, s.CareerNoRows, s.CareerFault);
        if (s.CareerHeroes + s.CareerTroops > 0)
            log.Pass(CareerLeadId, key, detail);
        else if (s.CareerNoLeader + s.CareerNoCareer + s.CareerNoTheme + s.CareerNoRows + s.CareerFault == 0)
            log.Skip(CareerLeadId, key, "reason=none");
        else
            log.Skip(CareerLeadId, key, "reason=none-led " + detail);
    }

    /// <summary>Hearten (#1760): leaders registered, rolls drawn, winning pulses, men cleansed and bad effect slots removed. Fails on a stand-down or an impossible count.</summary>
    public static void Hearten(IOutcomeLog log, string key, TroopRoleSnapshot s)
    {
        var detail = Text("sources={0} rolls={1} wins={2} cleansed={3} effects={4}",
            s.HeartenSources, s.HeartenRolls, s.HeartenWins, s.HeartenCleansed, s.HeartenEffectsRemoved);
        if (s.HeartenStoodDown)
            log.Fail(HeartenId, key, "reason=stood-down " + detail);
        else if (s.HeartenWins > s.HeartenRolls || (s.HeartenRolls > 0 && s.HeartenSources == 0)
                 || (s.HeartenCleansed > 0 && s.HeartenWins == 0) || s.HeartenEffectsRemoved < s.HeartenCleansed
                 || s.HeartenEffectsRemoved > s.HeartenCleansed * RoleEffectStore<object>.CleanseKinds)
            log.Fail(HeartenId, key, detail);
        else if (!s.EffectsOn && s.HeartenRolls == 0)
            log.Skip(HeartenId, key, "reason=effects-off");
        else if (s.HeartenSources == 0)
            log.Skip(HeartenId, key, "reason=no-sources");
        else if (s.HeartenRolls == 0)
            log.Skip(HeartenId, key, "reason=no-rolls " + detail);
        else if (s.HeartenCleansed == 0)
            log.Skip(HeartenId, key, "reason=none-cleansed " + detail);
        else
            log.Pass(HeartenId, key, detail);
    }

    /// <summary>The value rounded to the digits it is written with, with a negative zero turned into zero: "0.0" would otherwise print "-0.0".</summary>
    private static double NoNegativeZero(double value, int digits)
    {
        var rounded = Math.Round(value, digits);
        return rounded == 0d ? 0d : rounded;
    }

    /// <summary>"name:count" for each slot that was used, in slot order, joined by commas; empty when none was.</summary>
    public static string FormatSlots(long[] counts, Func<int, string> slotName)
    {
        var text = new StringBuilder();
        for (var i = 0; i < counts.Length; i++)
        {
            if (counts[i] <= 0)
                continue;
            if (text.Length > 0)
                text.Append(',');
            text.Append(slotName(i)).Append(':').Append(counts[i].ToString(CultureInfo.InvariantCulture));
        }
        return text.ToString();
    }

    private static string Text(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);
}
