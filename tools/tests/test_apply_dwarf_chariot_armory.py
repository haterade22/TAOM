#!/usr/bin/env python3
"""Unit tests for the dwarven war chariot Armory writer (tools/apply_dwarf_chariot_armory.py).

Pure stdlib, synthetic game dir (--game-dir points the whole script at a temp tree). Every case builds its own tree,
because the script changes files in place. One more case reads the real install when it is there.
"""
import io
import os
import sys
import tempfile
import unittest
import uuid
import xml.etree.ElementTree as ET
from contextlib import redirect_stdout
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import apply_dwarf_chariot_armory as dc  # noqa: E402

BOM = b"\xef\xbb\xbf"
HORSES = (
    "<Items>\n"
    '    <Item\n        id="taom_chariot_armour_imperial"\n        Type="HorseHarness">\n'
    # a real item holds an <ItemComponent>: the search for the next <Item must not stop at it
    '        <ItemComponent>\n            <Armor body_armor="45" family_type="4" />\n        </ItemComponent>\n'
    '        <Flags Civilian="true" />\n    </Item>\n'
    "\n\t<!-- next block -->\n"
    '    <Item id="later_item" Type="Horse" />\n'
    "</Items>\n"
)
LOC = ('<base><strings>\r\n    <string id="taom_chariot_a" text="Wainrider War Chariot"/>\r\n'
       '    <string id="later_row" text="Later"/>\r\n</strings></base>\r\n')


def run(root, *flags):
    out = io.StringIO()
    with redirect_stdout(out), mock.patch.object(dc, "game_or_kit_running", return_value=False):
        code = dc.main(["--game-dir", root, *flags])
    return code, out.getvalue()


