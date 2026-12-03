"""Tests for the group fight simulator (#1678): the fight's own rules, the morale it ports, the measures read from records, the
score against battles and the command line.

Fighters are built by hand and records are written by hand: no install is read. The one shipped file read is the culture doctrines.
Expectations a hand can work are literals.
"""
import contextlib
import io
import math
import os
import random
import statistics
import sys
import tempfile
import types
import unittest
from dataclasses import replace
from pathlib import Path
from unittest import mock

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
import troop_duel_constants as C  # noqa: E402
import troop_duel_engine as E  # noqa: E402
import troop_duel_fight as F  # noqa: E402
import troop_duel_fit_data as FD  # noqa: E402
import troop_duel_fit_model as FM  # noqa: E402
import troop_duel_sim as SIM  # noqa: E402
import troop_duel_sim_model as M  # noqa: E402
import troop_duel_sim_score as SC  # noqa: E402
from tools.tests import test_troop_duel_fit as FIT_TESTS  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
SHIPPED = REPO / "Main" / "_Module" / "ModuleData"
CUSTOM = E.MODES["custom"]
NO_ARMOUR = dict.fromkeys(("head", "body", "arm", "leg"), 0.0)
PLAIN = M.Rules(parry=0.0, shield=0.0, waiting=0.0, model_error=0.0)     # every blow lands, at the stroke's own pace and the arithmetic's strength
BODY_ONLY = (("body", 1.0),)                                # a cut of 50 at no armour then takes 50 health


def blade(magnitude=50.0, cycle=1.0, pause=0.0, cls="OneHandedSword", stun=0.0):
    return E.Strike("swing", "Cut", magnitude, cycle, cls, pause=pause, stun=stun)


def man(strike=None, health=100.0, shield=0.0, missile=None, armour=0.0, traits=None, mount=None):
    strikes = (strike,) if strike else ()
    lo = E.Loadout(1.0, foot=strikes, saddle=strikes, missile=missile, shield_hp=shield, shield_armour=10.0 if shield else 0.0)
    return E.Fighter("m", "line", health, dict.fromkeys(NO_ARMOUR, armour), (lo,), traits or {}, mount=mount, mounted_share=1.0 if mount else 0.0)


def with_loadout(fighter, **changes):
    """The fighter with other things in his one loadout."""
    return replace(fighter, loadouts=(replace(fighter.loadouts[0], **changes),))


def exchange(a, b, rules=PLAIN):
    """What a man of `a` does to a man of `b`, with every blow on the body."""
    with mock.patch.object(C, "HIT_WEIGHTS", BODY_ONLY):
        return M.Setup(steady(a), steady(b), CUSTOM, rules).table[0][0][0]


def bow(cycle=1.0, shots=10 ** 6, launcher="Bow"):
    return E.Missile(E.Strike("missile", "Pierce", 50.0, cycle, "Arrow"), shots, 0.0, launcher, 60.0)


def steady(fighter):
    return M.Force(fighter, can_panic=False)


def opened(a, b, counts=(1, 1), rules=PLAIN):
    """A fight before its first moment, for a look at one rule."""
    with mock.patch.object(C, "HIT_WEIGHTS", BODY_ONLY):
        setup = M.Setup(a if isinstance(a, M.Force) else steady(a), b if isinstance(b, M.Force) else steady(b), CUSTOM, rules)
    return M._Fight(setup, counts, random.Random(1))


def fights(a, b, counts=(1, 1), runs=1, rules=PLAIN, seed=1):
    """`runs` fights of men whose blows all land on the body, so that the arithmetic of a fight is whole numbers."""
    with mock.patch.object(C, "HIT_WEIGHTS", BODY_ONLY):
        setup = M.Setup(a if isinstance(a, M.Force) else steady(a), b if isinstance(b, M.Force) else steady(b), CUSTOM, rules)
        rng = random.Random(seed)
        return [M.fight(setup, counts, rng) for _ in range(runs)]


class FightTests(unittest.TestCase):
    def test_one_seed_gives_one_fight(self):
        a, b = man(blade(pause=4.8)), man(blade(pause=4.8))
        first, again, other = (fights(a, b, (30, 30), runs=3, rules=M.Rules(), seed=s) for s in (1, 1, 2))
        self.assertEqual(first, again)
        self.assertNotEqual(first, other)

    def test_the_blows_of_a_kill_are_the_calculators(self):
        one = fights(man(blade()), man(), runs=1)[0]
        self.assertEqual((one.blows[0], one.kills), (2, (1, 0)), "two blows of 50 take 100 health")
        self.assertEqual(fights(man(blade(49.0)), man())[0].blows[0], 3)

    def test_a_shield_costs_the_blows_it_stops(self):
        # Half of the blows are stopped and the shield never breaks: two that land need four on average (standard error 0.03).
        many = fights(man(blade()), man(shield=1e9), runs=4000, rules=M.Rules(parry=0.0, shield=0.5, model_error=0.0))
        self.assertAlmostEqual(statistics.fmean(r.blows[0] for r in many), 4.0, delta=0.12)
        self.assertAlmostEqual(sum(r.blocked[0] for r in many) / sum(r.blows[0] for r in many), 0.5, delta=0.02)

    def test_a_broken_shield_stops_nothing_more(self):
        one = fights(man(blade()), man(shield=1.0), rules=M.Rules(parry=0.0, shield=1.0, model_error=0.0))[0]
        self.assertEqual((one.blows[0], one.blocked[0]), (3, 1), "the first blow breaks it")

    def test_a_man_with_no_shield_parries_and_a_fight_nobody_wins_ends_at_the_limit(self):
        one = fights(man(blade()), man(blade()), (3, 2), rules=M.Rules(parry=1.0, model_error=0.0, limit=50.0))[0]
        self.assertEqual((one.kills, one.standing, one.fled), ((0, 0), (3, 2), (0, 0)))
        self.assertEqual(one.blocked, one.blows)
        self.assertGreater(one.blows[0], 0)
        self.assertLessEqual(one.seconds, 50.0)

    def test_blows_come_at_the_pace_of_the_stroke_and_the_pause(self):
        # In reach after half a second at most and 0.3 s of walking; the first blow after one interval, the second after two: 10 s.
        many = fights(man(blade(pause=4.0)), man(), runs=4000)
        self.assertAlmostEqual(statistics.fmean(r.seconds for r in many), 10.5, delta=0.6)

    def test_the_pause_is_random_about_its_mean_and_gives_up_what_the_model_makes_itself(self):
        fight = opened(man(), man(), rules=M.Rules(waiting=1.5))
        strike = blade(cycle=1.0, pause=4.0)
        waits = [fight._wait(strike) for _ in range(20000)]
        self.assertAlmostEqual(statistics.fmean(waits), 5.0, delta=0.12)
        self.assertAlmostEqual(statistics.pstdev(waits), 4.0, delta=0.15, msg="the spread of an exponential is its mean")
        self.assertGreaterEqual(min(waits), 1.0)
        self.assertAlmostEqual(statistics.fmean(fight._wait(strike, 1.5) for _ in range(20000)), 3.5, delta=0.1)
        self.assertEqual(fight._wait(strike, 4.0), 1.0, "nothing is left of the pause")

    def test_the_waits_of_a_melee_give_up_the_waiting_and_those_of_a_shooter_do_not(self):
        with mock.patch.object(M._Fight, "_wait", lambda self, s, made=0.0: made + 100.0):
            fight = opened(man(blade(pause=4.0)), man(), rules=M.Rules(waiting=1.5))
            (m,), (v,) = fight.standing
            m.walked = v.walked = 2.0
            self.assertEqual([fight._act(m, [v]), fight._act(m, [v])], [101.5, 101.5], "the guard before the first blow, and the blow")
            shooter = opened(man(missile=bow()), man(), rules=M.Rules(waiting=1.5))
            shooter.standing[0][0].loosed = True
            self.assertEqual(shooter._act(shooter.standing[0][0], shooter.standing[1]), 100.0)

    def test_a_stopped_blow_costs_its_man_the_stun(self):
        # Stopped every time, a blow comes every 1 + 2 s: 33 in 100 s, not 100.
        one = fights(man(blade(stun=2.0)), man(health=1e9), rules=M.Rules(parry=1.0, model_error=0.0, limit=100.0))[0]
        self.assertIn(one.blows[0], (32, 33))

    def test_the_lines_open_where_the_first_missile_flies(self):
        archer, thrower, foot = man(blade(), missile=bow()), man(blade(), missile=bow(launcher="Thrown")), man(blade())
        self.assertEqual([opened(*pair).setup.gap for pair in ((archer, thrower), (foot, thrower), (foot, foot))], [100.0, 30.0, 4.0])

    def test_a_man_walks_until_he_is_in_reach(self):
        # 4 m less the 1.9 m he stops at, with both lines walking at the foot pace; against a line that stands he walks alone.
        fight = opened(man(blade()), man(blade()))
        (m,), (v,) = fight.standing
        self.assertAlmostEqual(fight._act(m, [v]), 2.1 / (2 * C.FOOT_RUN_SPEED))
        fight._set_pace(v, False)
        self.assertAlmostEqual(fight._act(m, [v]), 2.1 / C.FOOT_RUN_SPEED)

    def test_a_man_who_leaves_makes_room_for_the_next(self):
        fight = opened(man(blade()), man(), (4, 1))
        (v,) = fight.standing[1]
        v.walked = fight.setup.gap
        first, *_ , last = men = list(fight.standing[0])
        self.assertEqual([fight._pick(m, [v]) is v for m in men], [True, True, True, False], "a crowd of three")
        fight._leave(first)
        self.assertEqual((v.attackers, fight._pick(last, [v])), (2, v))

    def test_a_man_strikes_at_the_men_in_front_of_him(self):
        # The lines are 100 m apart. One enemy came all the way; the other stands in his own line and shoots.
        fight = opened(man(blade()), man(blade(), missile=bow()), (40, 2))
        near, far = fight.standing[1]
        near.walked = 100.0
        picked = [fight._pick(m, [near, far]) for m in fight.standing[0]]
        self.assertEqual([v is near for v in picked], [True] * 3 + [False] * 37, "three have room at him and nobody reaches the other")
        self.assertEqual((picked[3], far.attackers), (None, 0))

    def test_a_man_with_no_blade_and_no_missile_stands_and_takes_no_place(self):
        fight = opened(man(), man(blade()))
        (m,), (v,) = fight.standing
        v.walked = fight.setup.gap
        self.assertEqual(fight._act(m, [v]), M.IDLE)
        self.assertEqual((v.attackers, fight.blows, m.walking), (0, [0, 0], False))
        self.assertEqual(M.can_fight(man()), False)
        self.assertEqual([M.can_fight(f) for f in (man(blade()), man(missile=bow()), with_loadout(man(), saddle=(blade(),)))], [True] * 3)
        self.assertFalse(M.can_fight(man(missile=bow(cycle=0.0))), "a missile with no shot time is none")

    def test_the_mean_of_many_duels_is_the_calculators_where_the_two_agree(self):
        # No shield, no bleed: the same blows at the same pace. The half second in which the men start comes on top.
        for magnitude, pause, blows in ((50.0, 4.0, 2), (30.0, 4.0, 4), (34.0, 2.0, 3)):
            with self.subTest(magnitude=magnitude):
                striker = man(blade(magnitude, pause=pause))
                with mock.patch.object(C, "HIT_WEIGHTS", BODY_ONLY):
                    expected = F.expected_kill_time(striker, man(), CUSTOM)
                self.assertAlmostEqual(expected, blows * (1.0 + pause))
                self.assertAlmostEqual(statistics.fmean(r.seconds for r in fights(striker, man(), runs=4000)), expected + 0.35, delta=0.45)

    def test_no_more_men_strike_at_one_man_than_the_crowd(self):
        one = fights(man(blade()), man(health=1e9), (20, 1), rules=M.Rules(parry=0.0, shield=0.0, model_error=0.0, crowd=3, limit=100.0))[0]
        self.assertLessEqual(one.blows[0], 300)
        self.assertGreater(one.blows[0], 250)

    def test_the_margin_is_the_duel_runners(self):
        row = M.Result((12, 3), (27, 3), (0, 0), 1.0, (0, 0), (0, 0), (0, 0), (0, 0), (0.0, 0.0), (30, 15))
        self.assertAlmostEqual(row.margin, 12 / 15 - 3 / 30)

    def test_every_man_is_dead_fled_or_standing(self):
        for r in fights(M.Force(man(blade(pause=4.8))), M.Force(man(blade(pause=4.8))), (30, 20), runs=20, rules=M.Rules()):
            self.assertEqual(r.kills[1] + r.fled[0] + r.standing[0], 30)
            self.assertEqual(r.kills[0] + r.fled[1] + r.standing[1], 20)

    def test_a_sides_strength_is_its_own(self):
        fight = opened(man(blade()), man(blade()), (2, 2))
        fight.strength = [1.5, 0.5]
        (mine, *_), (theirs, *_) = fight.standing
        fight._hurt(theirs, [50.0], M.MELEE_WEIGHT)
        fight._hurt(mine, [50.0], M.MELEE_WEIGHT)
        self.assertEqual((theirs.health, mine.health), (25.0, 75.0))
        fight._hurt(theirs, [50.0], M.MELEE_WEIGHT)
        self.assertEqual(fight.damage, [100.0, 25.0], "no more than the man had left")

    def test_the_spread_of_a_sides_damage_moves_its_kills(self):
        a, b = man(blade(pause=4.8)), man(blade(pause=4.8))
        even, wide = (fights(a, b, (30, 30), runs=200, rules=M.Rules(model_error=sd)) for sd in (0.0, 0.8))
        self.assertGreater(statistics.pstdev(r.margin for r in wide), 1.3 * statistics.pstdev(r.margin for r in even))


