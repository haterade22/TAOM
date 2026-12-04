"""A duel between two troops, and each troop's scores, for the troop duel calculator (#1670).

A duel A against B is two numbers: the seconds A needs to kill one B, and the seconds B needs to kill
one A. The faster side wins; the margin is the slower time over the faster. Expected values, not
dice: the same input gives the same answer. Every stated number is in troop_duel_constants.

The fight, for one loadout of each side:
  * A missile troop shoots first. Against a troop that walks or rides at it, for the time that troop
    takes to cover ENGAGE_RANGE_M, at half that range on average. Against another missile troop, all
    its ammunition at ENGAGE_RANGE_M, then it walks in.
  * A melee troop facing a missile troop walks in under fire first.
  * At contact a rider charges once: his horse bumps the victim and his first blow is the couch (a
    couchable weapon) or a blow at the horse's speed, with his chargeImpact at that speed. A man on foot
    with chargeImpact runs into his first blow at FOOT_CHARGE_SPEED. Then blow follows blow.
  * A shield stops SHIELD_BLOCK_SHARE of melee blows (MISSILE_SHIELD_BLOCK_SHARE of missiles) until its
    hit points are gone; the missileWard trait ignores a missile while the shield is in the hand. A
    blocked melee blow costs its attacker his stun (Strike.stun); a blow that lands costs none. A
    shield counts only while its bearer fights with a mode a shield allows (Strike.shield_ok), and not
    while he shoots a bow or a crossbow (both hands). A rider's animal takes MOUNT_HIT_SHARE of the
    blows that get through until it dies.
  * Between two blows or shots lie the swing, the draw or the reload and the AI's pause (Strike.interval).
  * A landed hit leaves the attacker's role effects (#1690, #1719): a piercing melee blow or a wounding missile leaves
    puncture when the attacker has one, another landed melee blow leaves bleed (both pay through the victim's one
    bleed, never under one health), and a landed melee blow or a wounding missile leaves sunder dents. Each grows to its cap and ends when
    the next landed hit comes too late (stack_life).
  * The melee mode is the one that kills this victim soonest (best_strike): blocked blows, their stun
    and the shield's hit points count, not only damage over the interval.
"""
from __future__ import annotations

import functools
import math
from dataclasses import dataclass, replace

import troop_duel_constants as C
import troop_duel_engine as E

INF = float("inf")


@dataclass(frozen=True)
class Duel:
    a: str
    b: str
    a_time: float   # seconds A needs to kill B
    b_time: float   # seconds B needs to kill A

    @property
    def winner(self) -> str:
        if self.a_time >= C.DUEL_TIME_CAP and self.b_time >= C.DUEL_TIME_CAP:
            return ""
        return self.a if self.a_time < self.b_time else self.b if self.b_time < self.a_time else ""

    @property
    def margin(self) -> float:
        """The slower time over the faster, held to the cap: 1 is even."""
        fast, slow = sorted((min(self.a_time, C.DUEL_TIME_CAP), min(self.b_time, C.DUEL_TIME_CAP)))
        return slow / fast if fast > 0 else C.DUEL_TIME_CAP


@dataclass
class _Pools:
    health: float
    shield: float
    mount: float
    delay: float = 0.0   # seconds of attacker stun from the blows the shield blocked
    bleed: float = 0.0   # health a second the man loses
    sunder: float = 0.0  # percent of his armour the blows took


@dataclass(frozen=True)
class _Blow:
    """One blow's expected effect: damage to the body, to the shield, to the animal, and its shares."""
    flesh: float
    shield: float
    mount: float
    block: float
    ward: float = 0.0
    hit: float = 1.0
    stun: float = 0.0    # the attacker's stun on a blocked blow
    cycle: float = 0.0   # seconds of the swing and the mean pause before the next, for the time of a stack
    bleed: float = 0.0   # a landed hit's step and cap (#1690 bleed, #1719 puncture); a missile uses puncture only
    bleed_cap: float = 0.0
    sunder: float = 0.0
    sunder_cap: float = 0.0
    flesh_dented: float = 0.0   # flesh with the dents at their cap
    pause: float = 0.0
    bleed_seconds: float = INF  # how long a stack lasts after the last landed blow
    sunder_seconds: float = INF

    @property
    def leaves(self) -> bool:
        return self.bleed_cap > 0 or self.sunder_cap > 0