class Tree(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.root = self._tmp.name
        self.armory = os.path.join(self.root, "Modules", "LOTRLOME_Armory")
        self.horses = os.path.join(self.armory, "ModuleData", "LOTRLOME_items", "LOTRAOM_horses.xml")
        self.loc = os.path.join(self.armory, "ModuleData", "Languages", "loc_LOTRAOM_horses.xml")
        for path, data in ((self.horses, BOM + HORSES.encode("utf-8")), (self.loc, LOC.encode("utf-8"))):
            os.makedirs(os.path.dirname(path), exist_ok=True)
            with open(path, "wb") as fh:
                fh.write(data)
        os.makedirs(os.path.join(self.armory, "Assets", "creature", "chariot"), exist_ok=True)
        os.makedirs(os.path.join(self.armory, "RuntimeDataCache"), exist_ok=True)

    def tearDown(self):
        self._tmp.cleanup()

    def package(self, file_name, holds, cache=True):
        """A stand-in package: 8 bytes, a GUID, then the names it holds. cache adds its RuntimeDataCache entry."""
        guid = uuid.uuid4()
        path = os.path.join(self.armory, "Assets", "creature", "chariot", file_name)
        with open(path, "wb") as fh:
            fh.write(b"TPAC\x02\x00\x00\x00" + guid.bytes_le + b"\x00".join(h.encode("ascii") for h in holds))
        if cache:
            open(os.path.join(self.armory, "RuntimeDataCache", str(guid).upper() + ".rdc"), "wb").close()
        return path

    def cook(self, unit):
        for mesh in unit.meshes:
            self.package(mesh + "_geo.tpac", [mesh])
        for material in unit.materials:
            self.package(material + "_mtl.tpac", [material], cache=False)

    def cook_all(self):
        for unit in dc.UNITS:
            self.cook(unit)

    def bytes_of(self, path):
        with open(path, "rb") as fh:
            return fh.read()


class CheckAndApplyTests(Tree):
    def test_check_on_an_armory_without_the_rows_is_red(self):
        self.cook_all()                                         # so the package guard is not what turns it red
        before = self.bytes_of(self.horses), self.bytes_of(self.loc)
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1)
        self.assertIn("LOTRAOM_horses.xml: add 3 items", out)
        self.assertIn("loc_LOTRAOM_horses.xml: add 3 rows", out)
        self.assertIn("CHECK FAILED", out)
        self.assertEqual(before, (self.bytes_of(self.horses), self.bytes_of(self.loc)))

    def test_check_is_red_on_a_document_that_does_not_parse_even_when_the_rows_are_in(self):
        self.cook_all()
        run(self.root, "--apply")
        data = self.bytes_of(self.horses)
        with open(self.horses, "wb") as fh:
            fh.write(data.replace(b"</Items>", b""))            # the rows are still there byte for byte
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1)
        self.assertIn("PARSE FAILED", out)

    def test_a_dry_run_writes_nothing(self):
        self.cook_all()
        before = self.bytes_of(self.horses), self.bytes_of(self.loc)
        code, out = run(self.root)
        self.assertEqual(code, 0)
        self.assertIn("dry run", out)
        self.assertEqual(before, (self.bytes_of(self.horses), self.bytes_of(self.loc)))

    def test_apply_adds_the_rows_after_their_anchors_and_keeps_the_bytes(self):
        self.cook_all()
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 0, out)
        horses = self.bytes_of(self.horses)
        self.assertTrue(horses.startswith(BOM))
        self.assertNotIn(b"\r\n", horses)                       # the file was LF and stays LF
        text = horses.decode("utf-8")
        self.assertLess(text.index('id="taom_chariot_armour_imperial"'), text.index('id="taom_ram_chariot_a"'))
        self.assertLess(text.index('id="taom_chariot_armour_dwarf_b"'), text.index("<!-- next block -->"))
        loc = self.bytes_of(self.loc)
        self.assertEqual(loc.count(b"\n"), loc.count(b"\r\n"))  # the file was CRLF and stays CRLF
        lt = loc.decode("utf-8")
        self.assertLess(lt.index('id="taom_chariot_a"'), lt.index('id="taom_ram_chariot_a"'))
        self.assertLess(lt.index('id="taom_chariot_armour_dwarf_b"'), lt.index('id="later_row"'))

    def test_after_apply_the_check_is_green_and_a_second_apply_writes_nothing(self):
        self.cook_all()
        run(self.root, "--apply")
        after = self.bytes_of(self.horses), self.bytes_of(self.loc)
        self.assertEqual(run(self.root, "--check")[0], 0)
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 0)
        self.assertIn("nothing to write", out)
        self.assertEqual(after, (self.bytes_of(self.horses), self.bytes_of(self.loc)))

    def test_the_ram_team_row_carries_no_skeleton_scale(self):
        # The engine applies a scale by bone index of horse_skeleton, which lands on the wrong bones of the chariot rig.
        self.assertNotIn("skeleton_scale", dc.ITEMS_BLOCK)

    def test_the_ram_team_row_has_speed_70_and_maneuver_20(self):
        # The maintainer's word of 2026-12-01: the dwarven machine is slower and harder to steer than the Rhun chariot.
        root = ET.fromstring("<Items>" + dc.ITEMS_BLOCK + "</Items>")
        horse = root.find("Item[@id='taom_ram_chariot_a']/ItemComponent/Horse")
        self.assertEqual((horse.get("maneuver"), horse.get("speed")), ("20", "70"))

    def test_an_unknown_flag_is_refused(self):
        self.cook_all()
        before = self.bytes_of(self.horses)
        with self.assertRaises(SystemExit) as stop, redirect_stdout(io.StringIO()), mock.patch("sys.stderr", io.StringIO()):
            dc.main(["--game-dir", self.root, "--aply"])
        self.assertEqual(stop.exception.code, 2)
        self.assertEqual(before, self.bytes_of(self.horses))    # a mistyped --apply must not become a silent dry run

    def test_a_file_that_cannot_be_read_as_text_is_a_crash_not_a_finding(self):
        with open(self.horses, "wb") as fh:
            fh.write(b"\xff\xfe<Items/>")
        code, out = run(self.root, "--check")
        self.assertEqual(code, 3, out)                          # tools/data_gates.py: 1 a finding, 3 a crash
        self.assertIn("CRASH", out)

    def test_apply_is_refused_while_the_game_or_the_kit_runs(self):
        self.cook_all()
        out = io.StringIO()
        with redirect_stdout(out), mock.patch.object(dc, "game_or_kit_running", return_value=True):
            code = dc.main(["--game-dir", self.root, "--apply"])
        self.assertEqual(code, 2)
        self.assertNotIn(b"taom_ram_chariot_a", self.bytes_of(self.horses))


