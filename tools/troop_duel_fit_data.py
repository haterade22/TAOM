"""The battle records of the duel fit (#1678): results files, the role folder each was fought under, and what a record measures.

A results file is the JSONL of tools/run_troop_duels.py. It never says which role data the game held (a record's meta is the
checkout's), so every results file comes with its role folder: `[NAME:]RESULTS.jsonl=ROLEDIR`, or a block folder of the night
script (`<block>/results.jsonl` beside `<block>/moduledata`, with its load check, its SUSPECT mark and its hashes).

Record rules: only status ok counts; the last ok record of a key is used; a file with no record or no ok record is an input
error (an empty input must not read as a result). Battles are turned so that a <= b by id, so one unordered pair is one key.
Pure standard library; reads only. Doc: docs/features/troop-duel-calculator.md, "Fitting the constants to battles".
"""
from __future__ import annotations

import hashlib
import json
import math
import re
import statistics
import time
from dataclasses import dataclass, field
from pathlib import Path

ROLES_DIR = "troop_roles"
ROLE_FILES = ("troop_roles.json", "troop_roles_generated.json")
META_KEYS = ("weight", "function", "function_tier", "weight_tier", "tier", "assassin", "assassin_tier", "traits")
RECENT_SECONDS = 30 * 60   # a results file written to within this long may belong to a block that still runs
OK_FACTS = ("a_kills", "b_kills")
OK_FIELDS = ("key", "a", "b", "count_a", "count_b")
_NAMED = re.compile(r"^([A-Za-z0-9_.-]{2,}):(.+)$")   # two characters or more: a drive letter is never a set name


class InputError(Exception):
    """An input the fit must not read as data: exit 2, nothing written."""


@dataclass(frozen=True)
class ResultSet:
    name: str
    results: Path
    roledir: Path   # what troop_duel_roles.load_roles takes: it holds troop_roles/troop_roles.json and the generated file


@dataclass(frozen=True)
class Battle:
    set: str
    key: str
    a: str
    b: str
    count_a: int
    count_b: int
    repeat: int
    a_side: str
    facts: dict
    meta: dict
    build: str

    @property
    def pair(self) -> tuple:
        return (self.a, self.b)

    @property
    def unit(self) -> tuple:
        return (self.set, self.a, self.count_a, self.b, self.count_b)

    @property
    def limit(self) -> bool:
        return self.facts.get("ended") == "limit"

    @property
    def margin(self) -> float:
        """Kill share margin: A's kills over B's count minus B's kills over A's count."""
        return self.facts["a_kills"] / self.count_b - self.facts["b_kills"] / self.count_a


@dataclass(frozen=True)
class Side:
    """One side of one battle as the attacker, with the other side as its victim."""
    battle: Battle
    p: str

    @property
    def o(self) -> str:
        return "b" if self.p == "a" else "a"

    @property
    def att(self) -> str:
        return getattr(self.battle, self.p)

    @property
    def vic(self) -> str:
        return getattr(self.battle, self.o)

    @property
    def key(self) -> tuple:
        return (self.battle.set, self.att, self.vic)

    def get(self, name: str) -> float:
        return float(self.battle.facts.get(f"{self.p}_{name}", 0) or 0)

    def other(self, name: str) -> float:
        return float(self.battle.facts.get(f"{self.o}_{name}", 0) or 0)

    @property
    def blows(self) -> float:
        return self.get("hits") + self.get("blocked")

    @property
    def victim_health(self) -> float:
        start = self.other("start")
        return self.other("hp_start") / start if start > 0 else 0.0

    @property
    def man_seconds(self) -> float:
        return self.get("start") * float(self.battle.facts.get("mission_s", 0) or 0)


@dataclass
class SetSummary:
    name: str
    results: str
    roledir: str
    records: int = 0
    ok_used: int = 0
    duplicates: int = 0
    excluded: int = 0
    skipped: dict = field(default_factory=dict)
    builds: list = field(default_factory=list)
    pace: list = field(default_factory=list)
    hashes: dict = field(default_factory=dict)
    meta_sides: int = 0
    meta_equal: int = 0
    meta_differences: list = field(default_factory=list)
    may_be_running: bool = False


