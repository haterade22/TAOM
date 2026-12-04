#!/usr/bin/env python
"""
War ledger analyzer (READ-ONLY). Issue #765.

Reads the one-line-per-kingdom-per-day `[WarLedger]` records that TAOM's FileLogger writes into
    <game>/bin/Win64_Shipping_Client/Logs/taom_debug_*.log
and measures how close the AI war stays to a stalemate between the Free Peoples and the Dark Powers.
Two runs (for example a catch-up layer off versus on) can be compared side by side.

Record format (v=1). The logger adds a prefix; the tool finds the literal token "[WarLedger] " and
parses the space-separated key=value tokens after it:
    t=kingdom cid day phase k side ai war towns castles pts base loss cap str pris tier vr pe
    t=side    cid day side pts base alive
    t=share   cid day share                (free / (free + evil), "na" when both are 0)
    t=garrison cid day k forts men fit     (#1283: the men in a kingdom's garrisons; fit excludes the wounded)
    t=event   cid day ev=tier|destroyed|chronicle|pledge plus that event's own keys
    t=load    cid day                      (a save was loaded; day is the save's own day)
    t=siege   cid day ev=start|storm|battle|end plus that event's own keys (the fort's siege, #1688):
        ev=start  f kind by of camp def men cap food [dstr walls]
        ev=storm  f kind by of days camp dstr men food [walls rel]
        ev=battle f kind by of type win [walls]
        ev=end    f kind by of days out men food starved [walls]
    t=army    cid day ev=end k reason n coh infl f days   (an army broke up; #1688)
      f is the fort id; kind town|castle; by the besieging faction, of the holder; camp the besiegers' strength;
      def the garrison plus militia men, men the garrison men, cap its size limit, food the stock (a number, or na
      when the engine gave nothing); type assault|sally|relief; win att (the besiegers won) or def (the fort's
      side won); days the siege length (one decimal); out taken|lifted (taken only when the engine captured the
      fort by an assault or a sally, every other end is lifted); starved the days the fort had been starving;
      walls the mean of the wall sections, 0.00 to 1.00, dstr the defenders' strength in the unit of camp
      (the parties of the fort that the engine's storm rule counts), and rel the holder realm's defending relief
      beside the camp at a storm in the same unit. The keys in brackets are not in older logs, so they are
      optional: when present, walls is na or a number from 0 to 1 and dstr and rel are na or a number of 0 or
      more, and anything else is a malformed line. A storm is the start of an assault of a town or castle: days
      is the age of the siege. On a t=army line k is the kingdom, reason the engine's ArmyDispersionReason, n the
      parties in the army, coh its cohesion, infl the influence of its leader's clan (it can be negative), f the
      fort its leader besieges (na when none) and days the age of that siege.
    A key added at the end of a line, and a new line type, keep v=1: an older reader skips the new line as malformed.

Rules: an unknown v exits 2; a malformed line is skipped and counted (the first one is printed as a
WARNING); a save-reload re-emits days, so per campaign (cid) the LAST kingdom line per (day, k), side
line per (day, side), share line per day and garrison line per (day, k) win, and exact repeated events collapse to one.
Equal siege and army lines count as often as they occur (two equal battles on one day are two battles); only the lines of day S that a
load of a save of day S wrote again are dropped. Chronicle
resolutions (ev=chronicle, one per event outcome: Occurred, Held, Fell, Lapsed or Skipped) are listed by
day and counted per outcome, one per event id: the last line read, even an exact repeat of an earlier one. A
realm that pledged to a side (ev=pledge, War Pledge) is listed once, by the last line read for its kingdom; from
that day its kingdom lines carry the new side, so the share, the side totals and the net change include it. A
pledge is not listed while the last kingdom line of that realm, read after its pledge line and not of an earlier
day, carries another side: a load took the pledge back. A load rewinds that judgement with the other records,
so a later load of a save that holds the pledge lists it again. Until such a kingdom line is read (a log that
ends on the day of the load, a realm destroyed that day), a pledge that a load took back stays listed. Logs are
read oldest first (by the taom_debug_ name stamp, else file time), so the newer process wins whatever
the argument order. A load is a rewind: a t=load line at day S drops every stored record of that cid
(kingdom, side, share, garrison, siege and army lines, events, chronicle resolutions) with a day after S, which belongs to the
run the player abandoned. Day S is kept from both runs: on a load the engine waits only the elapsed part
of the day before the next daily tick (Campaign.CreateCampaignEvents, v1.5.5 Campaign.cs:1024-1030), so
a save made in the first half of elapsed day S can tick day S again, and the old run's day-S events
happened before the save or in the same day. Days are elapsed campaign days, counted from
CampaignStartTime (09:00 on vanilla's calendar clock), not calendar days from midnight. A log with no
load markers gets no rewind: logs from builds before the marker can keep an abandoned run's days.

Sieges are paired per fort in the order the lines were read: an end closes the open start of its fort. A start
that no end closes stays open (a second start for the same fort leaves the first open, and for the count of sieges
open on one day closes it at that second start); an end with no start in the log is counted apart and has no start
day. A siege that is still open counts as open until the last day the log has any record of. "Taken after the food ran out"
counts the forts that were taken with starved above 0: that length is the one the siege clock sets (tools/sim/siege_ai/siege_clock.py),
because a siege that was lifted early, or a fort stormed with food left, says nothing about the clock.
Each storm is joined to the next battle line with type=assault of its fort (a battle joins the latest storm before it, once):
win=att makes the storm won, win=def lost, and a storm with no such line is undecided. The ratio is camp / dstr, and a storm
without both numbers, or with a dstr of 0, has none. The day of a storm in the report is the age of the siege (its days key).
Relief at storms counts, over storms with numeric rel and camp above 0, how many had rel above 0 and buckets their
rel / camp into under 0.50, 0.50 to 1.00, 1.00 to 1.20 and 1.20 and more (lower edge inclusive; rel=0 is in no band).
Early storms by cause sorts each storm before day 10 into town, starving castle, empty castle, fed castle (listed up to 10)
or unknown, and camps that grew after the start counts storms whose camp exceeded 1.5 times the siege's start camp by kind.
Quick lifts counts sieges that ended with out=lifted and days below 0.5 with no battle line for that fort between start and
end, by kind and by (fort, besieger) pair (listed up to 5).

Capital target (b) has four verdicts, judged per kingdom. FAIL: any kingdom line with cap=0 before day
120; the report says "day N" for an observed 1 to 0 transition and "lost by day N" when the kingdom's first
capital state is already 0. NO DATA: no kingdom line carries a cap of 0 or 1 (also what a drifted key looks
like). UNKNOWN: some kingdom lacks a cap of 0 or 1 on a day it must cover, so a loss could have happened
unseen; the reason names the kingdom. PASS: every kingdom covers every day 1 to 119 and none was unheld.
One kingdom's rows never fill another's days. A cap=na day is a hole, a kingdom first seen after day 1 has
a hole before it (the log cannot say it did not exist), and a kingdom with an ev=destroyed line on day D
must cover days 1 to D-1 only; a destroyed kingdom with no rows at all counts as a hole unless D is 1.
--compare reads one file per side: concatenate a run's
logs (oldest first) to compare it.

Usage:
    python tools/analyze_war_ledger.py                       # newest taom_debug_*.log
    python tools/analyze_war_ledger.py a.log b.log --cid run1
    python tools/analyze_war_ledger.py a.log --csv series.csv
    python tools/analyze_war_ledger.py --compare off.log on.log
    python tools/analyze_war_ledger.py --compare off.log:run1 on.log:run2

Exit codes: 0 success; 1 no ledger lines, a cid not found, an unreadable log or an unwritable --csv
path; 2 unknown version or a usage error.
"""
import argparse
import csv
import glob
import math
import os
import re
import sys
from bisect import bisect_right
from collections import Counter
from datetime import datetime