class CookedPackageGuardTests(Tree):
    """An item row that names a mesh with no cooked package can hang the game at load, so the writer refuses."""

    def refused(self):
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 1, out)
        self.assertNotIn(b"taom_ram_chariot_a", self.bytes_of(self.horses))
        return out

    def test_apply_without_any_package_is_refused(self):
        self.assertIn("PACKAGE", self.refused())

    def test_a_longer_package_name_does_not_stand_in_for_a_mesh(self):
        # dwarf_war_chariot_b_geo.tpac holds the bytes "dwarf_war_chariot" too: only the exact file name counts.
        self.cook_all()
        os.remove(os.path.join(self.armory, "Assets", "creature", "chariot", "dwarf_war_chariot_geo.tpac"))
        self.assertIn("dwarf_war_chariot_geo.tpac", self.refused())

    def test_a_texture_package_does_not_stand_in_for_a_material(self):
        self.cook_all()
        os.remove(os.path.join(self.armory, "Assets", "creature", "chariot", "dwarf_war_chariot_iron_mtl.tpac"))
        self.package("dwarf_war_chariot_iron_d_tex.tpac", ["dwarf_war_chariot_iron"])
        self.assertIn("dwarf_war_chariot_iron_mtl.tpac", self.refused())

    def test_a_mesh_package_without_a_cache_entry_is_refused(self):
        self.cook_all()
        os.remove(os.path.join(self.armory, "Assets", "creature", "chariot", "dwarf_chariot_rams_geo.tpac"))
        self.package("dwarf_chariot_rams_geo.tpac", ["dwarf_chariot_rams"], cache=False)
        self.assertIn("RuntimeDataCache", self.refused())

    def test_a_material_package_needs_no_cache_entry(self):
        self.cook_all()                                         # cook_all makes the materials without one
        self.assertEqual(run(self.root, "--apply")[0], 0)

    def test_a_package_file_name_is_matched_without_case(self):
        self.cook_all()
        folder = os.path.join(self.armory, "Assets", "creature", "chariot")
        os.rename(os.path.join(folder, "m_eb_ram_barding_a1_mtl.tpac"), os.path.join(folder, "M_EB_Ram_Barding_A1_mtl.tpac"))
        self.assertEqual(run(self.root, "--apply")[0], 0)

    def test_a_package_that_is_under_assets_twice_is_refused(self):
        self.cook_all()
        other = os.path.join(self.armory, "Assets", "other")
        os.makedirs(other)
        with open(os.path.join(other, "dwarf_war_chariot_geo.tpac"), "wb") as fh:
            fh.write(b"TPAC\x02\x00\x00\x00" + uuid.uuid4().bytes_le + b"dwarf_war_chariot")
        self.assertIn("twice", self.refused())

    def test_a_file_that_is_no_package_is_refused(self):
        self.cook_all()
        with open(os.path.join(self.armory, "Assets", "creature", "chariot", "dwarf_chariot_rams_geo.tpac"), "wb") as fh:
            fh.write(b"dwarf_chariot_rams")                     # shorter than a package header
        self.assertIn("not a package", self.refused())

    def test_check_is_red_when_the_rows_are_in_and_a_package_is_gone(self):
        self.cook_all()
        run(self.root, "--apply")
        os.remove(os.path.join(self.armory, "Assets", "creature", "chariot", "dwarf_war_chariot_b_geo.tpac"))
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1)
        self.assertIn("dwarf_war_chariot_b_geo.tpac", out)