@dataclass
class _Tally:
    """What the blows of one walk did, as expected counts: for exchange(), never for a kill time."""
    blows: float = 0.0
    blocked: float = 0.0     # stopped by the shield
    on_man: float = 0.0
    on_animal: float = 0.0
    warded: float = 0.0      # missiles the missileWard trait ignored
    bare: float = 0.0        # blows at a victim with no shield in hand or none left
    dented: float = 0.0      # on_man, each blow times the share of the full dent it met (#1690)

    def add(self, hit: float, block: float, on_mount: float, ward: float, shielded: bool, count: float = 1.0) -> None:
        through = hit * (1.0 - block)
        self.blows += count
        self.blocked += hit * block * count
        self.on_animal += through * on_mount * count
        self.warded += through * (1.0 - on_mount) * ward * count
        self.on_man += through * (1.0 - on_mount) * (1.0 - ward) * count
        if not shielded:
            self.bare += hit * count


@functools.lru_cache(maxsize=4096)
def stack_life(landed: float, cycle: float, pause: float, seconds: float) -> tuple:
    """(seconds a stack runs, share of it that the next blow still finds), a blow, for one man's blows of which the share `landed`
    lands and refreshes the stack. The pause is taken as exponential, so the gap between landed blows is the swing and an
    exponential rest; `keep` is the chance that it ends inside the stack's time. The two numbers make _step's running mean stand
    where the landed blows' own stack stands: exactly while no man is at the cap, and too high by up to a sixth once some are, since a
    cap on the mean takes less than the mean of capped stacks (the spear and the pike bleed, two blows from their caps)."""
    if landed <= 0:
        return 0.0, 1.0
    rest = (cycle + pause) / landed - cycle
    if seconds <= cycle:
        return seconds, 0.0
    keep = 1.0 - math.exp((cycle - seconds) / rest) if rest > 0 else 1.0
    run = landed * (cycle + rest * keep) / (landed + (1.0 - landed) * keep)
    return run, keep / (keep + landed * (1.0 - keep))


def _step(pools: _Pools, blow: _Blow, limit: float, tally: _Tally | None = None) -> float:
    """Blows (whole) until the body's health is gone, at most `limit`; INF when it is never gone. A tally only counts
    the blows this walk makes; it changes no number. The damage between no dent and the full dent is read off the
    straight line between the two."""
    n = 0
    while n < limit:
        if pools.health <= 0:
            return n
        block = blow.block if pools.shield > 0 else 0.0
        ward = blow.ward if pools.shield > 0 else 0.0
        through = blow.hit * (1.0 - block)
        on_mount = C.MOUNT_HIT_SHARE if pools.mount > 0 else 0.0
        dent = min(1.0, pools.sunder / blow.sunder_cap) if blow.sunder_cap > 0 else 0.0
        flesh = blow.flesh + (blow.flesh_dented - blow.flesh) * dent
        on_man = through * (1.0 - on_mount)
        landed = on_man * (1.0 - ward)
        body = landed * flesh
        if pools.shield <= 0 and pools.mount <= 0 and not blow.leaves:
            if body <= 0:
                return INF
            left = math.floor(max(0.0, limit - n))
            need = math.ceil(pools.health / body - 1e-9)
            if tally is not None:
                tally.add(blow.hit, 0.0, 0.0, 0.0, False, min(need, left))
            if need > left:
                pools.health -= body * left
                return INF
            pools.health -= body * need
            return n + need
        if body <= 0 and blow.shield * block <= 0 and blow.mount * on_mount <= 0:
            return INF
        if tally is not None:
            tally.add(blow.hit, block, on_mount, ward, pools.shield > 0)
            tally.dented += on_man * (1.0 - ward) * dent
        pools.shield -= blow.hit * block * blow.shield
        pools.delay += blow.hit * block * blow.stun
        pools.mount -= through * on_mount * blow.mount
        pools.health -= body
        if blow.bleed_cap > 0:
            run, keep = stack_life(landed, blow.cycle, blow.pause, blow.bleed_seconds)
            pools.bleed = max(pools.bleed, min(blow.bleed_cap, pools.bleed + blow.bleed * landed))
            if pools.health > 1.0:
                pools.health = max(1.0, pools.health - pools.bleed * run)
            pools.bleed *= keep
        if blow.sunder_cap > 0:
            pools.sunder = (min(blow.sunder_cap, pools.sunder + blow.sunder * landed)
                            * stack_life(landed, blow.cycle, blow.pause, blow.sunder_seconds)[1])
        n += 1
    return n if pools.health <= 0 else INF


