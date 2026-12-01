"""The troop role classifier (#1649): a role is a weight and a function read from the kit."""
import contextlib
import io
import json
import re
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import troop_roles as tr  # noqa: E402

CLASSES = {
    "axe": "OneHanded", "sword": "OneHanded", "maul": "TwoHanded", "spear": "Polearm",
    "bow": "Bow", "arrows": "Arrows", "xbow": "Crossbow", "bolts": "Bolts",
    "javelin": "Throwing", "shield": "Shield",
}
ARMOUR = {"helm": 20, "mail": 40, "rags": 6, "boots": 10, "plate": 70}
# The test troops are level 21, engine tier 4: light under 40, heavy from 80.
THRESHOLDS = {"armourByTier": [10, 10, 20, 30, 50, 100, 150, 170, 190, 195, 200],
              "lightBelow": 0.8, "heavyFrom": 1.6}


def rl_max_tier():
    return tr.rl.MAX_TIER


def troop(rows, group="Infantry", troop_id="t", extra=""):
    sets = "".join(
        "<EquipmentRoster>" + "".join(f'<equipment slot="{s}" id="Item.{i}"/>' for s, i in row.items())
        + "</EquipmentRoster>" for row in rows)
    return ET.fromstring(
        f'<NPCCharacter id="{troop_id}" default_group="{group}" level="21"><Equipments>{sets}{extra}'
        f'</Equipments></NPCCharacter>')


def role(rows, group="Infantry", extra=""):
    return tr.classify_troop(troop(rows, group, extra=extra), CLASSES, ARMOUR, THRESHOLDS)


def write_troops(tmp_path, body):
    d = tmp_path / "troops"
    d.mkdir(exist_ok=True)
    (d / "troops_x.xml").write_text(f"<NPCCharacters>{body}</NPCCharacters>", encoding="utf-8")
    return tmp_path


def npc(troop_id, rows, group="Infantry"):
    return ET.tostring(troop(rows, group, troop_id), encoding="unicode")


def build(tmp_path, body, overrides=None, skip=()):
    md = write_troops(tmp_path, body)
    return tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, overrides or {}, skip)