class DriftAndRemoveTests(Tree):
    def applied(self):
        self.cook_all()
        self.assertEqual(run(self.root, "--apply")[0], 0)

    def edit(self, path, old, new):
        data = self.bytes_of(path)
        self.assertEqual(data.count(old), 1)
        with open(path, "wb") as fh:
            fh.write(data.replace(old, new))

    def test_remove_gives_back_the_first_bytes(self):
        first = self.bytes_of(self.horses), self.bytes_of(self.loc)
        self.applied()
        code, out = run(self.root, "--remove")
        self.assertEqual(code, 0, out)
        self.assertEqual(first, (self.bytes_of(self.horses), self.bytes_of(self.loc)))

    def test_remove_keeps_an_edit_somebody_made_after_the_apply(self):
        self.applied()
        self.edit(self.horses, b'<Item id="later_item" Type="Horse" />', b'<Item id="later_item" Type="Horse" weight="9" />')
        self.assertEqual(run(self.root, "--remove")[0], 0)
        data = self.bytes_of(self.horses)
        self.assertIn(b'weight="9"', data)
        self.assertNotIn(b"taom_ram_chariot_a", data)

    def test_a_changed_row_is_drift_for_the_check_and_stops_apply_and_remove(self):
        self.applied()
        self.edit(self.horses, b'body_armor="50"', b'body_armor="99"')
        changed = self.bytes_of(self.horses)
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1)
        self.assertIn("differ", out)
        for flag in ("--apply", "--remove"):
            self.assertEqual(run(self.root, flag)[0], 1, flag)
            self.assertEqual(changed, self.bytes_of(self.horses), flag)

    def test_a_block_that_is_in_the_file_twice_is_drift(self):
        self.applied()
        data = self.bytes_of(self.horses)
        block = ("\n" + dc.ITEMS_BLOCK).encode("utf-8")
        self.assertEqual(data.count(block), 1)
        with open(self.horses, "wb") as fh:
            fh.write(data.replace(block, block + block))        # a hand paste
        twice = self.bytes_of(self.horses)
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1)
        self.assertIn("more than one time", out)                # the doubled-id guard itself, not a later one
        self.assertEqual(run(self.root, "--remove")[0], 1)
        self.assertEqual(twice, self.bytes_of(self.horses))

    def test_rows_with_other_quotes_and_an_edit_are_drift_not_absent(self):
        # id='x' is the same XML as id="x": the rows are there, so a second block must not be added.
        self.applied()
        data = self.bytes_of(self.horses)
        for item in dc.ITEM_NAMES:
            data = data.replace(('id="%s"' % item).encode(), ("id='%s'" % item).encode())
        with open(self.horses, "wb") as fh:
            fh.write(data.replace(b'body_armor="54"', b'body_armor="99"'))
        edited = self.bytes_of(self.horses)
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 1, out)
        self.assertIn("DRIFT", out)
        self.assertEqual(edited, self.bytes_of(self.horses))

    def test_a_name_anchor_that_is_only_inside_a_comment_is_refused(self):
        self.cook_all()
        data = self.bytes_of(self.loc)
        row = b'    <string id="taom_chariot_a" text="Wainrider War Chariot"/>\r\n'
        self.assertEqual(data.count(row), 1)
        with open(self.loc, "wb") as fh:
            fh.write(data.replace(row, b"    <!--\r\n" + row + b"    -->\r\n"))
        commented = self.bytes_of(self.loc)
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 1, out)
        self.assertIn("ANCHOR", out)
        self.assertEqual(commented, self.bytes_of(self.loc))
        self.assertNotIn(b"taom_ram_chariot_a", self.bytes_of(self.horses))   # nothing is written when one file fails

    def test_rows_that_are_partly_present_are_refused(self):
        self.applied()
        self.edit(self.loc, b'    <string id="taom_chariot_armour_dwarf_b" text="[Erebor] War Chariot Steel Plating"/>\r\n', b"")
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 1)
        self.assertIn("partly present", out)

    def test_a_missing_anchor_is_refused(self):
        self.cook_all()
        self.edit(self.horses, b'id="taom_chariot_armour_imperial"', b'id="some_other_item"')
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 1)
        self.assertIn("ANCHOR", out)

    def test_a_missing_armory_is_exit_2(self):
        err = io.StringIO()
        with self.assertRaises(SystemExit) as stop, redirect_stdout(io.StringIO()), mock.patch("sys.stderr", err):
            dc.main(["--game-dir", os.path.join(self.root, "nowhere"), "--check"])
        self.assertEqual(stop.exception.code, 2)
        self.assertIn("not found", err.getvalue())              # the tool's own message, not argparse's exit 2


