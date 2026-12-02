"""Tests for tools/audit_hit_ik.py (#1682)."""
import io
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

from tools import audit_hit_ik as aud

LEG = ["pelvis", "l_thigh", "l_calf", "l_foot", "l_toe0"]
LEG_PARENTS = [-1, 0, 1, 2, 3]


def leg_bodies(**override):
    bodies = {"pelvis": ("abdomen", 0.66), "l_thigh": ("legs", 0.52), "l_calf": ("legs", 0.34),
              "l_foot": ("legs", 0.28), "l_toe0": ("legs", 0.28)}
    bodies.update(override)
    return bodies


class HangBones(unittest.TestCase):
    def test_a_toe_with_a_capsule_and_no_joint_under_a_jointed_foot_hangs(self):
        found = aud.hang_bones(LEG, LEG_PARENTS, {"l_thigh", "l_calf", "l_foot"}, leg_bodies())
        self.assertEqual(found, [aud.HangBone("l_toe0", "l_toe0", "l_foot", 1)])

    def test_no_hit_capsule_is_no_hang(self):
        for radius in (-1.0, 0.0):
            with self.subTest(radius):
                self.assertEqual(aud.hang_bones(LEG, LEG_PARENTS, {"l_foot"},
                                                leg_bodies(l_toe0=("legs", radius), l_foot=("legs", -1.0),
                                                           l_calf=("legs", -1.0), l_thigh=("legs", -1.0),
                                                           pelvis=("abdomen", -1.0))), [])

    def test_a_joint_of_any_type_on_the_start_bone_is_no_hang(self):
        self.assertEqual(aud.hang_bones(LEG, LEG_PARENTS, {"l_foot", "l_toe0"}, leg_bodies()), [])

    def test_no_jointed_ancestor_is_no_hang(self):
        self.assertEqual(aud.hang_bones(LEG, LEG_PARENTS, set(), leg_bodies()), [])

    def test_the_walk_up_passes_arms_shoulders_and_bodiless_bones_but_stops_at_legs(self):
        names = ["spine", "chest", "clavicle", "upperarm", "hand"]
        parents = [-1, 0, 1, 2, 3]
        bodies = {"spine": ("abdomen", 0.3), "chest": ("chest", 0.3), "clavicle": ("shoulder_left", 0.1),
                  "upperarm": ("arm_left", 0.1)}  # the hand has no body: it counts as none
        bodies["hand"] = ("none", 0.05)
        found = aud.hang_bones(names, parents, {"spine"}, bodies)
        self.assertIn(aud.HangBone("hand", "chest", "spine", 1), found)
        self.assertIn(aud.HangBone("upperarm", "chest", "spine", 1), found)
        self.assertEqual(aud.hang_bones(names, parents, {"spine", "chest"}, bodies), [])

    def test_a_walk_that_leaves_the_skeleton_is_no_hang(self):
        names, parents = ["root", "arm"], [-1, 0]
        bodies = {"root": ("none", 0.2), "arm": ("arm_left", 0.2)}
        self.assertEqual(aud.hang_bones(names, parents, {"root"}, bodies), [])

    def test_the_chain_reaches_depth_7_and_not_8(self):
        names = [f"b{i}" for i in range(9)]
        parents = [-1] + list(range(8))
        bodies = {"b8": ("legs", 0.1)}
        self.assertEqual(aud.hang_bones(names, parents, {"b1"}, bodies), [aud.HangBone("b8", "b8", "b1", 7)])
        self.assertEqual(aud.hang_bones(names, parents, {"b0"}, bodies), [])

    def test_unknown_body_part_names(self):
        self.assertEqual(aud.unknown_body_parts({"a": ("legs", 1), "b": ("quadrupedal_legs", 1), "c": ("", 1)}),
                         ["quadrupedal_legs"])


MONSTERS = """<base>
  <Monsters>
    <Monster id="biped" action_set="as_biped"><Flags IsHumanoid="true" /></Monster>
    <Monster id="biped_child" base_monster="biped" />
    <Monster id="biped_female" base_monster="biped" action_set="as_biped_female" />
    <Monster id="beast" action_set="as_beast"><Flags IsHumanoid="false" /></Monster>
    <Monster id="plain" action_set="as_plain" />
    <!-- <Monster id="ghost" action_set="as_ghost"><Flags IsHumanoid="true" /></Monster> -->
    <Monster id="lady" action_set="as_plain" female_action_set="as_lady"><Flags IsHumanoid="true" /></Monster>
  </Monsters>
</base>"""
SETS = """<action_sets>
  <action_set id="as_biped" skeleton="biped_skeleton" />
  <action_set id="as_biped_female" base_set="as_biped" />
  <action_set id="as_beast" skeleton="beast_skeleton" />
  <action_set id="as_plain" skeleton="plain_skeleton" />
  <action_set id="as_lady" skeleton="lady_skeleton" />
  <action_set id="as_ghost" skeleton="ghost_skeleton" />
</action_sets>"""


def write_module(root: Path, name: str, files: dict) -> Path:
    m = root / name
    for rel, text in files.items():
        p = m / "ModuleData" / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(text, encoding="utf-8")
    return m