def sha256_of(path) -> str:
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def parse_battles(text: str) -> ResultSet:
    """`[NAME:]RESULTS.jsonl=ROLEDIR`. There is no default role data: a results file without its folder is refused."""
    left, sep, right = text.partition("=")
    if not sep or not left.strip() or not right.strip():
        raise InputError(f"--battles {text!r} names no role folder: write RESULTS.jsonl=ROLEDIR (the role data the battles were "
                         f"fought under; a record's meta is not that data)")
    named = _NAMED.match(left)
    name, results = (named.group(1), Path(named.group(2))) if named else ("", Path(left))
    return ResultSet(name or results.resolve().parent.name, results, Path(right))


def check_role_folder(rs: ResultSet) -> None:
    for name in ROLE_FILES:
        path = rs.roledir / ROLES_DIR / name
        if not path.is_file():
            raise InputError(f"set {rs.name}: the role folder {rs.roledir} has no {ROLES_DIR}/{name}")
        try:
            json.loads(path.read_text(encoding="utf-8-sig"))
        except ValueError as error:
            raise InputError(f"set {rs.name}: {path} is not JSON: {error}") from error


def load_check_is_clean(text: str) -> bool:
    """The night script writes `<date> <time> <word> ...` lines: clean, dirty or nolog. Clean when a line says clean and none
    says dirty."""
    words = [parts[2] for parts in (line.split() for line in text.splitlines()) if len(parts) >= 3]
    return "clean" in words and "dirty" not in words


def block_sets(root) -> tuple:
    """([ResultSet] of every <root>/<block>/results.jsonl, [block names with no results file yet]). A block whose data cannot
    be trusted is an InputError that names it."""
    root = Path(root)
    if not root.is_dir():
        raise InputError(f"--blocks-root {root} is not a folder")
    sets, waiting = [], []
    folders = sorted(p for p in root.iterdir() if p.is_dir())
    if not folders:
        raise InputError(f"--blocks-root {root} holds no block folder: a block is <block>/results.jsonl beside <block>/moduledata")
    for block in folders:
        if not (block / "results.jsonl").is_file():
            waiting.append(block.name)
            continue
        roles = block / "moduledata" / ROLES_DIR
        if (block / "SUSPECT.txt").exists():
            raise InputError(f"block {block.name} is refused: it holds a SUSPECT.txt (the role file changed during the block)")
        if not roles.is_dir():
            raise InputError(f"block {block.name} is refused: it has no moduledata/{ROLES_DIR} folder")
        check = block / "load_check.txt"
        if not check.is_file() or not load_check_is_clean(check.read_text(encoding="utf-8", errors="replace")):
            raise InputError(f"block {block.name} is refused: load_check.txt does not say the role data loaded clean")
        sums = block / "data.sha256"
        if not sums.is_file():
            raise InputError(f"block {block.name} is refused: it has no data.sha256")
        want = {}
        for line in sums.read_text(encoding="utf-8-sig").splitlines():
            parts = line.split()
            if len(parts) == 2:
                want[parts[1].lstrip("*")] = parts[0].lower()
        for name in ROLE_FILES:
            if not (roles / name).is_file() or want.get(name) != sha256_of(roles / name):
                raise InputError(f"block {block.name} is refused: {name} does not match data.sha256")
        sets.append(ResultSet(block.name, block / "results.jsonl", block / "moduledata"))
    return sets, waiting


def _turned(rec: dict) -> dict:
    """The record with A and B swapped, so that a <= b: every a_ and b_ fact, the winner, the side and the meta."""
    facts = {}
    for key, value in rec["facts"].items():
        if key.startswith("a_"):
            facts["b_" + key[2:]] = value
        elif key.startswith("b_"):
            facts["a_" + key[2:]] = value
        elif key in ("a", "b"):
            facts["b" if key == "a" else "a"] = value
        else:
            facts[key] = value
    facts["winner"] = {"a": "b", "b": "a"}.get(rec["facts"].get("winner"), rec["facts"].get("winner"))
    side = {"player": "enemy", "enemy": "player"}.get(rec.get("a_side"), rec.get("a_side"))
    facts["a_side"] = side
    meta = rec.get("meta") or {}
    return dict(rec, a=rec["b"], b=rec["a"], count_a=rec["count_b"], count_b=rec["count_a"], a_side=side, facts=facts,
                meta={"a": meta.get("b"), "b": meta.get("a")})