class KindTests(unittest.TestCase):
    """A force of more than one kind of man, and what a kind does from the saddle, with a shield or with both hands."""

    def test_a_man_is_of_a_kind_by_its_share(self):
        three = man(blade())
        three.loadouts = tuple(replace(three.loadouts[0], share=share) for share in (0.2, 0.5, 0.3))
        kinds = M._Kinds(three)
        self.assertEqual([kinds.draw(x) for x in (0.0, 0.19, 0.21, 0.69, 0.71, 1.0)], [0, 0, 1, 1, 2, 2])
        half = replace(man(blade(), mount=E.Mount(100.0, 0.0, 10.0, 0.0)), mounted_share=0.25)
        self.assertEqual(M._Kinds(half).shares, [0.25, 0.75])
        self.assertEqual([mounted for _, mounted in M._Kinds(half).rows], [True, False, False], "and the rider whose horse died")

    def test_a_rider_strikes_with_his_blows_of_the_saddle(self):
        rider = with_loadout(man(mount=E.Mount(100.0, 0.0, 10.0, 0.0)), foot=(blade(20.0),), saddle=(blade(60.0),))
        with mock.patch.object(C, "HIT_WEIGHTS", BODY_ONLY):
            mounted, on_foot = (row[0] for row in M.Setup(steady(rider), steady(man(health=1e9)), CUSTOM, PLAIN).table[0])
        self.assertEqual((mounted.melee, on_foot.melee), ([[60]], [[20]]))

    def test_a_rider_shoots_with_his_missile_of_the_saddle(self):
        rider = with_loadout(man(mount=E.Mount(100.0, 0.0, 10.0, 0.0)), missile=bow(cycle=2.0), saddle_missile=bow(cycle=3.0))
        mounted, on_foot = (row[0] for row in M.Setup(steady(rider), steady(man()), CUSTOM, PLAIN).table[0])
        self.assertEqual((mounted.shot_strike.cycle, on_foot.shot_strike.cycle), (3.0, 2.0))

    def test_a_riders_blow_has_the_speed_of_a_melee_on_horseback(self):
        charge = {"chargeImpact": {"minSpeed": 1.0, "fullSpeed": C.MOUNTED_MELEE_SPEED, "damagePercent": 100.0, "knockdownChance": 0.0}}
        rider = man(blade(), mount=E.Mount(100.0, 0.0, 10.0, 0.0), traits=charge)
        self.assertEqual(exchange(rider, man(health=1e9)).melee, [[100]])
        self.assertIsNone(exchange(rider, man(health=1e9)).first, "his charge is in the contact blow")

    def test_a_two_handed_blow_leaves_the_shield_on_the_back(self):
        one, two = (with_loadout(man(shield=1e9), foot=(replace(blade(), shield_ok=ok),)) for ok in (True, False))
        self.assertEqual([exchange(man(blade(), missile=bow()), victim).shield_in_hand for victim in (one, two)], [True, False])
        self.assertEqual([exchange(man(blade(), missile=bow()), victim).shot_shield_in_hand for victim in (one, two)], [True, False])
        archer = with_loadout(one, missile=bow())
        got = exchange(man(blade(), missile=bow()), archer)
        self.assertEqual((got.shield_in_hand, got.shot_shield_in_hand), (True, False), "he takes it for the melee and not for the bow")
        self.assertTrue(exchange(man(blade(), missile=bow()), with_loadout(one, missile=bow(launcher="Thrown"))).shot_shield_in_hand)

    def test_a_shield_breaker_breaks_it_with_blades_and_not_with_arrows(self):
        traits = {"shieldBreak": {"damagePercent": 100.0}}
        plain, breaker = (exchange(man(blade(), missile=bow(), traits=t), man(blade(), shield=1e9)) for t in (None, traits))
        self.assertAlmostEqual(breaker.shield_damage, 2.0 * plain.shield_damage, delta=1.0)
        self.assertGreater(plain.shield_damage, 2.0)
        self.assertEqual(breaker.shot_shield, plain.shot_shield)


