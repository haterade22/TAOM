"""Read-only audit of settlement exterior scenes, not a scene correctness gate.

Kinds come from SandBox/ModuleData/settlements.xml: Components/Village is a
village; Components/Town with is_castle=true is a castle, otherwise a town.
Only Location id=village_center (villages) or id=center (towns/castles) supplies
scene_name, scene_name_1, scene_name_2 and scene_name_3. Unique references count
once, excluding interiors, arenas, taverns and unreferenced test scenes.

Default scene and prefab sources: Native, SandBox, SandBoxCore. --settlements
selects a different campaign XML and searches all modules under --modules.
For --compare, prefabs from the comparison scene's module are also available.
--modules is a Modules directory (default: BANNERLORD_GAME_MODULES, otherwise
BANNERLORD_GAME_DIR/Modules or the desktop install).

Tags and scripts count entities carrying that name, once per entity; paths
count named Paths/path records. Prefab inheritance follows the supplied scene
resolver: own tags replace inherited tags, scripts merge by name and indexed
children replace their inherited slot. Geometry and runtime spawning are not
modelled. Conflicting prefab definitions are unresolved, never chosen silently.

Shares use successfully parsed scene files; min/median/max use only scenes
holding that row. Unresolved prefabs leave known data in a PARTIAL report.
Missing/below-minimum comparison rows are audit observations, not defects.
Exit 0: report printed; 2: not everything read/resolved (ERROR: on stderr);
3: unexpected crash (traceback on stderr). --json keeps stdout valid JSON.
"""
from __future__ import annotations

import argparse
import json
import math
import statistics
import sys
import traceback
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict
from dataclasses import dataclass, field
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from _gamedir import DEFAULT_GAME_ROOT, game_modules  # noqa: E402

VANILLA_MODULES = ('Native', 'SandBox', 'SandBoxCore')
SCENE_ATTRIBUTES = ('scene_name', 'scene_name_1', 'scene_name_2', 'scene_name_3')


@dataclass(frozen=True)
class Node:
    """Only census-relevant XML, so meshes do not fill the prefab cache."""
    name: str = field(default='', compare=False)
    prefab: str = ''
    index: str | None = None
    tags: tuple | None = None
    scripts: tuple = ()
    children: tuple = ()


@dataclass(frozen=True)
class Entity:
    tags: tuple = ()
    scripts: tuple = ()
    children: tuple = ()


def _node(xml):
    tags = xml.find('tags')
    return Node(xml.get('name', ''), xml.get('prefab', '').casefold(), xml.get('_index_'),
                None if tags is None else tuple(sorted({t.get('name') for t in tags.findall('tag') if t.get('name')})),
                tuple(sorted({s.get('name') for s in xml.findall('./scripts/script') if s.get('name')})),
                tuple(_node(c) for c in xml.findall('./children/game_entity')))


class Prefabs:
    def __init__(self, modules, errors):
        self.definitions = defaultdict(list)
        self.cache = {}
        self.problems = []
        for module in modules:
            folder = module / 'Prefabs'
            try:
                paths = sorted(folder.iterdir())
            except FileNotFoundError:
                continue  # A module may have no prefab catalog.
            except OSError as exc:
                errors.append(f'cannot list prefabs {folder}: {exc}')
                continue
            for path in paths:
                if path.suffix.lower() != '.xml':
                    continue
                try:
                    root = ET.parse(path).getroot()
                    if root.tag != 'prefabs':
                        raise ValueError('expected a prefabs root')
                    for xml in root.findall('game_entity'):
                        if xml.get('name'):
                            self.definitions[xml.get('name').casefold()].append((path, _node(xml)))
                except (ET.ParseError, OSError, ValueError, LookupError) as exc:
                    errors.append(f'cannot read prefab {path}: {exc}')

    def template(self, name, stack):
        if name in stack:
            self.problems.append((name, 'cyclic reference: ' + ' -> '.join((*stack, name))))
            return Entity()
        if name in self.cache:
            return self.cache[name]
        definitions = self.definitions.get(name, [])
        if not definitions:
            self.problems.append((name, 'not found'))
            return Entity()
        first = definitions[0][1]
        if any(node != first for _, node in definitions[1:]):
            self.problems.append((name, 'conflicting definitions: ' + ', '.join(sorted({str(p) for p, _ in definitions}))))
            return Entity()
        before = len(self.problems)
        result = self.resolve(first, stack=(*stack, name))
        if len(self.problems) == before:
            self.cache[name] = result
        return result

    def resolve(self, node, inherited=None, stack=()):
        base = inherited if inherited is not None else Entity()
        if node.prefab:
            base = self.template(node.prefab, stack)
        tags = base.tags if node.tags is None else node.tags
        scripts = tuple(sorted(set(base.scripts) | set(node.scripts)))
        children, used = list(base.children), set()
        for child in node.children:
            if child.index is None:
                children.append(self.resolve(child, stack=stack))
                continue
            try:
                slot = int(child.index)
                if slot < 0 or slot >= len(base.children) or slot in used:
                    raise ValueError('out-of-range or repeated slot')
            except ValueError:
                self.problems.append((node.prefab or node.name or '(unnamed entity)',
                                      f'invalid child _index_={child.index}'))
                children.append(self.resolve(child, stack=stack))
                continue
            used.add(slot)
            children[slot] = self.resolve(child, base.children[slot], stack)
        return Entity(tags, scripts, tuple(children))


