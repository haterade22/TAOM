# Provenance Register

Every named third-party source TAOM derives from, interoperates with, or was compared against, with its
license and what kind of derivation it is. This file is the single authoritative record. It is also
read by `tools/check_provenance.py`, which checks the Derivation and Status vocabulary, that each
shipped non-TAOM binary has a `redistributed` row, and that each adoption record is named here or
says "nothing taken". The rest is kept current by hand, in the same commit as the code it describes.

**This file does not ship.** It carries `uncleared` rows, which are a working list of open questions,
and publishing an open question is not the same as discharging a notice obligation. The shipped
subset lives in [`Main/_Module/THIRD-PARTY-LICENSES.txt`](../../Main/_Module/THIRD-PARTY-LICENSES.txt)
and [`Dependencies/_Module/THIRD-PARTY-LICENSES.txt`](../../Dependencies/_Module/THIRD-PARTY-LICENSES.txt),
and contains **only** `cleared` rows.

## Vocabulary

**Derivation** (closed set, checked by `tools/check_provenance.py`):

| Value | Means |
|---|---|
| `clean-room` | Source read once to produce a committed behavioural spec, implementation written from the spec without re-reading the source. TAOM's procedure is [`docs/scene-scripts/ATTRIBUTION.md`](../scene-scripts/ATTRIBUTION.md). Do not claim this unless that procedure was actually followed. |
| `behavioural-port` | Behaviour reproduced from reading the source. Structure, naming, and decomposition are TAOM's. |
| `verbatim-port` | Code shape, identifiers, or constants reproduced. |
| `data-port` | Game data (XML, JSON) copied or machine-derived from the upstream. |
| `redistributed` | The upstream's own binary or data ships in a TAOM release. |
| `interop-only` | Nothing derives from it. TAOM only coexists with its module ids, files, or load order. |
| `comparison-only` | Read for analysis. Nothing in TAOM derives from it. |

**License** is an SPDX id where one applies. Four non-SPDX values are also legal, and each means
something specific: `UNKNOWN` (nobody has established the terms), `maintainer-owned` (TAOM's own
prior work), `purchased-asset, code terms informal` (assets bought, code taken on the same
relationship without a separate written grant), and a short phrase naming a stated restriction where
the source publishes one instead of a licence.

**Status:** `cleared` (we have the right, and the notice obligation is met) · `pending-license` (terms
identified, not yet confirmed or recorded) · `uncleared` (we do not know the terms) · `removed` (the
derivation no longer exists in TAOM).

**Tokens** are the strings that identify a source in code and docs. They must be backticked. Nothing outside backticks
is ever treated as a token, which is what keeps the bare word "Alliance" from matching vanilla
`AllianceCampaignBehavior` or the French lore string "Dernière Alliance".

<!-- provenance-register-start -->

