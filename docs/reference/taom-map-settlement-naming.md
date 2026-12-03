# TAOM Map Settlement Naming — Reference

How to rename map settlements (towns, castles, villages) safely. Covers the live-only file situation, the linguistic idiom per region, and the bulk-edit tooling.

## TL;DR

- **Live source of truth** is `E:\Steam\...\Modules\TAOM_Map\ModuleData\settlements.xml` + 12 per-language `loc_settlements.xml` files in `…\Languages\<LANG>\`. The engine loads from here.
- **TAOM's repo has no settlement file** (its two unloaded copies were removed on 2026-11-14); the live `TAOM_Map` file is the only one.
- **NEVER rename a settlement ID** (`castle_village_DG1_1` etc.): IDs are referenced by save files, bound-village relationships, and party-template/recruitment XML. The one exception is a scene-first change: when the map author has already renamed or removed the entity in the editor, the data row is the orphan, and [`tools/rename_map_settlements.py`](../../tools/rename_map_settlements.py) makes the data follow the scene (master, 12 loc files, `recruitment_pools/gondor.json`, with a repo sweep that refuses on any other reference). New campaign only, which the entity rename already forces (#597).
- Display names live in two layers: the `name="{=key}DEFAULT"` fallback in `settlements.xml`, and the per-language `<string id="..." text="..."/>` in each `loc_settlements.xml`. Both must be updated.
- For bulk renames, use [`tools/Apply-MapVillageNames.py`](../../tools/Apply-MapVillageNames.py). It does 13 files in one pass and preserves UTF-8 + CRLF; a second run changes nothing.
- **It writes only real renames and evicts their cache rows (#1042).** A run rewrites an id only when its English `name=` differs from `NAMES`, writes that id's 13 rows, and removes it from `tools/translation_cache/<lang>.json`, because the cache keys on the string id alone and the next translator run would otherwise write the old wording back. Before #1042 it rewrote all 438 ids in every language and never evicted, which is why, on 2026-10-27, 421 of them showed pre-rename text in 11 languages (DE "Dorf E2_1" where the master says Linenhold); `tools/oneoff/reset_stale_village_loc_rows.py` reset those 4,633 rows to the English for the translation backlog (#763). It runs dry by default; `--apply` writes, the cache and the 12 loc files first and the master last, so a run that fails part-way is finished by running it again. It refuses a new name that another settlement already carries, and exits 2 when it finds none of its ids in the master (the wrong file). **After a reinstall of `TAOM_Map`**, run `python tools/oneoff/write_village_descriptions.py --check` (also a live test in the Python suite): exit 1 means an older package brought the Calradian descriptions and the stale names back; repair with that tool and `tools/oneoff/reset_stale_village_loc_rows.py`, both with `--rerun-retired --apply`. Both refuse to run without that flag, because a re-run after #763 would turn the translations back into English.
- **One or two renames outside `NAMES`:** write only those ids: the master `name=` and the 12 loc rows, BR and IT through `name_tags.carry_tag`. Check each new name with `add_map_villages.name_collisions`, remove the ids from `tools/translation_cache/<lang>.json` with `add_map_villages.evict_cached_names` (or the next translator run writes the old wording back), and change the id's row in `FORTS` or `VILLAGES` if it has one, since that row is the repo record of its name (#1039, #1042).
- For NEW villages, use [`tools/add_map_villages.py`](../../tools/add_map_villages.py): one `VILLAGES` row per village writes the `<Settlement>` block and the 12 loc rows, with the position read from the saved scene entity, and `--check` proves all three agree afterwards. The editor writes positions back only for ids already in the file, so a row added before its entity is saved stays a PLACEHOLDER until the next scene save, and one added after takes its position from the saved transform. Register the name in `Apply-MapVillageNames.py`'s `NAMES` too so the duplicate-name abort keeps covering it. Recipe: [docs/modding/settlements.md](../modding/settlements.md) "Recipes: Add".
- **Entrance coordinates** (`posX`/`posY`, `gate_posX`/`gate_posY`) are a separate edit class from names. An entrance land parties cannot reach (on another navmesh island, on excluded terrain, or cut off by it) wedges AI pathfinding with no crash and no log line. Never hand-pick a replacement: run `taom.audit_settlement_entrances` for an engine-computed one. See "Correcting Entrance Coordinates" below.

## One settlement file, and it is external

TAOM's repo has no settlement file. Its two unloaded copies (`Main/_Module/ModuleData/settlements.xml` and `custom_settlements.xml`) were removed on 2026-11-14, and the live `TAOM_Map` file is the only one (last copy: `git show f705629c2^:Main/_Module/ModuleData/settlements.xml`).

| Path | Status | Modified by |
|---|---|---|
| `E:\Steam\…\Modules\TAOM_Map\ModuleData\settlements.xml` | **LIVE** (engine loads this) | Direct edits to the external module |

**Why there was a second copy:** in early 2026 the team switched from editing the repo copy and deploying it to TAOM_Map, to editing the external file directly. The old copy stayed behind, never loaded, until the 2026-11-14 removal. A deploy never deletes, so an install built earlier may still hold `TAOM/ModuleData/settlements.xml` and `custom_settlements.xml`; the game ignores them, and `tools/package_release.py` names them as stale until they are removed.

**How to verify which one the engine loads:**
```bash
grep "XmlName id=\"Settlements\"" Main/_Module/SubModule.xml
# → no match. Settlements is registered only in TAOM_Map/SubModule.xml.
```

**The tools:** the older tools that targeted the repo copy (`Apply-SettlementNames.ps1`, `Generate-Settlements.ps1`, `merge_settlements.py`) were removed on 2026-11-14. `tools/Settlement-Breakdown.ps1` stays and reads the live file. For live changes, use [`tools/Apply-MapVillageNames.py`](../../tools/Apply-MapVillageNames.py) which targets the external module directly.

This is also in the "TAOM_Map settlements" row of the [trap index](../ai-includes/orientation.md).

## File Architecture

```
TAOM_Map (external module)
├── ModuleData/
│   ├── settlements.xml                          ← Master XML, EN fallback names
│   └── Languages/
│       ├── BR/loc_settlements.xml               ← Per-language localized names
│       ├── CNs/loc_settlements.xml
│       ├── CNt/loc_settlements.xml
│       ├── DE/loc_settlements.xml
│       ├── FR/loc_settlements.xml
│       ├── IT/loc_settlements.xml
│       ├── JP/loc_settlements.xml
│       ├── KO/loc_settlements.xml
│       ├── PL/loc_settlements.xml
│       ├── RU/loc_settlements.xml
│       ├── SP/loc_settlements.xml
│       └── TR/loc_settlements.xml
```

**13 files total per rename:** 1 master + 12 language files (EN is the master's default).

### Name resolution mechanic

```xml
<!-- settlements.xml -->
<Settlement id="castle_village_DG1_1" name="{=Settlements.Settlement.name.castle_village_DG1_1}Ghâshnak" .../>

