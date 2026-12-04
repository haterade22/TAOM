"""A group fight between two troops, blow by blow with dice (#1678), for troop_duel_sim.py.

The duel calculator (troop_duel_fight) is one man against one man in expected values. This is the fight the duel runner
records: two lines of men that close, shoot, strike, lose heart and run. Each man has his own health, shield, missiles, target and
morale; each blow has its own dice. The damage of a blow is the calculator's own arithmetic (troop_duel_engine), so a change
there reaches this model.

No number here is fitted on who won. Rules holds what the calculator has no term for, each a direct reading of recorded
battles (troop_duel_sim.py --battles prints them again) or a stated choice. The morale rules are the engine's and TAOM's
(read in the 1.5.7 source and in Main/Features/CultureDoctrine and TroopRoles):

  * A man starts at 35 + 0 to 29 (even) + the culture's bravery (held to 30 either way), held to 15 to 100. Under half of his start he
    recovers 0.4 a second (CommonAIComponent; the bravery is CultureMoraleService).
  * A death costs up to ten men of his side 4 x weight x (1 + 2 x the share that was dead before him) and gives up to ten enemies 3 x weight;
    the weight is 0.75 for a melee blow and 0.5 for a missile. A man who panics costs his side 1.1 x (1 + 2 x the dead share) and gives the
    enemy 2 (CustomBattleMoraleModel, AgentMoraleInteractionLogic).
  * In a campaign each of these is times the battle power of the man who is gone, and a man takes it over his own morale resistance; both
    grow with the tier (SandboxBattleMoraleModel, CharacterObject). In a Custom Battle both are 1.
  * A culture with a `sway` row (troop_roles.json) scales what a death costs its men and gives its killers, never what a panic does, and its
    men drift every two seconds (SwayMath, SwayWalker). A killer with `terror` (#1720) makes his kill cost that percent more, never his panic.
  * At no morale a man leaves the fight, unless his culture or tier holds him (CultureMoraleService).

Two options of the mod are taken as on, as they were in the recorded battles: Enable Culture Doctrine with its morale (it ships off; without
it there is no bravery and no tier that never routs) and Troop Roles.

Left out: who stands near whom (the engine shakes the men within 4 m first), the general and his fall, dread and rally auras and the roles
that drain or suppress morale, the rows that hold only when a side is outnumbered, the aggression of a culture's doctrine, the party morale
and the perks of a campaign, formations and orders, terrain, the men who are caught while they flee or reach the edge of the field (the engine
counts those as lost, and counts a running man in his side's numbers until then), the lower weight of a death by a weapon that strikes
several men, stamina, knockdown, friendly hits, the missile accuracy of a role, and every trait the calculator leaves out.
"""
from __future__ import annotations

import bisect
import heapq
import itertools
import math
from dataclasses import dataclass, replace

import troop_duel_constants as C
import troop_duel_engine as E
import troop_duel_fight as F

MELEE_WEIGHT, MISSILE_WEIGHT = 0.75, 0.5    # what a death by each is worth to the morale
SHAKEN = 10                                 # men a death or a panic reaches on each side
DRIFT_SECONDS = 2.0
RECOVERY = 0.4                              # morale a second, up to half of the start
IDLE = 5.0                                  # seconds between two looks of a man in reach with no blow to strike


@dataclass(frozen=True)
class Rules:
    """What the calculator has no term for. Measured: mean over pairs of recorded 30 against 30 battles (2026-12-02)."""
    parry: float = 0.25            # blows a man with no shield in the hand stops; 13 pairs
    shield: float = 0.437          # blows a man with a shield in the hand stops; 19 pairs
    bow_hit: float = 0.418         # arrows that hit a man with no shield; 5 pairs
    crossbow_hit: float = 0.342    # 4 pairs
    throw_hit: float = 0.60        # 2 pairs
    missile_block: float = 0.74    # of those, the share a shield in the hand stops; 6 pairs
    bow_range: float = 60.0        # metres at which the damage of a landed missile fits the arithmetic
    crossbow_range: float = 95.0
    throw_range: float = 15.0
    opening: float = 100.0         # choice: metres between the lines when a side with bows or crossbows opens
    throw_opening: float = 30.0    # choice: metres at which a thrower throws
    closing: float = 4.0           # choice: metres between the lines when nobody shoots
    reach: float = 2.0             # choice: metres at which two men strike at each other
    crowd: int = 3                 # choice: men who strike at one man at a time
    waiting: float = 0.5           # seconds of the melee pause (troop_duel_constants) that the men here lose by themselves: the walk to the
    #                                next man, the wait for room, the stun. With it they strike as often as the recorded ones
    model_error: float = 0.20      # spread (natural log) of a side's damage from fight to fight: the arithmetic's own error, 0.18 in
    #                                the damage of a blow and 0.10 in the blocks. 0 leaves the dice alone
    limit: float = 400.0           # seconds

    def hit(self, launcher: str) -> float:
        return {"Bow": self.bow_hit, "Crossbow": self.crossbow_hit}.get(launcher, self.throw_hit)

    def distance(self, launcher: str) -> float:
        return {"Bow": self.bow_range, "Crossbow": self.crossbow_range}.get(launcher, self.throw_range)