def bleed_of(role: dict, strike: E.Strike) -> dict:
    """The bleed row a landed hit leaves (#1690, #1719): puncture on a missile or a piercing melee blow when the
    attacker has one, else bleed on melee and nothing on a missile."""
    puncture = role.get("puncture") or {}
    has_puncture = puncture.get("step", 0.0) > 0 and puncture.get("cap", 0.0) > 0
    if strike.damage_type == "Pierce" and has_puncture:
        return puncture
    return {} if strike.missile else role.get("bleed") or {}


def _blow(att: E.Fighter, strike: E.Strike, magnitude: float, vic: E.Fighter, lo: E.Loadout, mode: E.Mode, *,
          speed: float = 0.0, victim_mounted: bool = False, hit: float = 1.0, traits: dict | None = None) -> _Blow:
    role = att.traits if traits is None else traits
    flesh = E.flesh_damage(strike, magnitude, att, vic, speed=speed, attacker_traits=traits, victim_mounted=victim_mounted)
    mount = E.mount_damage(strike, magnitude, att, vic, speed) if victim_mounted and vic.mount else 0.0
    shield = 0.0
    if lo.shield_hp > 0:
        breaks = E.shield_break_factor(role, strike.missile)
        shield = E.shield_damage(strike, magnitude, lo.shield_armour, mode, breaks)
    block = (C.MISSILE_SHIELD_BLOCK_SHARE if strike.missile else C.SHIELD_BLOCK_SHARE) if lo.shield_hp > 0 else 0.0
    ward = 0.0
    if strike.missile and lo.shield_hp > 0:
        ward = min(C.MISSILE_WARD_MAX, (vic.traits.get("missileWard") or {}).get("chance", 0.0)) * C.WARD_SHIELD_IN_HAND_SHARE
    bleed = bleed_of(role, strike)
    sunder = role.get("sunder") or {}
    if sunder.get("step", 0.0) <= 0 or sunder.get("cap", 0.0) <= 0:
        sunder = {}
    dented = (E.flesh_damage(strike, magnitude, att, vic, speed=speed, attacker_traits=traits, victim_mounted=victim_mounted,
                             dent=sunder["cap"]) if sunder else flesh)
    return _Blow(flesh, shield, mount, block, ward, hit, strike.stun, strike.cycle, bleed.get("step", 0.0), bleed.get("cap", 0.0),
                 sunder.get("step", 0.0), sunder.get("cap", 0.0), dented, strike.pause, bleed.get("seconds", INF),
                 sunder.get("seconds", INF))


def _missile_strike(m: E.Missile, distance: float) -> tuple[E.Strike, float]:
    mag = min(E.MAX_MAGNITUDE, m.strike.magnitude * E.missile_speed_share(distance))
    return m.strike, mag


def _rate(att: E.Fighter, s: E.Strike, vic: E.Fighter, victim_mounted: bool, speed: float) -> float:
    return E.flesh_damage(s, s.magnitude, att, vic, speed=speed, victim_mounted=victim_mounted) / s.interval