def _whole(value) -> bool:
    return isinstance(value, int) and not isinstance(value, bool)


def _number(value) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def ok_record_lacks(rec: dict) -> list:
    """The names a margin needs that an ok record does not carry in a usable form: its key and troop ids (text), its counts
    (whole numbers over zero), its repeat when it has one (a whole number) and both kill counts (finite numbers)."""
    lacks = [name for name in ("key", "a", "b") if not isinstance(rec.get(name), str) or not rec[name]]
    lacks += [name for name in ("count_a", "count_b") if not _whole(rec.get(name)) or rec[name] <= 0]
    if "repeat" in rec and not _whole(rec["repeat"]):
        lacks.append("repeat")
    facts = rec.get("facts")
    if not isinstance(facts, dict):
        return lacks + ["facts"]
    return lacks + [name for name in OK_FACTS if not _number(facts.get(name))]


def pace_of(rec: dict) -> str:
    """How a record was fought: its step_ms (0: real time) and its drawn flag, which the duel runner writes. An older record names neither."""
    step, drawn = rec.get("step_ms"), rec.get("drawn")
    step_text = "step not recorded" if not _number(step) else f"{step:g} ms" if step > 0 else "real time"
    draw_text = "drawing not recorded" if not isinstance(drawn, bool) else "drawn" if drawn else "not drawn"
    return f"{step_text}, {draw_text}"


def read_set(rs: ResultSet, exclude=()) -> tuple:
    """([Battle], SetSummary) of one results file. Raises InputError for a missing file, a line that is not JSON, a file with
    no record and a file with no ok record."""
    if not rs.results.is_file():
        raise InputError(f"set {rs.name}: the results file {rs.results} does not exist")
    check_role_folder(rs)
    summary = SetSummary(rs.name, str(rs.results), str(rs.roledir),
                         hashes={"results": sha256_of(rs.results),
                                 **{name: sha256_of(rs.roledir / ROLES_DIR / name) for name in ROLE_FILES}})
    last = {}
    for number, line in enumerate(rs.results.read_text(encoding="utf-8-sig").splitlines(), 1):
        if not line.strip():
            continue
        try:
            rec = json.loads(line)
        except ValueError as error:
            raise InputError(f"set {rs.name}: line {number} of {rs.results} is not JSON ({error})") from None
        if not isinstance(rec, dict):
            raise InputError(f"set {rs.name}: line {number} of {rs.results} is not a JSON object (a record is one)")
        summary.records += 1
        status = rec.get("status")
        if status != "ok":
            summary.skipped[str(status)] = summary.skipped.get(str(status), 0) + 1
            continue
        lacks = ok_record_lacks(rec)
        if lacks:
            raise InputError(f"set {rs.name}: line {number} of {rs.results} is an ok record without {', '.join(lacks)}: the kill "
                             f"margin of a battle cannot be read from it")
        if rec["a"] in exclude or rec["b"] in exclude:
            summary.excluded += 1
            continue
        if rec["key"] in last:
            summary.duplicates += 1
        last[rec["key"]] = rec
    if summary.records == 0:
        raise InputError(f"set {rs.name}: the results file {rs.results} holds no record")
    if not last and not summary.excluded:
        raise InputError(f"set {rs.name}: the results file {rs.results} holds no ok record "
                         f"(statuses: {dict(sorted(summary.skipped.items()))})")
    battles = []
    for rec in last.values():
        if rec["a"] > rec["b"]:
            rec = _turned(rec)
        battles.append(Battle(rs.name, rec["key"], rec["a"], rec["b"], int(rec["count_a"]), int(rec["count_b"]),
                              int(rec.get("repeat", 1)), str(rec.get("a_side", "")), rec["facts"], rec.get("meta") or {},
                              str(rec.get("build", ""))))
        if battles[-1].build not in summary.builds:
            summary.builds.append(battles[-1].build)
        if pace_of(rec) not in summary.pace:
            summary.pace.append(pace_of(rec))
    summary.ok_used = len(battles)
    summary.may_be_running = time.time() - rs.results.stat().st_mtime < RECENT_SECONDS
    return battles, summary