class EffectTests(unittest.TestCase):
    def test_a_dent_stands_at_each_step_up_to_its_cap(self):
        self.assertEqual(M._dents({}), [0.0])
        self.assertEqual(M._dents({"step": 5.0, "cap": 25.0}), [0.0, 5.0, 10.0, 15.0, 20.0, 25.0])
        self.assertEqual(M._dents({"step": 5.0, "cap": 12.0}), [0.0, 5.0, 10.0, 12.0])

    def test_a_blow_meets_the_dents_of_the_blows_before_it(self):
        # Armour 40 takes a cut of 50 to 24; each dent of 50 percent leaves half of the armour, then none: 24, 34 and 50 health.
        sunder = {"sunder": {"step": 50.0, "cap": 99.9, "seconds": 8.0}}
        with mock.patch.object(C, "HIT_WEIGHTS", BODY_ONLY):
            levels = M.Setup(steady(man(blade(), traits=sunder)), steady(man(armour=40.0)), CUSTOM, PLAIN).table[0][0][0].melee
        damage = [row[0] for row in levels]
        self.assertEqual(len(damage), 3)
        self.assertLess(damage[0], damage[1])
        self.assertLess(damage[1], damage[2])
        self.assertEqual(fights(man(blade(), traits=sunder), man(health=sum(damage), armour=40.0))[0].blows[0], 3, "one blow at each level")
        self.assertEqual(fights(man(blade(), traits=sunder), man(health=sum(damage) + 1, armour=40.0))[0].blows[0], 4)

    def test_a_dent_that_runs_out_is_gone(self):
        quick, slow = ({"sunder": {"step": 50.0, "cap": 99.9, "seconds": s}} for s in (8.0, 0.5))
        victim = man(health=200.0, armour=40.0)
        self.assertLess(fights(man(blade(), traits=quick), victim)[0].blows[0], fights(man(blade(), traits=slow), victim)[0].blows[0])
        self.assertEqual(fights(man(blade(), traits=slow), victim)[0].blows[0], fights(man(blade()), victim)[0].blows[0])

    def test_a_bleed_takes_health_between_the_blows_and_leaves_one(self):
        # 10 health a second after the first blow: the second comes a second later, at 108 - 50 - 10 = 48 health.
        bleed = {"bleed": {"step": 10.0, "cap": 10.0, "seconds": 10.0}}
        self.assertEqual(fights(man(blade(), traits=bleed), man(health=108.0))[0].blows[0], 2)
        self.assertEqual(fights(man(blade()), man(health=108.0))[0].blows[0], 3)
        v = self.bled(health=30.0, seconds=99.0)
        self.assertEqual((v.health, v.bleed), (1.0, 10.0))

    def test_a_bleed_ends_with_its_seconds(self):
        v = self.bled(health=100.0, seconds=3.0)
        self.assertEqual((v.health, v.bleed), (70.0, 0.0), "three seconds of ten")

    @staticmethod
    def bled(health, seconds):
        """A man who bled 10 a second from the start, looked at after 50 seconds."""
        fight = opened(man(blade()), man())
        v = fight.standing[1][0]
        v.health, v.bleed, v.bleed_end, v.bled_to, fight.now = health, 10.0, seconds, 0.0, 50.0
        fight._bleed_out(v)
        return v

    def test_a_bleed_stacks_up_to_its_cap(self):
        # 171 health: 50, 10, 50, 10 and 50 leave one. A second step on the bleed would take it.
        capped, free = ({"bleed": {"step": 10.0, "cap": cap, "seconds": 10.0}} for cap in (10.0, 20.0))
        self.assertEqual([fights(man(blade(), traits=t), man(health=171.0))[0].blows[0] for t in (capped, free)], [4, 3])

    def test_a_spear_thrust_punctures_and_its_swing_leaves_nothing(self):
        thrust = E.Strike("thrust", "Pierce", 50.0, 1.0, "TwoHandedPolearm")
        swing = E.Strike("swing", "Cut", 50.0, 1.0, "TwoHandedPolearm")
        puncture = {"puncture": {"step": 10.0, "cap": 10.0, "seconds": 10.0}}
        self.assertEqual(fights(man(thrust, traits=puncture), man(health=108.0))[0].blows[0], 2)
        self.assertEqual(fights(man(swing, traits=puncture), man(health=108.0))[0].blows[0], 3)

    def test_a_man_with_bleed_and_puncture_uses_each_on_its_own_hits(self):
        thrust = E.Strike("thrust", "Pierce", 50.0, 1.0, "TwoHandedPolearm")
        bolt = E.Missile(E.Strike("missile", "Pierce", 50.0, 1.0, "Bolt"), 10, 0.0, "Crossbow", 60.0)
        both = {"bleed": {"step": 1.0, "cap": 5.0, "seconds": 6.0}, "puncture": {"step": 0.5, "cap": 1.0, "seconds": 6.0}}
        self.assertEqual(exchange(man(thrust, traits=both), man()).bleed, both["puncture"])
        self.assertEqual(exchange(man(blade(), traits=both), man()).bleed, both["bleed"])
        self.assertEqual(exchange(man(missile=bolt, traits=both), man()).shot_bleed, both["puncture"])
        self.assertEqual(exchange(man(thrust, traits={"bleed": both["bleed"]}), man()).bleed, both["bleed"])
        rider = with_loadout(man(blade(), traits={"puncture": both["puncture"]}, mount=E.Mount(100.0, 0.0, 10.0, 0.0)), contact=(thrust,))
        got = exchange(rider, man())
        self.assertIsNone(got.bleed)
        self.assertEqual(got.contact_bleed, both["puncture"])

    def test_a_wounding_bolt_punctures_and_grows_while_blocked_mount_and_arrow_leave_nothing(self):
        bolt = E.Missile(E.Strike("missile", "Pierce", 50.0, 1.0, "Bolt"), 10, 0.0, "Crossbow", 60.0)
        puncture = {"puncture": {"step": 10.0, "cap": 20.0, "seconds": 10.0}}
        rules = M.Rules(crossbow_hit=1.0, crossbow_range=0.0, bow_hit=1.0, bow_range=0.0, model_error=0.0)
        fight = opened(man(missile=bolt, traits=puncture), man(health=200.0), rules=rules)
        (m,), (v,) = fight.standing
        m.loosed, x = True, fight.setup.table[0][m.kind][v.kind]
        fight._shoot(m, x, [v])
        self.assertEqual((v.health, v.bleed, v.bleed_end), (150.0, 10.0, 10.0))
        fight.now = 1.0
        fight._shoot(m, x, [v])
        self.assertEqual((v.health, v.bleed, v.bleed_end), (90.0, 20.0, 11.0))
        fight.now = 2.0
        fight._shoot(m, x, [v])
        self.assertEqual((v.health, v.bleed, v.bleed_end), (20.0, 20.0, 12.0))
        blocked = opened(man(missile=bolt, traits=puncture), man(health=200.0, shield=1e9), rules=replace(rules, missile_block=1.0))
        (bm,), (bv,) = blocked.standing
        bm.loosed = True
        blocked._shoot(bm, blocked.setup.table[0][bm.kind][bv.kind], [bv])
        self.assertEqual((bv.health, bv.bleed), (200.0, 0.0))
        mounted = opened(man(missile=bolt, traits=puncture), man(health=200.0, mount=E.Mount(100.0, 0.0, 10.0, 0.0)), rules=rules)
        (mm,), (mv,) = mounted.standing
        mm.loosed = True
        with mock.patch.object(C, "MOUNT_HIT_SHARE", 1.0):
            mounted._shoot(mm, mounted.setup.table[0][mm.kind][mv.kind], [mv])
        self.assertEqual((mv.health, mv.bleed), (200.0, 0.0))
        archer = opened(man(missile=bow(), traits={"bleed": {"step": 10.0, "cap": 20.0, "seconds": 10.0}}), man(health=200.0), rules=rules)
        (am,), (av,) = archer.standing
        am.loosed = True
        archer._shoot(am, archer.setup.table[0][am.kind][av.kind], [av])
        self.assertEqual((av.health, av.bleed), (150.0, 0.0))

    def test_puncture_and_bleed_share_the_victims_one_bleed_stack(self):
        both = {"bleed": {"step": 2.0, "cap": 10.0, "seconds": 6.0}, "puncture": {"step": 0.5, "cap": 1.0, "seconds": 6.0}}
        bolt = E.Missile(E.Strike("missile", "Pierce", 10.0, 1.0, "Bolt"), 10, 0.0, "Crossbow", 60.0)
        rules = M.Rules(parry=0.0, crossbow_hit=1.0, crossbow_range=0.0, waiting=0.0, model_error=0.0)
        fight = opened(man(blade(10.0), missile=bolt, traits=both), man(health=200.0), rules=rules)
        (m,), (v,) = fight.standing
        m.loosed, x = True, fight.setup.table[0][m.kind][v.kind]
        fight._shoot(m, x, [v])
        self.assertEqual((v.bleed, v.bleed_end), (0.5, 6.0))
        fight.now = 1.0
        fight._blow(m, v, x, None)
        self.assertEqual((v.bleed, v.bleed_end), (2.5, 7.0))
        fight.now = 2.0
        fight._shoot(m, x, [v])
        self.assertEqual((v.bleed, v.bleed_end), (2.5, 7.0))

    def test_a_charge_is_the_first_blow_only(self):
        charge = {"chargeImpact": {"minSpeed": 2.0, "fullSpeed": 4.5, "damagePercent": 100.0, "knockdownChance": 0.0}}
        self.assertEqual(fights(man(blade(), traits=charge), man(health=200.0))[0].blows[0], 3, "100, 50 and 50")

    def test_a_dead_horse_leaves_a_man_on_foot(self):
        rider = man(blade(), mount=E.Mount(100.0, 0.0, 10.0, 0.0))
        fight = opened(rider, man(blade()))
        m = fight.standing[0][0]
        self.assertEqual((m.speed, fight.setup.kinds[0].rows[m.kind][1]), (10.0, True))
        fight._hurt_animal(m, 60.0)
        self.assertEqual(m.speed, 10.0)
        fight._hurt_animal(m, 60.0)
        self.assertEqual((m.speed, fight.setup.kinds[0].rows[m.kind][1]), (C.FOOT_RUN_SPEED, False))

    def test_blows_and_arrows_at_a_rider_meet_his_animal_too(self):
        # A blow of 50 takes 40 from an animal's body. Every blow at the animal: two kill it and two kill the man. None at it: two.
        rider = man(health=100.0, mount=E.Mount(80.0, 0.0, 10.0, 0.0))
        archer = man(missile=bow(cycle=0.5))
        for share, count in ((1.0, 4), (0.0, 2)):
            with mock.patch.object(C, "MOUNT_HIT_SHARE", share):
                self.assertEqual(fights(man(blade()), rider)[0].blows[0], count)
                row = fights(archer, rider, rules=M.Rules(bow_hit=1.0, bow_range=0.0, model_error=0.0))[0]
                self.assertEqual(row.missile_hits[0], count)

    def test_a_horse_goes_into_the_line_once(self):
        fast = man(blade(0.0), mount=E.Mount(1e9, 0.0, 10.0, 60.0))      # 10 m/s squared x 60 x 0.01 (Custom Battle): a bump of 60
        one = fights(fast, man(health=500.0), rules=M.Rules(parry=0.0, model_error=0.0, limit=60.0))[0]
        self.assertEqual((one.kills, one.damage), ((0, 0), (60.0, 0.0)))
        self.assertGreater(one.blows[0], 10, "his own blade does nothing")
        self.assertEqual(fights(fast, man(health=50.0))[0].kills, (1, 0))

    def test_the_contact_blow_comes_with_the_horse(self):
        # A bump of 60 and a lance of 80 at once; later blows are the sword's 10.
        lancer = with_loadout(man(blade(10.0), mount=E.Mount(1e9, 0.0, 10.0, 60.0)), contact=(blade(80.0, cls="Lance"),))
        for health, blows in ((60.0, 0), (140.0, 1), (141.0, 2)):
            with self.subTest(health=health):
                self.assertEqual(fights(lancer, man(health=health))[0].blows[0], blows)
        one = fights(lancer, man(health=1000.0), rules=M.Rules(parry=1.0, model_error=0.0, limit=60.0))[0]
        self.assertEqual((one.damage[0], one.blocked), (60.0, one.blows), "the man parries the lance and not the horse")

    def test_a_contact_blow_meets_the_man_the_horse_threw_down(self):
        # The horse kills the enemy's horse (a bump of 60 takes 48 from an animal); the lance then meets a man on foot, so the bonus against
        # riders is gone.
        lancer = with_loadout(man(blade(10.0), mount=E.Mount(1e9, 0.0, 10.0, 60.0), traits={"bonusVs": {"mountedPercent": 100.0}}),
                              contact=(blade(80.0, cls="Lance"),))
        fight = opened(lancer, man(blade(), health=1000.0, mount=E.Mount(40.0, 0.0, 10.0, 0.0)))
        (m,), (v,) = fight.standing
        fight._ride_down(m, v, fight.setup.table[0][m.kind][v.kind])
        self.assertEqual((v.health, fight.setup.kinds[1].rows[v.kind][1]), (920.0, False))
        self.assertLess(v.animal, 0.0)
        self.assertTrue(opened(lancer, man()).setup.table[0][0][0].contact)

    def test_a_ram_adds_to_the_horse_and_a_raised_shield_takes_a_part_of_it(self):
        ram = {"ramCharge": {"damagePercent": 100.0}}
        team = man(blade(), traits=ram, mount=E.Mount(1e9, 0.0, 10.0, 60.0, war_machine=1.0))
        open_man, shield_man, rider = (exchange(team, v) for v in (man(), man(blade(), shield=1e9), man(mount=E.Mount(100.0, 0.0, 10.0, 0.0))))
        self.assertEqual((open_man.bump, rider.bump_animal), ([120.0], 96.0), "an animal takes 0.8 of it")
        self.assertAlmostEqual(shield_man.bump[0], 60.0 * (1.0 + 1.0 * (1.0 - C.SHIELD_BLOCK_SHARE)))
        self.assertEqual(exchange(replace(team, mount=replace(team.mount, war_machine=0.0)), man()).bump, [60.0])

    def test_dents_are_in_the_first_blow_and_the_missiles_too(self):
        traits = {"sunder": {"step": 50.0, "cap": 99.9, "seconds": 8.0},
                  "chargeImpact": {"minSpeed": 2.0, "fullSpeed": 4.5, "damagePercent": 100.0, "knockdownChance": 0.0}}
        got = exchange(man(blade(), missile=bow(), traits=traits), man(armour=40.0))
        for levels in (got.melee, got.first, got.shot):
            self.assertEqual(len(levels), 3)
            self.assertLess(levels[0][0], levels[1][0])
            self.assertLess(levels[1][0], levels[2][0])
        self.assertEqual([a[0] for a in got.first], [2 * b[0] for b in got.melee])
        fight = opened(man(blade(), missile=bow(), traits=traits), man(armour=40.0))
        v = fight.standing[1][0]
        v.dents, v.dent_end = 2, 1.0
        self.assertEqual(fight._dented(v, [[1], [2], [3]]), [3])
        fight.now = 1.0
        self.assertEqual((fight._dented(v, [[1], [2], [3]]), v.dents), ([1], 0), "they ran out")
        (m,), v.dents, v.dent_end, before = fight.standing[0], 2, 9.0, v.health
        m.loosed, fight.rules = True, M.Rules(bow_hit=1.0)
        fight._shoot(m, got, [v])
        self.assertEqual(before - v.health, got.shot[2][0], "an arrow meets the dents too")

    def test_a_wounding_missile_dents_while_blocked_or_mount_does_not_and_lasts_into_melee_for_its_seconds(self):
        bolt = E.Missile(E.Strike("missile", "Pierce", 50.0, 1.0, "Bolt"), 10, 0.0, "Crossbow", 60.0)
        sunder = {"sunder": {"step": 25.0, "cap": 50.0, "seconds": 8.0}}
        rules = M.Rules(parry=0.0, crossbow_hit=1.0, crossbow_range=0.0, waiting=0.0, model_error=0.0)

        # Missile-only shooter (no melee weapon) still dents on wounding hits.
        fight = opened(man(missile=bolt, traits=sunder), man(health=500.0, armour=40.0), rules=rules)
        (m,), (v,) = fight.standing
        m.loosed, x = True, fight.setup.table[0][m.kind][v.kind]
        self.assertEqual(x.sunder, sunder["sunder"])
        fight._shoot(m, x, [v])
        first = 500.0 - v.health
        self.assertEqual((first, v.dents, v.dent_end), (x.shot[0][0], 1, 8.0))
        fight.now = 1.0
        before = v.health
        fight._shoot(m, x, [v])
        second = before - v.health
        self.assertEqual((second, v.dents, v.dent_end), (x.shot[1][0], 2, 9.0))
        self.assertGreater(second, first)

        blocked = opened(man(missile=bolt, traits=sunder), man(health=500.0, armour=40.0, shield=1e9), rules=replace(rules, missile_block=1.0))
        (bm,), (bv,) = blocked.standing
        bm.loosed = True
        blocked._shoot(bm, blocked.setup.table[0][bm.kind][bv.kind], [bv])
        self.assertEqual((bv.health, bv.dents), (500.0, 0))

        mounted = opened(man(missile=bolt, traits=sunder), man(health=500.0, armour=40.0, mount=E.Mount(100.0, 0.0, 10.0, 0.0)), rules=rules)
        (mm,), (mv,) = mounted.standing
        mm.loosed = True
        with mock.patch.object(C, "MOUNT_HIT_SHARE", 1.0):
            mounted._shoot(mm, mounted.setup.table[0][mm.kind][mv.kind], [mv])
        self.assertEqual((mv.health, mv.dents), (500.0, 0))

        mixed = opened(man(blade(), missile=bolt, traits=sunder), man(health=500.0, armour=40.0), (1, 2), rules=rules)
        (am,), (v_live, v_expired) = mixed.standing
        am.loosed, mx = True, mixed.setup.table[0][am.kind][v_live.kind]
        mixed._shoot(am, mx, [v_live])
        mixed._shoot(am, mx, [v_expired])
        mixed.now = 7.5
        b1 = v_live.health
        mixed._blow(am, v_live, mx, None)
        mixed.now = 8.0
        b2 = v_expired.health
        mixed._blow(am, v_expired, mx, None)
        self.assertEqual((b1 - v_live.health, b2 - v_expired.health), (mx.melee[1][0], mx.melee[0][0]))
        self.assertGreater(b1 - v_live.health, b2 - v_expired.health)