def _melee_choice(att: E.Fighter, strikes, vic: E.Fighter, victim_mounted: bool, speed: float):
    """The melee mode with the most body damage a second against this victim, for the scores (no shield)."""
    best, best_rate = None, -1.0
    for s in strikes:
        rate = _rate(att, s, vic, victim_mounted, speed)
        if rate > best_rate:
            best, best_rate = s, rate
    return best


def _fresh(vic: E.Fighter, vlo: E.Loadout, v_mounted: bool) -> _Pools:
    return _Pools(vic.health, vlo.shield_hp, vic.mount.hp if v_mounted and vic.mount else 0.0)


def _melee_time(att, strike: E.Strike, a_mounted: bool, vic, vlo: E.Loadout, v_mounted: bool, mode: E.Mode,
                pools: _Pools, t: float, tally: _Tally | None = None) -> float:
    """From contact on, with this one mode: a foot charge's first blow, then blow after blow. Spends `pools`."""
    charge = att.traits.get("chargeImpact")
    if not a_mounted and charge and E.charge_scale(charge, C.FOOT_CHARGE_SPEED) > 0:
        first = _blow(att, strike, strike.magnitude, vic, vlo, mode, speed=C.FOOT_CHARGE_SPEED, victim_mounted=v_mounted)
        if _step(pools, first, 1, tally) != INF:
            return t + strike.interval + pools.delay
        t += strike.interval
    speed = C.MOUNTED_MELEE_SPEED if a_mounted else 0.0
    blow = _blow(att, strike, strike.magnitude, vic, vlo, mode, speed=speed, victim_mounted=v_mounted)
    n = _step(pools, blow, max(0.0, (C.DUEL_TIME_CAP - t) / strike.interval), tally)
    return t + n * strike.interval + pools.delay if n != INF else INF


def best_strike(att: E.Fighter, strikes, a_mounted: bool, vic: E.Fighter, vlo: E.Loadout, v_mounted: bool,
                mode: E.Mode, pools: _Pools | None = None, t: float = 0.0):
    """(mode, seconds): the melee mode that kills this victim in this defence soonest, from these pools (fresh
    when None), each tried on a copy. A tie (both past the cap) goes to the most body damage a second. The
    AI's own choice is native."""
    start = _fresh(vic, vlo, v_mounted) if pools is None else pools
    speed = C.MOUNTED_MELEE_SPEED if a_mounted else 0.0
    best = None
    for s in strikes:
        key = (_melee_time(att, s, a_mounted, vic, vlo, v_mounted, mode, replace(start), t),
               -_rate(att, s, vic, v_mounted, speed))
        if best is None or key < best[0]:
            best = (key, s)
    return (None, INF) if best is None else (best[1], best[0][0])


def speed_of(f: E.Fighter, mounted: bool) -> float:
    return f.mount.speed if mounted and f.mount else C.FOOT_RUN_SPEED


def shots_in(phase: float, cycle: float) -> int:
    """Whole shots of this cycle in a phase of these seconds. A phase that is a whole number of cycles keeps its last shot
    when the division comes out a hair under it (60 / 4.5 over 1.0256410256410258 is 12.999999999999998)."""
    return math.floor(phase / cycle + 1e-9)