from _gamedir import game_dir

TAG = '[WarLedger] '
SUPPORTED_VERSION = '1'

DEFAULT_GAME_DIR = game_dir(r'E:\Steam\steamapps\common\Mount & Blade II Bannerlord')
DEFAULT_LOG_GLOB = os.path.join(
    DEFAULT_GAME_DIR, 'bin', 'Win64_Shipping_Client', 'Logs', 'taom_debug_*.log')

KINGDOM_KEYS = ('phase', 'k', 'side', 'ai', 'war', 'towns', 'castles', 'pts', 'base', 'loss', 'cap',
                'str', 'pris', 'tier', 'vr', 'pe')
SIDE_KEYS = ('side', 'pts', 'base', 'alive')
GARRISON_KEYS = ('k', 'forts', 'men', 'fit')   # #1283: the men in a kingdom's garrisons
SIEGE_KEYS = {
    'start': ('f', 'kind', 'by', 'of', 'camp', 'def', 'men', 'cap', 'food'),
    'storm': ('f', 'kind', 'by', 'of', 'days', 'camp', 'dstr', 'men', 'food'),
    'battle': ('f', 'kind', 'by', 'of', 'type', 'win'),
    'end': ('f', 'kind', 'by', 'of', 'days', 'out', 'men', 'food', 'starved'),
}
SIEGE_BATTLE_TYPES = ('assault', 'sally', 'relief')
EARLY_STORM_DAY = 10  # the AI's storms before this day are what the storm caution and the earliest castle storm are against (docs/features/siege-clock.md)
GROWTH_LIMIT = 1.5  # camps growing past this multiple watch the second-army limit at a castle (docs/features/target-ladder.md)
EARLY_CAUSE_KEYS = ('town', 'starving', 'empty', 'fed', 'unknown')
EARLY_FED_LIMIT = 10
RELIEF_BANDS = (0.5, 1.0, 1.2)
SIEGE_WORDS = {'kind': ('town', 'castle', 'na'), 'type': SIEGE_BATTLE_TYPES, 'win': ('att', 'def'), 'out': ('taken', 'lifted')}
SIEGE_NUMBERS = {'camp': float, 'def': int, 'men': int, 'cap': int, 'food': float, 'days': float, 'starved': float,
                 'dstr': float}
ARMY_KEYS = ('k', 'reason', 'n', 'coh', 'infl', 'f', 'days')
ARMY_NUMBERS = {'n': int, 'coh': float, 'infl': float, 'days': float}
SHORT_SIEGE_DAYS = 4.0
QUICK_LIFT_DAYS = 0.5
QUICK_LIFT_LIMIT = 5
EVENT_KEYS = {
    'tier': ('k', 'from', 'to', 'loss'),
    'destroyed': ('k',),
    'chronicle': ('id', 'outcome'),
    'pledge': ('k', 'side', 'by'),
}
SIDES = ('free', 'evil', 'neutral')
# War Pledge (#1113): a Neutral realm joins the Free or the Evil side; from that day its kingdom
# lines carry the new side, so the side totals and the share move with it.
PLEDGE_SIDES = ('free', 'evil')
PLEDGE_NOTE = 'note: a realm that pledged counts for its new side from the day it joined'

BAND_LOW, BAND_HIGH = 0.4, 0.6
LEAD_HI, LEAD_LO = 0.52, 0.48
SHARE_TARGET_FRACTION = 0.8
CAPITAL_TARGET_DAY = 120
# A new campaign's first daily tick waits one day (Campaign.CreateCampaignEvents, Campaign.cs:1024-1030,
# v1.5.4; TAOM does not override CampaignTimeModel). [Likely]: confirm in the first observer log.
FIRST_TICK_DAY = 1
SAMPLE_COUNT = 3
STAMP_RE = re.compile(r'taom_debug_(\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2})')


class UnknownVersion(Exception):
    pass


def _event_key(fields):
    """Exact repeats of an event line collapse to one."""
    return tuple(sorted(fields.items()))


class Campaign:
    def __init__(self):
        self.kingdoms = {}   # (day, k) -> field dict
        self.sides = {}      # (day, side) -> field dict
        self.shares = {}     # day -> float or None (na)
        self.garrisons = {}  # (day, k) -> field dict
        self.events = []     # de-duplicated, in first-read order
        self.sieges = []     # (day, field dict) of every t=siege line in read order, without the lines a load wrote again
        self._siege_kept = Counter()  # lines of the save's own day kept at the last load: the loaded run writes them again
        self.armies = []     # (day, field dict) of every t=army line, kept like the siege lines
        self._army_kept = Counter()
        self._event_seen = set()  # event keys already in self.events
        self._chronicle_reads = []  # (day, id, outcome), repeats included, in read order
        self._pledge_reads = []     # (day, k, side, by), repeats included, in read order
        self._side_since_pledge = {}  # k -> (day, side) of the last kingdom line read after k's last pledge line

    @property
    def chronicle_last(self):
        """Event id -> (day, outcome) of the last chronicle line read, repeats included."""
        return {eid: (day, outcome) for day, eid, outcome in self._chronicle_reads}

    @property
    def pledge_last(self):
        """Kingdom -> (day, side, by) of the last pledge line read, repeats included."""
        return {k: (day, side, by) for day, k, side, by in self._pledge_reads}

    @property
    def pledges(self):
        """pledge_last without each realm whose last kingdom line read since its pledge carries another side.

        A pledge has no end, so a kingdom line written after it carries the pledged side. Another side means
        that a load took the pledge back: a load keeps its own day from both runs, so the pledge line is
        still stored. The pledge line is kept, and a later load of a save that holds the pledge lists it again.
        """
        return {k: rec for k, rec in self.pledge_last.items()
                if self._side_since_pledge.get(k, rec)[1] == rec[1]}

    def days(self):
        found = {d for d, _ in self.kingdoms} | {d for d, _ in self.sides} | set(self.shares)
        return sorted(found)

    def add_kingdom(self, day, fields):
        self.kingdoms[(day, fields['k'])] = fields
        # What `pledges` judges a pledge by. A line of a day before the pledge says nothing about it.
        last = self.pledge_last.get(fields['k'])
        if last is not None and day >= last[0]:
            self._side_since_pledge[fields['k']] = (day, fields['side'])

    def add_event(self, day, fields):
        if fields['ev'] == 'chronicle':
            self._chronicle_reads.append((day, fields['id'], fields['outcome']))
        if fields['ev'] == 'pledge':
            self._pledge_reads.append((day, fields['k'], fields['side'], fields['by']))
            self._side_since_pledge.pop(fields['k'], None)
        key = _event_key(fields)
        if key not in self._event_seen:
            self._event_seen.add(key)
            self.events.append((day, fields))

    def add_siege(self, day, fields):
        key = _event_key(fields)
        if self._siege_kept[key] > 0:
            self._siege_kept[key] -= 1
            return
        self.sieges.append((day, fields))

    def add_army(self, day, fields):
        key = _event_key(fields)
        if self._army_kept[key] > 0:
            self._army_kept[key] -= 1
            return
        self.armies.append((day, fields))

    def load(self, day):
        """A save of day `day` was loaded: every record after that day is the abandoned run's."""
        self.kingdoms = {key: rec for key, rec in self.kingdoms.items() if key[0] <= day}
        self.sides = {key: rec for key, rec in self.sides.items() if key[0] <= day}
        self.shares = {d: s for d, s in self.shares.items() if d <= day}
        self.garrisons = {key: rec for key, rec in self.garrisons.items() if key[0] <= day}
        self.events = [(d, f) for d, f in self.events if d <= day]
        self._event_seen = {_event_key(f) for _, f in self.events}
        self.sieges = [(d, f) for d, f in self.sieges if d <= day]
        self._siege_kept = Counter(_event_key(f) for d, f in self.sieges if d == day)
        self.armies = [(d, f) for d, f in self.armies if d <= day]
        self._army_kept = Counter(_event_key(f) for d, f in self.armies if d == day)
        self._chronicle_reads = [r for r in self._chronicle_reads if r[0] <= day]
        self._pledge_reads = [r for r in self._pledge_reads if r[0] <= day]
        self._side_since_pledge = {k: rec for k, rec in self._side_since_pledge.items() if rec[0] <= day}