@dataclass(frozen=True)
class Force:
    """One side's troop, and what its culture does to the morale of its men."""
    fighter: E.Fighter
    can_panic: bool = True
    bravery: float = 0.0
    sway: dict | None = None
    worth: float = 1.0         # what one of its men is worth to the morale of both sides when he is gone
    resistance: float = 1.0    # what each of its men divides a change of his morale by


def tier_of(level: int) -> int:
    """The troop tier with TAOM's top of 10 (Main/Adapters/TroopTier.cs): ceil((level - 5) / 5), 0 to 10."""
    return max(0, min(10, math.ceil((level - 5) / 5)))


def battle_power(tier: int, mounted: bool) -> float:
    """CharacterObject.GetBattlePower of a troop, the campaign's: 1 at tier 0, 3 on foot at tier 10."""
    power = 0.02 * (2 + tier) * (8 + tier) * (1.2 if mounted else 1.0)
    return max(1.0, 1.0 + 0.5 * (power - 0.02 * 2 * 8))


def force(fighter: E.Fighter, culture: str, level: int, doctrines: dict, roles: dict, campaign: bool = False) -> Force:
    """The Force of a troop with the morale row of its culture (culture_doctrines.json, its "doctrines" block, the default row for a culture with none)
    and the sway row of its culture (the hand-kept troop_roles.json). In a campaign its tier counts for the morale too."""
    by_name = {name.lower(): row for name, row in doctrines.items()}
    row = (by_name.get(culture.lower()) or by_name.get("default") or {}).get("morale") or {}
    tier, floor = tier_of(level), row.get("neverRoutFromTier")
    holds = row.get("neverRout", False) or (floor is not None and tier >= floor)
    bravery = row.get("bravery", 0.0) + (row.get("braveryByTier") or {}).get(str(tier), 0.0)
    sway = ((roles.get("cultures") or {}).get(culture) or {}).get("sway")
    worth, resistance = (battle_power(tier, fighter.mount is not None), 0.5 * tier + 1.0) if campaign else (1.0, 1.0)
    return Force(fighter, not holds, max(-30.0, min(30.0, bravery)), sway, worth, resistance)


def can_fight(fighter: E.Fighter) -> bool:
    """False when no loadout has a blow or a missile the calculator knows (a beast whose bite is not in the weapon data)."""
    return any(lo.foot or lo.saddle or (lo.missile and lo.missile.strike.cycle > 0) for lo in fighter.loadouts)


@dataclass
class _Exchange:
    """What one kind of man (a loadout, mounted or not) does to one kind of enemy. A damage list runs over HIT_WEIGHTS; melee, first and shot
    hold one for each level of the dents the attacker's role makes."""
    shield_in_hand: bool               # the enemy's, in the melee
    melee: list | None = None
    first: list | None = None          # his first blow, when his role charges on foot
    strike: E.Strike | None = None
    shield_damage: float = 0.0
    animal: float | None = None
    sunder: dict | None = None
    bleed: dict | None = None
    bump: list | None = None           # a rider's horse, then his contact blow
    bump_animal: float | None = None
    contact: list | None = None
    contact_bleed: dict | None = None
    shot: list | None = None
    shot_bleed: dict | None = None
    launcher: str = ""
    shots: int = 0
    shot_strike: E.Strike | None = None
    shot_shield: float = 0.0
    shot_shield_in_hand: bool = False
    shot_animal: float = 0.0
    ward: float = 0.0


