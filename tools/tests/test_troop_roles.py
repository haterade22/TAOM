"""The troop role classifier (#1649): a role is a weight and a function read from the kit."""
import contextlib
import io
import json
import os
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


def write_character_file(md, relative, body):
    path = Path(md) / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(f"<NPCCharacters>{body}</NPCCharacters>", encoding="utf-8")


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
        body = npc("b_shield", [{"Item0": "sword", "Item1": "shield", "Body": "plate", "Head": "helm"}]) \
            + npc("a_snaga", [{"Item0": "axe", "Body": "rags"}])
        roles, problems = build(tmp_path, body)
        assert problems == []
        assert list(roles) == ["a_snaga", "b_shield"]
        assert roles["a_snaga"] == {"weight": "light", "function": "shock"}
        assert roles["b_shield"] == {"weight": "heavy", "function": "line"}


    def test_an_override_replaces_only_the_part_it_names(self):
        tmp_path = self.tmp
        body = npc("b_shield", [{"Item0": "sword", "Item1": "shield", "Body": "plate", "Head": "helm"}])
        roles, problems = build(tmp_path, body, {"b_shield": {"function": "shieldbearer"}})
        assert problems == []
        assert roles["b_shield"] == {"weight": "heavy", "function": "shieldbearer"}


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


    def test_a_shieldbearer_override_on_a_character_whose_role_a_race_fixes_is_one_problem(self):
        fixed = {"a_troll": {"weight": "extra_heavy", "function": "beast"}}
        body = npc("a_troll", [{"Item0": "maul", "Item1": "shield"}])
        _, problems = tr.build_roles(write_troops(self.tmp, body), CLASSES, ARMOUR, THRESHOLDS, {"a_troll": {"function": "shieldbearer"}}, (), fixed)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("override a_troll", problems[0])
        self.assertIn("race", problems[0])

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

    @unittest.skipUnless(Path(tr.rb.DEFAULT_GAME_MODULES).is_dir(), "the kits are read from the game install")
    def test_every_shieldbearer_override_in_the_repo_is_a_foot_troop_with_a_shield_in_every_set(self):
        # The rule of the _overrides note, which build_roles holds (review T-2): a shieldbearer is a foot troop with a shield in every battle set,
        # whatever his main weapon, so the shield row costs him no trait and his ward can work. The 47 guard rows of the worksheet of 2026-12-01
        # joined the 23 shieldbearer rows in #1691.
        hand = tr.load_hand_file()
        modules = tr.rb.DEFAULT_GAME_MODULES
        classes = tr.ts.build_item_class_registry(tr.MODULEDATA_DIR, modules)
        armour = tr.ts._armour_totals(tr.ts.build_item_armour_stats(tr.rl.default_item_roots(modules, tr.MODULEDATA_DIR)))
        shieldbearers = sorted(name for name, row in hand["overrides"].items() if not name.startswith("_") and row.get("function") == "shieldbearer")
        self.assertIn("imladris_swordguard", shieldbearers, "the slice 5 guards did not load")
        self.assertEqual(len(shieldbearers), 70, "the shieldbearer rows: 47 that were guards and 23 that were shieldbearers")
        fixed, _ = tr.fixed_roles(tr.MODULEDATA_DIR, hand)
        _, problems = tr.build_roles(tr.MODULEDATA_DIR, classes, armour, hand["classifier"], hand["overrides"],
                                     tr.race_skips(tr.MODULEDATA_DIR, tr.roleless_races(hand)), fixed)
        self.assertEqual([p for p in problems if "shieldbearer" in p], [])

    def test_an_armour_item_no_file_defines_is_reported_not_read_as_no_armour(self):
        # An Armory reinstall or an art drop can rename an armour id. Read as 0, it turns the troop light with no word.
        t = troop([{"Item0": "axe", "Body": "plate_renamed"}])
        with self.assertRaises(tr.UnknownItem) as exc:
            tr.classify_troop(t, CLASSES, ARMOUR, THRESHOLDS, strict=True)
        self.assertIn("plate_renamed", str(exc.exception))
        self.assertEqual(tr.classify_troop(t, CLASSES, ARMOUR, THRESHOLDS).armour, 0)

    def test_a_note_key_among_the_overrides_is_ignored_as_the_game_ignores_it(self):
        body = npc("a_snaga", [{"Item0": "axe"}])
        roles, problems = build(self.tmp, body, {"_why": "a berserker cannot be read from a kit"})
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

    def test_an_override_with_a_retired_function_prints_its_problem_and_no_traceback(self):
        # guard and cataphract were legal until #1691: a row of an older branch must name itself, not end in a ValueError of the count list.
        for member, value in (("function", "guard"), ("weight", "huge")):
            with self.subTest(member=member):
                row = dict({"function": "line", "weight": "heavy"}, **{member: value})
                md, modules = self._tree(npc("a_snaga", [{}]), json.dumps({"classifier": THRESHOLDS, "races": {}, "overrides": {"a_snaga": row}}))
                code, text = self._run(md, modules, "--check")
                self.assertEqual(code, 1, text)
                self.assertIn(f"PROBLEM override a_snaga: {member} {value} is not one of", text)

    def test_check_prints_the_variant_problems_with_and_without_an_install(self):
        hand = json.dumps({"classifier": THRESHOLDS, "races": {}, "functions": {"shieldbearer": {"variants": {"extra": {}}}},
                           "overrides": {"a_snaga": {"function": "line", "weight": "heavy"}}})
        md, modules = self._tree(npc("a_snaga", [{}]), hand)
        for folder in (modules, self.tmp / "no_such_modules"):
            with self.subTest(modules=folder.name):
                code, text = self._run(md, folder, "--check")
                self.assertEqual(code, 1, text)
                self.assertIn("PROBLEM functions.shieldbearer.variants.extra: classifier.variants has no rule for it", text)

    def test_the_run_prints_how_many_troops_each_variant_has(self):
        rules = {"shieldbearer": {"elite": {"tierFrom": 1}}}
        hand = json.dumps({"classifier": dict(THRESHOLDS, variants=rules), "races": {}, "functions": {"shieldbearer": {"variants": {"elite": {}}}},
                           "overrides": {"a_snaga": {"function": "shieldbearer", "weight": "heavy"}}})
        md, modules = self._tree(npc("a_snaga", [{}]), hand)
        _, text = self._run(md, modules)
        self.assertRegex(text, r"(?m)^  heavy shieldbearer +1$")
        self.assertRegex(text, r"(?m)^  shieldbearer\.elite +1$")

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

    @staticmethod
    def _characters_with_a_role(generated):
        """Every character that has a generated role, once: the troop files and the characters outside them (the
        Fords of War trolls and riders, the brood spiders), which a walk of troops/ alone would miss (#1673)."""
        seen = set()
        for element in tr.character_elements(tr.MODULEDATA_DIR):
            troop_id = element.get("id")
            if troop_id in generated and troop_id not in seen:
                seen.add(troop_id)
                yield element

    def test_some_characters_with_a_role_live_outside_the_troop_files(self):
        generated = json.loads((tr.MODULEDATA_DIR / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        in_troop_files = {e.get("id") for _, e in tr.troop_elements(tr.MODULEDATA_DIR)}
        self.assertTrue(set(generated) - in_troop_files, "the characters outside troops/ are the reason the gates walk every character file")

    def test_every_troop_in_the_repo_forms_up_among_its_own_engine_class(self):
        # The Order of Battle screen disables Begin while a class of the party's troops is neither the main class of a
        # formation nor the largest other class of a formation led by its pair (Infantry with Ranged, Cavalry with
        # HorseArcher): OrderOfBattleVM.RefreshMissingFormations. This gate is stricter: no troop outside its own class.
        natural = {"bowman": "Ranged", "crossbowman": "Ranged", "melee_cavalry": "Cavalry",
                   "shock_cavalry": "Cavalry", "horse_archer": "HorseArcher", "machinery": "Cavalry", "charioteer": "Cavalry",
                   "hybrid_archer": "Ranged", "longbowman": "Ranged",
                   "outrider": "Cavalry", "mounted_skirmisher": "Cavalry"}
        fold = {"Skirmisher": "Ranged", "HeavyInfantry": "Infantry", "LightCavalry": "Cavalry", "HeavyCavalry": "Cavalry"}
        generated = json.loads((tr.MODULEDATA_DIR / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        self.assertGreater(len(generated), 1000)
        wrong, walked = [], set()
        for element in self._characters_with_a_role(generated):
            walked.add(element.get("id"))
            row = generated.get(element.get("id"))
            if row is None:
                continue
            group = element.get("default_group", "Infantry")
            if row["function"] in ("beast", "beast_rider"):
                # A beast's role comes from its race (a troll is on foot), a beast rider's from his mount: neither from the kit.
                # The beast rider's slot is checked in the next test.
                continue
            if fold.get(group, group) != natural.get(row["function"], "Infantry"):
                wrong.append(f"{element.get('id')}: {group} troop with the function {row['function']}")
        self.assertEqual(wrong, [])
        self.assertEqual(walked, set(generated), "the gate walks every character with a role, also those outside troops/")

    # The four warg archers of Gundabad: beast riders whose engine class is HorseArcher. The game leaves them in the
    # engine's formation, because HeavyCavalry would take a horse archer class troop out of its class.
    HORSE_ARCHER_BEAST_RIDERS = ["gundabad_despoiler_of_the_vale", "gundabad_raiders_boss", "gundabad_scout", "gundabad_scout_merc"]

    def test_every_troops_field_slot_is_in_its_own_engine_class_family_except_a_horse_archer_class_beast_rider(self):
        # The rule this gate checks in the data (the game itself only keeps a horse archer class troop out of a cavalry
        # slot, SpawnAssignmentRules.SlotFor): Infantry, Ranged, Cavalry and HorseArcher are the families, Skirmisher folds to Ranged,
        # HeavyInfantry to Infantry, LightCavalry and HeavyCavalry to Cavalry. Two older rows are outside it on purpose and
        # stay: the foot spear and pike troops in the LightCavalry slot, and the foot skirmishers in the Skirmisher slot.
        # A troop the game leaves in its engine formation is listed in the failure message, so a new one is seen.
        field = tr.load_hand_file()["playerFormations"]["field"]
        fold = {"Skirmisher": "Ranged", "HeavyInfantry": "Infantry", "LightCavalry": "Cavalry", "HeavyCavalry": "Cavalry"}
        generated = json.loads((tr.MODULEDATA_DIR / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        wrong, left_in_engine_formation, walked = [], [], set()
        for element in self._characters_with_a_role(generated):
            walked.add(element.get("id"))
            row = generated.get(element.get("id"))
            slot = field.get(row["function"]) if row else None
            if slot is None:
                continue
            group = element.get("default_group", "Infantry")
            if fold.get(slot, slot) == fold.get(group, group):
                continue
            if group == "Infantry" and (row["function"] in ("spear", "pike") and slot == "LightCavalry"
                                        or row["function"] == "skirmisher" and slot == "Skirmisher"):
                continue
            if row["function"] == "beast_rider" and group == "HorseArcher":
                left_in_engine_formation.append(element.get("id"))
                continue
            wrong.append(f"{element.get('id')}: {group} troop with the function {row['function']} in the {slot} slot")
        self.assertEqual(wrong, [])
        self.assertEqual(walked, set(generated), "the gate walks every character with a role, also those outside troops/")
        self.assertEqual(sorted(left_in_engine_formation), self.HORSE_ARCHER_BEAST_RIDERS,
                         "horse archer class beast riders, left by the game in their engine formation: " + ", ".join(sorted(left_in_engine_formation)))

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

    def test_the_repo_gives_the_mumak_and_the_war_elephant_troops_the_beast_rider_role_by_their_mount(self):
        hand = tr.load_hand_file()
        creature_mounts = ["warg_brown", "warg_dark", "warg_albino", "fell_warg",
                           "dire_wolf_grey", "dire_wolf_white", "dire_wolf_black", "dire_wolf_brown",
                           "taom_war_ram_a", "taom_war_ram_b", "taom_elk_a", "taom_animalia_elk_a",
                           "spider_mount_a", "spider_mount_brown", "spider_mount_pale",
                           "spider_mount_mountain_a1", "spider_mount_mountain_a2"]
        expected = {"taom_mumakil": {"weight": "colossal", "function": "beast_rider"},
                    "taom_war_elephant": {"weight": "extra_heavy", "function": "beast_rider"},
                    "taom_chariot_a": {"function": "charioteer"},
                    "taom_ram_chariot_a": {"function": "charioteer"}}
        expected.update({m: {"function": "beast_rider"} for m in creature_mounts})
        mount_roles = {k: v for k, v in hand["classifier"]["mountRoles"].items() if not k.startswith("_")}
        self.assertEqual(mount_roles, expected)
        fixed, problems = tr.fixed_roles(tr.MODULEDATA_DIR, hand)
        self.assertEqual(problems, [])
        self.assertEqual(fixed["harad_mumakil_rider"], {"weight": "colossal", "function": "beast_rider"})
        self.assertEqual(fixed["harad_elephant_rider"], {"weight": "extra_heavy", "function": "beast_rider"})
        self.assertEqual(fixed["gundabad_dire_wolf_rider"], {"function": "beast_rider"})
        self.assertEqual(fixed["hill_troll"], {"weight": "extra_heavy", "function": "beast"})
        self.assertEqual(fixed["wainrider_war_chariot"], {"function": "charioteer"})
        self.assertEqual(fixed["ironpass_ram_chariot"], {"function": "charioteer"})

    def test_the_repo_gives_all_nine_chariots_the_charioteer_function_and_machinery_no_troop(self):
        # The six Rhun chariots (taom_chariot_a) and the three Iron Hills ram chariots (taom_ram_chariot_a, "Rams should be
        # chariots", maintainer 2026-12-01 night) are charioteers. Machinery is a function with no troop until machine crews
        # exist. The weights are the maintainer's worksheet of 2026-12-01 (a weight override on each).
        generated = json.loads((tr.MODULEDATA_DIR / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        weights = {"wainrider_war_chariot": "light", "wainrider_raider_chariot": "light", "wainrider_sun_chariot": "medium",
                   "wainrider_swift_chariot": "medium", "wainrider_warlord_chariot": "heavy", "rhun_khamul_black_chariot": "heavy",
                   "ironpass_ram_chariot": "heavy", "ironpass_war_chariot": "heavy", "ironpass_steel_chariot": "heavy"}
        rhun = {"wainrider_war_chariot", "wainrider_raider_chariot", "wainrider_sun_chariot", "wainrider_swift_chariot",
                "wainrider_warlord_chariot", "rhun_khamul_black_chariot"}
        ironpass = {"ironpass_ram_chariot", "ironpass_war_chariot", "ironpass_steel_chariot"}
        tiers = {npc.get("id"): tr.rl.engine_tier(int(npc.get("level") or 1)) for _, npc in tr.character_files(tr.MODULEDATA_DIR)}
        for name in sorted(rhun | ironpass):
            row = {"weight": weights[name], "function": "charioteer"}
            if tiers[name] >= 7:
                row["variants"] = ["unshaken" if tiers[name] >= 9 else "steadfast"]
            self.assertEqual(generated.get(name), row, name)
        self.assertEqual(sorted(t for t, r in generated.items() if r["function"] == "charioteer"), sorted(rhun | ironpass))
        self.assertEqual([t for t, r in generated.items() if r["function"] == "machinery"], [])

    def test_a_mount_row_with_a_function_and_no_weight_takes_the_weight_the_kit_gives(self):
        hand = {"classifier": {**THRESHOLDS, "mountRoles": {"big_cart": {"function": "machinery"}}}}
        body = (npc("a_charioteer", [{"Item0": "spear", "Head": "helm", "Body": "mail", "Horse": "Item.big_cart"}], "Cavalry")
                + npc("a_heavy_charioteer", [{"Item0": "spear", "Head": "plate", "Body": "plate", "Horse": "big_cart"}], "Cavalry"))
        md = write_troops(self.tmp, body)
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(problems, [])
        self.assertEqual(fixed, {"a_charioteer": {"function": "machinery"}, "a_heavy_charioteer": {"function": "machinery"}})
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {}, (), fixed)
        self.assertEqual(problems, [])
        self.assertEqual(roles["a_charioteer"], {"weight": "medium", "function": "machinery"})
        self.assertEqual(roles["a_heavy_charioteer"], {"weight": "heavy", "function": "machinery"})

    def test_an_override_still_names_a_part_of_a_troop_whose_mount_row_has_no_weight(self):
        fixed = {"a_charioteer": {"function": "machinery"}}
        body = npc("a_charioteer", [{"Item0": "spear", "Head": "helm", "Body": "mail", "Horse": "big_cart"}], "Cavalry")
        roles, problems = tr.build_roles(write_troops(self.tmp, body), CLASSES, ARMOUR, THRESHOLDS,
                                         {"a_charioteer": {"weight": "light"}}, (), fixed)
        self.assertEqual(problems, [])
        self.assertEqual(roles["a_charioteer"], {"weight": "light", "function": "machinery"})
        roles, problems = tr.build_roles(write_troops(self.tmp, body), CLASSES, ARMOUR, THRESHOLDS,
                                         {"a_charioteer": {"function": "shock_cavalry"}}, (), fixed)
        self.assertEqual(roles["a_charioteer"], {"weight": "medium", "function": "shock_cavalry"})

    CART = {"a_cart_bandit": {"function": "machinery"}}
    CART_HAND = {"classifier": {**THRESHOLDS, "mountRoles": {"big_cart": {"function": "machinery"}}}}

    def outside(self, relative, body, troops=None, name="md"):
        (self.tmp / name).mkdir(exist_ok=True)
        md = write_troops(self.tmp / name, troops if troops is not None else npc("a_snaga", [{"Item0": "maul"}]))
        write_character_file(md, relative, body)
        return md

    def test_a_weightless_mount_row_on_a_character_outside_the_troop_files_takes_the_weight_its_kit_gives(self):
        body = npc("a_cart_bandit", [{"Item0": "spear", "Head": "helm", "Body": "plate", "Horse": "big_cart"}], "Cavalry")
        md = self.outside("characters/bandits.xml", body)
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {}, (), self.CART)
        self.assertEqual(problems, [])
        self.assertEqual(roles["a_cart_bandit"], {"weight": "heavy", "function": "machinery"})
        self.assertIn("a_snaga", roles)

    def test_a_weightless_mount_row_on_a_character_outside_the_troop_files_with_no_weapon_is_a_problem(self):
        body = npc("a_cart_bandit", [{"Horse": "big_cart"}], "Cavalry")
        md = self.outside("characters/bandits.xml", body)
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {}, (), self.CART)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("a_cart_bandit: no battle set holds a weapon", problems[0])
        self.assertNotIn("a_cart_bandit", roles)

    def test_an_override_gives_a_weaponless_character_outside_the_troop_files_its_role(self):
        body = npc("a_cart_bandit", [{"Horse": "big_cart"}], "Cavalry")
        md = self.outside("characters/bandits.xml", body)
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS,
                                         {"a_cart_bandit": {"weight": "medium", "function": "beast"}}, (), self.CART)
        self.assertEqual(problems, [])
        self.assertEqual(roles["a_cart_bandit"], {"weight": "medium", "function": "beast"})

    def test_a_character_of_a_file_with_no_roles_gets_none_and_a_note_counts_it(self):
        body = npc("a_cart_bandit", [{"Item0": "spear", "Horse": "big_cart"}], "Cavalry") + npc("b_cart_bandit", [{"Horse": "big_cart"}], "Cavalry")
        fixed = {"a_cart_bandit": {"function": "machinery"}, "b_cart_bandit": {"function": "machinery"}}
        for relative in tr.ROLELESS_FILES:
            with self.subTest(relative=relative):
                md = self.outside(relative + "fords_troops.xml" if relative.endswith("/") else relative, body, name=str(abs(hash(relative))))
                roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {}, (), fixed)
                self.assertEqual(problems, [])
                self.assertEqual(sorted(roles), ["a_snaga"])
                notes = tr.roleless_notes(md, self.CART_HAND)
                self.assertEqual(len(notes), 1, notes)
                self.assertTrue(notes[0].startswith("NOTE "), notes)
                self.assertIn("2 ", notes[0])
                self.assertIn("a_cart_bandit, b_cart_bandit", notes[0])

    def test_a_character_of_a_file_with_no_roles_that_has_no_mount_row_is_not_counted(self):
        md = self.outside("fords_of_war/fords_troops.xml", npc("a_foot_soldier", [{"Item0": "sword"}]))
        self.assertEqual(tr.roleless_notes(md, self.CART_HAND), [])

    def test_a_character_of_a_file_with_no_roles_and_a_weightless_mount_is_left_out_of_the_fixed_table_and_the_used_mounts(self):
        body = npc("a_cart_bandit", [{"Item0": "spear", "Horse": "big_cart"}], "Cavalry")
        md = self.outside("fords_of_war/fords_troops.xml", body)
        fixed, problems = tr.fixed_roles(md, self.CART_HAND)
        self.assertEqual(fixed, {})
        self.assertEqual(problems, ["classifier.mountRoles.big_cart: no character rides this item"])

    def test_a_character_of_a_file_with_no_roles_whose_mount_row_has_a_weight_keeps_its_role(self):
        hand = {"classifier": {**THRESHOLDS, "mountRoles": {"big_cart": {"weight": "heavy", "function": "beast_rider"}}}}
        body = npc("a_cart_bandit", [{"Item0": "spear", "Horse": "big_cart"}], "Cavalry")
        md = self.outside("fords_of_war/fords_troops.xml", body)
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(problems, [])
        self.assertEqual(fixed, {"a_cart_bandit": {"weight": "heavy", "function": "beast_rider"}})

    def test_a_weightless_mount_row_ridden_by_a_troop_too_stays_used_beside_a_roleless_rider(self):
        body = npc("a_cart_bandit", [{"Item0": "spear", "Horse": "big_cart"}], "Cavalry")
        md = self.outside("fords_of_war/fords_troops.xml", body,
                          troops=npc("a_charioteer", [{"Item0": "spear", "Horse": "big_cart"}], "Cavalry"))
        fixed, problems = tr.fixed_roles(md, self.CART_HAND)
        self.assertEqual(problems, [])
        self.assertEqual(fixed, {"a_charioteer": {"function": "machinery"}})

    def test_the_roleless_files_are_the_fords_of_war_and_the_tournament_templates(self):
        self.assertEqual(sorted(tr.ROLELESS_FILES), ["characters/taom_tournament_templates.xml", "fords_of_war/"])

    def test_a_weightless_mount_row_that_no_character_rides_is_still_a_problem(self):
        hand = {"classifier": {**THRESHOLDS, "mountRoles": {"big_cart": {"function": "beast_rider"}}}}
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        _, problems = tr.fixed_roles(md, hand)
        self.assertEqual(problems, ["classifier.mountRoles.big_cart: no character rides this item"])

    def test_a_troop_that_rides_two_listed_mounts_marks_both_as_ridden_and_takes_the_first_sorted_ones_role(self):
        hand = {"classifier": {**THRESHOLDS, "mountRoles": {"wolf_grey": {"function": "beast_rider"},
                                                            "wolf_white": {"weight": "heavy", "function": "beast"}}}}
        troop_xml = troop([{"Item0": "sword", "Horse": "wolf_grey"}, {"Item0": "sword", "Horse": "wolf_white"}], "Cavalry", "a_rider")
        md = write_troops(self.tmp, ET.tostring(troop_xml, encoding="unicode"))
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(problems, [])
        self.assertEqual(fixed, {"a_rider": {"function": "beast_rider"}})

    def test_a_race_row_still_needs_a_weight_only_a_mount_row_may_leave_it_to_the_kit(self):
        hand = {"classifier": {**THRESHOLDS, "raceRoles": {"cave_troll": {"function": "beast"}}}}
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(fixed, {})
        self.assertEqual(len(problems), 1)
        self.assertIn("classifier.raceRoles.cave_troll", problems[0])
        hand = {"classifier": {**THRESHOLDS, "mountRoles": {"big_cart": {"weight": "huge", "function": "machinery"}}}}
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(fixed, {})
        self.assertIn("classifier.mountRoles.big_cart", problems[0])
        hand = {"classifier": {**THRESHOLDS, "mountRoles": {"big_cart": {}}}}
        fixed, problems = tr.fixed_roles(md, hand)
        self.assertEqual(fixed, {})
        self.assertIn("classifier.mountRoles.big_cart", problems[0], "a mount row with no function")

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
        root = str(Path(__file__).resolve().parents[2])
        if root not in sys.path:
            sys.path.insert(0, root)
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
        # The Uruks of Mordor, Isengard and Dol Guldur and the berserkers do not fear the sun (#1652). A race
        # row may say something else of them (demoralize, #1690), so the rule is that none has a condition.
        races = tr.load_hand_file()["races"]
        for exempt in ("uruk", "uruk_hai", "dg_uruk", "berserker"):
            self.assertNotIn("conditional", races.get(exempt, {}))
        for race in ("orc", "goblin", "pale_uruk", "cave_troll", "hill_troll"):
            lights = sorted(row["when"]["light"] for row in races[race]["conditional"])
            self.assertEqual(lights, ["day", "night"], race)
            day = next(row for row in races[race]["conditional"] if row["when"]["light"] == "day")
            self.assertLess(day["traits"]["might"]["meleePercent"], 0, race)

    def test_shipped_hold_block_and_frenzy_rows_match_spec(self):
        hand = tr.load_hand_file()
        self.assertNotIn("berserker", hand["races"])
        self.assertEqual([race for race, row in hand["races"].items() if "frenzy" in row], [])
        frenzied = {troop for troop, row in hand["overrides"].items() if isinstance(row, dict) and "frenzy" in row.get("traits", {})}
        self.assertEqual(frenzied, {"urukhai_berserker", "urukhai_nazg_hai"})
        for troop in frenzied:
            self.assertEqual(hand["overrides"][troop]["traits"]["frenzy"], {"belowHealthPercent": 50}, troop)
        expected = {"gondor", "gondor_soldiers", "arthedain", "cardolan", "erebor", "eredluin", "erebor_warriors", "khuzait", "rhun_raiders"}
        actual = set()
        for culture, row in hand["cultures"].items():
            if culture.startswith("_"):
                continue
            matches = [e for e in row.get("conditional", []) if e.get("traits", {}).get("holdBlock") is True]
            if matches:
                self.assertEqual(len(matches), 1, culture)
                self.assertEqual(matches[0]["when"], {"shieldWall": True}, culture)
                self.assertEqual(set(matches[0]["functions"]), {"line", "spear", "pike", "shieldbearer"}, culture)
                actual.add(culture)
        self.assertEqual(actual, expected)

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


TIERS = {"uncommon": 1.15, "rare": 1.3, "legendary": 1.5}
LINE_TROOPS = {"c_1": {"weight": "heavy", "function": "line"}, "c_2": {"weight": "medium", "function": "line"},
               "r_1": {"weight": "light", "function": "bowman"}}
LINE_CULTURES = {"c_1": "c", "c_2": "c", "r_1": "c_raiders"}


def specialty_hand(cultures):
    return {"specialtyTiers": dict(TIERS), "cultures": cultures}


class SpecialtyCheckTests(unittest.TestCase):
    """The specialty checks of --check (#1670 slice 1a): real role names and tiers, a bandit culture equal to its
    parent, and no specialty that reaches no troop."""

    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.tmp = Path(self._dir.name)

    def problems(self, cultures, roles=LINE_TROOPS, troop_cultures=LINE_CULTURES, parents=None):
        return tr.specialty_problems(specialty_hand(cultures), roles, troop_cultures, parents or {})

    def test_a_specialty_on_a_function_and_one_on_a_weight_that_reach_troops_are_no_problem(self):
        self.assertEqual(self.problems({"c": {"specialties": {"line": "legendary", "heavy": "rare"}}}), [])

    def test_a_role_name_that_is_no_function_or_weight_or_the_mark_is_a_problem(self):
        for name in ("juggler", "Machinery", "Line", "Assassin"):
            with self.subTest(name=name):
                problems = self.problems({"c": {"specialties": {name: "rare"}}})
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(f"cultures.c.specialties.{name}", problems[0])
                self.assertIn("not a function, a weight or assassin", problems[0])

    def test_machinery_is_a_function_since_slice_3_so_its_specialty_needs_a_machinery_troop(self):
        self.assertEqual(self.problems({"c": {"specialties": {"machinery": "rare"}}}),
                         ["cultures.c.specialties.machinery: no troop of c has this role"])
        roles = {**LINE_TROOPS, "a_charioteer": {"weight": "medium", "function": "machinery"}}
        cultures = {**LINE_CULTURES, "a_charioteer": "c"}
        self.assertEqual(self.problems({"c": {"specialties": {"machinery": "rare"}}}, roles, cultures), [])

    def test_charioteer_is_a_function_so_its_specialty_needs_a_charioteer_troop_and_machinery_does_not_reach_one(self):
        self.assertEqual(self.problems({"c": {"specialties": {"charioteer": "rare"}}}),
                         ["cultures.c.specialties.charioteer: no troop of c has this role"])
        roles = {**LINE_TROOPS, "a_charioteer": {"weight": "medium", "function": "charioteer"}}
        cultures = {**LINE_CULTURES, "a_charioteer": "c"}
        self.assertEqual(self.problems({"c": {"specialties": {"charioteer": "rare"}}}, roles, cultures), [])
        self.assertEqual(self.problems({"c": {"specialties": {"machinery": "rare"}}}, roles, cultures),
                         ["cultures.c.specialties.machinery: no troop of c has this role"])

    def test_a_hero_function_has_no_specialty(self):
        for name in ("commander", "captain"):
            with self.subTest(name=name):
                problems = self.problems({"c": {"specialties": {name: "rare"}}})
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("hero", problems[0])

    def test_a_tier_that_is_no_key_of_specialty_tiers_is_a_problem(self):
        for tier in ("epic", "none", 1.3):
            with self.subTest(tier=tier):
                problems = self.problems({"c": {"specialties": {"line": tier}}})
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("specialtyTiers", problems[0])

    def test_a_role_named_under_functions_or_weights_and_under_specialties_is_a_problem(self):
        both_function = self.problems({"c": {"functions": {"line": 1.2}, "specialties": {"line": "rare"}}})
        both_weight = self.problems({"c": {"weights": {"heavy": 1.2}, "specialties": {"heavy": "rare"}}})
        self.assertEqual(len(both_function), 1, both_function)
        self.assertIn("functions", both_function[0])
        self.assertEqual(len(both_weight), 1, both_weight)
        self.assertIn("weights", both_weight[0])

    def test_a_specialty_that_reaches_no_troop_of_the_culture_or_its_pair_is_a_problem(self):
        problems = self.problems({"c": {"specialties": {"shieldbearer": "rare", "colossal": "rare"}},
                                  "c_raiders": {"specialties": {"shieldbearer": "rare", "colossal": "rare"}}},
                                 parents={"c_raiders": "c"})
        self.assertEqual(sorted(problems), [
            "cultures.c.specialties.colossal: no troop of c or c_raiders has this role",
            "cultures.c.specialties.shieldbearer: no troop of c or c_raiders has this role",
            "cultures.c_raiders.specialties.colossal: no troop of c or c_raiders has this role",
            "cultures.c_raiders.specialties.shieldbearer: no troop of c or c_raiders has this role"])

    def test_a_troop_of_the_bandit_pair_counts_for_its_parent_and_the_other_way(self):
        both = {"specialties": {"bowman": "rare", "line": "rare"}}
        self.assertEqual(self.problems({"c": both, "c_raiders": dict(both)}, parents={"c_raiders": "c"}), [])
        alone = self.problems({"c": both})
        self.assertEqual(alone, ["cultures.c.specialties.bowman: no troop of c has this role"])

    def test_a_bandit_culture_carries_the_same_specialties_as_its_parent(self):
        parent = {"specialties": {"line": "legendary"}}
        differs = self.problems({"c": parent, "c_raiders": {"specialties": {"line": "rare"}}}, parents={"c_raiders": "c"})
        missing = self.problems({"c": parent}, parents={"c_raiders": "c"})
        extra = self.problems({"c": {}, "c_raiders": {"specialties": {"bowman": "rare"}}}, parents={"c_raiders": "c"})
        for problems in (differs, missing, extra):
            self.assertEqual(len(problems), 1, problems)
            self.assertIn("cultures.c_raiders.specialties", problems[0])
            self.assertIn("parent c", problems[0])
        self.assertEqual(self.problems({"c": {}, "c_raiders": {}}, parents={"c_raiders": "c"}), [])

    def test_a_note_key_on_one_side_of_a_bandit_pair_is_no_difference(self):
        parent = {"specialties": {"_why": "the lead's word", "line": "legendary"}}
        bandit = {"specialties": {"line": "legendary"}}
        self.assertEqual(self.problems({"c": parent, "c_raiders": bandit}, parents={"c_raiders": "c"}), [],
                         "the game skips a note key, so the two members are the same")

    def test_with_no_roles_to_count_only_the_reach_check_is_left_out(self):
        problems = tr.specialty_problems(specialty_hand({"c": {"specialties": {"shieldbearer": "rare", "juggler": "rare"}}}),
                                         None, LINE_CULTURES, {})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("juggler", problems[0])

    def tier_problems(self, tiers):
        hand = {"specialtyTiers": tiers, "cultures": {"c": {"specialties": {"line": "rare"}}}}
        return tr.specialty_problems(hand, LINE_TROOPS, LINE_CULTURES, {})

    def test_specialty_tiers_with_factors_from_1_to_3_and_a_note_are_no_problem(self):
        self.assertEqual(self.tier_problems({"_note": "x", "rare": 1, "legendary": 3}), [])

    def test_a_tier_factor_that_is_out_of_range_or_no_number_is_one_problem(self):
        for factor in (9, 0.5, "1.3", True, None, float("nan"), float("inf")):
            with self.subTest(factor=factor):
                problems = self.tier_problems({"rare": 1.3, "legendary": factor})
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("specialtyTiers.legendary", problems[0])
                self.assertIn("from 1 to 3", problems[0])

    def test_a_tier_name_the_game_does_not_know_is_one_problem(self):
        problems = self.tier_problems({"rare": 1.3, "epic": 2})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("specialtyTiers.epic", problems[0])
        self.assertIn("uncommon, rare, legendary or unique", problems[0])

    def test_a_specialty_tiers_block_that_is_no_table_is_one_problem_not_a_crash(self):
        for block in ([1.3, 1.5], "rare", 3):
            with self.subTest(block=block):
                problems = tr.specialty_problems({"specialtyTiers": block, "cultures": {}}, LINE_TROOPS, LINE_CULTURES, {})
                self.assertEqual(problems, ["specialtyTiers: needs a table of tier names to factors"])

    def test_a_culture_that_names_a_tier_whose_factor_is_bad_is_a_problem_too(self):
        problems = self.tier_problems({"rare": 9})
        self.assertEqual(len(problems), 2, problems)
        self.assertTrue(any("cultures.c.specialties.line" in p for p in problems), "the game drops the member whose tier did not load")

    def test_a_cultures_block_that_is_no_table_is_one_problem_not_a_crash(self):
        for block in (["c"], "c", 3):
            with self.subTest(block=block):
                hand = {"specialtyTiers": dict(TIERS), "cultures": block}
                self.assertEqual(tr.specialty_problems(hand, LINE_TROOPS, LINE_CULTURES, {}), ["cultures: needs a table of culture ids to rows"])
                self.assertEqual(tr.repo_specialty_problems(self.tmp, hand, LINE_TROOPS), ["cultures: needs a table of culture ids to rows"])

    def test_a_bad_tier_table_is_a_problem_even_when_no_culture_has_specialties(self):
        hand = {"specialtyTiers": {"rare": 9}, "cultures": {"c": {"functions": {}}}}
        problems = tr.repo_specialty_problems(self.tmp, hand, LINE_TROOPS)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("specialtyTiers.rare", problems[0])
        self.assertEqual(tr.repo_specialty_problems(self.tmp, {"specialtyTiers": dict(TIERS), "cultures": {}}, LINE_TROOPS), [])

    def test_a_specialties_member_that_is_no_table_is_a_problem_not_a_crash(self):
        for member in (["line"], "line", 3):
            with self.subTest(member=member):
                problems = self.problems({"c": {"specialties": member}})
                self.assertEqual(problems, ["cultures.c.specialties: needs a table of role names to tiers"])

    def _tree(self, troops_body, cultures_xml):
        md = self.tmp / "md"
        md.mkdir()
        write_troops(md, troops_body)
        (md / "taom_spcultures.xml").write_text(f"<SPCultures>{cultures_xml}</SPCultures>", encoding="utf-8")
        return md

    @staticmethod
    def _troop(troop_id, culture):
        return f'<NPCCharacter id="{troop_id}" culture="Culture.{culture}"/>'

    def test_the_parent_of_a_bandit_culture_is_the_non_bandit_culture_with_most_roled_troops_in_its_files(self):
        body = "".join(self._troop(f"a_{i}", "a") for i in range(3)) + "".join(self._troop(f"b_{i}", "b") for i in range(4)) \
            + self._troop("raider", "a_raiders") + self._troop("other_bandit", "c_raiders") + self._troop("c_1", "c_raiders")
        md = self._tree(body, '<Culture id="a"/><Culture id="b"/><Culture id="a_raiders" is_bandit="true"/>'
                              '<Culture id="c_raiders" is_bandit="true"/><Culture id="lone_raiders" is_bandit="true"/>')
        cultures = tr.troop_cultures(md)
        self.assertEqual(cultures["raider"], "a_raiders")
        everyone = {troop_id: {} for troop_id in cultures}
        self.assertEqual(tr.bandit_parents(md, cultures, everyone), {"a_raiders": "b", "c_raiders": "b"})
        # b's troops have no role, so only a counts: the parent is read among the troops that have a role.
        roled = {troop_id: {} for troop_id in cultures if not troop_id.startswith("b_")}
        self.assertEqual(tr.bandit_parents(md, cultures, roled), {"a_raiders": "a", "c_raiders": "a"})

    def test_check_with_no_game_install_runs_the_specialty_checks_and_fails_on_a_problem(self):
        md = self._tree(self._troop("c_1", "c"), '<Culture id="c"/>')
        (md / "troop_roles").mkdir()
        (md / "troop_roles" / "troop_roles_generated.json").write_text(
            json.dumps({"troops": {"c_1": {"weight": "heavy", "function": "line"}}}), encoding="utf-8")
        hand = md / "troop_roles" / "troop_roles.json"
        no_install = str(self.tmp / "no_such_modules")

        def run(cultures):
            hand.write_text(json.dumps({"classifier": THRESHOLDS, **specialty_hand(cultures)}), encoding="utf-8")
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = tr.main(["--check", "--moduledata", str(md), "--game-modules", no_install])
            return code, out.getvalue()

        code, text = run({"c": {"specialties": {"shieldbearer": "rare"}}})
        self.assertEqual(code, 1, text)
        self.assertIn("PROBLEM cultures.c.specialties.shieldbearer", text)
        code, text = run({"c": {"specialties": {"line": "rare", "heavy": "legendary"}}})
        self.assertEqual(code, 2, text)
        self.assertNotIn("PROBLEM", text)

    def test_check_with_no_game_install_runs_the_mount_and_race_row_checks_too(self):
        md = self._tree(self._troop("c_1", "c"), '<Culture id="c"/>')
        (md / "troop_roles").mkdir()
        (md / "troop_roles" / "troop_roles_generated.json").write_text(
            json.dumps({"troops": {"c_1": {"weight": "heavy", "function": "line"}}}), encoding="utf-8")
        hand = md / "troop_roles" / "troop_roles.json"
        hand.write_text(json.dumps({"classifier": {**THRESHOLDS, "mountRoles": {"gone_chariot": {"function": "machinery"}}}}), encoding="utf-8")
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tr.main(["--check", "--moduledata", str(md), "--game-modules", str(self.tmp / "no_such_modules")])
        self.assertEqual(code, 1, out.getvalue())
        self.assertIn("PROBLEM classifier.mountRoles.gone_chariot: no character rides this item", out.getvalue())

    def test_the_repo_pairs_each_bandit_culture_with_its_parent_as_the_design_says(self):
        md = tr.MODULEDATA_DIR
        generated = json.loads((md / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        self.assertEqual(tr.bandit_parents(md, tr.troop_cultures(md), generated), {
            "dunland_raiders": "empire", "rhun_raiders": "khuzait", "harad_raiders": "aserai",
            "gundabad_raiders": "gundabad", "umbar_corsairs": "umbar", "gondor_soldiers": "gondor",
            "erebor_warriors": "erebor", "mirkwood_stalkers": "mirkwood"})

    def test_the_repo_specialties_pass_the_checks_against_the_generated_file(self):
        md = tr.MODULEDATA_DIR
        hand = tr.load_hand_file()
        self.assertTrue(any("specialties" in row for name, row in hand["cultures"].items() if not name.startswith("_")),
                        "an empty set of specialties would pass")
        generated = json.loads((md / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        self.assertEqual(tr.repo_specialty_problems(md, hand, generated), [])


MARK = {"might": {"meleePercent": 15, "missilePercent": 15}, "armorPiercing": {"share": 0.15}, "marksman": {"reloadPercent": 10}}
ASSASSIN_ROLES = {"c_1": {"weight": "medium", "function": "bowman"}, "c_2": {"weight": "heavy", "function": "line"},
                  "r_1": {"weight": "light", "function": "bowman"}, "troll": {"weight": "extra_heavy", "function": "beast"}}
ASSASSIN_RACES = {"c_1": None, "c_2": "orc", "r_1": None, "troll": "cave_troll"}
TROLL_CLASSIFIER = {"raceRoles": {"cave_troll": {"weight": "extra_heavy", "function": "beast"}}}


def assassin_hand(block, cultures=None):
    hand = {"classifier": dict(TROLL_CLASSIFIER), "specialtyTiers": dict(TIERS), "assassins": block}
    if cultures is not None:
        hand["cultures"] = cultures
    return hand


class AssassinCheckTests(unittest.TestCase):
    """The assassin checks of --check (#1670 slice 2): the block is a trait row and a list of troop ids, every id is a troop with a generated
    role, none is named twice, none is of a race under classifier.raceRoles, and an "assassin" specialty reaches a listed troop."""

    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.tmp = Path(self._dir.name)

    def problems(self, block, roles=ASSASSIN_ROLES, races=ASSASSIN_RACES):
        return tr.assassin_problems(assassin_hand(block), roles, races)

    def test_a_row_and_a_list_of_roled_troops_is_no_problem(self):
        self.assertEqual(self.problems({"_note": "x", "traits": MARK, "troops": ["c_1", "c_2"]}), [])

    def test_no_block_is_no_problem(self):
        self.assertEqual(tr.assassin_problems({"classifier": TROLL_CLASSIFIER}, ASSASSIN_ROLES, ASSASSIN_RACES), [])

    def test_a_null_block_is_no_block_as_the_game_reads_it(self):
        hand = {"classifier": TROLL_CLASSIFIER, "assassins": None}
        self.assertEqual(tr.assassin_problems(hand, ASSASSIN_ROLES, ASSASSIN_RACES), [])
        self.assertEqual(tr.repo_assassin_problems(self.tmp, hand, ASSASSIN_ROLES), [])

    def test_a_block_that_is_no_table_is_a_problem_not_a_crash(self):
        for block in (["c_1"], "c_1", 3):
            with self.subTest(block=block):
                self.assertEqual(self.problems(block), ["assassins: needs a table with a traits row and a troops list"])

    def test_a_member_the_block_does_not_know_is_a_problem(self):
        problems = self.problems({"traits": MARK, "troops": ["c_1"], "troop": ["c_2"]})
        self.assertEqual(problems, ["assassins.troop: not a member of the block (traits, rangedTraits, troops)"])

    def test_a_ranged_traits_row_is_no_problem_and_one_that_is_no_table_is_one(self):
        ranged = {"might": {"missilePercent": 15}, "marksman": {"reloadPercent": 10}}
        self.assertEqual(self.problems({"traits": MARK, "rangedTraits": ranged, "troops": ["c_1"]}), [])
        self.assertEqual(self.problems({"traits": MARK, "rangedTraits": None, "troops": ["c_1"]}), [], "a null row is no row, as the game reads it")
        for bad in ([15], "might", 3):
            with self.subTest(bad=bad):
                self.assertEqual(self.problems({"traits": MARK, "rangedTraits": bad, "troops": ["c_1"]}),
                                 ["assassins.rangedTraits: needs a trait row, as a function row is written"])

    def test_a_missing_or_bad_traits_row_is_a_problem(self):
        for block in ({"troops": ["c_1"]}, {"traits": None, "troops": ["c_1"]}, {"traits": [15], "troops": ["c_1"]}):
            with self.subTest(block=block):
                problems = self.problems(block)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("assassins.traits", problems[0])

    def test_a_missing_or_bad_troops_list_is_a_problem(self):
        for block in ({"traits": MARK}, {"traits": MARK, "troops": "c_1"}, {"traits": MARK, "troops": {"c_1": True}}):
            with self.subTest(block=block):
                problems = self.problems(block)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("assassins.troops", problems[0])

    def test_an_entry_that_is_no_troop_id_is_a_problem(self):
        for entry in ("", 3, None, ["c_1"]):
            with self.subTest(entry=entry):
                problems = self.problems({"traits": MARK, "troops": ["c_1", entry]})
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("assassins.troops[1]", problems[0])

    def test_an_id_with_no_generated_role_is_a_problem(self):
        problems = self.problems({"traits": MARK, "troops": ["c_1", "nobody"]})
        self.assertEqual(problems, ["assassins.troops: nobody has no role in troop_roles_generated.json"])

    def test_an_id_named_twice_is_a_problem_once(self):
        problems = self.problems({"traits": MARK, "troops": ["c_1", "c_2", "c_1", "c_1"]})
        self.assertEqual(problems, ["assassins.troops: c_1 is named more than once"])

    def test_a_troop_of_a_race_under_race_roles_is_a_problem(self):
        problems = self.problems({"traits": MARK, "troops": ["c_1", "troll"]})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("assassins.troops: troll is a cave_troll", problems[0])
        self.assertIn("classifier.raceRoles", problems[0])

    def test_a_race_with_a_row_under_races_only_is_no_problem(self):
        self.assertEqual(self.problems({"traits": MARK, "troops": ["c_2"]}), [], "an orc has a race row, not a race role")

    def test_with_no_roles_to_count_the_id_check_is_left_out_and_the_rest_runs(self):
        problems = tr.assassin_problems(assassin_hand({"traits": MARK, "troops": ["nobody", "troll", "troll"]}), None, ASSASSIN_RACES)
        self.assertEqual(sorted(problems), ["assassins.troops: troll is a cave_troll, a race under classifier.raceRoles (another feature owns its blows)",
                                            "assassins.troops: troll is named more than once"])

    def specialty(self, cultures, troops, parents=None):
        hand = assassin_hand({"traits": MARK, "troops": troops}, cultures)
        return tr.specialty_problems(hand, ASSASSIN_ROLES, {"c_1": "c", "c_2": "c", "r_1": "c_raiders"}, parents or {})

    def test_assassin_is_a_legal_specialty_role_name_when_a_listed_troop_of_the_culture_has_the_mark(self):
        self.assertEqual(self.specialty({"c": {"specialties": {"assassin": "legendary"}}}, ["c_1"]), [])

    def test_an_assassin_specialty_with_no_listed_troop_of_the_culture_or_its_pair_is_a_problem(self):
        problems = self.specialty({"c": {"specialties": {"assassin": "rare"}}}, ["r_1"])
        self.assertEqual(problems, ["cultures.c.specialties.assassin: no troop of c is on the assassins list"])
        pair = self.specialty({"c": {"specialties": {"assassin": "rare"}}, "c_raiders": {"specialties": {"assassin": "rare"}}},
                              ["r_1"], parents={"c_raiders": "c"})
        self.assertEqual(pair, [], "a listed troop of the bandit pair counts for its parent and the other way")

    def test_an_assassin_specialty_with_a_bad_tier_is_a_problem(self):
        problems = self.specialty({"c": {"specialties": {"assassin": "epic"}}}, ["c_1"])
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("specialtyTiers", problems[0])

    def test_check_with_no_game_install_runs_the_assassin_checks_and_fails_on_a_problem(self):
        md = self.tmp / "md"
        md.mkdir()
        write_troops(md, '<NPCCharacter id="c_1" culture="Culture.c"/><NPCCharacter id="troll" race="cave_troll" culture="Culture.c"/>')
        (md / "taom_spcultures.xml").write_text('<SPCultures><Culture id="c"/></SPCultures>', encoding="utf-8")
        (md / "troop_roles").mkdir()
        (md / "troop_roles" / "troop_roles_generated.json").write_text(json.dumps({"troops": {
            "c_1": {"weight": "medium", "function": "bowman"}, "troll": {"weight": "extra_heavy", "function": "beast"}}}), encoding="utf-8")
        hand = md / "troop_roles" / "troop_roles.json"
        no_install = str(self.tmp / "no_such_modules")

        def run(troops):
            hand.write_text(json.dumps({"classifier": {**THRESHOLDS, **TROLL_CLASSIFIER}, "specialtyTiers": TIERS,
                                        "assassins": {"traits": MARK, "troops": troops}}), encoding="utf-8")
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = tr.main(["--check", "--moduledata", str(md), "--game-modules", no_install])
            return code, out.getvalue()

        code, text = run(["c_1", "troll"])
        self.assertEqual(code, 1, text)
        self.assertIn("PROBLEM assassins.troops: troll is a cave_troll", text)
        code, text = run(["c_1"])
        self.assertEqual(code, 2, text)
        self.assertNotIn("PROBLEM", text)

    def test_the_repo_assassins_pass_the_checks_against_the_generated_file(self):
        md = tr.MODULEDATA_DIR
        hand = tr.load_hand_file()
        self.assertGreaterEqual(len(hand["assassins"]["troops"]), 70, "an empty list would pass")
        generated = json.loads((md / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        self.assertEqual(tr.repo_assassin_problems(md, hand, generated), [])

    def test_the_repo_names_no_troll_and_no_shaghana_troop_as_an_assassin(self):
        troops = set(tr.load_hand_file()["assassins"]["troops"])
        for troll in ("cave_troll", "hill_troll", "fow_cave_troll", "fow_hill_troll", "gundabad_mountain_troll"):
            self.assertNotIn(troll, troops)
        self.assertNotIn("harad_redserp_guard", troops, "design correction 4: Shaghana is Near Harad and has no assassin")


class FunctionAndTierNameTests(unittest.TestCase):
    def test_the_eight_new_functions_follow_the_thirteen_old_ones_and_charioteer_comes_last(self):
        self.assertEqual(len(tr.FUNCTIONS), 22)
        self.assertEqual(tr.FUNCTIONS[13:], ("beast_rider", "outrider", "mounted_skirmisher", "pike",
                                             "shieldbearer", "dual_wielder", "hybrid_archer", "longbowman", "charioteer"))
        self.assertNotIn("guard", tr.FUNCTIONS)
        self.assertNotIn("cataphract", tr.FUNCTIONS)

    def test_the_tiers_are_uncommon_rare_legendary_and_unique_and_specialist_is_gone(self):
        self.assertEqual(tr.TIER_NAMES, ("uncommon", "rare", "legendary", "unique"))
        hand = {"specialtyTiers": {"specialist": 1.3}, "cultures": {}}
        problems = tr.specialty_problems(hand, LINE_TROOPS, LINE_CULTURES, {})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("specialtyTiers.specialist", problems[0])


UNIQUE_TIERS = {**TIERS, "unique": 1.75}


class UniqueTroopCheckTests(unittest.TestCase):
    """The uniqueTroops block of --check (#1716): the unique tier loads, each id is a troop of the culture that keys it with a role, none twice."""

    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.tmp = Path(self._dir.name)

    def problems(self, block, tiers=UNIQUE_TIERS, roles=LINE_TROOPS, cultures=LINE_CULTURES):
        return tr.unique_troop_problems({"specialtyTiers": dict(tiers), "uniqueTroops": block}, roles, cultures)

    def test_a_culture_may_name_the_unique_tier_in_its_specialties(self):
        hand = {"specialtyTiers": dict(UNIQUE_TIERS), "cultures": {"c": {"specialties": {"line": "unique"}}}}
        self.assertEqual(tr.specialty_problems(hand, LINE_TROOPS, LINE_CULTURES, {}), [])

    def test_a_good_block_and_no_block_and_a_null_block_are_no_problem(self):
        self.assertEqual(self.problems({"c": ["c_1", "c_2"], "_note": "n"}), [])
        self.assertEqual(tr.unique_troop_problems({"specialtyTiers": dict(UNIQUE_TIERS)}, LINE_TROOPS, LINE_CULTURES), [])
        self.assertEqual(tr.unique_troop_problems({"specialtyTiers": dict(UNIQUE_TIERS), "uniqueTroops": None}, LINE_TROOPS, LINE_CULTURES), [])

    def test_a_block_without_the_unique_tier_is_one_problem(self):
        problems = self.problems({"c": ["c_1"]}, tiers=TIERS)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("unique tier", problems[0])

    def test_a_block_that_is_no_table_and_a_culture_that_is_no_list_are_problems_not_a_crash(self):
        self.assertEqual(self.problems(["c_1"]), ["uniqueTroops: needs a table of culture ids to lists of troop ids"])
        self.assertEqual(self.problems({"c": "c_1"}), ["uniqueTroops.c: needs a list of troop ids"])

    def test_an_id_that_is_no_string_or_is_blank_is_a_problem(self):
        for bad in (3, None, "", "  ", ["c_1"]):
            with self.subTest(bad=bad):
                problems = self.problems({"c": [bad]})
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("is not a troop id", problems[0])

    def test_an_id_named_twice_in_one_culture_or_in_two_is_a_problem(self):
        self.assertEqual(self.problems({"c": ["c_1", "c_1"]}), ["uniqueTroops.c[1]: c_1 is named twice"])
        self.assertEqual(self.problems({"c": ["c_1"], "c_raiders": ["c_1"]}), ["uniqueTroops.c_raiders[0]: c_1 is named twice"])

    def test_an_id_of_another_culture_is_a_problem(self):
        problems = self.problems({"c": ["r_1"]})
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("is a troop of 'c_raiders', not of c", problems[0])
        self.assertIn("is a troop of None", self.problems({"c": ["nobody"]}, roles=None)[0])

    def test_an_id_with_no_generated_role_is_a_problem_and_no_roles_leaves_that_check_out(self):
        cultures = {**LINE_CULTURES, "c_3": "c"}
        problems = self.problems({"c": ["c_3"]}, cultures=cultures)
        self.assertEqual(problems, ["uniqueTroops.c[0]: c_3 has no generated role"])
        self.assertEqual(self.problems({"c": ["c_3"]}, roles=None, cultures=cultures), [])

    def test_check_with_no_game_install_runs_the_unique_checks_and_fails_on_a_problem(self):
        md = self.tmp / "md"
        md.mkdir()
        write_troops(md, '<NPCCharacter id="c_1" culture="Culture.c"/>')
        (md / "taom_spcultures.xml").write_text('<SPCultures><Culture id="c"/></SPCultures>', encoding="utf-8")
        (md / "troop_roles").mkdir()
        (md / "troop_roles" / "troop_roles_generated.json").write_text(json.dumps({"troops": {
            "c_1": {"weight": "medium", "function": "line"}}}), encoding="utf-8")
        hand = md / "troop_roles" / "troop_roles.json"
        no_install = str(self.tmp / "no_such_modules")

        def run(block):
            hand.write_text(json.dumps({"classifier": THRESHOLDS, "specialtyTiers": UNIQUE_TIERS,
                                        "uniqueTroops": block}), encoding="utf-8")
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = tr.main(["--check", "--moduledata", str(md), "--game-modules", no_install])
            return code, out.getvalue()

        code, text = run({"c": ["c_1", "c_1"]})
        self.assertEqual(code, 1, text)
        self.assertIn("PROBLEM uniqueTroops.c[1]: c_1 is named twice", text)
        code, text = run({"c": ["c_1"]})
        self.assertEqual(code, 2, text)
        self.assertNotIn("PROBLEM", text)

    def test_the_shipped_block_is_clean(self):
        hand = tr.load_hand_file()
        self.assertEqual(tr.repo_unique_problems(tr.MODULEDATA_DIR, hand, tr.generated_on_disk(tr.MODULEDATA_DIR)), [])


HAND_ASSIGNED = ("pike", "shieldbearer", "dual_wielder", "hybrid_archer", "longbowman", "outrider",
                 "mounted_skirmisher")


class OverrideSanityTests(unittest.TestCase):
    """The sanity rule of each of the seven roles the maintainer assigns by hand (#1671 step S2): an override that
    names one is a problem unless the kit fits."""

    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.tmp = Path(self._dir.name)

    def problems(self, function, rows, group="Infantry", fixed=None):
        md = write_troops(self.tmp, npc("t_x", rows, group))
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {"t_x": {"function": function}}, (), fixed)
        return roles, problems

    def assert_fits(self, function, rows, group="Infantry"):
        roles, problems = self.problems(function, rows, group)
        self.assertEqual(problems, [], function)
        self.assertEqual(roles["t_x"]["function"], function)

    def assert_one_problem(self, function, rows, group="Infantry", fixed=None, text=None):
        _, problems = self.problems(function, rows, group, fixed)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("override t_x", problems[0])
        self.assertIn(function, problems[0])
        if text:
            self.assertIn(text, problems[0])

    SPEAR2 = [{"Item0": "spear", "Item1": "sword"}, {"Item0": "spear"}]
    SHIELD2 = [{"Item0": "sword", "Item1": "shield"}, {"Item0": "axe", "Item1": "shield"}]
    BOW2 = [{"Item0": "bow", "Item1": "arrows"}, {"Item0": "bow", "Item1": "arrows", "Item2": "sword"}]
    RIDE = [{"Item0": "sword", "Horse": "steed"}]

    def test_one_fitting_troop_for_each_function_is_no_problem(self):
        self.assert_fits("pike", self.SPEAR2)
        self.assert_fits("shieldbearer", self.SHIELD2)
        self.assert_fits("dual_wielder", [{"Item0": "sword", "Item1": "axe"}])
        self.assert_fits("hybrid_archer", [{"Item0": "bow", "Item1": "arrows"}, {"Item0": "xbow", "Item1": "bolts"}])
        self.assert_fits("longbowman", self.BOW2)
        self.assert_fits("outrider", self.RIDE, "Cavalry")
        self.assert_fits("mounted_skirmisher", [{"Item0": "javelin", "Horse": "steed"}], "Cavalry")

    def test_a_pike_needs_a_polearm_in_every_battle_set_and_no_horse(self):
        self.assert_one_problem("pike", [{"Item0": "spear"}, {"Item0": "sword"}], text="polearm")
        self.assert_one_problem("pike", [{"Item0": "spear", "Horse": "steed"}], text="rides")

    def test_a_shieldbearer_needs_a_shield_in_every_battle_set_and_no_horse(self):
        self.assert_one_problem("shieldbearer", [{"Item0": "sword", "Item1": "shield"}, {"Item0": "sword"}], text="shield")
        self.assert_one_problem("shieldbearer", [{"Item0": "sword", "Item1": "shield", "Horse": "steed"}], text="rides")

    def test_a_dual_wielder_needs_only_to_be_on_foot(self):
        self.assert_one_problem("dual_wielder", self.RIDE, "Cavalry", text="rides")
        self.assert_one_problem("dual_wielder", [{"Item0": "sword", "Horse": "steed"}], "Infantry", text="rides")

    def test_a_hybrid_archer_needs_a_launcher_in_every_battle_set_and_no_horse(self):
        self.assert_one_problem("hybrid_archer", [{"Item0": "bow", "Item1": "arrows"}, {"Item0": "sword"}], text="launcher")
        self.assert_one_problem("hybrid_archer", [{"Item0": "bow", "Item1": "arrows", "Horse": "steed"}], text="rides")

    def test_a_longbowman_needs_a_bow_in_every_battle_set_and_no_horse(self):
        self.assert_one_problem("longbowman", [{"Item0": "xbow", "Item1": "bolts"}], text="bow")
        self.assert_one_problem("longbowman", [{"Item0": "bow", "Item1": "arrows"}, {"Item0": "xbow", "Item1": "bolts"}], text="bow")
        self.assert_one_problem("longbowman", [{"Item0": "bow", "Item1": "arrows", "Horse": "steed"}], text="rides")

    def test_an_outrider_and_a_mounted_skirmisher_need_a_rider(self):
        for function, rows in (("outrider", [{"Item0": "sword"}]), ("mounted_skirmisher", [{"Item0": "javelin"}])):
            with self.subTest(function=function):
                self.assert_one_problem(function, rows, text="on foot")

    def test_a_troop_in_a_mounted_group_with_no_horse_item_still_rides(self):
        self.assert_fits("outrider", [{"Item0": "sword"}], "Cavalry")

    def test_a_mounted_skirmisher_needs_a_throwing_weapon_in_half_the_battle_sets_or_more(self):
        two = [{"Item0": "javelin", "Horse": "steed"}, {"Item0": "sword", "Horse": "steed"}]
        self.assert_fits("mounted_skirmisher", two, "Cavalry")
        three = two + [{"Item0": "sword", "Horse": "steed"}]
        self.assert_one_problem("mounted_skirmisher", three, "Cavalry", text="throwing")

    def test_a_troop_with_a_role_from_its_mount_or_its_race_takes_none_of_the_seven(self):
        for function in HAND_ASSIGNED:
            for given in ({"weight": "heavy", "function": "beast_rider"}, {"function": "beast_rider"}):
                with self.subTest(function=function, given=given):
                    self.assert_one_problem(function, self.RIDE, "Cavalry", fixed={"t_x": given}, text="mount or its race")

    def test_a_fixed_character_outside_the_troop_files_takes_none_of_the_seven_either(self):
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        for function in HAND_ASSIGNED:
            with self.subTest(function=function):
                _, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {"o_troll": {"function": function}}, (),
                                             {"o_troll": {"weight": "colossal", "function": "beast"}})
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("override o_troll", problems[0])

    def test_a_function_that_is_not_in_the_table_is_still_a_problem(self):
        _, problems = self.problems("wizard", [{"Item0": "sword"}])
        self.assertTrue(any("wizard" in p for p in problems))

    def test_an_override_naming_a_base_function_needs_no_kit_rule(self):
        for function in ("line", "shock"):
            with self.subTest(function=function):
                _, problems = self.problems(function, [{"Item0": "maul"}])
                self.assertEqual(problems, [])

    def test_a_beast_rider_or_machinery_override_is_refused_unless_the_mount_row_gives_that_function(self):
        for function in ("beast_rider", "machinery", "charioteer"):
            with self.subTest(function=function, case="no mount row"):
                self.assert_one_problem(function, [{"Item0": "maul"}], text="mount")
            with self.subTest(function=function, case="another function"):
                other = "machinery" if function in ("beast_rider", "charioteer") else "charioteer"
                self.assert_one_problem(function, self.RIDE, "Cavalry", fixed={"t_x": {"function": other}}, text="mount")
            with self.subTest(function=function, case="its own function"):
                roles, problems = self.problems(function, self.RIDE, "Cavalry", fixed={"t_x": {"function": function}})
                self.assertEqual(problems, [])
                self.assertEqual(roles["t_x"]["function"], function)

    def test_a_beast_override_is_refused_unless_a_race_or_a_mount_row_fixes_the_role(self):
        self.assert_one_problem("beast", [{"Item0": "maul"}], text="creature")
        self.assert_one_problem("beast", self.RIDE, "Cavalry", text="creature")
        for given in ({"function": "beast_rider"}, {"weight": "colossal", "function": "beast"}):
            with self.subTest(given=given):
                roles, problems = self.problems("beast", self.RIDE, "Cavalry", fixed={"t_x": given})
                self.assertEqual(problems, [])
                self.assertEqual(roles["t_x"]["function"], "beast")

    def test_a_beast_override_that_names_a_weight_is_accepted_on_any_troop(self):
        md = write_troops(self.tmp, npc("t_x", [{"Item0": "maul"}]))
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS,
                                         {"t_x": {"weight": "extra_heavy", "function": "beast"}}, ())
        self.assertEqual(problems, [])
        self.assertEqual(roles["t_x"], {"weight": "extra_heavy", "function": "beast"})

    def test_a_weighted_override_does_not_open_beast_rider_machinery_or_charioteer(self):
        md = write_troops(self.tmp, npc("t_x", [{"Item0": "maul"}]))
        for function in ("beast_rider", "machinery", "charioteer"):
            with self.subTest(function=function):
                _, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS,
                                             {"t_x": {"weight": "heavy", "function": function}}, ())
                self.assertEqual(len(problems), 1, problems)
                self.assertIn("mount", problems[0])

    def test_a_weaponless_creature_character_outside_the_troop_files_takes_the_beast_override(self):
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        write_character_file(md, "characters/husks.xml", npc("a_husk", [{"Horse": "spider"}], "Cavalry"))
        roles, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {"a_husk": {"weight": "medium", "function": "beast"}}, (),
                                         {"a_husk": {"function": "beast_rider"}})
        self.assertEqual(problems, [])
        self.assertEqual(roles["a_husk"], {"weight": "medium", "function": "beast"})

    def test_a_pike_needs_the_polearm_as_the_main_class_not_only_as_a_side_weapon(self):
        self.assert_one_problem("pike", [{"Item0": "sword", "Item1": "spear"}], text="main")
        self.assert_fits("pike", [{"Item0": "spear", "Item1": "sword"}])

    def test_the_four_non_shooting_hand_roles_refuse_a_kit_with_a_launcher_in_every_battle_set(self):
        bow_and = {"pike": [{"Item0": "spear", "Item1": "bow", "Item2": "arrows"}],
                   "shieldbearer": [{"Item0": "sword", "Item1": "shield", "Item2": "bow", "Item3": "arrows"}],
                   "dual_wielder": [{"Item0": "sword", "Item1": "axe", "Item2": "bow", "Item3": "arrows"}],
                   "outrider": [{"Item0": "sword", "Item1": "bow", "Item2": "arrows", "Horse": "steed"}]}
        for function, rows in bow_and.items():
            with self.subTest(function=function):
                self.assert_one_problem(function, rows, "Cavalry" if function == "outrider" else "Infantry",
                                        text="launcher")

    def test_the_non_shooting_roles_still_take_a_kit_with_a_spare_launcher_in_only_some_sets(self):
        self.assert_fits("shieldbearer", [{"Item0": "sword", "Item1": "shield", "Item2": "bow", "Item3": "arrows"},
                                          {"Item0": "sword", "Item1": "shield"}])

    def test_a_mounted_skirmisher_with_no_weapon_set_is_a_problem_not_a_pass(self):
        _, problems = self.problems("mounted_skirmisher", [{"Horse": "steed"}], "Cavalry")
        self.assertTrue(any("needs a throwing weapon" in p for p in problems), problems)


FILTER_TROOPS = {"c_bow": {"weight": "light", "function": "bowman"}, "c_long": {"weight": "light", "function": "longbowman"},
                 "c_long_2": {"weight": "medium", "function": "longbowman"}, "d_bow": {"weight": "light", "function": "bowman"},
                 "r_pike": {"weight": "medium", "function": "pike"}, "d_shield": {"weight": "heavy", "function": "shieldbearer"}}
FILTER_CULTURES = {"c_bow": "c", "c_long": "c", "c_long_2": "c", "d_bow": "d", "r_pike": "c_raiders", "d_shield": "d"}


def filter_hand(culture, *filters):
    return {"cultures": {culture: {"conditional": [{"when": {"light": "night"}, "functions": list(names),
                                                    "traits": {"might": {"missilePercent": 5}}} for names in filters]}}}


class OverrideShapeAndMessageTests(unittest.TestCase):
    """An override row of the wrong shape is a problem line and no crash, and two messages say what is true."""

    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.tmp = Path(self._dir.name)

    def test_an_override_row_that_is_not_a_table_is_one_problem_and_the_kit_is_read(self):
        for row in ("beast", None, ["line"]):
            with self.subTest(row=row):
                roles, problems = build(self.tmp, npc("t_x", [{"Item0": "axe"}]), {"t_x": row})
                self.assertEqual(problems, ["override t_x: needs a table that names a function, a weight or both"])
                self.assertIn("t_x", roles, "the kit gives the role when the row gives none")

    def test_an_override_for_a_character_of_a_roleless_file_says_where_the_character_is(self):
        md = write_troops(self.tmp, npc("t_x", [{"Item0": "axe"}]))
        write_character_file(md, "fords_of_war/fords_troops.xml", npc("fow_rider", [{"Item0": "axe"}], "Cavalry"))
        _, problems = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {"fow_rider": {"weight": "heavy"}, "nobody": {"weight": "heavy"}}, ())
        self.assertEqual(problems, ["override fow_rider: the character is in fords_of_war/, whose characters take no role",
                                    "override nobody: no troop file holds this troop"])

    def test_a_stale_line_names_the_data_and_not_the_kit(self):
        out = self.tmp / "gen.json"
        tr.write_generated(out, {"a": {"weight": "light", "function": "shock"}})
        stale = tr.check_generated(out, {"a": {"weight": "colossal", "function": "shock"}})
        self.assertEqual(len(stale), 1)
        self.assertIn("the data gives", stale[0])
        self.assertNotIn("the kit gives", stale[0])


class PairMemberCheckTests(unittest.TestCase):
    """A bandit culture takes its parent's morale row and banner aura as written, as it takes its specialties."""

    SWAY = {"casualtyLoss": 0.6, "leaderLoss": 15}
    AURA = [{"kind": "charge", "radius": 10, "value": 5}]

    def problems(self, parent, bandit):
        return tr.pair_member_problems({"cultures": {"c": parent, "c_raiders": bandit}}, {"c_raiders": "c"})

    def test_the_same_members_on_both_sides_are_no_problem(self):
        self.assertEqual(self.problems({"sway": self.SWAY, "bannerAura": self.AURA}, {"sway": dict(self.SWAY), "bannerAura": list(self.AURA)}), [])
        self.assertEqual(self.problems({}, {}), [])

    def test_a_member_that_differs_is_missing_or_is_extra_is_one_problem_that_names_it_and_the_parent(self):
        for member, value, other in (("sway", self.SWAY, {"casualtyLoss": 1.6, "leaderLoss": 15}), ("bannerAura", self.AURA, [])):
            for parent, bandit in (({member: value}, {member: other}), ({member: value}, {}), ({}, {member: value})):
                with self.subTest(member=member, parent=parent, bandit=bandit):
                    problems = self.problems(parent, bandit)
                    self.assertEqual(len(problems), 1, problems)
                    self.assertIn(f"cultures.c_raiders.{member}", problems[0])
                    self.assertIn("parent c", problems[0])

    def test_a_bandit_culture_with_no_row_is_a_problem_when_the_parent_has_the_member(self):
        problems = tr.pair_member_problems({"cultures": {"c": {"sway": self.SWAY}}}, {"c_raiders": "c"})
        self.assertEqual(len(problems), 1, problems)

    def test_a_block_of_the_wrong_shape_is_left_to_the_other_checks(self):
        for hand in ({}, {"cultures": []}, {"cultures": {"c": [], "c_raiders": "x"}}):
            with self.subTest(hand=hand):
                self.assertEqual(tr.pair_member_problems(hand, {"c_raiders": "c"}), [])

    def test_every_member_but_the_two_compared_elsewhere_must_match(self):
        cases = (("scale", 1.5, 1.2), ("functions", {"line": {"might": {"missilePercent": 5}}}, {}),
                 ("weights", {"heavy": {"might": {"missilePercent": 5}}}, {"heavy": {}}), ("invented", 1, 2))
        for member, value, other in cases:
            for parent, bandit in (({member: value}, {member: other}), ({member: value}, {}), ({}, {member: value})):
                with self.subTest(member=member, parent=parent, bandit=bandit):
                    problems = self.problems(parent, bandit)
                    self.assertEqual(len(problems), 1, problems)
                    self.assertIn(f"cultures.c_raiders.{member}", problems[0])
                    self.assertIn("parent c", problems[0])

    def test_the_two_members_other_checks_compare_and_the_note_keys_are_left_out_here(self):
        parent = {"specialties": {"line": "rare"}, "conditional": [{"functions": ["line"]}], "_note": "a"}
        self.assertEqual(self.problems(parent, {"_note": "b", "_other": 1}), [])

    def test_a_file_with_two_broken_pairs_reports_two_problems(self):
        hand = {"cultures": {"c": {"sway": self.SWAY}, "c_raiders": {}, "d": {"scale": 2}, "d_raiders": {"scale": 3}}}
        problems = tr.pair_member_problems(hand, {"c_raiders": "c", "d_raiders": "d"})
        self.assertEqual(len(problems), 2, problems)
        self.assertIn("cultures.c_raiders.sway", problems[0])
        self.assertIn("cultures.d_raiders.scale", problems[1])

    def _broken_pairs_tree(self, cultures):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        root = Path(tmp.name)
        md = root / "md"
        md.mkdir()
        write_troops(md, '<NPCCharacter id="c_1" culture="Culture.c"/><NPCCharacter id="c_r1" culture="Culture.c_raiders"/>')
        (md / "troops" / "troops_y.xml").write_text(
            '<NPCCharacters><NPCCharacter id="d_1" culture="Culture.d"/><NPCCharacter id="d_r1" culture="Culture.d_raiders"/>'
            "</NPCCharacters>", encoding="utf-8")
        (md / "taom_spcultures.xml").write_text(
            '<SPCultures><Culture id="c"/><Culture id="c_raiders" is_bandit="true"/><Culture id="d"/>'
            '<Culture id="d_raiders" is_bandit="true"/></SPCultures>', encoding="utf-8")
        (md / "troop_roles").mkdir()
        roles = {t: {"weight": "light", "function": "line"} for t in ("c_1", "c_r1", "d_1", "d_r1")}
        (md / "troop_roles" / tr.GENERATED_FILE).write_text(json.dumps({"troops": roles}), encoding="utf-8")
        (md / "troop_roles" / "troop_roles.json").write_text(
            json.dumps({"classifier": THRESHOLDS, "specialtyTiers": dict(TIERS), "cultures": cultures, "overrides": roles}),
            encoding="utf-8")
        return root, md

    def _run_check(self, md, modules):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tr.main(["--check", "--moduledata", str(md), "--game-modules", str(modules)])
        return code, out.getvalue()

    def test_the_check_command_fails_on_a_pair_that_differs_in_sway_alone(self):
        root, md = self._broken_pairs_tree({"c": {"sway": self.SWAY}, "c_raiders": {}})
        empty = root / "empty_modules"
        empty.mkdir()
        for modules in (empty, root / "no_such_modules"):
            with self.subTest(modules=modules.name):
                code, text = self._run_check(md, modules)
                self.assertEqual(code, 1, text)
                self.assertIn("PROBLEM cultures.c_raiders.sway: a bandit culture carries the sway of its parent c", text)

    def test_the_check_command_reports_each_of_two_broken_pairs(self):
        root, md = self._broken_pairs_tree({"c": {"sway": self.SWAY}, "c_raiders": {}, "d": {"scale": 2}, "d_raiders": {"scale": 3}})
        code, text = self._run_check(md, root / "no_such_modules")
        self.assertEqual(code, 1, text)
        self.assertIn("PROBLEM cultures.c_raiders.sway", text)
        self.assertIn("PROBLEM cultures.d_raiders.scale", text)

    def test_the_repo_specialty_check_still_reports_a_broken_pair_when_the_roles_file_is_missing(self):
        _, md = self._broken_pairs_tree({"c": {"sway": self.SWAY}, "c_raiders": {}})
        hand = json.loads((md / "troop_roles" / "troop_roles.json").read_text(encoding="utf-8"))
        problems = tr.repo_specialty_problems(md, hand, None)
        self.assertTrue(any("cultures.c_raiders.sway" in p for p in problems), problems)

    def test_the_repo_pairs_carry_the_same_members(self):
        md = tr.MODULEDATA_DIR
        hand = tr.load_hand_file()
        generated = json.loads((md / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        parents = tr.bandit_parents(md, tr.troop_cultures(md), generated)
        self.assertGreaterEqual(len(parents), 8, "no pair found would pass")
        self.assertEqual(tr.pair_member_problems(hand, parents), [])
        hand["cultures"]["erebor_warriors"].pop("sway")
        self.assertIn("cultures.erebor_warriors.sway", "\n".join(tr.repo_specialty_problems(md, hand, generated)))


class ConditionalFilterCheckTests(unittest.TestCase):
    """The conditional filter check of --check (#1671): a culture's conditional row that names a function reaches the
    troops of the functions specialised from it, or the troops lose the row with no sign."""

    def problems(self, hand, parents=None):
        return tr.conditional_filter_problems(hand, FILTER_TROOPS, FILTER_CULTURES, parents or {})

    def filter_problems(self, hand, parents):
        return [p for p in self.problems(hand, parents) if ".functions names " in p]

    def test_an_entry_that_lists_its_troops_misses_nobody_by_his_function(self):
        hand = filter_hand("c", ["bowman"])
        self.assertEqual(len(self.filter_problems(hand, {})), 1)
        hand["cultures"]["c"]["conditional"][0]["troops"] = ["c_bow"]
        self.assertEqual(self.filter_problems(hand, {}), [])

    def test_a_troop_of_a_specialised_function_left_out_of_a_filter_that_names_its_source_is_a_problem(self):
        problems = self.problems(filter_hand("c", ["bowman", "crossbowman"]))
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("cultures.c.conditional[0].functions names bowman and not longbowman", problems[0])
        self.assertTrue(problems[0].endswith("longbowman troops of c that miss the row: 2"), problems[0])

    def test_a_filter_that_names_the_specialised_function_is_no_problem(self):
        self.assertEqual(self.problems(filter_hand("c", ["bowman", "longbowman"])), [])

    def test_a_culture_with_no_troop_of_the_specialised_function_is_no_problem(self):
        self.assertEqual(self.problems(filter_hand("d", ["bowman"])), [])

    def test_a_filter_that_names_no_source_of_the_function_is_no_problem(self):
        self.assertEqual(self.problems(filter_hand("d", ["shock", "berserker"])), [],
                         "a shieldbearer comes from line or spear: a row for shock troops does not have to name it")

    def test_a_row_with_no_filter_reaches_every_troop_and_is_no_problem(self):
        hand = {"cultures": {"c": {"conditional": [{"when": {"ground": "forest"}, "traits": {"might": {"meleePercent": 8}}}]}}}
        self.assertEqual(self.problems(hand), [])

    def test_a_troop_of_the_bandit_pair_counts_for_its_parent_and_the_other_way(self):
        parents = {"c_raiders": "c"}
        self.assertEqual(self.problems(filter_hand("c", ["spear"])), [], "no troop of c alone is a pike")
        of_parent = self.filter_problems(filter_hand("c", ["spear"]), parents)
        self.assertEqual(len(of_parent), 1, of_parent)
        self.assertIn("names spear and not pike", of_parent[0])
        of_bandit = self.filter_problems(filter_hand("c_raiders", ["bowman"]), parents)
        self.assertEqual(len(of_bandit), 1, of_bandit)
        self.assertIn("cultures.c_raiders.conditional[0].functions names bowman and not longbowman", of_bandit[0])

    def test_a_bandit_culture_carries_the_conditional_entries_of_its_parent(self):
        entry = {"when": {"light": "night"}, "functions": ["bowman", "longbowman"], "traits": {"might": {"missilePercent": 5}}}
        other = {"when": {"ground": "forest"}, "traits": {"might": {"meleePercent": 8}}}
        parents = {"d_raiders": "d"}
        same = {"cultures": {"d": {"conditional": [entry, other]}, "d_raiders": {"conditional": [dict(entry), dict(other)]}}}
        self.assertEqual(self.problems(same, parents), [])
        text = "cultures.d_raiders.conditional: a bandit culture carries the conditional entries of its parent d "
        cases = (({"conditional": [other]}, "(2 entries in d, 1 here; first difference at [0])"),
                 ({}, "(2 entries in d, 0 here; first difference at [0])"),
                 ({"conditional": None}, "(2 entries in d, 0 here; first difference at [0])"),
                 ({"conditional": [entry]}, "(2 entries in d, 1 here; first difference at [1])"),
                 ({"conditional": [other, entry]}, "(2 entries in d, 2 here; first difference at [0])"),
                 ({"conditional": [entry, dict(other, _note="the game refuses an entry with a note key")]},
                  "(2 entries in d, 2 here; first difference at [1])"))
        for bandit_row, detail in cases:
            with self.subTest(bandit_row=bandit_row):
                problems = self.problems({"cultures": {"d": {"conditional": [entry, other]}, "d_raiders": bandit_row}}, parents)
                self.assertEqual(problems, [text + detail])
        self.assertEqual(self.problems({"cultures": {"d": {}, "d_raiders": {}}}, parents), [], "none on both sides")
        self.assertEqual(self.problems({"cultures": {"d": {"conditional": None}, "d_raiders": {}}}, parents), [], "null and missing are both none")
        self.assertEqual(self.problems({"cultures": {"d": {"conditional": [other]}}}, {"gone_raiders": "d"}),
                         ["cultures.gone_raiders.conditional: a bandit culture carries the conditional entries of its parent d "
                          "(1 entries in d, 0 here; first difference at [0])"])

    def test_a_hand_file_with_unfiltered_entries_only_is_still_held_to_the_bandit_rule(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        md = Path(tmp.name)
        body = "".join(ET.tostring(troop([{"Item0": "axe"}], "Infantry", troop_id), encoding="unicode").replace(
            "<NPCCharacter ", f'<NPCCharacter culture="Culture.{culture}" ') for troop_id, culture in (("d_1", "d"), ("d_2", "d"), ("r_1", "d_raiders")))
        write_troops(md, body)
        (md / "taom_spcultures.xml").write_text('<SPCultures><Culture id="d"/><Culture id="d_raiders" is_bandit="true"/></SPCultures>', encoding="utf-8")
        other = {"when": {"ground": "forest"}, "traits": {"might": {"meleePercent": 8}}}
        hand = {"cultures": {"d": {"conditional": [other]}, "d_raiders": {}}}
        roles = {t: {"weight": "medium", "function": "line"} for t in ("d_1", "d_2", "r_1")}
        problems = tr.repo_specialty_problems(md, hand, roles)
        self.assertEqual(len(problems), 1, problems)
        self.assertIn("cultures.d_raiders.conditional: a bandit culture carries the conditional entries of its parent d", problems[0])

    def test_each_row_is_its_own_problem(self):
        problems = self.problems(filter_hand("c", ["bowman"], ["line", "bowman"]))
        self.assertEqual([p.split(".functions")[0] for p in problems], ["cultures.c.conditional[0]", "cultures.c.conditional[1]"])

    def test_a_block_of_the_wrong_shape_is_left_to_the_other_checks(self):
        for hand in ({}, {"cultures": []}, {"cultures": {"c": []}}, {"cultures": {"c": {"conditional": "x"}}},
                     {"cultures": {"c": {"conditional": [[], {"functions": "bowman"}]}}}):
            with self.subTest(hand=hand):
                self.assertEqual(self.problems(hand), [])

    def test_every_source_and_every_specialised_function_is_a_real_function(self):
        for special, sources in tr.FUNCTION_SOURCES.items():
            self.assertIn(special, tr.FOOT_ROLES + tr.RIDER_ROLES)
            for source in sources:
                self.assertIn(source, tr.FUNCTIONS)
                self.assertNotIn(source, tr.FUNCTION_SOURCES, "a source is a function a kit gives")

    def test_the_repo_conditional_filters_leave_out_no_specialised_troop(self):
        md = tr.MODULEDATA_DIR
        hand = tr.load_hand_file()
        generated = json.loads((md / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        cultures = tr.troop_cultures(md)
        filtered = [e for name, row in hand["cultures"].items() if not name.startswith("_")
                    for e in row.get("conditional", []) if "functions" in e]
        self.assertGreater(len(filtered), 10, "a hand file with no filtered row would pass")
        self.assertEqual(tr.conditional_filter_problems(hand, generated, cultures, tr.bandit_parents(md, cultures, generated)), [])

    def test_a_troops_filter_names_real_troops_of_the_culture_or_its_bandit_pair_and_none_twice(self):
        entry = {"when": {"ground": "forest"}, "troops": ["c_bow", "c_long"], "traits": {"resist": {"missilePercent": 20}}}
        parents = {"c_raiders": "c"}
        self.assertEqual(self.problems({"cultures": {"c": {"conditional": [entry]}, "c_raiders": {"conditional": [dict(entry)]}}}, parents), [])
        bad_cases = (
            (["c_bow", "c_bow"], "named twice"),
            (["nobody"], "has no generated role"),
            (["d_bow"], "is a troop of 'd', not of c"),
            ([""], "is not a troop id"),
            ([], "needs a non-empty list of troop ids"),
        )
        for troops, text in bad_cases:
            with self.subTest(troops=troops):
                hand = {"cultures": {"c": {"conditional": [{"when": {"ground": "forest"}, "troops": troops, "traits": {"resist": {"missilePercent": 20}}}]}}}
                problems = self.problems(hand)
                self.assertEqual(len(problems), 1, problems)
                self.assertIn(text, problems[0])

    def test_the_check_command_prints_the_problem_and_exits_1_with_no_game_install(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        md = write_troops(Path(tmp.name), "")
        body = ET.tostring(troop([{"Item0": "bow"}], "Ranged", "c_long"), encoding="unicode").replace("<NPCCharacter ", '<NPCCharacter culture="Culture.c" ')
        write_troops(md, body)
        (md / "troop_roles").mkdir()
        hand = dict(filter_hand("c", ["bowman"]), classifier=THRESHOLDS, races={}, overrides={})
        (md / "troop_roles" / "troop_roles.json").write_text(json.dumps(hand), encoding="utf-8")
        (md / "troop_roles" / tr.GENERATED_FILE).write_text(json.dumps({"troops": {"c_long": {"weight": "light", "function": "longbowman"}}}), encoding="utf-8")
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tr.main(["--check", "--moduledata", str(md), "--game-modules", str(Path(tmp.name) / "no_such_modules")])
        self.assertEqual(code, 1, out.getvalue())
        self.assertIn("PROBLEM cultures.c.conditional[0].functions names bowman and not longbowman", out.getvalue())


class ParseOnceTests(unittest.TestCase):
    """PY7: a run parses each XML file once, and a file that changes or does not parse is not served from the cache."""

    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.tmp = Path(self._dir.name)

    def test_the_troop_files_and_the_character_files_share_one_parse_for_a_file(self):
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        first = next(n for _, n in tr.troop_elements(md))
        second = next(n for _, n in tr.troop_elements(md))
        third = next(n for n in tr.character_elements(md))
        self.assertIs(first, second)
        self.assertIs(first, third)

    def test_a_file_that_changes_is_read_again(self):
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        self.assertEqual([n.get("id") for _, n in tr.troop_elements(md)], ["a_snaga"])
        write_troops(md, npc("b_snaga_with_a_longer_id", [{"Item0": "maul"}]))
        self.assertEqual([n.get("id") for _, n in tr.troop_elements(md)], ["b_snaga_with_a_longer_id"])

    def test_a_file_rewritten_with_the_same_size_and_the_same_time_is_read_again(self):
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        path = md / "troops" / "troops_x.xml"
        before = os.stat(path)
        self.assertEqual([n.get("id") for _, n in tr.troop_elements(md)], ["a_snaga"])
        write_troops(md, npc("b_snaga", [{"Item0": "maul"}]))
        os.utime(path, ns=(before.st_atime_ns, before.st_mtime_ns))
        after = os.stat(path)
        self.assertEqual((after.st_size, after.st_mtime_ns), (before.st_size, before.st_mtime_ns), "the case under test")
        self.assertEqual([n.get("id") for _, n in tr.troop_elements(md)], ["b_snaga"])

    def test_a_character_file_that_does_not_parse_is_skipped_and_never_cached(self):
        md = write_troops(self.tmp, npc("a_snaga", [{"Item0": "maul"}]))
        broken = md / "characters" / "broken.xml"
        broken.parent.mkdir()
        broken.write_text("<NPCCharacters><NPCCharacter", encoding="utf-8")
        self.assertEqual([n.get("id") for n in tr.character_elements(md)], ["a_snaga"])
        self.assertEqual([n.get("id") for n in tr.character_elements(md)], ["a_snaga"])
        broken.write_text('<NPCCharacters><NPCCharacter id="b_fixed"/></NPCCharacters>', encoding="utf-8")
        self.assertEqual(sorted(n.get("id") for n in tr.character_elements(md)), ["a_snaga", "b_fixed"])

    def test_a_troop_file_that_does_not_parse_still_raises(self):
        md = write_troops(self.tmp, "<NPCCharacter")
        with self.assertRaises(ET.ParseError):
            list(tr.troop_elements(md))


class VariantTests(unittest.TestCase):
    """The variants of a function (#1691): classifier.variants gives a troop the names, the generated row carries them, variant_problems checks the two blocks."""

    RULES = {"shieldbearer": {"elite": {"tierFrom": 7}, "spear": {"mainWeapon": "Polearm"}}, "shock_cavalry": {"heavy": {"weight": "heavy"}}}
    SHIELD = [{"Item0": "sword", "Item1": "shield"}]
    SHIELD_AND_SIDE_SPEAR = [{"Item0": "sword", "Item1": "shield", "Item2": "spear"}]
    SPEAR_AND_SHIELD = [{"Item0": "spear", "Item1": "shield"}]
    LANCER = [{"Item0": "spear", "Horse": "steed", "Head": "helm", "Body": "plate"}]
    RAGS_RIDER = [{"Item0": "spear", "Horse": "steed", "Body": "rags"}]

    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.tmp = Path(self._dir.name)

    def row(self, function, rows, level=21, group="Infantry", override=None, rules=None):
        body = npc("t_x", rows, group).replace('level="21"', f'level="{level}"')
        md = write_troops(self.tmp, body)
        thresholds = dict(THRESHOLDS, variants=self.RULES if rules is None else rules)
        found, problems = tr.build_roles(md, CLASSES, ARMOUR, thresholds, {"t_x": dict({"function": function}, **(override or {}))})
        return found["t_x"], problems

    def test_the_spear_variant_follows_the_main_weapon_and_not_a_side_polearm(self):
        self.assertEqual(self.row("shieldbearer", self.SPEAR_AND_SHIELD)[0].get("variants"), ["spear"])
        self.assertNotIn("variants", self.row("shieldbearer", self.SHIELD_AND_SIDE_SPEAR)[0])

    def test_the_elite_variant_starts_at_engine_tier_seven(self):
        self.assertNotIn("variants", self.row("shieldbearer", self.SHIELD, level=31)[0], "level 31 is tier 6")
        self.assertEqual(self.row("shieldbearer", self.SHIELD, level=36)[0]["variants"], ["elite"], "level 36 is tier 7")

    def test_check_generated_names_a_missing_a_stray_and_a_reordered_variant(self):
        out = self.tmp / "gen.json"
        want = {"a": {"weight": "heavy", "function": "shieldbearer", "variants": ["elite", "spear"]}}
        for have in (["elite"], ["elite", "spear", "x"], ["spear", "elite"], None):
            with self.subTest(variants=have):
                tr.write_generated(out, {"a": {"weight": "heavy", "function": "shieldbearer", **({"variants": have} if have else {})}})
                stale = tr.check_generated(out, want)
                self.assertEqual(len(stale), 1, stale)
                self.assertTrue(stale[0].startswith("a:"), stale)
        tr.write_generated(out, want)
        self.assertEqual(tr.check_generated(out, want), [])

    def test_two_variants_are_listed_by_name(self):
        self.assertEqual(self.row("shieldbearer", self.SPEAR_AND_SHIELD, level=36)[0]["variants"], ["elite", "spear"])

    def test_the_heavy_variant_follows_the_final_weight_so_an_override_counts(self):
        self.assertEqual(self.row("shock_cavalry", self.LANCER, group="Cavalry")[0]["variants"], ["heavy"])
        light = self.row("shock_cavalry", self.RAGS_RIDER, group="Cavalry")[0]
        self.assertNotEqual(light["weight"], "heavy")
        self.assertNotIn("variants", light)
        forced = self.row("shock_cavalry", self.RAGS_RIDER, group="Cavalry", override={"weight": "heavy"})[0]
        self.assertEqual(forced["variants"], ["heavy"])

    def test_a_troop_no_rule_reaches_has_exactly_the_two_members(self):
        found, problems = self.row("shieldbearer", self.SHIELD)
        self.assertEqual(found, {"weight": "light", "function": "shieldbearer"})
        self.assertEqual(problems, [])

    def test_a_character_with_a_weighted_fixed_role_takes_no_variant(self):
        md = write_troops(self.tmp, npc("t_x", self.LANCER, "Cavalry"))
        fixed = {"t_x": {"weight": "heavy", "function": "shock_cavalry"}}
        found, _ = tr.build_roles(md, CLASSES, ARMOUR, dict(THRESHOLDS, variants=self.RULES), {}, (), fixed)
        self.assertEqual(found["t_x"], {"weight": "heavy", "function": "shock_cavalry"})

    def test_a_character_with_a_weighted_fixed_role_gets_shared_variants_and_beast_still_gets_none(self):
        md = write_troops(self.tmp,
                          npc("t_ele", self.LANCER, "Cavalry").replace('level="21"', 'level="51"')
                          + npc("t_troll", self.LANCER, "Infantry").replace('level="21"', 'level="51"'))
        fixed = {"t_ele": {"weight": "extra_heavy", "function": "beast_rider"},
                 "t_troll": {"weight": "extra_heavy", "function": "beast"}}
        thresholds = dict(THRESHOLDS, everyFunctionVariants={"steadfast": {"tierFrom": 7}, "unshaken": {"tierFrom": 9}})
        found, problems = tr.build_roles(md, CLASSES, ARMOUR, thresholds, {}, (), fixed)
        self.assertEqual(problems, [])
        self.assertEqual(found["t_ele"], {"weight": "extra_heavy", "function": "beast_rider", "variants": ["unshaken"]})
        self.assertEqual(found["t_troll"], {"weight": "extra_heavy", "function": "beast"})

    def test_a_weaponless_character_of_a_function_with_no_rules_raises_nothing(self):
        found, problems = self.row("line", [{"Head": "helm"}], override={"weight": "medium"})
        self.assertEqual(found, {"weight": "medium", "function": "line"})
        self.assertEqual(problems, [])

    def test_no_variants_block_means_no_variants(self):
        md = write_troops(self.tmp, npc("t_x", self.SPEAR_AND_SHIELD))
        found, _ = tr.build_roles(md, CLASSES, ARMOUR, THRESHOLDS, {"t_x": {"function": "shieldbearer"}})
        self.assertNotIn("variants", found["t_x"])

    def test_the_shipped_generated_file_has_the_variant_counts_of_the_design(self):
        generated = json.loads((tr.MODULEDATA_DIR / tr.ROLES_DIR / tr.GENERATED_FILE).read_text(encoding="utf-8"))["troops"]
        hand = tr.load_hand_file()
        shared = set((hand.get("everyFunction") or {}).get("variants", {}))
        counts, shared_counts = {}, {}
        for row in generated.values():
            for name in row.get("variants", []):
                if name in shared:
                    shared_counts[name] = shared_counts.get(name, 0) + 1
                else:
                    counts[(row["function"], name)] = counts.get((row["function"], name), 0) + 1
        self.assertEqual(counts, {("shieldbearer", "elite"): 41, ("shieldbearer", "spear"): 13, ("shock_cavalry", "heavy"): 31})
        self.assertEqual(shared_counts, {"steadfast": 177, "unshaken": 51, "venom_arrow": 16, "venom_blade": 28})
        self.assertEqual(tr.variant_problems(hand, generated), [])
        for rider in ("harad_elephant_rider", "harad_mumakil_rider", "fow_harad_elephant_rider", "fow_harad_mumakil_rider"):
            self.assertIn("unshaken", generated[rider].get("variants", []), rider)

    def test_a_character_whose_mount_gives_weight_and_function_gets_the_veteran_row_of_his_tier(self):
        md = write_troops(self.tmp, npc("t_rider", [{"Item0": "spear", "Head": "helm", "Body": "mail", "Horse": "Item.big_beast"}], "Cavalry"))
        tier = tr.rl.engine_tier(int(next(n.get("level") or 1 for _, n in tr.character_files(md) if n.get("id") == "t_rider")))
        for function, tier_from, expected in (("beast_rider", tier, ["steadfast"]), ("beast_rider", tier + 1, None), ("beast", tier, None)):
            rules = {**THRESHOLDS, "everyFunctionVariants": {"steadfast": {"tierFrom": tier_from}}}
            found, problems = tr.build_roles(md, CLASSES, ARMOUR, rules, {}, fixed={"t_rider": {"weight": "colossal", "function": function}})
            self.assertEqual(problems, [])
            self.assertEqual(found["t_rider"].get("variants"), expected, (function, tier_from))

    def test_shared_variants_pick_highest_tier_only_and_exclude_beast(self):
        shared = {"steadfast": {"tierFrom": 7}, "unshaken": {"tierFrom": 9}}
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 6), [])
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 7), ["steadfast"])
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 8), ["steadfast"])
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 9), ["unshaken"])
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 10), ["unshaken"])
        self.assertEqual(tr.shared_variants_of(shared, "beast", "extra_heavy", None, 10), [])

    def test_shared_variants_troops_member_matches_only_listed_ids_and_combines_with_tier(self):
        shared = {"steadfast": {"tierFrom": 7}, "unshaken": {"tierFrom": 9}, "venom_blade": {"troops": ["t_a", "t_b"]}}
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 5, "t_a"), ["venom_blade"])
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 9, "t_a"), ["unshaken", "venom_blade"])
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 5, "t_c"), [])
        self.assertEqual(tr.shared_variants_of(shared, "line", "medium", "OneHanded", 5), [])
        self.assertEqual(tr.shared_variants_of(shared, "beast", "extra_heavy", None, 10, "t_a"), [])

    def test_build_roles_assigns_shared_variant_alongside_function_variant_and_never_to_beast(self):
        thresholds = dict(THRESHOLDS, variants=self.RULES, everyFunctionVariants={"steadfast": {"tierFrom": 7}, "unshaken": {"tierFrom": 9}})
        levels = {"t6": 31, "t7": 36, "t9": 46, "b9": 46}
        md = write_troops(self.tmp, "".join(npc(name, self.SHIELD).replace('level="21"', f'level="{level}"') for name, level in levels.items()))
        overrides = {"t6": {"function": "shieldbearer"}, "t7": {"function": "shieldbearer"}, "t9": {"function": "shieldbearer"}, "b9": {"weight": "extra_heavy", "function": "beast"}}
        found, problems = tr.build_roles(md, CLASSES, ARMOUR, thresholds, overrides)
        self.assertEqual(problems, [])
        self.assertNotIn("variants", found["t6"])
        self.assertEqual(found["t7"]["variants"], ["elite", "steadfast"])
        self.assertEqual(found["t9"]["variants"], ["elite", "unshaken"])
        self.assertNotIn("variants", found["b9"])

    def test_variants_of_skips_notes_and_ignores_a_rule_that_is_no_table(self):
        rules = {"shieldbearer": {"_note": {"tierFrom": 1}, "a": "x", "b": {"tierFrom": "three"}, "c": {"tierFrom": 3}}}
        self.assertEqual(tr.variants_of(rules, "shieldbearer", "heavy", "OneHanded", 4), ["c"])
        self.assertEqual(tr.variants_of(rules, "line", "heavy", "OneHanded", 4), [])
        self.assertEqual(tr.variants_of(None, "line", "heavy", "OneHanded", 4), [])