class ShootingTests(unittest.TestCase):
    RULES = M.Rules(parry=0.0, shield=0.0, model_error=0.0, bow_hit=0.4, missile_block=0.75)

    def hits(self, victim, rules=RULES):
        row = fights(man(blade(), missile=bow(cycle=0.1)), victim, (10, 10), rules=rules)[0]
        self.assertGreater(row.shots[0], 1500, "ten men shoot ten times a second while the enemy walks 98 m at 4.5 m a second")
        return row.missile_hits[0] / row.shots[0]

    def test_arrows_hit_at_the_measured_share(self):
        self.assertAlmostEqual(self.hits(man(health=1e9)), 0.4, delta=0.04)

    def test_a_shield_in_the_hand_stops_its_share_of_them_and_a_ward_more(self):
        self.assertAlmostEqual(self.hits(man(health=1e9, shield=1e9)), 0.1, delta=0.03)
        ward = {"missileWard": {"chance": 0.5}}
        self.assertAlmostEqual(self.hits(man(health=1e9, shield=1e9, traits=ward)), 0.05, delta=0.02)
        self.assertAlmostEqual(self.hits(man(health=1e9, traits=ward)), 0.4, delta=0.04, msg="no shield, no ward")

    def test_an_archer_with_a_shield_shoots_with_both_hands(self):
        self.assertAlmostEqual(self.hits(man(blade(), health=1e9, shield=1e9, missile=bow(cycle=1e6))), 0.4, delta=0.04)

    def test_an_arrow_lands_with_the_damage_of_its_range(self):
        near, far = (M.Setup(steady(man(blade(), missile=bow())), steady(man()), CUSTOM, M.Rules(bow_range=r)).table[0][0][0].shot
                     for r in (0.0, 60.0))
        # A pierce of 50 is 50 at the bow and 50 x exp(-2 x 0.003 x 60) = 34.88 at 60 m, the part of a point a whole one.
        self.assertEqual((near[0][1], far[0][1]), (50, 35))

    def test_each_launcher_has_its_own_share_and_range(self):
        rules = M.Rules(bow_hit=0.1, crossbow_hit=0.2, throw_hit=0.3, bow_range=10.0, crossbow_range=20.0, throw_range=30.0)
        self.assertEqual([rules.hit(x) for x in ("Bow", "Crossbow", "Thrown")], [0.1, 0.2, 0.3])
        self.assertEqual([rules.distance(x) for x in ("Bow", "Crossbow", "Thrown")], [10.0, 20.0, 30.0])
        near, far = (exchange(man(missile=bow(launcher=x)), man(), rules).shot[0][0] for x in ("Bow", "Thrown"))
        self.assertGreater(near, far)

    def test_a_shooter_with_no_blade_or_no_room_at_the_enemy_shoots_on(self):
        crowded, unarmed, armed = (opened(f, man(blade(), health=1e9), (4, 1)) for f in (man(blade(), missile=bow()), man(missile=bow()),
                                                                                         man(blade(), missile=bow())))
        for fight in (crowded, unarmed, armed):
            v = fight.standing[1][0]
            v.walked = fight.setup.gap
            for m in fight.standing[0]:
                m.loosed = m.met = True
        for m in crowded.standing[0]:
            crowded._act(m, crowded.standing[1])
        self.assertEqual((crowded.blows[0], crowded.shots[0]), (3, 1), "three strike and the fourth shoots on")
        unarmed._act(unarmed.standing[0][0], unarmed.standing[1])
        self.assertEqual((unarmed.shots[0], unarmed.standing[1][0].attackers), (1, 0))
        armed._act(armed.standing[0][0], armed.standing[1])
        self.assertEqual((armed.blows[0], armed.shots[0]), (1, 0))

    def test_arrows_break_a_shield(self):
        row = fights(man(blade(), missile=bow()), man(health=1e9, shield=1.0), (10, 10),
                     rules=M.Rules(bow_hit=1.0, missile_block=1.0, model_error=0.0, limit=60.0))[0]
        self.assertEqual(row.shots[0] - row.missile_hits[0], 10, "each of the ten shields stops one arrow")

    def test_a_line_of_archers_does_not_loose_as_one_man(self):
        fight = opened(man(missile=bow(cycle=4.0)), man())
        m = fight.standing[0][0]
        wait = fight._act(m, fight.standing[1])
        self.assertEqual(fight.shots, [0, 0])
        self.assertTrue(0.0 <= wait <= 4.0)
        self.assertEqual((fight._act(m, fight.standing[1]), fight.shots), (4.0, [1, 0]))

    def test_a_thrower_walks_to_his_own_range(self):
        fight = opened(man(blade(), missile=bow(launcher="Thrown")), man(missile=bow()))
        m = fight.standing[0][0]
        self.assertAlmostEqual(fight._act(m, fight.standing[1]), 70.0 / C.FOOT_RUN_SPEED, msg="from 100 m to 30 m, towards a man who stands")
        self.assertEqual(fight.shots, [0, 0])
        fight.now = 70.0 / C.FOOT_RUN_SPEED + 0.01
        fight._act(m, fight.standing[1])
        self.assertEqual(fight.shots, [1, 0])

    def test_a_man_with_no_arrow_left_walks_in_and_strikes(self):
        row = fights(man(blade(), missile=bow(shots=1)), man(health=1000.0))[0]
        self.assertEqual((row.shots[0], row.kills), (1, (1, 0)))
        self.assertGreater(row.blows[0], 15)