def kill_time(att: E.Fighter, alo: E.Loadout, a_mounted: bool, vic: E.Fighter, vlo: E.Loadout, v_mounted: bool,
              v_ranged: bool, mode: E.Mode) -> float:
    """Seconds this loadout of `att` needs to kill `vic` in that loadout, INF past the cap. A mounted attacker shoots his
    loadout's saddle missile when it has one."""
    pools = _Pools(vic.health, vlo.shield_hp, vic.mount.hp if v_mounted and vic.mount else 0.0)
    t = 0.0
    missile = alo.saddle_missile if a_mounted and alo.saddle_missile else alo.missile
    shots_left = missile.shots if missile else 0
    if missile and missile.strike.cycle > 0:
        shooting = vlo
        if v_ranged:
            phase, distance, shots = shots_left * missile.strike.interval, C.ENGAGE_RANGE_M, shots_left
            if vlo.stows_shield_to_shoot:   # he shoots back with a bow or crossbow: his shield is on his back
                shooting = replace(vlo, shield_hp=0.0)
        else:
            phase, distance = C.ENGAGE_RANGE_M / speed_of(vic, v_mounted), C.ENGAGE_RANGE_M / 2.0
            shots = min(shots_left, shots_in(phase, missile.strike.interval))
        strike, mag = _missile_strike(missile, distance)
        blow = _blow(att, strike, mag, vic, shooting, mode, victim_mounted=v_mounted,
                     hit=E.hit_chance(missile.spread, distance))
        n = _step(pools, blow, shots)
        if n != INF:
            return n * missile.strike.interval + pools.delay
        shots_left -= shots
        walk = C.ENGAGE_RANGE_M / speed_of(att, a_mounted) if v_ranged else 0.0
        t = phase + walk
        gap = walk if v_ranged else max(0.0, phase - shots * missile.strike.interval)
        if gap >= blow.sunder_seconds:
            pools.sunder = 0.0
        if gap >= blow.bleed_seconds:
            pools.bleed = 0.0
    elif v_ranged:
        t = C.ENGAGE_RANGE_M / speed_of(att, a_mounted)
    melee = alo.saddle if a_mounted and alo.saddle else alo.foot
    if a_mounted and att.mount:
        t += _charge(att, alo, vic, vlo, v_mounted, pools, mode)
        if pools.health <= 0:
            return t + pools.delay
    if not melee:
        if not missile or shots_left <= 0:
            return INF
        strike, mag = _missile_strike(missile, C.POINT_BLANK_RANGE_M)
        blow = _blow(att, strike, mag, vic, vlo, mode, victim_mounted=v_mounted,
                     hit=E.hit_chance(missile.spread, C.POINT_BLANK_RANGE_M))
        n = _step(pools, blow, min(shots_left, (C.DUEL_TIME_CAP - t) / strike.interval))
        return t + n * strike.interval + pools.delay if n != INF else INF
    return best_strike(att, melee, a_mounted, vic, vlo, v_mounted, mode, pools, t)[1]


def bump_magnitude(att: E.Fighter, mode: E.Mode) -> float:
    m = att.mount
    return min(E.MAX_MAGNITUDE, E.horse_charge_magnitude(m.speed, m.charge, mode, m.culture_factor))


def _charge(att, alo, vic, vlo, v_mounted, pools: _Pools, mode) -> float:
    """The opening charge: the horse's bump (no role trait of either side but the ram: TroopRoleHooks.Declined
    turns the role scaling down for a horse charge; the ram needs a war machine's mount and an unblocked charge,
    E.ram_factor) and the contact blow. Takes the contact blow's time."""
    bump = E.Strike("charge", "Blunt", bump_magnitude(att, mode), 0.0)
    ram = E.ram_factor(att.traits, att.mount, shield_up=pools.shield > 0)
    if v_mounted and vic.mount:
        pools.mount -= E.mount_damage(bump, bump.magnitude, bare(att), vic) * ram
    else:
        pools.health -= E.flesh_damage(bump, bump.magnitude, att, vic, attacker_traits={}, scaled=False) * ram
    if not alo.contact or pools.health <= 0:
        return 0.0
    best = max(alo.contact, key=lambda s: E.flesh_damage(s, s.magnitude, att, vic, speed=att.mount.speed,
                                                          victim_mounted=v_mounted))
    _step(pools, _blow(att, best, best.magnitude, vic, vlo, mode, speed=att.mount.speed, victim_mounted=v_mounted), 1)
    return best.interval


def bare(f: E.Fighter) -> E.Fighter:
    return E.Fighter(f.id, f.function, f.health, f.armour, f.loadouts, {}, f.race, f.absorbed, f.incoming,
                     f.mount, f.mounted_share, f.beast)


def mounted_states(f: E.Fighter):
    """(share, mounted) for a fighter: mounted with its mounted share, on foot with the rest."""
    if f.mount is None or f.mounted_share <= 0:
        return ((1.0, False),)
    if f.mounted_share >= 1:
        return ((1.0, True),)
    return ((f.mounted_share, True), (1.0 - f.mounted_share, False))