def variant_hand(rules=None, tables=None):
    rules = json.loads(json.dumps(VariantTests.RULES if rules is None else rules))
    return {"classifier": {"variants": rules},
            "functions": {"shieldbearer": {"variants": {"elite": {}, "spear": {}}} if tables is None else tables.get("shieldbearer", {}),
                          "shock_cavalry": {"variants": {"heavy": {}}}}}


class VariantProblemTests(unittest.TestCase):
    ROLES = {"a": {"weight": "heavy", "function": "shieldbearer", "variants": ["elite"]},
             "b": {"weight": "heavy", "function": "shieldbearer", "variants": ["spear"]},
             "c": {"weight": "heavy", "function": "shock_cavalry", "variants": ["heavy"]}}

    def one(self, hand, roles=None, text="", count=1):
        problems = tr.variant_problems(hand, self.ROLES if roles is None else roles)
        self.assertEqual(len(problems), count, problems)
        self.assertIn(text, problems[0])

    def test_consistent_blocks_give_no_problem(self):
        self.assertEqual(tr.variant_problems(variant_hand(), self.ROLES), [])
        self.assertEqual(tr.variant_problems({"classifier": {}, "functions": {}}, {}), [])

    def test_a_rule_with_no_table_and_a_table_with_no_rule_are_each_a_problem(self):
        rules = {"shieldbearer": {"elite": {"tierFrom": 7}, "spear": {"mainWeapon": "Polearm"}, "extra": {"tierFrom": 2}},
                 "shock_cavalry": {"heavy": {"weight": "heavy"}}}
        self.one(variant_hand(rules), text="classifier.variants.shieldbearer.extra: functions.shieldbearer.variants has no such variant", count=2)
        tables = {"shieldbearer": {"variants": {"elite": {}, "spear": {}, "extra": {}}}}
        self.one(variant_hand(tables=tables), text="functions.shieldbearer.variants.extra: classifier.variants has no rule for it")

    def test_a_function_that_is_not_a_function_is_a_problem(self):
        hand = variant_hand()
        hand["classifier"]["variants"]["no_such"] = {"x": {"tierFrom": 2}}
        hand["functions"]["no_such"] = {"variants": {"x": {}}}
        self.one(hand, text="no_such is not one of", count=2)

    def test_each_rule_member_has_a_legal_value(self):
        for rule, text in (({}, "needs at least one of"), ("x", "needs at least one of"), ({"tierFrom": 0}, "tierFrom"), ({"tierFrom": 11}, "tierFrom"),
                           ({"tierFrom": 7.5}, "tierFrom"), ({"tierFrom": True}, "tierFrom"), ({"mainWeapon": "Sword"}, "mainWeapon"),
                           ({"weight": "huge"}, "weight"), ({"troops": []}, "troops"), ({"troops": "a"}, "troops"), ({"troops": ["a", "a"]}, "twice"), ({"colour": "red"}, "not a rule member")):
            rules = {"shieldbearer": {"elite": rule, "spear": {"mainWeapon": "Polearm"}}, "shock_cavalry": {"heavy": {"weight": "heavy"}}}
            self.one(variant_hand(rules), text=text)

    def test_a_variant_no_troop_gets_is_a_problem(self):
        roles = {k: v for k, v in self.ROLES.items() if k != "c"}
        self.one(variant_hand(), roles=roles, text="classifier.variants.shock_cavalry.heavy: no troop gets this variant")

    def test_a_role_naming_a_variant_its_function_lacks_is_a_problem(self):
        roles = dict(self.ROLES, d={"weight": "heavy", "function": "shieldbearer", "variants": ["gone"]})
        self.one(variant_hand(), roles=roles, text="d: variant gone is not one of the variants of shieldbearer")

    def test_a_function_whose_rules_are_no_table_is_a_problem(self):
        hand = variant_hand()
        hand["classifier"]["variants"]["line"] = []
        self.one(hand, text="classifier.variants.line: needs a table of variant rules")

    def test_a_generated_row_whose_variants_are_no_list_of_single_names_is_a_problem(self):
        for bad in (7, "elite", {"elite": 1}, ["elite", "elite"], ["elite", 7]):
            with self.subTest(variants=bad):
                roles = dict(self.ROLES, d={"weight": "heavy", "function": "shieldbearer", "variants": bad})
                self.one(variant_hand(), roles=roles, text="d: variants needs a list of names, each once")

    def test_a_variant_row_that_the_game_would_skip_is_a_problem(self):
        for bad in (None, 5, "x", {"conditional": []}, {"_note": "x"}):
            with self.subTest(row=bad):
                tables = {"shieldbearer": {"variants": {"elite": bad, "spear": {}}}}
                self.one(variant_hand(tables=tables), text="functions.shieldbearer.variants.elite: needs a trait row")

    def test_no_roles_leaves_out_the_two_counting_checks(self):
        self.assertEqual(tr.variant_problems(variant_hand(), None), [])

    def test_notes_are_not_variants(self):
        hand = variant_hand()
        hand["classifier"]["variants"]["_note"] = "text"
        hand["classifier"]["variants"]["shieldbearer"]["_why"] = "text"
        hand["functions"]["shieldbearer"]["variants"]["_why"] = {}
        self.assertEqual(tr.variant_problems(hand, self.ROLES), [])

    def test_a_variants_block_that_is_no_table_is_one_problem(self):
        self.one({"classifier": {"variants": []}, "functions": {}}, roles={}, text="classifier.variants")

    def test_every_function_variants_validation(self):
        hand = variant_hand()
        hand["classifier"]["everyFunctionVariants"] = {"steadfast": {"tierFrom": 7}, "unshaken": {"tierFrom": 9}}
        hand["everyFunction"] = {"variants": {"steadfast": {"resist": {"fearPercent": 25}}, "unshaken": {"resist": {"fearPercent": 50}}}}
        roles = dict(self.ROLES,
                     a={"weight": "heavy", "function": "shieldbearer", "variants": ["elite", "steadfast"]},
                     b={"weight": "heavy", "function": "shieldbearer", "variants": ["spear", "unshaken"]})
        self.assertEqual(tr.variant_problems(hand, roles), [])

        beast_roles = dict(roles, d={"weight": "extra_heavy", "function": "beast", "variants": ["unshaken"]})
        self.one(hand, roles=beast_roles, text="d: variant unshaken does not apply to beast")

        dup_tier = json.loads(json.dumps(hand))
        dup_tier["classifier"]["everyFunctionVariants"]["unshaken"] = {"tierFrom": 7}
        self.one(dup_tier, roles=roles, text="same tierFrom")

        collide = json.loads(json.dumps(hand))
        collide["classifier"]["everyFunctionVariants"]["elite"] = {"tierFrom": 6}
        collide["everyFunction"]["variants"]["elite"] = {}
        self.one(collide, roles=roles, text="collides with a function variant")

        missing_table = json.loads(json.dumps(hand))
        del missing_table["everyFunction"]["variants"]["unshaken"]
        self.one(missing_table, roles=roles, text="everyFunction.variants has no such variant", count=2)

        missing_rule = json.loads(json.dumps(hand))
        del missing_rule["classifier"]["everyFunctionVariants"]["unshaken"]
        self.one(missing_rule, roles=roles, text="classifier.everyFunctionVariants has no rule for it")

    def test_every_function_variants_troops_rule_problems(self):
        hand = variant_hand()
        hand["classifier"]["everyFunctionVariants"] = {"venom_blade": {"troops": ["a"]}}
        hand["everyFunction"] = {"variants": {"venom_blade": {"poisonBlade": {"damagePerSecond": 1.5, "seconds": 8}}}}
        roles = dict(self.ROLES,
                     a={"weight": "heavy", "function": "shieldbearer", "variants": ["elite", "venom_blade"]},
                     d={"weight": "extra_heavy", "function": "beast"})
        self.assertEqual(tr.variant_problems(hand, roles), [])

        unknown = json.loads(json.dumps(hand))
        unknown["classifier"]["everyFunctionVariants"]["venom_blade"] = {"troops": ["a", "nobody"]}
        self.one(unknown, roles=roles, text="nobody has no role")

        twice = json.loads(json.dumps(hand))
        twice["classifier"]["everyFunctionVariants"]["venom_blade"] = {"troops": ["a", "a"]}
        self.one(twice, roles=roles, text="a is named twice")

        empty = json.loads(json.dumps(hand))
        empty["classifier"]["everyFunctionVariants"]["venom_blade"] = {"troops": []}
        self.one(empty, roles=roles, text="non-empty list")

        beast = json.loads(json.dumps(hand))
        beast["classifier"]["everyFunctionVariants"]["venom_blade"] = {"troops": ["a", "d"]}
        self.one(beast, roles=roles, text="gets no shared variant")

        bad_item = json.loads(json.dumps(hand))
        bad_item["classifier"]["everyFunctionVariants"]["venom_blade"] = {"troops": ["a", ""]}
        self.one(bad_item, roles=roles, text="not a troop id")

        shut_out = json.loads(json.dumps(hand))
        shut_out["classifier"]["everyFunctionVariants"]["venom_blade"] = {"tierFrom": 8, "troops": ["a"]}
        without = dict(roles, a={"weight": "heavy", "function": "shieldbearer", "variants": ["elite"]}, e={"weight": "heavy", "function": "shieldbearer", "variants": ["venom_blade"]})
        self.one(shut_out, roles=without, text="a is listed, but another member of the rule shuts it out")

    def test_a_function_rule_that_lists_a_troop_of_another_function_is_named_though_the_troop_has_the_variant_from_its_own(self):
        hand = variant_hand()
        rules = hand["classifier"]["variants"]
        functions = hand["functions"]
        self.assertIn("shieldbearer", rules)
        rules["shieldbearer"]["twin"] = {"troops": ["a", "f"]}
        rules["line"] = {"twin": {"troops": ["f"]}}
        functions["shieldbearer"].setdefault("variants", {})["twin"] = {"might": {"meleePercent": 1}}
        functions.setdefault("line", {}).setdefault("variants", {})["twin"] = {"might": {"meleePercent": 1}}
        roles = dict(self.ROLES,
                     a={"weight": "heavy", "function": "shieldbearer", "variants": ["elite", "twin"]},
                     f={"weight": "heavy", "function": "line", "variants": ["twin"]})
        self.one(hand, roles=roles, text="classifier.variants.shieldbearer.twin.troops: f is listed, but its function")


if __name__ == "__main__":
    unittest.main()