class MoraleTests(unittest.TestCase):
    """The morale rules of the engine's Custom Battle model and TAOM's culture rows, one event at a time."""

    def test_a_man_starts_with_the_engines_morale_and_his_cultures_bravery(self):
        def start(bravery):
            men = opened(M.Force(man(), bravery=bravery), man(), (2000, 1)).standing[0]
            self.assertTrue(all(m.recovery == m.morale / 2 for m in men))
            return {m.morale for m in men}
        self.assertEqual(start(0.0), {float(x) for x in range(35, 65)})
        self.assertEqual(start(30.0), {float(x) for x in range(65, 95)})
        self.assertEqual(start(-30.0), {float(x) for x in range(15, 35)}, "never under 15")

    def fight(self, a=None, b=None, men=12, morale=50.0):
        out = M._Fight(M.Setup(a or M.Force(man(blade())), b or M.Force(man(blade())), CUSTOM, PLAIN), (men, men), random.Random(3))
        for side in out.standing:
            for m in side:
                m.morale = m.recovery = morale
        return out

    @staticmethod
    def morale(fight, side):
        return sorted(round(m.morale, 4) for m in fight.standing[side])

    def test_a_death_by_a_blade_costs_ten_friends_and_lifts_ten_enemies(self):
        fight = self.fight()
        fight._hurt(fight.standing[0][0], [1e9] * 4, M.MELEE_WEIGHT)
        # 4 x 0.75 = 3 to ten of the eleven left (nobody was dead before him); 3 x 0.75 = 2.25 to ten of the twelve.
        self.assertEqual(self.morale(fight, 0), [47.0] * 10 + [50.0])
        self.assertEqual(self.morale(fight, 1), [50.0] * 2 + [52.25] * 10)
        self.assertEqual(fight.dead, [1, 0])

    def test_a_later_death_costs_more(self):
        fight = self.fight(men=10)
        fight.dead = [5, 0]
        fight._hurt(fight.standing[0][0], [1e9] * 4, M.MELEE_WEIGHT)
        self.assertEqual(self.morale(fight, 0), [44.0] * 9, "4 x 0.75 x (1 + 2 x 5/10): half of the side was dead before him")

    def test_a_death_reaches_any_of_the_men(self):
        fight = self.fight(men=40)
        for _ in range(60):
            fight._shake(0, 0.1, 0.1, kill=True)
        self.assertTrue(all(m.morale < 50 for m in fight.standing[0]) and all(m.morale > 50 for m in fight.standing[1]))

    def test_a_death_by_a_missile_weighs_less(self):
        fight = self.fight()
        fight._hurt(fight.standing[0][0], [1e9] * 4, M.MISSILE_WEIGHT)
        self.assertEqual(self.morale(fight, 0), [48.0] * 10 + [50.0], "4 x 0.5")
        self.assertEqual(self.morale(fight, 1), [50.0] * 2 + [51.5] * 10)

    def test_a_panic_costs_its_friends_and_lifts_the_enemy_by_two(self):
        fight = self.fight(men=3)
        coward = fight.standing[0][0]
        coward.morale = 1.0
        fight._shake(0, 2.0, 0.0, kill=True)
        self.assertEqual((fight.fled, coward.stands, len(fight.standing[0])), ([1, 0], False, 2))
        self.assertEqual(self.morale(fight, 0), [46.9, 46.9], "two from the death, 1.1 from the panic, nobody dead yet")
        self.assertEqual(self.morale(fight, 1), [52.0] * 3)

    def test_a_force_that_holds_its_nerve_never_flees(self):
        fight = self.fight(a=steady(man(blade())), men=3, morale=1.0)
        fight._shake(0, 50.0, 0.0, kill=True)
        self.assertEqual((fight.fled, self.morale(fight, 0)), ([0, 0], [0.0] * 3))
        held, shaken = (fights(f, steady(man(blade(pause=4.8))), (30, 30), runs=30, rules=M.Rules())
                        for f in (steady(man(blade(pause=4.8))), M.Force(man(blade(pause=4.8)))))
        self.assertEqual(sum(r.fled[0] for r in held), 0)
        self.assertGreater(sum(r.fled[0] for r in shaken), 0)

    def test_a_cultures_sway_scales_what_a_death_costs_and_gives(self):
        sway = {"casualtyLoss": 0.5, "killGain": 1.2, "numbers": 0.0, "winning": 0.0}
        fight = self.fight(a=M.Force(man(blade()), sway=sway), b=M.Force(man(blade()), sway=sway), men=5)
        fight._shake(0, 4.0, 3.0, kill=True)
        self.assertEqual((self.morale(fight, 0), self.morale(fight, 1)), ([48.0] * 5, [53.6] * 5))
        fight._shake(0, 0.0, 2.0, kill=False)
        self.assertEqual(self.morale(fight, 1), [55.6] * 5, "a panic gives two, whatever the culture")
        fight._shake(0, 1.1, 0.0, kill=False)
        self.assertEqual(self.morale(fight, 0), [46.9] * 5, "and costs 1.1")
        odds = self.fight(a=M.Force(man(blade()), sway=dict(sway, numbers=1.0)), men=10)
        del odds.standing[0][2:]
        odds._shake(0, 1.1, 0.0, kill=False)
        self.assertEqual(self.morale(odds, 0), [48.9] * 2, "the odds scale a death only")

    def test_a_killers_terror_raises_what_his_kill_costs_and_not_what_a_panic_costs(self):
        troll = man(blade(), traits={"terror": {"percent": 100.0}})
        fight = self.fight(b=M.Force(troll), men=5)
        fight._shake(0, 4.0, 3.0, kill=True)
        self.assertEqual((self.morale(fight, 0), self.morale(fight, 1)), ([42.0] * 5, [53.0] * 5))
        fight._shake(0, 1.0, 0.0, kill=False)
        self.assertEqual(self.morale(fight, 0), [41.0] * 5)
        fight._shake(1, 4.0, 0.0, kill=True)
        self.assertEqual(self.morale(fight, 1), [49.0] * 5, "his own side's dead fall to a man without it")

    def test_in_a_campaign_a_higher_tier_is_worth_more_and_holds_more(self):
        # Battle power 0.02 x (2 + tier) x (8 + tier), 1.2 times that for a rider, less 0.32, halved and on top of one.
        self.assertEqual([round(M.battle_power(*t), 4) for t in ((0, False), (5, False), (10, False), (10, True))], [1.0, 1.75, 3.0, 3.432])
        level_30, custom = (M.force(man(), "nowhere", 30, {}, {}, campaign=c) for c in (True, False))
        self.assertEqual((level_30.worth, level_30.resistance), (1.75, 3.5), "tier 5")
        self.assertEqual((custom.worth, custom.resistance), (1.0, 1.0))
        rider = M.force(man(mount=E.Mount(1.0, 0.0, 1.0, 0.0)), "nowhere", 30, {}, {}, campaign=True)
        self.assertAlmostEqual(rider.worth, 1.0 + 0.5 * (1.82 * 1.2 - 0.32))
        fight = self.fight(a=M.Force(man(blade()), worth=2.0, resistance=4.0), b=M.Force(man(blade()), worth=9.0, resistance=3.0), men=5)
        fight._shake(0, 4.0, 3.0, kill=True)
        self.assertEqual(self.morale(fight, 0), [48.0] * 5, "4 x the worth of the man who is gone, over what his friends resist")
        self.assertEqual(self.morale(fight, 1), [52.0] * 5, "3 x his worth, over what his enemies resist")
        fight._shake(0, 4.0, 3.0, kill=False)
        self.assertEqual((self.morale(fight, 0), self.morale(fight, 1)), ([46.0] * 5, [54.0] * 5), "a panic by the same rule")

    def test_numbers_scale_the_loss_by_the_odds(self):
        sway = {"casualtyLoss": 1.0, "killGain": 1.0, "numbers": 1.0, "winning": 0.0}
        def after(own, foes, loss=4.0):
            fight = self.fight(a=M.Force(man(blade()), sway=sway), men=10)
            del fight.standing[0][own:], fight.standing[1][foes:]
            fight._shake(0, loss, 0.0, kill=True)
            return self.morale(fight, 0)
        self.assertEqual(after(2, 4), [44.3431] * 2, "two to one: 4 times the root of two")
        self.assertEqual(after(1, 9), [42.0], "nine to one: never more than twice")
        self.assertEqual(after(9, 1), [48.0] * 9, "and never less than half")

    def test_a_shaken_man_recovers_up_to_half_of_his_start(self):
        fight = self.fight(men=1, morale=40.0)
        fight.standing[0][0].recovery, fight.standing[0][0].morale = 20.0, 19.5
        fight.standing[1][0].recovery, fight.standing[1][0].morale = 20.0, 10.0
        fight._drift()
        self.assertEqual((self.morale(fight, 0), self.morale(fight, 1)), ([20.0], [10.8]))

    def test_a_culture_that_wins_drifts_up_and_one_that_loses_not_under_five(self):
        sway = {"winning": 1.0, "numbers": 0.0}
        fight = self.fight(a=M.Force(man(blade()), sway=sway), b=M.Force(man(blade()), sway=sway), men=4)
        fight.dead = [0, 2]
        fight.standing[1][0].morale = 5.5
        fight.standing[1][0].recovery = 0.0
        fight._drift()
        self.assertEqual(self.morale(fight, 0), [51.0] * 4, "half of the enemy dead: 0.5 a second for two seconds")
        self.assertEqual(self.morale(fight, 1), [5.0] + [49.0] * 3)
        fight.standing[1][0].morale = 3.0
        fight._drift()
        self.assertEqual(self.morale(fight, 1)[0], 3.0, "under five the drift does nothing")

    def test_a_culture_of_numbers_drifts_with_the_odds(self):
        sway = {"winning": 0.0, "numbers": 0.8}
        def after(own, foes):
            fight = self.fight(a=M.Force(man(blade()), sway=sway), men=10)
            del fight.standing[0][own:], fight.standing[1][foes:]
            fight._drift()
            return self.morale(fight, 0)[0]
        # 0.8 x log2(odds) x 0.5 a second, for two seconds; the log is held to one either way.
        self.assertEqual([after(3, 2), after(2, 3), after(8, 2), after(2, 8)], [50.468, 49.532, 50.8, 49.2])

    def test_the_troop_tier_is_the_engines(self):
        self.assertEqual([M.tier_of(level) for level in (1, 5, 6, 10, 11, 26, 31, 60)], [0, 0, 1, 1, 2, 5, 6, 10])

    def test_a_culture_gives_its_men_their_nerve(self):
        doctrines = {"default": {}, "Horde": {"morale": {"neverRout": False, "bravery": 2, "neverRoutFromTier": 6, "braveryByTier": {"1": -15}}},
                     "dwarf": {"morale": {"neverRout": True, "bravery": 45}}}
        roles = {"cultures": {"horde": {"sway": {"winning": 1.0}}}}
        low, high, brave, plain = (M.force(man(), culture, level, doctrines, roles)
                                   for culture, level in (("horde", 10), ("horde", 31), ("dwarf", 10), ("nowhere", 10)))
        self.assertEqual((low.can_panic, low.bravery, low.sway), (True, -13.0, {"winning": 1.0}))
        self.assertEqual((high.can_panic, high.bravery), (False, 2.0))
        self.assertEqual((brave.can_panic, brave.bravery, brave.sway), (False, 30.0, None))
        self.assertEqual((plain.can_panic, plain.bravery), (True, 0.0))

    def test_the_shipped_doctrines_are_read_from_their_block(self):
        doctrines = SIM.doctrines_of(SHIPPED)
        self.assertIn("default", doctrines)
        self.assertEqual([M.force(man(), "gundabad", level, doctrines, {}).can_panic for level in (10, 31)], [True, False])
        self.assertFalse(M.force(man(), "erebor", 10, doctrines, {}).can_panic)