class LordsCarTests(Tree):
    """The lord's car is a second unit: its rows, packages and state stand apart from the first unit's."""

    ROW_B = '    <string id="taom_chariot_armour_dwarf_b" text="[Erebor] War Chariot Steel Plating"/>\r\n'
    ROW_D = '    <string id="taom_chariot_armour_dwarf_d" text="[Erebor] Lord\'s War Chariot Plating"/>\r\n'

    def first_installed(self):
        """The first unit written and the lord's car packages absent: the live state."""
        self.cook(dc.UNITS[0])
        code, _out = run(self.root, "--apply")
        self.assertEqual(code, 1)                               # the lord's car packages are missing
        return self.bytes_of(self.horses), self.bytes_of(self.loc)

    def package_path(self, name):
        return os.path.join(self.armory, "Assets", "creature", "chariot", name)

    def test_the_second_unit_has_its_own_ids_meshes_and_materials(self):
        lord = dc.UNITS[1]
        self.assertEqual(tuple(lord.names), ("taom_chariot_armour_dwarf_d",))
        self.assertEqual(lord.names["taom_chariot_armour_dwarf_d"], "[Erebor] Lord's War Chariot Plating")
        self.assertEqual(lord.meshes, ("dwarf_war_chariot_d",))
        self.assertEqual(lord.materials, ("dwarf_ram_armour_d", "dwarf_war_chariot_d_base",
                                          "dwarf_war_chariot_d_front", "dwarf_war_chariot_d_harness"))
        self.assertEqual(tuple(dc.UNITS[0].names), ("taom_ram_chariot_a", "taom_chariot_armour_dwarf",
                                                    "taom_chariot_armour_dwarf_b"))

    def test_the_lords_car_values_equal_chariot_b(self):
        tail = 'culture="Culture.erebor"'
        self.assertEqual(dc.ITEMS_BLOCK[dc.ITEMS_BLOCK.rindex(tail):], dc.UNITS[1].block[dc.UNITS[1].block.index(tail):])

    def test_first_unit_installed_and_no_lords_car_packages_check_is_red_and_first_reads_present(self):
        self.first_installed()
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1, out)
        self.assertIn("lord's car", out)
        self.assertIn("absent", out)
        self.assertIn("PACKAGE: no dwarf_war_chariot_d_geo.tpac", out)
        self.assertIn("LOTRAOM_horses.xml: already present", out)
        self.assertIn("loc_LOTRAOM_horses.xml: already present", out)
        self.assertNotIn("DRIFT", out)
        self.assertNotIn("partly present", out)

    def test_apply_with_lords_car_packages_writes_only_its_block_and_row_and_a_second_apply_is_quiet(self):
        first_h, first_l = self.first_installed()
        self.cook(dc.UNITS[1])
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 0, out)
        anchor = ("\n" + dc.ITEMS_BLOCK).encode("utf-8")
        self.assertEqual(first_h.count(anchor), 1)
        added = ("\n" + dc.UNITS[1].block).encode("utf-8")
        self.assertEqual(self.bytes_of(self.horses), first_h.replace(anchor, anchor + added, 1))
        self.assertEqual(self.bytes_of(self.loc), first_l.replace(self.ROW_B.encode(), (self.ROW_B + self.ROW_D).encode(), 1))
        self.assertTrue(self.bytes_of(self.horses).startswith(BOM))
        self.assertNotIn(b"\r\n", self.bytes_of(self.horses))
        loc = self.bytes_of(self.loc)
        self.assertEqual(loc.count(b"\n"), loc.count(b"\r\n"))
        after = self.bytes_of(self.horses), loc
        self.assertEqual(run(self.root, "--check")[0], 0)
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 0)
        self.assertIn("nothing to write", out)
        self.assertEqual(after, (self.bytes_of(self.horses), self.bytes_of(self.loc)))

    def test_remove_takes_out_both_units_and_gives_the_first_bytes_back(self):
        first = self.bytes_of(self.horses), self.bytes_of(self.loc)
        self.cook_all()
        self.assertEqual(run(self.root, "--apply")[0], 0)
        self.assertIn(b"taom_chariot_armour_dwarf_d", self.bytes_of(self.horses))
        code, out = run(self.root, "--remove")
        self.assertEqual(code, 0, out)
        self.assertEqual(first, (self.bytes_of(self.horses), self.bytes_of(self.loc)))

    def test_remove_takes_out_only_the_unit_that_is_present(self):
        self.first_installed()
        self.assertEqual(run(self.root, "--remove")[0], 0)
        self.assertNotIn(b"taom_ram_chariot_a", self.bytes_of(self.horses))
        self.assertNotIn(b"taom_chariot_armour_dwarf_b", self.bytes_of(self.loc))

    def test_the_lords_car_block_pasted_twice_is_drift(self):
        self.cook_all()
        run(self.root, "--apply")
        data = self.bytes_of(self.horses)
        block = ("\n" + dc.UNITS[1].block).encode("utf-8")
        self.assertEqual(data.count(block), 1)
        with open(self.horses, "wb") as fh:
            fh.write(data.replace(block, block + block))
        twice = self.bytes_of(self.horses)
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1)
        self.assertIn("DRIFT", out)
        self.assertIn("more than one time", out)
        self.assertEqual(run(self.root, "--remove")[0], 1)
        self.assertEqual(twice, self.bytes_of(self.horses))

    def test_a_changed_lords_car_value_is_drift_and_the_first_unit_stays_present(self):
        self.cook_all()
        run(self.root, "--apply")
        data = self.bytes_of(self.horses)
        start = data.index(b'id="taom_chariot_armour_dwarf_d"')
        with open(self.horses, "wb") as fh:
            fh.write(data[:start] + data[start:].replace(b'body_armor="54"', b'body_armor="99"', 1))
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1)
        self.assertIn("DRIFT", out)
        self.assertIn("LOTRAOM_horses.xml: already present", out)       # the first unit reads present beside it

    def test_apply_without_lords_car_packages_keeps_the_first_unit_and_writes_no_lords_car_rows(self):
        self.cook(dc.UNITS[0])
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 1, out)
        self.assertIn(b"taom_ram_chariot_a", self.bytes_of(self.horses))
        self.assertIn(b"taom_chariot_armour_dwarf_b", self.bytes_of(self.loc))
        self.assertNotIn(b"taom_chariot_armour_dwarf_d", self.bytes_of(self.horses))
        self.assertNotIn(b"taom_chariot_armour_dwarf_d", self.bytes_of(self.loc))
        self.assertIn("PACKAGE: no dwarf_war_chariot_d_geo.tpac", out)
        self.assertIn("lord's car rows were not written", out)
        self.assertIn("APPLIED", out)

    def test_a_missing_first_unit_package_does_not_gate_the_lords_car(self):
        self.first_installed()
        self.cook(dc.UNITS[1])
        os.remove(self.package_path("dwarf_war_chariot_b_geo.tpac"))
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 1, out)                                  # the first unit's package is a finding
        self.assertIn("dwarf_war_chariot_b_geo.tpac", out)
        self.assertIn(b"taom_chariot_armour_dwarf_d", self.bytes_of(self.horses))
        self.assertIn(b"taom_chariot_armour_dwarf_d", self.bytes_of(self.loc))

    def test_an_item_row_with_its_packages_gone_is_a_problem_even_when_its_name_row_is_gone(self):
        # The item row alone is the load hazard: it names a mesh with no package. A missing name row does not excuse it.
        self.cook_all()
        self.assertEqual(run(self.root, "--apply")[0], 0)
        loc = self.bytes_of(self.loc)
        with open(self.loc, "wb") as fh:
            fh.write(loc.replace(self.ROW_D.encode(), b"", 1))
        os.remove(self.package_path("dwarf_war_chariot_d_geo.tpac"))
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1, out)
        self.assertIn("PROBLEM: the lord's car rows are in the Armory", out)
        self.assertNotIn("NOT WRITTEN: the lord's car", out)

    def test_the_lords_car_needs_the_first_units_rows_as_its_anchor(self):
        # Unit 2 goes in after taom_chariot_armour_dwarf_b, so on an Armory without unit 1 it waits for unit 1.
        self.cook(dc.UNITS[1])
        before = self.bytes_of(self.horses), self.bytes_of(self.loc)
        code, out = run(self.root, "--apply")
        self.assertEqual(code, 1, out)
        self.assertIn("ANCHOR", out)
        self.assertIn("taom_chariot_armour_dwarf_b", out)
        self.assertEqual(before, (self.bytes_of(self.horses), self.bytes_of(self.loc)))

    def test_one_apply_of_both_units_gives_the_bytes_of_two_applies_one_unit_at_a_time(self):
        self.cook_all()
        self.assertEqual(run(self.root, "--apply")[0], 0)
        one_run = self.bytes_of(self.horses), self.bytes_of(self.loc)
        self.assertEqual(run(self.root, "--remove")[0], 0)
        os.remove(self.package_path("dwarf_war_chariot_d_geo.tpac"))
        self.assertEqual(run(self.root, "--apply")[0], 1)            # unit 1 only; the lord's car waits
        self.assertNotIn(b"taom_chariot_armour_dwarf_d", self.bytes_of(self.horses))
        self.package("dwarf_war_chariot_d_geo.tpac", ["dwarf_war_chariot_d"])
        self.assertEqual(run(self.root, "--apply")[0], 0)
        self.assertEqual(one_run, (self.bytes_of(self.horses), self.bytes_of(self.loc)))

    def test_the_lords_car_package_name_is_matched_whole(self):
        # The b package and the plain one hold the bytes "dwarf_war_chariot" too: they do not stand in for the d one.
        self.first_installed()
        self.cook(dc.UNITS[1])
        os.remove(self.package_path("dwarf_war_chariot_d_geo.tpac"))
        code, out = run(self.root, "--check")
        self.assertEqual(code, 1)
        self.assertIn("dwarf_war_chariot_d_geo.tpac", out)