def meta_check(battles, summary: SetSummary, meta_of) -> None:
    """Counts the troop sides whose role data, resolved from the set's role folder, equals the record's meta. meta_of(troop id,
    culture id) gives the resolved dict or None. This only counts: the caller (troop_duel_fit.read_inputs) refuses a set that differs
    unless the set is named a variant set, whose meta is the checkout's by design."""
    for battle in battles:
        for p in ("a", "b"):
            meta = battle.meta.get(p)
            if not meta or not meta.get("known"):
                continue
            mine = meta_of(getattr(battle, p), battle.facts.get(f"{p}_culture"))
            if mine is None:
                continue
            summary.meta_sides += 1
            wrong = [key for key in META_KEYS if meta.get(key) != mine.get(key)]
            if not wrong:
                summary.meta_equal += 1
            elif len(summary.meta_differences) < 20:
                summary.meta_differences.append({"key": battle.key, "troop": getattr(battle, p), "fields": wrong})


def sides(battles) -> list:
    return [Side(b, p) for b in battles for p in ("a", "b")]


def side_terms(battles, floor: int) -> dict:
    """set -> the player side's bonus on A's kill share margin: half the mean, over the units fought on both sides, of the margin
    with A on the player's side minus the margin with A on the enemy's. A direct reading. A set with fewer than `floor` such
    units has no term (0.0): its one or two units would only be made equal by it, and a term of a single unit would also take
    the repeat difference out of the noise SD."""
    by_unit = {}
    for b in battles:
        if not b.limit:
            by_unit.setdefault(b.unit, {}).setdefault(b.a_side, []).append(b.margin)
    by_set = {}
    for unit, rows in by_unit.items():
        if rows.get("player") and rows.get("enemy"):
            by_set.setdefault(unit[0], []).append(statistics.fmean(rows["player"]) - statistics.fmean(rows["enemy"]))
    return {name: statistics.fmean(diffs) / 2.0 for name, diffs in by_set.items() if len(diffs) >= floor}


def adjusted_margin(battle: Battle, terms: dict) -> float:
    term = terms.get(battle.set, 0.0)
    return battle.margin - term if battle.a_side == "player" else battle.margin + term if battle.a_side == "enemy" else battle.margin


def pair_key(pair) -> str:
    return "|".join(sorted(pair))


def fold_of(pair, seed: int, folds: int) -> int:
    """The fold of an unordered troop pair: a hash of the seed and the two ids, so a results file that grows does not move a
    pair, and the same pair is in one fold in every results set."""
    digest = hashlib.sha1(f"{seed}|{pair_key(pair)}".encode("utf-8")).hexdigest()
    return int(digest, 16) % folds


def fold_map(pairs, seed: int, folds: int, leave_one_under: int) -> dict:
    """pair -> fold number. Fewer than `leave_one_under` pairs: every pair is its own fold (leave one pair out), since hash
    folds of a handful of pairs leave empty and near empty folds."""
    ordered = sorted(set(pairs), key=pair_key)
    if len(ordered) < leave_one_under:
        return {pair: index for index, pair in enumerate(ordered)}
    return {pair: fold_of(pair, seed, folds) for pair in ordered}


def one_battle_sd(pairs_of_values) -> float | None:
    """The noise SD of one battle from repeat pairs (first, second): sd(first - second) / sqrt(2). None under two pairs."""
    diffs = [a - b for a, b in pairs_of_values]
    if len(diffs) < 2:
        return None
    return statistics.stdev(diffs) / math.sqrt(2.0)


def absolute_sd(share: float, relative_sd: float) -> float:
    """The readers' share noise is relative (the SD of a log ratio): the SD of a share of this size is share x relative."""
    return share * relative_sd