def shield_in_hand(f: E.Fighter, lo: E.Loadout, mounted: bool, opp: E.Fighter, opp_mounted: bool,
                    mode: E.Mode) -> bool:
    """True when the melee mode this loadout picks against `opp` allows a shield. The pick is best_strike's,
    as a mean over `opp`'s own shields (taken as raised, so the choice does not chase itself). With no melee
    mode, a bow or crossbow keeps shooting at point blank with the shield on the back."""
    melee = lo.saddle if mounted and lo.saddle else lo.foot
    if not melee:
        return not (lo.missile and lo.missile.two_handed)
    defences = defence_loadouts(opp)
    speed = C.MOUNTED_MELEE_SPEED if mounted else 0.0

    def key(s):
        mean = sum(d.share * min(C.DUEL_TIME_CAP, best_strike(f, (s,), mounted, opp, d, opp_mounted, mode)[1])
                   for d in defences)
        return mean, -_rate(f, s, opp, opp_mounted, speed)
    return min(melee, key=key).shield_ok


def defence_loadouts(f: E.Fighter, opp: E.Fighter | None = None, mounted: bool = False, opp_mounted: bool = False,
                     mode: E.Mode | None = None):
    """The victim's loadouts folded to at most three: a shield always in hand, a shield on the back while a bow
    or crossbow shoots (each the mean of its shields), and none. Against `opp` (with `mode`), a loadout whose
    chosen melee mode refuses a shield (a two-hander) fights without it."""
    with_shield = [lo for lo in f.loadouts
                   if lo.shield_hp > 0 and (opp is None or shield_in_hand(f, lo, mounted, opp, opp_mounted, mode))]
    share = sum(lo.share for lo in with_shield)
    out = []
    for stows in (False, True):
        group = [lo for lo in with_shield if bool(lo.missile and lo.missile.two_handed) == stows]
        part = sum(lo.share for lo in group)
        if part > 0:
            hp = sum(lo.shield_hp * lo.share for lo in group) / part
            arm = sum(lo.shield_armour * lo.share for lo in group) / part
            out.append(E.Loadout(part, shield_hp=hp, shield_armour=arm, stows_shield_to_shoot=stows))
    if share < 1:
        out.append(E.Loadout(1.0 - share))
    return out


def is_ranged(f: E.Fighter) -> bool:
    return sum(lo.share for lo in f.loadouts if lo.missile) >= 0.5


def expected_kill_time(att: E.Fighter, vic: E.Fighter, mode: E.Mode) -> float:
    """The mean over both sides' loadouts and mounted states of kill_time, a time past the cap counted at the cap."""
    total = 0.0
    v_ranged = is_ranged(vic)
    for a_share, a_mounted in mounted_states(att):
        for v_share, v_mounted in mounted_states(vic):
            defences = defence_loadouts(vic, att, v_mounted, a_mounted, mode)
            for alo in att.loadouts:
                for vlo in defences:
                    t = kill_time(att, alo, a_mounted, vic, vlo, v_mounted, v_ranged, mode)
                    total += a_share * v_share * alo.share * vlo.share * min(t, C.DUEL_TIME_CAP)
    return total


def duel(a: E.Fighter, b: E.Fighter, mode: E.Mode) -> Duel:
    return Duel(a.id, b.id, expected_kill_time(a, b, mode), expected_kill_time(b, a, mode))