class Parsed:
    def __init__(self):
        self.campaigns = {}
        self.malformed = 0
        self.malformed_samples = []   # the first few malformed lines, verbatim
        self.ledger_lines = 0

    def note_malformed(self, line):
        self.malformed += 1
        if len(self.malformed_samples) < SAMPLE_COUNT:
            self.malformed_samples.append(line.rstrip('\r\n'))

    def campaign(self, cid):
        return self.campaigns.setdefault(cid, Campaign())


def _num(text, kind):
    value = kind(text)
    if kind is float and not math.isfinite(value):
        raise ValueError(text)
    return value


def _opt_float(text):
    return None if text == 'na' else _num(text, float)


def _record_fields(line):
    """The key=value dict after the tag, or None when the line carries no ledger record."""
    idx = line.find(TAG)
    if idx < 0:
        return None
    fields = {}
    for token in line[idx + len(TAG):].split():
        key, sep, value = token.partition('=')
        if not sep or not key:
            raise ValueError(token)
        fields[key] = value
    return fields


def _check_siege(fields):
    keys = SIEGE_KEYS.get(fields.get('ev'))
    if keys is None or any(k not in fields for k in keys):
        raise ValueError('bad siege line')
    for key in keys:
        if key in SIEGE_WORDS and fields[key] not in SIEGE_WORDS[key]:
            raise ValueError('bad siege ' + key)
        if key in SIEGE_NUMBERS and fields[key] != 'na':
            _num(fields[key], SIEGE_NUMBERS[key])
    walls, dstr, rel = fields.get('walls', 'na'), fields.get('dstr', 'na'), fields.get('rel', 'na')
    if walls != 'na' and not 0.0 <= _num(walls, float) <= 1.0:
        raise ValueError('bad siege walls')
    if dstr != 'na' and _num(dstr, float) < 0.0:
        raise ValueError('bad siege dstr')
    if rel != 'na' and _num(rel, float) < 0.0:
        raise ValueError('bad siege rel')


def _check_army(fields):
    if fields.get('ev') != 'end' or any(k not in fields for k in ARMY_KEYS):
        raise ValueError('bad army line')
    for key, kind in ARMY_NUMBERS.items():
        if fields[key] != 'na':
            _num(fields[key], kind)


def _ingest(parsed, fields):
    for req in ('v', 't', 'cid', 'day'):
        if req not in fields:
            raise ValueError('missing ' + req)
    if fields['v'] != SUPPORTED_VERSION:
        raise UnknownVersion(fields['v'])
    kind, day = fields['t'], _num(fields['day'], int)
    if kind == 'kingdom':
        missing = [k for k in KINGDOM_KEYS if k not in fields]
        if missing:
            raise ValueError('missing ' + missing[0])
        _num(fields['pts'], int)
        _num(fields['tier'], int)
        parsed.campaign(fields['cid']).add_kingdom(day, fields)
    elif kind == 'side':
        missing = [k for k in SIDE_KEYS if k not in fields]
        if missing:
            raise ValueError('missing ' + missing[0])
        _num(fields['pts'], int)
        if fields['base'] != 'na':
            _num(fields['base'], int)
        parsed.campaign(fields['cid']).sides[(day, fields['side'])] = fields
    elif kind == 'share':
        if 'share' not in fields:
            raise ValueError('missing share')
        parsed.campaign(fields['cid']).shares[day] = _opt_float(fields['share'])
    elif kind == 'garrison':
        missing = [k for k in GARRISON_KEYS if k not in fields]
        if missing:
            raise ValueError('missing ' + missing[0])
        for key in ('forts', 'men', 'fit'):
            _num(fields[key], int)
        parsed.campaign(fields['cid']).garrisons[(day, fields['k'])] = fields
    elif kind == 'siege':
        _check_siege(fields)
        parsed.campaign(fields['cid']).add_siege(day, fields)
    elif kind == 'army':
        _check_army(fields)
        parsed.campaign(fields['cid']).add_army(day, fields)
    elif kind == 'load':
        parsed.campaign(fields['cid']).load(day)
    elif kind == 'event':
        keys = EVENT_KEYS.get(fields.get('ev'))
        if keys is None or any(k not in fields for k in keys):
            raise ValueError('bad event')
        if fields['ev'] == 'pledge' and fields['side'] not in PLEDGE_SIDES:
            raise ValueError('bad pledge side')
        parsed.campaign(fields['cid']).add_event(day, fields)
    else:
        raise ValueError('unknown t')


def parse_lines(lines):
    parsed = Parsed()
    for line in lines:
        try:
            fields = _record_fields(line)
        except ValueError:
            parsed.ledger_lines += 1
            parsed.note_malformed(line)
            continue
        if fields is None:
            continue
        parsed.ledger_lines += 1
        try:
            _ingest(parsed, fields)
        except UnknownVersion:
            raise
        except ValueError:
            parsed.note_malformed(line)
    return parsed


def _log_time(path):
    """Oldest-first sort key: the FileLogger name stamp (local time), else the file's modified time."""
    match = STAMP_RE.search(os.path.basename(path))
    if match:
        return datetime.strptime(match.group(1), '%Y-%m-%d_%H-%M-%S')
    return datetime.fromtimestamp(os.path.getmtime(path))


def order_logs(paths):
    """The paths oldest first with repeats dropped, so the newer process's lines win a re-emitted day."""
    unique = {os.path.normcase(os.path.abspath(p)): p for p in paths}
    return sorted(unique.values(), key=_log_time)


def read_files(paths):
    def gen():
        for path in order_logs(paths):
            with open(path, encoding='utf-8', errors='replace') as f:
                yield from f
    return parse_lines(gen())


def _by_kingdom(camp):
    out = {}
    for (day, k), rec in sorted(camp.kingdoms.items(), key=lambda kv: (kv[0][0], kv[0][1])):
        out.setdefault(k, []).append((day, rec))
    return out