<!-- Languages/DE/loc_settlements.xml -->
<string id="Settlements.Settlement.name.castle_village_DG1_1" text="Ghâshnak" />
```

The `{=key}DEFAULT` syntax: engine looks up `key` in the active language's loc file. If found, uses that text. If missing, falls back to `DEFAULT`. So:
- **English**: no `EN/` loc file exists; engine uses the `DEFAULT` text from `settlements.xml`
- **All other languages**: loc file lookup wins

**For invented Tolkien-language proper nouns (Black Speech, Sindarin, Khuzdul, etc.) the same name goes in every language** — these don't translate. The script enforces this.

## Region Prefix → Culture → Linguistic Idiom

Authoritative table for naming new settlements anywhere on the map. Match the prefix's idiom or risk thematic dissonance with existing nearby names.

| Prefix | Region | Culture (Settlement-XML) | Linguistic idiom | Example existing names | Example invented names |
|---|---|---|---|---|---|
| `DG` | Dol Guldur / S. Mirkwood | `Culture.dolguldur` | Black Speech (orc-heavy) | Maufulug, Bûrzkala, Ashúrz | Ghâshnak, Bûrznâr, Skarnmûzg |
| `M` | N. Mirkwood (Wood-Elves) | `Culture.mirkwood` | Sindarin / Silvan | Felegoth, Lasgalor, Caras Laerolin | Annon Sirith, Celebost, Mithlas |
| `V` | Rohan | `Culture.vlandia` | Anglo-Saxon | Edoras, Aldburg, Helm's Deep | Seolforhamm, Sealtburg, Hwætland |
| `L` | Lothlórien | `Culture.lothlorien` | High Sindarin | Caras Galadhon, Cerin Amroth | Mallorlas, Celebloth, Imloth |
| `E` | Erebor (Dwarves) | `Culture.erebor` | Khuzdul + Old Norse mix | Erebor, Buzra-súlan, Frôsthel | Kibilbund, Frôstkorn, Azanrandol |
| `EN` | Dunland / Empire-North | `Culture.empire` | Welsh/Brythonic | Lhanuch, Lhan Tarren, Barnavon | Caer Dunwyr, Lhan Penrhos, Caer Haearn |
| `I` | Isengard | `Culture.isengard` | Sindarin (Angrenost-style) | Nan Angranost, Forthbrond | Nan Methed, Sarn-orod, Galadbost |
| `ES` | Mordor | `Culture.mordor` | Black Speech + Sindarin | Cirith Ungol, Barad-dûr, Minas Morgul | Gûl-mauz, Lúgthrak, Morgul-hai |
| `K` | Khand (Variag) | `Culture.battania` (all of them since `castle_K4` moved to Khand on 2026-10-30) | Eastern/Mongolic | Sûransûra, Khondûr, Klagül | Khond-Vol, Sturlûsh, Ardamün |
| `EW` | Gondor | `Culture.gondor` | Sindarin | Minas Tirith, Pelargir, Dol Amroth | Anduinmir, Celebnir, Amonbain |
| `R` | Rivendell (Eriador elves) | `Culture.rivendell` | Sindarin (high-elven) | Rivendell, Nan Tornaeth, Baracharn | Hithaeglin, Imladtawar, Bruinael |
| `G` | Gundabad | `Culture.gundabad` | Black Speech (Uruk-Hai); each fief's villages share one stem (Gund-, Gram-, Fram-, Dûm-, Lith-) and end by type: -bosh swine farm, -mauz cattle farm, -mîr silver mine | Mount Gundabad, Mazūglod, Shôrdmôl, Carn Dûm (`town_G3`, 2026-10-15), Lithur (`castle_G6`, Mike's name) | Mazūg-mîr, Gund-mauz, Gram-krimp, Dûm-ghâsh, Lith-bosh |
| `FH` | Far Harad | `Culture.aserai/abanissa/shaghana` | Variag/Mongol-Arabic | Archadízar, Erakôndo, Zakhôr | Archad-Khoth, Bara-Mukh, Shôla-Argûn |
| `U` | Umbar | `Culture.umbar` | Adunaic / Black Númenórean | Umbar, Azruphêr, Bôluzir | Bej-Phazân, Azar-Mîr, Bôluz-Sêr |
| `A` | Khand (Aserai-mapped) | `Culture.aserai/abanissa/shaghana` | Eastern/Mongolic | Nagakhôdi, Korb Taskral, Khanôg Gôr | Shatag-Lub, Lajôr-Argûn, Kalmôkh-Bûsh |
| `RU` | Rhûn (Easterling) | `Culture.khuzait` | Easterling/Wainrider | Mistrand, Lest, Vorgavuld | Mistrand-Krish, Vorgav-Argûn, Iôrig-Mukh |
| `AN` | Arthedain (Arnor, 2026-10-07) | `Culture.arthedain` | Sindarin of the North + Bree-land Mannish | Fornost Erain, Annúminas, Bree, Amon Sûl, Staddle, Archet | Barad Forn, Lond Nenuial, Talath Forn, Rhaw Field, Hoarwell Watch (`castle_AN5`, renamed from Weather Hills 2026-10-16: the Weather Hills stay the broken country round Weathertop) |
| `GBC` | Blue Craig (Ered Luin goblins) | `Culture.bluecraig` | Black Speech, hyphenated compounds | Blue Craig, Bolgkrag, Krimp-morn | Luinkrag, Gash-nakh, Mok-bûr, Zog-tang |
| `LN` | Lindon (Grey Havens) | `Culture.lindon` | Sindarin of the Falathrim: sea, shore and haven words (`aear`, `falas`, `lond`, `luin`, `harn` south, `forn` north) | Mithlond, Harlond, Forlond, Harlindon, Lhûnbar | Ost Falas, Barad Luin, Tirith Aear, Maewlond, Ethir Forn (#1039) |
| `EL` | Ered Luin (dwarves of the Blue Mountains, 2026-10-27) | `Culture.eredluin` | Tolkien's names for the old cities, Westron for the rest (the names dwarves use before Men): mines, delvings, folds, steadings | Thorin's Halls, Belegost, Nogrod, Dwarrowgate, Ironcrag | Mickleburg Delving, Emberdeep, Hollowbold Mead, Thrór's Steading, Dolmed Shieling ([ered-luin.md](../features/ered-luin.md)) |
| `AV` | Anduin Vale (Beornings and Woodmen of the Vales of Anduin, 2026-10-28) | `Culture.anduinvale` | Northman and Westron farm and hold names, with canon Carrock and Gladden and Beorn's bees | Beorn's Hall, Old Ford, Carrock, High Pass Watch, Gladden Hold, Eastbank | Honeymead, Oxenfold, Whitfold, Bearward, Langford, Millholme, Withybed ([anduin-vale-angaladh.md](../features/anduin-vale-angaladh.md)) |
| `AND` | Angáladh (Woodmen of western Mirkwood, 2026-10-28) | `Culture.angaladh` | Westron forest settlements of the Woodmen, with Ironwood Hall's charcoal and iron. The prefix begins with `AN`, but every prefix reader takes all the leading capitals | Woodmen-town, Ironwood Hall, Forest Gate, Thornhold, Emyn Duir Watch | Oakstead, Hazelglade, Elmclearing, Brackenwick ([anduin-vale-angaladh.md](../features/anduin-vale-angaladh.md)) |
| `DO` | Dorwinion (Northmen vintners, 2026-10-29) | `Culture.dorwinion` | English hold and farm names built on wine, vineyard and shore words | Vineholm, Redwater, Seagate, Vinewatch, Northgate Keep, Sunwall, Eastmarch Hold | Amberslope, Vintnersted, Cellarbrook, Pressmead, Seagate Strand ([dorwinion-south-rhovanion.md](../features/dorwinion-south-rhovanion.md)) |
| `SRH` | South Rhovanion (Northmen horse-lords, 2026-10-29) | `Culture.southrhovanion` | English names built on horse, ford, mead and barrow words | Vidugard, Southwood, Wainwatch, Horsemead, Northmark, Westmark | Studfold, Mareholm, Foalfield, Stallionfold, Barrowdown ([dorwinion-south-rhovanion.md](../features/dorwinion-south-rhovanion.md)) |

### Suffix vocabulary (for compound names)

Useful when extending an existing region or filling out a clan's villages.

| Idiom | Common suffix elements |
|---|---|
| **Black Speech (DG/ES/G)** | `-bûrz` (dark), `-krimp` (bind), `-thrak` (drag), `-snar` (snare), `-hai` (folk), `-gûl` (wraith), `-mauz` (?), `-glob` (mud) |
| **Sindarin (M/L/I/EW/R)** | `-las` (leaf), `-galadh` (tree), `-celeb` (silver), `-mith` (grey), `-glin` (gleam), `-nan` (vale), `-amon` (hill), `-celeb-` (silver), `-rond` (vault) |
| **Anglo-Saxon (V)** | `-hamm` (enclosure), `-burg` (fort), `-holt` (wood), `-moor`, `-ford`, `-wic` (village), `-tun` (town), `-stede` (place) |
| **Khuzdul (E)** | `-dûm` (halls), `-gathol` (fortress), `-bizar` (valley), `-bund` (peak), `-zâram` (lake), `-ûl` (stream), `-baruk` (axes) |
| **Welsh/Brythonic (EN)** | `Caer-` (fort), `Lhan-` (parish), `-coomb` (valley), `Tîr-` (land), `-pen-` (head) |
| **Mongol-Arabic (K/A/FH/U/RU)** | `-Tün`, `-Khar`, `-Mukh`, `-Bahr`, `-Vargh`, `-Lîn`, `-Sîr`, `-Argûn`, `-Lub`, `-Krish` |

## Workflow: Renaming Settlements

### When to use `Apply-MapVillageNames.py` (the recommended path)

For a bulk display-name change (for one or two ids a targeted write is simpler, see the TL;DR):

1. **Identify the IDs to rename** — grep settlements.xml for `id="(castle_village|village)_<PREFIX>\d+_\d+"`, optionally filter by `bound="Settlement.<parent>"` to scope by parent castle/town.
2. **Design the names** using the idiom table above. Web-research sparse regions on Tolkien Gateway / lord-of-the-rings.fandom.com / LOTRO wiki when invention is needed.
3. **Edit the `NAMES` dict** in `tools/Apply-MapVillageNames.py`.
4. **Dry run first.** `python tools/Apply-MapVillageNames.py` lists the ids whose English changed. It aborts on duplicate names within the dict and refuses (exit 1) a new name another settlement already carries, checked against the renamed master so two ids can swap names (#1042).
5. **Apply** with `python tools/Apply-MapVillageNames.py --apply`: it writes the master and the 12 loc rows of each renamed id, backs up each changed file, and removes the renamed ids from `tools/translation_cache/<lang>.json` (#1042).
6. **Re-tag** the BR and IT names: `python tools/generate_name_tags.py --write`, then `python tools/name_tags.py --target live-map --apply --allow-live-write`.
7. **Verify:** grep for any remaining placeholder substrings (`Castle Village [A-Z]`, `Village [A-Z]+\d+_\d+`).
8. **In-game spot-check:** launch Bannerlord, tour the campaign map, confirm names render. Switch language (DE/FR/JP): a renamed settlement shows its translation since 2026-11-12 (#763; transliterated in JP, KO, CN and RU).

### Adding a brand-new settlement (not a rename)

Out of scope for this doc. See [settlements.md](../modding/settlements.md) "Recipes: Add" and `tools/add_map_villages.py`.

Two engine traps bite a new or edited settlement entry, both with their mechanism in [settlements.md](../modding/settlements.md) "Gotchas": a comment that is a direct child of `<Components>` nulls the component and leaves that settlement and every later one unready (the live file's 59 comments are all top-level, counted 2026-11-13), and a settlement with no map-scene entity of its own name falls back to a prefab of that name, and throws in `SettlementVisual.OnStartup` if there is none.

## Reassigning Settlement Ownership (distinct from renaming)

Ownership is the `owner="Faction.clan_<culture>_N"` attribute on each `<Settlement>` opening tag of a **town or castle**. It is the **initial** owner at campaign start (applies to new games; existing saves keep their world state).

- **Villages have no `owner` attribute.** They `bound="Settlement.<parent>"` to a town/castle and inherit its owner automatically — never edit village ownership directly.
- "Rank" in distribution requests = the clan's `tier` attribute (vanilla `SandBox/ModuleData/spclans.xml` for clans 1–9; TAOM `Main/_Module/ModuleData/characters/clans.xml` for the extension clans). Higher tier = more prestigious; tier 6 = ruling clan.
- Confirm the target clan has a valid leader hero (`owner="Hero.lord_*"` on the clan in `clans.xml`) or the settlement can end up ownerless.
- **Tooling pattern** — see [`tools/oneoff/Assign-RhunSettlementOwners.py`](../../tools/oneoff/Assign-RhunSettlementOwners.py) (Rhûn/`RU` region, 2026-05-29). It mirrors `Apply-MapVillageNames.py`: an `id → owner` dict, regex anchored on the unique Settlement `id` (the trailing `"` after the id prevents `castle_RU1` matching `castle_RU10`), exactly-once match assertion, `.bak` backup, byte-level UTF-8 round-trip (BOM + CRLF preserved), `--apply` gate (dry-run by default).
- **Generalized multi-region engine** — [`tools/Assign-SettlementOwners.py`](../../tools/Assign-SettlementOwners.py) (Dale, Isengard, Dunland, Harad, Umbar, Khand, Dol Guldur, Gundabad — 2026-05-29). Same safe apply path, but rules-driven from a per-region SPEC `{ruling_clan, capital, clans:{id:tier}, towns:[(id,prosperity)], castles:[(id,prosperity)]}`. Policy: ruling clan keeps its lore `capital`; towns → tier≥4 clans; castles → tier≤3 clans; **conflict resolution = "land every high clan"** (when a kingdom has more tier≥4 clans than towns — true for 7 of these 8 — the surplus high clans each take one castle so every tier≥4 clan is guaranteed ≥1 holding). To add a region, append to `SPEC` from verified discover/verify data.
- **Select region membership by owner-clan's kingdom, NOT by id-prefix or `culture=`.** Rhûn `RU` and Khand `K` were both `Culture.khuzait` until 2026-08-04, when the 26 Variag-held K-series settlements were retagged to `Culture.battania` (`tools/oneoff/retag_khand_to_variag.py`, #374). `castle_K4` stayed with `clan_khuzait_1` and Easterling until 2026-10-30, when Mike moved it to the Variag clan `clan_battania_8`, so the prefix did not determine the culture even within one region. `castle_FH8` moved from Shaghana to `clan_abanissa_7` the same day; `castle_FH6` is still Shaghana's, so the `FH` prefix spans two cultures.
- **Pin a deliberate reassignment.** Add the fortification to [`tools/settlement_assignments.json`](../../tools/settlement_assignments.json) (owner, culture, reason), or the village under `villages` (village type, reason). `python tools/validate_moduledata.py` then fails `SETTLEMENT_ASSIGNMENT_DRIFT` if a reinstall or an older editor save reverts it, and `python tools/apply_settlement_assignments.py --apply` writes it back, villages included. The two prefix tables in the repo (`xml-data.md` vs the one above) disagree: trust the live `owner=` → clan → `super_faction=Kingdom.X` chain.