class LiveArmoryTests(unittest.TestCase):
    """The live, unversioned Armory holds exactly the rows of this file's spec (skipped where no install is found)."""

    def setUp(self):
        self.live = dc.resolve_paths(dc.game_dir(dc._DEFAULT_GAME_DIR))
        if not os.path.isfile(self.live["horses"]):
            self.skipTest("no Armory install on this machine")

    def test_the_live_armory_holds_both_units_without_drift(self):
        # Both units were applied live on 2026-11-30: the whole check is green, and each unit reads present.
        out = io.StringIO()
        with redirect_stdout(out):
            rc = dc.main(["--game-dir", str(dc.game_dir(dc._DEFAULT_GAME_DIR)), "--check"])
        text = out.getvalue()
        self.assertEqual(rc, 0, text)
        self.assertIn("LOTRAOM_horses.xml: already present", text)
        self.assertIn("loc_LOTRAOM_horses.xml: already present", text)
        self.assertIn("LOTRAOM_horses.xml (lord's car): already present", text)
        self.assertIn("loc_LOTRAOM_horses.xml (lord's car): already present", text)
        self.assertNotIn("DRIFT", text)
        self.assertNotIn("partly present", text)
        self.assertNotIn("PARSE FAILED", text)
        self.assertNotIn("PROBLEM:", text)
        self.assertEqual([line for line in text.splitlines() if line.startswith("PACKAGE:")], [])

    def test_the_live_rhun_chariot_keeps_its_tuning_and_the_ram_team_turns_wider(self):
        # No tool writes taom_chariot_a, so this test is the repo's record of its live Horse values (speed 75 since
        # 2026-12-01, the maintainer). An Armory reinstall resets them, and this test then fails: type them back by hand.
        with open(self.live["horses"], "rb") as fh:
            root = ET.fromstring(fh.read().lstrip(BOM))
        horse = {item.get("id"): item.find("ItemComponent/Horse") for item in root.iter("Item")
                 if item.get("id") in ("taom_chariot_a", "taom_ram_chariot_a")}
        rhun = horse["taom_chariot_a"]
        self.assertEqual((rhun.get("maneuver"), rhun.get("speed"), rhun.get("charge_damage")), ("25", "75", "80"))
        self.assertLess(int(horse["taom_ram_chariot_a"].get("maneuver")), int(rhun.get("maneuver")))

    def test_remove_then_apply_on_a_copy_of_the_live_files_gives_the_live_bytes_back(self):
        # The restore after a reinstall, on the real documents: their anchor item holds an <ItemComponent>.
        with tempfile.TemporaryDirectory() as root:
            copy = dc.resolve_paths(root)
            for key in ("horses", "loc"):
                os.makedirs(os.path.dirname(copy[key]), exist_ok=True)
                with open(self.live[key], "rb") as src, open(copy[key], "wb") as dst:
                    dst.write(src.read())
            with open(self.live["horses"], "rb") as fh:
                live_text = fh.read().decode("utf-8")
            live_units = [u for u in dc.UNITS if u.block.replace("\n", dc.nl_of(live_text)) in live_text]
            stub = lambda assets, cache, unit: [] if unit in live_units else ["PACKAGE: stub"]  # noqa: E731
            with mock.patch.object(dc, "missing_packages", side_effect=stub):
                self.assertEqual(run(root, "--remove")[0], 0)
                for key in ("horses", "loc"):
                    with open(copy[key], "rb") as fh:
                        # parsed ids, not bytes: the live file names the id inside a comment too
                        ids = {e.get("id") for e in ET.fromstring(fh.read().lstrip(BOM)).iter()}
                    self.assertFalse(ids & {n for u in dc.UNITS for n in u.names}, key)
                code, out = run(root, "--apply")
            self.assertEqual(code, 0 if len(live_units) == len(dc.UNITS) else 1, out)
            for key in ("horses", "loc"):
                with open(self.live[key], "rb") as a, open(copy[key], "rb") as b:
                    self.assertEqual(a.read(), b.read(), key)


if __name__ == "__main__":
    unittest.main()