def record(a, b, count_a=30, count_b=30, repeat=1, **facts):
    out = FIT_TESTS.record(a, b, repeat, **facts)
    out.update(count_a=count_a, count_b=count_b, key=f"{a}|{count_a}|{b}|{count_b}|r{repeat}")
    out["facts"].update(a_start=count_a, b_start=count_b, a_hp_start=100.0 * count_a, b_hp_start=100.0 * count_b)
    return out


class Cast(FM.StaticProvider):
    """The fit tests' troops with the culture, level and role file a Force needs."""

    def __init__(self, names=("synth",)):
        super().__init__(FIT_TESTS.cast)
        self.troops = {tid: types.SimpleNamespace(culture="gundabad", level=20) for tid in FIT_TESTS.cast()}
        self.roles = {name: types.SimpleNamespace(hand={}) for name in names}


def judged_parts(records, rules=M.Rules()):
    battles, provider = FIT_TESTS.battles_of(records), Cast()
    described = {("synth", tid): FM.describe(f) for tid, f in provider.fighters("synth").items()}
    setups = SC.setups_of(battles, SIM.forces_of(provider, ["synth"], {"default": {}}, CUSTOM), CUSTOM, rules)
    return battles, described, provider, setups


def readings(records, rules=M.Rules()):
    battles, described, _, setups = judged_parts(records, rules)
    return {r.name: r for r in SC.measures(battles, described, setups, rules)}


class MeasureTests(unittest.TestCase):
    def test_the_stopped_blows_are_read_by_what_the_victim_holds(self):
        got = readings([record("n0", "s0", a_hits=60, a_blocked=40, b_hits=75, b_blocked=25)])
        self.assertAlmostEqual(got["shield"].measured, 0.40, msg="the blows at the man with the shield")
        self.assertAlmostEqual(got["parry"].measured, 0.25)
        self.assertEqual((got["shield"].in_use, got["parry"].in_use), (0.437, 0.25))

    def test_the_pause_is_what_the_living_mens_time_leaves(self):
        # 20 men alive on average for 100 - 225 / 9 = 75 s give 1,500 s; 250 blows are 6 s each, and the stroke is 1 s.
        facts = dict(mission_s=100.0, gap=225.0, a_kills=20, b_kills=20, a_hits=200, a_blocked=50, b_hits=200, b_blocked=50)
        got = readings([record("n0", "n1", **facts)])["MELEE_PAUSE_SECONDS"]
        self.assertAlmostEqual(got.measured, 5.0)
        self.assertEqual((got.in_use, got.pairs, got.error), (C.MELEE_PAUSE_SECONDS, 1, None))
        self.assertIsNone(readings([record("n0", "n1", ended="limit", **facts)])["MELEE_PAUSE_SECONDS"].measured)
        self.assertIsNone(readings([record("n0", "n1", **dict(facts, mission_s=0.0))])["MELEE_PAUSE_SECONDS"].measured, "no mission time")

    def test_a_record_with_no_gap_takes_the_usual_one(self):
        got = readings([record("n0", "n1", mission_s=100.0, a_kills=20, b_kills=20, a_hits=200, b_hits=200, a_blocked=50, b_blocked=50)])
        self.assertAlmostEqual(got["MELEE_PAUSE_SECONDS"].measured, 20 * (100 - 245 / 9) / 250 - 1.0)

    def test_each_pair_weighs_the_same(self):
        rows = [record("n0", "n1", repeat=r, a_hits=90, a_blocked=10, b_hits=90, b_blocked=10) for r in (1, 2, 3)]
        got = readings(rows + [record("n2", "n3", a_hits=70, a_blocked=30, b_hits=70, b_blocked=30)])["parry"]
        self.assertAlmostEqual(got.measured, 0.20)
        self.assertAlmostEqual(got.error, 0.10)
        self.assertEqual(got.pairs, 2)

    def test_the_damage_of_a_landed_blow_is_compared_with_the_arithmetic(self):
        # n0 swings 30 and the mean over the body is 30.6; nobody died, so no blow was cut short. 60 hits of 30.6 are the arithmetic.
        flesh = sum(w * d for (_, w), d in zip(C.HIT_WEIGHTS, (36, 30, 30, 24)))
        row = record("n0", "n1", a_kills=0, b_kills=0, a_hits=60, a_dmg=60 * flesh, b_hits=0, b_blocked=10)
        self.assertAlmostEqual(readings([row])["other blows"].measured, 0.0)
        row["facts"]["a_dmg"] *= math.e
        self.assertAlmostEqual(readings([row])["other blows"].measured, 1.0)
        self.assertIsNone(readings([row])["TWO_HANDED_SWING_SHARE"].measured)

    def test_a_two_handed_share_moves_by_the_damage_found(self):
        two = E.Strike("swing", "Cut", 30.0, 1.0, "TwoHandedSword")
        flesh = sum(w * d for (_, w), d in zip(C.HIT_WEIGHTS, (36, 30, 30, 24)))
        with mock.patch.object(FIT_TESTS, "sword", lambda magnitude=40.0, cycle=1.0: two):
            got = readings([record("n0", "n1", a_kills=0, b_kills=0, a_hits=60, a_dmg=60 * flesh * 0.9, b_hits=0, b_blocked=10)])
        self.assertAlmostEqual(got["TWO_HANDED_SWING_SHARE"].measured, C.TWO_HANDED_SWING_SHARE * 0.9)
        self.assertIsNone(got["other blows"].measured)

    def test_the_first_blow_of_a_charge_is_taken_out_of_the_reading(self):
        # 30 men and 120 blows: a quarter are first blows at twice the damage, so a landed blow is worth 1.25 of the plain one.
        charge = {"chargeImpact": {"minSpeed": 2.0, "fullSpeed": 4.5, "damagePercent": 100.0, "knockdownChance": 0.0}}
        flesh = sum(w * d for (_, w), d in zip(C.HIT_WEIGHTS, (36, 30, 30, 24)))
        facts = dict(a_kills=0, b_kills=0, b_hits=0, b_blocked=10)
        with mock.patch.object(FIT_TESTS, "cast", lambda name="synth": {"n0": FIT_TESTS.man("n0", 30.0, traits=charge), "n1": FIT_TESTS.man("n1")}):
            many = readings([record("n0", "n1", a_hits=90, a_blocked=30, a_dmg=90 * 1.25 * flesh, **facts)])
            few = readings([record("n0", "n1", a_hits=15, a_blocked=5, a_dmg=15 * 2.0 * flesh, **facts)])
        self.assertAlmostEqual(many["other blows"].measured, 0.0)
        self.assertAlmostEqual(few["other blows"].measured, 0.0, msg="20 blows of 30 men are all first blows")

    def test_a_troop_that_dents_gives_no_damage_reading(self):
        dents = {"sunder": {"step": 5.0, "cap": 25.0, "seconds": 8.0}}
        with mock.patch.object(FIT_TESTS, "cast", lambda name="synth": {"n0": FIT_TESTS.man("n0", 30.0, traits=dents), "n1": FIT_TESTS.man("n1")}):
            got = readings([record("n0", "n1", b_hits=0, b_blocked=10)])
        self.assertIsNone(got["other blows"].measured)
        self.assertIsNotNone(got["parry"].measured)

    def test_a_shooter_that_dents_gives_no_damage_reading_at_range(self):
        dents = {"sunder": {"step": 4.0, "cap": 12.0, "seconds": 8.0}}
        shots = dict(a_kills=0, b_kills=0, a_shots=200, a_mhits=90, a_hits=100, a_blocked=0, a_dmg=2000.0)
        with mock.patch.object(FIT_TESTS, "cast", lambda name="synth": {"b0": FIT_TESTS.man("b0", missile="bow", traits=dents), "n0": FIT_TESTS.man("n0")}):
            got = readings([record("b0", "n0", **shots)])
        self.assertIsNone(got["bow_range"].measured)
        self.assertIsNotNone(got["bow_hit"].measured)

    def test_missiles_are_read_by_the_hand_of_the_man_they_meet(self):
        shots = dict(a_shots=100, a_mhits=40, a_hits=40, a_blocked=0, a_dmg=0.0)
        self.assertAlmostEqual(readings([record("b0", "n0", **shots)])["bow_hit"].measured, 0.40)
        at_shields = readings([record("b0", "s0", **dict(shots, a_mhits=10, a_hits=10))], M.Rules(bow_hit=0.5))
        self.assertAlmostEqual(at_shields["missile_block"].measured, 1 - 0.10 / 0.5)
        self.assertIsNone(at_shields["bow_hit"].measured)

    def test_a_ward_is_taken_out_of_what_the_shield_stops(self):
        warded = FIT_TESTS.man("s0", shield=1e6, traits={"missileWard": {"chance": 0.5}})
        with mock.patch.object(FIT_TESTS, "cast", lambda name="synth": {"b0": FIT_TESTS.man("b0", missile="bow"), "s0": warded}):
            got = readings([record("b0", "s0", a_shots=100, a_mhits=10, a_hits=10, a_blocked=0, a_dmg=0.0)], M.Rules(bow_hit=0.5))
        self.assertAlmostEqual(got["missile_block"].measured, 0.6, msg="10 of 100 hit, 20 without the ward, 50 without the shield")

    def test_the_damage_of_a_missile_is_read_where_blades_did_little(self):
        # b0's arrow of 30 is 30 x exp(-0.36) = 20.93 at 60 m: 21 on the body; b0 also has a sword.
        setup = judged_parts([record("b0", "n0")])[3][("synth", "b0", "n0")]
        flesh = SC.at_regions(setup.table[0][0][0].shot[0])
        shots = dict(a_kills=0, b_kills=0, a_shots=200, a_mhits=90, a_blocked=0)
        self.assertAlmostEqual(readings([record("b0", "n0", a_hits=100, a_dmg=100 * flesh, **shots)])["bow_range"].measured, 0.0)
        self.assertIsNone(readings([record("b0", "n0", a_hits=101, a_dmg=101 * flesh, **shots)])["bow_range"].measured)

    def test_the_killing_blow_is_cut_at_the_health_left(self):
        # 30.6 a blow kills 100 health with the fourth: 15 kills in 60 hits deal 1,500 and not 60 x 30.6 = 1,836.
        row = record("n0", "n1", a_kills=15, a_hits=60, a_dmg=1500.0, b_hits=0, b_blocked=10)
        self.assertAlmostEqual(readings([row])["other blows"].measured, 0.0)

    def test_a_troop_with_both_kinds_of_weapon_gives_no_damage_reading(self):
        half = FIT_TESTS.man("n0")
        one, two = (E.Loadout(0.5, foot=(E.Strike("swing", "Cut", 30.0, 1.0, cls),)) for cls in ("OneHandedSword", "TwoHandedSword"))
        half.loadouts = (one, two)
        with mock.patch.object(FIT_TESTS, "cast", lambda name="synth": {"n0": half, "n1": FIT_TESTS.man("n1")}):
            got = readings([record("n0", "n1", b_hits=0, b_blocked=10)])
        self.assertIsNone(got["TWO_HANDED_SWING_SHARE"].measured)
        self.assertIsNone(got["other blows"].measured)

    def test_a_shooters_pause_is_read_from_two_lines_that_shoot(self):
        # In range after (225 - 100) / 9 = 13.889 s: 20 men for 86.111 s and 300 shots are 5.7407 s each, 2 s of it the draw.
        shots = dict(mission_s=100.0, gap=225.0, a_kills=20, b_kills=20, a_shots=300, b_shots=300, a_mhits=90, b_mhits=90, a_hits=90, b_hits=90)
        got = readings([record("b0", "b1", **shots)])
        self.assertAlmostEqual(got["BOW_PAUSE_SECONDS"].measured, 3.7407, places=4)
        self.assertAlmostEqual(got["bow_hit"].measured, 0.30)
        self.assertIsNone(got["CROSSBOW_PAUSE_SECONDS"].measured)
        self.assertIsNone(readings([record("b0", "n1", **dict(shots, b_shots=0))])["BOW_PAUSE_SECONDS"].measured, "a line that closes sets the time")
        self.assertIsNone(readings([record("b0", "b1", **dict(shots, ended="limit"))])["BOW_PAUSE_SECONDS"].measured)
        for p in "ab":
            with self.subTest(blades_of=p):
                at_blades = readings([record("b0", "b1", **dict(shots, **{f"{p}_hits": 91}))])
                self.assertIsNone(at_blades["BOW_PAUSE_SECONDS"].measured, "a man at blades shoots no more")
                self.assertAlmostEqual(at_blades["bow_hit"].measured, 0.30)

    def test_riders_give_no_missile_reading(self):
        shots = dict(a_shots=100, a_mhits=40, a_hits=40, a_blocked=0, b_shots=0)
        self.assertEqual({r.measured for r in readings([record("b0", "r0", **shots)]).values()}, {None})

    def test_a_crossbow_and_a_javelin_have_rows_of_their_own(self):
        def cast_of(launcher):
            shot = E.Missile(E.Strike("missile", "Pierce", 30.0, 2.0, "Bolt"), 30, 0.0, launcher, 60.0)
            return lambda name="synth": {"b0": FIT_TESTS.man("b0", 30.0, missile=shot), "b1": FIT_TESTS.man("b1", 30.0, missile=shot)}
        shots = dict(mission_s=100.0, gap=225.0, a_kills=20, b_kills=20, a_shots=300, b_shots=300, a_mhits=90, b_mhits=90, a_hits=90, b_hits=90)
        for launcher, hit, pause in (("Crossbow", "crossbow_hit", "CROSSBOW_PAUSE_SECONDS"), ("Thrown", "throw_hit", None)):
            with self.subTest(launcher=launcher), mock.patch.object(FIT_TESTS, "cast", cast_of(launcher)):
                got = readings([record("b0", "b1", **shots)])
            self.assertAlmostEqual(got[hit].measured, 0.30)
            self.assertIsNone(got["bow_hit"].measured)
            self.assertIsNone(got["BOW_PAUSE_SECONDS"].measured)
            if pause:
                self.assertAlmostEqual(got[pause].measured, 3.7407, places=4)

    def test_a_shield_that_some_of_the_men_carry_gives_no_missile_reading(self):
        half = FIT_TESTS.man("s0", shield=1e6)
        half.loadouts = (replace(half.loadouts[0], share=0.5), replace(half.loadouts[0], share=0.5, shield_hp=0.0))
        with mock.patch.object(FIT_TESTS, "cast", lambda name="synth": {"b0": FIT_TESTS.man("b0", missile="bow"), "s0": half}):
            got = readings([record("b0", "s0", a_shots=100, a_mhits=20, a_hits=20, a_blocked=0, a_dmg=0.0)])
        self.assertEqual((got["bow_hit"].measured, got["missile_block"].measured), (None, None))


