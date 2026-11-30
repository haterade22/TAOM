"""tools/weapon_kit_report.py: the per-kingdom read of what each troop opens with and carries (#1666)."""
import os
import sys
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))

import weapon_kit_report as wk  # noqa: E402

CLASSES = {"sword": "OneHanded", "spear": "Polearm", "pike": "Polearm", "great": "TwoHanded", "bow": "Bow",
           "arrows": "Arrows", "jav": "Throwing", "shield": "Shield"}
NO_SHIELD = frozenset({"pike"})   # a polearm whose primary usage is requires_no_shield


def read(sets, skills=None, blocked=NO_SHIELD):
    return wk.read_kit(sets, CLASSES, blocked, skills or {})


class CategoryTests(unittest.TestCase):
    def test_a_spearman_with_no_other_melee_weapon_is_polearm(self):
        self.assertEqual(read([{"Item0": "spear", "Item1": "shield"}]).category, "polearm")

    def test_a_spearman_with_a_sword_is_polearm_with_sidearm(self):
        kit = read([{"Item0": "spear", "Item1": "sword", "Item2": "shield"}])
        self.assertEqual((kit.category, kit.opens), ("polearm+sidearm", "Polearm"))

    def test_a_swordsman_with_a_spare_spear_is_melee_with_polearm(self):
        kit = read([{"Item0": "sword", "Item1": "spear", "Item2": "shield"}])
        self.assertEqual((kit.category, kit.opens), ("melee+polearm", "OneHanded"))

    def test_a_swordsman_without_a_polearm_is_melee(self):
        self.assertEqual(read([{"Item0": "great"}]).category, "melee")

    def test_an_archer_is_ranged_and_ammunition_is_not_a_carried_class(self):
        kit = read([{"Item0": "bow", "Item1": "arrows", "Item2": "sword"}])
        self.assertEqual((kit.category, kit.carried), ("ranged", ("OneHanded", "Bow")))

    def test_an_archer_with_a_polearm_is_ranged_with_polearm(self):
        self.assertEqual(read([{"Item0": "bow", "Item1": "arrows", "Item2": "spear"}]).category, "ranged+polearm")

    def test_a_javelin_in_item0_is_a_thrower(self):
        self.assertEqual(read([{"Item0": "jav", "Item1": "sword"}]).category, "thrower")

    def test_a_troop_with_no_weapon_is_unarmed(self):
        kit = read([{"Body": "armour"}])
        self.assertEqual((kit.category, kit.opens), ("unarmed", None))
        self.assertNotIn("NO_ITEM0_WEAPON", kit.flags)

    def test_a_troop_with_a_weapon_but_none_in_item0_is_not_unarmed(self):
        # fow_rohan_edoras_golden_hall_rider on 2026-11-29: nothing in Item0, a shield and a sword after it.
        kit = read([{"Item1": "shield", "Item2": "sword"}])
        self.assertEqual((kit.category, kit.opens, kit.carried), ("no-item0", None, ("OneHanded",)))
        self.assertIn("NO_ITEM0_WEAPON", kit.flags)

    def test_a_shield_in_item0_beside_a_weapon_is_no_item0_too(self):
        self.assertEqual(read([{"Item0": "shield", "Item1": "spear"}]).category, "no-item0")

    def test_every_category_read_kit_gives_is_a_listed_one(self):
        kits = [[{"Body": "armour"}], [{"Item1": "sword"}], [{"Item0": "spear"}], [{"Item0": "spear", "Item1": "sword"}],
                [{"Item0": "sword", "Item1": "spear"}], [{"Item0": "sword"}], [{"Item0": "bow"}],
                [{"Item0": "bow", "Item1": "spear"}], [{"Item0": "jav"}], [{"Item0": "jav", "Item1": "spear"}]]
        self.assertEqual({read(k).category for k in kits}, set(wk.CATEGORIES))

    def test_the_class_most_sets_open_with_wins(self):
        kit = read([{"Item0": "spear"}, {"Item0": "spear"}, {"Item0": "sword", "Item1": "spear"}])
        self.assertEqual((kit.opens, kit.category), ("Polearm", "polearm+sidearm"))
        self.assertIn("DISPUTED_OPENING", kit.flags)

    def test_sets_that_agree_carry_no_dispute_flag(self):
        self.assertNotIn("DISPUTED_OPENING", read([{"Item0": "spear"}, {"Item0": "spear"}]).flags)