def _dents(sunder: dict) -> list:
    """The levels a dent can stand at: 0, the step, twice the step, up to the cap."""
    levels = [0.0]
    while sunder.get("step", 0.0) > 0 and levels[-1] < sunder.get("cap", 0.0):
        levels.append(min(sunder["cap"], levels[-1] + sunder["step"]))
    return levels


def _exchange(att: E.Fighter, alo: E.Loadout, mounted: bool, vic: E.Fighter, vlo: E.Loadout, v_mounted: bool, mode: E.Mode,
              rules: Rules) -> _Exchange:
    hand = vlo.shield_hp > 0 and F.shield_in_hand(vic, vlo, v_mounted, att, mounted, mode)
    out = _Exchange(hand)
    strikes = alo.saddle if mounted and alo.saddle else alo.foot
    sunder = att.traits.get("sunder") or None
    if sunder and (sunder.get("step", 0.0) <= 0 or sunder.get("cap", 0.0) <= 0):
        sunder = None
    out.sunder = sunder
    dents = _dents(sunder or {})
    if strikes:
        speed = C.MOUNTED_MELEE_SPEED if mounted else 0.0
        s, _ = F.best_strike(att, strikes, mounted, vic, vlo if hand else replace(vlo, shield_hp=0.0), v_mounted, mode)
        out.bleed = F.bleed_of(att.traits, s) or None
        out.melee = [E.region_damage(s, s.magnitude, att, vic, speed=speed, victim_mounted=v_mounted, dent=d) for d in dents]
        charge = att.traits.get("chargeImpact")
        if charge and not mounted and E.charge_scale(charge, C.FOOT_CHARGE_SPEED) > 0:
            out.first = [E.region_damage(s, s.magnitude, att, vic, speed=C.FOOT_CHARGE_SPEED, victim_mounted=v_mounted, dent=d) for d in dents]
        out.strike = s
        if vlo.shield_hp > 0:
            out.shield_damage = E.shield_damage(s, s.magnitude, vlo.shield_armour, mode, E.shield_break_factor(att.traits, False))
        if v_mounted and vic.mount:
            out.animal = E.mount_damage(s, s.magnitude, att, vic, speed)
    if mounted and att.mount:
        bump = E.Strike("charge", "Blunt", F.bump_magnitude(att, mode), 0.0)
        ram = E.ram_factor(att.traits, att.mount, shield_up=hand)
        out.bump = [d * ram for d in E.region_damage(bump, bump.magnitude, att, vic, attacker_traits={}, scaled=False)]
        if v_mounted and vic.mount:
            out.bump_animal = E.mount_damage(bump, bump.magnitude, F.bare(att), vic) * ram
        if alo.contact:
            speed = att.mount.speed
            best = max(alo.contact, key=lambda s: E.flesh_damage(s, s.magnitude, att, vic, speed=speed, victim_mounted=v_mounted))
            out.contact = E.region_damage(best, best.magnitude, att, vic, speed=speed, victim_mounted=v_mounted)
            out.contact_bleed = F.bleed_of(att.traits, best) or None
    missile = alo.saddle_missile if mounted and alo.saddle_missile else alo.missile
    if missile and missile.strike.cycle > 0:
        s = missile.strike
        magnitude = min(E.MAX_MAGNITUDE, s.magnitude * E.missile_speed_share(rules.distance(missile.launcher)))
        out.shot = [E.region_damage(s, magnitude, att, vic, victim_mounted=v_mounted, dent=d) for d in dents]
        out.launcher, out.shots, out.shot_strike = missile.launcher, missile.shots, s
        out.shot_bleed = F.bleed_of(att.traits, s) or None
        if hand and not (vlo.missile and vlo.missile.two_handed):     # a two-hander and a bow keep the shield on the back, as in the calculator
            out.shot_shield = E.shield_damage(s, magnitude, vlo.shield_armour, mode)
            out.shot_shield_in_hand = True
            out.ward = min(C.MISSILE_WARD_MAX, (vic.traits.get("missileWard") or {}).get("chance", 0.0))
        if v_mounted and vic.mount:
            out.shot_animal = E.mount_damage(s, magnitude, att, vic)
    return out