| Source | Tokens | License | Derivation | Covers | Status |
|---|---|---|---|---|---|
| Alliance | `Byak0/Alliance` `Alliance mod` | GPL-3.0 | clean-room | `Main/SceneScripts/**` | cleared |
| Alliance.Wargs (Byak0) | `Alliance.Wargs` | author-granted, terms informal | redistributed | `<game>/Modules/Alliance.Wargs/**` (and, after absorption, the warg subset inside `LOTRLOME_Armory`) | cleared |
| BetterExceptionWindow | `BetterExceptionWindow` `BEW` | AGPL-3.0 | comparison-only | (none) | cleared |
| TpacTool | `TpacTool` `szszss/TpacTool` | MIT | behavioural-port | `tools/tpac_skeleton_scan.py` `tools/tpac_clipinfo.py` | cleared |
| TpacTool (ShortJake fork) | `ShortJake/TpacTool` | MIT | interop-only | the `tools/*.ps1` tpac tools load its v0.5.1 `TpacTool.Lib.dll` at run time (`-TpacBin` / `-TpacToolBin`); never shipped, nothing derived (see the TpacTool detail) | cleared |
| NVIDIA SkillSpector | `SkillSpector` `NVIDIA/SkillSpector` | Apache-2.0 | behavioural-port | `tools/audit_claude_config.py` | cleared |
| ECC (Everything Claude Code) | `affaan-m/ECC` `everything-claude-code` `AgentShield` | MIT | behavioural-port | `tools/audit_claude_config.py`; `.claude/skills/verify/**`; `.claude/hooks/{config-protection,block-dangerous-git}.sh`; `tools/blender/harness.py` (`stance_height`) (context-budget and build-fix removed; history in git; context-save, context-restore, skill-stocktake and agent-introspection-debugging removed 2026-10-08: [skill usage audit](../reviews/skill-usage-audit-2026-10-08.md)) | cleared |
| graphify | `graphify` `graphifyy` `Graphify-Labs` `safishamsi/graphify` | Apache-2.0 (MIT when ported, see detail) | behavioural-port | `tools/doc_graph.py` `tools/graph_query.py`; `tools/graphify_taom.py` runs the CLI (interop-only, see detail) | cleared |
| MinHook | `MinHook` `MinHook.x64.dll` | BSD-2-Clause | redistributed | (removed 2026-10-05) `Main/_Module/bin/Win64_Shipping_Client/MinHook.x64.dll` `Dependencies/NativeSkinFixes.NativeHooks/MinHook/**` | removed |
| Lib.Harmony | `0Harmony.dll` `Lib.Harmony` | MIT | redistributed | (build-acquired, `Dependencies/TAOM.Dependencies.csproj` PackageReference) | cleared |
| BUTR stack | `ButterLib` `UIExtenderEx` `MBOptionScreen` `MCMv5` `BUTR.CrashReport` | MIT | redistributed | `Dependencies/_Module/bin/Win64_Shipping_Client/{Bannerlord,MCM,BUTR}*.dll`; TAOM's own reflection calls `Disable()` on two ButterLib subsystems (interop-only): `Main/Features/CrashReport/Adapters/ButterLibExceptionHandlerAdapter.cs` `Main/Adapters/ButterLibDistanceMatrixAdapter.cs` | cleared |
| .NET Foundation | `Microsoft.Extensions` `Microsoft.Bcl` `System.Buffers` `System.Memory` | MIT | redistributed | `Dependencies/_Module/bin/Win64_Shipping_Client/{Microsoft,System}*.dll` and TAOM's own copy of `System.Runtime.CompilerServices.Unsafe.dll`, which the build writes into the install's `Modules/TAOM/bin/<platform>/` | cleared |
| DryIoc (Maksim Volkau) | `DryIoc` `DryIoc.dll` | MIT | redistributed | (build-acquired, `Main/TAOM.csproj` PackageReference 4.8.8; the build writes it into the install's `Modules/TAOM/bin/<platform>/`, never into the repo); notice in `Main/_Module/THIRD-PARTY-LICENSES.txt` since 2026-10-05 | cleared |
| Json.NET (James Newton-King) | `Newtonsoft.Json` | MIT | redistributed | (build-acquired, `Main/TAOM.csproj` PackageReference 13.0.3; the build writes it into the install's `Modules/TAOM/bin/<platform>/`, never into the repo); notice in `Main/_Module/THIRD-PARTY-LICENSES.txt` since 2026-10-05 | cleared |
| Serilog | `Serilog` | Apache-2.0 | redistributed | `Dependencies/_Module/bin/Win64_Shipping_Client/Serilog*.dll` | cleared |
| Yotthani modules (FieldCamp, Refuge, SupplyLines) | none published | maintainer-commissioned | behavioural-port | `Main/Features/SupplyLines/**` `Main/Features/FieldCamp/**` `Main/Features/Refuge/**` `Main/_Module/AssetPackages/*.tpac` | cleared |
| LOTRAOM | `LOTRAOM` | maintainer-owned | data-port | `Main/_Module/ModuleData/characters/lords.xml` `Main/_Module/ModuleData/**/taom_wanderer*.xml` `Main/_Module/ModuleData/lords.xslt` `Main/_Module/ModuleData/spcultures.xslt` `Main/Features/WarOfTheRingMomentum/**` `Main/Features/Messengers/**` `Main/Features/HeroRace/**` | cleared |
| ADOD_Beasts | `ADOD_Beasts` `ADOD` `ADODHowdahObject` `ADODBeastsMissionLogic` | purchased-asset, code terms informal | behavioural-port | `Main/Features/Elephant/**` `Main/Features/ElephantLike/**` `Main/Features/Mumakil/**` `Main/Features/WarRam/**` `Main/Features/Elk/**` `Main/Features/Animalia/**` `docs/reference/lotrlome-armory-snapshot/Prefabs/taom_howdah_platform.xml` (live: `LOTRLOME_Armory/Prefabs`) | cleared |
| BehaviorTrees | `BehaviorTrees.dll` | maintainer-owned | verbatim-port | `Main/BehaviorTrees/**` | cleared |
| BannerlordTogether | `BannerlordTogether` `BattleLinkMPClient` | no-decompile policy, see detail | interop-only | (none) | cleared |
| BannerlordCoop | `BannerlordCoop` `Bannerlord-Coop-Team` `Bannerlord.Coop` | BannerlordCoop Source Available License since 2026-06-17 (no copying, distribution or use in another project without the maintainers' written permission; earlier MIT releases keep MIT) | interop-only | `Main/Features/CoopInterop/Missions/CoopMissionAuthority.cs` (binds Coop's agent registry and `CoopMissionController` by reflection; no Coop code copied); `CoopCompat/` (`TAOM.CoopCompat` compiles against Coop's `Common`, `GameInterface` and `Coop.Core` and implements its message interfaces; no Coop code copied, no Coop binary ships) | uncleared |
| BannerlordCoop.DedicatedServer | `Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer` `Bannerlord Coop LLC` | proprietary (Bannerlord Coop LLC) | interop-only | `docs/research/taom-headless-server.md` (staging and boot research read from the server repo's scripts and its staged output); `TAOM.Tests/Infrastructure/ServerLoadGateTests.cs` (reads a staged server root read-only, from `TAOM_DS_STAGE`); nothing from the repo ships and no file of it is copied | uncleared |
| TAOM-Coop (Sternab) | `Sternab/TAOM-Coop` `TAOM.CoopCompat` | author-granted, terms informal (via the maintainer, 2026-10-21; private repo, no `LICENSE`) | behavioural-port | `Main/Features/CoopInterop/CoopPlayerControlQuery.cs`; the T6 guard in `Main/Features/TroopWeight/Hooks/PartyUpgraderUpgradeReadyTroopsHook.cs`; `CoopCompat/` (the separate module, its settings handshake and its momentum relay); `docs/research/coop-compat-gap-ledger.md` (comparison only) | cleared |
| TAOM.CoopEmissaryArmory (minimalcash63) | `TAOM.CoopEmissaryArmory` `minimalcash63` | author-granted, terms informal (via the maintainer, 2026-11-15; no `LICENSE`) | behavioural-port | `Main/Features/CoopInterop/GuestTrade/**` `CoopCompat/GuestTrade/**` `Main/Adapters/GuestTradeHeroAdapter.cs` `Main/Adapters/IGuestTradeHeroAdapter.cs` | cleared |
| Yotthani Harad war paint | `HaradTattoos` `tattoo_harad` | UNKNOWN | redistributed | `Main/_Module/AssetSources/tattoos/**` `Main/_Module/Assets/tattoos/**`; the entries in `Main/_Module/ModuleData/skins.xml` | uncleared |
| Yotthani HoN mods (external developer drop) | `Features_fixed` `HoN` `yotthani/bannerlord` | MIT, (c) 2026 yotthani (the maintainer's statement of 2026-10-09; no root `LICENSE` in `yotthani/bannerlord` yet, asked for) | verbatim-port | `Main/Features/SiegeDismount/**` `Main/Features/MixedFormations/**` `Main/Features/SmartCavalryAI/**` `Main/Features/FiefManagement/**` `Main/Features/QuickActions/**` `Main/Features/EquipPresets/**` `Main/Features/CompanionTactics/**` | cleared |
| TAOM_Promoted | `TAOM_Promoted` `RF_Promoted` | UNKNOWN | behavioural-port | `Main/Features/FieldCommission/**` | uncleared |
| Yotthani TransferbuttonMenu | `TransferbuttonMenu` `HoN/TransferbuttonMenu` | MIT, (c) 2026 yotthani (the maintainer's statement of 2026-10-09; no root `LICENSE` in `yotthani/bannerlord` yet, asked for) | behavioural-port | `Main/Features/QuickActions/**` | cleared |
| ServeAsSoldier | `ServeAsSoldier` `Serve as Soldier` | UNKNOWN | comparison-only | (none) | uncleared |
| BetaDeps | `BetaDeps` | UNKNOWN | behavioural-port | `Dependencies/Foundation/{DiagLog,RuntimeLog,ReflectionUtils,VersionProbe,IncompatibleModDetector,PatchShield,SaveShield,FailureRecord,FailedModsCatalog,CollectAssemblyTypesShim}.cs` (`SubModuleConstructionGuard.cs` removed 2026-10-09) `Dependencies/AliasStubSubModule.cs` `Dependencies/SubModule.cs` | uncleared |
| NativeSkinFixes | `NativeSkinFixes` | UNKNOWN | verbatim-port | (removed 2026-10-05) `Dependencies/NativeSkinFixes.NativeHooks/**` `Main/_Module/bin/Win64_Shipping_Client/TAOM.NativeSkinFixes.dll` | removed |
| upstream chariot pack | `upstream chariot pack` `upstream-chariot-pack` | UNKNOWN | behavioural-port | `docs/features/chariot.md` `Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs` | uncleared |
| AssertAutoIgnore (poheniks) | `AssertAutoIgnore` | UNKNOWN | behavioural-port | `tools/assert_auto_ignore.py` | uncleared |
| QuietEditor (Urien586) | `QuietEditor` `Urien586/QuietEditor` | MIT | behavioural-port | `Dependencies/Foundation/{Dinen,DinenPolicy}.cs`, the answer table in `Native/Dinen/dinen_proxy.c`; notice in `Dependencies/_Module/THIRD-PARTY-LICENSES.txt` | cleared |
| tpac-importer (Urien586) | `bannerlord-tpac-importer` `Urien586/bannerlord-tpac-importer` | MIT | behavioural-port | `tools/tpac_dedup.py` (dedup and check from its `src/Compress.cs`, notice in the tool's docstring; the tool does not ship); restated facts in `docs/reference/tpac-static-prop-authoring.md` | cleared |
| scene-viewer (Urien586) | `bannerlord-scene-viewer` `Urien586/bannerlord-scene-viewer` | MIT | behavioural-port | `tools/scene_bin.py` (the first map of both files from its `FORMATS.md`, notice in the module's docstring; the tool does not ship), `tools/audit_scene_navmesh.py` (the island idea), `tools/scene_map.py` (the idea of a scene map page; no code); restated and corrected facts in `docs/reference/scene-binary-formats.md` | cleared |
| BannerlordBlenderLink (Urien586) | `BannerlordBlenderLink` `Urien586/BannerlordBlenderLink` | MIT | behavioural-port | `tools/anim_retarget.py` (the world-aim retarget from its `anim.py`, notice in the docstring), `tools/tpac_anim.py` (the first map of the skeleton, animation and clip layouts from its `tpac.py`, itself after TpacTool), `tools/blender/anim_preview.py`; none of them ships. Restated facts in `docs/reference/engine/agent-spawn-and-render-pipeline.md` and `docs/reference/bannerlord-animation-system-map.md` | cleared |
| Bannerlord Bridge (GuglagEnabler, katdou) and the Editor-Free SDK it carries (theartur2000) | `bannerlord-bridge` `kvilcins/bannerlord-bridge` `bannerlord-editor-free-sdk` | MIT | verbatim-port | `tools/mesh_package/vendor/bannerlord_mesh_writer.py` and `bannerlord_blender_mesh.py` (the add-on's own two files at `a0be1bf2`, unchanged, both licences beside them, pinned by `tools/tests/test_tpac_write_mesh.py`); `tools/mesh_package/support/bannerlord_tw_formats.py` (its FBX import settings reader and packer, moved with its notice) and the constants in `support/bannerlord_tpac_sdk.py`; behavioural port: `tools/tpac_rdc.py` (the cache file reader and packer, notice in the docstring, no code copied) and `tools/tpac_clip_cache.py` (the clip cache blob reader, packer and encoder, read from the SDK's `tpac.py` and `tw_formats.py` at `21190772`, notice in the docstring, no code copied). None of it ships in a release. Restated facts in `docs/reference/rdc-format.md` and `docs/reference/armour-piece-skinning.md` | cleared |
| ROT-Core | `ROT-Core` `ROT.dll` `ROTTownTradersBehavior` | UNKNOWN | behavioural-port | `Main/Features/EliteEmissary/**` | uncleared |
| TOR_Core | `TOR_Core` `TheOldRealms/TOR_Core` | GPL-3.0 | behavioural-port | `Main/Features/CreatureSiegeRole/**` | pending-license |
| module audio | `ModuleSounds` `taom_music_module_sounds.xml` | UNKNOWN | redistributed | `Main/_Module/ModuleSounds/**` except `StoryMusic/` (next row) | uncleared |
| Story mission music | `StoryMusic` `isengard_vs_rohan` | purchased from its composer, name not recorded | redistributed | `Main/_Module/ModuleSounds/StoryMusic/**` (see the detail) | cleared |
| Aniron (Pete Klassen) | `aniron` | UNKNOWN | redistributed | `Main/_Module/GUI/Fonts/aniron.{fnt,bfnt}` | uncleared |
| Minion Pro (Adobe) | `minionpro` `Minion Pro` | Adobe commercial, redistribution NOT granted by a desktop licence | redistributed | `Main/_Module/GUI/Fonts/minionpro.{fnt,bfnt}` | uncleared |
| Ringbearer | `ringbearer` `FS_Ringbearer` | Pete Klassen freeware: free distribution only with the original archive, private use only, no modification (see detail) | redistributed | `Main/_Module/GUI/Fonts/ringbearer.{fnt,bfnt}` `Main/_Module/GUI/FactionUI/RuntimeFonts/FS_Ringbearer/**` | uncleared |
| Cinzel (The Cinzel Project Authors) | `Cinzel` `FS_CinzelWide` | OFL-1.1, no Reserved Font Name | redistributed | `Main/_Module/GUI/FactionUI/RuntimeFonts/FS_CinzelWide/**` (licence text beside it) | cleared |
| EB Garamond (The EB Garamond Project Authors) | `EB Garamond` `FS_Garamond` | OFL-1.1, no Reserved Font Name | redistributed | `Main/_Module/GUI/FactionUI/RuntimeFonts/FS_Garamond/**` (licence text beside it) | cleared |
| Kysaro's TAOM_FactionUI, code | `TAOM_FactionUI` | UNKNOWN | behavioural-port | `Main/Features/FactionUI/**` `Main/Adapters/{FrontEnd*,IFrontEnd*,MenuMusicAdapter,IMenuMusicAdapter,PresetAppearanceAdapter,IPresetAppearanceAdapter,FactionRosterAdapter,IFactionRosterAdapter,RosterEntry,NinePatch}.cs` (see detail) | uncleared |
| Kysaro's TAOM_FactionUI, layout and tuning data | `Kysaro` | UNKNOWN | data-port | `Main/_Module/GUI/Prefabs/FactionUI/**` `Main/_Module/GUI/Brushes/TAOM{MainMenu,Loading,CharCreation,FactionScreen}.xml` `Main/_Module/ModuleData/FactionUI/**` | uncleared |
| Kysaro's TAOM_FactionUI, art | none published | UNKNOWN | redistributed | `Main/_Module/GUI/FactionUI/{RuntimeSprites,LoadingScreens}/**` `Main/_Module/Videos/FactionUI/**` | uncleared |
| Khuzdul vocabulary (J.R.R. Tolkien) | `Khuzdul` `Khazad` `Baruk` `khuzdul-lexicon` | UNKNOWN | verbatim-port | `docs/audio/khuzdul-lexicon.html` `docs/audio/vo-script-dwarves.html` | uncleared |
| Cave Troll Lightweight (Fab) | `Cave Troll Lightweight` `cave_troll_lightweight` | purchased-asset, code terms informal | data-port | `tools/oneoff/ue_export_cave_troll.py` `tools/blender/retarget_mannequin_to_human.py`; the retargeted `anim_troll_*` clips in `LOTRLOME_Armory` (live, outside the repo) | cleared |
| Animalia - Elk (male), Animalia - Moose (male) (Fab) | `Animalia` `Elk_M` `Moose_M` `animalia_elk` `animalia_moose` | purchased-asset, code terms informal | data-port | `tools/blender/reskin_animalia_to_horse.py` `tools/blender/retarget_animalia_to_horse.py` `tools/blender/animalia_to_horse_map.json` `tools/blender/measure_animalia_clips.py` `tools/blender/animalia_elk_clip_measure.json` `tools/blender/animalia_moose_clip_measure.json` `tools/gen_animalia_anim_clips.ps1` `docs/features/animalia-elk-moose.md`; meshes, clips and textures in `LOTRLOME_Armory/AssetSources/creature/elk/` and their Kit packages in `LOTRLOME_Armory/Assets/creature/elk/` (live, outside the repo) | cleared |
| Yotthani DualWield handoff, MithrilForge | `MithrilForge` `DualWield` `Bannerlord_Animation_Handoff` `TpacTool-bannerlord` | MIT (MithrilForge); the handoff document was shared with the maintainer by its author, no licence stated | comparison-only | (none; restated facts in `docs/reference/tpac-static-prop-authoring.md`, the animation reference docs, `docs/features/orc-goblin-locomotion.md` and `docs/reference/engine/mission-frame-threads-and-native-costs.md`; the measurement cited in `docs/features/butter-lib-distance-matrix.md`; from the 2026-10-15 pass also `docs/reference/engine/{campaign-tick-time-and-party-ai,save-system,gauntletui-viewmodel-screen,formations-and-team-ai}.md`, `docs/features/{skeleton-buffer-guard,diplomacy,mission-perf-heartbeat,culture-doctrine,race-abilities,melee-damage-model,signature-strikes}.md`, `docs/reference/bannerlord-animation-{system-map,clip-flags}.md`, `docs/reference/armory-guide.md`, `docs/ai-includes/creature-mount-authoring.md`, `docs/kitbash/erebor/runes.md`, `docs/reviews/audit-gondor-armory-2026-08-04.md` and `tools/README.md`; from the 2026-10-16 pass, facts added to `docs/reference/engine/formations-and-team-ai.md`; from the 2026-10-29 pass, facts added to `docs/features/{map-perf-profiler,map-view-release,shader-precompilation}.md`, `docs/reference/engine/{campaign-tick-time-and-party-ai,formations-and-team-ai,mission-frame-threads-and-native-costs,save-system}.md`, `docs/reference/tpac-static-prop-authoring.md`, `docs/reviews/lessons/testing-qa.md` and `tools/README.md`; from the 2026-11-13 pass, facts added to `docs/ai-includes/perf-method.md`, `docs/features/{combat-mechanics,culture-conversion,shader-precompilation}.md`, `docs/modding/body-properties.md`, `docs/reference/{armory-guide,head-mesh-and-groom-authoring,tpac-static-prop-authoring}.md`, `docs/reference/engine/{agent-spawn-and-render-pipeline,animation-binding-and-playback,campaign-tick-time-and-party-ai,mission-frame-threads-and-native-costs,save-system,scene-gameentity-scriptcomponent}.md` and `docs/reviews/lessons/{build-tooling-workflow,harmony-il,state-lifecycle-save}.md`) | cleared |
| Yotthani `bannerlord` repository (DualWield, FaceLearner) | `yotthani/bannerlord` `HoN/DualWield` `FaceLearner` `FaceLearner.HeadExtract` | MIT, (c) 2026 yotthani (the maintainer's statement of 2026-10-09; no root `LICENSE` yet, asked for; shared with the maintainer by its author) | comparison-only | (none; restated facts in `docs/reference/scripted-melee-strikes.md`, `docs/reference/head-mesh-and-groom-authoring.md`, `docs/features/orc-goblin-locomotion.md` and `docs/reference/engine/mission-frame-threads-and-native-costs.md`; from the 2026-10-15 pass also `docs/features/{nameplate-cull,map-view-release,mission-start-guard,skeleton-buffer-guard,shader-compile-notice}.md`, `docs/modding/{submodule-and-registration,load-order-and-dependencies}.md`, `docs/reference/engine/{agent-spawn-and-render-pipeline,animation-binding-and-playback}.md`, `docs/reference/tpac-static-prop-authoring.md`, `docs/reviews/lessons/{animation-skeleton,misc}.md`; from the 2026-10-16 pass also `docs/features/{fief-granting,gui-sprite-system,shader-precompilation}.md` and `docs/reference/engine/settlement-economy-food-prosperity.md`, plus facts added to `docs/features/map-view-release.md` and `docs/reference/engine/{gauntletui-viewmodel-screen,formations-and-team-ai}.md`; from the 2026-10-29 pass `docs/reference/external-mod-couplings.md`, plus facts added to `docs/features/{diplomacy,map-perf-profiler,troll-brute-force,wanderer-allegiance}.md`, `docs/modding/body-properties.md`, `docs/reference/engine/{campaign-tick-time-and-party-ai,gauntletui-viewmodel-screen,settlement-economy-food-prosperity}.md` and `docs/reference/{head-mesh-and-groom-authoring,race-face-and-hand-morphs,tpac-static-prop-authoring}.md`; from the 2026-11-13 pass, facts added to `docs/features/{combat-mechanics,faction-map,faction-ui,field-camp,hero-race,map-view-release,mission-perf-heartbeat,nameplate-cull,naval-travel,siege-dismount,skeleton-buffer-guard}.md`, `docs/modding/{module-map,settlements}.md`, `docs/reference/{armory-guide,bannerlord-animation-clip-flags,external-mod-couplings,head-mesh-and-groom-authoring,tpac-static-prop-authoring}.md`, `docs/reference/engine/{agent-spawn-and-render-pipeline,animation-binding-and-playback,campaign-tick-time-and-party-ai,campaign-to-mission-bridge,campaignevents-and-campaignbehavior,gamemodel-system,gauntletui-viewmodel-screen,item-equipment-model,mount-and-rider-runtime,object-system-mbobjectmanager,save-system,scene-gameentity-scriptcomponent,submodule-lifecycle-and-harmony}.md` and `docs/reviews/lessons/{adapters-taleworlds-api,animation-skeleton,campaign-mechanics,harmony-il,localization-ui,state-lifecycle-save,xslt-moduledata}.md`) | cleared |
| Yotthani VanillaTuning | `VanillaTuning` `HoN/VanillaTuning` `ShaderCompileNotice` | MIT, (c) 2026 yotthani (`HoN/VanillaTuning/LICENSE`, since `1b9ce3ba`, 2026-10-07) | verbatim-port | `Main/Features/ShaderCompileNotice/**` `Main/Features/MissionStartGuard/**` `Main/Features/SkeletonBuffer/**` `Main/Features/NameplateCull/**` `Main/Features/MapViewRelease/**`; their adapters `Main/Adapters/{I,}{MissionStartGuard,SkeletonBufferMemory,SkeletonBufferEngine,NameplateCull,MapViewRelease}Adapter.cs`; their tests `TAOM.Tests/Features/{MissionStartGuard,SkeletonBuffer,NameplateCull,MapViewRelease}/**` | cleared |
| Yotthani ShaderCacheKeeper | `ShaderCacheKeeper` `yotthani/bannerlord` `HoN/ShaderCacheKeeper` `xinput9_1_0.dll` | MIT, (c) 2026 yotthani (its own `LICENSE`) | verbatim-port | `Native/ShaderCacheKeeper/**`, and the XInput stubs and build and test layout of `Native/Dinen/**`; the built `bin/Win64_Shipping_Client/xinput9_1_0.dll` shipped through the launcher manifest | cleared |
| Ghidra | `Ghidra` `NationalSecurityAgency/ghidra` `pyghidra` | Apache-2.0 | interop-only | `tools/native_decompile.py` runs the installed tool (see detail) | cleared |
| Exoside Quad Remesher engine | `Quad Remesher` `QuadRemesher` `xremeshlib` | proprietary, local licensed dependency | comparison-only | `docs/research/quad-remesher-engine.md`; no native code, binary, license data, or mesh assets redistributed | uncleared |
| Exoside Blender bridge | `qr_exe.py` `qr_operators.py` | GPL-2.0-or-later | behavioural-port | `tools/blender/quad_remesh_job.py` `tools/tests/test_quad_remesh_job.py`; the standalone package carries the GPL notice and license text | cleared |
| Hair Tool (Bartosz Styperek, JOSECONSCO) | `Hair Tool` `hair_tool` | GPL-3.0-or-later | behavioural-port | `tools/hair_engine/**` `tools/blender/hair_engine_*.py` are behavioral implementations with GPL notices; the older `tools/blender/hair_tool_pipeline.py` bridge remains interop-only; no add-on source, node assets, textures, or presets redistributed | cleared |
| Petik 2.0.7 (Mihai Dobrin) | `Petik` `MdUtilMultiPetik` | GPL-3.0-or-later | verbatim-port | `tools/petik/Petik/**` with six recorded compatibility edits in `__init__.py` and `op_md_petik.py`; the separate KEYforce Petik installable archive carries source and license | cleared |
| Retopo Planes 1.6.3 (Nodes Interactive) | `RetopoPlanes` `Nodes Interactive` | proprietary, behavioral reference only; no product code or assets shipped | behavioural-port | `docs/research/retopo-planes-1-6-3-clean-room.md`; independently structured implementation in `tools/retopo_engine/**` `tools/blender/retopo_{adapter,operators}.py`; measured synthetic outputs in `tools/tests/fixtures/retopo_reference.json`; no source `.blend`, nodes, demo assets, or textures redistributed | cleared |
| Hindsight | `Hindsight` `vectorize-io/hindsight` | MIT | comparison-only | (none) | cleared |
| Harness² (Google Research) | `Harness²` `harness2` `google-research/harness2` | Apache-2.0 | behavioural-port | `docs/ai-includes/harness-retro.md`; `.claude/skills/harness-retro/SKILL.md` (the verdict and proposal rules; `tools/harness_retro.py` is TAOM original, see detail) | cleared |
| Stuck Battle Guard v1.0.0 (a TAOM player's workaround module) | `StuckBattleGuard` `stuckbattle.` | UNKNOWN | behavioural-port | the stuck AI battle sweep in `Main/Features/MapEventGuard/` and `Main/Adapters/StuckBattle*Adapter.cs`; see detail | uncleared |
| Kingdom Borders (Nexus mod 10699) | `Kingdom Borders` `KingdomBorders` | UNKNOWN | behavioural-port | `Main/Adapters/BorderRenderAdapter.cs`; the Heraldic layout in `Main/Features/RealmBorders/Domain/BorderPainter.cs`; the module-id check in `Main/Features/RealmBorders/Hooks/RealmBordersCampaignBehavior.cs` (interop); see detail | uncleared |
| rtk (Rust Token Killer) | `rtk` `rtk-ai/rtk` `Rust Token Killer` | Apache-2.0 (the CLI in `src/`; `engine/` and `proxy/` are BUSL-1.1 and nothing derives from them) | behavioural-port | `.claude/hooks/_shellwords.py` (`command_index`, `peel`); `tools/harness_retro.py` (`command_family`, report section 9) | cleared |
| CodeGraph | `codegraph` `colbymchenry/codegraph` `@colbymchenry/codegraph` | MIT | behavioural-port | `tools/graphify_taom.py` (interface callers in `affected`, the `tests` verb, answer-scoped staleness, `refresh --detach`); see detail | cleared |
| rea | `rea` `morluto/rea` `rea-agents` | MIT | behavioural-port | `tools/native_build_match.py` (the matching method, from its documentation; see detail); rule lines in `.claude/rules/{evidence-over-claims,simplicity-criterion,working-discipline}.md`, `.claude/skills/issue/SKILL.md`, `docs/ai-includes/perf-method.md` section 4, `tools/native_decompile.py --summary`, `.claude/skills/investigate/SKILL.md` Phase 5 step 5 and `.claude/skills/deep-review/lenses/tooling.md` item 19 (comparison-only) | cleared |
| context-mode | `context-mode` `mksglu/context-mode` | Elastic-2.0 | behavioural-port | `docs/ai-includes/agent-operating-manual.md` (execution model item 6) | cleared |
| Agent Reach | `Agent-Reach` `Panniantong/Agent-Reach` `agent-reach` | MIT | comparison-only | `tools/ingame_ledger.py` and `/release` Phase 1 item 7 and Phase 5 (the idea of a per-release acceptance ledger, from its release gate; TAOM's tool, its non-blocking design and its text are TAOM's own) | cleared |
| Paperclip | `paperclip` `paperclipai/paperclip` | MIT | behavioural-port | `tools/harness_retro.py` (section 10: tokens by agent type and model, model overrides, costliest transcripts, token growth) | cleared |
| claude-hud | `claude-hud` `jarrodwatts/claude-hud` | MIT | behavioural-port | `.claude/statusline.sh` (the usage line) | cleared |
| ralph-claude-code | `ralph-claude-code` `frankbria/ralph-claude-code` | MIT | behavioural-port | `.claude/rules/working-discipline.md` (no-progress breaker), `tools/loop_progress.py`, `.claude/skills/improve/workflows/execute.js` (run breaker), the Dead ends sections, `.claude/rules/hook-authoring.md` (digits-only arithmetic) (#996, #998) | cleared |
| impeccable | `impeccable` `pbakaus/impeccable` | Apache-2.0 | behavioural-port | `docs/reference/gauntlet-screen-checklist.md` (condensed from `critique.md`, `craft-floor.md`, `harden.md`), `tools/loc_length_report.py` (the translation-budget idea) (#1007) | cleared |
| Humanizer | `humanizer` `blader/humanizer` | MIT | behavioural-port | `docs/reference/writing-tells.md`, `.claude/rules/output-style.md` (the tell order and the reply rule) | cleared |
| dev-quality-gates | `dev-quality-gates` `mokevnin/dev-quality-gates` | CC0-1.0 | comparison-only | (none: the five gates of #1020 are TAOM's own, chosen from its list and patterns) | cleared |
| ShellCheck | `ShellCheck` `koalaman/shellcheck` | GPL-3.0 | interop-only | `tools/tests/test_shell_lint_gate.py` runs the installed tool (see detail) | cleared |
| Gitleaks | `Gitleaks` `gitleaks/gitleaks` | MIT | interop-only | `/security-scan` runs the installed tool; `.gitleaksignore` (see detail) | cleared |
| Ruff | `Ruff` `astral-sh/ruff` | MIT | interop-only | `ruff.toml`, `tools/tests/test_python_lint_gate.py` (see detail) | cleared |
| Headroom | `headroom` `headroomlabs-ai/headroom` `headroom-ai` | Apache-2.0 | comparison-only | (none: measured and not adopted; see detail) | cleared |
| ponytail | `ponytail` `DietrichGebert/ponytail` | MIT | behavioural-port | `.claude/rules/think-before-coding.md` ("Reuse before writing", the ordered reuse ladder; see detail) | cleared |
| Articles on instruction-file bloat | `aihero.dev` `techloom.it` `the-agent-daily.org` | UNKNOWN | comparison-only | (none; ideas only, written in TAOM's words: [adopt-instruction-debloat-2026-11-25.md](../reviews/adopt-instruction-debloat-2026-11-25.md)) | cleared |
| mattpocock/skills | `mattpocock/skills` | MIT | behavioural-port | `.claude/skills/improve/references/audit-playbook.md` (the shallow-module bullet); a suggested-skills field for the since-removed `/context-save`; additions to `/deep-review` lens 4, `/investigate`, `/issue`, `external-skill-ports.md`, `agent-teams.md`, `000-template.md` and `session-phase-boundaries.md`; `.claude/skills/marshal/SKILL.md`; see detail | cleared |
| pstack | `pstack` `backnotprop/pstack` | MIT | behavioural-port | `.claude/skills/deep-review/lenses/{1-standards,4-completeness}.md`, `tools/worktree_audit.py` (idea only), `docs/ai-includes/perf-method.md`, `.claude/rules/output-style.md` Part 2; see detail | cleared |
| kepano (Steph Ango): kepano-obsidian, obsidian-skills, defuddle | `kepano/kepano-obsidian` `kepano/obsidian-skills` `kepano/defuddle` | MIT | comparison-only | (none) | cleared |
| agent-browser | `agent-browser` `vercel-labs/agent-browser` | Apache-2.0 | behavioural-port | `tools/run_skill_evals.py`, `tools/evals/**` (ideas only: a routing eval with a negative control, and a hostile case that must prove delivery; no text or code; [record](../reviews/adopt-agent-browser-2026-11-08.md)) | cleared |
| Auto Ontology | `auto-ontology` `NVIDIA/auto-ontology` | Apache-2.0 | comparison-only | `.claude/rules/evidence-over-claims.md` C.4 (the idea that a capped result proves no complete list, read in its `query-validation.md` on 2026-11-08; the sentence is TAOM's own) | cleared |
| T3 Code | `pingdotgg/t3code` `t3code` | MIT | comparison-only | (none) | cleared |
| claude-plugins-official | `claude-plugins-official` `anthropics/claude-plugins-official` | Apache-2.0 | behavioural-port | `tools/test_hooks.sh` section 3b, `.claude/skills/deep-review/lenses/{1-standards,5-data-flow,tooling}.md`, `TAOM.Tests/Infrastructure/VerifyCanaryTests.cs`, `tools/harness_retro.py` section 10; see detail | cleared |
| Claude Code Game Studios | `Claude-Code-Game-Studios` `Donchitos/Claude-Code-Game-Studios` | MIT | comparison-only | `.claude/skills/deep-review/lenses/tooling.md` items 12, 17 and 18, `.claude/skills/game-run/SKILL.md` phases 4, 5 and 7 (ideas in TAOM's words); see [the record](../reviews/adopt-game-studios-2026-11-08.md) | cleared |
| jakubkrehel skills | `jakubkrehel/skills` | MIT | comparison-only | (none) | cleared |
| Blender Skills | `blender-skills` `arjun988/blender-skills` | MIT | behavioural-port | `.claude/skills/blender-asset/SKILL.md` (routing, brief, defect levels and verdict, the reference-picture steps), `tools/blender/mesh_preflight.py` and `tools/blender/qa_views.py` (the idea of a checklist gate and fixed screenshots; the checks and code are TAOM's), `docs/features/blender-asset-gates.md` (the reference analysis template, cut down), `docs/reference/ue-to-bannerlord-asset-pipeline.md` "Bake symptoms and texel density"; see [the record](../reviews/adopt-blender-skills-2026-11-13.md) | cleared |
| claude-mem | `claude-mem` `thedotmack/claude-mem` | Apache-2.0 | comparison-only | (none) | cleared |
| HyperFrames | `heygen-com/hyperframes` `hyperframes` | Apache-2.0 | comparison-only | (none) | cleared |
| ArtCraft | `storytold/artcraft` | MIT OR Apache-2.0 | comparison-only | `docs/reference/ue-to-bannerlord-asset-pipeline.md` "Generating the source" (fal's Tripo option names, found through its fal binding and confirmed on fal's page; the text is TAOM's own) | cleared |
| Achaea, help page The Trials of Mnemosyne (https://www.achaea.com/game-help?id=1668) | `Achaea` `Trials of Mnemosyne` | UNKNOWN | comparison-only | `Main/Features/LongDefeat/Domain/{BoonDeck,BoonPlan}.cs` `Main/Features/LongDefeat/Domain/SurvivalRun.Boons.cs` (the idea of a pick of three cards with banked rerolls, read on 2026-11-05; every name, text, number and rule is TAOM's own) | uncleared |
| Kysaro's knowledge notes (TAOM team member) | `Kysaro/bannerlord-knowledge-Kysaro` | UNKNOWN | comparison-only | `.claude/rules/evidence-over-claims.md` A.5, B and C.4, `docs/features/battle-load-diagnostics.md` "Scene size", `docs/reference/external-mod-couplings.md` "Kysaro's modules", traps and engine facts listed in `docs/reviews/adopt-kysaro-knowledge-2026-11-12.md` (facts and lessons only, read 2026-11-12 at `f0a4370b5`; every sentence is TAOM's own and each fact names his note) | cleared |
| claude-code-harness | `claude-code-harness` `Chachamaru127/claude-code-harness` | MIT | behavioural-port | `.claude/hooks/record-session-edit.sh`, `.claude/hooks/_session_ledger.sh` and the per-session path of `.claude/hooks/check-verification-evidence.sh` (a session-keyed edit record, from its file lease); the consult trigger in `.claude/rules/working-discipline.md` and the advisor consult in `.claude/agents/architect.md` (a fixed-trigger consult, from its advisor agent); see detail | cleared |
| Silas He's TAOM fix package for the Chinese community (2026-11-17, against TAOM 2.0.34 on v1.5.6) | `TAOM_fixes_and_features_20261117` `TAOM.CampaignFixes` | author-granted, terms informal (a TAOM team member; the maintainer's statement of 2026-11-17) | behavioural-port | `Main/Features/EngineBugGuards/**` `Main/Features/MapEventGuard/Hooks/Patch159_HelpDefendersArmyLeader.cs` `Main/Features/Messengers/MessengerService.cs` (#1429) `Main/Features/TroopWeight/TroopTransferPlanning.cs` `Main/Features/TroopWeight/PartyScreenOwnLimits.cs` `Main/Features/TroopWeight/Hooks/TroopWeightTransferHook.cs` `Main/Features/TroopWeight/Hooks/PartyScreenLogic_Initialize_Patch.cs` `Main/Features/TroopWeight/Hooks/PartyScreenLogic_TransferAllTroops_Patch.cs` `Main/Features/TroopWeight/Hooks/TroopWeightDisplayHook.cs` (#1430) `Main/_Module/ModuleData/characters/heroes.xml` (`lord_R1_2`) `Main/_Module/ModuleData/equipmentsets/taom_education_equipment_templates.xml` (dwarf kits) `Main/_Module/ModuleData/module_strings.xslt` (political philosophy) (#1439) `Main/Features/RealmBorders/Domain/ProvincePartitioner.cs` `Main/Features/RealmBorders/Domain/PartitionSettings.cs` (seed guard; EngineBugGuards Patch162 to Patch167) (#1444) `Main/Features/ImeGuard/**` `Client/Features/ImeGuard/ImeWindowAdapter.cs` (`TAOM.BattleExperience` `ImeGuard.cs`, #1447) | cleared |
| Substance 3D Assets (Adobe): two stone materials | `smoothed_limestone_rock_surface` `large_cliff_smooth_chalk` | UNKNOWN | data-port | `t_erebor_gate_stone_a_*` `t_erebor_gate_stone_b_*` `t_erebor_gate_floor_a_*` in `TAOM_Map/AssetSources/Scenes/erebor/textures` (live, outside the repo, since 2026-11-29); `t_erebor_gate_rock_a_*` in the gate's import package (in no module) | uncleared |

<!-- provenance-register-end -->

TAOM's own and predecessor modules. They need no row. `tools/check_provenance.py` does not scan for module ids.

<!-- taom-owned-start -->
`TAOM` `TAOM_Map` `TAOM_Online` `TAOM.Dependencies` `TAOM.NativeSkinFixes`
`LOTRLOME` `LOTRLOME_Armory` `LOTRAOM`
<!-- taom-owned-end -->

`TAOM.NativeSkinFixes` stays in that list because history docs still name it; the DLL itself was removed on 2026-10-05.

Vanilla TaleWorlds module ids (`Native`, `SandBox`, `SandBoxCore`, `StoryMode`, `CustomBattle`,
`BirthAndDeath`, `Multiplayer`, `NavalDLC`) are engine facts, not project policy, so they have no row either.

---

## Detail

### Alliance

Upstream: https://github.com/Byak0/Alliance · Pin: `version/0.6.0.0` · GPL-3.0.

The model everything else should follow. Alliance is copyleft, so a port would pull TAOM's MIT code
under GPL. Instead the source was read once to produce a committed spec, the implementation was
written from the spec, and a cross-check pass confirmed no structural collision. Procedure and the
per-file table: [`docs/scene-scripts/ATTRIBUTION.md`](../scene-scripts/ATTRIBUTION.md). Specs:
`docs/scene-scripts/specs/`. Every covered file carries a four-line header naming Alliance, its
license, and its spec.

### Alliance.Wargs

Upstream: Byak0, the author of the Alliance mod (https://github.com/Byak0/Alliance). Granted to the
TAOM maintainer with full permission to use, which is why the module ships its `AssetSources/` FBX
and PNG alongside the cooked packs. Basis recorded 2026-08-28 on the maintainer's statement; the
grant is informal, so `author-granted, terms informal` is the honest value rather than an SPDX id.
The same shape as the ADOD_Beasts row below, and worth one line in writing for the same reason.

**This corrects an earlier misclassification.** Until 2026-08-28 `Alliance.Wargs` sat in this file's
taom-owned token block, alongside `TAOM_Map` and `LOTRAOM`. That was an affirmative claim of
ownership over another author's art, which is the same defect as
an unattributed taking, pointed the other way. `tools/package_release.py:51` had it right, calling
the module "a redistributed companion" and keeping it out of `DEFAULT_MODULES`.

**Distinct from the Alliance row above.** That row covers a GPL-3.0 clean-room port of Alliance's
scene scripts into `Main/SceneScripts/**`, where the copyleft is the whole reason for the clean-room
procedure. This row covers art assets given directly to the maintainer: a different grant, a
different derivation, and no copyleft reaching TAOM's code.

**What it covers.** The warg skeleton, meshes, textures, 129 animation clips and sound bank, plus the
Isengard orc-rider equipment and uruk skin assets that ship in the same module. TAOM's warg
*behaviour* is not covered here and is not derived from Byak0: `Main/Features/Warg/**` and
`Main/Features/AdvancedCombat/**` are original TAOM work ported from LOTRAOM (see `docs/features/warg-combat.md`).

**Notice obligation.** While the module is a separate player download, the redistribution is Byak0's
own. If the warg data is absorbed into `LOTRLOME_Armory` (which `package_release.py` ships by
default), TAOM starts redistributing these assets itself, and that move must land a
`THIRD-PARTY-LICENSES.txt` entry naming Byak0 in the same change.

### BetterExceptionWindow

Upstream: https://www.nexusmods.com/mountandblade2bannerlord/mods/3535 · Pin: v8.0.0 · AGPL-3.0.

Design reference only, and the reasoning is recorded at
[`docs/features/crash-report.md:7`](../features/crash-report.md): BEW is AGPL, so TAOM authored
equivalents from scratch and used BEW only for *what to patch* and *what to display*. Nothing in
`Main/Features/CrashReport/**` derives from BEW's expression.

### TpacTool

Upstream: https://github.com/szszss/TpacTool · MIT.

The `.tpac` binary format was reverse-engineered from decompiling `TpacTool.Lib.dll`. MIT permits
this; the attribution is at [`docs/tools/spider-skeleton-tpac-tools.md:378`](../tools/spider-skeleton-tpac-tools.md).

Since 2026-10-14 the PowerShell tpac tools load `TpacTool.Lib.dll` from ShortJake's fork,
https://github.com/ShortJake/TpacTool (MIT, a fork of hunharibo/TpacTool), release v0.5.1, through `-TpacBin`
or `-TpacToolBin`.
That is `interop-only`: the library is loaded at run time on the desktop, never shipped, and no code is derived
from it.

### NVIDIA SkillSpector

Upstream: https://github.com/NVIDIA/SkillSpector · Apache-2.0.

A calibrated subset of the deterministic `static_patterns_*` and `behavioral_ast` analyzers, with the
Apache-2.0 §4 attribution preserved in the file header (`tools/audit_claude_config.py:14-22`). The
LangGraph runtime and LLM analyzers were not ported. Note the deliberate carve-out: the upstream's
DRL-1.1 / unlicensed Neo23x0-derived `.yar` files were **not** vendored, and `tools/yara_rules/` is
TAOM clean-room original. Adoption record: [`docs/reviews/adopt-skillspector-2026-06-22.md`](../reviews/adopt-skillspector-2026-06-22.md).

### ECC (Everything Claude Code)

Upstream: https://github.com/affaan-m/ECC (formerly `affaan-m/everything-claude-code`) · MIT.

Ideas and procedures re-expressed in TAOM's own words and code across four reviews (early 2026, the
2026-04-26 ecosystem review, 2026-05-29, 2026-09-29); no ECC file was copied or installed. The
config scanner is a calibrated subset of AgentShield's categories. The file itself names ECC in
`audit_claude_config.py`, `block-dangerous-git.sh` and `harness.py`; the early-2026
ports (`verify`, `config-protection.sh`, and two MCP health hooks since deleted) carry
no attribution line, and their record is the "Everything-Claude-Code Cherry-Pick" entry in
`docs/changelog-archive/CHANGELOG-2026-H1.md`. Harness tooling only: none of it ships to players, so no
`THIRD-PARTY-LICENSES.txt` entry is owed. Adoption records:
[`docs/reviews/rca-ecc-adoption-2026-05-29.md`](../reviews/rca-ecc-adoption-2026-05-29.md),
[`docs/reviews/adopt-ecc-2026-09-29.md`](../reviews/adopt-ecc-2026-09-29.md).

### graphify

Upstream: https://github.com/Graphify-Labs/graphify (formerly `safishamsi/graphify`) · PyPI `graphifyy` · Apache-2.0.

`tools/doc_graph.py` and `tools/graph_query.py` reproduce three graphify behaviours over TAOM's own
doc-link graph: the `explain` and `path` query verbs, and the god-node / bridge metrics. The
implementation is pure stdlib, reuses `lint_docs`'s link parser, and shares no code with the upstream,
but the source was read during the port, so this is `behavioural-port` and not `clean-room`. Adoption
record: [`docs/reviews/adopt-graphify-2026-06-08.md`](../reviews/adopt-graphify-2026-06-08.md);
ADR-010 Phase 5.

**License note.** The June 2026 port was made against the predecessor repo under **MIT**. The project
has since relicensed to **Apache-2.0**, retaining `LICENSE-MIT` and a `NOTICE` that reads "portions of
this software were contributed under the MIT License prior to the relicensing and remain available
under those terms." Both are permissive and neither constrains a behavioural port. Nothing from
graphify ships in a TAOM release, so no `THIRD-PARTY-LICENSES.txt` entry is owed.

**Trial install, 2026-08-18 to 2026-08-21.** graphify from the upstream `v8` branch (`graphifyy` 0.9.46, `v8` is a branch name, not a release) was installed in an
isolated `uv` venv (pinned Python 3.12, because the `leiden` extra pulls in `graspologic`, which requires Python below 3.13) and
measured against TAOM, including a full multimodal pass at 18.2M input tokens. Nothing was adopted,
and no repo code or config changed.

**Part of the workflow since 2026-09-26** ([ADR-012](../adrs/012-graphify-code-graph-in-the-workflow.md),
#677), reversing the trial's "wired into nothing". `tools/graphify_taom.py` runs the installed CLI
as a subprocess and `.claude/hooks/check-graphify-usage.sh` denies its raw write verbs; that wrapper
is `interop-only`: it copies no graphify code, and graphify's `cache.py` was read only to find where
its stat-index cache is written. Still no MCP registration, no CI job, and no `graphify * install`
subcommand (the gate now denies those). Nothing from graphify ships in a TAOM release, so the
license position above is unchanged. Remove with `uv tool uninstall graphifyy`; the wrapper then
exits 3 and every workflow step records the blast radius as UNCHECKED.

The derivation of `tools/doc_graph.py` stays `behavioural-port`. Usage:
[`docs/features/graphify-code-graph.md`](../features/graphify-code-graph.md); the trial's
measurements: [`docs/reviews/adopt-graphify-v8-2026-08-18.md`](../reviews/adopt-graphify-v8-2026-08-18.md).

### MinHook (REMOVED 2026-10-05)

**Removed 2026-10-05:** NativeSkinFixes was deleted, so MinHook is no longer redistributed and its vendored headers are gone from the tree. The record below describes what was taken; the history is in git.

Upstream: https://github.com/TsudaKageyu/minhook · Pin: v1.3.4 (DLL `FileVersion 1.3.4.0`) ·
BSD-2-Clause, Copyright (C) 2009-2017 Tsuda Kageyu.

Shipped as a binary at `Main/_Module/bin/Win64_Shipping_Client/MinHook.x64.dll`, un-ignored explicitly
in `.gitignore` (the rule went with the feature), and the headers are vendored at
`Dependencies/NativeSkinFixes.NativeHooks/MinHook/include/`. BSD-2-Clause clause 2 requires the
copyright notice be reproduced in binary redistributions, which is why
`Main/_Module/THIRD-PARTY-LICENSES.txt` now exists. Until 2026-08-13 it did not, and this condition
was unmet in every shipped release.

### LOTRAOM

Maintainer-owned predecessor project (Bannerlord 1.2.12).

Cleared: this is the maintainer's own prior work. Recorded here rather than omitted because shipped
files are machine-derived from it and a reader deserves to know which. `characters/lords.xml`, the
`taom_wanderer*` XMLs (three under `ModuleData/`, one under `ModuleData/equipmentsets/`), `lords.xslt`,
and `spcultures.xslt` are generated by
`tools/extract_wanderers.py`, `tools/generate_xslt.py` (deleted on 2026-11-13; git history keeps it), and `tools/oneoff/lords-migration/*.ps1`
reading LOTRAOM's ModuleData. `Main/Features/WarOfTheRingMomentum/**` and `Main/Features/Messengers/**`
are behavioural ports of its Momentum and messenger systems.

### Yotthani commissioned modules (FieldCamp, Refuge, SupplyLines)

Maintainer-commissioned work-for-hire, delivered 2026-08 as three standalone Bannerlord 1.4.5
modules by the same coder who built `TAOM_RacePortraits`. Ported into `Main/Features/SupplyLines/**`,
`Main/Features/FieldCamp/**` and `Main/Features/Refuge/**` as behavioural ports: the decompiled
sources were read in full while implementing, structure and naming are TAOM's, and a catalogue of
source defects was fixed rather than carried (#505/#506/#507 record them). The four authored
`AssetPackages/*.tpac` meshes (`fieldcamp_camp_a`, `fieldcamp_palisade_ring`, `refuge_camp_a`,
`refuge_palisade_ring`) are redistributed as delivered; commissioned art, terms cleared with the
maintainer. Their Harmony ids (`HoN.FieldCamp`, `HoN.Refuge`, `com.supplylines.patch`), MCM pages
and save-type ids were NOT carried into TAOM's public surface; TAOM uses its own.

`Main/Features/HeroRace/**` is a behavioural port of its `HeroRace` per-race framing and
eye-height code, including the `CharacterAvatarPatch` / `CharacterImagePatch` config format and
its camera-relative axis naming. In 2026-08 a second, independently rebuilt 1.4.x port of the
same LOTRAOM feature (`TAOM_RacePortraits`, also maintainer-commissioned) was compared against
this one; its decompiled source was read while wiring up Patch72, so that patch is a
behavioural port rather than clean-room. The module itself was not adopted. Its `cave_troll`
avatar offsets were imported as data.

### Yotthani DualWield handoff, MithrilForge

Read in full on 2026-09-18 through `/adopt-external`: `Bannerlord_Animation_Handoff_EN.md` (the DualWield mod's
animation work on Bannerlord 1.4.6, shared with the maintainer by its author, the same commissioned collaborator as
the section above) and a snapshot of `MithrilForge` (MIT, (c) yotthani; its `vendor/TpacTool` submodule points at the
private `TpacTool-bannerlord` fork and was empty). Nothing in TAOM derives from either: no code, data or asset was
taken. Engine and file-format facts the handoff reports were checked against TAOM's own evidence where possible and
restated in TAOM's words, each attributed to the review,
[`docs/reviews/adopt-yotthani-animation-handoff-2026-09-18.md`](../reviews/adopt-yotthani-animation-handoff-2026-09-18.md).

Second pass on 2026-09-29: the private repository at commit `91149e11` was read in full (the anim library and its
Python tools, `docs/anim-findings.md`, the `meshmats` and `texdds` verbs); the fork stayed unreadable. Its facts are
restated, attributed, in [`tpac-static-prop-authoring.md`](tpac-static-prop-authoring.md) and the animation reference
docs; `tools/tests/test_prefab_asset_packages.py` is TAOM's own and ports no MithrilForge code. The four camp and
refuge `AssetPackages/*.tpac` in the section above are MithrilForge's output (its item layout, read 2026-09-29); the
tool is irrelevant to their terms, which remain the commissioned-art clearance above. They have reached no player:
the editor-built releases ship only `pack0.tpac`, which does not contain them. Review:
[`docs/reviews/adopt-mithrilforge-2026-09-29.md`](../reviews/adopt-mithrilforge-2026-09-29.md).

Third pass on 2026-10-02, for the engine-performance programme: `docs/engine/*` at commit `7c556554` (native.md,
hooks.md, ai-formations.md, combat.md, taom-combat.md, rider-ik.md, modding-kit.md) and the `TpacFormat` library's
README, read in a local clone. Nothing was copied. Every native fact TAOM relies on was re-derived on TAOM's own copy of
the v1.5.3 client with TAOM's tools; the rest is tagged as yotthani's in
[`engine/mission-frame-threads-and-native-costs.md`](engine/mission-frame-threads-and-native-costs.md). Review:
[`docs/reviews/adopt-mithrilforge-engine-perf-2026-10-02.md`](../reviews/adopt-mithrilforge-engine-perf-2026-10-02.md).

Fourth pass on 2026-10-06: `docs/engine/*` and `docs/perf-audit/*` at commit `2e6fe97`, read in a local clone. The ButterLib Distance Matrix stall (#740) was measured there (`docs/engine/perf.md`); TAOM's fix is its own (it switches ButterLib's subsystem off by reflection, from ButterLib's MIT code), and yotthani's patch code in the `yotthani/bannerlord` repository, which had no licence file then, was not read. No code was copied. The ButterLib switch it led to was reviewed in [`docs/reviews/rca-butterlib-distance-matrix-2026-10-06.md`](../reviews/rca-butterlib-distance-matrix-2026-10-06.md).

Fifth pass on 2026-10-08 at `4fab7e19`: the product projects (`TpacFormat`, `Tpac`, `Core`, `Anim`, `Cli`) no longer
reference the `TpacTool-bannerlord` fork; only the two test projects do, as a second reader. The skeleton-buffer
facts of `docs/engine/native.md` were re-derived on the v1.5.4 binary and restated in
[`engine/mission-frame-threads-and-native-costs.md`](engine/mission-frame-threads-and-native-costs.md) section 10.
Nothing was copied. Review: [`docs/reviews/adopt-yotthani-2026-10-08.md`](../reviews/adopt-yotthani-2026-10-08.md).

Sixth pass on 2026-10-15 at `0a2f4761` (nine commits since `4fab7e19`): `docs/engine/perf.md` (2,117 lines) and
`docs/engine/modding-kit.md` (1,790 lines) read in full, which closes Tier 2 item 8 of the 2026-10-08 review, plus
`docs/engine/battle-behaviour-measured.md`, `docs/engine/weapon-companion-clip.md` and the `-Cores` option of
`tools/perf-audit/run_scenario.ps1`. Comparison only: nothing was copied, no code, data or asset was taken. `perf.md` is
German; its figures and findings are restated in TAOM's words (translated, not pasted), each tagged with yotthani, the file,
the commit, the evidence kind and the engine version, and the battle-behaviour figures say they were measured with TAOM
2.0.34 loaded. The docs that carry restated facts are listed in the Covers column of the row above. Review:
[`docs/reviews/adopt-yotthani-2026-10-15.md`](../reviews/adopt-yotthani-2026-10-15.md).

Seventh pass on 2026-10-16 at `ae7834aa` (`0a2f4761..ae7834aa`, two commits, one document): `docs/engine/battle-behaviour-measured.md`
removed its claim that a choke point's own `HoldChokePoint` weight guides placement better than its type, after a second
test (the best-rated choke point, 1 win of 11). TAOM's `docs/reference/engine/formations-and-team-ai.md` now carries the
second test with its hedge. Comparison only: nothing was copied. Review:
[`docs/reviews/adopt-yotthani-2026-10-16.md`](../reviews/adopt-yotthani-2026-10-16.md).

Eighth pass on 2026-10-29 at `d09f44a4` (`ae7834aa..d09f44a4`, eight commits): the engine-findings document for
TaleWorlds (`docs/engine/for-taleworlds/bannerlord-engine-findings.html`), the new `docs/engine/perf.md` section on the
campaign map's graphics options (four runs, one run's CSV checked), the deploy-test retraction in
`docs/engine/battle-behaviour-measured.md` and `tools/perf-audit/run_scenario.ps1`. The clone was blobless and read-only;
nothing was built or run. Comparison only: nothing was copied. Every measured performance fix in the findings
document was already in TAOM; the restated facts (the deployment refusal, the agent-limit figures, the failed
map-view workarounds, the save rewrite that was slower in game, the graphics-option measurements, the GPU-side
logging recipe) are tagged with yotthani, the file at the commit, the evidence kind and the engine version, and TAOM
verified what it could on v1.5.6. The docs that carry them are listed in the Covers column of the row above. Review:
[`docs/reviews/adopt-yotthani-2026-10-29.md`](../reviews/adopt-yotthani-2026-10-29.md).

Ninth pass on 2026-11-13 at `ea7a7bfb` (`d09f44a4..ea7a7bfb`, 129 commits): `docs/engine/crowd-rendering.md` (new on
main: the crowd figure costs, what does not work, the leg stepping), the cloth paragraph added to
`docs/engine/modding-kit.md`, the `RaceFit`, `Crowd` (refit, cloth, fields) and `Tpac` sources read for engine and
asset facts, and a heading-level coverage audit of every `docs/engine` and `docs/perf-audit` document against TAOM's
docs, which found the earlier passes had left little behind. The clone was blobless and read-only; nothing was built
or run. Comparison only: nothing was copied. The restated facts (the cost of a soldier against a figure, the frame
cost split, the `bone_type` table, the override-by-name GUID rule, cloth cook facts, the fitting failure
modes, a native profiling fallback) are tagged with yotthani, the file at the commit and lines, the evidence kind and
the engine version; TAOM verified what it could on v1.5.7 and marks the rest as not re-checked. The docs that carry
them are listed in the Covers column of the row above. Review:
[`docs/reviews/adopt-yotthani-2026-11-13.md`](../reviews/adopt-yotthani-2026-11-13.md).

### Yotthani `bannerlord` repository (DualWield, FaceLearner)

yotthani's private monorepo `yotthani/bannerlord`, shared with the maintainer by its author (the same collaborator as
the two sections above), read on 2026-09-30 at commit `8e040ab` through `/adopt-external`. It holds the DualWield
mod's source (`HoN/DualWield`), the FaceLearner mod and its head tools (`bn faces/`), and other work that was
surveyed and parked. The repository had no licence file then, so the terms were `UNKNOWN`. Nothing in TAOM derives from
it: no code, data or asset was taken. Engine and file-format facts from DualWield and FaceLearner were checked against
the v1.5.3 decompile where possible and restated in TAOM's words, each tagged as verified by TAOM or as yotthani's
measurement, in [`scripted-melee-strikes.md`](scripted-melee-strikes.md) and
[`head-mesh-and-groom-authoring.md`](head-mesh-and-groom-authoring.md). Restating facts needs no licence. On
2026-10-09 the maintainer stated that yotthani made everything MIT, which clears the row; the repository has no root
licence file yet, so yotthani is asked to add one. Review:
[`docs/reviews/adopt-yotthani-bannerlord-2026-09-30.md`](../reviews/adopt-yotthani-bannerlord-2026-09-30.md).

Read again on 2026-10-02 at commit `2e44db7` for its performance work only (`HoN/DualWield/Core/DwPerf.cs`, the
DualWield perf and limb-ray commit messages, `bn faces/FaceLearner/PERFORMANCE_ANALYSIS.md`, two design specs);
comparison only, nothing taken. Review:
[`docs/reviews/adopt-mithrilforge-engine-perf-2026-10-02.md`](../reviews/adopt-mithrilforge-engine-perf-2026-10-02.md).

Read again on 2026-10-08 at `1ad701bd`, the whole repository this time: `HoN/VanillaTuning` (now MIT, its own row),
`HoN/PerfProbe` and `HoN/SaveBench` feature by feature (ideas only; they had no licence file then), the HoN features TAOM carries (their
rows above and below), and the rest surveyed. Review:
[`docs/reviews/adopt-yotthani-2026-10-08.md`](../reviews/adopt-yotthani-2026-10-08.md).

Fourth pass on 2026-10-15 at `784fef93` (`1ad701bd..784fef93`, 453 commits): the performance and engine surface only
(`HoN/VanillaTuning` v0.1.0 and v0.1.1 including `Core/TaomOverlap.cs`, the PerfProbe crowd proxy and crowd lab, the
`HoN/DualWield` limb-ray route, `Core/OneAgentLimbRay.cs`). Comparison only: nothing was copied. The facts TAOM restated
(the stand-aside lookups, the agent-less figure behaviour, the armour flicker above 2,340 skeletons, the
`GetAnimationName(-1)` read) are tagged with yotthani, the file at the commit and the evidence kind, and TAOM verified
what it could on v1.5.5. The docs that carry them are listed in the Covers column of the row above. Review:
[`docs/reviews/adopt-yotthani-2026-10-15.md`](../reviews/adopt-yotthani-2026-10-15.md).

Fifth pass on 2026-10-16 at `2ff002be` (`784fef93..2ff002be`, 295 commits): the campaign probe and its balance-sim
documents (`docs/balance-sim/campaign.md`, `docs/superpowers/specs/2026-10-14-sim-campaign-design.md`,
`HoN/CampaignProbe/README.md`), the RealmUI feasibility and engine notes (`docs/realm-ui/feasibility.md`,
`docs/realm-ui/research/engine-2d-gauntlet.md`, `RealmUI/Game/Theme/PictureReader.cs`, `RealmUI/Game/Flow/FlowController.cs`,
`RealmUI/Game/Map/MapCam.cs`, `RealmUI/Probe/run_probe.ps1`) and `HoN/PerfProbe/Integration/BehaviourRecorder.cs`. The
clone was blobless and read-only; nothing was built or run. Comparison only: nothing was copied. The facts TAOM restated
(siege map-event outcomes, lord party sizes, the choke-point scoring comparison, map-scene and texture timings, the
unattended-run leftovers) are tagged with yotthani, the file at the commit and lines, the evidence kind and the engine
version, and TAOM verified what it could on v1.5.5. The docs that carry them are listed in the Covers column of the
row above. Review: [`docs/reviews/adopt-yotthani-2026-10-16.md`](../reviews/adopt-yotthani-2026-10-16.md).

Sixth pass on 2026-10-29 at `6265f4a2` (`2ff002be..6265f4a2`, 817 commits): the side-boundary report written for TAOM
(`docs/taom/side-boundary-report.md`), `HoN/VanillaTuning_TAOM` side rules, `HoN/CampaignProbe`, `docs/balance-sim`
(facts only), `HoN/PerfProbe` (MapGfx), `bn faces/` (232 commits), the RealmUI research docs and engine-carrying commits
(facts only), `HoN/Armory_TAOM`, `HoN/ElbinTest` and the RingSystem build fixes. The clone was blobless and read-only;
nothing was built or run. Comparison only: nothing was copied. The restated facts (the face channel map and "Kopf
als Morph", siege relief and sally rules, the daily wanderer swap, view-model and Gauntlet layout rules, the names
other mods patch or read in TAOM) are tagged with yotthani, the file at the commit and lines, the evidence kind and
the engine version, and TAOM verified what it could on v1.5.6. Two TAOM fixes came out of the pass (#1065, and #1051
for the party popup); they are TAOM's own code. The docs that carry the facts are listed in the Covers column of the
row above. Review: [`docs/reviews/adopt-yotthani-2026-10-29.md`](../reviews/adopt-yotthani-2026-10-29.md).

Seventh pass on 2026-11-13 at `c45d8374` (`6265f4a2..c45d8374`, 438 commits): the delta (`HoN/RaceArmorFit`,
`HoN/SmithingExtended`, `HoN/RingSystem*`, `HoN/CampaignProbe` 0.3, `HoN/DualWield`, the smithing research and the sim
app specs, facts only), the whole of `HoN/VanillaTuning` and `HoN/PerfProbe` again, and the folders earlier passes had
named and skipped or read only in part: the RealmUI research docs, `HoN/TAOM_UI`, `BannerlordThemeSwitcher`, `HoN/TAOM_RacePortraits`, `TAOM_POI`,
`LOTRAOM_FactionMap`, the `bn faces` notes, `HoN/docs`, and the nineteen HoN battle and campaign modules, compared with
TAOM's port where TAOM has one (no upstream fix is missing from a port). The clone was blobless and read-only; nothing was built or
run. Comparison only: nothing was copied. The restated facts (the run-time mesh edit ledger, run-time item and
settlement rules, GUI override rules, the nameplate fade rule, clip segment facts, the cost of Harmony's
`__originalMethod`, and the names other mods read in TAOM) are tagged with yotthani, the file at the commit and
lines, the evidence kind and the engine version; TAOM verified what it could on v1.5.7 and marks the rest as not
re-checked. Four issues came out of the pass (#1184, #1185, #1186, #1194); the tests for #1186 are TAOM's own code. The docs
that carry the facts are listed in the Covers column of the row above. Review:
[`docs/reviews/adopt-yotthani-2026-11-13.md`](../reviews/adopt-yotthani-2026-11-13.md).

### Yotthani VanillaTuning

`HoN/VanillaTuning/Integration/ShaderCompileNotice.cs` (with its wiring in `VanillaTuningSubModule.cs`,
`vanillatuning.xml` and `TuningConfig.cs`) was read on 2026-10-06 at commit `5bcffde3`. The folder had no licence file then,
so the terms were `UNKNOWN`. TAOM's `ShaderCompileNotice` reproduces its behaviour (a window on its own thread that
counts `compile_shader` lines in the engine's log, shown from 10 compiles, owned by the game window and never
activated, a remembered total, BelowNormal priority meanwhile) and was written anew in TAOM's structure: a tested
pure counter, a WinForms `ApplicationContext` and timer instead of a sleep loop, texts localized on the game thread,
a dedicated-server and VanillaTuning stand-down. Because the source was read, that port is `behavioural-port`, not
`clean-room` (the row as a whole is `verbatim-port` because of the skeleton guard's block, below). On 2026-10-07 (`1b9ce3ba`) yotthani added an MIT licence to `HoN/VanillaTuning`, which clears the row.
The whole folder was read again on 2026-10-08 at `1ad701bd` to port more of it
([review](../reviews/adopt-yotthani-2026-10-08.md)).

`Main/Features/MissionStartGuard/**` (2026-10-08) adapts its `mission-start-guard`: the idea (a start method that
throws no longer leaves the mission loading for ever) and the finalizer's report are yotthani's; TAOM wraps the six start
calls of `Mission.AfterStart` with one transpiler instead of patching each behaviour type, so the code is TAOM's own
in structure. The MIT notice is in `Main/_Module/THIRD-PARTY-LICENSES.txt`.

`Main/Features/SkeletonBuffer/**` (2026-10-08) adapts its `frame-buffer-guard` and `frame-buffer-watch`. The
43-byte machine code block in `SkeletonBufferCave.cs` is yotthani's, byte for byte except the counter's displacement (TAOM
keeps the counter on a second page so the code page can be read-execute), which makes the row `verbatim-port`; the
signature scan, the install order, the adapter and the watch are TAOM's. The second pool's 42-byte block
(`BuildPool2Cave`), its site pattern and the check that the site lies in the function the pool's load calls are
TAOM's own, written on the shape of yotthani's block. The engine facts were re-derived on the
v1.5.4 binary ([engine doc](engine/mission-frame-threads-and-native-costs.md) section 10).

`Main/Features/NameplateCull/**` and `Main/Features/MapViewRelease/**` (2026-10-08) adapt its `nameplate-cull` and
`map-view-release`: yotthani's skip rule and replacement update loop, and yotthani's release of the map's scene view
every Nth cover (TAOM listens to the engine's `ScreenLayer.OnLayerActiveStateChanged` where yotthani patched
`SceneLayer.OnDeactivate`). TAOM's code is its own in structure (service, adapter, settings) and adds two skip conditions
(a plate not yet parked off screen, a plate the tutorial targets) and the campaign check before `MapScreen` is
touched.

**Class-name contract (2026-10-15).** VanillaTuning v0.1.1 (`HoN/VanillaTuning/Core/TaomOverlap.cs@784fef93`) switches
five of its own patches off when four TAOM feature classes are loaded, which makes those class names a contract with
another mod; TAOM changed nothing for it and took nothing from it. The ids, the names and the gate
(`TAOM.Tests/Composition/VanillaTuningOverlapContractTests.cs`, #808) are in
[`load-order-and-dependencies.md`](../modding/load-order-and-dependencies.md) section G.
Review: [`docs/reviews/adopt-yotthani-2026-10-15.md`](../reviews/adopt-yotthani-2026-10-15.md).

### Yotthani ShaderCacheKeeper

`HoN/ShaderCacheKeeper` in the same repository carries its own MIT licence file ((c) 2026 yotthani), one of the two
folders of the repository that has one, so its row is separate and `cleared`. Read in full on 2026-10-06 at commit `1bbdc17d`, and vendored
as code: `keeper.c`, `keeper.rc`, `build.py`, `LICENSE` and `test/host.c` are yotthani's files with TAOM's changes (listed at
the top of `keeper.c`); `test/run_tests.ps1` is yotthani's test reworked to run hermetically; `keeper.def`, `README.md` and
`test/parse_tests.c` are TAOM's. The built DLL ships in the game's `bin` folder, outside every module, and its MIT
notice is in `Main/_Module/THIRD-PARTY-LICENSES.txt`. Review:
[`docs/reviews/adopt-yotthani-shadercachekeeper-2026-10-06.md`](../reviews/adopt-yotthani-shadercachekeeper-2026-10-06.md).

### ADOD_Beasts, BehaviorTrees

Cleared, and for ADOD_Beasts the basis is recorded in the feature doc rather than assumed:
`docs/features/elephant.md:488` and `:695` state the elephant asset was **purchased from Artem, the
ADOD_Beasts author, for use in TAOM**. Note what that covers and what it does not: it is an asset
purchase, so the meshes and animations are on firm ground, while the behavioural port of the C#
(trample, mount-lock, howdah) rests on the same relationship rather than on a separate written grant.
Worth getting one line in writing from Artem covering the code as well as the art.

The dire wolves (#1081) use the purchased wolf meshes, textures, skeleton and clip masters (`data-port`, Mike bought
the pack). TAOM's clips carry warg flags on those masters, and no ADOD wolf code is taken
([dire-wolf.md](../features/dire-wolf.md)).

Since 2026-09-29 the elephant's visible body (`sk_elephant_basemesh_a`) and its six harnesses
(`SK_Elephant_Armor_Variations`) are meshes KEYforce delivered, replacing ADOD_Beasts's `elephant_mesh` and armour;
the `elephant_skeleton`, its hit capsules and the attack, hit, rear, dash, death and standing clips still come from
the purchased ADOD_Beasts asset. Since 2026-11-19 (#1474) the gait, turn, strafe and two idle clips of the elephant
and the mumak are bone keys retargeted onto `elephant_skeleton` from a second purchase, an African elephant
animation pack. The maintainer confirmed on 2026-11-18 that the retargeted keys may ship; no mesh, rig or texture
of the pack ships or is stored. By the maintainer's decision of 2026-11-20 the pack has no row in the table above
([elephant.md](../features/elephant.md), "License / provenance").
Where KEYforce's elephant meshes come from (his own work, or re-exported from the same purchase) is not recorded;
ask him and write the answer here.

Architecture dossier:
[`docs/reference/adod-beasts-architecture-and-taom-port.md`](adod-beasts-architecture-and-taom-port.md).
`BehaviorTrees.dll` was decompiled with `ilspycmd` on 2026-05-24 and inlined into `Main/BehaviorTrees/`
so the stack ships as one assembly; the header at `Main/BehaviorTrees/BehaviorTreesCore.cs:7-13`
records that and the two cleanups applied (ILSpy artifacts dropped, C# 12 primary constructors
rewritten for `LangVersion=10`).

### BannerlordTogether, BattleLinkMPClient

Interop only. Nothing derives from them. TAOM names their module ids in `SubModule.xml`
`ModulesToLoadAfterThis` for load-order reasons and detects them at runtime via `CoopPresence`, which
is a compatibility fact rather than a derivation.

**BannerlordTogether ships an explicit no-decompile / no-AI-analysis policy from its copyright
holders, and TAOM honours it.** Its Harmony id is obtained only from Harmony's public runtime
registry, never by reading its code, and `HarmonyCensusModels` is constrained to carry no IL and no
method bodies. That restriction follows from BT's stated terms and does not generalise to other mods.
Feature doc: [`docs/features/bannerlord-together-compat.md`](../features/bannerlord-together-compat.md).

### BannerlordCoop (UNCLEARED)

A different mod from BannerlordTogether; its launcher id is the bare string `Coop`. TAOM's
relationship with it is interop at runtime, but the research behind that interop is not:
[`docs/research/bannerlordcoop-internals.md`](../research/bannerlordcoop-internals.md) records a full
decompile ("`ilspycmd` 10.0.1 against the installed client assemblies, 6 DLLs into 3,270 `.cs`
files") and four verified Harmony owner ids. By this register's own vocabulary that is
`comparison-only`, the same classification ROT-Core gets, and it is why the row is `uncleared` rather
than `n/a`. The reasoning recorded at the time was that BannerlordCoop is a public upstream project
shipping generated sources in plaintext and carries no policy forbidding it, unlike BT. That
reasoning is worth confirming against the project's actual licence rather than left as an inference.

The mission ownership check (#967 C7, `CoopMissionAuthority`) adds a second, narrower relationship: it
binds Coop's `INetworkAgentRegistry`, `CoopMissionController` and `ContainerProvider` by reflection to
ask whether this peer owns an agent. That is `interop-only` (member names and shapes, nothing copied),
and it does not change the row's open licence question. The row's derivation cell holds `interop-only`; the `comparison-only` classification above covers the decompile research alone.

`TAOM.CoopCompat` (#967 C3, [ADR-014](../adrs/014-separate-coop-compat-module.md)) adds compile-time
references to Coop's public assemblies: it subscribes to Coop's `MessageBroker`, sends through
`INetwork` and implements Coop's message interfaces. That is still `interop-only`: no Coop code is
copied, and `tools/package_release.py` refuses a package that carries a Coop assembly. The maintainer
reports the Coop maintainers' permission for this module (2026-11-11). The written grant is not in
this repo, so the row stays `uncleared` until it is recorded here.

The co-op dedicated server repo, `Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer`, has its own row: it is proprietary, under a licence from Bannerlord Coop LLC. TAOM reads it for staging and boot research (the headless plan in [`docs/research/taom-headless-server.md`](../research/taom-headless-server.md)) and runs one test against a server staged from it. That is `interop-only`: TAOM ships nothing from it, copies none of its files.

### TAOM-Coop (Sternab)

Sternab's private `Sternab/TAOM-Coop` holds `TAOM.CoopCompat`, a separate compat module that kept
TAOM 2.0.29.5 running on BannerlordCoop 0.1.6 and Bannerlord 1.4.8. Sternab gave the maintainer
access and permission to port it into TAOM (2026-10-21, relayed by the maintainer). TAOM read it
to build the [gap ledger](../research/coop-compat-gap-ledger.md), which stays
comparison-only. Since #966 (2026-10-21) two TAOM pieces follow the approach of two of its
components, `TroopWeightPolicyComponent` and `TournamentBracketComponent`, which were read: the
"is this party a human player's" provider (`CoopPlayerControlQuery.cs`) and the troop weight guard
for player-driven parties (`PartyUpgraderUpgradeReadyTroopsHook.cs`). Behaviour was reproduced from
reading; structure, naming and decomposition are TAOM's (the provider is a reflection-bound
interface, the guard is one early return), hence `behavioural-port`. Further ports add their paths
to Covers. `TAOM.CoopCompat` (#967 C3) is such a port: a separate module next to TAOM, a
settings fingerprint check at join and a War of the Ring momentum relay follow his module's
approach. Guest trade (#1329) takes the request checks of his emissary relay: the hero comes from
the sender's current connection, and every field is bounded before a hero is read. The code is TAOM's own, written for Bannerlord v1.5.7 and the Coop 1.5.x API. The repo
also vendors the private `Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer` source under
`wrapper/`: that part is not Sternab's to grant and never enters this public repo.

### TAOM.CoopEmissaryArmory (minimalcash63)

minimalcash63 wrote `TAOM.CoopEmissaryArmory`, a Harmony add-on that let a co-op guest buy from the
Elite Emissary and use the armoury through the host. The maintainer received it as a binary zip with
the author's permission to port the code, credited to minimalcash63 (2026-11-15). TAOM read the
decompiled add-on and reproduced its design in TAOM's own code for #1329: the host builds TAOM's
emissary and armoury services with the guest hero's adapters, one request waits per guest, a reply
cache answers a repeated request, and the host's balance is copied back to the guest's screen. The
code is TAOM's: no Harmony patch on TAOM's presenters, localized text, a protocol version, and Sternab's
request checks, hence `behavioural-port`. The add-on's test console command was not ported.

### Yotthani HoN mods, the external developer drop `Downloads/Features_fixed/`

Seven features were ported from a drop of decompiled C# supplied by an external developer:
SiegeDismount, MixedFormations, SmartCavalryAI, FiefManagement, QuickActions, EquipPresets,
CompanionTactics. Planning record: [`docs/archive/feature-port-prompts/README.md`](../archive/feature-port-prompts/README.md).

**Identified on 2026-10-08 as yotthani's "Heir of Numenor" (HoN) mods** in `yotthani/bannerlord` (folder `HoN/`), the
same collaborator as the commissioned modules above. Evidence: yotthani's `EquipPresets` and `FormationPresets` use the
SaveSystem ids TAOM carries (726900501 with classes 101 and 102, 726900601 with class 101), with the same class and
field names, and each of those definers says TAOM defines the same ids; the HoN `MixedFormations`, `SmartCavalryAI`
and `CompanionTactics` hold the same algorithms and thresholds; yotthani's 2026-09-30 commits restore each module's
source from the 2026-04-29 release, a week before TAOM's 2026-05-07 ports. The drop folder no longer exists, so this is a fit,
not a byte comparison. `FiefManagement` may instead come from LOTRAOM: TAOM's port commit `1cad3a7e0` calls it
"port LOTRAOM remote-fief manage screen". Review:
[`docs/reviews/adopt-yotthani-2026-10-08.md`](../reviews/adopt-yotthani-2026-10-08.md).

Until 2026-10-09 no license, grant, or terms were recorded anywhere in the repo. On 2026-10-09 the maintainer
stated: "Yotthani made everything MIT." That covers this code. `yotthani/bannerlord` has no root licence file yet
(only `HoN/VanillaTuning` and `HoN/ShaderCacheKeeper` carry one), so yotthani is asked to add one. Several sites
declare the derivation as verbatim rather than behavioural, which MIT allows with the notice now in
`Main/_Module/THIRD-PARTY-LICENSES.txt`:

- `Main/Features/CompanionTactics/Roles/Models/CombatRole.cs:5` says "Ported verbatim from the original developer's drop"
- `Main/Features/EquipPresets/Models/HoNEquipmentPreset.cs:7` says "Mirrors the decompiled-source shape verbatim"
- `Main/Features/SmartCavalryAI/CavalryChargeService.cs:14` says "Differences from the v1.4 decompile baseline (intentional, port-driven)"

Two artefacts carry the donor's identity into TAOM's own public surface: the `HoN*` type-name prefix
(`HoNFormationPreset`, `HoNEquipmentPreset`, `HoNPresetItemReference`) and the deliberate reuse of the
donor's TaleWorlds SaveSystem `BaseId 726900601` so its saves import.

**Resolved 2026-10-09** by the maintainer's statement above; the MIT notice is in
`Main/_Module/THIRD-PARTY-LICENSES.txt`. **Still owed:** a root `LICENSE` in `yotthani/bannerlord`, asked of
yotthani. The drop folder itself is gone.

**Formation preset Save and Load (2026-10-09, #779).** Written after the behaviour of yotthani's HoN
`FormationPresetManager.cs` (read at `1ad701bd`): capture each formation's class, captain and hero troops; apply the
classes, then the captains, then the hero troops. Nothing was copied, and TAOM's version drives vanilla's public view
model flows where the HoN code sets the class selector by reflection. The new files
(`Main/Features/CompanionTactics/FormationPresets/FormationPresetLayout.cs`, `OOBPresetApplier.cs`,
`IOOBPresetApplier.cs`, `Models/PresetApplyResult.cs`), the Save and Load paths of `UI/OOBButtonsVM.cs` and their
tests are TAOM's own code. The Yotthani HoN mods row's `Main/Features/CompanionTactics/**` pattern covers them too: they are a
behavioural port, not verbatim, under the same MIT terms.

### TAOM_Promoted / RF_Promoted (UNCLEARED)

`Main/Features/FieldCommission/**` is described at [`docs/features/field-commission.md:20`](../features/field-commission.md)
as a "TAOM native rewrite of the `TAOM_Promoted` ('RF_Promoted') donor mod". `Domain/TroopUpgradeGraph.cs:8`
records "Ported from the donor mod's `FindUpgradedDescendantInParty`". No terms recorded. Distinct from
the `Features_fixed` drop.

### TransferbuttonMenu

`Main/Features/QuickActions/**` is declared at [`docs/features/quick-actions.md:5`](../features/quick-actions.md)
as "Ported from the external 1.2.x `TransferbuttonMenu` module". No terms were recorded until 2026-10-09. The module is yotthani's:
`yotthani/bannerlord` holds it as `HoN/TransferbuttonMenu`, with the same settings and actions (Sell Damaged, Sell
Low Value, Unequip), compared on 2026-10-08. The maintainer's statement of 2026-10-09 in the section above (MIT)
clears it too; its notice is the HoN section of `Main/_Module/THIRD-PARTY-LICENSES.txt`.

### ServeAsSoldier (UNCLEARED)

Declared comparison-only, and much of it genuinely is. But some comments cite its source by file and
line range (`Main/Features/Enlistment/TownLeavePolicy.cs:17-18` cites `Test.cs:2424-2440`), which means
its implementation was read, and `docs/reviews/sas-comparative-analysis-2026-08-08.md` is a line-level
teardown. The installed module carries no LICENSE file, so its Nexus "Permissions and credits" block
is the only source of terms.

### BetaDeps (UNCLEARED), and the derivation type was previously misstated

Eleven classes under `Dependencies/Foundation/`, plus `AliasStubSubModule.cs` and `SubModule.cs`
(whose assembly-version list "mirrors BetaDeps.Foundation.AssemblyVersionShim"). The glob is spelled
out per file rather than as `Foundation/**`, because five files in that folder (`CoopModuleList`,
`CoopPresence`, `CoopPresencePolicy`, `PatchShieldPolicy`, `SaveShieldPolicy`) are TAOM originals with
no BetaDeps derivation, and sweeping them in would assert the opposite.

Until 2026-08-13 the shipped notice claimed a "clean-room rewrite" while ten source headers said
"Ports BetaDeps.Foundation.X". Those cannot both be true, and the headers are the accurate ones: `VersionProbe.cs:13-19` knows that a
specific upstream field "was BetaDeps invention" and `SaveShield.cs:59` knows its exact patch-target
list, neither of which is derivable from a behavioural spec. There are no BetaDeps specs under `docs/`.
This is a behavioural port. `clean-room` is a term of art with a procedure attached, TAOM has that
procedure, and it was not followed here.

The `ModulesToLoadAfterThis` list at `Dependencies/_Module/SubModule.xml:20` is adapted from BetaDeps
v0.7.5.1's. A list of module ids is a compatibility fact about other people's mods, not expression.

### Module audio (UNCLEARED)

`Main/_Module/ModuleSounds/` ships 436 tracked files (342 WAV, 93 MP3) by an earlier count;
`git ls-files Main/_Module/ModuleSounds | wc -l` prints today's. No
upstream, author, or terms are recorded anywhere in the repo, and `Main/_Module/THIRD-PARTY-LICENSES.txt`
historically disclaimed audio provenance in the same breath as art and game data. The culture music
set of `cf2b9c44` ("17 cultures, 476 tracks") never reached trunk: that commit is only on the
contributor branch `origin/Theboyys-Music-Integration-1.4.5` (issue #275, open), and no file under
`ModuleSounds/taom/` is tracked on trunk (checked 2026-11-10).

The maintainer's position (2026-08-25) is that the audio is third-party in origin and is not
claimed. That is now stated explicitly rather than left to a blanket disclaimer: the audio is
excluded from TAOM's CC BY-NC-SA grant in `LICENSE-CONTENT.md`, and `THIRD-PARTY-LICENSES.txt`
carries its own section saying TAOM does not hold rights in it.

The playback engine that branch wrote (`MusicPlaybackService`, `MusicTrackIndex`,
`MusicTransitionResolver`, `Patch46_Music`) is not on trunk either; trunk's `Patch46` is a
tournament patch. TAOM's own music code is the Faction UI menu-music patch and, for #1105,
the story mission track ([music and sound events](engine/music-and-sound-events.md)).

**Story mission music.** `ModuleSounds/StoryMusic/isengard_vs_rohan.ogg` (#1105, 2026-11-10) is an
OGG encode of `Isengard vs. Rohan Third Draft.wav` from the maintainer's asset folder. The WAV is a
Cubase 14 render with no composer, copyright or description field. The maintainer bought the track
from a music composer and does not remember the composer's name (maintainer, 2026-11-11), so the row
is `cleared` on his purchase. What stays unknown: the composer's name and the purchase terms in
writing, and whether the track uses third-party samples or quotes a film, game or other melody. If
the receipt or the composer turns up, record the name and terms here. It keeps its own folder and
row so that its status can change without the rest of the audio.

**Elf voice lines.** The 195 WAV files under `ModuleSounds/LOTR/Elves/Voice/` (#1568, 2026-11-23) and the 12 OGG files under `ModuleSounds/LOTR/Heroes/Legolas/` (#1569, OGG encodes of his WAV takes) are
voice lines that the team member TierOneTemplar recorded himself for TAOM (maintainer, 2026-11-23). They
are not audio of unknown origin, as the other files of this row are. Not recorded yet: the terms on
which he gives them to TAOM. Until the maintainer records those, the files stay under the module audio
row; a folder and row of their own, as the story music has, is the next step.

### Fonts: Aniron, Minion Pro, Ringbearer (UNCLEARED)

`Main/_Module/GUI/Fonts/` ships three faces in Bannerlord's compiled `.fnt`/`.bfnt` form.

`minionpro` is the one to look at first. Minion Pro is an Adobe commercial typeface, and an Adobe
desktop font licence does not generally permit redistributing the font files themselves. That makes
it the only row in this register naming a specifically commercial rights holder, as opposed to the
unknown-terms rows around it.

`aniron` and `ringbearer` are display faces associated with the Lord of the Rings films. Terms
unrecorded for `aniron`.

Ringbearer's terms are now on file: the faction UI merged from Kysaro's module (#704) ships a second
copy of the face, converted to a runtime bitmap font (`FS_Ringbearer`), with the author's readme beside
it. The readme allows distribution "free of charge only, and only with the complete contents of the
original archive", for "private use only", and forbids "commercial use and/or modification". A bitmap
conversion shipped without the original archive meets none of the three conditions, so both copies
stay uncleared. The faction UI's other two faces, Cinzel and EB Garamond, are OFL-1.1 and cleared.

**What would clear this row:** confirm each face's redistribution terms, or substitute
freely-licensed display faces. Substitution is a small change (three files, plus whatever GUI
references them by name) and removes the exposure outright. Given that TAOM ships free and
non-commercially, that is likely the cheaper path for `minionpro` in particular.

### Kysaro's TAOM_FactionUI (UNCLEARED)

Kysaro, TAOM's lead scener and lead UI designer, built the module TAOM_FactionUI v0.1.0 for TAOM on
Bannerlord v1.5.3 and sent it to the maintainer on 2026-10-01 (the folder arrived as `HateradeUI`): a
compiled DLL and PDB with its prefabs, brushes, tuning files, images, fonts and videos, and no source.
It was merged into TAOM's Main module the same day (#704, the maintainer's decision).

- **Code (`behavioural-port`).** The DLL was decompiled with ilspycmd, and its behaviour was rebuilt in
  TAOM's architecture (patch, service, adapter) while reading the decompile, which rules out
  `clean-room`. Several behaviours were changed on purpose: images load on demand, a hero pick's name
  and skills are copied only at the end of character creation, Player Switcher's panel is hidden per
  character creation instead of the feature disabled for the session, a living hero picked on the
  faction screen is taken over through Player Switcher instead of copied (Mike, 2026-10-01), and
  English string matches became localized ones.
- **Layout and tuning data (`data-port`).** His prefabs (23 ship; five unused ones were removed), the
  four brush files and the six JSON files under `ModuleData/FactionUI/`, edited in place for
  localization, binding fixes and validation.
- **Art (`redistributed`).** The 261 runtime sprites, the ten loading screens and the menu and splash
  videos ship as delivered.
- **Fonts** have their own rows (Cinzel, EB Garamond, Ringbearer).

Nothing on file records terms. Kysaro made the module for TAOM, which makes a grant likely, but a
likely grant is not a recorded one, so the three rows are `UNKNOWN`. **What would clear them:** a
written OK from Kysaro covering the code port and the art. Separately, the review that preceded the
port noted that several faction and hero portraits resemble the film cast; whether that matters for a
free, non-commercial release is the maintainer's call. Not covered because not ported: his replacement
`character_menu_new` scene (its assets are missing), the face generator backdrop and the loading-screen
quotes (both off in his own shipped configuration).

### NativeSkinFixes (REMOVED 2026-10-05)

**Removed 2026-10-05:** the feature, its C++ source and its built DLL were deleted from the tree at the maintainer's request, so on the `bannerlord-1.5.x` line nothing here is redistributed any more and the licence question no longer blocks a release. The `bannerlord-1.4.5` line (the 1.4.8 builds) still carries the feature, parked; the maintainer chose to leave it there (2026-10-05), so the question still applies to that line. The history is in git. The text below records what was taken and why it was flagged.

`Dependencies/NativeSkinFixes.NativeHooks/**` is a port of an upstream Nexus mod of the same name,
carried through the v1.3.15 to v1.4.5 migration. Classified `verbatim-port` on the repo's own
evidence: `docs/reviews/rca-native-skin-fixes-port-2026-05-26.md` says the C++ was "copied with
minimal modification from the upstream" and that three of four review findings were "inherited
verbatim from upstream code". No upstream name, version, or terms are recorded anywhere in the repo.

**The built `TAOM.NativeSkinFixes.dll` shipped until the removal.** The feature was PARKED and disabled at the wiring
level, so it did nothing at runtime, but a disabled binary is still a redistributed one. Of every row
in this register it was the one where the licence question was actually blocking: a verbatim port with
no identified upstream, shipping in the release. The removal resolved it by dropping the binary.

### upstream chariot pack (UNCLEARED, and still unnamed)

The Rhûn war chariot came from a **different** mod than the elephant. The 2026 de-naming pass is
explicit that it de-named "the two upstream creature mods the elephant + chariot were ported from"
(`docs/changelog-archive/CHANGELOG-2026-H1.md:2261-2263`), and the elephant's is ADOD_Beasts, so the
chariot's is a second source. Its name appears nowhere in the repo, which is the euphemism problem in
its purest form: the port is documented, the source is not identifiable, and no one can check the
terms. `docs/features/chariot.md:15` records that "rights to the art confirmed by the maintainer",
which covers the assets but says nothing about the code or who granted it.

**2026-11-23, a second source.** The chariot's rig was replaced that day with one taken from another download,
which `docs/features/chariot.md` calls "the upstream chariot pack" ("The rig since 2026-11-23"). The maintainer
said that day that its rights are cleared and that the pack and its author stay unnamed in tracked text. What comes
from it: the rig package in the unversioned Armory, the two skeletons `horse_skeleton_chariot` and
`horse_chariot_rein` inside the shipped `Main/_Module/DsAssetPackages/taom_creature_skeletons.tpac`, and the reason
`tools/tpac_slim_package.py` exists. `tools/check_provenance.py` scans binaries under `_Module/bin` only, so it does
not see that package. The row's status and its file list are unchanged: both are the maintainer's decision.

This row is deliberately left with the euphemism as its token rather than a guessed name.
**To resolve:** the maintainer names the mod, and the pre-de-naming text is recoverable from history
(`git log -S chariot -- docs/` around 2026-06-12). Then the euphemisms in `docs/features/chariot.md`
(16 sites) and `Main/Features/CareerSystem/Models/TaomAgentStatCalculateModel.cs:25` become the real
name, the same way the elephant's did.

### ROT-Core (UNCLEARED)

`docs/migration/ROT-CORE-ANALYSIS.md` is a full decompile dossier of ROT-Core, produced from
`ROT.dll`. One shipped feature derives from it: [`docs/features/elite-emissary.md:11`](../features/elite-emissary.md)
records that it is "Inspired by ROT's `ROTTownTradersBehavior`". That derivation is why the row is
`behavioural-port` rather than `comparison-only`; a row cannot claim nothing derives from it while
naming thirteen files that do.

### TOR_Core (PENDING-LICENSE)

TOR_Core (The Old Realms, `TheOldRealms/TOR_Core` on GitHub) is GPL-3.0: the root `LICENSE` file is the
GNU GPL version 3 text, and GitHub reports `GPL-3.0` for the repository. Its siege logic
(`CSharpSourceCode/BattleMechanics/TORMonsterSiegeLogic.cs`) was read at commit `5ccd0b91`, whose
`SubModule.xml` declares Bannerlord v1.3.15, for four behaviours: the ladder and standing-point vetoes that keep its
monsters off siege machines, the gate damage multiplier, gate targeting, and parking its monsters
while they wait. [Creature Siege Role](../features/creature-siege-role.md) (#735)
reproduces that behaviour with TAOM's own structure: GameModel seams (an infinite detachment cost and a
gate damage hook) in place of Harmony patches, per-agent navmesh face exclusion as the climb barrier,
and per-agent routing to the gates. No code, constants or identifiers were copied, and TAOM registers no
Harmony patch for it. The gate multiplier is TAOM's own provisional value, to be set by an
in-game measurement, not TOR_Core's. The source was not re-read during implementation. Because the source was
read before the design was written, the derivation is `behavioural-port`, not `clean-room`.

Status `pending-license`: the terms are identified and nothing is yet recorded about whether a
behavioural port needs a notice under them. **To resolve:** the maintainer decides, then sets
`cleared` (with any notice it needs) or records why not.

TOR_Core is also referenced for engine behaviour only in `docs/features/dev-console.md:106`, and
[Siege Forces](../features/siege-forces.md) names it only as another owner of the troop supplier model
slot; neither derives anything from it.

---

## Adding a row

1. Name the source as it is published. No euphemisms.
2. Put every string that identifies the source in the `Tokens` column, in backticks.
3. Establish the license before writing anything into a shipped file. `UNKNOWN` is a valid value here
   and is never a valid value in `Main/_Module/THIRD-PARTY-LICENSES.txt`.
4. Pick the narrowest true `Derivation`. If you read the source while implementing, it is not
   `clean-room`, regardless of how much you changed.
5. `Covers` lists the concrete TAOM paths, not a feature name. Every file matched by a glob must name
   its source in a header or link this register; nothing checks this yet.
6. Add a detail section if the row needs more than the table can hold.
7. For a brand new adoption, run `/adopt-external` first. Its security and license pass is the front
   door; this register is where its answer gets written down.

### Cave Troll Lightweight (Fab)

Bought on Fab (Epic) on 2026-09-17 as a source of troll animation clips, skeletal mesh and textures
for the `cave_troll` race. `tools/oneoff/ue_export_cave_troll.py` exports it out of a UE 5.4 project
into a staging folder outside the repo; the retargeted clips now live in `LOTRLOME_Armory`, which is
`data-port`. **Cleared on 2026-09-23 by the maintainer's decision:** the product was bought, and the
creator's name and the Fab licence tier are not recorded (Mike: "I do not care about the fab
creator/license. We bought the product."). That decision covers every Fab purchase, so the row no longer
waits on the product page. The same acquisition path was used in July 2026 for the Fab Medieval Tent
Collection and the ElvenForestCity kit (both in `TAOM_Map/AssetSources/Scenes/`), which have no row yet;
adding them is open work, not something this row covers.

### Animalia - Elk (male) and Animalia - Moose (male) (Fab)

Bought on Fab on 2026-09-23 (#646): two quadruped packs with their own rigs, clips and textures. They
come out of UE 5.4 through the same exporter, then `tools/blender/reskin_animalia_to_horse.py` bends the
meshes onto `horse_skeleton` keeping the pack's weights and `tools/blender/retarget_animalia_to_horse.py`
moves the clips onto the same skeleton; the textures are converted to 1K. Everything derived is art and
animation data (`data-port`); no code is taken, so the "code terms informal" half of the licence value is
empty here. The derived files sit in `LOTRLOME_Armory/AssetSources/creature/elk/` and reach players
through the Armory, not through a TAOM `bin` folder, so nothing goes into a `THIRD-PARTY-LICENSES.txt`
(the same as ADOD_Beasts). Cleared under the maintainer's Fab decision recorded in the Cave Troll section.
Record: [`docs/features/animalia-elk-moose.md`](../features/animalia-elk-moose.md).

### Substance 3D Assets (Adobe): the stone of the great gate (UNCLEARED)

The four tiling texture sets of the great gate's import package (stone a, stone b, floor a, rock a; 12 maps of
1024 px) were exported on 2026-11-28 from a Substance 3D Painter project on the build machine. The project uses
two materials that the maintainer downloaded from Adobe's Substance 3D Assets library into Painter:
`smoothed_limestone_rock_surface` (stone and floor) and `large_cliff_smooth_chalk` (rock). The maps are a
machine-made result of those materials with our own parameters and colour, which is why the row says `data-port`;
the source materials themselves are in no TAOM file. Nine of the maps (stone a, stone b, floor a) were copied into
`TAOM_Map/AssetSources/Scenes/erebor/textures` on 2026-11-29 on the maintainer's word, for his first import of the
gate into the Modding Kit. `TAOM_Map` is a live module outside the repository.

**Why it is uncleared:** the session that made the maps did not read the library's licence terms or the terms of
the maintainer's subscription, so the License cell says `UNKNOWN`. To clear the row, the maintainer confirms that
his subscription allows textures made from these materials to ship in a released mod, and the row then names the
terms. The parameters of each set and the hash of each map are in `textures/SOURCE.txt` of the gate's import
package, in the asset work folder. The kingdom kits job made its own tiling sets from the same library by the same
route; they have no row here yet, and this row does not cover them.

### Khuzdul vocabulary (J.R.R. Tolkien)

Source: J.R.R. Tolkien's published writings, chiefly *The Lord of the Rings* Appendix F and the
Hornburg chapter, *The Silmarillion*, and the linguistic papers in the *History of Middle-earth*
series. License `UNKNOWN`, status `uncleared`.

**Scope of this row is deliberately narrow.** It covers the roughly thirty-eight attested Khuzdul
words and two phrases reproduced verbatim in
[`docs/audio/khuzdul-lexicon.html`](../audio/khuzdul-lexicon.html) Part 1, and their use as spoken lines
in [`docs/audio/vo-script-dwarves.html`](../audio/vo-script-dwarves.html). It is **not** a statement
about TAOM's overall relationship to Tolkien's work, which is the project's founding premise and a
much larger question this register has never addressed. Someone should open that question; this row
does not answer it.

`verbatim-port` is the narrowest true value: the words are reproduced exactly, because a language is
not paraphrasable. TAOM's own coinages, listed in Part 2 of the lexicon and marked as coinages, are
maintainer-owned and are not covered by this row.

**Explicitly excluded: the neo-Khuzdul written by David Salo for the Peter Jackson films.** It is his
creative work, TAOM derives nothing from it, and the lexicon carries a standing rule forbidding its
import. There is no row for it because there is nothing to declare, and that is the intended state.

### Ghidra

Upstream: https://github.com/NationalSecurityAgency/ghidra · Apache-2.0. Installed 2026-09-26 as
12.1.4 (#688) and upgraded 2026-11-08 to 12.2 at `E:\Tools\ghidra_12.2_PUBLIC`, with the PyGhidra 3.2.0
it bundles in a venv at `E:\Tools\ghidra-venv` (#1098). `tools/native_decompile.py` drives the installed tool through
PyGhidra's public API and copies no Ghidra code; PyGhidra's `api.py` and `core.py` were read only to
choose the calls. Nothing from Ghidra ships in a TAOM release, so no `THIRD-PARTY-LICENSES.txt` entry
is owed. Remove with the two `E:\Tools` folders; the tool then exits 2 naming the setup doc. Adoption
record: [`docs/reviews/adopt-ghidra-hindsight-2026-09-26.md`](../reviews/adopt-ghidra-hindsight-2026-09-26.md).

### ShellCheck, Gitleaks and Ruff

Installed 2026-10-26 on the desktop for the #1020 gates; nothing from any of them ships in a TAOM
release, so no `THIRD-PARTY-LICENSES.txt` entry is owed.

- **ShellCheck** (https://github.com/koalaman/shellcheck · GPL-3.0): 0.11.0 at
  `E:\Tools\shellcheck-0.11.0`, from `shellcheck-v0.11.0.zip`, SHA-256 checked against the digest
  GitHub publishes for the asset. TAOM runs the binary and links nothing, so GPL-3.0 places no
  obligation on TAOM's code.
- **Gitleaks** (https://github.com/gitleaks/gitleaks · MIT): 8.30.1 at `E:\Tools\gitleaks-8.30.1`,
  from `gitleaks_8.30.1_windows_x64.zip`, checked against the release's `checksums.txt`.
- **Ruff** (https://github.com/astral-sh/ruff · MIT): 0.17.2 from PyPI into the user site of the
  system Python, run as `python -m ruff`.

Setup on another machine: [`development-machines.md`](development-machines.md). Adoption record:
[`docs/reviews/adopt-dev-quality-gates-2026-10-26.md`](../reviews/adopt-dev-quality-gates-2026-10-26.md).

### Hindsight

Upstream: https://github.com/vectorize-io/hindsight · MIT. Evaluated on 2026-09-26 and rejected: it
conflicts with ADR-011's rule that durable knowledge lives in the repository, and its Claude Code
plugin injects recalled text into every prompt and spends an auto-detected LLM key. Its hook scripts
were read for the security pass; nothing was installed or ported. Record:
[`docs/reviews/adopt-ghidra-hindsight-2026-09-26.md`](../reviews/adopt-ghidra-hindsight-2026-09-26.md).

### Harness² (Google Research)

Upstream: https://github.com/google-research/harness2 · Apache-2.0 (paper: arXiv 2610.14224). Its
reflector and editor prompts (`harness2/core/prompts.py`) were read while writing TAOM's retro
procedure, so the derivation is a behavioural port. Taken from them, in TAOM's own words: the
per-change verdicts (helped, hurt, no observed effect, confounded) and the preference for
confounded over a guessed attribution; the rule that a proposed edit names the moment in a session
behind it; the order of preference for the form of a change, always-on text last; and "no change"
as a valid outcome. No upstream file or text was copied, so no Apache-2.0 notice is carried.
`tools/harness_retro.py` (the transcript miner) has no counterpart upstream and is TAOM original.
Nothing was installed. Record: [`docs/reviews/adopt-harness2-2026-10-21.md`](../reviews/adopt-harness2-2026-10-21.md).
The delta review of 2026-11-12 took nothing.

### claude-code-harness

Upstream: https://github.com/Chachamaru127/claude-code-harness · MIT, read at `aeb665e8`
(2026-11-11). Two behaviours were reproduced from reading the source, in TAOM's structure and words:
`go/internal/hookhandler/file_lease_hook.go` records which files each `session_id` edited, which
TAOM's shell hooks now use to judge the verification reminder per session and to tell a session
when another one edited the same file (TAOM only informs, where the lease denies); and
`agents/advisor.md` with the "Advisor Strategy" of `skills/harness-loop/SKILL.md` give a consult on
a fixed trigger that answers PLAN, CORRECTION or STOP. No upstream file, text or binary was copied,
so no MIT notice is carried. The shared-edit and post-compaction sections of
`tools/harness_retro.py` are TAOM measures of its two ideas, with no counterpart upstream. Nothing
was installed or run. Record:
[`docs/reviews/adopt-claude-code-harness-2026-11-12.md`](../reviews/adopt-claude-code-harness-2026-11-12.md).

### Stuck Battle Guard (UNCLEARED)

Stuck Battle Guard v1.0.0, a workaround module a TAOM player sent with their report of AI battles frozen
at 8000 against 0 (2026-10-06, #748). It ships its C# source; it states no license, so it is treated as
all rights reserved. Its source was read while planning TAOM's guard, which makes the derivation a
behavioural port. Taken from it: the diagnosis (re-verified against v1.5.4, written up in
[map-event-guard.md](../features/map-event-guard.md#stuck-ai-battles)), detaching destroyed parties with
`party.MapEventSide = null` (also vanilla's `DestroyPartyAction` write), excluding the main party from
that set, a grace window of 12 in-game hours, and skipping raid-like events and the player's battle.

**A first draft mirrored more than that,** and the #748 deep review caught it in two passes: the
module's detach loop (its read-back check and `-1` sentinel) and method name, its player-battle
predicate and snapshot member names, its raid-like flag's name and expression order, a fallback string,
a doc phrase, its "detached N" log wording, its detach-then-judge-again order, and its module Id
`StuckBattleGuard`. All of it was rewritten from TAOM's own spec before any commit: the detach is
vanilla's single write per party and spares quest parties as vanilla does, a battle gets one write per
pass, the player test rebuilds the engine's encountered-battle lookup null-safe, and the names
(`DetachWrecks`, `InvolvesPlayer`, `IsVillageHostileAction`, module Id `StuckBattle`) and wording are
TAOM's. Two facts stay shared because they are the engine's: a wreck is an inactive mobile party, and
the three village hostile actions are raid, forced supplies and forced volunteers. The source is named in
`StuckBattleService`'s header comment.

TAOM's own: the healthy side wins through `SetOverrideWinner`, and with both sides empty the defenders
hold (the module ends every stuck battle with no winner); an hourly in-game sweep instead of a wall-clock
timer and on-screen warnings; the co-op stand-down, the quest-party exception and the enlisted-commander
skip; and the service, adapters and tests. Nothing of the module ships. Clearing the row needs the
author's terms.

### Kingdom Borders (UNCLEARED)

Kingdom Borders v1.2.2 (Nexus mod 10699, for Bannerlord 1.4.7). The Nexus page returned HTTP 403, so
its terms are unknown and it is treated as all rights reserved. Its DLL was decompiled once for the
adoption review, [`docs/reviews/adopt-kingdom-borders-2026-09-30.md`](../reviews/adopt-kingdom-borders-2026-09-30.md),
and TAOM's Realm Borders (#698) was then written without copying code. Three things come from it:

- **The drawing recipe**, in `BorderRenderAdapter`: a copy of an engine vertex-colour material (the
  mod's is `vertex_color_mat`) with `NoModifyDepthBuffer` (plus `NoDepthTest` to draw through hills),
  each triangle in both windings, and the fade set with `GameEntity.SetAlpha`. Engine names and flags,
  learned from its source. TAOM since puts every border material in the late pass (bit 0x20000000,
  which the mod set in one of its modes) and adds the second winding only for a material that culls
  back faces.
- **The Heraldic layout**, kept on purpose by the approved design: two bands in each realm's colour
  either side of a gap on the line (`BorderPainter`). Its widths are TAOM's own, derived from the Atlas
  look in `BorderLook` (the gap is the ink line's width, 0.56, and each band half the wash, 1.3). The
  first build used the mod's MCM defaults (0.3 and 1.05); on Mike's word (2026-09-30) they were replaced,
  so no constant of the mod's is reproduced.
- **Interop:** the campaign behavior stands aside when a module with the id `KingdomBorders` (read from
  the mod's `SubModule.xml`) is active, so the map never carries two sets of lines.

Everything else differs by design: terrain-aware provinces grown from every fief instead of a Voronoi
split of settlement points, borders chosen from province ownership, tiled meshes instead of one entity
per strip, and the Atlas look, palette, map modes, names and notices are TAOM's. Nothing of it ships.
Clearing the row needs its author's terms.

### rtk (Rust Token Killer)

Upstream: https://github.com/rtk-ai/rtk, branch `develop` at `32b2ec4`. Two ideas were taken after
reading its source, so the derivation is a behavioural port. From `src/hooks/permissions.rs`: a
command is judged from its command word, read past assignments, wrapper words and the grammar a
segment split leaves behind; TAOM's `command_index` and `peel` are written from TAOM's own design
and tests (#985). From `rtk discover`: measuring which commands produce the most output in Claude
Code transcripts, which became section 9 of `tools/harness_retro.py`. No rtk code or text was
copied, so no Apache-2.0 notice is carried. The rtk v1.0.1 binary was run once, offline, on
2026-10-23 to measure it (Mike's explicit trial decision): checksum-verified, never initialised,
never in a hook or on PATH, then deleted. Record: [`docs/reviews/adopt-rtk-2026-10-23.md`](../reviews/adopt-rtk-2026-10-23.md).

### Headroom

Upstream: https://github.com/headroomlabs-ai/headroom, `main` at `7e0094d`. TAOM took nothing from it:
no code, text or idea, so no Apache-2.0 notice is carried. The 0.42.0 wheel and its Kompress model were
run offline on 2026-11-03 to measure it (Mike's explicit trial decision): in an isolated venv, never
wrapped around Claude Code, never in a hook or an MCP entry, then deleted. Record:
[`docs/reviews/adopt-headroom-2026-11-03.md`](../reviews/adopt-headroom-2026-11-03.md).

### context-mode

Upstream: https://github.com/mksglu/context-mode, `main` at `7e9ebef` · Elastic License 2.0. Its
README's "think in code" principle (a script computes across files and prints only the result) was
read while writing item 6 of the agent operating manual, so the derivation is a behavioural port.
The per-file Read table in section 9 of `tools/harness_retro.py` (#1002) is TAOM's own measurement
and has no counterpart upstream. No code or text was copied, so no ELv2 notice is carried, and
nothing was installed or run. Record: [`docs/reviews/adopt-context-mode-2026-10-26.md`](../reviews/adopt-context-mode-2026-10-26.md).

### CodeGraph

Upstream: https://github.com/colbymchenry/codegraph · MIT. Four behaviours described in its README
were reproduced in `tools/graphify_taom.py`, written from TAOM's own design and tests (#995): call
paths that follow a class to its interface, a changed-file-to-test-file mapping, a staleness warning
that names only the pending files an answer cites, and an index that refreshes itself. Its
`src/telemetry/index.ts`, `install.ps1` and `package.json` were read for the security pass only. No
CodeGraph code or text was copied, so no MIT notice is carried. Nothing was installed or run.
Record: [`docs/reviews/adopt-codegraph-2026-10-24.md`](../reviews/adopt-codegraph-2026-10-24.md).

### rea

Upstream: https://github.com/morluto/rea, `main` at `d361c53c5`, read on 2026-10-24 through the
GitHub API only: nothing was cloned, installed or run. The cross-build function matching in
`tools/native_build_match.py` follows the method rea's `docs/native-function-matching.md` describes
(exact keys first, ambiguity kept, a missing counterpart reported as unknown, never as removed). Only
that document was read, not rea's code, and the masking of x64 displacements is TAOM's own addition,
so the derivation is a behavioural port of a documented method. Five rule lines restate ideas from
rea's `AGENTS.md` and its reverse-engineering skill in TAOM's words (comparison-only). No rea text or
code was copied, so no MIT notice is carried. Record:
[`docs/reviews/adopt-rea-2026-10-24.md`](../reviews/adopt-rea-2026-10-24.md). A re-review on 2026-11-08 at
`25d3c7237`, also through the API only, restated three more ideas in TAOM's words (comparison-only): the summary
delivery of decompiled code, the search of sibling code after a fix, and the regression classes for caches and partial
failure. No text or code was copied. Record:
[`docs/reviews/adopt-rea-ghidra-2026-11-08.md`](../reviews/adopt-rea-ghidra-2026-11-08.md).

### ponytail

Upstream: https://github.com/DietrichGebert/ponytail. Its decision ladder was rewritten for TAOM as the
"Reuse before writing" list in `.claude/rules/think-before-coding.md`. No ponytail code or file was
vendored, so no MIT notice is carried, and the plugin was never installed. Record:
[`docs/reviews/adopt-ponytail-2026-06-18.md`](../reviews/adopt-ponytail-2026-06-18.md).

### mattpocock/skills

Upstream: https://github.com/mattpocock/skills. The two 2026-06-22 reviews read markdown only. The
`improve-codebase-architecture` skill gave the shallow-module lens and the deepening deletion test, which
are now one bullet in `.claude/skills/improve/references/audit-playbook.md`. The `handoff` skill gave one
field, suggested skills for the next session, which went into `/context-save` (that skill was removed
later, in commit `8b1083127`); `teach` was skipped. No text or file was vendored, so no MIT notice is
carried. Records:
[`docs/reviews/adopt-mattpocock-improve-architecture-2026-06-22.md`](../reviews/adopt-mattpocock-improve-architecture-2026-06-22.md),
[`docs/reviews/adopt-mattpocock-teach-handoff-2026-06-22.md`](../reviews/adopt-mattpocock-teach-handoff-2026-06-22.md).

A review on 2026-11-08 at `4ae2317dd` restated ideas from `code-review`, `diagnosing-bugs`, `writing-for-agents`,
`PHASE-BOUNDARIES.md`, `DESIGN-IT-TWICE.md`, `wayfinder` and `domain-modeling` in TAOM's words, as short additions to existing files and one
new page. No upstream file was vendored and nothing was installed, so no MIT notice is carried; the additions name the
source inline. Record:
[`docs/reviews/adopt-mattpocock-skills-2026-11-08.md`](../reviews/adopt-mattpocock-skills-2026-11-08.md).

A review on 2026-11-28 at `bbadaa631` restated the delegation and after-friction parts of `chief-of-staff` in TAOM's words as
the user-only skill `/marshal`, and added one phrase to the spawn preamble in `agent-teams.md`. No upstream file was
vendored and nothing was installed, so no MIT notice is carried; the skill names the source inline. Record:
[`docs/reviews/adopt-mattpocock-skills-2026-11-28.md`](../reviews/adopt-mattpocock-skills-2026-11-28.md).

### pstack

Upstream: https://github.com/backnotprop/pstack (a mirror of Cursor's `cursor/plugins/pstack`), `18b6c36`,
read from a shallow clone; nothing was installed or run. Seven ideas were restated in TAOM's words (the
two-edit test check, comment review, a verification recipe per feature, the premise test, a worktree
audit, a perf method, more prose tells). The record lists TAOM-side changes, not copied files, and the
table of them is there:
[`docs/reviews/adopt-pstack-2026-10-24.md`](../reviews/adopt-pstack-2026-10-24.md).

### claude-plugins-official

Upstream: https://github.com/anthropics/claude-plugins-official, `5826794`, read from a shallow clone;
nothing was installed or run. Five ideas were rebuilt on the TAOM side: frontmatter key
checks, two review-lens prompts, dangerous-sink rules, a canary test that must turn a run red, and
token and cache accounting. The record describes ideas ported, not files copied. Record:
[`docs/reviews/adopt-claude-plugins-official-2026-10-26.md`](../reviews/adopt-claude-plugins-official-2026-10-26.md).

### claude-mem

Upstream: https://github.com/thedotmack/claude-mem, `3ab6e1a` · Apache-2.0. Evaluated on 2026-11-08
and rejected: it conflicts with ADR-011's rule that durable knowledge lives in the repository, and its
plugin injects stored text into later sessions and calls a model for every observed session. Its hooks
and selected source files were read from a shallow clone for the security pass; nothing was installed,
run or ported. Record:
[`docs/reviews/adopt-claude-mem-2026-11-08.md`](../reviews/adopt-claude-mem-2026-11-08.md).

### ArtCraft

Upstream: https://github.com/storytold/artcraft, `79d87b2b5` · MIT OR Apache-2.0. Evaluated on
2026-11-08 and not installed. Its `NOTICE` excludes the bundled sounds, memes, skyboxes, motion data
and Mixamo renders from that license, so nothing may be copied from
`frontend/apps/artcraft/app/public/resources/`. Selected files were read through the GitHub API;
nothing was cloned, built or run. No code was ported. Its fal binding led TAOM to the Tripo option
names, which were confirmed on fal's own page and written in TAOM's words. Record:
[`docs/reviews/adopt-artcraft-2026-11-08.md`](../reviews/adopt-artcraft-2026-11-08.md).

## Retopo Planes 1.6.3 detail

The maintainer supplied the proprietary reference file, SHA-256
`6e00e628d0638fbab315076baf1db466c6b93e583f2a5123dcf50ff510441b64`. TAOM inspected its public
settings and measured independently authored synthetic outputs. The implementation uses new Python
structure and algorithms, not the product's Geometry Nodes or other expression. Repeated behavioral
comparisons make this a `behavioural-port`, not the single-pass clean-room procedure.

No product license grant is implied or asserted. The reference file, nodes, demo meshes, textures,
materials, presets, and activation data are not redistributed. The shipped notice records this
boundary. Validity corrections for crossed initialization, inverted Y mirrors, and negative
thickness are explicit in the capability matrix. `cleared` applies to that independently authored
implementation boundary. Petik is separate GPL-3.0-or-later source with its own notices.

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/adrs/010-knowledge-base-architecture.md](../adrs/010-knowledge-base-architecture.md)
- [docs/adrs/014-separate-coop-compat-module.md](../adrs/014-separate-coop-compat-module.md)
- [docs/ai-includes/external-repo-adoption.md](../ai-includes/external-repo-adoption.md)
- [docs/features/butter-lib-distance-matrix.md](../features/butter-lib-distance-matrix.md)
- [docs/features/companion-tactics.md](../features/companion-tactics.md)
- [docs/features/creature-siege-role.md](../features/creature-siege-role.md)
- [docs/features/elk.md](../features/elk.md)
- [docs/features/field-camp.md](../features/field-camp.md)
- [docs/features/map-event-guard.md](../features/map-event-guard.md)
- [docs/features/map-view-release.md](../features/map-view-release.md)
- [docs/features/mission-start-guard.md](../features/mission-start-guard.md)
- [docs/features/nameplate-cull.md](../features/nameplate-cull.md)
- [docs/features/native-build-match.md](../features/native-build-match.md)
- [docs/features/realm-borders.md](../features/realm-borders.md)
- [docs/features/refuge.md](../features/refuge.md)
- [docs/features/siege-forces.md](../features/siege-forces.md)
- [docs/features/skeleton-buffer-guard.md](../features/skeleton-buffer-guard.md)
- [docs/features/supply-lines.md](../features/supply-lines.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/module-armory.md](../modding/module-armory.md)
- [docs/modding/module-dependencies.md](../modding/module-dependencies.md)
- [docs/modding/modules-overview.md](../modding/modules-overview.md)
- [docs/reference/asset-provenance.md](./asset-provenance.md)
- [docs/reference/engine/mission-frame-threads-and-native-costs.md](engine/mission-frame-threads-and-native-costs.md)
- [docs/reference/head-mesh-and-groom-authoring.md](./head-mesh-and-groom-authoring.md)
- [docs/reference/lotrlome-elk-changes.md](./lotrlome-elk-changes.md)
- [docs/reference/lotrlome-warg-changes.md](./lotrlome-warg-changes.md)
- [docs/reference/scripted-melee-strikes.md](./scripted-melee-strikes.md)
- [docs/research/coop-compat-gap-ledger.md](../research/coop-compat-gap-ledger.md)
- [docs/research/creature-bandits-roadmap.md](../research/creature-bandits-roadmap.md)
- [docs/reviews/adopt-ghidra-hindsight-2026-09-26.md](../reviews/adopt-ghidra-hindsight-2026-09-26.md)
- [docs/reviews/adopt-graphify-2026-06-08.md](../reviews/adopt-graphify-2026-06-08.md)
- [docs/reviews/adopt-graphify-v8-2026-08-18.md](../reviews/adopt-graphify-v8-2026-08-18.md)
- [docs/reviews/adopt-harness2-2026-10-21.md](../reviews/adopt-harness2-2026-10-21.md)
- [docs/reviews/adopt-mithrilforge-engine-perf-2026-10-02.md](../reviews/adopt-mithrilforge-engine-perf-2026-10-02.md)
- [docs/reviews/adopt-yotthani-bannerlord-2026-09-30.md](../reviews/adopt-yotthani-bannerlord-2026-09-30.md)

<!-- backlinks-end -->