@dataclass(frozen=True)
class Exchange:
    """What one attacker's blows and shots do to one victim, as expected values over the mounted states and loadouts that
    expected_kill_time weighs (#1678). The melee numbers are one kill from contact with the mode best_strike picks, with no
    missile phase and no rider's charge before it; a count is a mean over the cases with a melee mode. The missile numbers
    are the shooting phase of kill_time: its range, its hit chance and the victim's shield while he is shot at."""
    health: float
    melee: float = 0.0                    # share of the attacker's cases with a melee mode
    flesh: float = 0.0                    # body damage of one landed blow
    cycle: float = 0.0                    # seconds from one blow to the next (Strike.interval)
    blows: float = 0.0                    # blows of one kill
    blocked: float = 0.0
    on_man: float = 0.0
    on_animal: float = 0.0
    bare: float = 0.0                     # blows at a victim with no shield in hand or none left
    shield_in_hand: float = 0.0           # share of the victim's loadouts with a shield in hand in the melee
    unfinished: float = 0.0               # share of the melee cases that do not kill inside the cap
    missile: float = 0.0                  # share of the attacker's cases with a missile
    spread: float = 0.0
    distance: float = 0.0                 # the range the model shoots at
    hit: float = 0.0                      # hit_chance at that range, before any shield
    capped: float = 0.0                   # share of the missile cases whose cone is no wider than a man at that range
    missile_shield_in_hand: float = 0.0   # share of the victim's loadouts with a shield in hand while he is shot at
    missile_block: float = 0.0            # the share of shots at such a shield that it stops
    missile_ward: float = 0.0             # the share of the rest that missileWard ignores
    missile_flesh: float = 0.0            # body damage of one landed missile
    shot_cycle: float = 0.0
    shots: float = 0.0
    launchers: tuple = ()

    @property
    def blocked_share(self) -> float:
        """Blocked blows over all blows of the kill (a melee blow always arrives)."""
        return self.blocked / self.blows if self.blows > 0 else 0.0

    @property
    def animal_share(self) -> float:
        """The animal's share of the blows that got through."""
        through = self.on_animal + self.on_man
        return self.on_animal / through if through > 0 else 0.0


_MELEE_KEYS = ("w", "flesh", "cycle", "blows", "blocked", "on_man", "on_animal", "bare", "in_hand", "unfinished")
_SHOT_KEYS = ("w", "spread", "distance", "hit", "capped", "in_hand", "block", "ward", "flesh", "cycle", "shots")


def exchange(att: E.Fighter, vic: E.Fighter, mode: E.Mode) -> Exchange:
    """The per-blow quantities behind expected_kill_time(att, vic, mode). It reads the same choices and changes no result.
    The flesh of a melee blow is the standing blow at the mean dent (#1690) that the blows of the walk met; the foot charge's
    first blow is in no man's number."""
    v_ranged = is_ranged(vic)
    melee, shot, launchers = dict.fromkeys(_MELEE_KEYS, 0.0), dict.fromkeys(_SHOT_KEYS, 0.0), set()
    for a_share, a_mounted in mounted_states(att):
        for v_share, v_mounted in mounted_states(vic):
            for alo in att.loadouts:
                for vlo in defence_loadouts(vic, att, v_mounted, a_mounted, mode):
                    w = a_share * v_share * alo.share * vlo.share
                    strikes = alo.saddle if a_mounted and alo.saddle else alo.foot
                    if strikes:
                        strike, _ = best_strike(att, strikes, a_mounted, vic, vlo, v_mounted, mode)
                        tally = _Tally()
                        done = _melee_time(att, strike, a_mounted, vic, vlo, v_mounted, mode, _fresh(vic, vlo, v_mounted), 0.0,
                                           tally)
                        blow = _blow(att, strike, strike.magnitude, vic, vlo, mode,
                                     speed=C.MOUNTED_MELEE_SPEED if a_mounted else 0.0, victim_mounted=v_mounted)
                        flesh = blow.flesh + (blow.flesh_dented - blow.flesh) * (tally.dented / tally.on_man if tally.on_man > 0 else 0.0)
                        values = (1.0, flesh, strike.interval, tally.blows, tally.blocked, tally.on_man, tally.on_animal,
                                  tally.bare, float(vlo.shield_hp > 0), float(done == INF))
                        for key, value in zip(_MELEE_KEYS, values):
                            melee[key] += w * value
                    missile = alo.saddle_missile if a_mounted and alo.saddle_missile else alo.missile
                    if missile and missile.strike.cycle > 0:
                        distance = C.ENGAGE_RANGE_M if v_ranged else C.ENGAGE_RANGE_M / 2.0
                        shooting = replace(vlo, shield_hp=0.0) if v_ranged and vlo.stows_shield_to_shoot else vlo
                        strike, mag = _missile_strike(missile, distance)
                        blow = _blow(att, strike, mag, vic, shooting, mode, victim_mounted=v_mounted)
                        launchers.add(missile.launcher)
                        values = (1.0, missile.spread, distance, E.hit_chance(missile.spread, distance),
                                  float(missile.spread * distance <= C.TARGET_RADIUS_M), float(shooting.shield_hp > 0),
                                  blow.block, blow.ward, blow.flesh, strike.interval, float(missile.shots))
                        for key, value in zip(_SHOT_KEYS, values):
                            shot[key] += w * value
    m, s, held = melee["w"] or 1.0, shot["w"] or 1.0, shot["in_hand"] or 1.0
    return Exchange(vic.health, melee["w"], melee["flesh"] / m, melee["cycle"] / m, melee["blows"] / m, melee["blocked"] / m,
                    melee["on_man"] / m, melee["on_animal"] / m, melee["bare"] / m, melee["in_hand"] / m, melee["unfinished"] / m,
                    shot["w"], shot["spread"] / s, shot["distance"] / s, shot["hit"] / s, shot["capped"] / s, shot["in_hand"] / s,
                    shot["block"] / held, shot["ward"] / held, shot["flesh"] / s, shot["cycle"] / s, shot["shots"] / s,
                    tuple(sorted(launchers)))