class ScoreTests(unittest.TestCase):
    def score(self, records, runs=40):
        battles, described, provider, setups = judged_parts(records)
        return {g["kind"]: g for g in SC.score(battles, described, provider, setups, CUSTOM, runs, 1)}

    def test_no_model_calls_every_battle_a_draw(self):
        got = self.score([record("n0", "n1", a_kills=30, b_kills=15), record("n2", "n3", a_kills=15, b_kills=30)])[FM.FOOT_MELEE]
        self.assertAlmostEqual(got["no_model"], 15.0)
        self.assertEqual((got["pairs"], got["battles"], got["decided"]), (2, 2, 2))

    def test_the_simulator_is_judged_on_the_side_it_calls_and_the_men_it_misses(self):
        # n11 strikes twice as hard as n0: about 18 of the 30 fall before the others flee, and 3 of n11's men. A record that
        # says so is met; one that says the reverse is missed by twice the margin of 15 men.
        right = self.score([record("n0", "n11", a_kills=3, b_kills=18)])[FM.FOOT_MELEE]
        wrong = self.score([record("n0", "n11", a_kills=18, b_kills=3)])[FM.FOOT_MELEE]
        self.assertEqual((right["simulator_right"], wrong["simulator_right"]), (1, 0))
        self.assertLess(right["simulator"], 2.0)
        self.assertAlmostEqual(wrong["simulator"], 30.0, delta=2.0)
        self.assertLess(right["brier"], 0.05)
        self.assertGreater(wrong["brier"], 0.9)
        self.assertEqual((right["band_holds"], wrong["band_holds"]), (1.0, 0.0))

    def test_every_battle_is_in_one_kind(self):
        rows = [record("n0", "n1", a_kills=20), record("b0", "n1", a_shots=90, a_mhits=30), record("n0", "r1"),
                record("n0", "s1", count_a=30, count_b=20, a_kills=20, b_kills=12)]
        got = self.score(rows)
        both = got.pop(SC.BOTH)
        self.assertEqual(set(got), {FM.FOOT_MELEE, FM.SHOOTS, "riders", "unequal counts"})
        self.assertEqual(sum(g["battles"] for g in got.values()), 4)
        self.assertEqual((both["battles"], both["pairs"]), (2, 2))
        foot, shoot = got[FM.FOOT_MELEE], got[FM.SHOOTS]
        self.assertAlmostEqual(both["simulator"] ** 2, (foot["simulator"] ** 2 + shoot["simulator"] ** 2) / 2, delta=1.0)
        self.assertIsNone(got["riders"]["calculator"], "the calculator has no map for riders")

    def test_the_inside_of_a_fight_is_shown_beside_the_record(self):
        got = self.score([record("n0", "n1", a_kills=30, b_kills=15, ended="rout")])[FM.FOOT_MELEE]["process"]
        self.assertEqual([round(v[1], 3) for v in got.values()][:3], [0.5, 1.0, 1.0])

    def test_the_blows_of_a_fight_on_foot_are_shown_for_each_side(self):
        # 100 s less the walk of 225 m at 9 m a second are 75 s. A: 30 men less half of 15, 90 blows; B: 30 less half of 30, 150 blows.
        facts = dict(mission_s=100.0, gap=225.0, a_kills=30, b_kills=15, a_hits=60, a_blocked=30, a_dmg=1800.0, b_hits=50, b_blocked=100, b_dmg=1000.0)
        got = self.score([record("n0", "n1", **facts)])
        recorded = {name: v[1] for name, v in got[FM.FOOT_MELEE]["process"].items()}
        self.assertAlmostEqual(recorded["seconds a blow"], statistics.fmean((22.5 * 75 / 90, 15 * 75 / 150)))
        self.assertAlmostEqual(recorded["blows stopped"], statistics.fmean((1 / 3, 2 / 3)))
        self.assertAlmostEqual(recorded["damage a landed blow"], statistics.fmean((30.0, 20.0)))
        simulated = {name: v[0] for name, v in got[FM.FOOT_MELEE]["process"].items()}
        self.assertTrue(25.0 < simulated["damage a landed blow"] < 33.0, simulated)
        self.assertAlmostEqual(simulated["blows stopped"], M.Rules().parry, delta=0.04)

    def test_a_fight_with_missiles_or_riders_has_no_row_of_blows(self):
        got = self.score([record("b0", "n1", a_shots=90, a_mhits=30), record("n0", "r1")])
        for kind in (FM.SHOOTS, "riders"):
            self.assertEqual([got[kind]["process"][name] for name in SC.BLOW_FACTS], [(None, None)] * 3)

    def test_the_seconds_and_the_damage_of_simulated_blows_are_the_fights_own(self):
        one = M.Result((10, 20), (0, 0), (0, 0), 50.0, (40, 10), (10, 5), (0, 0), (0, 0), (900.0, 100.0), (30, 30))
        self.assertEqual(SC._simulated_blows([one], 9.0, 0), (20 * 49 / 40, 0.25, 30.0), "30 men less half of the 20 who died, for 50 s less the walk of 1 s")
        self.assertEqual(SC._simulated_blows([one], 9.0, 1), (25 * 49 / 10, 0.5, 20.0))
        self.assertIsNone(SC.blow_facts([(10.0, 5.0, 5.0, 0.0)]), "nothing landed")

    def test_a_draw_is_half_of_a_win_and_is_not_in_the_coin_test(self):
        def fight(a, b):
            return M.Result((a, b), (0, 0), (0, 0), 1.0, (0, 0), (0, 0), (0, 0), (0, 0), (0.0, 0.0), (30, 30))
        self.assertEqual(SC.first_ahead([fight(3, 1), fight(2, 2), fight(1, 3), fight(1, 2)]), 0.375)
        got = self.score([record("n0", "n1", a_kills=15, b_kills=15)])[FM.FOOT_MELEE]
        self.assertEqual((got["battles"], got["decided"], got["brier"]), (1, 0, None))
        won = record("n0", "n1", a_kills=25, b_kills=5)
        alone, beside_a_draw = (self.score(rows)[FM.FOOT_MELEE] for rows in ([won], [won, record("n0", "n1", repeat=2, a_kills=15, b_kills=15)]))
        self.assertEqual((beside_a_draw["battles"], beside_a_draw["decided"]), (2, 1))
        self.assertEqual(beside_a_draw["brier"], alone["brier"])

    def test_the_lost_share_of_a_side_is_over_its_own_men_and_a_battle_at_the_limit_is_left_out(self):
        rows = [record("n0", "n1", count_a=30, count_b=15, a_kills=12, b_kills=3),
                record("n0", "n1", repeat=2, count_a=30, count_b=15, a_kills=1, b_kills=1, ended="limit")]
        got = self.score(rows)["unequal counts"]
        self.assertEqual(got["battles"], 1)
        self.assertEqual([round(v[1], 3) for v in got["process"].values()][:2], [0.1, 0.8])