class TroopRolesTests(unittest.TestCase):
    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.tmp = Path(self._dir.name)

    def test_sword_and_shield_is_line(self):
        assert role([{"Item0": "sword", "Item1": "shield"}]).function == "line"


    def test_one_hander_with_no_shield_is_shock(self):
        assert role([{"Item0": "axe"}]).function == "shock"


    def test_two_hander_is_shock_even_with_a_javelin(self):
        assert role([{"Item0": "maul", "Item1": "javelin"}]).function == "shock"


    def test_polearm_on_foot_is_spear_with_or_without_shield(self):
        assert role([{"Item0": "spear"}]).function == "spear"
        assert role([{"Item0": "spear", "Item1": "shield"}]).function == "spear"


    def test_javelin_in_item0_is_skirmisher(self):
        assert role([{"Item0": "javelin", "Item1": "sword", "Item2": "shield"}]).function == "skirmisher"


    def test_bow_and_crossbow_troops(self):
        assert role([{"Item0": "bow", "Item1": "arrows", "Item2": "sword"}], "Ranged").function == "bowman"
        assert role([{"Item0": "xbow", "Item1": "bolts", "Item2": "sword"}], "Ranged").function == "crossbowman"


    def test_ranged_group_with_a_launcher_in_every_set_is_an_archer_though_item0_is_a_sword(self):
        assert role([{"Item0": "sword", "Item1": "bow", "Item2": "arrows"}], "Ranged").function == "bowman"


    def test_infantry_with_a_spare_bow_stays_infantry(self):
        assert role([{"Item0": "sword", "Item1": "shield", "Item2": "bow", "Item3": "arrows"}]).function == "line"


    def test_mounted_roles(self):
        horse = {"Horse": "warg"}
        assert role([{"Item0": "spear", "Item1": "shield", **horse}], "Cavalry").function == "shock_cavalry"
        assert role([{"Item0": "sword", "Item1": "shield", **horse}], "Cavalry").function == "melee_cavalry"
        assert role([{"Item0": "bow", "Item1": "arrows", "Item2": "sword", **horse}],
                    "HorseArcher").function == "horse_archer"


    def test_a_troop_level_horse_row_mounts_every_set(self):
        extra = '<equipment slot="Horse" id="Item.warg"/>'
        assert role([{"Item0": "sword"}], extra=extra).function == "melee_cavalry"


    def test_shield_counts_when_half_the_sets_carry_one(self):
        two = [{"Item0": "sword", "Item1": "shield"}, {"Item0": "sword"}]
        assert role(two).function == "line"
        three = two + [{"Item0": "axe"}]
        assert role(three).function == "shock"


    def test_weight_is_the_mean_armour_total_over_battle_sets(self):
        light = role([{"Item0": "axe", "Body": "rags"}])
        medium = role([{"Item0": "axe", "Body": "mail"}])
        heavy = role([{"Item0": "axe", "Body": "plate", "Head": "helm"}])
        mixed = role([{"Item0": "axe", "Body": "plate", "Head": "helm"}, {"Item0": "axe", "Body": "rags"}])
        assert (light.weight, medium.weight, heavy.weight) == ("light", "medium", "heavy")
        assert (light.armour, heavy.armour) == (6, 90)
        assert mixed.armour == 48 and mixed.weight == "medium"


    def test_weight_is_judged_against_the_usual_armour_of_the_troops_tier(self):
        def at(level):
            t = troop([{"Item0": "axe", "Body": "mail"}])
            t.set("level", str(level))
            return tr.classify_troop(t, CLASSES, ARMOUR, THRESHOLDS).weight
        # 40 armour: heavy for tier 2 (usual 20), medium for tier 4 (usual 50), light for tier 6 (usual 150).
        assert (at(11), at(21), at(31)) == ("heavy", "medium", "light")

    def test_the_limits_are_inclusive_at_heavy_and_exclusive_at_light(self):
        limits = {"armourByTier": [100] * 11, "lightBelow": 0.8, "heavyFrom": 1.2}
        assert [tr.weight_of(a, 4, limits) for a in (79, 80, 119, 120)] == ["light", "medium", "medium", "heavy"]

    def test_a_level_above_the_table_uses_the_last_tier(self):
        assert tr.weight_of(200, 10, THRESHOLDS) == "medium"
        t = troop([{"Item0": "axe", "Body": "mail"}])
        t.set("level", "80")
        assert tr.classify_troop(t, CLASSES, ARMOUR, THRESHOLDS).weight == "light"

    def test_horse_harness_is_not_the_riders_armour(self):
        r = role([{"Item0": "sword", "Horse": "warg", "HorseHarness": "plate", "Body": "rags"}], "Cavalry")
        assert r.armour == 6


    def test_civilian_sets_do_not_count(self):
        t = ET.fromstring(
            '<NPCCharacter id="t" default_group="Infantry" level="21"><Equipments>'
            '<EquipmentRoster><equipment slot="Item0" id="Item.sword"/><equipment slot="Item1" id="Item.shield"/>'
            '</EquipmentRoster><EquipmentRoster civilian="true"><equipment slot="Item0" id="Item.bow"/>'
            '<equipment slot="Body" id="Item.plate"/></EquipmentRoster></Equipments></NPCCharacter>')
        r = tr.classify_troop(t, CLASSES, ARMOUR, THRESHOLDS)
        assert (r.function, r.armour) == ("line", 0)


    def test_a_troop_with_no_weapon_has_no_role(self):
        assert tr.classify_troop(troop([{"Body": "mail"}]), CLASSES, ARMOUR, THRESHOLDS) is None


    def test_an_unknown_weapon_id_is_reported_not_guessed(self):
        with self.assertRaises(tr.UnknownItem) as exc:
            tr.classify_troop(troop([{"Item0": "mystery_blade"}]), CLASSES, ARMOUR, THRESHOLDS, strict=True)
        assert "mystery_blade" in str(exc.exception)


    def test_build_roles_lists_every_troop_sorted(self):
        tmp_path = self.tmp
        body = npc("b_guard", [{"Item0": "sword", "Item1": "shield", "Body": "plate", "Head": "helm"}]) \
            + npc("a_snaga", [{"Item0": "axe", "Body": "rags"}])
        roles, problems = build(tmp_path, body)
        assert problems == []
        assert list(roles) == ["a_snaga", "b_guard"]
        assert roles["a_snaga"] == {"weight": "light", "function": "shock"}
        assert roles["b_guard"] == {"weight": "heavy", "function": "line"}


    def test_an_override_replaces_only_the_part_it_names(self):
        tmp_path = self.tmp
        body = npc("b_guard", [{"Item0": "sword", "Item1": "shield", "Body": "plate", "Head": "helm"}])
        roles, problems = build(tmp_path, body, {"b_guard": {"function": "guard"}})
        assert problems == []
        assert roles["b_guard"] == {"weight": "heavy", "function": "guard"}


    def test_an_override_for_a_troop_that_is_not_there_is_a_problem(self):
        tmp_path = self.tmp
        body = npc("a_snaga", [{"Item0": "axe"}])
        _, problems = build(tmp_path, body, {"a_snagga": {"function": "berserker"}})
        assert any("a_snagga" in p for p in problems)


    def test_an_override_with_an_unknown_function_or_weight_is_a_problem(self):
        tmp_path = self.tmp
        body = npc("a_snaga", [{"Item0": "axe"}])
        _, bad_function = build(tmp_path, body, {"a_snaga": {"function": "wizard"}})
        _, bad_weight = build(tmp_path, body, {"a_snaga": {"weight": "massive"}})
        assert any("wizard" in p for p in bad_function)
        assert any("massive" in p for p in bad_weight)


    def test_a_troop_inside_an_xml_comment_gets_no_role(self):
        tmp_path = self.tmp
        body = npc("a_snaga", [{"Item0": "axe"}]) + "<!--" + npc("ghost", [{"Item0": "axe"}]) + "-->"
        roles, _ = build(tmp_path, body)
        assert list(roles) == ["a_snaga"]


    def test_a_skipped_creature_gets_no_role_and_no_problem(self):
        tmp_path = self.tmp
        body = npc("cave_troll", [{"Item0": "maul"}])
        roles, problems = build(tmp_path, body, skip={"cave_troll"})
        assert roles == {} and problems == []


    def test_a_troop_with_no_weapon_is_a_problem_unless_overridden_whole(self):
        tmp_path = self.tmp
        body = npc("bare", [{"Body": "mail"}])
        _, problems = build(tmp_path, body)
        assert any("bare" in p for p in problems)
        roles, problems = build(tmp_path, body, {"bare": {"function": "line", "weight": "medium"}})
        assert problems == [] and roles["bare"] == {"weight": "medium", "function": "line"}


    def test_check_reports_a_stale_file_by_troop(self):
        tmp_path = self.tmp
        fresh = {"a": {"weight": "light", "function": "shock"}, "b": {"weight": "heavy", "function": "line"}}
        out = tmp_path / "gen.json"
        assert any("missing" in p for p in tr.check_generated(out, fresh))
        tr.write_generated(out, fresh)
        assert tr.check_generated(out, fresh) == []
        wrong_value = json.loads(out.read_text(encoding="utf-8"))
        wrong_value["troops"]["a"]["function"] = "line"
        out.write_text(json.dumps(wrong_value), encoding="utf-8")
        assert any(p.startswith("a:") for p in tr.check_generated(out, fresh))
        gone = dict(fresh)
        del gone["b"]
        tr.write_generated(out, gone)
        assert any(p.startswith("b:") for p in tr.check_generated(out, fresh))
        tr.write_generated(out, {**fresh, "old": {"weight": "light", "function": "line"}})
        assert any(p.startswith("old:") for p in tr.check_generated(out, fresh))


    def test_write_generated_is_stable_and_ends_with_a_newline(self):
        tmp_path = self.tmp
        out = tmp_path / "gen.json"
        roles = {"b": {"weight": "heavy", "function": "line"}, "a": {"weight": "light", "function": "shock"}}
        tr.write_generated(out, roles)
        first = out.read_bytes()
        tr.write_generated(out, dict(reversed(list(roles.items()))))
        assert out.read_bytes() == first and first.endswith(b"\n") and b"\r" not in first
        assert list(json.loads(first)["troops"]) == ["a", "b"]


    @unittest.skipUnless(Path(tr.rb.DEFAULT_GAME_MODULES).is_dir(), "the kits are read from the game install")
    def test_the_generated_file_in_the_repo_matches_the_kits(self):
        # The game reads troop_roles_generated.json; a troop whose kit changed must not keep an old role.
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tr.main(["--check"])
        self.assertEqual(code, 0, "run python tools/troop_roles.py --apply: " + out.getvalue()[-2000:])

    def test_every_override_in_the_repo_names_a_real_troop_and_a_real_role(self):
        hand = tr.load_hand_file()
        # A troop of the troop files, or a character the hand file gives a role by race or mount (a Fords
        # of War war beast troop): the two sets the tool itself accepts an override for.
        ids = {npc.get("id") for _, npc in tr.troop_elements(tr.MODULEDATA_DIR)}
        ids |= set(tr.fixed_roles(tr.MODULEDATA_DIR, hand)[0])
        for name, row in hand["overrides"].items():
            self.assertIn(name, ids)
            self.assertIn(row.get("function", "line"), tr.FUNCTIONS)
            self.assertIn(row.get("weight", "light"), tr.WEIGHTS)
            self.assertTrue(set(row) <= {"function", "weight", "traits"}, f"{name}: {sorted(row)}")

    def test_an_armour_item_no_file_defines_is_reported_not_read_as_no_armour(self):
        # An Armory reinstall or an art drop can rename an armour id. Read as 0, it turns the troop light with no word.
        t = troop([{"Item0": "axe", "Body": "plate_renamed"}])
        with self.assertRaises(tr.UnknownItem) as exc:
            tr.classify_troop(t, CLASSES, ARMOUR, THRESHOLDS, strict=True)
        self.assertIn("plate_renamed", str(exc.exception))
        self.assertEqual(tr.classify_troop(t, CLASSES, ARMOUR, THRESHOLDS).armour, 0)

    def test_a_note_key_among_the_overrides_is_ignored_as_the_game_ignores_it(self):
        body = npc("a_snaga", [{"Item0": "axe"}])
        roles, problems = build(self.tmp, body, {"_why": "berserker and guard cannot be read from a kit"})
        self.assertEqual(problems, [])
        self.assertEqual(list(roles), ["a_snaga"])

    def test_a_troop_id_in_two_places_is_a_problem(self):
        body = npc("a_snaga", [{"Item0": "axe"}]) + npc("a_snaga", [{"Item0": "sword", "Item1": "shield"}])
        _, problems = build(self.tmp, body)
        self.assertTrue(any("a_snaga" in p and "more than once" in p for p in problems), problems)

    def test_an_override_for_a_troop_left_to_its_race_is_a_problem(self):
        body = npc("cave_troll", [{"Item0": "maul"}])
        _, problems = build(self.tmp, body, {"cave_troll": {"function": "shock"}}, skip={"cave_troll"})
        self.assertTrue(any("cave_troll" in p and "race" in p for p in problems), problems)

    def _tree(self, troops_body, hand=None):
        md = self.tmp / "md"
        (md / "troops").mkdir(parents=True, exist_ok=True)
        if troops_body is not None:
            write_troops(md, troops_body)
        (md / "troop_roles").mkdir(parents=True, exist_ok=True)
        text = hand if hand is not None else json.dumps({"classifier": THRESHOLDS, "races": {}, "overrides": {}})
        (md / "troop_roles" / "troop_roles.json").write_text(text, encoding="utf-8")
        modules = self.tmp / "Modules"
        modules.mkdir(exist_ok=True)
        return md, modules

    def _run(self, md, modules, *args):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tr.main([*args, "--moduledata", str(md), "--game-modules", str(modules)])
        return code, out.getvalue()

    def test_no_troop_file_is_an_error_and_apply_writes_nothing(self):
        md, modules = self._tree(None)
        code, text = self._run(md, modules, "--apply")
        self.assertEqual(code, 2, text)
        self.assertFalse((md / "troop_roles" / "troop_roles_generated.json").exists())

    def test_apply_with_a_problem_writes_nothing(self):
        md, modules = self._tree(npc("a_snaga", [{"Item0": "blade_no_file_defines"}]))
        out = md / "troop_roles" / "troop_roles_generated.json"
        out.write_bytes(b"before")
        code, text = self._run(md, modules, "--apply")
        self.assertEqual(code, 1, text)
        self.assertEqual(out.read_bytes(), b"before")

    def test_a_hand_file_that_does_not_parse_is_exit_2_not_the_stale_code(self):
        md, modules = self._tree(npc("a_snaga", [{"Item0": "axe"}]), hand="{ not json")
        code, text = self._run(md, modules, "--check")
        self.assertEqual(code, 2, text)
        self.assertIn("ERROR", text)

    def test_every_troop_in_the_repo_forms_up_among_its_own_engine_class(self):
        # The Order of Battle screen blocks its Begin button when a troop class has no formation card. A troop whose
        # role put it among another class (a Ranged troop classed as line) is how that would happen: keep it at none.
        natural = {"bowman": "Ranged", "crossbowman": "Ranged", "melee_cavalry": "Cavalry",
                   "shock_cavalry": "Cavalry", "horse_archer": "HorseArcher"}
        fold = {"Skirmisher": "Ranged", "HeavyInfantry": "Infantry", "LightCavalry": "Cavalry", "HeavyCavalry": "Cavalry"}
        generated = json.loads((tr.MODULEDATA_DIR / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        self.assertGreater(len(generated), 1000)
        wrong = []
        for _, element in tr.troop_elements(tr.MODULEDATA_DIR):
            row = generated.get(element.get("id"))
            if row is None:
                continue
            group = element.get("default_group", "Infantry")
            if row["function"] == "beast":
                # A beast's role comes from its race or its mount, not from its kit: a troll is on foot and a mumak has a rider.
                continue
            if fold.get(group, group) != natural.get(row["function"], "Infantry"):
                wrong.append(f"{element.get('id')}: {group} troop with the function {row['function']}")
        self.assertEqual(wrong, [])

    def test_only_a_race_the_classifier_names_loses_its_roles(self):
        # A race row alone gives traits to a race (orcs in daylight) and its troops keep their roles. Only a race
        # under classifier.racesWithoutRole (a troll) is left to its race.
        hand = {"classifier": {**THRESHOLDS, "racesWithoutRole": ["cave_troll"]},
                "races": {"cave_troll": {}, "orc": {}}}
        self.assertEqual(tr.roleless_races(hand), {"cave_troll"})
        self.assertEqual(tr.roleless_races({"classifier": dict(THRESHOLDS), "races": {"orc": {}}}), set())

    def test_the_repo_gives_both_troll_races_the_beast_role_and_keeps_each_race_row(self):
        hand = tr.load_hand_file()
        self.assertEqual(tr.roleless_races(hand), set(), "a troll has a role since 2026-11-30")
        race_roles = hand["classifier"]["raceRoles"]
        self.assertEqual(set(race_roles), {"cave_troll", "hill_troll"})
        for row in race_roles.values():
            self.assertEqual(row, {"weight": "extra_heavy", "function": "beast"})
        self.assertTrue(set(race_roles) <= set(hand["races"]), "the race row still carries the trolls' own rules")

    def test_the_repo_gives_the_mumak_and_the_war_elephant_troops_the_beast_role_by_their_mount(self):
        hand = tr.load_hand_file()
        self.assertEqual(hand["classifier"]["mountRoles"], {
            "taom_mumakil": {"weight": "colossal", "function": "beast"},
            "taom_war_elephant": {"weight": "extra_heavy", "function": "beast"}})
        fixed, problems = tr.fixed_roles(tr.MODULEDATA_DIR, hand)
        self.assertEqual(problems, [])
        self.assertEqual(fixed["harad_mumakil_rider"], {"weight": "colossal", "function": "beast"})
        self.assertEqual(fixed["harad_elephant_rider"], {"weight": "extra_heavy", "function": "beast"})
        self.assertEqual(fixed["hill_troll"], {"weight": "extra_heavy", "function": "beast"})

    def test_a_troop_with_a_fixed_role_takes_it_whatever_its_kit_holds_and_an_override_still_names_a_part(self):
        hand = {"classifier": {**THRESHOLDS,
                               "raceRoles": {"cave_troll": {"weight": "extra_heavy", "function": "beast"}},
                               "mountRoles": {"big_beast": {"weight": "colossal", "function": "beast"}}}}
        troll = troop([{"Item0": "maul"}], "Infantry", "a_troll")
        troll.set("race", "cave_troll")
        body = (ET.tostring(troll, encoding="unicode")
                + npc("a_rider", [{"Item0": "maul", "Horse": "Item.big_beast"}], "Cavalry")
                + npc("a_snaga", [{"Item0": "maul"}]))
        md = write_troops(self.tmp, body)
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(problems, [])
        self.assertEqual(fixed, {"a_troll": {"weight": "extra_heavy", "function": "beast"},
                                 "a_rider": {"weight": "colossal", "function": "beast"}})
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {"a_troll": {"weight": "colossal"}}, (), fixed)
        self.assertEqual(problems, [])
        self.assertEqual(roles["a_troll"], {"weight": "colossal", "function": "beast"})
        self.assertEqual(roles["a_rider"], {"weight": "colossal", "function": "beast"})
        self.assertNotEqual(roles["a_snaga"]["function"], "beast")

    def test_a_troll_that_lives_outside_the_troop_files_is_a_beast_too(self):
        hand = {"classifier": {**THRESHOLDS, "raceRoles": {"cave_troll": {"weight": "extra_heavy", "function": "beast"}}}}
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        bandit = troop([{"Item0": "maul"}], "Infantry", "a_troll_bandit")
        bandit.set("race", "cave_troll")
        (md / "characters").mkdir()
        (md / "characters" / "bandits.xml").write_text(
            "<NPCCharacters>" + ET.tostring(bandit, encoding="unicode") + "</NPCCharacters>", encoding="utf-8")
        (md / "Languages").mkdir()
        (md / "Languages" / "copy.xml").write_text(
            "<NPCCharacters>" + ET.tostring(bandit, encoding="unicode").replace("a_troll_bandit", "a_language_row") + "</NPCCharacters>", encoding="utf-8")
        (md / "characters" / "broken.xml").write_text("<NPCCharacters><NPCCharacter", encoding="utf-8")
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(problems, [])
        self.assertEqual(fixed, {"a_troll_bandit": {"weight": "extra_heavy", "function": "beast"}})
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {}, (), fixed)
        self.assertEqual(problems, [])
        self.assertEqual(roles["a_troll_bandit"], {"weight": "extra_heavy", "function": "beast"})
        self.assertIn("a_snaga", roles)

    def test_the_repo_gives_the_troll_bandits_and_the_fords_trolls_the_beast_role(self):
        generated = json.loads((tr.MODULEDATA_DIR / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        for name in ("taom_troll_bandit_cave", "taom_troll_bandit_hill", "fow_cave_troll", "fow_hill_troll"):
            self.assertEqual(generated.get(name), {"weight": "extra_heavy", "function": "beast"}, name)

    def test_a_fixed_troop_whose_id_is_in_the_troop_files_twice_is_still_a_problem(self):
        fixed = {"a_troll": {"weight": "extra_heavy", "function": "beast"}}
        body = npc("a_troll", [{"Item0": "maul"}]) + npc("a_troll", [{"Item0": "maul"}])
        roles, problems = tr.build_roles(write_troops(self.tmp, body), CLASSES, ARMOUR, THRESHOLDS, {}, (), fixed)
        self.assertEqual(problems, ["a_troll: the troop files hold this id more than once"])
        self.assertEqual(roles, {"a_troll": {"weight": "extra_heavy", "function": "beast"}})

    def test_a_mounts_role_wins_over_a_races(self):
        hand = {"classifier": {**THRESHOLDS,
                               "raceRoles": {"cave_troll": {"weight": "extra_heavy", "function": "beast"}},
                               "mountRoles": {"Item.big_beast": {"weight": "colossal", "function": "beast"}}}}
        rider = troop([{"Item0": "maul", "Horse": "big_beast"}], "Cavalry", "a_troll_on_a_beast")
        rider.set("race", "cave_troll")
        md = write_troops(self.tmp, ET.tostring(rider, encoding="unicode"))
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(problems, [])
        self.assertEqual(fixed, {"a_troll_on_a_beast": {"weight": "colossal", "function": "beast"}})

    def test_a_race_or_a_mount_that_no_character_has_is_a_problem(self):
        hand = {"classifier": {**THRESHOLDS,
                               "raceRoles": {"cave_trol": {"weight": "extra_heavy", "function": "beast"}},
                               "mountRoles": {"no_such_beast": {"weight": "colossal", "function": "beast"}}}}
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(fixed, {})
        self.assertEqual(problems, ["classifier.raceRoles.cave_trol: no character is of this race",
                                    "classifier.mountRoles.no_such_beast: no character rides this item"])

    def test_a_race_with_a_role_and_under_races_without_role_is_a_problem(self):
        hand = {"classifier": {**THRESHOLDS, "racesWithoutRole": ["cave_troll"],
                               "raceRoles": {"cave_troll": {"weight": "extra_heavy", "function": "beast"}}}}
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(fixed, {})
        self.assertEqual(len(problems), 1)
        self.assertIn("also under racesWithoutRole", problems[0])

    def test_a_fixed_role_block_that_is_no_table_is_a_problem_not_a_crash(self):
        for block in (None, ["cave_troll"], "beast"):
            with self.subTest(block=block):
                hand = {"classifier": {**THRESHOLDS, "raceRoles": block}}
                md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
                fixed, problems = tr.fixed_roles(md, hand)
                self.assertEqual(fixed, {})
                self.assertEqual(problems, [] if block is None else ["classifier.raceRoles: needs a table of names to roles"])

    def test_the_data_gate_runs_this_tool_when_a_fords_of_war_troop_file_changes(self):
        import tools.data_gates as gates
        gate = next(g for g in gates.GATES if g.id == "troop-roles")
        for path in ("Main/_Module/ModuleData/fords_of_war/fords_troops.xml", "Main/_Module/ModuleData/characters/troll_bandits.xml",
                     "Main/_Module/ModuleData/troops/troops_harad.xml"):
            self.assertTrue(gates.matches(gate, path), path)

    def test_a_fixed_role_row_that_is_no_table_is_a_problem_not_a_crash(self):
        hand = {"classifier": {**THRESHOLDS, "mountRoles": {"big_beast": "beast"}}}
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(fixed, {})
        self.assertEqual(len(problems), 1)
        self.assertIn("classifier.mountRoles.big_beast", problems[0])

    def test_a_fixed_role_with_a_name_that_is_no_weight_or_function_is_a_problem_and_fixes_nothing(self):
        hand = {"classifier": {**THRESHOLDS, "raceRoles": {"cave_troll": {"weight": "huge", "function": "beast"}}}}
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(fixed, {})
        self.assertEqual(len(problems), 1)
        self.assertIn("classifier.raceRoles.cave_troll", problems[0])

    def test_sun_and_shadow_in_the_repo_exempts_the_uruk_breeds(self):
        # The Uruks of Mordor, Isengard and Dol Guldur and the berserkers do not fear the sun (#1652).
        races = tr.load_hand_file()["races"]
        for exempt in ("uruk", "uruk_hai", "dg_uruk", "berserker"):
            self.assertNotIn(exempt, races)
        for race in ("orc", "goblin", "pale_uruk", "cave_troll", "hill_troll"):
            lights = sorted(row["when"]["light"] for row in races[race]["conditional"])
            self.assertEqual(lights, ["day", "night"], race)
            day = next(row for row in races[race]["conditional"] if row["when"]["light"] == "day")
            self.assertLess(day["traits"]["might"]["meleePercent"], 0, race)

    def test_every_ground_row_in_the_repo_names_a_real_ground_and_starts_a_real_scene(self):
        grounds = {"plain", "steppe", "desert", "forest", "snow", "swamp", "mountain"}
        table = tr.load_hand_file()["grounds"]["scenes"]
        self.assertTrue(table)
        scenes = set(re.findall(r'<Scene[^>]*\bid="([^"]+)"', (tr.MODULEDATA_DIR / "custom_battle_scenes.xml").read_text(encoding="utf-8-sig")))
        live = Path(tr.rb.DEFAULT_GAME_MODULES) / "TAOM_Map" / "SceneObj"
        if live.is_dir():
            scenes |= {p.name for p in live.iterdir() if p.is_dir()}
        self.assertGreater(len(scenes), 30)
        for start, ground in table.items():
            self.assertIn(ground, grounds, start)
            self.assertTrue(any(name.lower().startswith(start.lower()) for name in scenes),
                            f"{start} starts no scene of custom_battle_scenes.xml or the live TAOM_Map")

    def test_a_hero_function_is_not_a_troop_function(self):
        body = npc("a_snaga", [{"Item0": "axe"}])
        _, problems = build(self.tmp, body, {"a_snaga": {"function": "commander"}})
        self.assertTrue(any("commander" in p for p in problems))

    def test_the_function_table_in_the_repo_holds_every_function_and_nothing_else(self):
        rows = {k for k in tr.load_hand_file()["functions"] if not k.startswith("_")}
        self.assertEqual(rows, set(tr.FUNCTIONS) | set(tr.HERO_FUNCTIONS))
        weights = {k for k in tr.load_hand_file()["weights"] if not k.startswith("_")}
        self.assertEqual(weights, set(tr.WEIGHTS))

    def test_the_tier_table_in_the_repo_covers_tiers_0_to_10(self):
        limits = tr.load_hand_file()["classifier"]
        self.assertEqual(len(limits["armourByTier"]), rl_max_tier() + 1)
        self.assertLess(limits["lightBelow"], limits["heavyFrom"])


if __name__ == "__main__":
    unittest.main()