class ShieldTests(unittest.TestCase):
    def test_shield_in_every_set_some_sets_and_none(self):
        self.assertEqual(read([{"Item0": "sword", "Item1": "shield"}]).shield, "all")
        self.assertEqual(read([{"Item0": "sword", "Item1": "shield"}, {"Item0": "sword"}]).shield, "some")
        self.assertEqual(read([{"Item0": "sword"}]).shield, "none")

    def test_a_polearm_usable_with_a_shield_is_one_hand(self):
        self.assertEqual(read([{"Item0": "spear", "Item1": "shield"}]).polearm_grip, "one-hand")

    def test_a_no_shield_polearm_is_two_hand(self):
        self.assertEqual(read([{"Item0": "pike"}]).polearm_grip, "two-hand")

    def test_both_kinds_over_the_sets_is_mixed_and_no_polearm_is_empty(self):
        self.assertEqual(read([{"Item0": "pike"}, {"Item0": "spear"}]).polearm_grip, "mixed")
        self.assertEqual(read([{"Item0": "sword"}]).polearm_grip, "")

    def test_a_shield_beside_a_no_shield_polearm_in_one_set_is_flagged(self):
        self.assertIn("SHIELD_BLOCKS_POLEARM", read([{"Item0": "sword", "Item1": "pike", "Item2": "shield"}]).flags)

    def test_the_pair_in_different_sets_is_not_flagged(self):
        kit = read([{"Item0": "pike"}, {"Item0": "sword", "Item1": "shield"}])
        self.assertNotIn("SHIELD_BLOCKS_POLEARM", kit.flags)

    def test_a_shield_beside_a_one_hand_polearm_is_not_flagged(self):
        self.assertNotIn("SHIELD_BLOCKS_POLEARM", read([{"Item0": "spear", "Item1": "shield"}]).flags)


class SkillTests(unittest.TestCase):
    def test_skill_favours_the_best_carried_melee_class(self):
        kit = read([{"Item0": "sword", "Item1": "spear"}], {"OneHanded": 100, "Polearm": 160, "TwoHanded": 300})
        self.assertEqual(kit.skill_favours, "Polearm")      # TwoHanded is not carried
        self.assertIn("SKILL_FAVOURS_OTHER", kit.flags)

    def test_a_tie_goes_to_the_opening_class_and_is_no_flag(self):
        kit = read([{"Item0": "sword", "Item1": "spear"}], {"OneHanded": 150, "Polearm": 150})
        self.assertEqual(kit.skill_favours, "OneHanded")
        self.assertNotIn("SKILL_FAVOURS_OTHER", kit.flags)

    def test_an_archer_is_not_flagged_for_its_melee_skill(self):
        kit = read([{"Item0": "bow", "Item1": "arrows", "Item2": "sword"}], {"OneHanded": 200, "Bow": 100})
        self.assertEqual(kit.skill_favours, "OneHanded")
        self.assertNotIn("SKILL_FAVOURS_OTHER", kit.flags)

    def test_no_melee_weapon_favours_nothing(self):
        self.assertEqual(read([{"Item0": "bow", "Item1": "arrows"}], {"Bow": 100}).skill_favours, "")


class Item4Tests(unittest.TestCase):
    def test_a_weapon_in_item4_is_flagged_and_does_not_change_the_opening_class(self):
        kit = read([{"Item0": "sword", "Item4": "spear"}])
        self.assertIn("ITEM4_WEAPON", kit.flags)
        self.assertEqual(kit.opens, "OneHanded")

    def test_an_unclassed_item4_item_is_not_flagged(self):
        self.assertNotIn("ITEM4_WEAPON", read([{"Item0": "sword", "Item4": "banner"}]).flags)


class UnclassedTests(unittest.TestCase):
    def test_a_weapon_slot_id_the_registry_lacks_is_named(self):
        sets = [{"Item0": "sword", "Item1": "armory_spear", "Body": "armour"}, {"Item0": "armory_axe"}]
        self.assertEqual(wk.unclassed_ids(sets, CLASSES), ["armory_axe", "armory_spear"])

    def test_classed_ids_empty_slots_and_non_weapon_slots_are_not(self):
        sets = [{"Item0": "sword", "Item1": "shield", "Item2": "arrows", "Item3": "", "Body": "unknown_armour",
                 "Item4": "unknown_banner"}]
        self.assertEqual(wk.unclassed_ids(sets, CLASSES), [])