def reference_victim(armour: dict, fid: str = "reference") -> E.Fighter:
    """A man of 100 hit points in the given armour: no shield, no trait, on foot."""
    return E.Fighter(fid, "reference", 100.0, dict(armour), (E.Loadout(1.0),))


def melee_dps(f: E.Fighter, armour: dict) -> float:
    """Body damage a second against a reference man in this armour, the mean over the loadouts (an index)."""
    vic = reference_victim(armour)
    total = 0.0
    for lo in f.loadouts:
        strikes = lo.foot
        best = _melee_choice(f, strikes, vic, False, 0.0) if strikes else None
        if best is not None:
            total += lo.share * E.flesh_damage(best, best.magnitude, f, vic) / best.interval
    return total


def missile_dps(f: E.Fighter, armour: dict, distance: float = C.ENGAGE_RANGE_M) -> float:
    vic = reference_victim(armour)
    total = 0.0
    for lo in f.loadouts:
        if lo.missile and lo.missile.strike.cycle > 0:
            strike, mag = _missile_strike(lo.missile, distance)
            hit = E.hit_chance(lo.missile.spread, distance)
            total += lo.share * hit * E.flesh_damage(strike, mag, f, vic) / strike.interval
    return total


def blows_to_die(f: E.Fighter, damage_type: str, missile: bool = False) -> float:
    """Blows of a reference attacker (no trait) that kill this troop: shield, ward and animal not counted."""
    strike = E.Strike("missile" if missile else "swing", damage_type,
                      C.REF_ARROW_MAGNITUDE if missile else C.REF_MELEE_MAGNITUDE, 1.0)
    attacker = reference_victim({})
    per = E.flesh_damage(strike, strike.magnitude, attacker, f)
    return math.ceil(f.health / per - 1e-9) if per > 0 else INF


def charge_damage(f: E.Fighter, armour: dict, mode: E.Mode) -> float:
    """The horse's bump plus the best contact blow at the horse's speed, against a reference man; 0 on foot."""
    if f.mount is None or f.mounted_share <= 0:
        return 0.0
    vic = reference_victim(armour)
    ram = E.ram_factor(f.traits, f.mount, shield_up=False)
    bump = E.Strike("charge", "Blunt", bump_magnitude(f, mode), 0.0)
    total = E.flesh_damage(bump, bump.magnitude, f, vic, attacker_traits={}, scaled=False) * ram
    contact = 0.0
    for lo in f.loadouts:
        if lo.contact:
            contact += lo.share * max(E.flesh_damage(s, s.magnitude, f, vic, speed=f.mount.speed) for s in lo.contact)
    return total + contact