def _scene_names(path, kind, errors):
    try:
        root = ET.parse(path).getroot()
        if root.tag != 'Settlements':
            raise ValueError('expected a Settlements root')
    except (ET.ParseError, OSError, ValueError, LookupError) as exc:
        errors.append(f'cannot read settlements {path}: {exc}')
        return []
    names = {}
    for settlement in root.findall('Settlement'):
        town = settlement.find('./Components/Town')
        if settlement.find('./Components/Village') is not None:
            found_kind = 'village'
        elif town is not None:
            castle = town.get('is_castle', 'false').lower()
            if castle not in ('true', 'false', '1', '0'):
                errors.append(f"invalid is_castle={castle!r} in {path}, settlement {settlement.get('id')}")
                continue
            found_kind = 'castle' if castle in ('true', '1') else 'town'
        else:
            continue
        if found_kind != kind:
            continue
        location_id = 'village_center' if kind == 'village' else 'center'
        found = []
        for location in settlement.findall(f'./Locations/Location[@id="{location_id}"]'):
            found.extend(location.get(key).strip() for key in SCENE_ATTRIBUTES if location.get(key, '').strip())
        if not found:
            errors.append(f"no exterior scene reference for {kind} settlement {settlement.get('id')} in {path}")
        for name in found:
            if name in ('.', '..') or '/' in name or '\\' in name or ':' in name:
                errors.append(f'invalid scene name {name!r} in {path}')
            else:
                names.setdefault(name.casefold(), name)
    if not names:
        errors.append(f'no {kind} exterior scenes in {path}')
    return sorted(names.values(), key=str.casefold)


def _scene_file(name, modules, errors):
    found = []
    for module in modules:
        path = module / 'SceneObj' / name / 'scene.xscene'
        try:
            path.stat()
            found.append(path)
        except FileNotFoundError:
            continue
        except OSError as exc:
            errors.append(f'cannot inspect scene {path}: {exc}')
    if len(found) == 1:
        return found[0]
    errors.append(f"scene {name}: " + ('not found in ' + ', '.join(str(p) for p in modules) if not found
                                      else 'ambiguous files: ' + ', '.join(str(p) for p in found)))
    return None


def _read_scene(path, prefabs, errors, unresolved, label):
    try:
        root = ET.parse(path).getroot()
        if root.tag != 'scene':
            raise ValueError('expected a scene root')
    except (ET.ParseError, OSError, ValueError, LookupError) as exc:
        errors.append(f'cannot read scene {path}: {exc}')
        return None
    counts = Counter()
    prefabs.problems = []
    for xml in root.findall('./entities/game_entity'):
        pending = [prefabs.resolve(_node(xml))]
        while pending:
            entity = pending.pop()
            counts.update(('tag', tag) for tag in entity.tags)
            counts.update(('script', script) for script in entity.scripts)
            pending.extend(entity.children)
    counts.update(('path', p.get('name')) for p in root.findall('./Paths/path') if p.get('name'))
    for (name, reason), count in Counter(prefabs.problems).items():
        key = (name, reason)
        entry = unresolved.setdefault(key, {'name': name, 'reason': reason, 'count': 0, 'scenes': []})
        entry['count'] += count
        entry['scenes'].append(label)
        errors.append(f'{label}: unresolved prefab {name!r} ({count} occurrence(s)): {reason}')
    return counts


def _rows(scenes, cut, comparison=None):
    held = defaultdict(list)
    for counts in scenes:
        for key, count in counts.items():
            if count:
                held[key].append(count)
    rows = []
    for (category, name), counts in held.items():
        share = len(counts) / len(scenes)
        if share < cut:
            continue
        row = dict(type=category, name=name, scenes=len(counts), share=share,
                   min=min(counts), median=statistics.median(counts), max=max(counts))
        if comparison is not None:
            actual = comparison[category, name]
            if actual >= row['min']:
                continue
            row.update(compare_count=actual, shortfall=row['min'] - actual)
        rows.append(row)
    return sorted(rows, key=lambda row: (-row['share'], row['type'], row['name']))