class CliTests(unittest.TestCase):
    def run_cli(self, argv, roles=True):
        with tempfile.TemporaryDirectory() as tmp:
            if roles:
                (Path(tmp) / "troop_roles").mkdir()
                for name in FD.ROLE_FILES:
                    (Path(tmp) / "troop_roles" / name).write_text("{}", encoding="utf-8")
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = SIM.main([*argv, "--roles", tmp] if "--pair" in argv else argv, provider_factory=lambda folders, ids: Cast(tuple(ids)))
        return code, out.getvalue()

    def test_a_forecast_names_both_troops_and_their_men(self):
        code, text = self.run_cli(["--pair", "n0:20", "n11", "--runs", "50"])
        self.assertEqual(code, 0, text)
        rows = [[cell.strip() for cell in line.strip("| ").split("|")] for line in text.splitlines() if line.startswith("| n")]
        self.assertEqual([row[:2] for row in rows], [["n0", "20"], ["n11", "30"]])
        self.assertEqual(sum(int(row[2].rstrip("%")) for row in rows), 100)
        self.assertLess(int(rows[0][2].rstrip("%")), 10, "fewer men with weaker blows")
        dead, fled = ([int(row[k].split()[0]) for row in rows] for k in (3, 4))
        self.assertGreater(dead[0], dead[1], "the weaker side has more dead")
        self.assertGreater(fled[0], fled[1], "and more who ran")
        self.assertIn("50 fights", text)
        self.assertIn("seed 1678", text)

    def test_a_forecast_prints_the_middle_and_the_band_of_the_men(self):
        counts = [(dead, 30 - dead) for dead in (2, 4, 6, 8, 30)]
        results = [M.Result((b, a), (30 - a, 30 - b), (0, 0), 9.0, (0, 0), (0, 0), (0, 0), (0, 0), (0.0, 0.0), (30, 30)) for a, b in counts]
        with mock.patch.object(SIM.SC, "fights", lambda *a, **k: results):
            text = self.run_cli(["--pair", "n0", "n1"])[1]
        header, _, first, second = [line for line in text.splitlines() if line.startswith("|")]
        self.assertEqual([cell.strip() for cell in header.strip("| ").split("|")][:5], ["Troop", "Men", "Ahead in kills", "Dead", "Fled"])
        self.assertEqual([cell.strip() for cell in first.strip("| ").split("|")][:2], ["n0", "30"])
        self.assertTrue([cell.strip() for cell in first.strip("| ").split("|")][3].startswith("6 "), first)
        self.assertTrue([cell.strip() for cell in second.strip("| ").split("|")][3].startswith("24 "), second)

    def test_a_campaign_forecast_is_the_campaigns(self):
        seen = []
        real = M.force
        with mock.patch.object(M, "force", lambda *a, **k: seen.append(k) or real(*a, **k)):
            custom = self.run_cli(["--pair", "n0", "n1", "--runs", "5"])[1]
            campaign = self.run_cli(["--pair", "n0", "n1", "--runs", "5", "--mode", "campaign"])[1]
        half = len(seen) // 2
        self.assertEqual([{k["campaign"] for k in part} for part in (seen[:half], seen[half:])], [{False}, {True}])
        self.assertIn("Custom Battle numbers", custom)
        self.assertIn("Campaign numbers", campaign)

    def test_a_troop_with_nothing_to_fight_with_is_refused(self):
        bare = FIT_TESTS.man("n0")
        bare.loadouts = (replace(bare.loadouts[0], foot=(), saddle=()),)
        with mock.patch.object(FIT_TESTS, "cast", lambda name="synth": {"n0": bare, "n1": FIT_TESTS.man("n1")}):
            code, text = self.run_cli(["--pair", "n0", "n1"])
        self.assertEqual(code, 2)
        self.assertIn("n0: no weapon", text)

    def test_each_set_takes_the_sway_of_its_own_role_file(self):
        provider = Cast(("old", "new"))
        provider.roles["new"].hand = {"cultures": {"gundabad": {"sway": {"winning": 1.0}}}}
        forces = SIM.forces_of(provider, ["old", "new"], {"default": {}}, CUSTOM)
        self.assertEqual((forces[("old", "n0")].sway, forces[("new", "n0")].sway), (None, {"winning": 1.0}))

    def test_the_same_seed_prints_the_same_forecast(self):
        first, again, other = ([line for line in self.run_cli(["--pair", "n0", "n1", "--runs", "40", "--seed", s])[1].splitlines() if "| n" in line]
                               for s in ("1", "1", "2"))
        self.assertEqual(first, again)
        self.assertEqual(len(first), 2)
        self.assertNotEqual(first, other)

    def test_a_bad_request_is_refused_with_its_reason(self):
        for argv, part in ((["--pair", "n0", "nobody"], "unknown troop nobody"), (["--pair", "n0:0", "n1"], "1 to 500 men"),
                           (["--pair", "n0:501", "n1"], "1 to 500 men"), (["--pair", "n0:x", "n1"], "1 to 500 men"), ([], "give --pair"),
                           (["--pair", "n0", "n1", "--runs", "-1"], "--runs -1"), (["--pair", "n0", "n1", "--runs", "0"], "--runs 0"),
                           (["--pair", "n0", "n1", "--variant-set", "x"], "--variant-set"),
                           (["--pair", "n0", "n1", "--exclude-troops", "n2"], "--exclude-troops"),
                           (["--battles", "x=y", "--roles", "z"], "--roles")):
            with self.subTest(argv=argv):
                code, text = self.run_cli(argv)
                self.assertEqual(code, 2)
                self.assertIn(part, text)

    def test_a_role_folder_without_its_files_is_refused(self):
        code, text = self.run_cli(["--pair", "n0", "n1"], roles=False)
        self.assertEqual(code, 2)
        self.assertIn("troop_roles", text)

    def test_the_battles_give_the_measures_and_the_errors(self):
        rows = [record("n0", "n1", a_kills=20), record("n0", "r1")]
        with tempfile.TemporaryDirectory() as tmp:
            code, text = self.run_cli(["--battles", FIT_TESTS.write_set(tmp, "synth", rows), "--runs", "10"])
        self.assertEqual(code, 0, text)
        for part in ("2 battles of 2 pairs", f"| MELEE_PAUSE_SECONDS | {C.MELEE_PAUSE_SECONDS:.3f} |", "| foot melee | 1 | 1 |", "| riders | 1 | 1 |",
                     "10 fights for each pair, custom numbers, seed 1678", "0 of them ended at the watch limit", "none / none"):
            self.assertIn(part, text)

    def test_the_seed_of_the_call_is_the_seed_of_the_score(self):
        rows = [record("n0", "n1", a_kills=20), record("n2", "n3", a_kills=12)]
        seen = []
        real = SC.S.paired_difference
        with tempfile.TemporaryDirectory() as tmp, \
                mock.patch.object(SC.S, "paired_difference", lambda a, b, settings: seen.append(settings.seed) or real(a, b, settings)):
            self.run_cli(["--battles", FIT_TESTS.write_set(tmp, "synth", rows), "--runs", "5", "--seed", "77"])
        self.assertEqual(set(seen), {77})

    def test_a_role_file_that_is_no_json_is_named(self):
        with tempfile.TemporaryDirectory() as tmp:
            text = FIT_TESTS.write_set(tmp, "synth", [record("n0", "n1")])
            broken = Path(tmp) / "synth" / "roles" / "troop_roles" / FD.ROLE_FILES[0]
            broken.write_text("{,", encoding="utf-8")
            code, out = self.run_cli(["--battles", text])
        self.assertEqual(code, 2)
        self.assertIn(FD.ROLE_FILES[0], out)
        self.assertIn("is not JSON", out)

    def test_a_folder_with_no_doctrines_file_is_refused(self):
        with tempfile.TemporaryDirectory() as tmp:
            code, out = self.run_cli(["--pair", "n0", "n1", "--troop-data", tmp])
        self.assertEqual(code, 2)
        self.assertIn("culture_doctrines.json", out)

    def test_a_forecast_and_battles_in_one_call_are_refused(self):
        code, text = self.run_cli(["--pair", "n0", "n1", "--battles", "x=y"])
        self.assertEqual(code, 2)
        self.assertIn("not both", text)


if __name__ == "__main__":
    unittest.main()