class MainTests(unittest.TestCase):
    def _run(self, *argv):
        import contextlib, io
        from unittest import mock
        err = io.StringIO()
        with mock.patch.object(sys, "argv", ["weapon_kit_report.py", *argv]), contextlib.redirect_stderr(err), \
                contextlib.redirect_stdout(io.StringIO()):
            return wk.main(), err.getvalue()

    def test_no_install_exits_2_and_prints_no_report(self):
        import tempfile
        with tempfile.TemporaryDirectory() as tmp:
            code, err = self._run("--game-modules", os.path.join(tmp, "nowhere"))
        self.assertEqual(code, 2)
        self.assertIn("no Bannerlord Modules folder", err)

    def test_no_troops_folder_exits_2(self):
        import tempfile
        with tempfile.TemporaryDirectory() as tmp:
            code, err = self._run("--game-modules", tmp, "--moduledata", tmp)
        self.assertEqual(code, 2)
        self.assertIn("no troops folder", err)

    def test_an_unreadable_install_exits_2_with_the_reason(self):
        import tempfile
        from unittest import mock
        with tempfile.TemporaryDirectory() as tmp:
            os.makedirs(os.path.join(tmp, "troops"))
            with mock.patch.object(wk, "collect", side_effect=ValueError("3 weapon-slot item(s)")):
                code, err = self._run("--game-modules", tmp, "--moduledata", tmp)
        self.assertEqual(code, 2)
        self.assertIn("3 weapon-slot item(s)", err)

    def test_a_filter_that_matches_no_troop_exits_2(self):
        import tempfile
        from unittest import mock
        row = wk.Row("f.xml", "id", "Name", "gondor", 10, "Infantry",
                     wk.KitRead("OneHanded", ("OneHanded",), "none", "", "", "melee", ()))
        with tempfile.TemporaryDirectory() as tmp:
            os.makedirs(os.path.join(tmp, "troops"))
            with mock.patch.object(wk, "collect", return_value=[row]):
                code, err = self._run("--game-modules", tmp, "--moduledata", tmp, "--culture", "rohan")
        self.assertEqual(code, 2)
        self.assertIn("no troop matches", err)

    def test_an_unknown_flag_name_is_refused_by_the_parser(self):
        with self.assertRaises(SystemExit) as raised:
            self._run("--flag", "ITEM4")
        self.assertEqual(raised.exception.code, 2)


class GateInputTests(unittest.TestCase):
    def test_a_gate_input_error_from_the_audit_becomes_a_value_error(self):
        import tempfile
        from pathlib import Path
        from unittest import mock
        import audit_polearm_shield_parity as ap
        with tempfile.TemporaryDirectory() as tmp:
            with mock.patch.object(ap, "module_dirs", side_effect=ap.GateInputError("bad SubModule.xml")):
                with self.assertRaises(ValueError) as raised:
                    wk.no_shield_weapons(Path(tmp), Path(tmp) / "ModuleData")
        self.assertIn("bad SubModule.xml", str(raised.exception))

    def test_an_install_without_usage_sets_is_refused_not_read_as_one_hand(self):
        import tempfile
        from pathlib import Path
        from unittest import mock
        import audit_polearm_shield_parity as ap
        with tempfile.TemporaryDirectory() as tmp, \
                mock.patch.object(ap, "module_dirs", return_value=[]), \
                mock.patch.object(ap, "descriptions", return_value={"d": 1}), \
                mock.patch.object(ap, "templates", return_value={"t": 1}), \
                mock.patch.object(ap, "items", return_value=({}, {}, None)), \
                mock.patch.object(ap, "crafting_pieces", return_value={}), \
                mock.patch.object(ap, "usage_flags", return_value={}):
            with self.assertRaises(ValueError) as raised:
                wk.no_shield_weapons(Path(tmp), Path(tmp) / "ModuleData")
        self.assertIn("item_usage_sets.xml", str(raised.exception))



TROOPS = """<NPCCharacters>
  <NPCCharacter id="spearman" name="{=x}Spearman" culture="Culture.vlandia" level="11">
    <skills><skill id="Polearm" value="60"/><skill id="OneHanded" value="20"/></skills>
    <Equipments><EquipmentRoster>
      <equipment slot="Item0" id="Item.spear"/><equipment slot="Item1" id="Item.sword"/>
    </EquipmentRoster></Equipments>
  </NPCCharacter>
  <NPCCharacter id="lord" is_hero="true" culture="Culture.vlandia">
    <Equipments><EquipmentRoster><equipment slot="Item0" id="Item.mystery"/></EquipmentRoster></Equipments>
  </NPCCharacter>
</NPCCharacters>
"""


