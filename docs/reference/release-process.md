# Release Process — module versions and git tags

> How a TAOM build gets a version, why that version must be a git tag, and how to turn a player's
> crash report back into a commit. Skill: `/release`. Guard: `.claude/hooks/session-start.sh`, whose banner appears at the next startup.

## Why this exists

The version a player sees comes from one place: `<Version value="v2.0.18" />` in
[`Main/_Module/SubModule.xml`](../../Main/_Module/SubModule.xml). At runtime
[`IdentityCollector`](../../Main/Features/CrashReport/Collectors/IdentityCollector.cs) reads it via
`ModuleHelper.GetModuleInfo("TAOM")?.Version` and stamps it into every crash bundle as
`TaomVersion`. When a player reports a CTD, that string is the link between their report and our
source (bundles written since plan 017 also carry the build stamp, which names the commit; see
"Resolving a crash report to a commit" below).

Until 2026-08-08 that link went nowhere. The repo had two tags, neither a release
(`crafting-tool-v1.0`, `archive/master-pre-1.4.5-promotion`), and `git describe` read
`crafting-tool-v1.0-492-gd9817f89`. Worse, five versions players ran were never committed at all —
including `v2.0.12`, which appears in two crash reports in [`CHANGELOG-2026-H2-handwritten.md`](../changelog-archive/CHANGELOG-2026-H2-handwritten.md)
(a Rhûn notable CTD and the Nan Angren deserters CTD). Those reports cannot be pinned to a commit,
or even to a range, because git has never seen the version they name.

## The contract

**`Main/_Module/SubModule.xml`'s `<Version>` changes only in a release commit, and that commit is
tagged `vX.Y.Z` and pushed immediately.**

Two consequences, both load-bearing:

- A version string in a crash report is a lookup key. `git show v2.0.18:<path>` reconstructs
  exactly what shipped.
- A build whose version was never committed cannot go out — that is the `v2.0.12` failure.

Tag names are plain `v2.0.19`, matching `SubModule.xml` byte-for-byte. Non-release tags keep their
own namespaces (`archive/…`, `crafting-tool-…`), so `git describe --tags --match 'v[0-9]*'` isolates
releases deterministically.

Tags are **annotated** (`git tag -a`), never lightweight — an annotated tag is a real git object
carrying a tagger, a date and a message, and `git describe` prefers it. **Never move a pushed tag.**
Anyone who already fetched it keeps the old target silently. If a release is wrong, cut a new
version.

## The version fields

A release bumps these fields, and the pairing between the second and the third is issue #371, the failure
that shipped bind-posed characters to players:

| File | Field | When |
|------|-------|------|
| [`Main/_Module/SubModule.xml`](../../Main/_Module/SubModule.xml) | `<Version value="v2.0.X" />` | Every release |
| [`Dependencies/_Module/SubModule.xml`](../../Dependencies/_Module/SubModule.xml) | `<Version value="v2.0.Y" />` | Every release since v2.0.29, so all five modules read one version; it must change whenever the Dependencies assembly changed |
| [`Main/_Module/SubModule.xml`](../../Main/_Module/SubModule.xml) | `<DependedModuleMetadata id="TAOM.Dependencies" … version="v2.0.Y" />` | **Must equal the line above** |
| [`CoopCompat/_Module/SubModule.xml`](../../CoopCompat/_Module/SubModule.xml) | `<Version value="v2.0.X" />` and `<DependedModuleMetadata id="TAOM" … version="v2.0.X" />` | Every release: both equal TAOM's version |
| [`CoopCompat/_Module/SubModule.xml`](../../CoopCompat/_Module/SubModule.xml) | `<DependedModuleMetadata id="Coop" … version="v0.1.Z" />` | When the release moves to another Coop: the Coop of step 9's `CoopBinDir`. The co-op tools ask players for it, and `CoopCompat/_Module/README.txt` names the same one |

The third line exists because BUTR/BLSE launchers read `DependedModuleMetadatas` and the vanilla
launcher does not — the in-file comment above it spells this out. A stale pairing lets a new TAOM
load against an old Dependencies, Harmony/UIExtenderEx types fail to resolve at the member level,
and every character renders in bind pose. `/release` asserts the two `v2.0.Y` values match; do not
bump one by hand.

The two unversioned modules carry a version too. The live `<game>/Modules/TAOM_Map/SubModule.xml`
and `<game>/Modules/LOTRLOME_Armory/SubModule.xml` hold their own `<Version>`, outside git, and the
release note tells players all five modules read the release number. Edit both in the install
before Mike's editor package; no commit records the change. One public v2.0.42 zip went out with the Armory at
v2.0.41, and the co-op tools needed a special case for it, so `package_release.py` now refuses modules whose
versions differ.

Assembly identity is separate and deliberately static: `Directory.Build.props` freezes
`AssemblyVersion` (changing it alters binding identity for no benefit) and stamps
`InformationalVersion` as `build.yyyyMMdd-HHmmssZ` per build, which both modules log at startup so a
mismatched pair is one line in the log. The .NET SDK appends `+<commit SHA>` to that stamp, and a
build of a tree with uncommitted changes to its inputs appends `.dirty` after the SHA (`nogit` or
`.nogit` when git could not tell). That stamp identifies a *build*; the tag identifies a
*release*. Both are needed.

## Cutting a release

Use `/release`. It runs the sequence below and fails closed on the #371 pairing check.