class _Kinds:
    """The kinds of man in one force: each loadout, mounted and on foot, with its share; a rider's loadouts again for the man whose horse died."""

    def __init__(self, f: E.Fighter):
        kinds = [(share * lo.share, lo, mounted) for share, mounted in F.mounted_states(f) for lo in f.loadouts]
        total = sum(k[0] for k in kinds)
        self.rows = [(lo, mounted) for _, lo, mounted in kinds]
        self.shares = [share / total for share, _, _ in kinds]
        self.cumulative = list(itertools.accumulate(self.shares))
        self.on_foot = {}
        if f.mount is not None:
            for i, (lo, mounted) in list(enumerate(self.rows)):
                if mounted:
                    self.on_foot[i] = len(self.rows)
                    self.rows.append((lo, False))

    def draw(self, x: float) -> int:
        """The kind at the point x (0 to 1) of the shares."""
        return min(bisect.bisect_right(self.cumulative, x), len(self.cumulative) - 1)


class Setup:
    """Two forces and what every kind of man in one does to every kind in the other: built once, fought many times."""

    def __init__(self, a: Force, b: Force, mode: E.Mode, rules: Rules = Rules()):
        self.forces, self.rules = (a, b), rules
        self.kinds = (_Kinds(a.fighter), _Kinds(b.fighter))
        self.table = []
        for s in (0, 1):
            att, vic = self.forces[s].fighter, self.forces[1 - s].fighter
            self.table.append([[_exchange(att, alo, am, vic, vlo, vm, mode, rules) for vlo, vm in self.kinds[1 - s].rows]
                               for alo, am in self.kinds[s].rows])
        launchers = {lo.missile.launcher for kinds in self.kinds for lo, _ in kinds.rows if lo.missile}
        self.gap = (rules.opening if launchers & {"Bow", "Crossbow"} else rules.throw_opening if launchers else rules.closing)
        self.regions, run = [], 0.0
        for _, weight in C.HIT_WEIGHTS:
            run += weight
            self.regions.append(run)


@dataclass(frozen=True)
class Result:
    """One fight. Pairs are (side A, side B); a count belongs to the side that did it, `fled` to the side that ran."""
    kills: tuple
    standing: tuple
    fled: tuple
    seconds: float
    blows: tuple
    blocked: tuple
    shots: tuple
    missile_hits: tuple
    damage: tuple        # health the blows and missiles of the side took, no more than a man had left
    counts: tuple

    @property
    def margin(self) -> float:
        """The duel runner's kill share margin: A's kills over B's count less B's kills over A's count."""
        return self.kills[0] / self.counts[1] - self.kills[1] / self.counts[0]


class _Man:
    __slots__ = ("side", "kind", "health", "shield", "animal", "shots", "target", "attackers", "stands", "met", "dents", "dent_end",
                 "bleed", "bleed_end", "bled_to", "morale", "recovery", "walked", "since", "walking", "speed", "loosed", "struck")