def _capital_verdict(camp, loss):
    """(verdict, reason) for target (b), judged per kingdom so one kingdom's rows never fill another's."""
    unheld, covered, observed_any = {}, {}, False
    for (day, k), rec in camp.kingdoms.items():
        covered.setdefault(k, set())
        if rec['cap'] in ('0', '1'):
            observed_any = True
            covered[k].add(day)
        if rec['cap'] == '0' and day < CAPITAL_TARGET_DAY and (k not in unheld or day < unheld[k]):
            unheld[k] = day
    if unheld:
        # A transition seen at day N is exact; a first observation already unheld only proves "lost by day N".
        day, k = min((d, k) for k, d in unheld.items())
        return 'FAIL', f'day {day}' if loss.get(k) == day else f'lost by day {day}'
    if not observed_any:
        return 'NO DATA', 'no kingdom line carries cap=0 or 1'

    destroyed = {f['k']: d for d, f in camp.events if f['ev'] == 'destroyed'}
    for k in destroyed:
        covered.setdefault(k, set())
    for k in sorted(covered):
        last = CAPITAL_TARGET_DAY - 1
        if k in destroyed:
            last = min(last, destroyed[k] - 1)
        missing = [d for d in range(FIRST_TICK_DAY, last + 1) if d not in covered[k]]
        if missing:
            return 'UNKNOWN', (f'{k}: no capital data for {len(missing)} of days '
                               f'{FIRST_TICK_DAY}-{last}, first missing day {missing[0]}')
    return 'PASS', 'no capital lost' if not loss else f'day {min(loss.values())}'