class Humanoid(unittest.TestCase):
    def test_monsters_inherit_flags_and_sets_and_sets_inherit_skeletons(self):
        with tempfile.TemporaryDirectory() as d:
            m = write_module(Path(d), "M", {"monsters.xml": MONSTERS, "action_sets.xml": SETS})
            got = aud.humanoid_skeletons([m], [])
        self.assertEqual(got, {"biped_skeleton": {"biped", "biped_child", "biped_female"},
                               "plain_skeleton": {"lady"}, "lady_skeleton": {"lady"}})

    def test_a_later_module_wins_a_monster_id(self):
        with tempfile.TemporaryDirectory() as d:
            a = write_module(Path(d), "A", {"monsters.xml": MONSTERS, "action_sets.xml": SETS})
            b = write_module(Path(d), "B", {"m.xml": '<base><Monsters><Monster id="beast" action_set="as_beast">'
                                                     '<Flags IsHumanoid="true" /></Monster></Monsters></base>'})
            got = aud.humanoid_skeletons([a, b], [])
        self.assertEqual(got["beast_skeleton"], {"beast"})

    def test_an_xml_file_that_does_not_parse_is_named(self):
        with tempfile.TemporaryDirectory() as d:
            m = write_module(Path(d), "M", {"bad.xml": "<Monsters><Monster id='x'></Monsters>"})
            problems = []
            aud.humanoid_skeletons([m], problems)
        self.assertEqual(len(problems), 1)
        self.assertIn("bad.xml", problems[0])


def skeleton_row(name, jointed=frozenset({"l_thigh", "l_calf", "l_foot"}), **bodies):
    return (name, Path("M/Assets/x_geo.tpac"), LEG, LEG_PARENTS, set(jointed), leg_bodies(**bodies))


class AuditRun(unittest.TestCase):
    def run_audit(self, rows, humanoid, show_all=False):
        lines = []
        with mock.patch.object(aud, "read_skeletons", lambda module, problems: iter(rows)), \
                mock.patch.object(aud, "humanoid_skeletons", lambda modules, problems: humanoid):
            code = aud.audit([Path("M")], show_all, lines.append)
        return code, "\n".join(lines)

    def test_a_hang_on_a_humanoid_skeleton_fails(self):
        code, out = self.run_audit([skeleton_row("troll")], {"troll": {"hill_troll"}})
        self.assertEqual(code, 1)
        self.assertIn("HANG   M/Assets/x_geo.tpac troll, used by 1 humanoid monsters (hill_troll)", out)
        self.assertIn("l_toe0: no joint, ancestor l_foot at depth 1 has one", out)

    def test_a_hang_no_humanoid_uses_is_info_and_passes(self):
        code, out = self.run_audit([skeleton_row("horse")], {"human": {"human"}} | {})
        self.assertEqual(code, 1, "human is used and not read: UNREAD")
        code, out = self.run_audit([skeleton_row("horse"), skeleton_row("human", l_toe0=("legs", -1.0))],
                                   {"human": {"human"}})
        self.assertEqual(code, 0, out)
        self.assertNotIn("horse", out)
        code, out = self.run_audit([skeleton_row("horse"), skeleton_row("human", l_toe0=("legs", -1.0))],
                                   {"human": {"human"}}, show_all=True)
        self.assertEqual(code, 0)
        self.assertIn("info   M/Assets/x_geo.tpac horse, used by no humanoid monster", out)

    def test_a_clean_humanoid_skeleton_passes(self):
        code, out = self.run_audit([skeleton_row("human", jointed={"l_thigh", "l_calf", "l_foot", "l_toe0"})],
                                   {"human": {"human"}})
        self.assertEqual(code, 0, out)
        self.assertIn("1 skeletons read, 1 used by humanoid monsters", out)

    def test_an_unknown_body_part_on_a_humanoid_skeleton_is_unread(self):
        code, out = self.run_audit([skeleton_row("human", jointed={"l_thigh", "l_calf", "l_foot", "l_toe0"},
                                                 l_calf=("quadrupedal_legs", 0.3))], {"human": {"human"}})
        self.assertEqual(code, 1)
        self.assertIn("UNREAD M/Assets/x_geo.tpac human: body part names the engine enum does not have: "
                      "quadrupedal_legs", out)

    def test_a_humanoid_skeleton_in_no_package_is_unread(self):
        code, out = self.run_audit([skeleton_row("other", l_toe0=("legs", -1.0))], {"lost": {"m"}})
        self.assertEqual(code, 1)
        self.assertIn("UNREAD lost: a humanoid monster uses it, and no package in these modules holds it", out)

    def test_nothing_read_fails(self):
        code, out = self.run_audit([], {})
        self.assertEqual(code, 1)
        self.assertIn("FAIL: no skeleton was read", out)

    def test_a_missing_module_folder_is_refused(self):
        buf = io.StringIO()
        with redirect_stdout(buf):
            self.assertEqual(aud.main(["--module", str(Path(tempfile.gettempdir()) / "no_such_module_1682")]), 1)
        self.assertIn("ERROR: no module folder", buf.getvalue())


@unittest.skipUnless((aud.GAME_MODULES / "LOTRLOME_Armory").is_dir(), "needs the live install")
class LiveInstall(unittest.TestCase):
    def test_the_hill_troll_toes_hang_and_the_human_skeleton_is_clean(self):
        lines = []
        code = aud.audit([aud.GAME_MODULES / m for m in aud.DEFAULT_MODULES], False, lines.append)
        out = "\n".join(lines)
        self.assertEqual(code, 1, out)
        self.assertIn("troll_skeleton_a, used by", out)
        self.assertIn("l_toe0: no joint, ancestor l_foot at depth 1 has one", out)
        self.assertIn("r_toe0: no joint, ancestor r_foot at depth 1 has one", out)
        self.assertNotIn(" human_skeleton,", out)


if __name__ == "__main__":
    unittest.main()
