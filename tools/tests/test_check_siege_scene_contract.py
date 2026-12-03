"""Independent scene/prefab fixtures for the siege scene contract rules."""
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
sys.path.insert(0, str(Path(__file__).resolve().parent))

import check_siege_scene_contract as gate  # noqa: E402
from test_scene_bin import face, kit_file, navmesh_body  # noqa: E402


def script(name, variables=None):
    values = "".join(f'<variable name="{key}" value="{value}"/>'
                     for key, value in (variables or {}).items())
    return f'<scripts><script name="{name}"><variables>{values}</variables></script></scripts>'


def entity(name="prop", contents="", prefab="", position="0, 0, 0"):
    ref = f' prefab="{prefab}"' if prefab else ""
    return (f'<game_entity name="{name}"{ref}><transform position="{position}"/>'
            f'{contents}</game_entity>')


def tags(*names):
    return '<tags>' + ''.join(f'<tag name="{name}"/>' for name in names) + '</tags>'


def gates(distance, z=0):
    return (entity("outer", tags("outer_gate") + script("CastleGate"), position="10, 20, 0")
            + entity("inner", tags("inner_gate") + script("CastleGate"), position=f"10, {20 + distance}, {z}"))


class Fixture:
    def __init__(self, root):
        self.modules = root / "Modules"
        self.prefabs = self.modules / "Native" / "Prefabs"
        self.prefabs.mkdir(parents=True)
        (self.prefabs / "test.xml").write_text("<prefabs/>", encoding="utf-8")
        self.scenes = self.modules / "TAOM_Map" / "SceneObj"
        self.scenes.mkdir(parents=True)
        self.config_path = root / "siege_gate_link.json"
        self.config()

    def scene(self, contents, name="castle"):
        path = self.scenes / name / "scene.xscene"
        path.parent.mkdir(exist_ok=True)
        path.write_text(f"<scene><entities>{contents}</entities></scene>", encoding="utf-8")
        return path

    def prefab(self, contents):
        (self.prefabs / "test.xml").write_text(f"<prefabs>{contents}</prefabs>", encoding="utf-8")

    def config(self, enabled=True, names=()):
        self.config_path.write_text(json.dumps({"enabled": enabled, "scenes": list(names)}), encoding="utf-8")


def placed(prefab, position, contents="", scale="1, 1, 1", yaw=0.0):
    return (f'<game_entity prefab="{prefab}"><transform position="{position}" scale="{scale}" '
            f'rotation_euler="0, 0, {yaw}"/>{contents}</game_entity>')


def tower_scene(tag=None, barrier="0, 4, 8", yaw=0.0, kind="_barrier_04x04m", path="tower_path"):
    """A tower whose path ends at 0,0,0 and runs along +y, and one 4 m wide barrier."""
    values = {"PathEntityName": "tower_path"} | ({} if tag is None else {"BarrierTagToRemove": tag})
    entities = (entity("tower", script("SiegeTowerSpawner", values), position="0, -30, 0")
                + placed(kind, barrier, tags("landing"), "4, 1, 4", yaw))
    return (f'<scene><entities>{entities}</entities><Paths><path name="{path}"><points><point position="0, -30, 0"/>'
            '<point position="0, -10, 0"/><point position="0, 0, 0"/></points></path></Paths></scene>')


class SiegeSceneContractTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.fixture = Fixture(Path(temporary.name))
        self.enterContext(patch.multiple(gate, DEFAULT_SCENES=self.fixture.scenes,
                                        DEFAULT_MODULES=self.fixture.modules,
                                        DEFAULT_GATE_LINK=self.fixture.config_path))
        self.stdout, self.stderr = io.StringIO(), io.StringIO()
        self.enterContext(redirect_stdout(self.stdout))
        self.enterContext(redirect_stderr(self.stderr))

    def read_output(self):
        output = self.stdout.getvalue(), self.stderr.getvalue()
        self.stdout.seek(0)
        self.stdout.truncate(0)
        self.stderr.seek(0)
        self.stderr.truncate(0)
        return output


    def test_r1_matching_barrier_passes(self):
        for kind in ['SiegeTowerSpawner', 'SiegeLadderSpawner']:
            with self.subTest(kind=kind):
                self.fixture.scene(entity('tower', script(kind, {'BarrierTagToRemove': 'landing'}))
                                   + entity('barrier', tags('landing')))
                self.assertEqual(gate.main([]), 0)
                self.assertEqual(self.read_output()[0], 'PASS: 1 scene(s) read, 0 fault(s)\n')

    def test_r1_unset_barrier_is_a_note_not_a_fault(self):
        for kind in ['SiegeTowerSpawner', 'SiegeLadderSpawner']:
            for unset in ['empty', 'missing-variable', 'missing-value']:
                with self.subTest(kind=kind, unset=unset):
                    block = script(kind, {'BarrierTagToRemove': ''})
                    if unset == 'missing-variable':
                        block = script(kind)
                    if unset == 'missing-value':
                        block = script(kind, {'BarrierTagToRemove': 'x'}).replace(' value="x"', '')
                    self.fixture.scene(entity('tower', block))
                    self.assertEqual(gate.main(['--verbose']), 0)
                    out, err = self.read_output()
                    self.assertEqual(out, 'PASS: 1 scene(s) read, 0 fault(s)\n')
                    self.assertIn('NOTE: castle: R1: 1 spawner(s) leave BarrierTagToRemove empty', err)

    def test_r1_each_broken_value_fails_alone(self):
        for kind in ['SiegeTowerSpawner', 'SiegeLadderSpawner']:
            for fault in ['missing-tag', 'wrong-tag', 'comment']:
                with self.subTest(kind=kind, fault=fault):
                    block = script(kind, {'BarrierTagToRemove': 'bl' if fault == 'wrong-tag' else 'landing'})
                    barrier = '<!--' + entity('barrier', tags('landing')) + '-->' if fault == 'comment' else ''
                    if fault == 'wrong-tag':
                        barrier = entity('barrier', tags('tl'))
                    self.fixture.scene(entity('tower', block) + barrier)
                    self.assertEqual(gate.main([]), 1)
                    output = self.read_output()[0]
                    self.assertIn('castle: R1:', output)
                    self.assertIn("'tower'", output)
                    self.assertIn('BarrierTagToRemove', output)
                    self.assertIn('1 fault(s)', output)

    def test_r1_tag_in_another_scene_does_not_count(self):
        self.fixture.scene(entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'})))
        self.fixture.scene(entity('barrier', tags('landing')), 'other')
        self.assertEqual(gate.main([]), 1)
        self.assertIn('1 fault(s)', self.read_output()[0])

    def test_r1_inherits_prefab_scripts_and_tags(self):
        self.fixture.prefab(entity('tower_prefab', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'}))
                            + entity('barrier_prefab', tags('landing')))
        self.fixture.scene(entity('tower', prefab='tower_prefab') + entity('barrier', prefab='barrier_prefab'))
        self.assertEqual(gate.main([]), 0)

    def test_scene_tags_replace_prefab_tags_even_when_empty(self):
        for own_tags in [tags(), tags('other')]:
            with self.subTest(own_tags=own_tags):
                self.fixture.prefab(entity('barrier_prefab', tags('landing')))
                self.fixture.scene(entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'}))
                                   + entity('barrier', own_tags, prefab='barrier_prefab'))
                self.assertEqual(gate.main([]), 1)

    def test_scene_barrier_value_overrides_prefab(self):
        self.fixture.prefab(entity('tower_prefab', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'old'})))
        self.fixture.scene(entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'}),
                                  prefab='tower_prefab') + entity('barrier', tags('landing')))
        self.assertEqual(gate.main([]), 0)

    def test_one_wall_id_for_ground_and_debris_is_not_a_fault(self):
        ids = {"SideTag": "left", "_properGroundOutsideNavmeshID": "100", "_overDebrisOutsideNavmeshID": "100"}
        self.fixture.scene(entity("wall", script("WallSegment", ids)))
        self.assertEqual(gate.main([]), 0)

    def test_r2_distance_and_enabled_scene_list(self):
        for distance, listed, enabled, expected in [
            (4.9, True, True, 0), (4.9, False, True, 1), (5.1, False, True, 0),
            (4.9, True, False, 1), (5.1, False, False, 0), (5.0, False, True, 1),
        ]:
            with self.subTest(distance=distance, listed=listed, enabled=enabled, expected=expected):
                self.fixture.config(enabled, ['castle'] if listed else [])
                self.fixture.scene(gates(distance))
                self.assertEqual(gate.main([]), expected)
                output = self.read_output()[0]
                if expected:
                    self.assertIn('castle: R2:', output)
                    self.assertIn('siege_gate_link.json', output)
                    self.assertIn(f'{distance:.2f} m', output)

    def gate_scene(self, values, ids=(1, 462), level="siege", tag="inner_gate", prefab=""):
        path = self.fixture.scene(entity("door", prefab=prefab) if prefab else entity("door", tags(tag) + script("CastleGate", values)))
        path.write_text(path.read_text(encoding="utf-8").replace("<scene>", f'<scene><levels><level name="{level}" mask="16"/></levels>'), encoding="utf-8")
        verts = [(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)]
        (path.parent / "navmesh.bin").write_bytes(kit_file(navmesh_body(verts, 4, [face((0, 1, 2, 3), (0, 1, 2, 3), group=i, flags=16) for i in ids])))
        return path

    def test_r5_a_gate_needs_a_face_with_its_id(self):
        for values, ids, expected in [({"NavigationMeshId": 462}, (1, 462), 0), ({"NavigationMeshId": 462}, (1, 467), 1), ({"NavigationMeshId": -1}, (1,), 1),
                                      ({}, (1, 1000), 0), ({}, (1, 462), 1), ({"NavigationMeshId": 46}, (462,), 1),
                                      ({"NavigationMeshId": 5, "OpeningAnimationName": ""}, (1,), 0), ({"NavigationMeshId": 5, "OpeningAnimationName": "open"}, (1,), 1)]:
            for tag in ("inner_gate", "outer_gate"):
                with self.subTest(values=values, ids=ids, tag=tag):
                    self.gate_scene(values, ids, tag=tag)
                    self.assertEqual(gate.main([]), expected)
                    self.assertEqual(f"R5: {tag[:5]} gate 'door' names the navmesh id" in self.read_output()[0], bool(expected))

    def test_r5_a_face_of_the_peace_level_does_not_count(self):
        path = self.gate_scene({"NavigationMeshId": 462})
        (path.parent / "navmesh.bin").write_bytes(kit_file(navmesh_body([(0, 0, 0), (1, 0, 0), (1, 1, 0)], 3, [face((0, 1, 2), (0, 1, 2), group=462, flags=32)])))
        self.assertEqual(gate.main([]), 1)

    def test_r5_the_navmesh_file_can_name_the_scene_and_a_gate_with_both_tags_is_one_fault(self):
        path = self.gate_scene({"NavigationMeshId": 5})
        path.write_text(path.read_text(encoding="utf-8").replace('<tag name="inner_gate"/>', '<tag name="inner_gate"/><tag name="outer_gate"/>'), encoding="utf-8")
        self.fixture.config(True, ["castle"])
        self.assertEqual(gate.main([str(path.parent / "navmesh.bin"), str(path)]), 1)
        self.assertEqual(self.read_output()[0].count("R5:"), 1)

    def test_r5_a_bad_level_mask_and_an_absent_navmesh_on_the_command_line_are_no_verdict(self):
        path = self.gate_scene({"NavigationMeshId": 462})
        self.assertEqual(gate.main([str(path.parent.parent / "absent" / "navmesh.bin")]), 2)
        path.write_text(path.read_text(encoding="utf-8").replace('mask="16"', 'mask="x"'), encoding="utf-8")
        self.assertEqual(gate.main([]), 2)

    def test_r5_takes_the_id_of_the_prefab(self):
        self.fixture.prefab(entity("door_prefab", tags("inner_gate") + script("CastleGate", {"NavigationMeshId": 462})))
        for ids, expected in [((462,), 0), ((1000,), 1)]:
            with self.subTest(ids):
                self.gate_scene({}, ids, prefab="door_prefab")
                self.assertEqual(gate.main([]), expected)

    def test_r5_is_judged_only_with_a_siege_level_and_a_navmesh(self):
        self.gate_scene({"NavigationMeshId": 5}, level="civilian")
        self.assertEqual(gate.main([]), 0)
        (self.gate_scene({"NavigationMeshId": 5}).parent / "navmesh.bin").unlink()
        self.read_output()
        self.assertEqual(gate.main(["--verbose"]), 0)
        self.assertIn("R5 is not judged: the scene has no navmesh.bin", self.read_output()[1])

    def test_r5_an_unreadable_navmesh_is_no_verdict(self):
        (self.gate_scene({"NavigationMeshId": 462}).parent / "navmesh.bin").write_bytes(b"XXXX")
        self.assertEqual(gate.main([]), 2)
        self.assertIn("R5 is not judged", self.read_output()[1])

    def test_r2_distance_is_horizontal(self):
        self.fixture.scene(gates(4.9, z=200))
        self.assertEqual(gate.main([]), 1)

    def test_r2_prefab_gate_tags_and_scripts_are_inherited(self):
        self.fixture.prefab(entity('inner_prefab', tags('inner_gate') + script('CastleGate'))
                            + entity('outer_prefab', tags('outer_gate') + script('CastleGate')))
        self.fixture.scene(entity('inner', prefab='inner_prefab', position='0, 4.9, 0')
                           + entity('outer', prefab='outer_prefab'))
        self.assertEqual(gate.main([]), 1)

    def test_r2_own_tags_replace_inner_gate_prefab_tags(self):
        self.fixture.prefab(entity('inner_prefab', tags('inner_gate') + script('CastleGate')))
        self.fixture.scene(entity('inner', tags('ordinary'), prefab='inner_prefab')
                           + entity('outer', tags('outer_gate') + script('CastleGate')))
        self.assertEqual(gate.main([]), 0)

    def test_r2_tag_without_castle_gate_script_does_not_count(self):
        self.fixture.scene(gates(4.9).replace(script('CastleGate'), ''))
        self.assertEqual(gate.main([]), 0)

    def test_r2_scene_names_match_exactly_as_the_runtime_does(self):
        self.fixture.scene(gates(4.9))
        for names, expected in [(['castle'], 0), (['CASTLE'], 1), (['castle '], 1)]:
            with self.subTest(names=names):
                self.fixture.config(names=names)
                self.assertEqual(gate.main([]), expected)
                self.read_output()

    def test_repeated_slot_weighs_the_prefab_child_it_targets(self):
        self.fixture.prefab(entity('group_prefab', '<children>' + entity('barrier', tags('landing')) + '</children>'))
        repeated = '<children><game_entity _index_="0"/><game_entity _index_="0"><tags/></game_entity></children>'
        tower = entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'}))
        self.fixture.scene(entity('group', repeated, prefab='group_prefab') + tower)
        self.assertEqual(gate.main([]), 2)
        self.assertIn('ERROR: castle: entity', self.read_output()[1])
        self.fixture.scene(entity('group', repeated, prefab='group_prefab'))
        self.assertEqual(gate.main([]), 0)

    def test_repeated_slot_weighs_the_first_override(self):
        self.fixture.prefab(entity('group_prefab', '<children>' + entity('piece') + '</children>'))
        repeated = f'<children><game_entity _index_="0">{tags("landing")}</game_entity><game_entity _index_="0"><tags/></game_entity></children>'
        self.fixture.scene(entity('group', repeated, prefab='group_prefab')
                           + entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'})))
        self.assertEqual(gate.main([]), 2)

    def test_named_file_does_not_scan_other_scenes(self):
        good = self.fixture.scene(entity(), 'good')
        self.fixture.scene(gates(4.9), 'bad')
        self.assertEqual(gate.main([str(good)]), 0)
        self.assertEqual(self.read_output()[0], 'PASS: 1 scene(s) read, 0 fault(s)\n')

    def test_repeated_scene_folders(self):
        self.fixture.scene(entity())
        other = self.fixture.scenes.parent / 'other'
        (other / 'another').mkdir(parents=True)
        (other / 'another' / 'scene.xscene').write_text('<scene/>', encoding='utf-8')
        self.assertEqual(gate.main(['--scenes', str(self.fixture.scenes), '--scenes', str(other)]), 0)
        self.assertEqual(self.read_output()[0], 'PASS: 2 scene(s) read, 0 fault(s)\n')

    def test_bad_scene_input_is_no_verdict(self):
        for failure in ['missing-folder', 'empty-folder', 'missing-file', 'wrong-file', 'bad-xml']:
            with self.subTest(failure=failure):
                args = []
                if failure == 'missing-folder':
                    args = ['--scenes', str(self.fixture.scenes / 'absent')]
                elif failure == 'missing-file':
                    args = [str(self.fixture.scenes / 'scene.xscene')]
                elif failure == 'wrong-file':
                    args = [str(self.fixture.config_path)]
                elif failure == 'bad-xml':
                    self.fixture.scene('').write_text('<scene>', encoding='utf-8')
                self.assertEqual(gate.main(args), 2)
                out, err = self.read_output()
                self.assertNotIn('PASS', out)
                self.assertIn('No verdict:', err)

    def test_unreadable_or_malformed_config_is_no_verdict(self):
        for config in [None, '{', '{}', '[]', '{"enabled": "false", "scenes": []}',
                       '{"enabled": true, "scenes": "castle"}', '{"enabled": true, "scenes": [null]}']:
            with self.subTest(config=config):
                self.fixture.scene(gates(4.9))
                if config is None:
                    self.fixture.config_path.unlink()
                else:
                    self.fixture.config_path.write_text(config, encoding='utf-8')
                self.assertEqual(gate.main([]), 2)
                out, err = self.read_output()
                self.assertNotIn('PASS', out)
                self.assertIn('siege_gate_link.json', err)

    def test_missing_prefab_with_rule_data_is_no_verdict(self):
        self.fixture.scene(entity(contents=tags('inner_gate') + script('CastleGate'), prefab='not_installed'))
        self.assertEqual(gate.main([]), 2)
        self.assertIn('ERROR: castle: prefab not found: \'not_installed\'', self.read_output()[1])

    def test_missing_decorative_prefab_is_a_note(self):
        self.fixture.scene(entity(prefab='not_installed'))
        self.assertEqual(gate.main(['--verbose']), 0)
        out, err = self.read_output()
        self.assertEqual(out, 'PASS: 1 scene(s) read, 0 fault(s)\n')
        self.assertIn('NOTE: castle: prefab not found: \'not_installed\'', err)

    def test_missing_prefab_holding_a_named_barrier_tag_is_no_verdict(self):
        self.fixture.scene(entity(contents=tags('landing'), prefab='not_installed')
                           + entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'})))
        self.assertEqual(gate.main([]), 2)

    def test_child_slot_problem_is_judged_by_its_contents(self):
        self.fixture.prefab(entity('wall_prefab', '<children>' + entity('piece') + '</children>'))
        for contents, expected in [('<tags/>', 0), (tags('inner_gate') + script('CastleGate'), 2)]:
            with self.subTest(expected=expected):
                child = f'<children><game_entity _index_="5">{contents}</game_entity></children>'
                self.fixture.scene(entity('wall', child, prefab='wall_prefab'))
                self.assertEqual(gate.main(['--verbose']), expected)
                err = self.read_output()[1]
                self.assertIn('child _index_=5', err)
                self.assertIn('ERROR:' if expected == 2 else 'NOTE:', err)

    def judge(self, xml, name='castle'):
        self.fixture.scene('', name).write_text(xml, encoding='utf-8')
        self.fixture.prefab(entity('_barrier_04x04m') + entity('_barrier_passage_04x04m') + entity('crate'))
        code = gate.main([])
        return code, self.read_output()

    def test_r3_tower_without_a_tag_against_a_barrier_fails(self):
        for tag in [None, '', ' ']:
            with self.subTest(tag=tag):
                code, (out, _) = self.judge(tower_scene(tag))
                self.assertEqual(code, 1)
                self.assertIn("castle: R3: SiegeTowerSpawner 'tower'", out)
                self.assertIn("'_barrier_04x04m' at 0.0, 4.0, 8.0", out)

    def test_r3_is_silent_off_the_landing_and_on_a_tagged_tower(self):
        for label, xml in {
            'tagged tower': tower_scene('landing'),
            'too near': tower_scene(barrier='0, 0.9, 8'), 'too far': tower_scene(barrier='0, 6.1, 8'),
            'beside the line': tower_scene(barrier='2.1, 4, 8'), 'on the ground': tower_scene(barrier='0, 4, 2.9'),
            'above the tower': tower_scene(barrier='0, 4, 16.1'), 'behind': tower_scene(barrier='0, -4, 8'),
            'a side rail': tower_scene(yaw=1.5708), 'a passage': tower_scene(kind='_barrier_passage_04x04m'),
            'a crate': tower_scene(kind='crate'), 'no such path': tower_scene(path='other'),
        }.items():
            with self.subTest(label):
                self.assertEqual(self.judge(xml)[0], 0)

    def test_r3_edges_of_the_landing_are_inside(self):
        for barrier in ['0, 1, 8', '0, 6, 8', '2, 4, 8', '-2, 4, 8', '0, 4, 3', '0, 4, 16']:
            with self.subTest(barrier):
                self.assertEqual(self.judge(tower_scene(barrier=barrier))[0], 1)

    def test_r3_unreadable_numbers_are_no_verdict_only_for_an_untagged_tower(self):
        for old, new, what in [('"0, 0, 0"/></points>', '"0, x, 0"/></points>', "path 'tower_path'"),
                               ('<point position="0, 0, 0"/></points>', '<point/></points>', "path 'tower_path'"),
                               ('position="0, 4, 8"', 'position="0, 4"', "barrier '_barrier_04x04m'")]:
            with self.subTest(what):
                code, (_, err) = self.judge(tower_scene().replace(old, new))
                self.assertEqual(code, 2)
                self.assertIn(what, err)
                self.assertEqual(self.judge(tower_scene('landing').replace(old, new))[0], 0)

    def test_r3_mirrored_barrier_has_its_full_width(self):
        self.assertEqual(self.judge(tower_scene().replace('scale="4, 1, 4"', 'scale="-4, 1, 4"'))[0], 1)

    def test_r4_hidden_gate_fails_and_a_hidden_prop_does_not(self):
        gate_block = tags('inner_gate') + script('CastleGate')
        hidden = entity('spare', gate_block).replace('<game_entity ', '<game_entity visible="false" ', 1)
        group = f'<game_entity name="group" visible="false"><children>{entity("spare", gate_block)}</children></game_entity>'
        hidden_prefab = entity('hidden_prefab', gate_block).replace('<game_entity ', '<game_entity visible="false" ', 1)
        self.fixture.prefab(entity('gate_prefab', gate_block) + hidden_prefab)
        child = f'<game_entity name="group"><children>{hidden}</children></game_entity>'
        shown = entity('spare', prefab='hidden_prefab').replace('<game_entity ', '<game_entity visible="true" ', 1)
        inherited = entity('spare', prefab='gate_prefab').replace('<game_entity ', '<game_entity visible="false" ', 1)
        for label, xml, expected in [('own', hidden, 1), ('under a hidden parent', group, 1), ('from a prefab', inherited, 1),
                                     ('a hidden child', child, 1), ('hidden in its prefab', entity('spare', prefab='hidden_prefab'), 1),
                                     ('its prefab hides it, the scene shows it', shown, 0),
                                     ('shown', hidden.replace('"false"', '"true"'), 0), ('no gate tag', hidden.replace('inner_gate', 'keep'), 0),
                                     ('no gate script', hidden.replace('CastleGate', 'Other'), 0)]:
            with self.subTest(label):
                self.fixture.scene(xml)
                self.assertEqual(gate.main([]), expected)
                out = self.read_output()[0]
                self.assertEqual('R4: hidden gate' in out, bool(expected))

    def test_each_rule_marker_alone_makes_a_missing_prefab_unjudged(self):
        for contents in [script('SiegeTowerSpawner', {'SideTag': 'left'}), script('SiegeLadderSpawner', {'SideTag': 'left'}),
                         script('CastleGate'), tags('inner_gate'), tags('outer_gate'),
                         script('Other', {'BarrierTagToRemove': 'x'})]:
            with self.subTest(contents):
                self.fixture.scene(entity(contents=contents, prefab='not_installed'))
                self.assertEqual(gate.main([]), 2)
                self.read_output()

    def test_bad_slot_weighs_what_the_child_prefab_holds(self):
        self.fixture.prefab(entity('wall_prefab', '<children>' + entity('piece') + '</children>')
                            + entity('barrier_prefab', tags('landing')))
        child = '<children><game_entity prefab="barrier_prefab" _index_="5"/></children>'
        tower = entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'}))
        self.fixture.scene(entity('wall', child, prefab='wall_prefab') + tower)
        self.assertEqual(gate.main([]), 2)
        self.read_output()
        self.fixture.scene(entity('wall', child, prefab='wall_prefab'))
        self.assertEqual(gate.main([]), 0)

    def test_malformed_slots_are_no_crash(self):
        self.fixture.prefab(entity('wall_prefab', '<children>' + entity('piece') + '</children>'))
        for index in ['--0', '-1', 'x', '', '1.0', chr(0xB2)]:
            with self.subTest(index):
                self.fixture.scene(entity('wall', f'<children><game_entity _index_="{index}"/></children>', prefab='wall_prefab'))
                self.assertEqual(gate.main(['--verbose']), 0)
                self.assertIn('not a free slot', self.read_output()[1])

    def test_problem_inside_a_prefab_reaches_every_scene(self):
        self.fixture.prefab(entity('wall_prefab', tags('inner_gate') + script('CastleGate'), prefab='not_installed'))
        self.fixture.scene(entity('wall', prefab='wall_prefab'), 'first')
        self.fixture.scene(entity('wall', prefab='wall_prefab'), 'second')
        self.assertEqual(gate.main([]), 2)
        err = self.read_output()[1]
        self.assertIn('ERROR: first: prefab not found', err)
        self.assertIn('ERROR: second: prefab not found', err)

    def test_cyclic_prefab_is_no_verdict(self):
        self.fixture.prefab(entity('a', prefab='b') + entity('b', prefab='a'))
        self.fixture.scene(entity('wall', prefab='a'))
        self.assertEqual(gate.main([]), 2)
        self.assertIn('cyclic prefab reference: a -> b -> a', self.read_output()[1])

    def test_ambiguous_prefab_counts_what_a_definition_inherits(self):
        self.fixture.prefab(entity('gate_base', tags('inner_gate') + script('CastleGate')) + entity('twin', prefab='gate_base'))
        other = self.fixture.modules / 'Other' / 'Prefabs'
        other.mkdir(parents=True)
        (other / 'twin.xml').write_text('<prefabs>' + entity('twin') + '</prefabs>', encoding='utf-8')
        self.fixture.scene(entity('wall', prefab='twin'))
        self.assertEqual(gate.main([]), 2)
        self.assertIn('conflicting definitions', self.read_output()[1])

    def test_modules_folder_without_prefabs_is_no_verdict(self):
        self.fixture.scene(entity())
        empty = self.fixture.modules.parent / 'Empty'
        empty.mkdir()
        self.assertEqual(gate.main(['--modules', str(empty)]), 2)
        self.assertIn('no prefab XML under', self.read_output()[1])
        self.assertEqual(gate.main(['--modules', str(empty / 'absent')]), 2)
        self.assertIn('module folder not found', self.read_output()[1])

    def nested(self, distance, parent):
        """The outer gate at the origin and the inner gate as a child, 'distance' along x of its parent."""
        child = entity('inner', tags('inner_gate') + script('CastleGate'), position=f'{distance}, 0, 0')
        return (entity('outer', tags('outer_gate') + script('CastleGate'))
                + f'<game_entity name="group">{parent}<children>{child}</children></game_entity>')

    def test_r2_measures_x_and_a_scaled_parent(self):
        for scale, expected in [('1, 1, 1', 1), ('2, 1, 1', 0)]:
            with self.subTest(scale):
                self.fixture.scene(self.nested(4, f'<transform position="0, 0, 0" scale="{scale}"/>'))
                self.assertEqual(gate.main([]), expected)
                self.read_output()

    def test_r2_unplaced_gate_counts_only_where_the_pair_is_at_stake(self):
        turned = '<transform position="0, 0, 0" rotation_euler="0, 0, 1"/>'
        self.fixture.scene(self.nested(4, turned))
        self.assertEqual(gate.main([]), 2)
        self.assertIn("R2: cannot locate gate 'inner'", self.read_output()[1])
        self.fixture.config(names=['castle'])
        self.assertEqual(gate.main([]), 0)
        self.fixture.config()
        self.fixture.scene(self.nested(4, turned).replace('outer_gate', 'other'))
        self.assertEqual(gate.main([]), 0)

    def test_a_relative_scene_path_keeps_its_scene_name(self):
        path = self.fixture.scene(gates(4.9))
        self.fixture.config(names=['castle'])
        before = os.getcwd()
        self.addCleanup(os.chdir, before)
        os.chdir(path.parent)
        self.assertEqual(gate.main(['scene.xscene']), 0)
        os.chdir(before)

    def test_notes_are_counted_unless_verbose(self):
        self.fixture.scene(entity(prefab='not_installed') + entity(prefab='also_not_installed'))
        self.assertEqual(gate.main([]), 0)
        self.assertEqual(self.read_output()[1], 'NOTE: castle: 2 note(s); --verbose lists them\n')
        self.assertEqual(gate.main(['--verbose']), 0)
        self.assertEqual(self.read_output()[1].count('NOTE: castle: prefab not found'), 2)

    def test_a_crash_is_exit_3(self):
        tool = Path(gate.__file__)
        code = f"import runpy, sys; sys.argv = ['x', '--scenes', 'y']; import pathlib; pathlib.Path.is_dir = lambda s: 1 / 0; runpy.run_path({str(tool)!r}, run_name='__main__')"
        done = subprocess.run([sys.executable, '-c', code], capture_output=True, text=True, cwd=tool.parent)
        self.assertEqual(done.returncode, 3)
        self.assertIn('ZeroDivisionError', done.stderr)

    def test_problem_is_reported_for_every_scene_that_meets_it(self):
        self.fixture.prefab(entity('wall_prefab', '<children>' + entity('piece') + '</children>'))
        child = '<children><game_entity _index_="5"><tags/></game_entity></children>'
        self.fixture.scene(entity('wall', child, prefab='wall_prefab'), 'first')
        self.fixture.scene(entity('wall', child, prefab='wall_prefab'), 'second')
        self.assertEqual(gate.main(['--verbose']), 0)
        err = self.read_output()[1]
        self.assertIn('NOTE: first: entity', err)
        self.assertIn('NOTE: second: entity', err)

    def test_bad_prefab_xml_is_no_verdict(self):
        self.fixture.scene(entity())
        (self.fixture.modules / 'Native' / 'Prefabs' / 'test.xml').write_text('<prefabs>', encoding='utf-8')
        self.assertEqual(gate.main([]), 2)
        self.assertIn('test.xml', self.read_output()[1])

    def test_gate_never_changes_input_bytes(self):
        self.fixture.scene(gates(4.9))
        paths = [*self.fixture.modules.rglob('*'), self.fixture.config_path]
        before = {path: path.read_bytes() for path in paths if path.is_file()}
        self.assertEqual(gate.main([]), 1)
        self.assertEqual({path: path.read_bytes() for path in before}, before)

    def test_scene_other_script_keeps_prefab_tower_script(self):
        self.fixture.prefab(entity('tower_prefab', script('SiegeTowerSpawner',
                                                        {'BarrierTagToRemove': 'absent'})))
        self.fixture.scene(entity('tower', script('DestructableComponent', {'MaxHitPoint': '100'}),
                                  prefab='tower_prefab'))
        self.assertEqual(1, gate.main([]))
        self.assertIn('castle: R1:', self.read_output()[0])

    def test_scene_variable_keeps_other_prefab_variables(self):
        self.fixture.prefab(entity('tower_prefab', script('SiegeTowerSpawner',
                                                        {'BarrierTagToRemove': 'absent'})))
        self.fixture.scene(entity('tower', script('SiegeTowerSpawner', {'SideTag': 'left'}),
                                  prefab='tower_prefab'))
        self.assertEqual(1, gate.main([]))
        self.assertIn('absent', self.read_output()[0])

    def test_sparse_child_override_preserves_omitted_tower(self):
        children = (entity('barrier', tags('irrelevant'))
                    + entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'absent'})))
        self.fixture.prefab(entity('group_prefab', '<children>' + children + '</children>'))
        override = '<children><game_entity _index_="0"><tags/></game_entity></children>'
        self.fixture.scene(entity('group', override, prefab='group_prefab'))
        self.assertEqual(1, gate.main([]))
        self.assertIn('tower', self.read_output()[0])

    def test_sparse_child_override_keeps_omitted_barrier(self):
        children = entity('decoration') + entity('barrier', tags('landing'))
        self.fixture.prefab(entity('group_prefab', '<children>' + children + '</children>'))
        override = '<children><game_entity _index_="0"><tags/></game_entity></children>'
        self.fixture.scene(entity('group', override, prefab='group_prefab')
                           + entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'})))
        self.assertEqual(0, gate.main([]))
        self.assertEqual('PASS: 1 scene(s) read, 0 fault(s)\n', self.read_output()[0])

    def test_sparse_child_override_replaces_inherited_tags(self):
        self.fixture.prefab(entity('group_prefab', '<children>'
                                  + entity('barrier', tags('landing')) + '</children>'))
        override = '<children><game_entity _index_="0"><tags/></game_entity></children>'
        self.fixture.scene(entity('group', override, prefab='group_prefab')
                           + entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'})))
        self.assertEqual(1, gate.main([]))
        self.assertIn('castle: R1:', self.read_output()[0])

    def test_ambiguous_referenced_prefab_is_no_verdict(self):
        self.fixture.prefab(entity('duplicate', tags('first')))
        other = self.fixture.modules / 'TAOM_Map' / 'Prefabs'
        other.mkdir()
        (other / 'duplicate.xml').write_text('<prefabs>' + entity('duplicate', tags('second'))
                                            + '</prefabs>', encoding='utf-8')
        self.fixture.scene(entity(prefab='duplicate')
                           + entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'second'})))
        self.assertEqual(2, gate.main([]))
        out, err = self.read_output()
        self.assertNotIn('PASS', out)
        self.assertIn('duplicate', err)
        self.assertIn('No verdict:', err)

    def test_ambiguous_decorative_prefab_is_a_note(self):
        self.fixture.prefab(entity('duplicate', tags('first')))
        other = self.fixture.modules / 'TAOM_Map' / 'Prefabs'
        other.mkdir()
        (other / 'duplicate.xml').write_text('<prefabs>' + entity('duplicate', tags('second'))
                                            + '</prefabs>', encoding='utf-8')
        self.fixture.scene(entity(prefab='duplicate'))
        self.assertEqual(0, gate.main(['--verbose']))
        out, err = self.read_output()
        self.assertEqual(out, 'PASS: 1 scene(s) read, 0 fault(s)\n')
        self.assertIn("NOTE: castle: ambiguous prefab 'duplicate'", err)

    def test_ambiguous_prefab_with_gate_data_is_no_verdict(self):
        self.fixture.prefab(entity('duplicate', tags('inner_gate') + script('CastleGate')))
        other = self.fixture.modules / 'TAOM_Map' / 'Prefabs'
        other.mkdir()
        (other / 'duplicate.xml').write_text('<prefabs>' + entity('duplicate', tags('outer_gate') + script('CastleGate'))
                                            + '</prefabs>', encoding='utf-8')
        self.fixture.scene(entity(prefab='duplicate'))
        self.assertEqual(2, gate.main([]))

    def test_gate_below_rotated_parent_is_no_verdict(self):
        child = entity('inner', tags('inner_gate') + script('CastleGate'), position='0, 4.9, 0')
        parent = ('<game_entity name="parent"><transform position="0, 0, 0" '
                  'rotation_euler="0, 0, 1.570796"/><children>' + child + '</children></game_entity>')
        self.fixture.scene(parent + entity('outer', tags('outer_gate') + script('CastleGate')))
        self.assertEqual(2, gate.main([]))
        out, err = self.read_output()
        self.assertNotIn('PASS', out)
        self.assertIn('No verdict:', err)

    def test_duplicate_prefab_child_slot_changes_are_ambiguous(self):
        children = entity('landing', tags('landing')) + entity('other', tags('other'))
        base = entity('base', '<children>' + children + '</children>')
        first = entity('derived', '<children><game_entity _index_="1"><tags/></game_entity></children>',
                       prefab='base')
        second = entity('derived', '<children><game_entity _index_="0"><tags/></game_entity></children>',
                        prefab='base')
        self.fixture.prefab(base + first)
        (self.fixture.prefabs / 'variant.xml').write_text('<prefabs>' + second + '</prefabs>', encoding='utf-8')
        self.fixture.scene(entity('group', prefab='derived')
                           + entity('tower', script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'})))
        self.assertEqual(2, gate.main([]))
        out, err = self.read_output()
        self.assertNotIn('PASS', out)
        self.assertIn('derived', err)
        self.assertIn('No verdict:', err)

    def test_nonfinite_computed_gate_position_is_no_verdict(self):
        inner = entity('inner', tags('inner_gate') + script('CastleGate'), position='1e308, 0, 0')
        parent = entity('parent', '<children>' + inner + '</children>', position='1e308, 0, 0')
        self.fixture.scene(parent + entity('outer', tags('outer_gate') + script('CastleGate')))
        self.assertEqual(2, gate.main([]))
        out, err = self.read_output()
        self.assertNotIn('PASS', out)
        self.assertIn('No verdict:', err)

    def test_prefab_script_formatting_differences_are_not_ambiguous(self):
        original = script('SiegeTowerSpawner', {'BarrierTagToRemove': 'landing'})
        alternatives = [
            original.replace('><', '>\n    <'),
            original.replace('name="BarrierTagToRemove" value="landing"',
                             'value="landing" name="BarrierTagToRemove"'),
        ]
        for alternate in alternatives:
            with self.subTest(alternate=alternate):
                self.fixture.prefab(entity('tower_prefab', original))
                (self.fixture.prefabs / 'variant.xml').write_text(
                    '<prefabs>' + entity('tower_prefab', alternate) + '</prefabs>', encoding='utf-8')
                self.fixture.scene(entity('tower', prefab='tower_prefab') + entity('barrier', tags('landing')))
                self.assertEqual(0, gate.main([]))
                out, err = self.read_output()
                self.assertEqual('PASS: 1 scene(s) read, 0 fault(s)\n', out)
                self.assertEqual('', err)

    def test_nested_gate_parent_translation_is_applied(self):
        for distance, expected in [(4.9, 1), (5.1, 0)]:
            with self.subTest(distance=distance):
                inner = entity('inner', tags('inner_gate') + script('CastleGate'), position=f'0, {distance}, 0')
                parent = entity('parent', '<children>' + inner + '</children>', position='100, 200, 0')
                outer = entity('outer', tags('outer_gate') + script('CastleGate'), position='100, 200, 0')
                self.fixture.scene(parent + outer)
                self.assertEqual(expected, gate.main([]))
                out, err = self.read_output()
                self.assertEqual('', err)
                if expected:
                    self.assertIn('4.90 m', out)
                else:
                    self.assertEqual('PASS: 1 scene(s) read, 0 fault(s)\n', out)


if __name__ == '__main__':
    unittest.main()