class _Fight:
    """One fight in event order: each man has one next moment on the heap, where he walks, shoots or strikes."""

    def __init__(self, setup: Setup, counts: tuple, rng):
        self.setup, self.rules, self.rng = setup, setup.rules, rng
        self.now, self.queue, self.order = 0.0, [], 0
        self.standing = ([], [])
        self.start = counts
        self.dead, self.fled = [0, 0], [0, 0]
        self.blows, self.blocked, self.shots, self.missile_hits = [0, 0], [0, 0], [0, 0], [0, 0]
        self.damage = [0.0, 0.0]
        sd = self.rules.model_error
        self.strength = [math.exp(rng.gauss(0.0, sd)) if sd > 0 else 1.0 for _ in (0, 1)]
        for side in (0, 1):
            for _ in range(self.start[side]):
                self._enter(side)

    def _enter(self, side: int) -> None:
        own, kinds = self.setup.forces[side], self.setup.kinds[side]
        m = _Man()
        m.side, m.kind = side, kinds.draw(self.rng.random())
        loadout, mounted = kinds.rows[m.kind]
        x = self.setup.table[side][m.kind][0]
        m.health, m.shield = own.fighter.health, loadout.shield_hp
        m.animal = own.fighter.mount.hp if mounted and own.fighter.mount else 0.0
        m.shots = x.shots
        m.target, m.attackers, m.stands = None, 0, True
        m.met = m.loosed = m.struck = False
        m.dents, m.dent_end = 0, 0.0
        m.bleed = m.bleed_end = m.bled_to = 0.0
        m.morale = max(15.0, min(100.0, 35.0 + int(self.rng.random() * 30) + own.bravery))
        m.recovery = m.morale * 0.5
        m.walked = m.since = 0.0
        m.speed = F.speed_of(own.fighter, mounted)
        m.walking = x.shot is None or x.launcher == "Thrown"
        self.standing[side].append(m)
        self._at(self.rng.random() * 0.5, m)

    def _at(self, wait: float, m: _Man) -> None:
        heapq.heappush(self.queue, (self.now + wait, self.order, m))
        self.order += 1

    # ---- where a man is ------------------------------------------------------------------------------------------------

    def _forward(self, m: _Man) -> float:
        """Metres he has come from his own line."""
        return min(self.setup.gap, m.walked + (m.speed * (self.now - m.since) if m.walking else 0.0))

    def _set_pace(self, m: _Man, walking: bool) -> None:
        if m.walking != walking:
            m.walked, m.since, m.walking = self._forward(m), self.now, walking

    # ---- what a blow does ----------------------------------------------------------------------------------------------

    def _region(self) -> int:
        return min(bisect.bisect_right(self.setup.regions, self.rng.random()), len(self.setup.regions) - 1)

    def _bleed_out(self, v: _Man) -> None:
        """The health his bleed took since the last look; it leaves one, as the game's store does."""
        until = min(self.now, v.bleed_end)
        if v.bleed > 0 and until > v.bled_to and v.health > 1.0:
            v.health = max(1.0, v.health - v.bleed * (until - v.bled_to))
        v.bled_to = self.now
        if self.now >= v.bleed_end:
            v.bleed = 0.0

    def _bleed(self, v: _Man, row: dict) -> None:
        """One hit into the victim's single bleed stack (EffectStackTable.Add: a cap under three quarters of the running value changes nothing)."""
        cap = row["cap"]
        if v.bleed > 0 and cap < v.bleed * 0.75:
            return
        until = self.now + row["seconds"]
        v.bleed = max(v.bleed, min(cap, v.bleed + row["step"]))
        v.bleed_end = max(v.bleed_end, until) if v.bleed_end > self.now else until

    def _dented(self, v: _Man, levels: list) -> list:
        """The damage at the dents the man carries now."""
        if self.now >= v.dent_end:
            v.dents = 0
        return levels[min(v.dents, len(levels) - 1)]

    def _hurt(self, v: _Man, damage: list, weight: float) -> float:
        """The damage of the hit: 0 leaves no wound, as `damagedHp` above 0 is the mod's rule."""
        self._bleed_out(v)
        dealt = damage[self._region()] * self.strength[1 - v.side]
        self.damage[1 - v.side] += min(dealt, v.health)
        v.health -= dealt
        if v.health <= 0:
            share = self.dead[v.side] / self.start[v.side]      # the engine counts him after it has shaken the others
            self.dead[v.side] += 1
            self._leave(v)
            self._shake(v.side, 4.0 * weight * (1.0 + 2.0 * share), 3.0 * weight, kill=True)
        return dealt

    def _hurt_animal(self, v: _Man, damage: float) -> None:
        v.animal -= damage
        if v.animal <= 0:
            v.walked, v.since, v.speed = self._forward(v), self.now, C.FOOT_RUN_SPEED
            v.kind = self.setup.kinds[v.side].on_foot.get(v.kind, v.kind)

    def _leave(self, m: _Man) -> None:
        m.stands = False
        self.standing[m.side].remove(m)
        if m.target is not None:
            m.target.attackers -= 1
            m.target = None

    # ---- morale --------------------------------------------------------------------------------------------------------

    def _some(self, men: list) -> list:
        return list(men) if len(men) <= SHAKEN else self.rng.sample(men, SHAKEN)

    def _shake(self, side: int, loss: float, gain: float, kill: bool) -> None:
        """A man of `side` is gone: some of his friends lose heart, some of his enemies gain it. A culture's sway and a killer's terror scale a death only."""
        own, foes = self.standing[side], self.standing[1 - side]
        force, enemy = self.setup.forces[side], self.setup.forces[1 - side]
        sway, theirs = force.sway, enemy.sway
        loss, gain = loss * force.worth / force.resistance, gain * force.worth / enemy.resistance
        if sway and kill:
            numbers = sway.get("numbers", 0.0)
            odds = len(foes) / max(1, len(own))
            loss *= sway.get("casualtyLoss", 1.0) * (max(0.5, min(2.0, odds ** (numbers * 0.5))) if numbers > 0 and odds > 0 else 1.0)
        if kill:
            loss *= 1.0 + (enemy.fighter.traits.get("terror") or {}).get("percent", 0.0) / 100.0
        if theirs and kill:
            gain *= theirs.get("killGain", 1.0)
        for m in self._some(foes):
            m.morale = min(100.0, m.morale + gain)
        broken = []
        for m in self._some(own):
            m.morale = max(0.0, m.morale - loss)
            if m.morale < 0.01 and force.can_panic:
                broken.append(m)
        for m in broken:
            if m.stands:
                self._leave(m)
                self.fled[side] += 1
                self._shake(side, 1.1 * (1.0 + 2.0 * self.dead[side] / self.start[side]), 2.0, kill=False)

    def _drift(self) -> None:
        for side in (0, 1):
            own, foes, sway = self.standing[side], self.standing[1 - side], self.setup.forces[side].sway
            move = 0.0
            if sway:
                ahead = self.dead[1 - side] / self.start[1 - side] - self.dead[side] / self.start[side]
                odds = len(own) / max(1, len(foes))
                move = sway.get("winning", 0.0) * ahead
                if sway.get("numbers", 0.0) > 0 and odds > 0:
                    move += sway["numbers"] * max(-1.0, min(1.0, math.log2(odds))) * 0.5
                move = max(-1.0, min(1.0, move)) * DRIFT_SECONDS
            for m in own:
                if m.morale < m.recovery:
                    m.morale = min(m.recovery, m.morale + RECOVERY * DRIFT_SECONDS)
                if move > 0:
                    m.morale = min(100.0, m.morale + move)
                elif move < 0 and m.morale > 5.0:
                    m.morale = max(5.0, m.morale + move)

    # ---- what a man does at his moment: each returns the seconds to his next one ---------------------------------------

    def _wait(self, s: E.Strike, made: float = 0.0) -> float:
        """The stroke and then the AI's pause, which is random in the game: exponential about its mean. `made` is the part of the pause that
        the model makes in another way."""
        pause = s.pause - made
        return s.cycle + (self.rng.expovariate(1.0 / pause) if pause > 0 else 0.0)

    def _shoot(self, m: _Man, x: _Exchange, foes: list) -> float:
        if x.launcher != "Thrown":
            self._set_pace(m, False)
            if not m.loosed:      # the line does not loose its first arrow as one man
                m.loosed = True
                return x.shot_strike.interval * self.rng.random()
        v = foes[int(self.rng.random() * len(foes))]
        x = self.setup.table[m.side][m.kind][v.kind]
        m.shots -= 1
        self.shots[m.side] += 1
        if self.rng.random() < self.rules.hit(x.launcher) and not self._stopped(v, x):
            self.missile_hits[m.side] += 1
            if v.animal > 0 and self.rng.random() < C.MOUNT_HIT_SHARE:
                self._hurt_animal(v, x.shot_animal)
            else:
                dealt = self._hurt(v, self._dented(v, x.shot), MISSILE_WEIGHT)
                if x.sunder and dealt > 0 and v.stands:
                    v.dents += 1
                    v.dent_end = self.now + x.sunder["seconds"]
                if x.shot_bleed and dealt > 0 and v.stands:
                    self._bleed(v, x.shot_bleed)
        return self._wait(x.shot_strike)

    def _stopped(self, v: _Man, x: _Exchange) -> bool:
        if not x.shot_shield_in_hand or v.shield <= 0:
            return False
        if self.rng.random() < self.rules.missile_block:
            v.shield -= x.shot_shield
            return True
        return x.ward > 0 and self.rng.random() < x.ward

    def _walk(self, m: _Man, x: _Exchange, foes: list, distance: float) -> float:
        self._set_pace(m, True)
        nearest = max(foes, key=self._forward)
        goal = self.rules.reach - 0.1
        if m.shots > 0 and x.launcher == "Thrown" and distance > self.rules.throw_opening:
            goal = self.rules.throw_opening
        return max(0.1, (distance - goal) / (m.speed + (nearest.speed if nearest.walking else 0.0)))

    def _pick(self, m: _Man, foes: list):
        """The man he strikes at: his last one while he stands, then one that has room for one more, in reach or a step behind that."""
        if m.target is not None and m.target.stands:
            return m.target
        edge = self.setup.gap - self._forward(m) - 2.0 * self.rules.reach
        free = [v for v in foes if v.attackers < self.rules.crowd and self._forward(v) >= edge]
        if not free:
            return None
        m.target = free[int(self.rng.random() * len(free))]
        m.target.attackers += 1
        return m.target

    def _strike(self, m: _Man, foes: list) -> float:
        self._set_pace(m, False)
        v = self._pick(m, foes)
        if v is None:
            return 1.0
        x = self.setup.table[m.side][m.kind][v.kind]
        if not m.met:       # his horse goes into the line; on foot he takes his guard before the first blow
            m.met = True
            return self._ride_down(m, v, x) if x.bump is not None and m.animal > 0 else self._wait(x.strike, self.rules.waiting)
        return self._blow(m, v, x, None)

    def _ride_down(self, m: _Man, v: _Man, x: _Exchange) -> float:
        """The horse goes into the man, and the rider strikes his contact blow at him if he still stands, perhaps on foot now."""
        if v.animal > 0 and x.bump_animal is not None:
            self._hurt_animal(v, x.bump_animal)
        else:
            self._hurt(v, x.bump, MELEE_WEIGHT)
        if x.contact is None or not v.stands:
            return self._wait(x.strike, self.rules.waiting)
        x = self.setup.table[m.side][m.kind][v.kind]
        return self._blow(m, v, x, x.contact)

    def _parried(self, v: _Man, x: _Exchange) -> bool:
        return self.rng.random() < (self.rules.shield if x.shield_in_hand and v.shield > 0 else self.rules.parry)

    def _blow(self, m: _Man, v: _Man, x: _Exchange, contact: list | None) -> float:
        """One blow with what it does to the man, his shield or his horse: `contact` is the damage of a rider's contact blow."""
        self.blows[m.side] += 1
        first, m.struck = x.first is not None and not m.struck, True
        wait = self._wait(x.strike, self.rules.waiting)
        if self._parried(v, x):
            self.blocked[m.side] += 1
            if x.shield_in_hand and v.shield > 0:
                v.shield -= x.shield_damage
            return wait + x.strike.stun
        if v.animal > 0 and x.animal is not None and self.rng.random() < C.MOUNT_HIT_SHARE:
            self._hurt_animal(v, x.animal)
            return wait
        self._hurt(v, contact or self._dented(v, x.first if first else x.melee), MELEE_WEIGHT)
        if x.sunder and v.stands:
            v.dents += 1
            v.dent_end = self.now + x.sunder["seconds"]
        bleed = x.contact_bleed if contact is not None else x.bleed
        if bleed and v.stands:
            self._bleed(v, bleed)
        return wait

    def _act(self, m: _Man, foes: list) -> float:
        x = self.setup.table[m.side][m.kind][0]
        distance = self.setup.gap - max(map(self._forward, foes)) - self._forward(m)
        near = distance <= self.rules.reach
        if x.shot is not None and m.shots > 0 and (x.launcher != "Thrown" or distance <= self.rules.throw_opening):
            # He keeps shooting until an enemy is at him; with no blade, or with no room at that enemy, he shoots on.
            if not near or x.strike is None or self._pick(m, foes) is None:
                return self._shoot(m, x, foes)
        if x.strike is None:
            self._set_pace(m, False)
            return IDLE
        return self._strike(m, foes) if near else self._walk(m, x, foes, distance)

    def run(self) -> Result:
        drift = DRIFT_SECONDS
        while self.queue and self.standing[0] and self.standing[1]:
            moment, _, m = heapq.heappop(self.queue)
            if moment > self.rules.limit:
                break
            self.now = moment
            while self.now >= drift:
                self._drift()
                drift += DRIFT_SECONDS
            if m.stands:
                self._at(self._act(m, self.standing[1 - m.side]), m)
        return Result((self.dead[1], self.dead[0]), (len(self.standing[0]), len(self.standing[1])), tuple(self.fled), self.now,
                      tuple(self.blows), tuple(self.blocked), tuple(self.shots), tuple(self.missile_hits), tuple(self.damage),
                      self.start)


def fight(setup: Setup, counts: tuple, rng) -> Result:
    """One fight of counts[0] against counts[1] men to the end (a side has no man left who stands) or to the limit."""
    return _Fight(setup, counts, rng).run()