class CollectTests(unittest.TestCase):
    def _collect(self, troops, extra=None):
        import tempfile
        from pathlib import Path
        from unittest import mock
        import taom_schema as ts
        with tempfile.TemporaryDirectory() as tmp:
            moduledata = Path(tmp) / "ModuleData"
            (moduledata / "troops").mkdir(parents=True)
            (moduledata / "troops" / "troops_test.xml").write_text(troops, encoding="utf-8")
            files = ()
            if extra is not None:
                (moduledata / "extra").mkdir()
                (moduledata / "extra" / "more.xml").write_text(extra, encoding="utf-8")
                files = ("extra/more.xml",)
            with mock.patch.object(ts, "build_item_class_registry", return_value=dict(CLASSES)), \
                    mock.patch.object(wk, "no_shield_weapons", return_value=NO_SHIELD), \
                    mock.patch.object(wk, "skill_sets", return_value={}), \
                    mock.patch.object(wk.tp, "EXTRA_TROOP_FILES", files):
                return wk.collect(moduledata, Path(tmp) / "Modules")

    def test_a_soldier_is_read_and_a_hero_is_skipped(self):
        rows = self._collect(TROOPS)
        self.assertEqual([(r.file, r.id, r.culture, r.level) for r in rows],
                         [("troops/troops_test.xml", "spearman", "vlandia", 11)])
        self.assertEqual(rows[0].kit.category, "polearm+sidearm")

    def test_the_extra_troop_files_are_read_too(self):
        extra = TROOPS.replace('id="spearman"', 'id="ford_spearman"')
        self.assertEqual([r.id for r in self._collect(TROOPS, extra)], ["spearman", "ford_spearman"])

    def test_a_roster_weapon_the_registry_lacks_stops_the_report(self):
        troops = TROOPS.replace('id="Item.sword"', 'id="Item.armory_only"')
        with self.assertRaises(ValueError) as raised:
            self._collect(troops)
        self.assertIn("armory_only", str(raised.exception))


class SkillSetTests(unittest.TestCase):
    def test_the_vanilla_skill_sets_load_from_a_modules_folder_of_any_name(self):
        import tempfile
        from pathlib import Path
        with tempfile.TemporaryDirectory() as tmp:
            native = Path(tmp) / "Staged" / "Native" / "ModuleData"
            native.mkdir(parents=True)
            (native / "t_skill_sets.xml").write_text(
                '<SkillSets><SkillSet id="tpl"><skill id="Polearm" value="40"/></SkillSet></SkillSets>', encoding="utf-8")
            sets = wk.skill_sets(Path(tmp) / "Staged", Path(tmp) / "ModuleData")
        self.assertEqual(sets["tpl"], {"Polearm": 40})

    def test_no_vanilla_skill_set_is_refused(self):
        import tempfile
        from pathlib import Path
        with tempfile.TemporaryDirectory() as tmp:
            with self.assertRaises(ValueError):
                wk.skill_sets(Path(tmp) / "Staged", Path(tmp) / "ModuleData")


class SummaryTests(unittest.TestCase):
    def _row(self, culture, category, flags=()):
        return wk.Row("f.xml", "id", "Name", culture, 10, "Infantry",
                      wk.KitRead("OneHanded", ("OneHanded",), "none", "", "", category, tuple(flags)))

    def test_counts_by_culture_and_category(self):
        rows = [self._row("gondor", "melee"), self._row("gondor", "melee"), self._row("gondor", "polearm"),
                self._row("rohan", "ranged")]
        self.assertEqual(wk.summarise(rows), {"gondor": {"melee": 2, "polearm": 1}, "rohan": {"ranged": 1}})

    def test_flag_counts(self):
        rows = [self._row("gondor", "melee", ["ITEM4_WEAPON"]), self._row("rohan", "melee", ["ITEM4_WEAPON"]),
                self._row("rohan", "melee")]
        self.assertEqual(wk.flag_counts(rows), {"ITEM4_WEAPON": 2})

    def test_csv_has_a_header_and_one_line_per_troop(self):
        text = wk.to_csv([self._row("gondor", "melee", ["A", "B"])])
        lines = text.strip().splitlines()
        self.assertEqual(lines[0], "culture,file,id,name,level,group,category,opens,carried,shield,"
                                   "polearm_grip,skill_favours,flags")
        self.assertEqual(lines[1], "gondor,f.xml,id,Name,10,Infantry,melee,OneHanded,OneHanded,none,,,A B")


if __name__ == "__main__":
    unittest.main()
