"""Small independent fixtures for the read-only settlement scene census."""
import io
import json
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import scene_census as census  # noqa: E402


def entity(tags=(), scripts=(), children="", attributes=""):
    return (f'<game_entity {attributes}><tags>'
            + ''.join(f'<tag name="{t}"/>' for t in tags) + '</tags><scripts>'
            + ''.join(f'<script name="{s}"/>' for s in scripts)
            + f'</scripts><children>{children}</children></game_entity>')


def settlement(kind, scenes, extra=""):
    component = '<Village/>' if kind == 'village' else f'<Town is_castle="{str(kind == "castle").lower()}"/>'
    location = 'village_center' if kind == 'village' else 'center'
    attributes = ' '.join(f'{key}="{value}"' for key, value in scenes.items())
    return (f'<Settlement><Components>{component}</Components><Locations>'
            f'<Location id="{location}" {attributes}/>{extra}</Locations></Settlement>')


class SceneCensusTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.modules = Path(self.temp.name) / 'Modules'
        for name in ('Native', 'SandBox', 'SandBoxCore'):
            (self.modules / name / 'SceneObj').mkdir(parents=True)
            (self.modules / name / 'Prefabs').mkdir()
        self.settlements = self.modules / 'SandBox/ModuleData/settlements.xml'
        self.settlements.parent.mkdir()
        self.write_settlements(settlement('village', {'scene_name': 'plain'}))
        self.scene('plain')

    def write_settlements(self, *items, path=None):
        path = path or self.settlements
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text('<Settlements>' + ''.join(items) + '</Settlements>', encoding='utf-8')
        return path

    def scene(self, name, entities='', paths=(), module='SandBox', raw=None):
        path = self.modules / module / 'SceneObj' / name / 'scene.xscene'
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(raw if raw is not None else
                        '<scene><entities>' + entities + '</entities><Paths>'
                        + ''.join(f'<path name="{p}"/>' for p in paths)
                        + '</Paths></scene>', encoding='utf-8')
        return path

    def prefab(self, content, module='Native', filename='test.xml'):
        path = self.modules / module / 'Prefabs' / filename
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text('<prefabs>' + content + '</prefabs>', encoding='utf-8')
        return path

    def run_tool(self, *args, kind='village', as_json=True):
        out, err = io.StringIO(), io.StringIO()
        argv = ['--kind', kind, '--modules', str(self.modules), *map(str, args)]
        if as_json:
            argv.append('--json')
        with redirect_stdout(out), redirect_stderr(err):
            code = census.main(argv)
        return code, json.loads(out.getvalue()) if as_json else out.getvalue(), err.getvalue()

    @staticmethod
    def rows(report):
        return {(row['type'], row['name']): row for row in report['rows']}

    def test_kind_comes_from_components_and_only_exterior_locations(self):
        self.write_settlements(
            settlement('village', {'scene_name': 'castle_named_village'},
                       '<Location id="tavern" scene_name="tavern"/>'),
            settlement('castle', {'scene_name': 'village_named_castle',
                                  'scene_name_1': 'upgrade', 'scene_name_2': 'upgrade',
                                  'scene_name_3': 'third'},
                       '<Location id="lordshall" scene_name="interior"/>'),
            settlement('town', {'scene_name': 'castle_named_town'},
                       '<Location id="arena" scene_name="arena"/>'))
        for name in ('castle_named_village', 'village_named_castle', 'upgrade', 'third',
                     'castle_named_town', 'tavern', 'interior', 'arena', 'town_test'):
            self.scene(name)
        for kind, expected in (('village', ['castle_named_village']),
                               ('castle', ['third', 'upgrade', 'village_named_castle']),
                               ('town', ['castle_named_town'])):
            with self.subTest(kind=kind):
                code, report, err = self.run_tool('--list', kind=kind)
                self.assertEqual((0, ''), (code, err))
                self.assertEqual(expected, [s['name'] for s in report['scenes']])
                self.assertEqual(len(expected), report['scene_count'])

    def test_prefab_inheritance_nested_instances_and_child_slot_override(self):
        self.prefab('<game_entity name="base"><tags><tag name="inherited"/></tags>'
                    '<scripts><script name="Usable"/></scripts><children>'
                    + entity(('old',), ('ChildScript',)) + '</children></game_entity>'
                    '<game_entity name="derived" prefab="base"/>')
        self.scene('plain', '<game_entity prefab="DERIVED"><children>'
                   + entity(('new',), ('ChildScript', 'Added'), attributes='_index_="0"')
                   + '</children></game_entity><game_entity prefab="derived"/>')
        code, report, err = self.run_tool('--all')
        self.assertEqual((0, ''), (code, err))
        rows = self.rows(report)
        self.assertEqual(2, rows['tag', 'inherited']['min'])
        self.assertEqual(1, rows['tag', 'old']['min'])
        self.assertEqual(1, rows['tag', 'new']['min'])
        self.assertEqual(2, rows['script', 'ChildScript']['min'])
        self.assertEqual(2, rows['script', 'Usable']['min'])

    def test_own_tags_replace_inherited_and_empty_tags_clear_them(self):
        self.prefab(entity(('inherited',), ('Keep',), attributes='name="base"'))
        self.scene('plain', entity(('own',), ('Keep',), attributes='prefab="base"')
                   + '<game_entity prefab="base"><tags/></game_entity>')
        code, report, _ = self.run_tool('--all')
        self.assertEqual(0, code)
        rows = self.rows(report)
        self.assertNotIn(('tag', 'inherited'), rows)
        self.assertEqual(1, rows['tag', 'own']['max'])
        self.assertEqual(2, rows['script', 'Keep']['max'])

    def test_shares_medians_and_minimum_use_only_scenes_holding_the_row(self):
        self.write_settlements(*(settlement('village', {'scene_name': n}) for n in ('a', 'b', 'c')))
        self.scene('a', entity(('common',)) * 2, ('walk', 'walk'))
        self.scene('b', entity(('common',)) * 5, ('walk',))
        self.scene('c', entity(('rare',)), ('walk',))
        code, report, _ = self.run_tool('--all')
        self.assertEqual(0, code)
        common = self.rows(report)['tag', 'common']
        self.assertEqual((2, 2 / 3, 2, 3.5, 5),
                         tuple(common[k] for k in ('scenes', 'share', 'min', 'median', 'max')))
        self.assertEqual('walk', report['rows'][0]['name'])
        self.assertEqual((1, 1, 2), tuple(report['rows'][0][k] for k in ('min', 'median', 'max')))
        _, filtered, _ = self.run_tool()
        self.assertEqual({('path', 'walk')}, set(self.rows(filtered)))
        _, filtered, _ = self.run_tool('--min-share', '0.6666666666666666')
        self.assertIn(('tag', 'common'), self.rows(filtered))

    def test_compare_only_missing_or_below_minimum_at_cut(self):
        self.scene('plain', entity(('enough', 'few', 'missing'), ('Same',)) * 3,
                   ('missing_path',))
        other = self.scene('custom', entity(('enough',), ('Same',)) * 4 + entity(('few',)))
        for target in (other, other.parent):
            with self.subTest(target=target):
                code, report, _ = self.run_tool('--compare', target)
                self.assertEqual(0, code)
                rows = self.rows(report)
                self.assertEqual({('tag', 'few'), ('tag', 'missing'), ('path', 'missing_path')}, set(rows))
                self.assertEqual((1, 2), (rows['tag', 'few']['compare_count'], rows['tag', 'few']['shortfall']))
                self.assertEqual(0, rows['tag', 'missing']['compare_count'])

    def test_custom_settlements_can_select_own_module_without_polluting_default(self):
        own = self.modules / 'TAOM_Map/ModuleData/settlements.xml'
        self.write_settlements(settlement('village', {'scene_name': 'custom'}), path=own)
        self.prefab(entity(('custom_tag',), attributes='name="custom_prefab"'), module='TAOM_Map')
        self.scene('custom', '<game_entity prefab="custom_prefab"/>', module='TAOM_Map')
        _, default, _ = self.run_tool()
        self.assertEqual(['plain'], [s['name'] for s in default['scenes']])
        code, report, err = self.run_tool('--settlements', own)
        self.assertEqual((0, ''), (code, err))
        self.assertEqual(['custom'], [s['name'] for s in report['scenes']])
        self.assertIn(('tag', 'custom_tag'), self.rows(report))

    def test_unresolved_prefab_is_counted_named_and_partial_with_own_data(self):
        self.scene('plain', '<game_entity prefab="missing"><tags><tag name="own"/></tags>'
                   '</game_entity><game_entity prefab="missing"/>')
        code, report, err = self.run_tool()
        self.assertEqual(2, code)
        self.assertIn('ERROR:', err)
        self.assertIn('missing', err)
        self.assertEqual('missing', report['unresolved_prefabs'][0]['name'])
        self.assertEqual(2, report['unresolved_prefabs'][0]['count'])
        self.assertIn(('tag', 'own'), self.rows(report))

    def test_prefab_cycle_and_conflicting_definitions_are_partial_not_crashes(self):
        self.prefab('<game_entity name="cycle" prefab="cycle"/>'
                    + entity(('first',), attributes='name="conflict"'))
        self.prefab(entity(('second',), attributes='name="conflict"'), module='SandBox')
        self.scene('plain', '<game_entity prefab="cycle"/><game_entity prefab="conflict"/>')
        code, report, err = self.run_tool()
        self.assertEqual(2, code)
        self.assertEqual({'cycle', 'conflict'}, {p['name'] for p in report['unresolved_prefabs']})
        self.assertIn('ERROR:', err)

    def test_unreadable_scene_is_not_silently_counted_as_an_empty_scene(self):
        self.write_settlements(settlement('village', {'scene_name': 'plain', 'scene_name_1': 'bad'}))
        self.scene('plain', entity(('present',)))
        self.scene('bad', raw='<scene>')
        code, report, err = self.run_tool()
        self.assertEqual(2, code)
        self.assertIn('ERROR:', err)
        self.assertIn('bad', err)
        self.assertEqual(1, report['scene_count'])
        self.assertEqual(2, report['scene_reference_count'])
        self.assertEqual(1, self.rows(report)['tag', 'present']['share'])

    def test_missing_scene_and_empty_or_bad_settlements_are_errors(self):
        for content in ('<wrong/>', '<Settlements/>', '<Settlements>',
                        '<Settlements>' + settlement('village', {'scene_name': 'absent'}) + '</Settlements>'):
            with self.subTest(content=content):
                self.settlements.write_text(content, encoding='utf-8')
                code, report, err = self.run_tool()
                self.assertEqual(2, code)
                self.assertEqual(0, report['scene_count'])
                self.assertIn('ERROR:', err)

    def test_permission_error_is_reported_and_compare_failure_does_not_invent_missing_rows(self):
        self.scene('plain', entity(('present',)))
        comparison = self.scene('custom')
        original = census.ET.parse

        def fail_comparison(path, *args, **kwargs):
            if Path(path) == comparison:
                raise PermissionError('denied fixture')
            return original(path, *args, **kwargs)

        with patch.object(census.ET, 'parse', side_effect=fail_comparison):
            code, report, err = self.run_tool('--compare', comparison)
        self.assertEqual(2, code)
        self.assertIn('ERROR:', err)
        self.assertEqual([], report['rows'])

    def test_list_text_names_scenes_and_explains_audit(self):
        code, out, err = self.run_tool('--list', as_json=False)
        self.assertEqual((0, ''), (code, err))
        self.assertIn('plain', out)
        self.assertIn('1 scene', out)
        self.assertIn('audit', out.lower())

    def test_help_describes_campaign_kind_exteriors_and_exit_codes(self):
        out = io.StringIO()
        with redirect_stdout(out), self.assertRaises(SystemExit) as raised:
            census.main(['--help'])
        self.assertEqual(0, raised.exception.code)
        for value in ('settlements.xml', 'is_castle', 'village_center', 'scene_name_3', 'Exit'):
            self.assertIn(value, out.getvalue())

    def test_scene_references_are_deduplicated_case_insensitively(self):
        self.write_settlements(settlement('village', {'scene_name': 'plain', 'scene_name_1': 'PLAIN'}))
        code, report, err = self.run_tool()
        self.assertEqual((0, ''), (code, err))
        self.assertEqual(1, report['scene_count'])
        self.assertEqual(1, report['scene_reference_count'])

    def test_unknown_xml_encoding_is_an_input_error_for_each_reader(self):
        paths = (self.settlements, self.modules / 'SandBox/SceneObj/plain/scene.xscene',
                 self.prefab('<game_entity name="unused"/>'))
        for path in paths:
            with self.subTest(path=path):
                original = path.read_bytes()
                try:
                    path.write_bytes(b'<?xml version="1.0" encoding="unknown-encoding"?>' + original)
                    code, report, err = self.run_tool()
                    self.assertEqual(2, code)
                    self.assertIn('ERROR:', err)
                    self.assertIn('encoding', err)
                    self.assertFalse(report['complete'])
                finally:
                    path.write_bytes(original)

    def test_duplicate_names_count_once_per_entity_and_not_once_per_scene(self):
        self.scene('plain', entity(('same', 'same'), ('Same', 'Same')) * 2)
        code, report, _ = self.run_tool()
        self.assertEqual(0, code)
        rows = self.rows(report)
        self.assertEqual(2, rows['tag', 'same']['min'])
        self.assertEqual(2, rows['script', 'Same']['min'])

    def test_comparison_does_not_show_rare_rows_unless_all_is_requested(self):
        self.write_settlements(settlement('village', {'scene_name': 'plain', 'scene_name_1': 'second'}))
        self.scene('plain', entity(('common', 'rare')))
        self.scene('second', entity(('common',)))
        other = self.scene('comparison')
        code, report, _ = self.run_tool('--compare', other)
        self.assertEqual(0, code)
        self.assertEqual({('tag', 'common')}, set(self.rows(report)))
        _, report, _ = self.run_tool('--compare', other, '--all')
        self.assertEqual({('tag', 'common'), ('tag', 'rare')}, set(self.rows(report)))

    def test_compare_custom_prefabs_do_not_change_vanilla_baseline(self):
        self.prefab(entity(('vanilla',), attributes='name="base"'))
        self.scene('plain', '<game_entity prefab="base"/>')
        self.prefab(entity(('mod',), attributes='name="custom"'), module='TAOM_Map')
        self.scene('plain', entity(('wrong_cohort',)), module='TAOM_Map')
        other = self.scene('comparison', '<game_entity prefab="custom"/>', module='TAOM_Map')
        code, report, err = self.run_tool('--compare', other)
        self.assertEqual((0, ''), (code, err))
        self.assertEqual(1, report['scene_count'])
        self.assertEqual({('tag', 'vanilla')}, set(self.rows(report)))
        self.assertEqual([], report['unresolved_prefabs'])

    def test_invalid_child_slot_is_named_and_does_not_discard_own_data(self):
        self.prefab('<game_entity name="base"/>')
        self.scene('plain', '<game_entity prefab="base"><children>'
                   + entity(('own',), attributes='_index_="2"') + '</children></game_entity>')
        code, report, err = self.run_tool()
        self.assertEqual(2, code)
        self.assertIn('_index_=2', err)
        self.assertIn(('tag', 'own'), self.rows(report))

    def test_equivalent_prefab_definitions_ignore_geometry(self):
        self.prefab(entity(('same',), attributes='name="base"')
                    + '<game_entity name="base"><tags><tag name="same"/></tags>'
                    '<components><mesh name="decoration"/></components></game_entity>')
        self.scene('plain', '<game_entity prefab="base"/>')
        code, report, err = self.run_tool()
        self.assertEqual((0, ''), (code, err))
        self.assertEqual(1, self.rows(report)['tag', 'same']['min'])

    def test_missing_modules_and_nonfinite_cut_are_errors(self):
        code, report, err = self.run_tool('--modules', self.modules / 'absent')
        self.assertEqual(2, code)
        self.assertIn('ERROR:', err)
        self.assertFalse(report['complete'])
        for cut in ('nan', 'inf', '-0.1', '1.1'):
            with self.subTest(cut=cut), redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as raised:
                census.main(['--kind', 'village', '--min-share', cut])
            self.assertEqual(2, raised.exception.code)


if __name__ == '__main__':
    unittest.main()