This is **save-safe** for the same reason renames are: only the `owner=` text attribute changes; IDs and `bound=` relationships are untouched.

## Correcting Entrance Coordinates (distinct from renaming)

The third edit class on the same `<Settlement>` tag: the position AI parties actually path to. `posX`/`posY` is the map position; `gate_posX`/`gate_posY` overrides it for the entrance, and 280 of the live file's settlements carry it (every town and castle; `grep -c "<Town "` and `grep -c gate_posX` on the live file both print 280, 2026-11-03). `Settlement.Deserialize` (v1.4.7) sets `GatePosition` from `posX`/`posY` first and replaces it only when a `gate_posX` attribute exists, so a settlement with no gate attributes is entered at its map position.

**The failure this fixes is silent.** An entrance can sit on a navmesh *island* the rest of the map cannot path to, on a face of terrain land parties may not use, or on the main island but cut off by such terrain (#1434). Nothing crashes and nothing is written to the log: AI parties targeting that settlement fail their path query every tick, which the engine surfaces only as a repeating "Path finding target is not valid" assert, and the distance cache holds it unreachable. `PathFaceRecord.IsValid()` returns **true** for such faces, so an off-mesh check finds nothing; the audit checks the island, the terrain and a path.

**Never hand-pick a replacement coordinate.** Run `taom.audit_settlement_entrances` in a loaded campaign (see [dev-console.md](../features/dev-console.md)). It resolves every settlement's entrance to a `PathFaceRecord`, derives the main landmass as the island index the most settlements agree on, and prints a replacement from `GetAccessiblePointNearPosition` for each entrance that fails the island, terrain or path check: the engine's own navmesh answers, not a guess. The output names the attribute to edit: `gate_posX`/`gate_posY` for towns, castles and any row that has them, `posX`/`posY` for everything else.

**Reported, not yet corrected.** Three destinations were reported wedging AI parties in 2026-08-03 field testing. The values below are the current live coordinates, verified byte-exact against `TAOM_Map/ModuleData/settlements.xml`. The replacements do not exist yet — producing them takes one in-game campaign run of the audit.

| Settlement ID | Display name | Attribute to correct | Current live value |
|---|---|---|---|
| `town_MM2` | Western Moria | `gate_posX`/`gate_posY` | `674.6713, 995.6785` (was `676.8127, 994.5818` when reported; whether the audit has since cleared it is not recorded) |
| `hideout_desert_7` | Haradrim Raider's Camp | `posX`/`posY` | `1072.412, 374.593` |
| `castle_village_MM1_2` | Throk-gûl | `posX`/`posY` | `725.024, 1032.055` |

Silas He's report (#1434) named seven more in TAOM_Map 2.0.34. The audit's run of 2026-11-17 confirmed five of them and found nine others; all 14 were moved that day. `python tools/check_settlement_entrances.py --check` fails while any of their old values remains.

Apply a correction in the map editor and save the scene: move a village's entity, or a town's or castle's `main_map_city_gate` child, onto the printed coordinate, and the editor writes the **LIVE** `TAOM_Map/ModuleData/settlements.xml`. A coordinate pasted into the file alone is reverted by the next editor save and fails the `--check` of `tools/add_map_fortifications.py` and `tools/add_map_villages.py`, which compare the file with the scene ([settlements.md](../modding/settlements.md) "Add" step 7). TAOM's repo has no settlement file (see above). Save impact is covered under "Save Compatibility" below: coordinates are re-read from XML on every load, so a correction reaches existing saves too.

## Validation Checks

Always run these after a bulk rename. They take seconds and catch the entire class of "I forgot a file" bugs.

```python
# Check 1: XML well-formedness of all 13 files
from xml.etree import ElementTree as ET
import os
ROOT = r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\TAOM_Map\ModuleData"
files = [os.path.join(ROOT, "settlements.xml")] + [
    os.path.join(ROOT, "Languages", L, "loc_settlements.xml")
    for L in ["BR","CNs","CNt","DE","FR","IT","JP","KO","PL","RU","SP","TR"]
]
for f in files:
    ET.parse(f)  # raises on malformed

# Check 2: No placeholder substrings remain
import re
for f in files:
    with open(f, "rb") as fh: t = fh.read().decode("utf-8")
    if re.search(r'(Castle Village [A-Z]|>Village [A-Z]+\d|text="Village [A-Z]+\d)', t):
        print(f"PLACEHOLDER REMAINING in {f}")

# Check 3: No duplicate display names introduced anywhere on the map
from collections import Counter
master = os.path.join(ROOT, "settlements.xml")
with open(master, "rb") as fh: t = fh.read().decode("utf-8")
names = re.findall(r'name="\{=[^}]+\}([^"]+)"', t)
dups = {n: c for n, c in Counter(names).items() if c > 1 and n != "Hideout"}
# (Hideouts intentionally share name; exclude from dup check)
```

## Known Pre-Existing Duplicates (NOT introduced by 2026-05-26 work)

Three display-name collisions exist in the live TAOM_Map data (counted 2026-11-03; Melgobas and Sardol no longer collide). Worth fixing in a future cleanup pass:

| Display name | Settlement IDs | Region |
|---|---|---|
| **Linhir** | `castle_EW12`, `village_EW4_4` | Gondor |
| **Tumladen** | `castle_EW14`, `village_EW4_3` | Gondor |

These shipped before this session and weren't part of the placeholder rename pass.

Newer than this list: **Methedras** (`castle_EN5`, `castle_MM5`; Dunland and the Misty Mountains). `castle_EN5` was still Lhan Tarren on 2026-07-08.

## Save Compatibility

**Settlement IDs are referenced by save files.** Renaming an ID breaks loads.

The display-name change documented here is **save-safe** because:
- Only `name="{=key}DEFAULT"` text attribute changed
- Only `<string ... text="..."/>` text attribute in loc files changed
- IDs (`castle_village_DG1_1` etc.) untouched
- Bound-village relationships (`bound="Settlement.castle_DG1"`) untouched
- Engine resolves saved settlement references by ID; display name is purely cosmetic

**Entrance-coordinate edits are save-safe too, and additionally apply retroactively.** `Position`, `GatePosition` and `PortPosition` carry no `[SaveableProperty]` or `[SaveableField]` (verified against the v1.4.7 `Settlement` decompile) and are assigned only in `Settlement.Deserialize`, so the engine re-reads them from XML on every load. A corrected entrance therefore fixes an **existing** save — unlike a prosperity rebaseline, which only affects a new campaign.

## Glyph Compatibility

Bannerlord's default font (LiberationSans-derived) supports:
- ASCII (U+0000–U+007F): always
- Latin-1 Supplement (U+0080–U+00FF): yes — `â ô û ê í ó ú ü ç ñ æ` all render
- Latin Extended-A (U+0100–U+017F): mostly yes — `ū ī ā ē ō` should render but verify in-game

**Avoid characters outside Latin Extended-A** (e.g., Cyrillic, Hebrew, Greek diacritics for non-Greek text) — they may box-render as `□`.

## Related Files

| File | Purpose |
|---|---|
| [`tools/Apply-MapVillageNames.py`](../../tools/Apply-MapVillageNames.py) | The bulk-rename script (live external module) |
| [`tools/oneoff/Assign-RhunSettlementOwners.py`](../../tools/oneoff/Assign-RhunSettlementOwners.py) | Distribute RU-region settlement ownership across clans (live external module) |
| [`tools/Assign-SettlementOwners.py`](../../tools/Assign-SettlementOwners.py) | Generalized multi-region ownership distributor (SPEC-driven; Dale/Isengard/Dunland/Harad/Umbar/Khand/Dol Guldur/Gundabad) |
| [`tools/analyze_settlement_prosperity.py`](../../tools/analyze_settlement_prosperity.py) | Read-only starting-prosperity report vs vanilla (live external module; #317) |
| [`tools/rebalance_settlement_prosperity.py`](../../tools/rebalance_settlement_prosperity.py) | Lift-only prosperity quantile-map rebaseline (live external module; new campaigns only; #317) |
| [`tools/Settlement-Breakdown.ps1`](../../tools/Settlement-Breakdown.ps1) | Reports settlement counts by region (reads the live file) |
| `Main/Features/DevConsole/Cheats/SettlementEntranceCheats.cs` | `taom.audit_settlement_entrances`: island, terrain and path check over every settlement entrance, with an engine-computed replacement coordinate per failure ([dev-console.md](../features/dev-console.md)) |
| [`tools/check_settlement_entrances.py`](../../tools/check_settlement_entrances.py) | Drift gate: exit 1 while any of the 14 #1434 entrances holds its 2.0.34 unreachable value (reads the live file) |
| `E:\Steam\…\Modules\TAOM_Map\SubModule.xml` | Registers settlements.xml as the engine's Settlements source |
| `Main/_Module/SubModule.xml` | TAOM's own SubModule — does NOT register Settlements |

## How to verify in game (#1042)

With TAOM, TAOM_Map and LOTRLOME_Armory loaded:

1. In the Encyclopedia, Mearhtun, Maeswen and Lhan Penrhos show Middle-earth descriptions (Mearhtun: "lies on the open
   grasslands near Marton"), not Calradian ones.
2. In German, Mearhtun shows Mearhtun (not Usanc), Linenhold shows Linenhold (not Dorf E2_1) and Galtrev shows
   Galtrev (not Epicrotea). In Russian they show Меархтун, Линенхольд and Галтрев (translated 2026-11-12, #763).
3. Before publishing a `TAOM_Map` package, run the channel check in
   [release-process.md](release-process.md) ("TAOM_Map must carry the #1042 name and description repair").

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/orientation.md](../ai-includes/orientation.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/file-catalogue.md](../modding/file-catalogue.md)
- [docs/modding/id-cheatsheet.md](../modding/id-cheatsheet.md)
- [docs/modding/module-map.md](../modding/module-map.md)
- [docs/modding/modules-overview.md](../modding/modules-overview.md)
- [docs/modding/settlements.md](../modding/settlements.md)
- [docs/reference/feature-map.md](./feature-map.md)
- [docs/reference/scene-reference-audit.md](./scene-reference-audit.md)
- [docs/reference/worldmap-battle-scene-grid.md](./worldmap-battle-scene-grid.md)

<!-- backlinks-end -->