Releases ship from `bannerlord-1.5.x` only; never port or list a 1.4.5 port as owed (Mike, 2026-10-06). TAOM ships Debug builds on purpose because crash reports need every frame; make no Release build without a measured player-facing gain (Mike, 2026-09-30).

1. Tree clean (`git status --porcelain` empty; if another session's edits are present, stop, because `build.ps1` compiles and deploys every file in the tree, committed or not; git refuses a second worktree on a branch that is already checked out, so only the Phase 8 build moves to a detached worktree of the tag),
   on the release branch (`bannerlord-1.5.x`, the only release line), current version
   already tagged, and the target version in no tag (`git tag -l 'v*'`) and in no release channel: read the
   `<Version>` of every `E:\LOTRAOM_Releases\<channel>\Modules\TAOM\SubModule.xml`, because a channel can
   hold an untagged build of a number git has never seen (see "A number a channel carried before git
   did" below).
2. `/verify` green (non-deploying): no release on an unrun build.
3. `pwsh tools/sweep_module_backups.ps1` reports 0 files. If it does not, run it with `-Apply`:
   backup sidecars must not ship, because `.bak` breaks the Cloudflare distribution. The first run
   found 781 of them, 937 MB. See [module-backup-sweep](module-backup-sweep.md).
4. Bump the version fields above, then run the `TAOM.CoopCompat.Tests` command of step 9's trap: it also proves that the module's README names the same Coop.
5. Generate the CHANGELOG section: `python tools/changelog_from_commits.py --version vX.Y.Z --write` (every non-merge commit since the previous tag, subject and body verbatim, grouped by type). Its summary names the commit the range ends at.
6. Write `docs/releases/vX.Y.Z-discord.md` from that section with `/discord-post`: a post for players who do not code, in the frame of [discord-post-style.md](discord-post-style.md), which `python tools/check_discord_post.py docs/releases/vX.Y.Z-discord.md` must pass. Then write the testers' checklist for the testing channel: `python tools/ingame_ledger.py --since <previous tag> --format md` into `docs/releases/vX.Y.Z-testers.md`. It lists every issue closed since the previous tag that still carries `triage-needs-ingame` (#1010). It never blocks a release; a tester's confirmation removes the label.
7. Confirm `HEAD` is still the commit step 5 ended at (if not, restore `CHANGELOG.md` and repeat step 5), then commit `chore(release): vX.Y.Z - TAOM vX.Y.Z`, staging release paths explicitly. Every other
   commit carries the CURRENT version the same way (`<type>: vX.Y.Z - <description>`, user rule
   2026-09-13, hook `check-commit-subject-version.sh`), so between releases
   `git log --grep 'vX.Y.Z - '` lists the commits a build reporting that `TaomVersion` can contain.
8. Confirm `git rev-parse <release commit>^` prints the commit step 5 ended at (if not, stop and ask), then `git tag -a vX.Y.Z <release commit> -m "…"`, tagging the step 7 commit by SHA, then `git push origin <release branch> vX.Y.Z`. Then reseed the `TROOP_ID_REMOVED` baseline from the new tag: `python tools/validate_moduledata.py --regenerate-shipped-troop-ids vX.Y.Z` reads the tag's troop files with `git show`, never today's tree. If `tools/shipped_troop_ids.txt` changed, commit it on its own. Skipping the step raises no error and leaves the new troops unbaselined.
   Before you package, load `LOTRLOME_Armory` in the Kit once: it re-cooks patched packages (an older note, not re-verified since 2026-09).
9. Build at the tag and gate the DLLs (the skill's Phase 8). Run `./build.ps1` in the main checkout only when `git status --porcelain` is empty and `HEAD` is the tag's commit; otherwise build a clean worktree of the tag (`git worktree add ../taom-release-vX.Y.Z vX.Y.Z`, `./build.ps1` there, then `git worktree remove ../taom-release-vX.Y.Z`). Then `python tools/package_release.py --source "<game>/Modules" --dest <out> --game-root "<game>" --require-build vX.Y.Z --dry-run` must print `build stamp OK`. Any later deploying build of a dirty tree (`./build.ps1`, or any build without `-p:DisableModuleCopy=true -p:ModuleId=`) replaces the gated DLLs and the module's ModuleData in the install: after the v2.0.34 gate passed, one made the installed `TAOM.dll` `+18a4e402...dirty`. So repeat the dry run right before Mike packages. Mike packages through the Modding Kit editor; Claude never writes a package with this command. The packages and the release folders are his (2026-10-27): unless he asks, Claude does not inspect or gate on `E:\LOTRAOM_Releases\<channel>\Modules` (when he asks what a channel lacks against the install, or asks to bring one up to date, `/channel-sync` is that ask: [channel-sync.md](../features/channel-sync.md)), proves the stamps on the DLLs the tag build deployed (`/release` Phase 8 step 3; it covers the Client and Server copies of `TAOM.CoopCompat.dll` and `TAOM.CoopCompat.Coop.dll` under `<game>/Modules/TAOM.CoopCompat/bin` too), and hands him the package checks as a list. Once his package exists in `E:\LOTRAOM_Releases\<channel>\Modules\`, offer the same dry run with `--source` pointing there and `--game-root "<game>"`; it also refuses an untracked TAOM file there (never `AssetPackages/pack0.tpac`, which holds the TAOM UI in a channel folder). ShaderCacheKeeper ships beside the modules: build and test it at the tag (`python Native/ShaderCacheKeeper/build.py`, then `pwsh -File Native/ShaderCacheKeeper/test/run_tests.ps1`), copy `out/xinput9_1_0.dll` to `E:\LOTRAOM_Releases\<channel>\bin\Win64_Shipping_Client\` before the launcher manifest is generated, and record its SHA-256 in the release note; testing channel first ([shader-cache-keeper.md](../features/shader-cache-keeper.md)). When his package carries `TAOM_Map`, add the `FORTS` ids it holds to `RELEASED` in `tools/add_map_fortifications.py` (the one-line command is in the comment above the set), so `add_map_fortifications.py --check` judges only the batch no release carries yet.
   **Trap:** `TAOM.CoopCompat` compiles against the Coop in the game install
   (`$(GameFolder)\Modules\Coop\bin\...`, `CoopCompat/TAOM.CoopCompat.csproj`), not against the Coop
   the players get. When the release ships with a Coop build that differs from the installed one,
   set `$env:CoopBinDir = '<that Coop's bin\Win64_Shipping_Client>'` before `./build.ps1` (it takes
   no build arguments, and MSBuild reads the variable as the property), or the module binds to the
   wrong Coop.
   The tagged `CoopCompat/_Module/SubModule.xml` must name that Coop (step 4). Check it with the same `CoopBinDir`:
   `dotnet test TAOM.CoopCompat.Tests -p:DisableModuleCopy=true -p:ModuleId= --settings TAOM.Tests/binding-gate.runsettings --filter "FullyQualifiedName~ManifestTests"`
   must report `Passed: 5`. The settings file turns a wrong path or a Coop without a `SubModule.xml` into a failure.
   The gate reads every `bin/<platform>/` copy of `TAOM.dll`, `TAOM.Client.dll`,
   `TAOM.Dependencies.dll`, `TAOM.CoopCompat.dll` and `TAOM.CoopCompat.Coop.dll`, refuses a `TAOM.Client.dll` in a `bin/Win64_Shipping_Server/` (ADR-013),
   refuses any file in a `TAOM.CoopCompat` bin that the module's build never writes (Coop and dedicated-server binaries never ship, and neither does a second copy of a library Coop loads), and
   refuses a tag whose `Directory.Build.props` predates the `.dirty` flag. It requires
   `TAOM.Client.dll` only where the release commit's `SubModule.xml` (`git show <sha>:Main/_Module/SubModule.xml`)
   names it, so a tag cut before ADR-013 still gates, refuses when the installed `SubModule.xml` names a
   different set of assemblies than that commit's or does not parse, and `Win64_Shipping_Client` must hold every named assembly, and any other client bin that holds one of them must hold them all. Every run also prints three reports that never refuse and never change the exit code:
   one line per shipped `<module>/SceneObj/<scene>` saying whether `ShaderCache/D3D11/` holds
   `terrain_shaders_header_data.bin` and `compressed_shader_cache.sack`, with the sack's format, a
   summary line and a `WARNING` for any sack whose format differs from the majority of the shipped
   sacks; one line per module-level `<module>/Shaders/D3D11/compressed_shader_cache.sack`, with its
   size and format; and one `JIT optimization` line per shipped copy of `TAOM.dll`,
   `TAOM.Client.dll`, `TAOM.Dependencies.dll`, `TAOM.CoopCompat.dll` and `TAOM.CoopCompat.Coop.dll` (OFF for the Debug builds TAOM ships on purpose; a bare ON when the
   assembly's `DebuggableAttribute` leaves optimization on; `ON (no DebuggableAttribute on the
   assembly)` when it carries none; `unknown (<reason>)` when the file holds no readable .NET
   metadata or its `DebuggableAttribute` is malformed). A scene without a sack is not an error, and
   scene sacks keep shipping as they are; shipping sacks is the maintainer's call. The `WARNING`
   compares the shipped scene sacks with each other, so a set of them that lags the engine as a
   whole raises none. Module-level sacks, unlike scene sacks, are **left out of the copy, for every
   module.** The maintainer's policy (2026-10-03) is to ship TAOM's and the Armory's compiled sacks
   and never TAOM_Map's, but only after a test proves the game uses a Kit-built sack. Until then
   the report lists each one and says so in one policy line. They are listed, not compared: #448's
   three lagging sacks were exactly these, so while the policy holds a lagging module sack cannot
   reach a build through the packager. `shader_mapping.bin` and `shader_compile_report.log` beside
   them still ship (whether they should is open). The gate proves the DLLs, and it also refuses
   an untracked TAOM file (below).
   Deploys never delete, so the install also holds files from every earlier deploy. Before
   packaging, prune only what neither the tag nor its build owns:
   - **`<game>/Modules/TAOM/` outside `bin/`:** remove what `Main/_Module/` does not hold at the
     tag (`git ls-tree -r --name-only vX.Y.Z -- Main/_Module`). Compare paths
     case-insensitively, as Windows resolves them: the tag spells `GUI/PreFabs/`, the install
     `GUI/Prefabs/`, and an exact comparison deletes every live prefab. Leave
     `RuntimeDataCache*` alone: the packager already excludes it unless `--keep-rdc` asks for it.
     `AssetPackages/pack0.tpac` is what packaging TAOM in the editor writes. In the dev install
     (it has loose `Assets/`) it is a leftover: delete it. In an editor-published channel folder (no
     loose `Assets/`) it is the packed TAOM UI: never delete it, and the check knows the difference.
     The other tpacs there are git-tracked (field camp and refuge prefabs) and stay.
     `DsAssetPackages/` is git-tracked and ships; run `python tools/build_ds_skeleton_pack.py --check`
     before packaging.
     A leftover test-troop file (a `taom_test_` id under `ModuleData/`) is one of these; the packager
     refuses it, dry runs included, so the dry run fails until it is pruned. So does any other TAOM
     file the release commit does not track: under `--require-build`, `stale_module_files` compares
     the copy list (outside `bin/`, `Shaders/D3D11/` and `RuntimeDataCache*`) with the commit's
     `Main/_Module` tree (`CoopCompat/_Module` for `TAOM.CoopCompat`), case-insensitively, and refuses with exit 2 on a stray file, a git
     failure or an empty tree. The message names the folder it checked (the `--source` module, the
     install or a channel folder): delete the file there, or commit it first if it is Kit output the
     repo has not taken yet. `TAOM.Dependencies` is exempt.
   - **Shader sources:** the same dry run refuses a shader in a planned module's
     `Shaders/D3D11/shader_compile_report.log` that has no complete source in the package (a `taom_`
     shader needs all six `.rs` pass files under `TAOM/Shaders/Sources`, so deploy a build first), and
     a report that is missing (the Armory must ship one: run the Modding Kit's module shader compile),
     unreadable or short of its `Total variants` trailer. `--game-root` names the install holding
     `Shaders/Sources`; a channel folder has no such parent, so always pass it.
   - **`<game>/Modules/TAOM.Dependencies/` outside `bin/`:** prune nothing. MCM's UI assets
     (`AssetPackages/`, `EmAssetPackages/`, `GUI/`, `ModuleData/Languages*/`) exist in the install
     only, and no build step recreates them
     ([module-dependencies.md](../modding/module-dependencies.md), "Five folders").
   - **The four BUTR alias stubs (#969) ship beside `TAOM.Dependencies`:** the channel's `Modules\` must
     hold `Bannerlord.Harmony`, `Bannerlord.ButterLib`, `Bannerlord.UIExtenderEx` and
     `Bannerlord.MBOptionScreen`, each with only a `SubModule.xml` at its root, the tag's
     `Stubs/<Id>/_Module/SubModule.xml`. A deploying build puts them at `<game>/Modules/<Id>/SubModule.xml`.
     The dry run lists each with `source: same`, `differs` or `absent` and warns unless all four are
     `same`; on a channel folder anything else is a stub players will not get. A missing stub under
     `Stubs/` refuses the run ([dr3-maintenance.md](../migration/dr3-maintenance.md), "Stub modules").
   - **`bin/<platform>/` of the three modules:** keep a file whose name the tag tracks under
     `_Module/bin/` (`git ls-tree -r --name-only vX.Y.Z -- Main/_Module/bin Dependencies/_Module/bin CoopCompat/_Module/bin`:
     none for TAOM from the NativeSkinFixes removal on, 2 on earlier tags; 44 for TAOM.Dependencies)
     or the tag's build writes. The build writes
     `TAOM.dll`, `TAOM.pdb`, `DryIoc.dll`, `Newtonsoft.Json.dll` and
     `System.Runtime.CompilerServices.Unsafe.dll` into TAOM (plus `TAOM.Client.dll` and
     `TAOM.Client.pdb` into its `Win64_Shipping_Client` and `Win64_Shipping_wEditor`, never `_Server`: the
     server mirror excludes them; Game Pass is not supported, so nothing is built for
     `Gaming.Desktop.x64_Shipping_Client` and the packager refuses any such folder an older install
     or channel folder still holds, so delete it first), and `TAOM.Dependencies.dll`,
     `TAOM.Dependencies.pdb`, `0Harmony.dll`, `Bannerlord.UIExtenderEx.dll`, `MCMv5.dll` and
     `System.Runtime.CompilerServices.Unsafe.dll` into TAOM.Dependencies, and `TAOM.CoopCompat.dll` and
     `TAOM.CoopCompat.Coop.dll` into TAOM.CoopCompat, which holds nothing else: the packager refuses any other
     file under its `bin/` (an allowlist) and any `.dll` or `.exe` elsewhere in it, dry runs included. That is each project's
     `bin/Debug/net472/` output, every runtime DLL its packages bring in (the other packages are
     compile-only or carry none). The build then mirrors `Win64_Shipping_Client` into `_Server` for
     both modules, and into `_wEditor` for TAOM only. Remove any other file; `.pdb`, `.exp` and `.lib` may stay, since the packager
     never ships them. A retired binary such as `BehaviorTreeWrapper.dll` would otherwise ship; the
     packager refuses the names in `RETIRED_BINARIES` (`tools/package_release.py`), dry runs included.

**The Armory ships in the same release when the TAOM build needs a file it did not have.** Players get
`LOTRLOME_Armory` only from the editor package Mike builds into `E:\LOTRAOM_Releases\<channel>\Modules\`. Since #627
the TAOM build instantiates `taom_howdah_platform` from `LOTRLOME_Armory/Prefabs`; a TAOM build released without an Armory
package carrying it logs `not found` and spawns no howdah platform. Since the same issue the Harad elephant rider
(`troops_harad.xml`) wears `sk_elephant_armor_howdah_elite`, an item only the Armory defines (`LOTRAOM_horses.xml`):
without it the rider's elephant spawns with no harness, no howdah and no crew. Since #805 (2026-10-15) 20 Harad and
Shaghana troops, the six Aserai career kits and 19 Shaghana and Abanissa enlistment rosters name KEYforce's Harad
weapons, which only the Armory's new
`LOTRLOME_items/harad/weapons.xml` defines (with 15 pieces in `LOTRLOME_crafting_pieces.xml`, the Harad rows in
`crafting_templates.xslt` and `weapon_descriptions.xslt`, and the `harad_weapons/regular` packages with their
`RuntimeDataCache` entries); an Armory package without them spawns those troops unarmed. The next Armory package must
also carry `ladder_harad_bow_t7` (`harad/ranged_ladder.xml`), the Serpent and Red Serpent marksmen's bow. Since
2026-10-16 (`d94ee1631`, lotraom-assets `03320a65`) the 22 Harad and Shaghana regular troops and the six Custom Battle
lords also name his maces and javelins (`harad/weapons.xml`, 12 more pieces) and his bardings (`harad/body_armors.xml`,
the `harad_barding` packages), with four more `RuntimeDataCache` entries, and 38 of the 42 Aserai, Shaghana and
Abanissa enlistment kits name his weapons or shields (29 of them a mace or javelin). Check each channel before publishing:
`python tools/validate_moduledata.py --game-modules E:/LOTRAOM_Releases/<channel>/Modules --code BROKEN_ITEM_REF | grep -E "Item\.(hr_st_|sg_st_|sm_hr_st_|sm_sg_st_|sk_(hr|sg)_st_|sk_hr_pz_camel_bard|ladder_harad_bow_t7)"`
must print nothing.
Since #1081 (2026-11-04) the six wolf riders in `troops_goblin.xml` and `troops_gundabad.xml` ride `dire_wolf_*` items and
the `dire_wolf_saddle` from `LOTRAOM_horses.xml`, so the next Armory package must also carry those items, the Monster
`lotr_monster_dire_wolf.xml`, the `as_dire_wolf*` sets and `Assets/creature/direwolf/`
([ledger](lotrlome-dire-wolf-changes.md)). Without them those troops spawn on foot.
Since #1087 (2026-11-06) the TAOM build plays two dwarf attacks from the Armory: the declarations of
`act_dwarf_head_butt` and `act_dwarf_drop_kick` in `action_types.xml`, their two rows in `as_dwarf_warrior`
(`action_sets.xml`) and the four packages in `Assets/Race Test/dwarf/animations/` with their `RuntimeDataCache` entries
([ledger](lotrlome-dwarf-attack-changes.md)). Without them both actions resolve to `act_none`, each battle logs two
errors and no dwarf ever uses either attack. Check each channel:
`python tools/bind_dwarf_attack_actions.py --check --armory E:/LOTRAOM_Releases/<channel>/Modules/LOTRLOME_Armory/ModuleData`
must exit 0.
Since #1226 (2026-11-14) the dwarf creature rider rows (the warg, spider, elephant and chariot rows of
`as_human_warrior`, 232 rows since #1550) live in the Armory's `as_dwarf_warrior`, no longer in TAOM's `action_sets.xml`. TAOM
2.0.39 carried them itself, so a TAOM build released with an older Armory package leaves the dwarves without them,
and the missing rows are the leading hypothesis for the free-warg crash of #1226. Check each channel after a normal
build:
`BANNERLORD_GAME_DIR=E:/LOTRAOM_Releases/<channel> dotnet test TAOM.Tests --no-build -p:DisableModuleCopy=true -p:ModuleId= --settings TAOM.Tests/binding-gate.runsettings --filter "FullyQualifiedName~LiveArmory_DwarfWarriorSet_BindsTheHumanCreatureRiderRows"`,
or in PowerShell `$env:BANNERLORD_GAME_DIR = "E:/LOTRAOM_Releases/<channel>"` first. It must report `Passed: 1`. The
settings file turns a missing channel folder into a failure, where the default run would skip the test and print
nothing wrong. On 2026-11-14 it failed for `public`, `testing` and `patreon`: their Armory packages (dated 2026-11-06
and 2026-09-26) predate the rows, so the next release needs a new Armory package from Mike's packaging pass.
Since #1563 and #1565 (2026-11-23) the warg's and the dire wolf's gait records carry a new master, travel,
pace limits, `Duration` or flag, each creature has one new record, and `as_warg` and `as_dire_wolf` bind it
([warg ledger](lotrlome-warg-gait-changes.md), [dire wolf ledger](lotrlome-dire-wolf-changes.md)); a package
built before that plays the canter on the trot's keys, and the wargs' legs look like a walk at full speed. Since
#1591 (2026-11-24) the dire wolf's two backward records play the walk's keys from last to first; a package
built before that steps the wolf's paws forward while it backs up. A
channel ships the Armory as compiled `AssetPackages`, which the check cannot read, so run it on the install the
package is built from, after the Kit start that cooks the records:
`python tools/repoint_anim_clip.py --plan tools/warg_gait_plan.json --under creature/warg/animations --check`,
the same with `tools/dire_wolf_gait_plan.json` and `creature/direwolf/animations`, and
`python tools/bind_warg_clips.py --check`, `python tools/check_gait_stride.py --creature warg` and the same with `--creature dire_wolf` must all exit 0. The package and the Armory's `action_sets.xml` ship
together: each row names a record that an older package does not hold.

**TAOM and TAOM_Map ship as a pair.** They are separate packages that name each other's rows: the map's settlements name TAOM's cultures and clans, and TAOM's clans and kingdoms name the map's settlements. A map ahead of its TAOM points settlements at undefined cultures and clans. A TAOM ahead of its map names home settlements the map lacks and can leave a culture owning no settlement, the daily-tick crash `LANDLESS_CULTURE` reports (#374). Every realm since Arthedain carries this coupling, among them the Dale lord expansion, Ered Luin, Anduin Vale, Angáladh and the Feral Orcs. Check each channel before publishing: `python tools/check_release_pair.py E:/LOTRAOM_Releases/<channel>/Modules`. Pass means exit 0 and a `PASS:` line. Exit 1 lists each disagreement with its code, file and line, including a prison scene no module ships, which the validator only warns about. Exit 2 means a file the check needs is missing or does not parse, or the map has no settlement or prison row; exit 3 means the tool crashed: neither judged anything. It compares the pair with each other: a pair that agrees can still lag the current build. It counts no rows, so a map holding part of a realm passes when every reference resolves, and it does not read the bare ids in TAOM's JSON files (`war_chronicle.json`, `army_targeting.json`, `named_companion_config.json`). Vanilla's cultures and clans come from the install, because a channel holds no SandBox.

**The next release must ship TAOM_Map and Armory packages whose `language_data.xml` files carry Native's text processor.** A file with a `name` and no `text_processor` resets that language's grammar processor wherever it loads after Native, and a profile with no saved order loads `TAOM_Map` after `TAOM` (its `SubModule.xml` declares `id="TAOM" order="LoadBeforeThis"`), as do launchers that read `DependedModuleMetadatas`. Players get the fix only from a package that carries it (#1026). Check each channel before publishing, with the check that reads no baseline: `BANNERLORD_GAME_MODULES="E:/LOTRAOM_Releases/<channel>/Modules" python tools/check_external_loc_coverage.py --processors-only`, or in PowerShell `$env:BANNERLORD_GAME_MODULES = "E:/LOTRAOM_Releases/<channel>/Modules"; python tools/check_external_loc_coverage.py --processors-only`. Pass means exit 0 and a `PASS:` line. Exit 1 lists the files that still lack the processor; exit 2 means the folder, any `language_data.xml`, or Native was not found. On 2026-10-26 all three channels (testing, patreon, public) reported 15 files.

**TAOM_Map must carry the #1042 name and description repair.** The 4,677 language rows reset from pre-rename names (4,633 for renamed villages and castles, DE "Dorf E2_1" for Linenhold, and 44 for four Dunland towns and castles, DE "Epicrotea" for Galtrev) and the 109 new village descriptions exist only in the live `TAOM_Map` until a package carries them; on 2026-10-27 all three channels still showed "Usanc" for Mearhtun and none of the descriptions. Check each channel before publishing: `BANNERLORD_GAME_DIR=E:/LOTRAOM_Releases/<channel> python tools/oneoff/write_village_descriptions.py --check` exits 0, and `grep -cE 'text="(Usanc|Epicrotea)"' E:/LOTRAOM_Releases/<channel>/Modules/TAOM_Map/ModuleData/Languages/DE/loc_settlements.xml` prints 0 (the `--check` does not read the name rows).

**Every siege wall in the packaged scenes needs its two child scripts.** A sided wall whose `solid_child` or `broken_child` has no `WallSegment` script makes the base game's siege set-up throw at every siege start on that scene; on 2026-11-10 Helm's Deep shipped that way to the testing channel after an art pass ([RCA](../reviews/rca-helms-deep-siege-wall-2026-11-10.md)). Check each channel before publishing: `python tools/check_siege_wall_scripts.py --scenes E:/LOTRAOM_Releases/<channel>/Modules/TAOM_Map/SceneObj` exits 0 and prints `PASS:`. Exit 2 means a scene file could not be read: not a pass.

**Every siege tower and ladder in the packaged scenes must remove its own landing barrier.** A tower that names a tag no entity carries, or names none and lands against a barrier, leaves its men on the ramp, a hidden castle gate keeps its lane shut, and a tower whose ramp hangs too low takes no man in (`audit_siege_tower_ramps.py`, an audit). Helm's Deep, Dale castle 001, Gondor castles 001, 002 and 003, Lossarnach and Calembel were repaired in the live `TAOM_Map` on 2026-12-02 (#1687), and players get the repairs only from a package that carries them. Check each channel before publishing: `python tools/check_siege_scene_contract.py --scenes E:/LOTRAOM_Releases/<channel>/Modules/TAOM_Map/SceneObj --gate-link E:/LOTRAOM_Releases/<channel>/Modules/TAOM/ModuleData/siege/siege_gate_link.json` exits 0 and prints `PASS:`. Exit 2 means something could not be judged: not a pass.

**The walls of the packaged siege scenes need ids that the engine reads as inside.** The repair of 22 scenes is in the live `TAOM_Map` only, and the dry run of the tool lists what is open (#1705). Check each channel before publishing: `python tools/repaint_siege_navmesh.py --check --scenes E:/LOTRAOM_Releases/<channel>/Modules/TAOM_Map/SceneObj` exits 0 and prints `0 to repair (dry run), 0 refused`.

**The packaged scenes need their prefabs.** A part whose prefab no module defines loads empty, and the player sees no error (#1699). Check each channel before publishing: `python tools/check_scene_prefabs.py --modules E:/LOTRAOM_Releases/<channel>/Modules --modules "<game>/Modules"`. Exit 0 and `PASS:` is a pass. While #1699 is open, exit 1 is expected for the names in its table "Names that stay missing after the restore", and any other name on the `FAIL:` line blocks. Exit 2 means something could not be read: not a pass.

**TAOM_Map must carry the Orthanc prison repair.** Orthanc (`town_isengard`) and Orthanc Gate (`castle_orthanc_gate`) named the pre-stealth `empire_dungeon_a` as their prison scene, the only two of 280 prisons that did (2026-11-13); a 1.5.x prison break needs a `*_dungeon_stealth` scene, so a prison break there is expected to fail (not verified in game). The repair (`python tools/remap_stale_scene_names.py --dry-run`, then `--apply`, #1156) changes one install's live file only; players get it only from a package that carries it. `check_release_pair.py` (above) fails a channel that still holds it with `PRISON_SCENE_NOT_STEALTH` and names each settlement.

**Step 8 is the one that gets skipped**, which is why
[`session-start.sh`](../../.claude/hooks/session-start.sh) prints a banner at the next startup
whenever the version in `SubModule.xml` has no tag pointing at any commit. That single condition
catches both a bump committed without a tag and a version that never entered git.

`git push` does not push tags. The tag needs its own refspec, or `--follow-tags`.

## Resolving a crash report to a commit

Given `TaomVersion: v2.0.15.0` in a bundle (the engine renders `v2.0.15` with a fourth component):

```bash
git show v2.0.15                              # the release commit
git show v2.0.15:Main/_Module/SubModule.xml   # exactly what that build declared
git log v2.0.15..v2.0.18 --oneline            # everything that changed after it
git describe --tags --match 'v[0-9]*' <sha>   # which release a given commit is after
```

If the version is one of the five phantoms below, stop — there is nothing to find.

A bundle's `report.txt` (Identity section, `Build:` line) and `manifest.txt` (`TAOM build:` line)
also carry the build stamp, for example `v2.0.0.0 build.20260923-184249Z+c79a585218ad...`. That SHA
is the commit the DLL was compiled from: `git show <sha>`. A `.dirty` suffix means the build also
held uncommitted edits, so the commit is only the nearest known state; `nogit` means git could not
tell. Bundles written before this field existed lack the line: read the `[BuildStamp]` line near the
top of the bundled `taom_debug.log` instead.

**A number a channel carried before git did.** A build can reach a release channel under a number
no commit or tag holds yet, so the tag of that name is not what the player ran. Resolve such a
report by its build stamp, never by the tag:

- **v2.0.33 (testing channel).** The channel's `TAOM.dll` stamp reads
  `build.20261002-194207Z+bc39f6e4...dirty`: `bc39f6e4` plus uncommitted edits, built on 2 October.
  The `v2.0.33` tag (`7b551f87`, cut on 4 October) holds different code and was never packaged. That
  code became `v2.0.34` (`18a4e402`), a release commit that changes only the version fields and
  renames the release note. So `CHANGELOG.md` has no v2.0.34 section (the v2.0.33 section covers the
  code), and the `v2.0.33` tag message still names `docs/releases/v2.0.33-discord.md`, now
  `v2.0.34-discord.md`. v2.0.31 collided the same way on 2026-09-26
  ([lesson](../reviews/lessons/build-tooling-workflow.md)).
- **v2.0.29.5 (patreon and public channels, Bannerlord 1.4.8).** No commit on any branch holds this
  number. The channels' `TAOM.dll` stamp names `8df90444` (branch `fix/public-armory-ids-145`), whose
  `<Version>` in git is v2.0.28.
- **v2.0.35, first testing package (2026-10-18, manifest `2026-10-19-000838`).** Its `TAOM.dll` stamp
  reads `build.20261018-232706Z+6553b8c7...` (clean) and its `TAOM.Dependencies.dll` stamp
  `build.20261018-142454Z+d13e9165...dirty`; no file under `Dependencies/` differs between those
  commits. The package registers five Custom Battle test riders (`taom_test_wildmesh_*`) that the
  `v2.0.35` tag removed, and its `SubModule.xml` pins `TAOM.Dependencies` v2.0.34 against a
  Dependencies module that reads v2.0.35. Mike kept the number for the tag anyway, overriding item 4b
  ([rca-wildmesh-rider-removal-2026-10-18.md](../reviews/rca-wildmesh-rider-removal-2026-10-18.md)):
  the code it ran is the tag's parent code plus the riders, and the package is replaced from the tag
  build.
- **v2.0.43 (testing channel, filled on 2026-12-03).** The `TAOM.dll` and `TAOM.Dependencies.dll`
  stamps read `build.20261203-210524Z+d0d0b9d2...` (clean). The `v2.0.43` tag (`6da76a37c`, cut on
  25 November) holds older code that no channel folder held that day. Mike kept the number and the
  tag, so a tester's report on v2.0.43 resolves at `d0d0b9d2d`. Trunk commits after it carry the
  same version and are not in the package. One of them is the rebuilt server skeleton package: the
  channel holds the copy of 48,030 bytes, which still has the hit capsules on the troll's toes.

`/release` Phase 1 item 4b reads every channel's `<Version>` before a number is chosen, so a new
release cannot reuse one a channel already carries, unless the maintainer overrides it as for v2.0.35.

## Historical record: the backfill (2026-08-08)

Eleven `v2.0.x` tags were created retroactively at the commit that **introduced** each version.
Each was gated on reading `<Version>` back out of `Main/_Module/SubModule.xml` at that commit, and
backdated (`GIT_COMMITTER_DATE`) to the commit's author date. A tag marks where a version *began*;
the version then held until the next bump, so it is the release-cut anchor, not proof that only that
commit shipped under the name.

| Tag | Commit | Date | Window ends |
|-----|--------|------|-------------|
| `v2.0.0` | `a1d45ae5` | 2026-05-23 | v2.0.2 |
| `v2.0.2` | `773dc8c2` | 2026-05-26 | v2.0.4 |
| `v2.0.4` | `ae5205c0` | 2026-05-31 | v2.0.5 (same day) |
| `v2.0.5` | `121e972b` | 2026-05-31 | v2.0.7 |
| `v2.0.7` | `8c5c909f` | 2026-06-19 | v2.0.8 |
| `v2.0.8` | `0445a3ae` | 2026-06-30 | v2.0.9 |
| `v2.0.9` | `9286814c` | 2026-07-03 | v2.0.10 |
| `v2.0.10` | `7b7a8dce` | 2026-07-07 | v2.0.13 |
| `v2.0.13` | `777411cc` | 2026-07-13 | v2.0.15 |
| `v2.0.15` | `54667df3` | 2026-07-30 | v2.0.18 |
| `v2.0.18` | `e396263d` | 2026-08-04 | v2.0.20 |
| `v2.0.20` | `094ff0a8` | 2026-08-09 | (current) |

`v2.0.20` was added on 2026-08-12, three days after its bump, on the same terms as the eleven above
(gated on reading `<Version>` back out at that commit, backdated to the commit's author date). It is
a second-generation instance of the same failure, not a leftover from the original sweep: the bump
was a bare `fix(module)` commit rather than a `/release` run, so Phase 1's "current version is
already tagged" pre-flight never executed. A Stop reminder did catch it 60 seconds later,
then muted itself per-version and stayed silent for 33 commits. `session-start.sh` re-asserts the
check at every startup so a single missed warning cannot go quiet again.

`v2.0.19` was skipped outright and exists in no commit and no tag.

The pre-2.0 line (`v0.1.0`, `v1.0.0`–`v1.0.3`) was deliberately not tagged — no crash report will
ever be triaged against it.

## The five phantom versions — unresolvable, do not guess

`v2.0.11`, `v2.0.12`, `v2.0.14`, `v2.0.16`, `v2.0.17` **appear in no commit on any branch.**
Verified by reading `Main/_Module/SubModule.xml` at every commit that ever touched it and collecting
the distinct `<Version>` values; the complete set is `v0.1.0`, `v1.0.0`–`v1.0.3`, `v2.0.0`, `.2`,
`.4`, `.5`, `.7`, `.8`, `.9`, `.10`, `.13`, `.15`, `.18`, `.20`.

(`.20` postdates the 2026-08-08 sweep that produced this list and was appended on 2026-08-12. The
phantom set itself is unchanged at five; `.19` never existed, so it is a skipped number rather than a
sixth phantom.)

`v2.0.12` is the one that matters — two player crash reports cite it. A build went out carrying a
version string that was set outside git. **A triage session that meets one of these five should
record "version not in history" and fall back to other evidence** (the `TaomDllSha1` in the bundle,
the engine version, the reported date) rather than inventing a commit range.

`v2.0.6` is not a phantom: it is the `TAOM.Dependencies` module's version, not Main's.

## Related

- [`doc-lookup.md`](doc-lookup.md) — task index
- [`completion-workflow.md`](../ai-includes/completion-workflow.md) — the per-feature ship sequence `/release` sits downstream of
- [`dr3-maintenance.md`](../migration/dr3-maintenance.md) — updating the bundled BUTR stack, which is what forces a Dependencies bump

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/git-and-commits.md](../ai-includes/git-and-commits.md)
- [docs/features/anduin-vale-angaladh.md](../features/anduin-vale-angaladh.md)
- [docs/features/bandit-management.md](../features/bandit-management.md)
- [docs/features/channel-sync.md](../features/channel-sync.md)
- [docs/features/coop-dedicated-server.md](../features/coop-dedicated-server.md)
- [docs/features/dale-lord-expansion.md](../features/dale-lord-expansion.md)
- [docs/features/dire-wolf.md](../features/dire-wolf.md)
- [docs/features/ered-luin.md](../features/ered-luin.md)
- [docs/features/feral-orcs.md](../features/feral-orcs.md)
- [docs/features/war-chronicle.md](../features/war-chronicle.md)
- [docs/modding/editing-safely.md](../modding/editing-safely.md)
- [docs/modding/module-dependencies.md](../modding/module-dependencies.md)
- [docs/modding/module-taom.md](../modding/module-taom.md)
- [docs/modding/modules-overview.md](../modding/modules-overview.md)
- [docs/modding/recipe-new-mod-from-zero.md](../modding/recipe-new-mod-from-zero.md)
- [docs/reference/doc-lookup.md](./doc-lookup.md)
- [docs/reference/lotrlome-armory-snapshot/README.md](lotrlome-armory-snapshot/README.md)
- [docs/reference/lotrlome-warg-gait-changes.md](./lotrlome-warg-gait-changes.md)
- [docs/reference/module-backup-sweep.md](./module-backup-sweep.md)
- [docs/reference/taom-map-settlement-naming.md](./taom-map-settlement-naming.md)
- [docs/reviews/lessons/build-tooling-workflow.md](../reviews/lessons/build-tooling-workflow.md)
- [docs/reviews/rca-hill-troll-2026-09-26.md](../reviews/rca-hill-troll-2026-09-26.md)

<!-- backlinks-end -->
