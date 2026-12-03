"""Tests for tools/check_scene_prefabs.py: small modules and scenes, written here."""
import contextlib
import io
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import check_scene_prefabs as csp  # noqa: E402


class ScenePrefabTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.modules = Path(temporary.name) / "Modules"
        self.prefabs("Native", "native_rock")
        self.prefabs("TAOM_Map", "taom_wall", folder="Prefabs")

    def prefabs(self, module, *names, folder="Prefabs", text=None):
        path = self.modules / module / folder / f"{module}.xml"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text or "<prefabs>" + "".join(f'<game_entity name="{n}"><children><game_entity name="{n}_child"/></children></game_entity>'
                                                      for n in names) + "</prefabs>", encoding="utf-8")

    def scene(self, *names, name="castle", text=None):
        path = self.modules / "TAOM_Map/SceneObj" / name / "scene.xscene"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text or "<scene><entities>" + "".join(
            f'<game_entity prefab="{n}"><transform position="{i}.500, 2.000, 3.000"/></game_entity>' for i, n in enumerate(names))
            + "</entities></scene>", encoding="utf-8")
        return path

    def run_check(self, *args):
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            code = csp.main(["--modules", str(self.modules), "--scenes", str(self.modules / "TAOM_Map/SceneObj"), *map(str, args)])
        return code, out.getvalue(), err.getvalue()

    def run_bare(self, *args):
        out = io.StringIO()
        with redirect_stdout(out):
            csp.main(["--modules", str(self.modules), *args])
        return out.getvalue()

    def test_prefabs_of_the_base_game_and_of_the_map_pass(self):
        self.scene("native_rock", "taom_wall", "native_rock")
        self.assertEqual(self.run_check()[:2], (0, "PASS: 1 scene(s), 3 placement(s), 0 missing prefab name(s) in 0 placement(s)\n"))

    def test_an_undefined_prefab_is_named_with_its_count_and_first_place(self):
        self.scene("native_rock", "lost_part", "lost_part")
        code, out, _ = self.run_check()
        self.assertEqual(code, 1)
        self.assertIn("castle: no module defines prefab 'lost_part' (2 placement(s), first at 1.500, 2.000, 3.000)", out)
        self.assertIn("FAIL: 1 scene(s), 3 placement(s), 1 missing prefab name(s) in 2 placement(s): lost_part", out)

    def test_a_placement_inside_another_entity_counts(self):
        self.scene(text='<scene><entities><game_entity name="group"><children><game_entity prefab="lost_part"/></children></game_entity></entities></scene>')
        self.assertIn("'lost_part' (1 placement(s), first at no position)", self.run_check()[1])

    def test_the_child_of_a_prefab_is_no_prefab(self):
        self.scene("native_rock_child")
        self.assertEqual(self.run_check()[0], 1)

    def test_a_definition_inside_a_comment_does_not_count(self):
        self.prefabs("TAOM_Map", text='<prefabs><!-- <game_entity name="lost_part"/> --><game_entity name="taom_wall"/></prefabs>')
        self.scene("lost_part")
        self.assertEqual(self.run_check()[0], 1)

    def test_a_parked_prefab_and_one_of_a_module_that_players_do_not_load_do_not_count(self):
        self.prefabs("TAOM_Map", "parked", folder="Prefabs_Unused")
        self.prefabs("NavalDLC", "ship")
        self.prefabs("StoryMode", "quest")
        for name in ("parked", "ship", "quest"):
            with self.subTest(name):
                self.scene(name)
                self.assertEqual(self.run_check()[0], 1)
        self.scene("ship")
        self.assertEqual(self.run_check("--with", "NavalDLC")[0], 0)

    def test_each_module_that_players_load_counts(self):
        for module in ("SandBox", "SandBoxCore", "CustomBattle", "LOTRLOME_Armory", "TAOM"):
            with self.subTest(module):
                self.prefabs(module, f"of_{module}")
                self.scene(f"of_{module}")
                self.assertEqual(self.run_check()[0], 0)

    def test_a_channel_is_judged_on_its_own_prefabs_and_the_base_game_of_the_install(self):
        self.scene("native_rock", "taom_wall")
        channel = self.modules.parent / "channel"
        (channel / "TAOM_Map/Prefabs").mkdir(parents=True)
        (channel / "TAOM_Map/Prefabs/a.xml").write_text('<prefabs><game_entity name="other"/></prefabs>', encoding="utf-8")
        out = io.StringIO()
        with redirect_stdout(out):
            code = csp.main(["--modules", str(channel), "--modules", str(self.modules), "--scenes", str(self.modules / "TAOM_Map/SceneObj")])
        self.assertEqual(code, 1)
        self.assertIn("prefab 'taom_wall'", out.getvalue())
        self.assertNotIn("native_rock", out.getvalue())

    def test_without_scenes_the_first_modules_folder_gives_them(self):
        self.scene("lost_part")
        out = io.StringIO()
        with redirect_stdout(out):
            self.assertEqual(csp.main(["--modules", str(self.modules)]), 1)
        self.assertIn("FAIL: 1 scene(s), 1 placement(s)", out.getvalue())

    def test_a_modules_folder_with_no_module_or_an_unknown_extra_module_is_exit_2(self):
        self.scene("taom_wall")
        for args in (["--modules", self.modules.parent / "chanel"], ["--modules", self.modules.parent], ["--with", "NavalDCL"]):
            with self.subTest(args[1]):
                code, out, err = self.run_check(*args)
                self.assertEqual((code, out), (2, ""))
                self.assertIn(f"{args[1]}", err)

    def test_the_last_line_names_every_missing_prefab_once(self):
        self.scene("lost_b", "lost_a", "lost_b")
        self.scene("lost_c", "lost_a", name="town")
        self.assertTrue(self.run_check()[1].splitlines()[-1].endswith("3 missing prefab name(s) in 5 placement(s): lost_a, lost_b, lost_c"))

    def test_a_scene_named_without_its_folder_still_shows_its_name(self):
        path = self.scene("lost_part")
        with contextlib.chdir(path.parent):
            self.assertIn("castle: no module defines", self.run_bare("scene.xscene"))

    def test_the_same_name_in_two_scenes_is_one_name(self):
        self.scene("lost_part")
        self.scene("lost_part", name="town")
        self.assertIn("1 missing prefab name(s) in 2 placement(s)", self.run_check()[1])

    def test_named_files_are_judged_alone(self):
        good = self.scene("taom_wall")
        self.scene("lost_part", name="town")
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            code = csp.main(["--modules", str(self.modules), str(good)])
        self.assertEqual((code, out.getvalue()[:17]), (0, "PASS: 1 scene(s),"))

    def test_what_cannot_be_read_is_exit_2(self):
        self.scene("lost_part")
        self.prefabs("Native", text="<prefabs>")
        code, _, err = self.run_check()
        self.assertEqual(code, 2)
        self.assertIn("cannot read", err)
        self.prefabs("Native", "native_rock")
        self.scene(name="broken", text="<scene>")
        code, out, err = self.run_check()
        self.assertEqual(code, 2)
        self.assertIn("'lost_part'", out)
        self.assertIn("No verdict", err)

    def test_xml_of_another_kind_is_exit_2(self):
        self.scene(text="<prefabs/>")
        self.assertEqual(self.run_check()[0], 2)
        self.scene("taom_wall")
        self.assertEqual(self.run_check()[0], 0)
        self.prefabs("SandBox", text="<scene/>")
        self.assertEqual(self.run_check()[0], 2)

    def test_no_map_prefabs_or_no_base_game_is_exit_2(self):
        self.scene("native_rock")
        for module in ("TAOM_Map", "Native"):
            with self.subTest(module):
                path = self.modules / module / "Prefabs" / f"{module}.xml"
                data = path.read_bytes()
                path.unlink()
                code, _, err = self.run_check()
                self.assertEqual(code, 2)
                self.assertIn(f"no prefab file under {module}", err)
                path.write_bytes(data)


if __name__ == "__main__":
    unittest.main()