def _median(values):
    ordered = sorted(values)
    n = len(ordered)
    return ordered[n // 2] if n % 2 else (ordered[n // 2 - 1] + ordered[n // 2]) / 2.0


def _pair_sieges(records):
    """Pair each end with the open start of its fort: (sieges, orphan end count). A siege is a dict with the
    start and end records (None when the log has none) and their days; for a siege that a second start of its fort
    cut off, end_day is the last day it counts as open."""
    open_by_fort, sieges, orphans = {}, [], 0
    for day, f in records:
        if f['ev'] == 'start':
            previous = open_by_fort.get(f['f'])
            if previous is not None:
                previous['end_day'] = day - 1
                sieges.append(previous)
            open_by_fort[f['f']] = {'start': f, 'start_day': day, 'end': None, 'end_day': None}
        elif f['ev'] == 'end':
            siege = open_by_fort.pop(f['f'], None)
            if siege is None:
                orphans += 1
                siege = {'start': None, 'start_day': None}
            siege['end'], siege['end_day'] = f, day
            sieges.append(siege)
    sieges.extend(open_by_fort.values())
    return sieges, orphans


def _most_open(sieges, last_day):
    """(count, first day) of the most sieges open on one day; None with no siege whose first day is known."""
    change = {}
    for siege in sieges:
        start, end = siege['start_day'], siege['end_day']
        if start is None:  # older than the log: the end line carries the length
            if siege['end']['days'] == 'na':
                continue
            start = max(0, end - int(float(siege['end']['days'])))
        if end is None:
            end = last_day
        if end < start:
            continue
        change[start] = change.get(start, 0) + 1
        change[end + 1] = change.get(end + 1, 0) - 1
    best, best_day, running = 0, None, 0
    for day in sorted(change):
        running += change[day]
        if running > best:
            best, best_day = running, day
    return (best, best_day) if best_day is not None else None


def _spread(ends):
    """(median, longest, count) of the siege lengths in days; None when no line carries one."""
    days = [float(f['days']) for f in ends if f['days'] != 'na']
    return (_median(days), max(days), len(days)) if days else None


def _starved_out(end):
    return end['out'] == 'taken' and end['starved'] != 'na' and float(end['starved']) > 0


def _join_storms(records):
    """(storm, battle) per storm in read order: the battle is the next assault battle line of its fort, or None.
    A battle joins the latest storm of its fort before it, once, and only inside one siege."""
    pending, joined = {}, []
    for _, f in records:
        if f['ev'] == 'storm':
            pair = [f, None]
            joined.append(pair)
            pending[f['f']] = pair
        elif f['ev'] in ('start', 'end'):
            pending.pop(f['f'], None)
        elif f['ev'] == 'battle' and f['type'] == 'assault' and f['f'] in pending:
            pending.pop(f['f'])[1] = f
    return joined


def _storm_group(storms):
    """(count, median siege day, median camp/dstr, ratios counted); None with no storm. A median is None with no value."""
    if not storms:
        return None
    days = [float(f['days']) for f in storms if f['days'] != 'na']
    ratios = [r for r in map(_ratio, storms) if r is not None]
    return (len(storms), _median(days) if days else None, _median(ratios) if ratios else None, len(ratios))


def _ratio(storm):
    """camp / dstr of a storm line, None when it has no defenders' strength above 0."""
    if storm['camp'] == 'na' or storm.get('dstr', 'na') == 'na' or float(storm['dstr']) <= 0:
        return None
    return float(storm['camp']) / float(storm['dstr'])


def _early(storms):
    """(storms before siege day EARLY_STORM_DAY, storms with a day, the lowest camp/dstr of the early ones); None with no day."""
    dated = [f for f in storms if f['days'] != 'na']
    early = [f for f in dated if float(f['days']) < EARLY_STORM_DAY]
    ratios = [r for r in map(_ratio, early) if r is not None]
    return (len(early), len(dated), min(ratios) if ratios else None) if dated else None


def _early_causes(records):
    """(counts by cause, fed storm list) for storms before EARLY_STORM_DAY; None with no dated storm.
    Each fed storm is (fort id, campaign day, siege days, camp/dstr or None, besieger by) in read order."""
    dated = [(day, f) for day, f in records if f['ev'] == 'storm' and f['days'] != 'na']
    if not dated:
        return None
    counts = {k: 0 for k in EARLY_CAUSE_KEYS}
    fed = []
    for day, f in dated:
        days = float(f['days'])
        if days >= EARLY_STORM_DAY:
            continue
        kind = f['kind']
        if kind == 'town':
            counts['town'] += 1
        elif kind != 'castle':
            counts['unknown'] += 1
        else:
            food = None if f['food'] == 'na' else float(f['food'])
            dstr = None if f['dstr'] == 'na' else float(f['dstr'])
            if food == 0.0:
                counts['starving'] += 1
            elif dstr == 0.0:
                counts['empty'] += 1
            elif food is not None and food > 0.0 and dstr is not None and dstr > 0.0:
                counts['fed'] += 1
                fed.append((f['f'], day, days, _ratio(f), f['by']))
            else:
                counts['unknown'] += 1
    return counts, fed


def _camp_growth(records):
    """Per kind (town, castle): (storms above GROWTH_LIMIT, storms with a growth, median growth), or None.
    Pairs each storm with the latest ev=start of the same fort before it with no ev=end between them. A won assault
    does not end the siege: the engine can storm again the same day against nobody inside (dstr=0)."""
    open_start = {}
    by_kind = {'town': [], 'castle': []}
    for _, f in records:
        ev = f['ev']
        if ev == 'start':
            open_start[f['f']] = f
        elif ev == 'end':
            open_start.pop(f['f'], None)
        elif ev == 'storm':
            start = open_start.get(f['f'])
            if start is None or f['kind'] not in by_kind or f['camp'] == 'na' or start['camp'] == 'na':
                continue
            start_camp = float(start['camp'])
            if start_camp > 0.0:
                by_kind[f['kind']].append(float(f['camp']) / start_camp)
    return {
        kind: (sum(1 for g in vals if g > GROWTH_LIMIT), len(vals), _median(vals)) if vals else None
        for kind, vals in by_kind.items()
    }


def _parse_days(field):
    text = field.get('days', 'na')
    if text == 'na':
        return None
    try:
        value = float(text)
    except (TypeError, ValueError):
        return None
    return value if math.isfinite(value) else None


def _quick_lifts(records):
    """Per kind (town, castle): (quick lifts, ended) or None when none ended, plus sorted (fort, by, count).
    A quick lift is an ev=end with out=lifted and numeric days < QUICK_LIFT_DAYS and no ev=battle for the same
    fort between its start and its end."""
    open_start, had_battle = {}, set()
    ended = {'town': 0, 'castle': 0}
    quick = {'town': 0, 'castle': 0}
    pairs = Counter()
    for _, f in records:
        ev, fort = f['ev'], f['f']
        if ev == 'start':
            open_start[fort] = f
            had_battle.discard(fort)
        elif ev == 'battle':
            had_battle.add(fort)
        elif ev == 'end':
            start = open_start.pop(fort, None)
            fought = fort in had_battle
            had_battle.discard(fort)
            kind = f['kind']
            if kind not in ended:
                continue
            ended[kind] += 1
            days = _parse_days(f)
            if fought or f['out'] != 'lifted' or days is None or days >= QUICK_LIFT_DAYS:
                continue
            quick[kind] += 1
            by = start['by'] if start is not None and start['by'] != 'na' else f['by']
            pairs[(fort, by)] += 1
    top = [(fort, by, n) for (fort, by), n in sorted(pairs.items(), key=lambda kv: (-kv[1], kv[0][0], kv[0][1]))]
    return {
        'town': (quick['town'], ended['town']) if ended['town'] else None,
        'castle': (quick['castle'], ended['castle']) if ended['castle'] else None,
        'most_repeated': top,
    }


def _relief(storms):
    """(storms with rel > 0, storms with numeric rel and camp > 0, (under 0.50, 0.50..1.00, 1.00..1.20, 1.20+));
    None when no storm has both numbers."""
    pairs = [(float(f['rel']), float(f['camp'])) for f in storms
             if f.get('rel', 'na') != 'na' and f['camp'] != 'na' and float(f['camp']) > 0]
    near = [bisect_right(RELIEF_BANDS, rel / camp) for rel, camp in pairs if rel > 0]
    return (len(near), len(pairs), tuple(near.count(i) for i in range(len(RELIEF_BANDS) + 1))) if pairs else None


def _storm_metrics(records):
    joined = _join_storms(records)
    groups = {}
    for kind in ('town', 'castle'):
        for outcome, win in (('won', 'att'), ('lost', 'def')):
            groups[(kind, outcome)] = _storm_group(
                [s for s, b in joined if s['kind'] == kind and b is not None and b['win'] == win])
    low = [f for f, _ in joined if f.get('walls', 'na') != 'na' and float(f['walls']) < 0.01]
    low_days = [float(f['days']) for f in low if f['days'] != 'na']
    storms = [s for s, _ in joined]
    return {
        'total': len(joined),
        'undecided': sum(1 for _, b in joined if b is None),
        'groups': groups,
        'early': _early(storms),
        'early_causes': _early_causes(records),
        'camp_growth': _camp_growth(records),
        'quick_lifts': _quick_lifts(records),
        'low_walls': (len(low), min(low_days) if low_days else None) if low else None,
        'relief': _relief(storms),
    }


def _army_metrics(armies):
    by_reason, besieging = Counter(), {}
    for _, f in armies:
        by_reason[f['reason']] += 1
        if f['f'] != 'na':
            besieging.setdefault(f['reason'], []).append(f['days'])
    rows = []
    for reason, values in besieging.items():
        ages = [float(v) for v in values if v != 'na']
        rows.append((reason, len(values), _median(ages) if ages else None))
    return {
        'ended': len(armies),
        'by_reason': sorted(by_reason.items(), key=lambda kv: (-kv[1], kv[0])),
        'besieging': sorted(rows, key=lambda r: (-r[1], r[0])),
    }


def siege_metrics(camp):
    records = camp.sieges
    sieges, orphans = _pair_sieges(records)
    last_day = max([d for d, _ in records] + camp.days(), default=0)
    ends = [f for _, f in records if f['ev'] == 'end']
    starts = [f for _, f in records if f['ev'] == 'start']

    battles = {t: {'att': 0, 'def': 0} for t in SIEGE_BATTLE_TYPES}
    for _, f in records:
        if f['ev'] == 'battle':
            battles[f['type']][f['win']] += 1

    length, starved_out, fill = {}, {}, {}
    for kind in ('town', 'castle'):
        mine = [f for f in ends if f['kind'] == kind]
        length[kind] = _spread(mine)
        starved_out[kind] = _spread([f for f in mine if _starved_out(f)])
        ratios = [int(f['men']) / int(f['cap']) for f in starts
                  if f['kind'] == kind and f['men'] != 'na' and f['cap'] != 'na' and int(f['cap']) > 0]
        fill[kind] = (_median(ratios), len(ratios)) if ratios else None
    measured = [float(f['days']) for f in ends if f['days'] != 'na']

    per_besieger = {}
    for siege in sieges:
        by = (siege['start'] or siege['end'])['by']
        per_besieger[by] = per_besieger.get(by, 0) + 1
    per_holder = {}
    for siege in sieges:
        row = per_holder.setdefault((siege['start'] or siege['end'])['of'], [0, 0])
        row[0] += 1
        row[1] += siege['end'] is not None and siege['end']['out'] == 'taken'

    return {
        'started': len(starts),
        'ended': len(ends),
        'taken': sum(1 for f in ends if f['out'] == 'taken'),
        'lifted': sum(1 for f in ends if f['out'] == 'lifted'),
        'open_at_end': sum(1 for s in sieges if s['start'] is not None and s['end'] is None),
        'orphan_ends': orphans,
        'length': length,
        'starved_out': starved_out,
        'within4': (sum(1 for d in measured if d <= SHORT_SIEGE_DAYS), len(measured)),
        'battles': battles,
        'fill': fill,
        'max_open': _most_open(sieges, last_day),
        'per_besieger': sorted(per_besieger.items(), key=lambda kv: (-kv[1], kv[0])),
        'per_holder': sorted(((k, n, taken) for k, (n, taken) in per_holder.items()), key=lambda r: (-r[1], r[0])),
        'storms': _storm_metrics(records),
        'armies': _army_metrics(camp.armies),
        'any': bool(records or camp.armies),
    }


def compute_metrics(camp):
    m = {}
    days = camp.days()
    m['first_day'] = days[0] if days else None
    m['last_day'] = days[-1] if days else None
    m['day_count'] = len(days)

    shares = [(d, s) for d, s in sorted(camp.shares.items()) if s is not None]
    m['share_days'] = len(shares)
    m['na_days'] = sum(1 for s in camp.shares.values() if s is None)
    if shares:
        devs = [(abs(s - 0.5), d) for d, s in shares]
        m['mean_dev'] = sum(x for x, _ in devs) / len(devs)
        m['max_dev'], m['max_dev_day'] = max(devs, key=lambda x: (x[0], -x[1]))
        m['in_band_fraction'] = sum(1 for _, s in shares if BAND_LOW <= s <= BAND_HIGH) / len(shares)
    else:
        m['mean_dev'] = m['max_dev'] = m['max_dev_day'] = m['in_band_fraction'] = None

    changes, last_sign = 0, 0
    for _, s in shares:
        sign = 1 if s > LEAD_HI else -1 if s < LEAD_LO else 0
        if sign:
            if last_sign and sign != last_sign:
                changes += 1
            last_sign = sign
    m['lead_changes'] = changes

    per_k = _by_kingdom(camp)
    loss, loss_side = {}, {}
    churn, tiers = {}, {}
    for k, series in per_k.items():
        prev_cap, prev_pts, prev_tier = None, None, None
        t = {'tier1_days': 0, 'tier2_days': 0, 'changes': 0}
        for day, rec in series:
            cap = rec['cap']
            if cap in ('0', '1'):
                if prev_cap == '1' and cap == '0':
                    if k not in loss:
                        loss[k] = day
                    # Every loss counts for the side the kingdom is on that day: a realm that pledged
                    # can lose its capital again on its new side.
                    side = rec['side']
                    if side not in loss_side or day < loss_side[side]:
                        loss_side[side] = day
                prev_cap = cap
            pts, tier = int(rec['pts']), int(rec['tier'])
            if prev_pts is not None:
                churn[day // 10] = churn.get(day // 10, 0) + abs(pts - prev_pts)
            prev_pts = pts
            t['tier1_days'] += tier == 1
            t['tier2_days'] += tier == 2
            if prev_tier is not None and tier != prev_tier:
                t['changes'] += 1
            prev_tier = tier
        tiers[k] = t
    m['capital_loss'] = loss
    m['capital_loss_side'] = loss_side
    m['earliest_capital_loss'] = min(loss.values()) if loss else None
    m['churn'] = dict(sorted(churn.items()))
    m['churn_total'] = sum(churn.values())
    m['tiers'] = tiers

    m['destroyed'] = sorted((d, f['k']) for d, f in camp.events if f['ev'] == 'destroyed')
    # One pledge per realm: a reload of the pledge day can replay it for the other side, and the line read
    # last is the pledge that stood (the rule the chronicle resolutions below use).
    m['pledges'] = sorted((d, k, side, by) for k, (d, side, by) in camp.pledges.items())
    # One resolution per event: a reload from before a resolution replays it, and the line read last is
    # the outcome that stood, even when it repeats an earlier line byte for byte.
    m['chronicle'] = sorted((d, eid, o) for eid, (d, o) in camp.chronicle_last.items())
    counts = {}
    for _, outcome in camp.chronicle_last.values():
        counts[outcome] = counts.get(outcome, 0) + 1
    m['chronicle_counts'] = counts

    net = {}
    for side in SIDES:
        rows = [(d, r) for (d, s), r in sorted(camp.sides.items()) if s == side]
        if rows:
            first, last = rows[0][1], rows[-1][1]
            start = int(first['pts']) if first['base'] == 'na' else int(first['base'])
            net[side] = int(last['pts']) - start
    m['net_change'] = net

    series = {}
    for (day, k), rec in sorted(camp.garrisons.items()):
        series.setdefault(k, []).append((day, int(rec['men']), int(rec['fit']), int(rec['forts'])))
    # Per kingdom: the first row, the row with the fewest men (earliest on a tie) and the last row.
    m['garrisons'] = {k: (rows[0], min(rows, key=lambda r: (r[1], r[0])), rows[-1])
                      for k, rows in series.items()}

    m['sieges'] = siege_metrics(camp)

    m['target_share_pass'] = (m['in_band_fraction'] is not None
                              and m['in_band_fraction'] >= SHARE_TARGET_FRACTION)
    verdict, why = _capital_verdict(camp, loss)
    m['target_capital'], m['target_capital_reason'] = verdict, why
    return m


def _fmt(value, digits=3):
    if value is None:
        return 'n/a'
    if isinstance(value, float):
        return f'{value:.{digits}f}'
    return str(value)


def _siege_lines(sg):
    if not sg['any']:
        return ['  none']
    out = [f"  started {sg['started']}, ended {sg['ended']} (taken {sg['taken']}, lifted {sg['lifted']}); "
           f"still open at the end of the log {sg['open_at_end']}; ends with no start {sg['orphan_ends']}"]
    for label, rows in (('length in days', sg['length']), ('taken after the food ran out', sg['starved_out'])):
        for kind, row in rows.items():
            out.append(f'  {label}, {kind}s: '
                       + ('n/a' if row is None else f'median {row[0]:.1f}, longest {row[1]:.1f} (n={row[2]})'))
    short, measured = sg['within4']
    out.append('  ended within 4 days: '
               + ('n/a' if not measured else f'{short / measured:.3f} ({short} of {measured})'))
    out.append("  battles (att = the besiegers won, def = the fort's side won): "
               + '; '.join(f"{t} att {w['att']} def {w['def']}" for t, w in sg['battles'].items()))
    for kind, row in sg['fill'].items():
        out.append(f'  garrison fill at the start (men / cap), {kind}s: '
                   + ('n/a' if row is None else f'median {row[0]:.3f} (n={row[1]})'))
    out.append('  most sieges open on one day: '
               + ('n/a' if sg['max_open'] is None else f"{sg['max_open'][0]} (day {sg['max_open'][1]})"))
    out.append('  sieges per besieger: '
               + (', '.join(f'{k} {n}' for k, n in sg['per_besieger']) or 'n/a'))
    out.append('  sieges per holder (forts taken): '
               + (', '.join(f'{k} {n} ({taken})' for k, n, taken in sg['per_holder']) or 'n/a'))
    out.extend(_storm_lines(sg['storms']))
    out.extend(_army_lines(sg['armies']))
    return out


def _storm_lines(st):
    if not st['total']:
        out = ['  storms: n/a']
    else:
        won = sum(g[0] for (_, outcome), g in st['groups'].items() if g and outcome == 'won')
        lost = sum(g[0] for (_, outcome), g in st['groups'].items() if g and outcome == 'lost')
        out = [f"  storms: {st['total']} (won {won}, lost {lost}, undecided {st['undecided']})"]
    for (kind, outcome), g in st['groups'].items():
        out.append(f'  storms, {kind}s, {outcome}: ' + ('n/a' if g is None else
                   f'count {g[0]}, median siege day {_one(g[1])}, median camp/dstr '
                   + ('n/a' if g[2] is None else f'{g[2]:.2f}') + f' (n={g[3]})'))
    early = st['early']
    out.append(f'  storms before siege day {EARLY_STORM_DAY}: '
               + ('n/a' if early is None else f"{early[0]} of {early[1]}, lowest camp/dstr "
                  + ('n/a' if early[2] is None else f'{early[2]:.2f}')))
    causes = st['early_causes']
    if causes is None:
        out.append('  early storms by cause: n/a')
    else:
        counts, fed = causes
        out.append(f"  early storms by cause: town {counts['town']}, starving castle {counts['starving']}, "
                   f"empty castle {counts['empty']}, fed castle {counts['fed']}, unknown {counts['unknown']}")
        for fort, day, days, ratio, by in fed[:EARLY_FED_LIMIT]:
            ratio_text = 'n/a' if ratio is None else f'{ratio:.2f}'
            out.append(f'    fed castle {fort} day {day} siege day {_one(days)} camp/dstr {ratio_text} by {by}')
        if len(fed) > EARLY_FED_LIMIT:
            out.append(f'  ... and {len(fed) - EARLY_FED_LIMIT} more')
    growth = st['camp_growth']
    if growth['castle'] is None and growth['town'] is None:
        out.append('  camps that grew after the start: n/a')
    else:
        c, t = growth['castle'], growth['town']
        c_text = 'n/a' if c is None else f'{c[0]} of {c[1]} above {GROWTH_LIMIT:.1f} times (median growth {c[2]:.2f})'
        t_text = 'n/a' if t is None else f'{t[0]} of {t[1]} (median {t[2]:.2f})'
        out.append(f'  camps that grew after the start: castles {c_text}, towns {t_text}')
    ql = st['quick_lifts']
    if ql['town'] is None and ql['castle'] is None:
        out.append(f'  quick lifts (lifted under {QUICK_LIFT_DAYS:.1f} days, no battle): n/a')
    else:
        t_q, t_e = ql['town'] or (0, 0)
        c_q, c_e = ql['castle'] or (0, 0)
        top = ql['most_repeated'][:QUICK_LIFT_LIMIT]
        tail = '' if not top else '; most repeated: ' + ', '.join(f'{fort} by {by} {n}' for fort, by, n in top)
        out.append(f'  quick lifts (lifted under {QUICK_LIFT_DAYS:.1f} days, no battle): '
                   f'towns {t_q} of {t_e}, castles {c_q} of {c_e}{tail}')
    low = st['low_walls']
    out.append('  storms with walls under 0.01: '
               + ('n/a' if low is None else f'count {low[0]}, earliest siege day {_one(low[1])}'))
    rel = st['relief']
    out.append('  storms with relief nearby: '
               + ('n/a' if rel is None else
                  f'{rel[0]} of {rel[1]} '
                  f'(rel/camp <0.50 {rel[2][0]}, 0.50-1.00 {rel[2][1]}, 1.00-1.20 {rel[2][2]}, >=1.20 {rel[2][3]})'))
    return out


def _army_lines(ar):
    if not ar['ended']:
        return ['  armies ended: n/a', '  armies that were besieging a fort, by reason: n/a']
    out = [f"  armies ended: {ar['ended']} (" + ', '.join(f'{r} {n}' for r, n in ar['by_reason']) + ')']
    out.append('  armies that were besieging a fort, by reason: ' + (', '.join(
        f'{r} {n} (median siege age {_one(age)} days)' for r, n, age in ar['besieging']) or 'n/a'))
    return out


def _one(value):
    return 'n/a' if value is None else f'{value:.1f}'



def format_report(cid, m):
    out = [f'=== cid {cid} ===']
    out.append(f"days covered: {_fmt(m['first_day'])} to {_fmt(m['last_day'])} ({m['day_count']} days)")
    out.append('')
    out.append('Free share (|share - 0.5|)')
    out.append(f"  days with a share: {m['share_days']}  (na days ignored: {m['na_days']})")
    out.append(f"  mean deviation: {_fmt(m['mean_dev'])}")
    out.append(f"  max deviation: {_fmt(m['max_dev'])} on day {_fmt(m['max_dev_day'])}")
    out.append(f"  fraction of days in 0.4..0.6: {_fmt(m['in_band_fraction'])}")
    out.append(f"  lead changes (dead band 0.48..0.52): {m['lead_changes']}")
    out.append('')
    out.append('First capital loss')
    if m['capital_loss']:
        for k, d in sorted(m['capital_loss'].items(), key=lambda kv: (kv[1], kv[0])):
            out.append(f'  {k}: day {d}')
        for side, d in sorted(m['capital_loss_side'].items()):
            out.append(f'  earliest {side}: day {d}')
    else:
        out.append('  none')
    out.append('')
    out.append('Kingdoms destroyed')
    if m['destroyed']:
        out.extend(f'  day {d}: {k}' for d, k in m['destroyed'])
    else:
        out.append('  none')
    out.append('')
    out.append('Realms pledged')
    if m['pledges']:
        out.extend(f'  day {d}: {k} to {side} ({by})' for d, k, side, by in m['pledges'])
    else:
        out.append('  none')
    out.append('')
    out.append('Fief churn per 10-day bucket (sum of |pts change|; a capture counts for both kingdoms)')
    if m['churn']:
        out.extend(f'  days {b * 10}-{b * 10 + 9}: {v}' for b, v in m['churn'].items())
    else:
        out.append('  none')
    out.append('')
    out.append('Rally tiers (days at tier 1, days at tier 2, tier changes)')
    if m['tiers']:
        for k, t in sorted(m['tiers'].items()):
            out.append(f"  {k}: {t['tier1_days']}, {t['tier2_days']}, {t['changes']}")
    else:
        out.append('  none')
    out.append('')
    out.append('Net change per side (last pts minus first base)')
    if m['net_change']:
        out.extend(f'  {s}: {v:+d}' for s, v in m['net_change'].items())
    else:
        out.append('  none')
    if m['pledges']:
        out.append(f'  {PLEDGE_NOTE}')
    out.append('')
    out.append('Chronicle outcomes')
    if m['chronicle']:
        out.append('  day  id  outcome')
        out.extend(f'  {d}  {i}  {o}' for d, i, o in m['chronicle'])
        out.append('  resolutions by outcome: '
                   + ', '.join(f'{o} {n}' for o, n in sorted(m['chronicle_counts'].items())))
    else:
        out.append('  none')
    out.append('')
    out.append('Garrisons (day: men/fit in forts; first, fewest men, last)')
    if m['garrisons']:
        for k, rows in sorted(m['garrisons'].items()):
            out.append(f'  {k}: ' + ', '.join(f'day {d}: {men}/{fit} in {forts}' for d, men, fit, forts in rows))
    else:
        out.append('  none')
    out.append('')
    out.append('Sieges')
    out.extend(_siege_lines(m['sieges']))
    out.append('')
    out.append('Target check')
    frac = m['in_band_fraction']
    out.append(f"  (a) share within 0.4..0.6 on >= 80% of non-na days: "
               f"{'PASS' if m['target_share_pass'] else 'FAIL'} ({_fmt(frac)} of {m['share_days']} days)")
    out.append(f"  (b) earliest capital loss on day >= {CAPITAL_TARGET_DAY}: "
               f"{m['target_capital']} ({m['target_capital_reason']})")
    return '\n'.join(out)


def flat_metrics(m):
    """The numeric metrics, in display order, for --compare."""
    rows = [
        ('day_count', m['day_count']),
        ('share_days', m['share_days']),
        ('na_days', m['na_days']),
        ('mean_dev', m['mean_dev']),
        ('max_dev', m['max_dev']),
        ('in_band_fraction', m['in_band_fraction']),
        ('lead_changes', m['lead_changes']),
        ('earliest_capital_loss', m['earliest_capital_loss']),
        ('kingdoms_destroyed', len(m['destroyed'])),
        ('realms_pledged', len(m['pledges'])),
        ('churn_total', m['churn_total']),
        ('tier1_days', sum(t['tier1_days'] for t in m['tiers'].values())),
        ('tier2_days', sum(t['tier2_days'] for t in m['tiers'].values())),
        ('tier_changes', sum(t['changes'] for t in m['tiers'].values())),
    ]
    rows += [(f'net_{s}', m['net_change'].get(s)) for s in SIDES]
    sg = m['sieges']
    rows += [('sieges_started', sg['started']), ('sieges_taken', sg['taken']), ('sieges_lifted', sg['lifted']),
             ('sieges_open_most', sg['max_open'] and sg['max_open'][0])]
    rows += [(f'starved_out_{kind}_days', row and row[0]) for kind, row in sg['starved_out'].items()]
    st = sg['storms']
    early_counts = st['early_causes'] and st['early_causes'][0]
    castle_growth = st['camp_growth']['castle']
    ql = st['quick_lifts']
    rows += [
        ('early_fed_castle', early_counts and early_counts['fed']),
        ('early_unknown', early_counts and early_counts['unknown']),
        ('castle_growth_over_limit', castle_growth and castle_growth[0]),
        ('quick_lift_town', ql['town'] and ql['town'][0]),
        ('quick_lift_castle', ql['castle'] and ql['castle'][0]),
    ]
    lasts = [last for _, _, last in m['garrisons'].values()]
    final_day = max((row[0] for row in lasts), default=None)
    rows.append(('garrison_men_last', sum(row[1] for row in lasts if row[0] == final_day) if lasts else None))
    return rows


def format_compare(label_a, label_b, ma, mb):
    out = [f'A: {label_a}', f'B: {label_b}', '']
    out.append(f"{'metric':<24}{'A':>12}{'B':>12}{'B-A':>12}")
    for (name, a), (_, b) in zip(flat_metrics(ma), flat_metrics(mb)):
        if a is None or b is None:
            diff = 'n/a'
        elif isinstance(a, float) or isinstance(b, float):
            diff = f'{b - a:+.4f}'
        else:
            diff = f'{b - a:+d}'
        fa = f'{a:.4f}' if isinstance(a, float) else _fmt(a)
        fb = f'{b:.4f}' if isinstance(b, float) else _fmt(b)
        out.append(f'{name:<24}{fa:>12}{fb:>12}{diff:>12}')
    if ma['pledges'] or mb['pledges']:
        out.append(f'{PLEDGE_NOTE} (net_* rows and the share include it)')
    out.append('')
    for label, m in (('A', ma), ('B', mb)):
        out.append(f"target {label}: share {'PASS' if m['target_share_pass'] else 'FAIL'}, "
                   f"capital {m['target_capital']} ({m['target_capital_reason']})")
    return '\n'.join(out)


def write_csv(path, campaigns):
    with open(path, 'w', newline='', encoding='utf-8') as f:
        w = csv.writer(f, lineterminator='\n')
        w.writerow(['cid', 'day', 'share', 'free_pts', 'evil_pts', 'neutral_pts'])
        for cid, camp in campaigns:
            for day in camp.days():
                if day in camp.shares:
                    s = camp.shares[day]
                    share = 'na' if s is None else repr(s)
                else:
                    share = ''
                pts = [camp.sides[(day, s)]['pts'] if (day, s) in camp.sides else '' for s in SIDES]
                w.writerow([cid, day, share, *pts])


def split_path_cid(arg):
    """'path' or 'path:cid'; a Windows drive colon or a colon followed by a path is not a cid."""
    head, sep, tail = arg.rpartition(':')
    if sep and len(head) > 1 and tail and '\\' not in tail and '/' not in tail:
        return head, tail
    return arg, None


def _pick_cid(parsed, cid, label):
    """(cid, note) for one compare side."""
    if cid is not None:
        if cid not in parsed.campaigns:
            raise KeyError(f'{label}: cid {cid} not found')
        return cid, ''
    best = max(parsed.campaigns, key=lambda c: (len(parsed.campaigns[c].days()), c))
    note = ''
    if len(parsed.campaigns) > 1:
        note = f'{label}: several cids, using cid {best} (most days)'
    return best, note


def _no_campaign_message(parsed, where):
    if parsed.ledger_lines:
        return f'{parsed.ledger_lines} [WarLedger] lines, all malformed, in {where}'
    return f'No [WarLedger] lines found in {where}'


def _malformed_warning(parsed, label=''):
    if not parsed.malformed:
        return None
    who = f'{label}: ' if label else ''
    return (f'WARNING: {who}{parsed.malformed} of {parsed.ledger_lines} [WarLedger] lines malformed '
            f'and skipped; first: {parsed.malformed_samples[0]}')


def _compare(arg_a, arg_b):
    sides = []
    notes = []
    for label, arg in (('A', arg_a), ('B', arg_b)):
        path, cid = split_path_cid(arg)
        parsed = read_files([path])
        if not parsed.campaigns:
            raise LookupError(_no_campaign_message(parsed, path))
        warning = _malformed_warning(parsed, label)
        if warning:
            notes.append(warning)
        cid, note = _pick_cid(parsed, cid, label)
        if note:
            notes.append(note)
        m = compute_metrics(parsed.campaigns[cid])
        sides.append((f"{path} (cid {cid}), days {_fmt(m['first_day'])} to {_fmt(m['last_day'])}", m))
    for note in notes:
        print(note)
    print(format_compare(sides[0][0], sides[1][0], sides[0][1], sides[1][1]))


def _default_log():
    found = glob.glob(DEFAULT_LOG_GLOB)
    return max(found, key=os.path.getmtime) if found else None


def main(argv=None):
    ap = argparse.ArgumentParser(
        description='Measure how close the AI war stays to a stalemate from [WarLedger] log lines.')
    ap.add_argument('logs', nargs='*', help='log files; default: the newest taom_debug_*.log')
    ap.add_argument('--cid', help='report only this campaign id')
    ap.add_argument('--csv', metavar='PATH', help='write the per-day series (cid,day,share,pts per side)')
    ap.add_argument('--compare', nargs=2, metavar=('A', 'B'),
                    help='compare two logs (path or path:cid); prints B minus A')
    args = ap.parse_args(argv)
    if args.compare and (args.logs or args.csv is not None or args.cid is not None):
        ap.error('--compare takes path[:cid] pairs; --csv, --cid and log paths do not apply')

    try:
        if args.compare:
            _compare(*args.compare)
            return 0
        paths = args.logs
        if not paths:
            newest = _default_log()
            if newest is None:
                print(f'No [WarLedger] lines found: no log files match {DEFAULT_LOG_GLOB}')
                return 1
            paths = [newest]
            print(f'reading {newest}')
        parsed = read_files(paths)
    except UnknownVersion as e:
        print(f'error: unknown [WarLedger] version v={e}; this tool reads v={SUPPORTED_VERSION}',
              file=sys.stderr)
        return 2
    except (OSError, LookupError, KeyError) as e:
        print(f'error: {e}', file=sys.stderr)
        return 1

    if not parsed.campaigns:
        print(_no_campaign_message(parsed, ', '.join(paths)))
        return 1
    if args.cid is not None and args.cid not in parsed.campaigns:
        print(f'error: cid {args.cid} not found; present: ' + ', '.join(sorted(parsed.campaigns)),
              file=sys.stderr)
        return 1
    chosen = [(c, parsed.campaigns[c]) for c in sorted(parsed.campaigns)
              if args.cid is None or c == args.cid]
    warning = _malformed_warning(parsed)
    if warning:
        print(warning)
        print()
    for cid, camp in chosen:
        print(format_report(cid, compute_metrics(camp)))
        print()
    print(f'ledger lines read: {parsed.ledger_lines}; malformed lines skipped: {parsed.malformed}')
    if args.csv:
        try:
            write_csv(args.csv, chosen)
        except OSError as e:
            print(f'error: cannot write {args.csv}: {e}', file=sys.stderr)
            return 1
        print(f'wrote {args.csv}')
    return 0


if __name__ == '__main__':
    sys.exit(main())