def _report(args):
    errors, unresolved = [], {}
    modules = args.modules
    settlements = args.settlements or modules / 'SandBox/ModuleData/settlements.xml'
    sources = [modules / name for name in VANILLA_MODULES]
    try:
        available = sorted(p for p in modules.iterdir() if p.is_dir())
        if args.settlements:
            sources = available
        else:
            for source in sources:
                if source not in available:
                    errors.append(f'module folder not found: {source}')
    except OSError as exc:
        errors.append(f'cannot list modules {modules}: {exc}')
    names = _scene_names(settlements, args.kind, errors)
    prefabs = Prefabs(sources, errors)
    scenes, counts = [], []
    for name in names:
        path = _scene_file(name, sources, errors)
        before = len(errors)
        data = _read_scene(path, prefabs, errors, unresolved, name) if path is not None else None
        if data is not None:
            counts.append(data)
        scenes.append(dict(name=name, path=str(path) if path else None,
                           status='unreadable' if data is None else ('partial' if len(errors) > before else 'read')))
    comparison = None
    compare_path = None
    if args.compare:
        compare_path = args.compare if args.compare.suffix.lower() == '.xscene' else args.compare / 'scene.xscene'
        # The scene's owning module can provide custom prefabs without letting
        # installed mods contaminate the default vanilla census.
        owner = compare_path.parent.parent.parent
        compare_sources = sources
        if compare_path.parent.parent.name.casefold() == 'sceneobj' and owner not in sources:
            compare_sources = [*sources, owner]
        compare_prefabs = prefabs if compare_sources == sources else Prefabs(compare_sources, errors)
        comparison = _read_scene(compare_path, compare_prefabs, errors, unresolved, 'compare:' + str(compare_path))
    cut = 0.0 if args.all else args.min_share
    rows = [] if args.compare and comparison is None else _rows(counts, cut, comparison)
    return dict(kind=args.kind, modules=str(modules), settlements=str(settlements),
                scene_count=len(counts), scene_reference_count=len(names), scenes=scenes,
                min_share=cut, compare=str(compare_path) if compare_path else None, rows=rows,
                unresolved_prefabs=sorted(unresolved.values(), key=lambda p: (p['name'], p['reason'])),
                errors=errors, complete=not errors)


def _print_text(report, list_scenes):
    state = 'COMPLETE' if report['complete'] else 'PARTIAL'
    print(f"{state} {report['kind']} scene audit: {report['scene_count']} scene(s) read of "
          f"{report['scene_reference_count']} unique reference(s); cut {report['min_share']:.1%}.")
    print(f"Settlements: {report['settlements']}")
    print(f"Modules: {report['modules']}")
    print('Shares use read scenes; counts are entities per tag/script and named path records.')
    print('Min/median/max use scenes holding the row. Observations do not establish scene defects.')
    if not report['complete']:
        print('PARTIAL: unreadable scenes are excluded; unresolved inheritance can undercount rows.')
    if report['compare']:
        print(f"Compare: {report['compare']}; only missing or below-minimum rows.")
    print('TYPE\tNAME\tSCENES\tSHARE\tMIN\tMEDIAN\tMAX' + ('\tCOMPARE\tSHORTFALL' if report['compare'] else ''))
    for row in report['rows']:
        values = [row['type'], row['name'], str(row['scenes']), f"{row['share']:.2%}",
                  str(row['min']), str(row['median']), str(row['max'])]
        if report['compare']:
            values += [str(row['compare_count']), str(row['shortfall'])]
        print('\t'.join(values))
    if list_scenes:
        print('Scenes used (unreadable entries are excluded from shares):')
        for scene in report['scenes']:
            print(f"  {scene['name']} [{scene['status']}]: {scene['path'] or '(not resolved)'}")
    problems = report['unresolved_prefabs']
    print(f"Unresolved prefabs: {sum(p['count'] for p in problems)} occurrence(s), {len(problems)} name/reason pair(s).")
    for problem in problems:
        print(f"  {problem['name']}: {problem['count']} occurrence(s), {problem['reason']}; "
              f"scenes: {', '.join(problem['scenes'])}")


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--kind', choices=('village', 'castle', 'town'), required=True)
    ap.add_argument('--modules', type=Path, default=game_modules(DEFAULT_GAME_ROOT), help='Modules directory')
    ap.add_argument('--settlements', type=Path, help='campaign XML (default: Modules/SandBox/ModuleData/settlements.xml)')
    ap.add_argument('--compare', type=Path, help='scene folder or scene.xscene to compare with the census')
    ap.add_argument('--min-share', type=float, default=0.9, help='minimum share in [0,1] (default: 0.9)')
    ap.add_argument('--all', action='store_true', help='show every row (cut 0), including with --compare')
    ap.add_argument('--list', action='store_true', help='list selected scenes and read status (always included in JSON)')
    ap.add_argument('--json', action='store_true', help='JSON report on stdout; errors remain on stderr')
    args = ap.parse_args(argv)
    if not math.isfinite(args.min_share) or not 0 <= args.min_share <= 1:
        ap.error('--min-share must be finite and between 0 and 1')
    report = _report(args)
    for error in report['errors']:
        print(f'ERROR: {error}', file=sys.stderr)
    if args.json:
        print(json.dumps(report, indent=2))
    else:
        _print_text(report, args.list)
    return 0 if report['complete'] else 2


if __name__ == '__main__':
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except Exception:  # noqa: BLE001 - distinguish a crash from incomplete input
        traceback.print_exc()
        sys.exit(3)
