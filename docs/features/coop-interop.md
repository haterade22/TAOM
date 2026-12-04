# CoopInterop

TAOM's side of sharing one campaign with a third-party co-op mod without the two corrupting each
other's saves.

**Status (2026-08-02): co-op CONFIRMED WORKING by a player.** A community member completed a real
TAOM + BannerlordCoop session. That retires the "unverified, do not tell players it works" caveat
this file carried on 2026-08-01.

Be precise about what that confirms, though: it establishes that the pair **runs and is playable**.
It does not individually confirm each gate below — nobody has audited object sets between peers, and
two known-risk paths are still unproven (see [What is NOT done](#what-is-not-done)). Report it as
"working, with known rough edges", not as "fully verified".

The same session found a **frame-rate collapse caused by TAOM's own PatchShield**, now fixed — see
[PatchShield is skipped under co-op](#patchshield-is-skipped-under-co-op).

**Field report (2026-08-03).** A testing group ran TAOM v2.0.16 on Bannerlord 1.4.7.117484 across
three configurations — BannerlordCoop v0.1.1 client-hosted, a BannerlordCoop dedicated server, and
Bannerlord Together a0.5.3.1 — and filed nine sections of findings. Most of what this file gained on
that date traces to it. It does not upgrade the framing above: the group ran a server and two
clients, not a peer-to-peer object-set audit, so "nobody has audited object sets between peers"
still stands.

> **Why this file has content now.** It was a deliberate stub pointing at
> `bannerlord-together-compat.md`, on the sound principle that a second partial copy of the compat
> rules would drift. That held while there was one co-op mod. There are now two, with different
> architectures, and the BT doc is BT-specific — so this file owns what is SHARED plus the
> BannerlordCoop-specific authority layer, and still routes rather than restates.

## Routing

| For | Read |
|---|---|
| BannerlordTogether specifics, its no-decompile policy, its boot matrix | [`bannerlord-together-compat.md`](bannerlord-together-compat.md) |
| BannerlordCoop internals — Harmony ids, tick model, policies, object identity, integration surface | [`../research/bannerlordcoop-internals.md`](../research/bannerlordcoop-internals.md) |
| Filing a BannerlordCoop issue or PR, or merging `development` into `bannerlord-1.5.x` (the Coop team's rules) | [`/coop-upstream`](../../.claude/skills/coop-upstream/SKILL.md) |
| Staging, booting, stopping and diagnosing TAOM on the dedicated server | [`coop-dedicated-server.md`](coop-dedicated-server.md) |
| What happens to the hero a joiner created, and how TAOM's character-creation grants get re-applied | [`player-possession.md`](player-possession.md) |
| Why a TAOM-less host can corrupt every hero's race on a full client | [`hero-race.md`](hero-race.md) — the degenerate-legend capture guard |
| Raw analysis evidence (133 findings, 30 adversarial verdicts) | [`../raw/bannerlordcoop/`](../raw/bannerlordcoop/) |

## The two co-op mods are different projects

| | BannerlordTogether | BannerlordCoop |
|---|---|---|
| Launcher id | `BannerlordTogether` | **`Coop`** |
| Workshop | 3761555398 | 3770450698 |
| TAOM inspection | **No-decompile policy — respected.** Ids learned only at runtime from Harmony's public registry, or from its authors | Public upstream project, ships 893 of its own generated `.cs` files; decompiled 2026-08-01 |
| TAOM support | Detected, shields applied; nothing further verified | Detected + host-authority gating (below) |

`BattleLinkMPClient` is also detected; it is a multiplayer-window mod, not a shared campaign.
**Never enable two co-op mods together** — both transpile the same campaign types and each ships its
own `0Harmony`.

### BannerlordCoop versions and the Bannerlord they need

Coop's join check refuses a client whose game version or module list differs from the server's, so a TAOM
co-op session needs the Coop build for the Bannerlord version TAOM targets. Coop's released line and its
Bannerlord v1.5 port are separate branches of [Bannerlord-Coop-Team/BannerlordCoop](https://github.com/Bannerlord-Coop-Team/BannerlordCoop):

| Coop build | Branch | Bannerlord | Works with current TAOM (v1.5.7) | Where |
|---|---|---|---|---|
| **v0.1.8 (released 2026-11-21)** | `development` at `ff01e7c67` (`development` targets v1.5.7 from this release) | v1.5.7 | **Yes.** `TAOM.CoopCompat.Tests` 119/119 against the release DLLs. On 2026-11-21 a DEBUG build of the same commit with TAOM v2.0.42 ran in the CoopMcpServer harness: Host plus 2 clients joined and saved, the save reloaded and both rejoined, and a client field battle ended in Victory and saved. The public dedicated server (same Coop DLLs) booted TAOM to SERVING on the save, and one client joined and reached the map with no ERR lines, but only after three manual steps its package lacks: TAOM helper DLLs and Coop's 0Harmony moved into the engine bin, those DLLs added to `TaleWorlds.Starter.DotNetCore.deps.json` (without it: exit 5), and `--no-watchdog` (each missing creature animation otherwise writes a 1 to 2 GB dump). Players use this release: the player guide is `CoopCompat/_Module/README.txt` | [GitHub release](https://github.com/Bannerlord-Coop-Team/BannerlordCoop/releases/tag/v0.1.8) (module id `Coop`); the Steam Workshop update was in review on 2026-11-21. The supporter nightly installs module id `CoopNightly`, which `TAOM.CoopCompat` (it depends on `Coop`) does not load with |
| v0.1.7 (released 2026-10-30) | `development` | v1.4.8 (`<GameVersion>` in `source/Coop/Coop.csproj`) | No | GitHub release and ModDB; the Coop team's ModDB "Headless Server" is the v1.4.8 dedicated server |
| v0.1.6 (released 2026-10-06) | `development` | v1.4.8 | No | as above |
| `bannerlord-1.5.x` (not released) | `bannerlord-1.5.x` | v1.5.7 since 2026-11-10 (`83c46b153`) | Built from source, yes. The port fixed the two engine signatures v1.5.7 removed ([v1.5.7-impact.md](../migration/v1.5.7-impact.md)). Since 2026-11-13 it takes `development` by direct merge, with no port PRs ([`/coop-upstream`](../../.claude/skills/coop-upstream/SKILL.md)). Live harness runs with TAOM loaded (Host plus 1 or 2 clients, save `taomcoop157`) reached the campaign on 2026-11-12 and again on 2026-11-13 at `e00afde69` | built from source; TAOM's dev install runs it |

**License (read 2026-11-12).** From 2026-06-17, new BannerlordCoop versions are source-available, not MIT: the code may be viewed and contributed to, but not copied, modified, redistributed or used in another project, nor used for a competing multiplayer or co-op mod, without the maintainers' written permission (`LICENSE` and `NOTICE.md` in the repo). Versions released before that date keep their MIT terms. So TAOM copies no Coop code, and a feature that needs Coop's mission layer outside a campaign (the Long Defeat's [multiplayer research](long-defeat.md#dependencies)) needs that permission or a contribution to Coop itself.

The v1.5 branch split from `development` on 2026-10-03 (`5f4d63cc0`), so the features `development` gained since
(v0.1.7's siege fixes, ransom, emissaries, child education and the rest) reach v1.5.6 only through a merge of
`development` into `bannerlord-1.5.x`. That merge (`development` at `c8233b09b`, mod version 0.1.8) went in
as [Coop PR #4230](https://github.com/Bannerlord-Coop-Team/BannerlordCoop/pull/4230), opened 2026-10-31 and
merged on 2026-11-05; its automated suites passed on v1.5.6. A second merge (`development` at `0a375595f`,
[Coop PR #4630](https://github.com/Bannerlord-Coop-Team/BannerlordCoop/pull/4630)) and a direct merge of
`development` at `fcd4df7b0` went in on 2026-11-13 (`aa9284167`); the Release build, unit, E2E and harness
suites passed on v1.5.7 before the push. The co-op
dedicated server is [coop-dedicated-server.md](coop-dedicated-server.md).

**Tracking:** `docs/reviews/upstream-watch.json` lists this repo under `releases`, so the session-start banner
prints an `UPSTREAM RELEASE:` line when the tag of Coop's latest full release differs from the one recorded. The
check reads GitHub at most once every 20 hours, at session start only, and a pre-release (a first v1.5 build
published as one, for example) never triggers it. Then update this table and run
`python tools/upstream_watch.py seen --repo Bannerlord-Coop-Team/BannerlordCoop --tag <tag>`.

## Where the code lives

| File | Role |
|---|---|
| `ICoopPresenceProvider` / `CoopPresenceProvider` | Test seam over static `CoopPresence`. **Process-constant**: "is a co-op module enabled". |
| `ICoopSessionProvider` / `CoopSessionProvider` | **Session-varying**: "is a session live, and do I own the simulation". Reflection-bound, no compile-time reference to Coop. |
| `IDedicatedServerProvider` / `DedicatedServerProvider` | **Process-constant**: "is there a real player in this process at all". Reads the engine's build constant `GameNetwork.IsDedicatedServer` (the server DLL returns true, the client DLL false), NOT co-op role; `TAOM.Dependencies` reads the same constant directly and `DedicatedServerProvider` is the test seam for the services. Startup code that runs before the container is built, or must not resolve a service, reads the same constant through `Main/Composition/ClientComposition.IsDedicatedServer()` (the B6c `SubModule` and `ManualPatchApplicator` guards, ADR-013). |
| `ServerAssemblyReport` | On a dedicated server only, one Info line at the start of the once-per-process part of `OnGameInitializationFinished`: `[Server] client-only assemblies loaded at game init: <names>; not loaded: <names>`, over the 16 `ClientAssemblies` names. "Not loaded" means not loaded yet, not unavailable: the Coop module loads its copies of the view layer after TAOM boots. Never throws (ADR-013, B6c). |
| `PlayerControl` / `IPlayerControlQuery` / `CoopPlayerControlQuery` | **Per entity**: "is this party, clan or hero a human player's?" (Player, NotPlayer, Unknown). Reflection-bound to Coop's `PlayerManager.TryGetControlledObjectInfo`, answers live, caches only the binding (#966). See [Who is a player](#who-is-a-player-the-fourth-question). |
| `RecruitAttributionScope` and `Hooks/CoopRecruitAttributionPatch` (Patch113) | A thread-static party id set around Coop's server-side `HandleOnRecruitmentDone`, so the party-less `OnUnitRecruited` can be charged to the recruiting guest's party leader. Policy: `SpecialResources/RecruitChargePolicy`. Applied at `Main/SubModule.cs:1862`; notes in [the patch registry](../reference/harmony-patch-registry.md). |
| `Hooks/CoopUpgradeChargePatch` (Patch144) | A postfix on Coop's server-side `PartyDoneLogicHandler.ApplyUpgradedTroopHistory`, so a player's troop upgrades charge `upgrade_cost` to that player. Coop's client cancels TAOM's queued spend when it resets the screen. Policy: `SpecialResources/RecruitChargePolicy`; [special-resources.md](special-resources.md) "Co-op upgrade charge"; notes in [the patch registry](../reference/harmony-patch-registry.md). |
| `SiegeClock/Hooks/CoopSiegeAssaultReadiness_Evaluate_Patch` (Patch184) | A transpiler on Coop's own copy of the AI assault test, `AiSiegeAssaultReadiness.Evaluate(BesiegerCamp)`. Coop's prefix replaces the engine method, so Patch182 alone would change a body that never runs. Gate for the next such case: `CoopReplacedTranspilerTargetTests`. Notes in [the patch registry](../reference/harmony-patch-registry.md). |
| `CoopSessionPolicy` | The pure authority decision, split out so it is testable without a game — same pattern as `PatchShieldPolicy` / `SaveShieldPolicy`. |
| `Missions/` (`CoopMissionRole`, `CoopMissionRoles`, `CoopMissionRolePolicy`, `ICoopMissionAuthority`, `CoopMissionAuthority`, `CoopMissionOwnership`) | The mission behavior layer (#967 C7): each TAOM behavior's role, the add-time filter, and the reflection-bound live ownership read. See [Mission behaviors](#mission-behaviors-967-c7). |
| `CoopSuppressedUiAttribute` / `CoopUiRegistrationPolicy` | Marks and filters UIExtenderEx types a co-op host has taken ownership of. |
| `SaveDefinerCollisionDetector` / `Guard` / `SaveDefinerRecord` | Base-id preflight and crash attribution. **Heuristic** — the engine keys on `_saveBaseId + saveId`, so a shared base is legal; engine-only groups are dropped and the rest warn rather than assert. [RCA](../reviews/rca-savedefiner-false-positive-2026-08-01.md). |
| `Diagnostics/HarmonyCensus*` | Runtime patch-overlap report — the sanctioned substitute for reading another mod's binary. |

Other half in `Dependencies/Foundation/`: `CoopPresence`, `CoopModuleList`, and the `PatchShield` /
`SaveShield` co-op inversions.

Code that needs compile-time Coop types (the join handshake, the momentum relay) lives in the separate
`TAOM.CoopCompat` module, never in `TAOM.dll`: [coop-compat.md](coop-compat.md),
[ADR-014](../adrs/014-separate-coop-compat-module.md).

## Layer 1 — detection (process-constant)

`CoopPresence` reads the launcher's active-module list by reflection and matches ids by **exact,
case-insensitive equality** against `CompiledModuleDefaults` ∪ shipped `coop-modules.txt`.

Exact equality is why `Coop` had to be added explicitly: nothing about `BannerlordTogether` matches
it, so from the moment BannerlordCoop shipped until 2026-08-01 **every TAOM shield was inert against
the co-op mod players actually had.** Parsing is union-only — the file can add ids, never remove a
compiled default, because it also feeds PatchShield's protected-owner allowlist.
`coop-force-active.flag` forces presence on when detection fails (renamed build, fork, unknown mod).

Adding an id requires four coupled edits, pinned by `BundledDependencyManifestTests` +
`AssemblyRedirectListTests`: `CompiledModuleDefaults`, `coop-modules.txt`, and
`<ModulesToLoadAfterThis>` in **both** `SubModule.xml` manifests (the engine ignores
`<DependedModuleMetadatas>`).

When a co-op module is active: PatchShield stops unpatching foreign owners (stripping one peer's copy
of a sync patch does not crash — it silently diverges two campaigns, which is worse); SaveShield
**rethrows** `SAVE-LOAD` faults (and only those); the HarmonyCensus writes its report.

**Role probe binds once.** `CoopSessionProvider` binds Coop's `TryGetContainer` and `IsServer` by
reflection on first use and keeps the result, success or failure. Coop loads `GameInterface` (which holds
`ContainerProvider`) and `Common` (which holds `ModInformation`) in its own `OnSubModuleLoad`, so the types exist before any session can be live and
a retry would only rescan the AppDomain for an unchanged answer. A container provider without a
readable `IsServer`, or a type finder that throws, leaves the probe unavailable and TAOM
authoritative; the failure is logged once. `CoopPlayerControlQuery` binds Coop's `PlayerManager` the
same way, once (the `Lazy` field at `CoopPlayerControlQuery.cs:30`, `Bind` at `:116`), and in a live session answers Unknown for any
entity while that bind failed.

## Layer 2 — assembly resolution

The `AssemblyResolve` handler in `Dependencies/SubModule.cs` matches on **simple name only, discarding
the requested version** — safe only while TAOM's copy is newest. BannerlordCoop ships five higher:

| Name | TAOM | Coop |
|---|---|---|
| `Serilog` | 2.0.0.0 | 4.2.0.0 |
| `System.Runtime.CompilerServices.Unsafe` | 4.0.4.1 | 6.0.1.0 |
| `System.Memory` | 4.0.1.1 | 4.0.2.0 |
| `System.Buffers` | 4.0.3.0 | 4.0.4.0 |
| `System.Numerics.Vectors` | 4.1.4.0 | 4.1.5.0 |

All five removed from `RedirectedSimpleNames`; the BUTR stack stays. A version comparison would not
work (Coop calls `Assembly.Load` with a bare partial name — no version to compare) and it cannot be
gated on co-op presence (the handler installs from a static cctor, long before any probe).

## Load order

`TAOM.Dependencies` goes **above the entire vanilla stack, `Native` included** — not merely above the
co-op mod:

```
TAOM.Dependencies → BUTR alias stubs → Native → SandBoxCore → Sandbox → StoryMode → CustomBattle
                  → TAOM_Map → LOTRLOME_Armory → TAOM → Coop → TAOM.CoopCompat
```

`TAOM` comes after `TAOM_Map` and `LOTRLOME_Armory`, as in a normal TAOM list: the engine merges
XML in launcher order and a later module's row wins, so TAOM's stylesheets and rows must land on
top of the two data modules ([load order and dependencies](../modding/load-order-and-dependencies.md),
section B). The order was wrong here until 2026-11-12. A BUTR-style launcher can still move TAOM
above `TAOM_Map`, because `TAOM_Map/SubModule.xml` asks for that; check the list by hand. Players
in Host and Client mode set this order in the launcher on every PC.

`TAOM.CoopCompat` depends on TAOM and Coop, so the launcher sorts it after both. Its code starts at the first campaign start (the Long Defeat session link at the main menu, #1280), after every module's `OnSubModuleLoad`, so on a dedicated server (where Coop has no submodule) its place against `DedicatedServer.Windows` does not matter.

**Why it is first, and not "after the vanilla modules like every other mod":** `TAOM.Dependencies`
bundles the whole BUTR stack (0Harmony, ButterLib, UIExtenderEx, MCM) and installs the
`AssemblyResolve` redirect from its **static constructor**. Everything loaded afterwards resolves
those assemblies through that hook. If anything constructs before it, a mod shipping its own bundled
`0Harmony`/`MCMv5` can win the AppDomain slot first — and then TAOM's patches attach to a Harmony
instance nobody else can see, which fails silently rather than loudly. This is pinned by the
`<ModulesToLoadAfterThis>` block in `Dependencies/_Module/SubModule.xml`, which lists `Native`,
`SandBoxCore`, `Sandbox`, `StoryMode` and `CustomBattle` explicitly, plus 20-odd known
BUTR-bundling consumer mods.

**Why `Coop` is last:** it also ships its own `0Harmony` (2.4.2.0, byte-identical to ours) plus
Mono.Cecil/MonoMod/Serilog 4.x. Constructing `TAOM.Dependencies` first lets the redirect collapse
those onto one instance, which is what keeps `Harmony.GetAllPatchedMethods()` — and therefore
PatchShield and the `[HarmonyCensus]` report — able to see across both mods. Ordering TAOM before the
co-op layer additionally matters for the `Priority.High` DeclareWar/MakePeace prefixes: TAOM validates
racial enmity and War of the Ring constraints first, so a blocked action is never synced.

A BUTR/BLSE launcher sorts this from the manifests. The explicit list matters for the vanilla
launcher and for anyone hand-ordering. Same order applies on **every** peer — Coop's join handshake
compares module lists and disconnects on a mismatch.

It does not compare their order. The Co-op group of TAOM's settings holds `CoopLoadOrderWarning`
(Warn players whose load order differs from the host's, default on), read through
`CoopSettingsProvider`. The co-op server process reads this switch each time a player joins; a
player's own value is not read. TAOM.CoopCompat then warns a player whose data mods load in another
order ([TAOM.CoopCompat](coop-compat.md)). A dedicated server takes the value from
`taom-server-settings.json`, which `ServerSettingsSource` reads once per process, so a change there
needs a server restart ([server settings](server-settings.md)). Only the server's value counts, so the
switch is excluded from the settings fingerprint. The same group holds
`CoopCareerSync` (Sync careers for co-op players), which stays in the fingerprint: see
[Career sync](#career-sync-967), and `CoopGuestLadder` (Lords' Ladder for co-op players), also in the
fingerprint: see [Lords' Ladder for co-op players](#lords-ladder-for-co-op-players).

## Layer 3 — host authority (session-varying)

**BannerlordCoop does not stop a client ticking the campaign.** Its `PartyTickPatch` blocks only the
per-entity tickers, so `DailyTickSettlementEvent` and friends never reach a client — but the **global**
`DailyTickEvent` / `HourlyTickEvent` fire on both peers. Coop's own countermeasure is a hand-written
allowlist of ~127 `RegisterEvents` prefixes over *named vanilla* types; there is no generic hook a
third-party mod can register into, so TAOM authors its own.

**Four questions, not one.** The predicates below all come out of the session/role probe. Two other
facts are process-constant and answer different questions, and a fourth is asked per party or clan
(see [Who is a player](#who-is-a-player-the-fourth-question)). Both directions have cost TAOM a real
bug: presence read where session/role was needed (the diplomacy vetoes, 2026-08-01), and no signal
at all where the dedicated-server question was the one being asked (special-resource earning,
2026-08-03).

| Signal | Question it answers | Constant for the process? | Read it at |
|---|---|---|---|
| `ICoopPresenceProvider.IsCoopActive` | Is a co-op module enabled? | Yes | Patch-application and other one-shot startup decisions — PatchShield install, UI registration |
| `ICoopSessionProvider` (the predicates below) | Is a session live, and do I own the simulation? | No | Anything that mutates shared world state |
| `IDedicatedServerProvider.IsDedicatedServer` | Is this the headless server process, whose `Hero.MainHero` is the idle world-gen hero? | Yes | Anything that credits, charges or rewards `Hero.MainHero` with no session live |
| `IPlayerControlQuery.OfParty` / `OfClan` / `OfHero` | Is this party, clan or hero driven by a human player? | No, per entity | Anything that compares a party, clan or hero against `MobileParty.MainParty` / `Clan.PlayerClan` / `Hero.MainHero`, which under co-op name only this peer, and on the server are temporarily a guest's |

**`IsDedicatedServer` is deliberately NOT derived from co-op role**, and that distinction is the
whole reason the type exists. The co-op "host" is a loopback client of a separate server process
([#967 design comment](https://github.com/haterade22/TAOM/issues/967#issuecomment-6328464305)), so no human plays on the authority process, and the
authority's own hero is nobody's whether or not it is a headless server. What the provider adds is the
no-session case: a headless server with no session live has only the idle world-gen hero the campaign was
created around. So the provider reads the
engine's build constant `GameNetwork.IsDedicatedServer` (the server DLL's getter returns true, the
client's false, and the engine reads it in `Module.Initialize` before it loads any submodule), which is a
fact about the process rather than a probe of another mod's state, and cannot change mid-session. On the
server a false answer is fatal rather than quiet (`TAOM.Dependencies` would run the client UI setup and end
the process), which a build constant cannot give.

**A question window on the server answers itself (#1698).** The server program patches `InformationManager.ShowInquiry`
and runs the window's affirmative action at once (`InquiryAutoAcceptPatch.cs` in the BannerlordCoop.DedicatedServer
repo); a text window gets no answer. `IsAuthority` does not stop it, because the server is the authority. So a
feature that asks the player something from an event or a tick checks `IsDedicatedServer` before it opens the window
and before it changes a state for it. These do: the siege defence call (the siege is still tracked), the career quest
offer, the field commission offer, the enlistment term and arrival windows, the daily duty and incident offer, the arrival
of a messenger (it stays on its way), and the field camp's move and ambush windows.

**Which predicate to use.** Four, and picking the wrong one has already shipped bugs both ways:

| Use | When |
|---|---|
| `IsAuthority` | A world-mutating handler that only BannerlordCoop can gate. Fails open to singleplayer. |
| `ShouldDeferToHost` | A shared-world DECISION (diplomacy veto, alliance enforcement, global time). Also covers co-op mods TAOM cannot probe. |
| `MayWriteSaveBackedState` | About to write a field that round-trips through a `SyncData` key. |
| `IsSinglePlayerAuthority(coop, dedicated)` | A single-player-only feature. Composes the session, defer, dedicated-server and authority terms (`!IsSessionActive && !ShouldDeferToHost && !IsDedicatedServer && IsAuthority`), read live from the two providers on each call. |

Do **not** gate on `ICoopPresenceProvider.IsCoopActive` for anything world-mutating. It is
process-constant — true whenever the module is merely *enabled* — so it disabled TAOM's diplomacy
rules for solo players and for the co-op host itself (Codex, 2026-08-01). It is correct only for
one-shot startup decisions such as UI registration.

**One consumer breaks that shape and is not a violation.**
`PlayerPossessionService.TryConsumePossession` gates on `IsCoopActive`, and what follows it is a
hero mutation. Presence is used there as an **heir-succession discriminator**, not as an authority
decision: `Hero.MainHero` also changes in ordinary solo play when the player continues as an heir,
and with no co-op module enabled the presence gate keeps a solo heir out of the re-grant path. The
other two guards are single consumption and a `SyncData`-persisted per-hero marker
(`_taom_possessionReconciledHeroes`) so a reconnect cannot re-grant. With a co-op module enabled but no
session, none of the three stops a solo heir (#1183). See [player-possession.md](player-possession.md).

`ShouldDeferToHost` keys on whether the ROLE PROBE RESOLVED, which is what makes it safe for
BannerlordTogether: TAOM cannot read host/client there, so it yields on every peer. Gating those
decisions on `IsAuthority` instead would fail open and gate nothing.

`CoopSessionPolicy.IsAuthority = !sessionActive || isServer` — **fails open to singleplayer**. Every
input is best-effort reflection into another mod; a false negative would silently disable TAOM
features for a solo player, which is worse and far less diagnosable than the divergence it guards.

Two traps the provider exists to avoid, both verified in source:

- **`ContainerProvider.Alive` is permanently `false`** — an inline static initialiser evaluated while
  the backing field is still null. Bind `TryGetContainer` instead.
- **`ModInformation.IsServer` defaults `false` and is sticky.** `IsClient` is its negation, so read
  alone it reports "client" in plain singleplayer whenever the Coop module is enabled, and "host"
  forever after hosting once. Only meaningful alongside a live session.

### Who is a player: the fourth question

Under co-op `MobileParty.MainParty` and `Clan.PlayerClan` name only the local peer, so a remote
player's party reads as an AI party. Code that means "a human drives this" asks
`IPlayerControlQuery` instead (#966, `PlayerControl.cs`, `IPlayerControlQuery.cs`,
`CoopPlayerControlQuery.cs`).

| Answer | Means |
|---|---|
| `Player` | With no session, this peer's own main party, `Clan.PlayerClan` or `Hero.MainHero`. In a session, an entity in Coop's player registry, and only that (the local entity included) |
| `NotPlayer` | The AI. With no co-op session this is everything but this peer's own party and clan, so single-player is unchanged. A session TAOM cannot see (BannerlordTogether, or a failed Coop container bind) also answers `NotPlayer`, not `Unknown`, because `IsSessionActive` is false there: remote players are not protected from desertion or the troop weight shed in that case |
| `Unknown` | A session is live but the registry is unreadable: the bind failed or the call threw |

**How it reads.** `OfParty`, `OfClan` and `OfHero` (`CoopPlayerControlQuery.cs:54,60,66`) pass the entity and
its local comparison to `Classify` (`:73`). With no session the local comparison is the answer and nothing
is scanned. In a session the registry alone decides, the local entity included: no human plays on the
authority process, the registry lists joiners only, and on the co-op server `Hero.MainHero`, `MainParty`
and the player faction are temporarily a guest's inside `BarterPlayerContext` and `MainHeroSubstitutionScope`,
so the local comparison is not a stable identity there. The decision is one reflection call to Coop's static
`PlayerManager.TryGetControlledObjectInfo(object, out ControlledObjectInfo)`. The method is bound
once through a `Lazy`, success or failure, and compiled there into a `Func<object, bool>` (an expression
with a block variable for the `out` parameter, as `CoopSessionProvider` does); a method of another shape
keeps the `MethodInfo.Invoke` path. The answer is never cached because
players join and leave. A clan counts when its `Leader` is registered. Coop registers each player's
hero, main party and clan. It does not register companions or companion-led parties, and an offline
player's party stays registered. The server's own placeholder hero is not in the registry.

**Each feature chooses what `Unknown` means.** The provider never guesses, so each caller picks the
side that costs least:

| Caller | `Unknown` treated as | Why |
|---|---|---|
| Troop weight shed (`PartyUpgraderUpgradeReadyTroopsHook.cs:52`) | Player: nothing is shed | A shed deletes troops, so doubt means skip |
| Alignment desertion (`DesertionOwnerPolicy.ShouldSkip`) | Player: no troops desert | Same reason |
| War of the Ring participation (`WarEventSnapshotAdapter.IsPlayerRelated`) | Not involved | A guess would let a stranger's wars move the shared meter |
| Special resource earning (`SpecialResourceEarnPolicy.MayEarn`) | Not a player: nobody earns | An earn writes a balance, so doubt means no write |
| Seasoned Hosts (`SeasonedHostsAdapter`) | Player: no bonus | The skill XP multiplier and the training factor are boosts for AI only, so doubt means none |
| Uncapturable Heroes (`UncapturablePlayerCheck`, #1139) | Player: vanilla captures | A capture is a valid state and a player made a fugitive is not. The registry answers `Unknown` for every hero at once, so in that session no lore hero is protected |
| War Chronicle extra escape and rally (`PlayerClanCheck`, #1141) | Player: no extra roll, no rally effects | Both are help for AI lords and realms, so in doubt a player gets none. An unreadable registry stops the extra escape and the rally for every realm |
| War Chronicle volunteer rate (`TaomVolunteerModel`, `CastleNotableMaintainer`, through `PlayerClanCheck`, #1141) | Player: no multiplier | A player's fiefs are never changed by an effect (decision D4), so doubt means no change. An unreadable registry stops the multiplier on every fief |
| Realms AI claims (`RealmsCampaign.IsAPlayersClan`, #1141) | Player: no AI claim | A claim spends the clan's influence and gold, so doubt means no write. An unreadable registry stops every AI claim |
| Pregnancy (`TaomPregnancyModel.IsPlayerMarriage`, #1141) | Not a player: AI rules | `Player` lifts the clan brake; doubt must not lift it for every AI clan |
| Marriage alignment (`TaomMarriageModel.InvolvesPlayerClan`, #1371) | Not a player: AI toggle | A guest's marriage is checked on the server, where `Clan.PlayerClan` is the server's clan (player-to-player marriage, NPC courtship, marriage barter). Doubt answers AI for every clan on every peer, so client and server still agree, and no AI marriage moves to the player toggle |
| Prisoner recruitment morale (`TaomPrisonerRecruitmentCalculationModel.IsPlayerLeader`, #1371) | Not a player: AI toggle | A guest's recruit is applied on the server, where `Hero.MainHero` is the server's hero. Doubt keeps the answer the server gave before the fix |

The recruit charge does not use this query: it follows the Patch113 scope instead (below).

**Known limit.** `OfParty` answers for the party only. A companion-led party is not registered, so it
reads `NotPlayer` and the troop weight shed still applies to it; desertion goes by owner clan, which
is registered through its leader.

**Cost.** One compiled delegate call per non-local entity in a live session, with no argument array.
The reflection invoke it replaced cost about 0.3 microseconds and 217 bytes; it remains only as the
fallback for a registry method of another shape.

**Recruit attribution (Patch113).** Coop's server applies a guest's recruitment inside
`TroopRosterInterface.HandleOnRecruitmentDone(string mobilePartyId, TroopInfo[])`, run on the game
thread through `GameThread.Run` (`ServerTroopRosterHandler.cs:41-45`), and the target raises
`CampaignEvents.OnUnitRecruitedEvent`, which carries no party, synchronously inside that call.
`CoopRecruitAttributionPatch` sets a `[ThreadStatic]` `RecruitAttributionScope.Current` to the party's
`StringId` around it (Coop's key is `MobileParty_<StringId>`; `ToPartyStringId` strips the prefix).
`SpecialResourceEventAdapter.SnapshotRecruit` reads the scope, and `RecruitChargePolicy.ChoosePayer`
(through `SpecialResourceEarningService.ChargeRecruit`) decides: a client pays nothing; a scoped recruit
charges the scoped party's leader or nobody, never the authority's own hero; a dedicated server or a live
session without a scope charges nobody (no human plays on the authority process, so an unscoped recruit
there is nobody's); otherwise `Hero.MainHero`. A scoped
miss logs one warning, and `Prepare` logs one warning when Coop is active but the target method is
gone. **Known limits, tracked in #967:** the guest's client-side affordability gate (Patch51) reads a
stale balance and the server's charge floors at zero until balances are server-owned, so the charge
has no real effect for a guest yet; and Coop's prisoner and mercenary recruit paths never raise
`OnUnitRecruited`, so their `recruit_cost` is never charged under co-op, the hosting player included.

### Gated (host-only)

`CoopGateDocCoverageTests` fails when a feature module declares a campaign behavior that has no row in this table or in "Deliberately NOT gated" below, so a new behavior gets its co-op row in the same change. Every behavior a feature module declared when the test landed is now classified (#1086 emptied its baseline); behaviors added by hand in `Main/SubModule.cs` are not checked by the test but still need a row.

**Gate every handler that reaches the mutation, not just the tick.** The first pass gated only the
tick handlers and a deep-review data-flow pass found two HIGH bypasses within hours: sibling handlers
on the *same* behaviour calling the *same* service method with no gate. When adding a gate, grep the
behaviour's whole `RegisterEvents` and follow each handler to the service.

| Behaviour | Gated handlers | Why |
|---|---|---|
| `CultureConversionBehavior` | **`OnSettlementOwnerChanged`**, `OnHourlyTick`, `OnGameLoaded` | Replaces notables via `HeroCreator.CreateNotable`. Client's store holds the same pending records, because it loaded the host's save. `OnSettlementOwnerChanged` was left ungated on the reasoning that queuing a pending timer is harmless; but the store is `SyncData`-backed and the hourly processor that would mature or clear those records is itself gated, so a client accumulated conversions nothing ever services (Codex, 2026-08-01). |
| `RaceAgeBehavior` | `OnDailyTick` | Re-kills locally what the host already replicated. |
| `HiddenHostsMemoryBehavior` | the Scouting XP grant in `OnTick` and `OnBeforeSave` (the same gate: `IsAuthority` and `MayWriteSaveBackedState`) | `Hero.AddSkillXp` writes the scout's saved skill XP; a client's would be per-peer state in the host's save. The pending XP is taken every tick and dropped on a client, so it cannot be banked. The memory rows themselves are not gated (below). |
| `WarOfTheRingBehavior` | `OnDailyTick`, **`OnSessionLaunched`** | Both call the identical `CheckPhaseTransition` → `DeclareWar`, and both call `ReconcileDeclaredWars` → `DeclareWar`: `OnSessionLaunched` before its phase check (#772), `OnDailyTick` after it and only when `ShouldDeferToHost` is false (#1163). On a save already at Full War, the reconcile declares each Phase 2 or Hostile-pair war whose stored stance is not War and that the model still holds at war (`ShouldBlockPeace`), so a peace made legitimately stays. After the phase check the daily tick (not the session launch, which runs before the map event and siege managers are restored) also calls `EndWarsForbiddenByPhase` (peace for any AI war the Peace or Isengard War phase vetoes), which returns early under `ShouldDeferToHost` because `IsAuthority` alone is true on both peers under BannerlordTogether. Both calls sit behind the one `IsAuthority` return at the top of the handler. `OnSessionLaunchedEvent` fires on every peer, and a co-op join *is* a save-load, so an ungated client issued its own war set on connect. Under BannerlordCoop the host's Phase 2 wars reach clients through Coop's stance sync, and the load-time reconcile through the join snapshot. Under BannerlordTogether `IsAuthority` fails open, so every peer runs the launch reconcile (the daily one yields there, because `ShouldDeferToHost` is true on every peer); it can only declare for a save already at Full War that still has undeclared Phase 2 or Hostile pairs (UNVERIFIED whether that mod's client-side suppression contains it). |
| `WarOfTheRingMomentumBehavior` | `OnDailyTick`, **`OnKingdomDestroyed`, `OnMapEventEnded`, `OnSiegeCompleted`, `OnRaidCompleted`, `OnArmyGathered`, `OnSessionLaunched`** | `MomentumWarState` rides TAOM `SyncData` that nothing replicates. `OnKingdomDestroyed` reached the same `CheckAndApplyVictory` → `EndWar`/`MakePeace` as the tick. Daily gate sits **after** `RefreshMapMeter`: local UI a client still needs drawn. **Participation (#966):** `WarEventSnapshotAdapter` sets `PlayerInvolved` also when any party on either side is a player's (`OfParty == Player`), or the event involves a kingdom holding a player's clan; `Unknown` counts as not involved, and single-player is unchanged. With `TAOM.CoopCompat` installed, the server sends the war state to the clients ([coop-compat.md](coop-compat.md)); without it the state is per peer. |
| `MessengerCampaignBehavior` | `OnHourlyTick` | Arrival writes `MobileParty.MainParty.Position` — on a client, *its own* party. |
| `SiegeDefenseBehavior` | `OnHourlyTick` | `Clan.Influence` + global relation off `Hero.MainHero`, which differs per peer. **Known limitation below.** |
| `CastleRecruitmentBehavior` | `OnGameLoaded`, `OnNewGameCreated` | The one castle path a client reaches; creates heroes. |
| `CastleRecruitmentBehavior` (hourly recruit) | `OnHourlyTickParty`, through `CastleAiRecruitDispatcher.TryRecruit` | **Stands down on every peer while a session is live, and always while a co-op mod TAOM cannot probe is enabled** (`IsSessionActive \|\| ShouldDeferToHost`), read live after the castle guards (#920). Not a gold guard: BannerlordCoop already refuses player-controlled parties inside `CheckRecruiting` (its own prefix, which also runs for the dispatcher's delegate call). The stand-down matches BannerlordCoop's shutdown of vanilla's hourly recruit for every party while a session is live (BannerlordCoop keeps that patch after the session ends; TAOM's recruit resumes); `ShouldDeferToHost` also covers BannerlordTogether and any co-op mod TAOM cannot probe, solo play included. Recruiting on entry stays in vanilla. |
| `WarChronicleBehavior` | `OnDailyTick` (`IsAuthority` and `MayWriteSaveBackedState`), `OnKingdomDestroyed` and `OnGameLoaded` (`IsAuthority`) | Escape rolls (`EndCaptivityAction.ApplyByEscape`), effect registry and baseline writes ride TAOM `SyncData` that nothing replicates, and the ledger line is the host's record. Under BannerlordTogether `IsAuthority` fails open, so every peer runs the daily tick with its own escape rolls and rally writes (UNVERIFIED whether that mod's client-side suppression contains it). See [war-chronicle.md](war-chronicle.md). `OnGameLoaded` writes the ledger's `t=load` marker, which `tools/analyze_war_ledger.py` rewinds to (#792), so it is the host's line too. |
| `WarChronicleSiegeBehavior` | `OnSiegeStarted`, `OnMapEventStarted`, `OnMapEventEnded`, `OnSiegeEnded`, `OnArmyDispersed`, all through `Run` (`IsAuthority`) | Writes the siege and army lines of the war ledger (#1688), the host's record like the ledger's other lines. It changes no campaign state and saves nothing. See [war-chronicle.md](war-chronicle.md) "Siege lines". |
| `CreatureSaddleSaveRepairBehavior` | `OnSessionLaunched` (`IsAuthority` and `MayWriteSaveBackedState`) | Moves a harness that no longer fits its creature mount (Patch154) from a player clan hero's equipment into `MobileParty.MainParty.ItemRoster`: saved equipment and inventory, and on a client `MainParty` is its own party. The authority's `Clan.PlayerClan` is not a guest's clan, so a guest's heroes are not repaired; the inventory still refuses a harness of the wrong family. |
| `AtSeaRepairBehavior` | `OnSessionLaunched` (`IsAuthority` and `MayWriteSaveBackedState`) | Moves each party leader a save left flagged at sea to a settlement gate on land: saved position, flag and AI state. It runs at load, before any client joins, and Coop's `ApplyJoinState` copies `IsCurrentlyAtSea` and `Position` from the host, so clients receive the repaired state. |
| `WarPledgeBehavior` | `OnDailyTick` (`IsAuthority` and not `ShouldDeferToHost`) | The daily step can pledge a Neutral realm, which makes peace with every live realm of its new side and declares war on every live realm the alignment table puts on the other side, a realm the player rules included, and the pledge rides TAOM `SyncData` that nothing replicates. A client that joined before a pledge keeps the realm Neutral in its own side lookups, while the host's wars reach it through the co-op mod. The console's `taom.add_war_pledge` has the same gate plus `MayWriteSaveBackedState`. See [war-pledge.md](war-pledge.md). Not exercised in a co-op session. |
| `WarChronicleEventsBehavior` | `OnSessionLaunched`, `OnDailyTick`, `OnSettlementOwnerChanged`, `OnSiegeEventStarted` (`IsAuthority` and `MayWriteSaveBackedState`) | The chronicle's event chain (#765). Opening and resolving events writes timed war effects, the army focus, `Chronicle` momentum awards and the saved event rows, none of which a co-op mod replicates. `OnTick` stays ungated: it only drains the announcement queue, which re-checks `IsAuthority` before it shows a popup. `taom.chronicle_open` refuses on a non-authority peer. Under BannerlordTogether `IsAuthority` fails open, so every peer runs the chain (UNVERIFIED whether that mod's client-side suppression contains it). See [war-chronicle.md](war-chronicle.md). |
| `StuckBattleCampaignBehavior` | `OnHourlyTick`, through `StuckBattleService.Resolve` | **Stands down on every peer while a session is live** (`IsSessionActive \|\| ShouldDeferToHost`), the host included: Coop's `MapEvent.Update` prefix stops vanilla finishing a battle that holds a remote player's party, and the sweep's player-battle test sees only the local player, so an award there would commit and never finish (#748). |
| `OrphanedBattleCampaignBehavior` | `OnHourlyTick`, through `OrphanedBattleService.RepairAll` | **Stands down on every peer while a session is live** (`IsSessionActive \|\| ShouldDeferToHost`), the host included, for the same reason as `StuckBattleCampaignBehavior`: it ends map event sides, which detaches and can destroy parties, and Coop's map event sync was not reviewed for an event the manager no longer lists. |
| `BondsOfBattleBehavior` | `OnPlayerBattleEnd` (`ShouldDeferToHost`) | Changes the player's relation with lords and notables, which a client's own `Hero.MainHero` makes differ per peer. Four entry points: this handler; `TroopHandoverService.OnHandover`, called by Patch106's postfix on `PartyScreenLogic.DoneLogic`, which returns false under `ShouldDeferToHost` (the installed co-op module replaces `DoneLogic` with its own bool prefix, so a co-op session may capture an influence of 0 anyway); `TroopHandoverService.OnHandover` again, called by [Lord Courtesies](lord-courtesies.md)' gift settle (its screen is not donating, and the same `ShouldDeferToHost` gate applies); and `TaomBarterModel`, which needs no gate because the installed co-op module routes a client's barter to the server and never calls the model. A dedicated server grants nothing: `RelationGrantService.Grant` refuses it. |
| `PersonalRelationSeedBehavior` | `OnSessionLaunched`, `OnDailyTick`, through `PersonalRelationSeedService.TrySeed` (`ShouldDeferToHost`, `IsDedicatedServer`) and `IsSinglePlayer` (`IsSessionActive`, `ShouldDeferToHost`, `IsDedicatedServer`) | Writes raw relations between the player and each lord and sets one saved flag, and arms `IPersonalRelationService` only in a single player campaign. A client, a host or a dedicated server keeps the loaded flag, seeds nothing and leaves the service disarmed, so the pair rule, the disband cost, the succession rule and Patch107 stay vanilla there. |
| `GiftBehavior` | `GiftConversationFlow.CanOffer`, `CanChoose`, `Ask` and `Pick` (`ShouldDeferToHost`), the methods its dialog lines call | Moves the player's gold, inventory and relation, and saves the cooldown ledger in TAOM `SyncData`. A co-op client (and any peer running a co-op mod TAOM cannot probe) sees no gift line, and `CanChoose`, `Ask` and `Pick` re-check the gate so a line rendered before a session went live does nothing. A co-op host can give. The dedicated-server rule lives in `RelationGrantService.Grant`, which lands nothing there ([Tokens of Esteem](tokens-of-esteem.md)). |
| `GoodDeedsBehavior` | the `HeroPrisonerReleased` and `TournamentFinished` listeners and `TaomPrisonerDonationModel`, through `GoodDeedsService.OnPrisonerReleased`, `OnTournamentFinished` and `DonationRelation` (one private gate, `IsDedicatedServer \|\| ShouldDeferToHost`) | Changes the player's relation with lords and notables, which a client's own `Hero.MainHero` makes differ per peer. Three entry points behind one gate: a release and a tournament win grant nothing on a deferring peer or a dedicated server, and the model returns vanilla's own value there, so a co-op client sees vanilla's donation relation. A co-op host earns as usual ([Good Deeds](good-deeds.md)). |
| `LongMemoryBehavior` | the `RaidCompletedEvent`, `ForceSuppliesCompletedEvent`, `ForceVolunteersCompletedEvent` and `GameMenuOptionSelectedEvent` listeners, through `LongMemoryService.OnRaidCompleted`, `OnCoercionCompleted` and `OnMenuOptionSelected` (one private gate, `IsDedicatedServer \|\| ShouldDeferToHost`) | Takes the player's relation with a village owner's clan leader and the village's notables, which a client's own `Hero.MainHero` makes differ per peer. A raid, a forced taking the villagers resisted and one they did not (only the two no-resist "Continue" options) cost nothing on a deferring peer or a dedicated server; a co-op host loses relation as usual ([Long Memory](long-memory.md)). |
| `SwornAnewBehavior` | the `OnClanChangedKingdomEvent` listener (which queues the party-screen commit on the conversation's end), `TaomDefectionModel` and the Patch116 postfix on the prisoner line, through `SwornAnewService.CanPrisonerDefect`, `CommitsPartyScreenAfter` (one private gate, `IsDedicatedServer \|\| ShouldDeferToHost`) and `HidesPrisonerLine` (no gate) | A captured lord joining the player's kingdom moves a clan between kingdoms, a world write the other peers must see. On a deferring peer or a dedicated server the service answers no verdict: the model falls through to vanilla (a prisoner never defects, so the diplomacy option stays hidden) and the party-screen commit never arms. The postfix still takes the prisoner line away from a prisoner the service refuses, because that only hides a line on that machine. A co-op host offers the option as in single player. BannerlordCoop does not disable `LordDefectionCampaignBehavior`: its `LordBarterPatch` routes the defection barter to the server and `LordDefectionConversationPatch` blocks the barter-less branch on clients (read in the local BannerlordCoop clone, 2026-10-23; not yet exercised in a session). The behavior holds no state and saves nothing ([Sworn Anew](sworn-anew.md)). |
| `BondOfHireBehavior` | the `OnMercenaryServiceStartedEvent` listener, through `BondOfHireService.OnServiceStarted` (one private gate, `ShouldDeferToHost`) | Writes the engine's saved `Clan.ShouldStayInKingdomUntil` of the clan that signed on. The dedicated server binds (it is the authority for AI clans); a co-op client defers to the host and writes nothing. Under the installed co-op module only the debt departure reads the date, on the server, because that module disables `DiplomaticBartersBehavior` on every peer (the hire away and the daily leave consideration never run). This game's own player clan is never bound; a remote co-op player's clan looks like an AI clan to the server, which is harmless because nothing reads the date for it in a session. The Clans panel line (`MercenaryTermMixin`) is read-only and ungated: each peer shows the engine's date it holds ([Bond of Hire](bond-of-hire.md)). |
| `OathsOfServiceCampaignBehavior` | `OnDailyTick` raises a flag, `OnHourlyTick` runs `HomeAnchorService` (`IsAuthority`) | The anchor moves heroes and the ledger rides TAOM `SyncData`. Under BannerlordTogether `IsAuthority` fails open, so every peer may run the anchor (UNVERIFIED whether that mod's client-side suppression contains it). See [oaths-of-service.md](oaths-of-service.md). |
| `OathsOfServiceDialogBehavior` | the hire accept, the topic lines and their consequences, through `HireTermsService`, `OathTopicService` and `OathLedger` (`MayWriteSaveBackedState`) | Pays gold and items, hires, changes relation and writes the saved ledger. A co-op client sees the accept and topic lines greyed, and `IOathFlagStore.Set` returns false. The backstory intro (`OathIntroDialog`, #1061) is skipped on a co-op client and records nothing. |
| `EyeOfSauronBehavior` | `OnDailyTick` (the start and the running hunt's daily check), `OnHourlyTickParty`, `OnSessionLaunched` and the console's `TryStartHunt`, through `EyeOfSauronService.IsSinglePlayer` | **Single-player only** ([Eye of Sauron](eye-of-sauron.md)): stands down on every peer while a session is live, while a co-op mod TAOM cannot probe is loaded, or on a dedicated server (`IsSessionActive \|\| ShouldDeferToHost \|\| IsDedicatedServer`). No hunt starts; a running hunt ends (`SessionLive`) at the daily or hourly end gate, a restored one at session launch, and the end releases its pin. Not gated as handlers: `OnMapEventEnded` ends a hunt its battle decided on any peer, but the deed scoring inside it returns before touching the save-backed score unless single-player; `OnMobilePartyDestroyed` only ends the hunt; `OnTick` publishes the hunt's snapshot, which the two model seams only read, and while a hunt runs it can also stand the hunter off and refresh his speed cache. All three do nothing without a hunt, and a session that goes live mid-hunt ends it at the hunter's next hourly tick. Trade-off (the maintainer's call): a solo player with Bannerlord Together enabled, or `coop-force-active.flag` present, gets no hunt, while a BannerlordCoop-enabled solo player keeps it. |
| `WatchfulHoldsBehavior` | `OnHourlyTickParty` (after the lord filter), `OnDailyTick` | **Stands down** on every peer while a session is live or a co-op mod TAOM cannot probe is loaded (`IsSessionActive \|\| ShouldDeferToHost`): Watchful Holds runs in singleplayer only ([Watchful Holds](watchful-holds.md)). It slows and wounds parties other peers control, and `IsAuthority` fails open under BannerlordTogether. Its province gate reads Realm Borders, so `EnableRealmBorders` stays presentation in `CoopSettingsRelevance`. |
| `FromTheAshesBehavior` | `OnHourlyTick` and `OnMapEventStarted` (through `FromTheAshesReconcile`), the start options and the wait menu's callbacks, through `FromTheAshesService` | **Single-player only** ([From the Ashes](from-the-ashes.md)): the start gate is `CoopSessionPolicy.IsSinglePlayerAuthority` (`IsSessionActive \|\| ShouldDeferToHost \|\| IsDedicatedServer`, or no `IsAuthority`), so a peer sees no option where single-player sees none and no job starts there. `Validate` applies the same predicate to a running job, so a job carried into a co-op session cancels with no penalty at its next look. Every world write (construction points, the village's restoration, materials, relations, Athletics XP, a project's refund) also checks `IsAuthority`; Stop writes nothing without it. Trade-off (the maintainer's call): a solo player with a co-op mod enabled, or `coop-force-active.flag` present, sees the options greyed out with "Not available in a shared campaign." (`FromTheAshesTexts` does not hide `NotSinglePlayer`). |
| `ReserveStepMixin` | `ExecuteAddReserveStep` and `ExecuteWithdrawReserveStep` (the +10K and -10K buttons on the town management window), through `ReevesLedgerService.MayWriteWorld` | **Single-player only** ([Reeve's Ledger](reeves-ledger.md)): the buttons show and work only while `CoopSessionPolicy.IsSinglePlayerAuthority` (no live session, no deferral to a host, no dedicated server, and `IsAuthority`); otherwise the mixin hides them and a click does nothing. The gate is read live at each refresh and again at each click. Both buttons write the world (the player's gold and the town's reserve), always through the engine's `BuildingHelper.BoostBuildingProcessWithGold`, which moves the gold with the reserve. The title, the Profit and Patrol rows and the stash and prison tooltips only read the fief, so `TownManagementLedgerMixin` needs no gate. The trade-off: a solo player with a co-op mod TAOM cannot probe gets no buttons (the same as From the Ashes). |
| `CheatMenuCampaignBehavior` | The cheat menu's game menus and the `taom.cheat_*` console commands, all through `CheatMenuService` | **Single-player only** ([Cheat Menu](cheat-menu.md)): the map button is added only while `CoopSessionPolicy.IsSinglePlayerAuthority`, every menu button but Close hides without it, and every cheat refuses without it, read live at each call. TAOM has no message that carries a cheat to the host, so a cheat on one peer would desync the campaign. The saved "Unlimited party" switch is checked only by its setter, so `OnSessionLaunched` turns it off when a single-player save with it on is loaded where `IsSinglePlayerAuthority` fails (`CheatMenuService.ReconcileAtSessionLaunch`). |
| `FarWatchBehavior` | `OnHourlyTick`, `OnPartyEncounter` and `OnMapEventStarted` (through `FarWatchReconcile`), the camp option, the pick and the wait menu's callbacks, through `FarWatchService`, and the sight contributor through `FarWatchService.SightFactor` | **Single-player only** ([Far Watch](far-watch.md)): the start gate is `CoopSessionPolicy.IsSinglePlayerAuthority` (`IsSessionActive \|\| ShouldDeferToHost \|\| IsDedicatedServer`, or no `IsAuthority`), so a peer sees the option greyed ("not available in a shared campaign") where single-player can ride. `Reconcile` applies the same predicate to a running ride, so a ride carried into a co-op session ends at its next hourly look with a message, no report and no XP, unless its wait menu finishes first: that completion does not check the session, so it reports and raises the sight, and pays the XP only where the next sentence's gate allows. The Scouting XP is the one world write and also needs `IsAuthority` and `MayWriteSaveBackedState(IsCoopClient)`; the ride is cleared from the store before it. A saved kept sight loaded into a session affects only that peer's own map sight (`MobileParty.SeeingRange` of the main party), as the lookout does, and Hidden Hosts' report writes (the raised digits, the scouted settlement) are local presentation like the rest of its memory. |
| `CampActivitiesBehavior` | The camp option, the pick and the wait menu's callbacks (registered after the session launches), through `CampActivityService`; the character-creation event and the map tick, through `CampStartInCamp`; no load handler | **Single-player only** ([Field Camp](field-camp.md) "Camp work"): the start gate is `CoopSessionPolicy.IsSinglePlayerAuthority` (`IsSessionActive \|\| ShouldDeferToHost \|\| IsDedicatedServer`, or no `IsAuthority`), so a peer sees the option greyed ("not available in a shared campaign") where single-player can set the men to work. A work already running when a shared session begins ends at the wait's next tick, before any injury roll: it is cleared, nothing is paid, the wait lands on the map and one message says why; a completion that arrives first drops it silently. The writes (meat, hardwood or fish into the party's stores, tools used up, morale, wounds on regulars) happen only at that payout and at the one midpoint injury roll. The work itself is four fields of the camp record, saved with the existing `_taomFieldCamps` key. Rest healing and start in camp use the same predicate (`CoopSessionPolicy.IsSinglePlayerAuthority`): `CampRestHealing`, asked by `TaomPartyHealingModel` for the main party only, adds nothing in a shared campaign, and `CampStartInCamp` (armed by `OnCharacterCreationIsOverEvent`, pitched on the first map tick) gives up silently there. Its six settings (`CampActivityHours`, `CampActivityYieldPerTenMen`, `CampActivityYieldCap`, `CampRestHealRegularsPerDay`, `CampRestHealHeroesPerDay`, `CampStartInCamp`) are player-local in `CoopSettingsRelevance`. |
| `ProvenderBehavior` | `OnSettlementEntered`, `OnSettlementLeft` and `OnDailyTick`, through `ProvenderService.TopUpFood` and `DailySlaughter`; the dialog lines, through `ProvenderConversationFlow.CanTalk`, `Quote`, `Buy`, `QuoteSale` and `Sell` (the sale through `ProvenderSaleService`, which asks the same `CanTalk`; one private gate, `ShouldDeferToHost \|\| IsDedicatedServer`) | Spends the player's gold, moves market and party items, sells loot into a town's stock and purse, slaughters livestock and changes party morale, and saves the two standing orders in TAOM `SyncData`. A co-op client (and any peer running a co-op mod TAOM cannot probe) sees no Provender-master line, runs no order and buys nothing; `Quote` and `Buy` re-check the gate, so a line rendered before a session went live does nothing. A co-op host runs its own orders. A dedicated server runs nothing: the same gate refuses it, because its main hero is an idle world-gen hero and a single-player save can arrive there with the orders on ([Provender-master](provender.md)). |
| `NamegivingBehavior`, `FiefNamingMixin` | The behavior's `OnSettlementOwnerChangedEvent`, `OnClanChangedKingdomEvent` and `OnSessionLaunchedEvent` handlers, through `NamegivingService.ReconcileLore` and `ReconcileAllLore`; the mixin's `ExecuteRenameFief`, the prompts' final apply and the button's refresh, through `NamegivingService.MayWriteWorld` | **Single-player only** ([Namegiving](namegiving.md)): the button shows and works, and the lore names change, only while `CoopSessionPolicy.IsSinglePlayerAuthority` (no live session, no deferral to a host, no dedicated server, and `IsAuthority`). Both halves write the world (a settlement's saved custom name, and the player's influence for a rename). `NamegivingService.Check` is read live at each refresh and again inside `Apply`, so the gate holds at the moment of the write; the reconcile passes check it per call, before the switch, so a co-op peer restores nothing either. The switch is counted in the settings fingerprint (`CoopSettingsRelevance` does not exclude it), because the lore half reacts to captures on its own. The trade-off: a solo player with a co-op mod TAOM cannot probe gets no button and no lore names. |
| `SpecialResourcesBehavior` | `OnMapEventEnded`, `OnRaidCompleted`, `OnPrisonerTaken`, `OnHideoutCompleted`, `OnTournamentFinished`, `OnDailyTickHero`, `OnUnitRecruited`, through `SpecialResourceEarningService` and `SpecialResourceEarnPolicy.MayEarn` (`IsSessionActive`, `IsAuthority`, `IsDedicatedServer`, `IPlayerControlQuery.OfHero`) | **A who-is-a-player gate, per player (#967 C1).** With no session, today's rule: the local `MainHero` earns unless this is a dedicated server (one log line). During a session only the authority writes, and it credits each registered remote player: the leaders of the winning or attacking parties for battle, siege, raid and hideout, the winner for a tournament, every living player hero for the daily tick. The registry alone decides who is a player: the authority's own hero earns, pays and counts as nobody's (a guest swapped in as `MainHero` inside a barter or crime scope still earns, with no toast), a client writes nothing, and an `Unknown` registry answer earns nothing. **Prisoner income pays nobody during a session** (the event has no actor; one log line) until C2. Remote upkeep desertion is off during a session until C4 and C6. The balance a client sees is still its own until C4 mirrors the server's. Detail: [special-resources.md](special-resources.md#per-player-earning-under-co-op-967-c1). |
| `AlignmentDesertionBehavior` | `OnDailyTickParty` and `OnDailyTickSettlement`, through `TryResolveOwner` and `DesertionOwnerPolicy.ShouldSkip` (`AlignmentDesertionBehavior.cs:65,86,96-101`) | **A who-is-a-player gate, not an authority gate.** During a session a remote player's clan (Player, but not `Clan.PlayerClan`) and any Unknown owner lose no troops; with no session this peer's own clan follows "Apply To Player", and in a session the authority's own clan, which the registry does not list, follows "Apply To AI Lords" like an AI clan. Before #966 a remote player's party read as an AI clan and shed troops. Skipped, not relayed: a remote player gets no desertion popup (that relay is #967). Single-player is unchanged. See [alignment-desertion.md](alignment-desertion.md). |
| `LordRetinueBehavior` | `OnDailyTickParty` and `OnPartyDisbandStartedEvent`, through `IsAiLordParty` and `LordRetinueWorld` ([Lord Retinue](lord-retinue.md)) | **An authority gate and a who-is-a-player gate.** It acts only where `IsAuthority && !ShouldDeferToHost`, so a co-op client and a peer running a co-op mod TAOM cannot probe do nothing. A party is touched only when `OfParty` and `OfClan` both say `NotPlayer`, and a hero is taken only when `OfHero` says `NotPlayer`, so a remote player's party, clan and kin are left alone and an unreadable registry fails closed. The gate is the pure `RetinueGate.MayChange`, pinned by `RetinueGateTests`. It writes the world (roster, roles, a hero's settlement) through vanilla actions. In the BannerlordCoop source (bannerlord-1.5.x) `AddHeroToPartyAction` runs on the server only and `MobileParty.Scout` is auto-synced; no co-op run has checked the whole path. The disband release has no enable switch, because heroes taken earlier stay aboard when the feature is turned off. |
| `PartyUpgraderUpgradeReadyTroopsHook` (troop weight shed) | `OnUpgradeReadyTroops`, after the `LeaderHero` exit (`PartyUpgraderUpgradeReadyTroopsHook.cs:52`) | **A who-is-a-player gate.** No shed for any mobile party whose `OfParty` is not `NotPlayer` (Player or Unknown). The `TaomSettings` toggle is still per peer; a server-authoritative setting is open. See [troop-weight-system.md](troop-weight-system.md). |
| `EnlistmentDialogBehavior` | The enlist offer, through `ShowsOfferFor(verdict, deferToHost)` (`EnlistmentDialogBehavior.cs:113,120-121`) | **Hidden for a guest** (`ShouldDeferToHost`); a player host and a solo player keep it. On a dedicated server the host is the placeholder hero, so enlistment cannot be offered per player yet. Cost: under a co-op mod TAOM cannot probe (or a failed Coop role bind) `ShouldDeferToHost` is true on every peer, solo play included, so the offer hides there too. See [enlistment.md](enlistment.md). |
| Field camp overlay (`FieldCampOverlayVM`) | The camp button and `ExecuteOpenCampMenu`, through `ICampMenuActivationQuery.DefersToCoopHost` (`FieldCampOverlayVM.cs:176,224`; `MapScreenCampMenuActivationQuery.cs:38`) | **Hidden for a guest** (`ShouldDeferToHost`): the camp service writes local, save-backed state. The BannerlordCoop human host is a loopback client and defers too, so only a solo player keeps the camp; the same unprobeable-mod cost as the enlist offer applies. See [field-camp.md](field-camp.md). |
| `HardQuestionsCampaignBehavior` | `OnHeroPrisonerReleased` and `OnHeroKilled`, through `HeroDied` and `ReleaseHero` (`!ShouldDeferToHost`) | **Stands down** on every peer while TAOM must defer to a co-op host, including under a co-op mod whose role TAOM cannot read. A released or dead lord's strip record is only cleared (`StripService.OnReleased`, `OnDied`) when the gate passes, because the record rides TAOM `SyncData` that nothing replicates. See [hard-questions.md](hard-questions.md). |
| `HardQuestionsDialogBehavior` | `CanAsk`, `CanStrip`, `PriceLine`, `PriceIsPayable`, `PayBribe`, `Force`, `Strip` and `RepliesAs`, through `InterrogationService.Eligible` (`!ShouldDeferToHost`) | **Gated in the service, not in the behavior.** The behavior's handlers hold no co-op check of their own; every condition and consequence calls `InterrogationService`, whose `Eligible` returns nothing while TAOM must defer, so the options are hidden and a bribe, force or strip cannot start. `OnConversationEnded` stays ungated: it only runs the deed a gated option queued, and the queue is empty otherwise. See [hard-questions.md](hard-questions.md). |
| `FireAndTributeBehavior` | `OnSessionLaunched`, `OnDailyTick`, `OnHourlyTick`, `OnVillageStateChanged` and `OnMobilePartyDestroyed`, through `FireAndTributeService.IsSinglePlayer` | **Single-player only** ([Fire and Tribute](fire-and-tribute.md)): stands down on every peer while a session is live, while a co-op mod TAOM cannot probe is loaded, or on a dedicated server (`IsSessionActive \|\| ShouldDeferToHost \|\| IsDedicatedServer`). No host spawns. A host restored into such a session, or alive when the gate closes, has its AI pin released, its record dropped and its side's cooldown started at the session launch, the next daily tick or the next hourly tick, whichever comes first; it is never despawned there, because removing a party is a world write the other peers would not see. `OnVillageStateChanged` and `OnMobilePartyDestroyed` are not gated as handlers: they look up at most three host records, which a closed gate has already emptied, then count a loot or report a break. The save record is TAOM `SyncData` that nothing replicates, and a peer that stands down never writes a host into it. The tribute envoy (slice 2) stands down behind the same `IsSinglePlayer` gate: nothing is scheduled at a host's creation, no popup opens from the hourly step, the popup's click handler does nothing once a session is live, and the hosts' records (envoys included) are emptied with the rest. The five MCM switches are counted in the settings fingerprint (`CoopSettingsRelevance` does not exclude them). Trade-off: a solo player with a co-op mod TAOM cannot probe, or `coop-force-active.flag` present, gets no hosts and no envoys. |
| `HordePlunderBehavior` | the `RaidCompletedEvent` listener (`IsAuthority`) | Adds grain to the raiding leader party's `ItemRoster`, saved engine state, so only the authority writes it; a client's grant would be per-peer state ([Horde Plunder](horde-plunder.md), #1645). Under BannerlordTogether `IsAuthority` fails open, so every peer that raises the event grants (UNVERIFIED whether that mod raises it on a client). Not exercised in a co-op session. |
| `HoldTheWallsBehavior` | `OnSettlementOwnerChanged`, `OnArmyDispersed`, `OnHourlyTick` and `OnDailyTick`, through `HoldTheWallsService.IsSinglePlayer` | **Single-player only** ([Hold the Walls](hold-the-walls.md)): stands down on every peer while a session is live, while a co-op mod TAOM cannot probe is loaded, or on a dedicated server (`IsSessionActive \| ShouldDeferToHost \| IsDedicatedServer`). It lengthens the engine's 10 hour AI pause of a capturing army leader, which changes what AI armies do on every peer, so no peer runs it in a session. `OnDailyTick` is not gated as a handler: it only writes the debug line, and every other handler goes through the service's single-player check. A capture is not recorded and an inactivity disband is not counted while the gate is closed. A hold running when the gate closes is released at the next hourly pass (the pause is cut back to what is left of the engine's own 10 hours, or the AI resumes); the unjudged captures are dropped. Nothing is saved, so a loaded save starts with no record and a running pause ends by the engine's own timer. The MCM switch is simulation-relevant and sits in the settings fingerprint. |
| `WatchSilverDialogBehavior` | The dialogue conditions, clickable conditions and consequences, through `WatchSilverService` | **Single-player only** ([Watch-Silver and Tidings of the Lists](settlement-services.md)): the lines and the option show and work only while `CoopSessionPolicy.IsSinglePlayerAuthority` (no live session, no deferral to a host, no dedicated server, and `IsAuthority`). Both write the world (a fief's saved loyalty, the player's gold). Each check is read live when a line or the menu is built and again inside `Apply` and `Ask`, so the gate holds at the moment of the write. The two MCM switches are `PlayerLocal` in `CoopSettingsRelevance` and excluded from the fingerprint: each only gates a player's click, and every write is behind the predicate, so peers with different values never compute differently. |
| `TidingsMenuBehavior` | The arena option's condition and consequence, through `TidingsService` | **Single-player only**, the same predicate and switch rule as the row above (`TidingsService.Check`, re-read inside `Ask`). |
| `NotableServicesDialogBehavior` | The three dialogue lines' conditions, clickable conditions and consequences, through `NotableServicesService` | **Single-player only** ([Notable Services](notable-services.md)): the lines show and work only while `!IsSessionActive && !ShouldDeferToHost && !IsDedicatedServer && IsAuthority`, the Settlement Services predicate, and never during a messenger conversation. They write the world (the player's gold, a settlement's militia, hearth or prosperity, relation with the notable, the player's Roguery experience, met flags, tracker marks and the party rosters of the gift screen). The predicate is read live in `Speaker` on every condition and again by the Introduce and Reveal consequences and by the queued gift's opening, so the gate holds at the moment of those writes. The gift's Done does not re-read it, on purpose: the men were already moved on the screen, and stranding them would be worse than paying. The MCM switch is `PlayerLocal` in `CoopSettingsRelevance` and excluded from the fingerprint: it only gates a player's click, and every write is behind the predicate, so peers with different values never compute differently. |
| `InnRoundsDialogBehavior` | The tavern keeper's three dialogue lines' conditions, clickable conditions and consequences, through `InnRoundsService` | **Single-player only** ([Inn Rounds](inn-rounds.md)): the lines show and work only while `!IsSessionActive && !ShouldDeferToHost && !IsDedicatedServer && IsAuthority`, the Notable Services predicate, `CoopSessionPolicy.IsSinglePlayerAuthority`, and never during a messenger conversation. They write the world (the player's gold, the town's coffers, the party's morale, the clan's renown, the player's Charm experience, tracker marks and the day's round count in the behavior's own `SyncData`). The predicate is read live in `Keeper` on every condition and again by every consequence, so the gate holds at the moment of those writes. The three MCM settings (the switch and the morale and renown scales) are `PlayerLocal` in `CoopSettingsRelevance` and excluded from the fingerprint: they only shape a player's click, and every write is behind the predicate, so peers with different values never compute differently. |
| `TrainingWavesDialogBehavior` | The training master's wave-fight lines (the offer, the rules, the stake, the debrief): conditions, clickable conditions and consequences, through `WaveBetService` | **Single-player only** ([Training Waves](training-waves.md)): the offer shows and every stake is placed only while `CoopSessionPolicy.IsSinglePlayerAuthority` holds (`!IsSessionActive && !ShouldDeferToHost && !IsDedicatedServer && IsAuthority`), read live on every condition and again by `PlaceStake`. The behavior writes the player's gold, the town's coffers and the day a town last ran a wave fight in its own `SyncData`. The MCM switch is `PlayerLocal` in `CoopSettingsRelevance` and excluded from the fingerprint: it only gates a player's click, and every write is behind the predicate. |
| `CreatureBroodSpawnBehavior` | `OnDailyTick` (`IsAuthority`, #1084) | Spawns a spider brood and gives strays their patrol order back ([creature-bandits.md](creature-bandits.md)). A new party is server work: on a client the spawn threw in `WarPartyComponent.OnInitialize`, and a party that did spawn there would exist on that peer only. `OnSessionLaunched` only resets the diagnostics and logs, so it stays ungated. Pinned by `CreatureSpawnCoopGateTests`. Under BannerlordTogether `IsAuthority` fails open, so every peer runs the tick as before the fix (UNVERIFIED whether that mod's client-side suppression contains it). |
| `TrollBandSpawnBehavior` | `OnDailyTick` (`IsAuthority`, #1084) | The troll band twin of the brood row: one band per kingdom, spawned and ordered on the host only. Pinned by `CreatureSpawnCoopGateTests`. |
| `RefugeCampaignBehavior` | the tick and event world writes and their messages, in `RefugeService` (`OwnsTheRefuges`, which is `IsAuthority`, #1086): `HourlyTick`, `OnMapEventStarted`, `OnMapEventEnded`, `OnPartyDisbandStarted`, `OnPeaceMade`, the AI pin and disband cancel in `OnGameLoaded`, and the hold and messages in `FrameTick` and `OnPartyDestroyed`; the map encounter redirect (`ShouldDeferToHost`) | A client loads the host's whole refuge book. The behavior stays a plain fan-out. Ungated, it cancelled disbands every hour, could start raid battles (raids are off by default), freed refuge prisoners at peace and added and removed militia on parties the server owns, and on load re-pinned their AI. On a client the load still adopts orphan rows and rebuilds the visuals. The frame tick still runs so the book and the visuals follow the world, but off authority it skips the hold on the player's party, the build note and the raised and stronghold messages, and a destroyed refuge drops its row without the fallen message: every refuge in a guest's book is another player's. The map encounter redirect (`RefugeEncounterPatch`) stands down while `ShouldDeferToHost`, so a guest who clicks a refuge gets vanilla's meeting and never the manage, upgrade or dismantle menu. The player actions (`Found`, `Upgrade`, `Dismantle`) are reached only from the encounter menu and the camp menu's "Establish a refuge" and "Enter refuge" options, and both menus stay closed for a guest (`ICampMenuActivationQuery.DefersToCoopHost`). Behind them the service has a final guard (`PlayerMayChangeRefuges`: `IsAuthority` and not `ShouldDeferToHost`): `CanFound` and `CanUpgrade` return `SharedCampaign`, shown as `{=taom_rf_reason_coop_off}`, and `Dismantle` changes nothing. On a guest `OnPartyDisbandStarted` still turns a warden-less row into an orphan in the book, without the cancel or the message. Pinned by `RefugeServiceTests` and `RefugeEncounterPatchTests`. Under BannerlordTogether `IsAuthority` fails open, so every peer runs these handlers as before the fix (UNVERIFIED whether that mod's client-side suppression contains it). |
| `SupplyLinesCampaignBehavior` | `HourlyTick`, `FrameTick`, `OnGameLoaded`, `OnCaravanDestroyed`, `CancelCampOrders` and `ActiveOrders`, in `SupplyOrderService` (`OwnsTheOrders`, which is `IsAuthority`, #1086); the town menu option, in `SupplyOrderTownMenu` (`ShouldDeferToHost`) | The hourly and frame passes deliver cargo and the escort to the main party and destroy caravans, the frame pass writes caravan positions, and the load respawns a missing caravan with `MobileParty.CreateParty`. All of that is server work. A guest's book holds the host's orders, so off authority `ActiveOrders` is empty (the route visual draws nothing and clears what it drew), a destroyed caravan neither marks its order lost nor shows "A supply caravan was lost!", and a camp break (`CampService.BreakPlayerCamp`, from the ungated camp ticks) destroys no caravan. The session reset stays ungated. An order creates a party and moves gold, so a guest sees the option disabled with `{=taom_sl_coop_off}`; the camp's supply order is reached only from the camp menu, closed for a guest. Behind both, `TryPlaceOrder` refuses with the same text unless the peer has authority and does not defer to the host. A guest who meets the host's caravan gets the same one-option menu as the owner (`SupplyCaravanEncounterPatch`; vanilla's meeting would find no leader), with `{=taom_sl_caravan_meet_other}` instead of the owner's line. A dedicated server ticking the book delivers to its placeholder hero's party, which is the who-is-a-player gap above. Pinned by `SupplyOrderServiceTests`, `SupplyLinesCampaignBehaviorTests` and `SupplyCaravanEncounterPatchTests`. Under BannerlordTogether `IsAuthority` fails open, so every peer runs these handlers as before the fix (UNVERIFIED whether that mod's client-side suppression contains it). |
| `LotrIssuesCampaignBehavior` | `OnGameLoaded`, `OnCheckForIssue` (`IsAuthority`, #1086) | The load sweep cancels lingering vanilla issues (`CompleteIssueWithCancel`), and `OnCheckForIssue` adds potential issue data. `OnCheckForIssue` also fires during a first-time joiner's character creation, where `IsAuthority` is false too. BannerlordCoop gates its own vanilla twin of the sweep on clients (`DisableIssuesCampaignBehavior`) and stops the daily issue checks there, but not the first issue pass of a new campaign, which calls `CheckForIssues` too. Pinned by `ClientWorldWriteGateTests` (the load sweep through a counting override, since only a live campaign reaches its write). Under BannerlordTogether `IsAuthority` fails open, so every peer runs these handlers as before the fix (UNVERIFIED whether that mod's client-side suppression contains it). |
| `NamedCompanionBehavior` | `OnGameLoaded` (`IsAuthority`, #1086) | `EnsureCompanionsPlaced` sets `BornSettlement`, changes a companion's state, moves it into a settlement and sets `HasMet`. Usually nothing to do after the server's own load, but it is hero state the server owns. The new-game spawn runs only while a campaign is built. Pinned by `ClientWorldWriteGateTests`. |
| `NazgulFamilyBehavior` | `OnSessionLaunched` (`IsAuthority`, #1086) | Severs the Ringwraiths' spouse, parent, child and ex-spouse links on a pre-strip save. Idempotent and a no-op once the server has run it, but family links are shared hero state. Pinned by `ClientWorldWriteGateTests`. |
| `BannerInjectionBehavior` | `OnGameLoaded` (`IsAuthority`, #1086) | Rewrites `Clan.Banner` and `Kingdom.Banner` from this peer's config and exclusion list. It writes nothing when the host's banners already match, but it did write when the peers' data or exclusions differed. The new-game injection runs only while a campaign is built, and `SyncData` keeps the exclusion list. Pinned by `ClientWorldWriteGateTests`. |
| `PlayerAllianceProposalBehavior` | the proposal line's condition (`ShouldDeferToHost`, #1086) | The consequence calls `DiplomacyService.FormPlayerAlliance`, which starts an alliance. A guest never sees the line. Pinned by `ClientWorldWriteGateTests`. |
| `TournamentRewardsBehavior` | the skill award, in `TournamentSkillAwardService.Award` (`IsDedicatedServer`, `ShouldDeferToHost`, #1086) | The award adds skill XP to this peer's hero, which the host owns, so a guest gets none. The Join flow (`TournamentJoinService.BeginJoin`) stands down for a guest too: no prize swap, which writes the town's shared tournament, and no skill pick. Noting the hero count for the renown model stays ungated: it is transient and read on the same peer. Pinned by `TournamentSkillAwardServiceTests` and `TournamentJoinServiceTests`. |
| `CareerSwitchDialogueBehavior` | the paid switch and the retrain, in `GauntletCareerScreen` (`ShouldDeferToHost`, #1086) | Both charge hero gold, which the host owns. A guest gets `{=taom_career_coop_gold_off}` and nothing changes. A free switch changes this peer's career book, like every other career choice, and career sync then reports it to the server ([Career sync](#career-sync-967)). The dialog line itself only opens the screen. No unit test: the screen is a thin UI entry point. |
| `ArmourAcquisitionCampaignBehavior` | `OnDailyTick`, `OnDailyTickSettlement` (`ShouldDeferToHost`) | The market sweep removes armour from town markets and the visiting armourer roll writes saved state. `OnSessionLaunched` resets state when no save record loaded this session (`_loadedThisSession` false): a new campaign, or a save made before the feature. |
| `ArmouryMenuBehavior` | the armoury purchase, in `ArmouryPresenter` (`GuestTradeClient`, over `ShouldDeferToHost`) | Player action: with `TAOM.CoopCompat` a guest's upgrade, ladder hand-in and ladder claim run on the server (#1329, [coop-compat.md](coop-compat.md), [Lords' Ladder for co-op players](#lords-ladder-for-co-op-players)); without it the presenter refuses a guest before anything is bought. The menu option itself only opens it. |
| `LordHarnessEventBehavior` | `OnPlayerBattleEnd` (`ShouldDeferToHost`, `IsDedicatedServer`) | The item grant and the relation change in the inquiry callbacks. |
| `LordsLadderBehavior` | `OnPlayerBattleEnd`, `OnHourlyTick` (`!ShouldDeferToHost && !IsDedicatedServer`) | The item grant and the quest progress. `OnQuestCompleted` stays ungated: it writes this peer's TAOM save data keyed to the quest owner, and its only consumer, the armoury, shows a guest the server's ladder state instead, and no rung quest (it refuses a guest without `TAOM.CoopCompat`). |
| `GuestLadderFindBehavior` | `OnMapEventEnded`, `OnHourlyTick`, in `GuestLadderFindService` (`IsSessionActive && IsAuthority`; the roll also needs the ladder switch) | Rolls lord's materials for co-op players' heroes on a winning side and gives them to the party later ([Lords' Ladder for co-op players](#lords-ladder-for-co-op-players)). Server work: the find is saved state and the hand-over writes a party's inventory. It does nothing in single player, where `LordsLadderBehavior` rolls the main hero. Pinned by `GuestLadderFindServiceTests`. |
| `HostReviewCampaignBehavior` | the camp menu option, in `HostReviewService` (`IsSessionActive`) | Player action: the review mission does not start in a co-op session. |
| `StoryDevMenuBehavior` | the dev menu behind `taom.story_open`, in `StoryDevMenuBehavior.Open` (`CoopSessionPolicy.IsSinglePlayerAuthority`) | Dev console entry (#1105, slice 1): refused in a co-op session. The mission it opens writes nothing to the campaign, so a single-player run changes no shared state. |
| `StoryOfferBehavior` | the story offer, in `StoryOfferService.NextOffer` (`CoopSessionPolicy.IsSinglePlayerAuthority`) | War Chronicle story offer (#1105, slice 4): no offer in a co-op session or on a dedicated server, so no peer opens the mission or applies its result; the Hornburg window then ends by the map or its fate on the host. |
| `WarChronicleEventsBehavior` | the repulsed assault's end of an alliance, in `ChronicleService.ResolveStoryRepulsed` (`CoopSessionPolicy.IsSinglePlayerAuthority`) | War Chronicle repulsed assault (#1105, slice 5): the story offer exists only for a single-player authority, so the lost attack that ends the Isengard and Mordor alliance never runs in a co-op session; the window still resolves Held if something calls it. |
| `WarChronicleEventsBehavior` | the hero story of a Narrative event, in `ChronicleService.HeroStoryMatters`, read at the open, at each offer and at the kill (`CoopSessionPolicy.IsSinglePlayerAuthority`) | War Chronicle hero story (#1105, slice 3): in a co-op session the Breaking of the Fellowship opens no window and kills nobody; it occurs as text on the host, as before the slice. A window that is open when a session starts ends as text. |
| `TaomBuildingSeedingBehavior` | `OnGameLoaded` (`IsAuthority`, checked in `TaomBuildingSeedingService`) | Adds town buildings, a shared write. |
| `LordCourtesiesDialogBehavior` | the dialog lines, in `LordCourtesiesService` (`!ShouldDeferToHost && !IsDedicatedServer`) | Player action: the relation charge, the clan reveal and the troop gift. |
| `DiplomacyBehavior` | `OnSessionLaunched` (`ShouldDeferToHost`), `OnNewGameCreatedPartialFollowUp` (`IsCoopClient`) | Enforces the permanent alliances, and sets up the initial alliances in a new campaign. A first-time joiner builds a local campaign for character creation, and Coop's `StartAlliance` prefix on a client asks the server instead of forming the alliance, so a Coop client skips both; the host's save carries them. The new-game step reads `IsCoopClient`: with a co-op mod TAOM cannot probe, `ShouldDeferToHost` is true in solo too, and a new campaign there has no host save to carry the alliances. |
| `EliteEmissaryBehavior` | the purchase, in `EliteEmissaryInquiryPresenter.ExecutePurchase` (`GuestTradeClient`, over `ShouldDeferToHost`) | With `TAOM.CoopCompat` a guest's purchase runs on the host (#1329); without it, see "Client-reachable entry points" below. The behavior's own handlers only register the menus and dialog. |
| `FiefGrantingCampaignBehavior` | `MapEventEnded`, `OnSettlementOwnerChanged` (`IsAuthority`) | The saved siege participation record. Session launch and load only reset the in-memory service. |
| `PlayerClanLeadershipRepairBehavior` | `OnSessionLaunched`, in `PlayerClanLeadershipService` (`IsAuthority`) | Promotes a clan leader. |
| `ArmyTargetingLifecycleBehavior` | `OnMapEventEnded` (`IsAuthority`) | After a battle at a fort still under siege it writes `Settlement.LastAttackerParty` back to the camp leader, the value a sally or a relief battle overwrote, so that the engine's defender scoring does not reject the fort ([army-targeting.md](army-targeting.md)). Coop sends that field from the server. The owner-changed handler only clears a process-local cache. |
| `FieldCommissionBehavior` | `MapEventStarted`, `MapEventEnded`, `OnTick`, `OnGameLoaded` (`IsAuthority`) | Merit, offers and pruning ([field-commission.md](field-commission.md)). Session launch and a new game only clear in-memory state. |
| `FieldCommissionDismissDialogBehavior` | the dismiss line and `DismissAndReport` (`IsAuthority`) | Player action. Under BannerlordCoop the human host is a loopback client of the server, so this works for no human player in a session. |
| `FieldCommissionDismissMenuBehavior` | the dismiss menu option (`IsAuthority`) | Player action, the same reach as the dismiss line. |
| `EnlistmentBehavior` | `OnHourlyTick`, `OnGameLoaded`, `HeroPrisonerTaken`, `HeroPrisonerReleased` (`IsAuthority`) | The reconciler, the normalizer and the service state machine. Session launch and a new game only clear the in-memory store ([enlistment.md](enlistment.md)). |
| `EnlistmentMenuBehavior` | parking, the maintenance pump and the menu activation (`IsAuthority`) | Of the wait-menu options, the duty request is gated in `EnlistmentPlayerActionService.RequestDutyNow` on `IsAuthority`; talking to the commander and town leave are not gated there. |
| `EnlistmentBattleBehavior` | `MapEventStarted`, `MapEventEnded`, `BattleJoinRequested` (`IsAuthority`) | Battle join and teardown. |
| `EnlistmentMaintenanceBehavior` | `OnTick`, `OnPartyAddedToMapEvent`, `OnSettlementLeft`, `OnPartyLeftArmy` (`IsAuthority`) | The pump and the reconciler. |
| `EnlistmentReleaseDialogBehavior` | the release lines (`IsAuthority`) | Player action. |
| `EnlistmentContentBehavior` | `EnlistmentEnded`, `OnDailyTick`, `MapEventEnded` (`IsAuthority`) | Wages, XP, payouts and discharge consequences. Session launch and a new game only clear the content store. |
| `EnlistmentQuartermasterBehavior` | the kit request (`IsAuthority`) | Player action. |
| `EnlistmentDutyBehavior` | `OnHourlyTick`, `OnDailyTick` (`IsAuthority`) | Duty orchestration. |
| `EnlistmentAssignmentDialogBehavior` | the assignment line (`IsAuthority`) | Player action. Guests never get the enlist offer (`ShouldDeferToHost` in `EnlistmentDialogBehavior`), and under BannerlordCoop the human host is a loopback client, so the enlistment player actions work for no human player in a session. |
| `RealmsCampaignBehavior` | every listener (`OnDailyTick`, `OnWeeklyTick`, `OnHeroKilled`, `OnSettlementOwnerChanged`, `OnRulingClanChanged`, the clan-leader pending resolve, the hourly title creation, the session-launch upgrade and former-banner repair) and every player action (claim, usurp, grant, revoke, form, restore, appoint, dismiss) (`IsAuthority`) | The titles spend influence and gold, change relations, give fiefs, change ruling clans and banners. A client keeps the ledger it loaded with the host's save, read only: the encyclopedia and the title windows show it, and their buttons do nothing (UNVERIFIED in a live session). The daily AI claims (each clan on its own weekday) skip a co-op guest's clan (#1141). The offices pass and the grants to children still treat a guest as AI, because no Realms player action reaches the host from a guest. |
| `TeamPracticeDialogBehavior` | both lines' condition (`TeamPracticeState.IsTeams`) | Two Training Master lines, no consequence and no save data. A line is true only in a team fight, and the mode is decided by `TeamPracticeService.IsTeamTown`, which needs `CoopSessionPolicy.IsSinglePlayerAuthority`: in a session, for a client, when the host decides and on a dedicated server every line is false and vanilla's speaks. Patch174 skips no vanilla method, so it is no veto in `CoopVetoClassificationTests`. |

**What makes any peer earn at all is the participation fix in the same change.** The victory gate
used to ask whether the player IS the winning side's `LeaderParty.LeaderHero`, conflating
participating with commanding. That was never multiplayer-only: in ordinary single-player, joining
any lord's army stops you being the leader party's hero, so every victory you fought paid zero.
Multiplayer made it total rather than different — under a client/server split no player leads the
authoritative side either, and one reported session produced a single `MapEventEnded` out of 33
fought missions, with `state=None`. The gate is now
`SpecialResourceEarnPolicy.IsPlayerVictory(mapEvent.PlayerSide, mapEvent.WinningSide)`, with
`BattleSideEnum.None` on either side failing it, because a client routinely observes an unresolved
battle the server has already decided.

**Siege defence uses a split gate, not a wholesale one (fixed 2026-08-01).** The hourly tick did two
unrelated jobs and the first pass gated both, so a co-op client could defend a siege to completion
and receive no influence, no relation and no message. `ISiegeDefenseService.OnHourlyTick` is now two
methods:

| Half | Method | Gate | Why |
|---|---|---|---|
| Shared | `OnHourlyTickShared()` | **Authority only** | Expires events and prunes `_activeEvents`, which backs the `_taom_siege_active_events` save key. A client pruning a timeline the host owns is the divergence this layer exists to stop. |
| Local | `OnHourlyTickLocalPlayer()` | **Every peer** | Grants the reward to the hero *this* peer is playing, keyed on `MobileParty.MainParty` / `Hero.MainHero`. Same reasoning that leaves `CareerQuestCampaignBehavior` ungated. |

`GrantReward` sets `RewardClaimed` on the local `_activeEvents` entry. That is a write to a
save-backed field, but each peer keeps its own TAOM `SyncData` after join (see "What is NOT done"),
so the flag reads naturally as *this peer's player has claimed it* — which is the intended meaning.
The consequence to know: on a client the shared sweep never runs, so expired entries linger until
`OnSiegeEnded` removes them. Harmless — the local half filters on `!Deadline.IsPast`, so a stale
entry can never pay out. The authority half is pinned by two tests in `CoopAuthorityGateTests`
(`SiegeDefense_OnHourlyTick_CoopClient_DoesNotTick`, `SiegeDefense_OnHourlyTick_Authority_Ticks`); no test calls
`OnHourlyTickLocalPlayer`, so the local half's deadline filter is unpinned.

### Deliberately NOT gated

`WarVotesBehavior` (#1697) runs on every peer, but its queue is empty in co-op: `Patch187_WarVotes` hands a vote to the queue only while no co-op session runs and no other peer owns the world, so in a session `Kingdom.AddDecision` runs at once, through Coop's own flow.

`WandererAllegianceDialogBehavior` (the two dialog lines of Wanderer Allegiance) is deliberately ungated: it adds a condition and no consequence, so it writes nothing.

`RealmBordersCampaignBehavior` (the realm border lines and the crossing notice) is deliberately ungated: presentation only: it marks the borders dirty, shows the notice and attaches the map view, and registers nothing on a dedicated server.

`CampaignStartOptionsBehavior` (the "this campaign keeps its own start choices" notice, [campaign-start-options.md](campaign-start-options.md)) is deliberately ungated: at session start it reads the campaign's pinned start choices and shows one local information message, so it writes nothing. The pin itself runs from `SubModule.OnGameStart` on a new campaign only, and every peer loads the host's campaign options with the save.

`HiddenHostsBehavior` (the Hidden Hosts hint popup) is deliberately ungated: it writes two saved hint flags and shows a popup, this peer's own presentation.

`FirstUseHintsBehavior` (the interface tour, [first-use-hints.md](first-use-hints.md)) is deliberately ungated, because `FirstUseHintsService` refuses the tour in a co-op session itself: no offer, no hint listed, and the mod options button says the tour is not available (`CoopSessionPolicy.IsSinglePlayerAuthority`, read at each use, so a co-op mod TAOM cannot probe is refused too). A co-op server never accepts a tour, so a client's accept would be lost at the next join. A tour accepted in single player stays in that save and waits for a single player load. A dedicated server also resolves the null tutorial adapter. In single player the behavior saves the accept, the decline and the completed hint ids, this player's own presentation.

`StoryRosterBehavior` (the story roster check, #1366) is deliberately ungated: at session start it reads the story missions' troop ids and the hero kits' extra arrow items through the object manager and writes one `[Check]` line, so it changes no shared state.

`EmptyMeetingMenuBehavior` (the Leave menu Patch143 opens) is deliberately ungated: it only registers a menu at session launch, and that menu must exist on any peer whose meeting the guard can stop (#1099).

`HiddenHostsPlainSightBehavior` (the remembered sightings) is deliberately ungated: it stamps this peer's memory rows, per-player presentation like the `HiddenHostsMemoryBehavior` rows below.

`CareerCampaignBehavior` (the career book repair, migration and death clear) is deliberately ungated: it writes only the TAOM career book, this peer's save data, deterministically from the data and the save, and touches no engine object. Per-hero career state on the server comes from [career sync](#career-sync-967).

`CareerPersistenceBehavior` (the career book save and reset) is deliberately ungated: it resets or restores this peer's career book and nothing else.

`CharacterCreationRegistrationBehavior` (the creation content handler) is deliberately ungated: it shapes only the hero a player creates. Under BannerlordCoop a first-time joiner runs character creation in a new local campaign, and Coop then sends that hero, with its party, clan and character, to the server as the joiner's own start. The rest of that local campaign stays on the client. It never runs on a load.

`FactionPresetRegistrationBehavior` (the faction look and identity presets) is deliberately ungated: it applies them to the new hero during character creation only. For a first-time co-op joiner that is the hero Coop sends to the server, so the presets are the joiner's own start, as in a solo game.

`PlayerSwitchRegistrationBehavior` (the Player Switcher creation hook) is deliberately ungated: it runs during character creation only.

`KingdomJoinOfferBehavior` (the offer to join a kingdom after character creation) is ungated as a behavior: it runs at the end of character creation, which for a first-time co-op joiner is the local creation campaign. `KingdomJoinOfferService` makes no offer to a peer that defers to the host, and the accept checks again (`IsAuthority` and not `ShouldDeferToHost`), so a prompt still open when Coop sends the hero to the server joins nothing (#1086 follow-up). Pinned by `KingdomJoinOfferServiceTests`.

`StartupResourcesBehavior` (the start gold and influence) is deliberately ungated: it runs only in a new campaign. Under BannerlordCoop a first-time joiner builds its character in a new campaign on the client, and its phase 9 gold re-apply lands on the hero Coop sends to the server, which is the joiner's own start. It never runs on a load.

`TaomInitialChildGenerationBehavior` (the initial children of the lords) is deliberately ungated: it runs on a new campaign only (`OnNewGameCreatedPartialFollowUp`), the `LordFaceVarietyBehavior` reasoning. A first-time co-op joiner runs it in its local creation campaign with `IsAuthority` false; the server never takes those lords and children, because Coop sends only the created hero.

`CultureMarketplaceBehavior` (the culture market goods) is deliberately ungated: its `DailyTickSettlement` handler never fires on a BannerlordCoop client: the engine raises that event only from `TickPeriodicEvents`, which Coop's `PartyTickPatch` blocks on a client. The new-game sweep runs only while a campaign is built. Under BannerlordTogether, or if Coop's patch changes, the daily market edit would run on every peer: a `ShouldDeferToHost` check like ArmourAcquisition's is the hardening if that ever matters.

`FiefHubCampaignBehavior` (the fief hub menus) is deliberately ungated: it only registers the menus and resets its presenter. UNVERIFIED: the writes of the manage screen it opens are not traced.

`FieldCampCampaignBehavior` (the camp ticks) is deliberately ungated: the hourly and frame work writes only this peer's own main party (morale, grain, the hold), and only when the book holds a camp under that party. An ambush camp's scan also offers a fight and, on confirm, changes the target party and starts a battle, which is shared state. A guest cannot pitch a camp: the camp button hides and the menu refuses (`DefersToCoopHost`, #966). Known narrow limit: a camp in a solo save, keyed to the hero a client then plays in a session, still runs these ticks on the client: morale and grain, and for an ambush camp the scan and its battle (UNVERIFIED whether such a camp survives a live join). A camp break there cancels no supply order, since `CancelCampOrders` is gated (#1086).

`FormationPresetCampaignBehavior` (the formation presets) is deliberately ungated: it saves and restores this peer's presets in `SyncData` and resets its service on a new campaign. The presets are battle order layouts, not world state.

`MapLoadDiagnosticsBehavior` (the map load heartbeat) is deliberately ungated: it only resets diagnostics.

`TroopCountDiagnosticsBehavior` (the troop count log) is deliberately ungated: it reads rosters and writes log lines.

`InventorySearchCampaignBehavior` (the inventory search box) is deliberately ungated: it writes only its own per-save UI flag.

`EquipmentPresetCampaignBehavior` (the equipment presets) is deliberately ungated: it prunes TAOM's own preset book and writes no engine object.

`CaravanVisitMemoryBehavior` (the caravan visit ring) is deliberately ungated: it keeps an in-memory ring and saves nothing.

`EconomyDiagnosticsBehavior` (the town gold ledger) is deliberately ungated: it rolls a diagnostic ring.

`RacePersistenceBehavior` (the hero race map) is deliberately ungated: at session launch it restores hero races from the save's own map, which the engine save does not carry, then recaptures them into this peer's `SyncData`. It is deterministic from the same save, and every peer needs the races.

`PlayerPossessionBehavior` (the hero takeover, [player-possession.md](player-possession.md)) is deliberately ungated: **a known limit, by decision (#1086)**. At the player switch (the hourly tick is the fallback) it sets the possessed hero's race, grants the start gold, applies the career and seeds special resources on the client, because only the client holds the player's choices. An `IsAuthority` gate would turn the feature off. The gold grant and the race write are shared state the server does not see, so they can be lost or diverge until a relay carries the choices to the server (#967); the career itself reaches the server through [career sync](#career-sync-967). On a BannerlordCoop client the gold grant does nothing, because Coop's `GiveGoldAction.ApplyInternal` prefix lets only the server give gold.

`CreatureBroodCampaignDiagBehavior` (the temporary brood and troll band battle and destruction lines, [creature-bandits.md](creature-bandits.md)) is deliberately ungated: it only writes log lines from campaign events each peer already receives, and changes no state.

`CareerQuestCampaignBehavior` (daily) — per-player, so gating it would strip career quests from
clients.

The original justification said "keyed entirely on `Hero.MainHero`", and **that was false when
written**: the one-quest-at-a-time dedup scanned `QuestManager.Quests` globally, and a client loads
the host's save — so the host's active career quest blocked the client from ever being offered one.
Fixed 2026-08-01 by filtering on `CareerQuest.OwnerHeroStringId`; the claim is now true of the scan
as well as the offer. Codex found it after the claim had already been written down twice and
believed once. **Still owed: in-game confirmation that quest start does not trip the `StringId`
suppression** (see the P1 note above).

The rewards are split (#1086 follow-up). `CareerQuestService.ApplyRewards` still applies the
career-data rewards (`UnlockTier`, `GrantAttributeFlag`), which live in this peer's own career book.
The engine rewards (`GrantItem`, `GrantRenown`, `GrantInfluence`) write the hero the host owns, so a
peer that defers to the host skips all three with a log line, as the tournament skill award does. A
dedicated server pays renown and influence, since it owns the quest owner's hero, but skips the item:
`GrantItem` falls back to `MobileParty.MainParty`, the server's placeholder party. Pinned by
`CareerQuestServiceTests`.

`HiddenHostsMemoryBehavior` rows (the remembered troop counts, [hidden-hosts.md](hidden-hosts.md)): per-player presentation in this peer's TAOM `SyncData`, the same reading as the siege defence local half, so stamping (done by `HiddenHostsPlainSightBehavior`), fading, the visibility and destroy handlers and the save are ungated. A co-op join is a save load, so a client decodes the host's memory rows at join and holds the host's remembered counts until its own play replaces them. Only the XP grant above is gated.

`MinorClanMigrationBehavior` (the load migration of the minor clans' culture and leader templates, [minor-factions.md](minor-factions.md)) is deliberately ungated: it listens to `OnGameLoadedEvent` only and writes two engine-saved clan fields (`Clan.Culture` and `Clan.MinorFactionCharacterTemplates`) from the shipped data, with no RNG and no TAOM `SyncData`. A joining client does not migrate anything itself: BannerlordCoop sends it the host's current campaign as an in-memory snapshot (`SaveCurrentGame`), which the host's own load already migrated, so the client's run writes nothing, and a new campaign changes nothing. BannerlordCoop auto-syncs `Clan.Culture` (not the template list); what that sync does with the host's write during the load is UNVERIFIED in a live session.

`GaitVarietyMissionBehavior` (orc and goblin step size and gait set, [animation-variety.md](animation-variety.md)) is deliberately ungated on every co-op signal: it
only changes the walk phase and clip choice of agents this peer built, and the managed `Agent.SetActionSet` broadcasts only under `GameNetwork.IsServerOrRecorder`, which
BannerlordCoop does not use. Its three settings are classified as presentation above.

`LordFaceVarietyBehavior` (one face pass per new campaign, [lord-face-variety.md](lord-face-variety.md)) is deliberately ungated: it listens to `OnNewGameCreatedPartialFollowUpEndEvent` only and has no load path, so it runs wherever a campaign is built and never when a save loads. It writes `Hero.StaticBodyProperties` (and weight and build for rule A), which the save already stores. A co-op client with no hero builds a local campaign for character creation, so the pass runs there too, but its rolls are discarded when the client loads the host's save. A dedicated server that builds its own world runs it. A headless server without a face generator may leave faces unchanged (UNVERIFIED). Not confirmed in a live co-op session.

Lines of Descent (the Family Tree popup and clan relation text, [lines-of-descent.md](lines-of-descent.md)) is deliberately ungated: it is a read-only UI with no campaign behavior, no Harmony patch and nothing saved, so every peer reads the family lists it already holds.

The encyclopedia hero filters (Race and Age, the Family block order and the level header, #907, [encyclopedia.md](encyclopedia.md)) are deliberately ungated: per-peer UI with no campaign behavior, and nothing saved.

`TaomMobilePartyAIModel` (Help Unlooked-For, [unlooked-for-aid.md](unlooked-for-aid.md)) also carries Fire and Tribute's own-side rule on both overrides; that rule is inert in co-op because the feature releases every host there, which empties its snapshot ([fire-and-tribute.md](fire-and-tribute.md)). The model has no gate because it is a game model, not a campaign behavior, so `CoopGateDocCoverageTests` asks for no row. Its siege override, `ShouldConsiderAvoiding`, is a calculation inside the engine's party AI tick, which the co-op mod already limits to the host; it writes no state and reads only the two parties' own fields, plus the besieger camp's parties and the lord's army for their strength. The model is reached on the AI worker and on the main thread (`CheckPartyNeedsUpdate` runs `Tick(0)`). The player-led exclusion keys on `MobileParty.MainParty`: on a co-op host only the host's own siege is excluded, because the server has no main party for a client, so an AI lord can still be lifted at a client's siege.

Seasoned Hosts (AI lord training and skill XP, the learning floor and the Steward XP skip, [seasoned-hosts.md](seasoned-hosts.md)) has no campaign behavior to gate, so `CoopGateDocCoverageTests` asks for no row. The two bonuses are model answers (`TaomGenericXpModel.GetXpMultiplier`, `TaomPartyTrainingModel`) that return the neutral factor while `ICoopSessionProvider.ShouldDeferToHost`, so a co-op client gets no bonus, the host's campaign applies it, and every peer is off while a co-op mod TAOM cannot probe is enabled. Eligibility reads `IPlayerControlQuery`, and `Unknown` counts as a player (no bonus). The learning floor (`TaomCharacterDevelopmentModel`) runs on every peer from a per-peer setting, since its signature carries no hero. It shapes the skill XP `HeroDeveloper.AddSkillXp` writes, but BannerlordCoop lets only the host write skill XP, so the host's setting decides there; under a co-op mod TAOM cannot probe, each peer applies its own (UNVERIFIED whether that mod syncs skill XP). `Patch118_ProjectStewardXp` skips a replicated mutation (1000 Steward XP on a hero's developer), so it is `GatedForCoop` and `SkipsProjectStewardXp` returns false while deferring.

Hearth Roll (the red tint on an unhappy companion's row and the age beside a child's name on the clan screen, [hearth-roll.md](hearth-roll.md)) is deliberately ungated: it is a read-only UI with nothing saved, and each peer sees its own companions.

Prisoner Banners (the clan and kingdom banners and the noble icon on a captive hero's party screen row, [prisoner-banners.md](prisoner-banners.md)) is deliberately ungated: a bare view model mixin reads the hero, clan and kingdom once as each row is built, with nothing saved, and each peer sees its own party screen. Its MCM switch is on the excluded list in `CoopSettingsRelevance`.

`WardensTallyMenuBehavior` (the held count, the lords' daily escape odds and the boost lines added to a town or castle dungeon menu, [wardens-tally.md](wardens-tally.md)) is deliberately ungated on the display: it listens to `CampaignEvents.GameMenuOpened` and rewrites a menu text variable on each peer for its own menu, with nothing saved and no rule changed. Only the War Chronicle boost line and the player-held halving follow the escape roll: `WarChronicleBehavior.OnDailyTick` rolls the extra escape only when `ICoopSessionProvider.IsAuthority` is true and the peer is not a co-op client, so `WardensTallyMenuService` reads the same two terms live on each call, and a co-op client's menu omits the boost line (its War Chronicle effect registry is the join save's and never updates) and the halving (the server rolls without it). Under BannerlordTogether `IsAuthority` fails open, so every peer runs its own pass and shows its own line. Its MCM switch is on the excluded list in `CoopSettingsRelevance`.

The Red Arrow (#873, [red-arrow.md](red-arrow.md)) stands down in every co-op case and on a dedicated server: `RedArrowService.Applies` reads `ICoopSessionProvider.IsSessionActive`, `ShouldDeferToHost` and `IDedicatedServerProvider.IsDedicatedServer` live on each call, so a live session, a client deferring to a host and a co-op mod TAOM cannot probe all keep vanilla's siege block. It is two postfixes on `ArmyManagementItemVM` (no model override), a screen the player opens locally; it declares no campaign behavior, so `CoopGateDocCoverageTests` asks for no row. The one call that changes the world is vanilla's own Done button, which the feature does not touch. Its MCM switch is not on the excluded list in `CoopSettingsRelevance`, so it counts among the simulation-relevant settings in the fingerprint.

Battle Gear Loot ([battle-gear-loot.md](battle-gear-loot.md)) stands down the same way: `BattleGearLootService.Applies` needs the switch and `CoopSessionPolicy.IsSinglePlayerAuthority`, so in a session Patch172's prefix returns true and vanilla's body loot runs. Its two settings are `PlayerLocal`.

Large Battles ([large-battles.md](large-battles.md)) stands down the same way: `LargeBattleService.Applies` needs the switch and `CoopSessionPolicy.IsSinglePlayerAuthority`, read live on each call, so in a session, on a deferring client and on a dedicated server Patch180's prefix leaves the battle size alone and the Custom Battle setup keeps vanilla's limit. Each peer runs its own battle, so peers with different sizes could not hold the same one. Both settings are `PlayerLocal`.

The King's Muster (#874, [kings-muster.md](kings-muster.md)) stands down the same way: `KingsMusterService` reads `ICoopSessionProvider.IsSessionActive`, `ShouldDeferToHost` and `IDedicatedServerProvider.IsDedicatedServer` live on each call, and the call cost then comes back unscaled (what the ruler paid before this feature, culture feats still applying). It adds no campaign behavior (one wrapper on `TaomArmyManagementModel.CalculatePartyInfluenceCost`, which the AI's hourly army think calls), so `CoopGateDocCoverageTests` asks for no row. Its one MCM switch is not on the excluded list in `CoopSettingsRelevance`, so it counts among the simulation-relevant settings in the fingerprint.

`CastleGuardHouseUpgradeBehavior` (the castle patrol's roster version bump on a Guard House upgrade, [keep-wardens.md](keep-wardens.md)) is deliberately ungated: it writes no saved state, only `MemberRoster.UpdateVersion()`, which invalidates the `[CachedData]` party size limit that each peer recomputes from the same model. Whether a client raises `OnBuildingLevelChangedEvent` for a host-side upgrade is UNVERIFIED; if it does not, the client's cached limit refreshes at its next roster change or reload.

Harvest Road (#912, [harvest-road.md](harvest-road.md)) is deliberately ungated: it draws vanilla's caravan trade pop-up for a villager's delivery and an AI party's food purchase, writes no campaign state and skips no vanilla call, and declares no campaign behavior, so `CoopGateDocCoverageTests` asks for no row. Coop already forwards `OnCaravanTransactionCompleted` from the server to every client (its `SettlementNotificationPatches` and `SettlementNotificationHandler`), so the server's switch decides for all peers and a client's own switch changes nothing it sees. `EnableHarvestRoadNotices` is classified as presentation in `CoopSettingsRelevance`. No co-op session has run this build.

Many Hammers (#911, [many-hammers.md](many-hammers.md)) is three client-side patches (two prefixes, one postfix) on the smithy's view models (`Patch121_ManyHammers`) and declares no campaign behavior, so `CoopGateDocCoverageTests` asks for no row. The two prefixes are void: they only add extra `DoSmelting` and `DoRefinement` calls for the local player's own smithy click before vanilla's, and a co-op guest (`ShouldDeferToHost`) plans one unit, so only a host or a solo player repeats the engine's unit on a party it owns. The locked-row filter (one postfix) is a view filter and applies on every peer. The two MCM switches are `PlayerLocal` and `Presentation` in `CoopSettingsRelevance` and excluded from the fingerprint.
Bandit Voices (#900, [bandit-voices.md](bandit-voices.md)) is deliberately ungated: its postfix on the bandit greeting condition writes two local conversation text variables, skips no vanilla call and declares no campaign behavior, so `CoopGateDocCoverageTests` asks for no row. It stands down on a dedicated server and during a messenger conversation, and its roll uses TAOM's own random source, never the engine's shared stream, so a peer's conversation text cannot change what another peer simulates. `EnableBanditGreetings` is classified as presentation in `CoopSettingsRelevance`. No co-op session has run this build.

`StagedSiegeCampaignLog` (the settlement lines after a staged battle, [staged-siege.md](staged-siege.md) "Run report", #1054) is deliberately ungated: it only writes two log lines, one when a map event ends and one when a settlement changes owner, and only for the settlement a staged battle recorded in `StagedSiegeSlot`. It mutates nothing and saves nothing (`SyncData` is empty). The staged siege itself is absent in co-op (it stands down on a client or replay, and the walls and hall services record the settlement only when armed), so the record is never set there and the handlers return at their first check.

`GarrisonStrengthLifecycleBehavior` (the weight table of the garrison strength feature, [garrison-strength.md](garrison-strength.md)) is deliberately ungated: it clears the tables of fort ids and floats at the start of a campaign, each day and at each change of owner of a fort, so it writes no engine state and saves nothing. Every peer rebuilds the same table from the realm's forts, and the weights are read by the AI and the daily ticks on the server; a client sees the garrison tooltips only.

`SaveSlimmingBehavior` (the war state check of a filtered save and the events of the save probe, [save-slimming.md](save-slimming.md), #1713) is deliberately ungated, because the feature is off when a co-op module is loaded: `SaveSlimmingService` asks `ICoopPresenceProvider.IsCoopActive` before it filters, stores or compares, and the probe refuses to arm. Coop gives each link between factions its own id and message, so the links stay the host's in every save. Untested: a filtered single player save that is hosted later.

## Career sync (#967)

A TAOM career lives in the career book (`CareerDataService`) of every process, and only the co-op
server's book is saved: `CareerPersistenceBehavior.SyncData` writes every entry of
`GetAllData()`, with no filter by hero (`CareerPersistenceBehavior.cs:47-65`). Before career sync, a
career a player picked or changed stayed in that player's own book: it was gone after a rejoin and the
other players never saw it. Career sync carries it to the server, which checks it, stores it and
passes it on. Coop builds the join save with `Game.Current.Save` (Coop `SaveInterface.cs:112`) and the
client loads it with `SaveManager.Load` (`GameStateInterface.cs:79`), so a stored career reaches every
later join through the save. That the client's load restores the career book is Likely, not yet seen in
game.

| Piece | Role |
|---|---|
| `CareerDataService.HeroCareerChanged`, `ApplyHeroCareer` | The seam: the event fires after a mutator changed a hero's entry (never on load or reset); the apply writes one hero's entry and fires nothing. |
| `CareerSync/CareerSyncSnapshot` | One hero's career in the form the book saves, choices in the order taken. |
| `CareerSync/CareerSyncRules` | The server's check, pure. |
| `CareerSync/CareerSyncHost` | Server: decides, stores, says what goes to the sender and to the others; raises `StoredCareerChanged` for changes the server makes itself. |
| `CareerSync/CareerSyncClient` | Client: reports its own hero's career, writes what the server sends. |
| `CareerSync/ICareerSyncLink`, `CareerSyncModule` | The way to the server, which TAOM.CoopCompat attaches ([coop-compat.md](coop-compat.md)); the registrations. |
| `Adapters/ICareerSyncHeroAdapter`, `ICareerSyncNotice` | The server's hero lookup (by StringId, through `CampaignObjectManager.Find`); the player's refusal line. |
| `CareerSystem/ICareerTierTrust`, `CareerSync/CoopCareerTierTrust` | Which tiers count in the passive cache: on the co-op server only the tiers the hero's level opens, elsewhere every tier. |

**Flow.** When the client's campaign join is ready (Coop's `ClientCampaignReady`, which comes after
`SwitchToPlayer`, so `PlayerPossessionBehavior` has already applied the picked career), the client sends
a join report of its own hero. If the server already holds a career for that hero it keeps its own copy
and sends it back only when the two differ; otherwise it checks and stores the report. After that a
change only marks the hero, and the relay's frame tick sends one report, so a free career switch
(clear, set, tree stamp, root) goes out once. Each report carries a sequence number that the server's
answer echoes; the client drops an answer older than its last report, or one that arrives while a newer
change waits. The server takes the hero from the sender's connection, never from the report.

**The check** (`CareerSyncRules`): the career exists; the root choice comes first; every other choice is
replayed in order through `CareerChoiceRules.CanTake` against `GetMaxChoicesForHero` for the hero's
level on the server, so a foreign, duplicate or locked choice, a full fork, a keystone lock and one
choice too many are refused; tiers are 1 to 3 and no tier or flag comes twice (the book's `UnlockTier` and
`HeroCareerData.AddFlag` skip a repeat); a flag must be the career's `career_tree_vN` stamp or a
`GrantAttributeFlag` reward of a career quest. A cleared career is accepted. Ids are capped at 128
characters, lists at 64 entries. A refused report is logged and the sender gets the server's copy back
with `{=taom_career_sync_refused}`. When the server holds no career for the hero (no entry, or an entry with
no career after a join without one or a death clear), the answer is `Known` false: the sender keeps its own
career and sees
`{=taom_career_sync_refused_unsaved}`: the career is not in the server's save, so it is gone at the next join.
The client does not clear it, because a career a player picked before career sync existed reaches the server
first as a join report, and a refusal there must not wipe it.

**Known limits.**
- Tier unlocks and quest flags are client-asserted: career quests run on the player's own machine
  (`CareerQuestService.cs:117-125`), so the server can bound them but cannot prove them. The server stores
  a choice from a quest-unlocked tier, but its passive cache counts a choice only when the hero's level on
  the server opens the choice's tier (1, 10, 20; `CareerRegistry.IsTierAvailable`). `CareerPassiveService`
  asks `ICareerTierTrust` for each choice but the root; `CoopCareerTierTrust` says yes to every tier in
  single player and on a client, and on the server reads the hero's level through `ICareerSyncHeroAdapter`.
  A choice with no group is tier 0, which the server never counts. Every rebuild of the cache applies the
  filter, and `CareerCampaignBehavior.OnHeroLeveledUp` rebuilds it when a hero with a career levels up, so
  the passive starts to count at the level. A quest-unlocked choice therefore works on the player's own
  machine and stays in the save; only the server's share of its effect waits for the level. Coop runs XP
  gain only on the server (its `GainRawXpPatch` refuses it on a client), so the server's
  `HeroDeveloper.CheckLevel` raises `HeroLevelledUp` for a player's hero; not yet seen in game. Ability
  mutations still read the stored choices (`MutationService`), but abilities run in missions, and no
  mission runs on the co-op server process.
- Eligibility for the hero's culture is logged, not enforced: a possessed hero can carry another culture
  than the one picked.
- The level check is strict: a choice taken right after a level-up that has not reached the server yet is
  refused and set back (logged).
- A guest hero's death clears its career on the server: `CareerCampaignBehavior.OnHeroKilled` skips only
  `Hero.MainHero`, which on the server is nobody's, and the clear is passed on to every player.
- The server's passive cache now holds every player's career, so server-side models that read career
  passives (party healing, troop survival) apply them to players' parties. Intended; owed an in-game check.
- Transitions are client-asserted: the server checks the career a report shows, never the step from
  the copy it holds. So it does not see a fork pick refunded after the visit it was taken in
  (`CareerChoiceRules.CanRefund`, lock on leave), nor whether the gold for a retrain or for leaving a
  career that holds a fork pick was paid (`CareerSwitchService.GetSwitchCost`, `SwitchCareer`). The guest's
  own client refuses the paid switch and the retrain (`{=taom_career_coop_gold_off}`, the
  `CareerSwitchDialogueBehavior` row above); a modified client could still report the result.
- A client without TAOM.CoopCompat keeps the old behaviour: its career stays on its own PC.
- A server-side change to a player's career (today only the death clear above) is stamped with the last
  report's sequence. If the player's client has a newer report in flight, the client drops the broadcast
  and the server then stores that report whole, so the server's change is overwritten. No server-side
  writer for a living player's career exists yet; one added later needs a merge or a version check.
- A change made in the last frame before the session ends is not sent (`CareerSyncClient.Flush` clears the
  mark before `Send` finds no session), so the server's older copy wins at the next join.
- Trust model, by decision (2026-11-18, tiers revised 2026-11-22): the client-asserted transitions above
  stay. Co-op players share a session by invitation, and a modified client can already cheat in other
  ways. For tiers the server applies no passive it cannot derive from the level (the filter above); a server
  check of quest-earned tiers would need the career quests to run on the server, and would become a second
  way for `CoopCareerTierTrust` to say yes.
- A career update reaches a client on this build only from the server: another player in the same
  mission cannot forge one over Coop's P2P link or relay, because each server message carries the
  client's session token ([coop-compat.md](coop-compat.md), "Session token"). A client on a protocol 1
  build has no such check.

**Configuration.** TAOM's settings, Co-op, "Sync careers for co-op players" (`CoopCareerSync`, default
on), read through `CoopSettingsProvider` in the co-op server process for each report. A dedicated server
takes it from `taom-server-settings.json`, which `ServerSettingsSource` reads once per process, so a
change there needs a server restart ([server settings](server-settings.md)). It is in the settings
fingerprint: it changes what the server stores and sends.

**Tests.** `CareerDataServiceTests` (event and apply), `CareerSyncRulesTests` (each refusal, a real
shipped career taken to its limit), `CareerSyncHostTests`, `CareerSyncClientTests` (one report per
action, stale answers dropped), `CareerSyncWiringTests`, `CoopSettingsProviderTests`.

## Lords' Ladder for co-op players

The lord's gear ladder ([armour-acquisition.md](armour-acquisition.md), #693) keeps each hero's rungs
in `ArmourAcquisitionState` (`LadderClaimed` and `LadderReady`, one bit per `LadderSlot`, keyed by hero
StringId), saved by the co-op server under `_taom_armourAcquisition`. A player's own copy is the one
from the join save and goes stale, and in a session every human is a client, the hosting player too,
so the server runs the ladder for its players through guest trade (#1329).

**State.** A guest's armoury request (`ArmouryBalance`, and the two ladder actions) gets a
`GuestLadderView` in `GuestTradeReply.Ladder`: the current rung's slot, whether it is done, whether
this armoury's level on the server reaches the lord level, the lord's material with how many the rung
needs and the party carries, and, for a done rung, at most 64 pieces it awards. `GuestTradeShops.Ladder`
builds TAOM's own `LordsLadderService` with the guest hero's `ArmouryPlayerAdapter.ForHero`, the
`GuestTradeShops.Armoury` shape. With the switch off the server builds no ladder at all, and a failure
while it reads the rung logs and sends none, so the answer to the request itself never changes.

**Actions.** `GuestTradeAction.LadderHandIn` (5) and `LadderClaim` (6) name the slot the guest saw
(`Subject`, read with `LadderSlotRules.TryParse`, never a number) and, for a claim, the piece (`Target`).
They take the armoury path of `GuestTradeHost`: the hero comes from the sender's connection, and the
free-leader, same-town, out-of-battle and armoury checks apply as for an upgrade. `GuestLadderDesk` then
checks what the armoury window checks for a local player, because `LordsLadderService.HandIn` does not
check the town and `Claim` not the armoury level. The answer is a `GuestLadderOutcome` in `Status`:
`RungChanged` for another slot, a hand-in on a done rung or a claim on one not done; `NotEnough`;
`ArmouryLevel`; `NotAChoice`; `Off`; `NotDone` when every check passed but the materials could not be
taken or the piece not given (an item not loaded on the server). A v2.0.40 server answers both actions
`BadRequest` (`GuestTradeHost.IsWellFormed`); a guest sends them only after a reply carried a ladder,
which a v2.0.40 server never sends. The rung quests ("Take up the commission") are not offered to
guests: a career quest would run on the guest's PC only. A hand-in therefore completes no running rung
quest on the server, as the local window does; a guest has none there.

**Window.** `ArmouryPresenter.Show` lists a guest's ladder rows from the reply's view
(`GuestLadderRows.Plan`, `GuestLadderPresenter`): the claim of a done rung, enabled at a lord-level
armoury, or the hand-in of a rung that waits for materials, enabled when the party carries enough. The
claim list is the view's choices, named from the guest's own item data. The outcome comes back as one
message line; the server's sync of the party inventory shows the change. A local player's window is
unchanged (`LadderPresenter`).

**Finds.** On the server of a live session `GuestLadderFindBehavior` hands each `MapEventEnded` to
`GuestLadderFindService`. The winners come from the special resources' `SnapshotVictory`, which lists
the winning side's leaders only on the authority of a live session, once per hero, with the player
control from Coop's registry. For each co-op player's hero (`PlayerControl.Player`) the service
rolls TAOM's own `LordsLadderService.RollMaterialDrop` with no kills: the kills are counted on the
player's PC, and the server takes no count from a client, so a co-op player finds materials at the
base chance. `RollMaterialDrop` takes the hero and the culture as arguments and reads no player
adapter, so the registered service serves every hero. A winner marked as the local main hero is
rolled too: Coop's hideout finalize (`BattleFinalizeHandler.CreateHideoutFinalizeContext`) sets
`Game.PlayerTroop` to the hero of the first co-op player it finds on the attacking side, so the event
adapter marks that player as local. `LordsLadderBehavior` rolls only on `OnPlayerBattleEnd`
(`PlayerEncounter.DoApplyMapEventResults`): a co-op client raises it and skips it
(`ShouldDeferToHost`), and Coop's server applies a battle's results without raising it, so no hero
is rolled twice for one battle. A find is saved in
`ArmourAcquisitionState.PendingFinds` (`find|<heroId>`, 1 to 999 units; a v2.0.40 build skips the kind on
load) and given on a later hourly tick, once the hero leads a free party out of battle, as the hero's
culture's lord's material. A hero the server no longer has, a dead hero, a culture with no material and a
material that cannot be added drop the find with a warning; a hand-over that throws keeps the find
for a later hour and warns once. With the switch off nothing is rolled, and what was
already found is still given. Known limit: a party that retreated from a won battle may still roll,
since the winning side's list keeps it.

**Configuration.** TAOM's settings, Co-op, "Lords' Ladder for co-op players" (`CoopGuestLadder`,
default on), read through `IArmourAcquisitionSettingsProvider.CoopGuestLadderEnabled` in the co-op
server process for each armoury request and each battle's end, together with Armour Acquisition's own gate
(`GuestTradeShops.LadderOpen`). A dedicated server takes it from `taom-server-settings.json`, which
`ServerSettingsSource` reads once per process, so a change there needs a server restart
([server settings](server-settings.md)). It is in the settings fingerprint: it changes what the server
does to a player's party.

**Tests.** `GuestLadderHostTests` (view, each outcome, the switch, bad requests, the caps), `GuestLadderRowsTests`, `GuestLadderFindServiceTests`, `ArmourAcquisitionStateTests`,
`ArmourAcquisitionSettingsProviderTests`, `CoopSettingsProviderTests` (the group and the hint).

## Mission behaviors (#967 C7)

Every TAOM mission behavior has a co-op role in `CoopMissionRoles` (`Main/Features/CoopInterop/Missions/`), and
`CoopMissionRolePolicyTests` fails when a behavior that SubModule.cs or a feature module adds is missing from it.
This table is the reasoning; the table in code is the contract.

**The model.** No mission runs on the co-op authority process. Each client runs its own battle, spawns only the
troops it owns, and holds every other agent as a puppet (`Controller = None`) that co-op moves from packets. TAOM
asks no "am I the battle host" question: the host is elected after `Mission.AfterStart`, which is where TAOM adds
its behaviors, so an add-time host check has nothing to read, and no behavior needs one (the host API was removed
in the C7 follow-up). Hence two layers:

1. **At add time** (`CoopMissionRolePolicy.ShouldAdd(role, sessionActive)`, read once per mission): an `Unsafe`
   behavior is not added in a session. Nothing else is filtered here.
2. **Live inside the behavior** (`CoopMissionOwnership.IsOwnedHere(agent)`, the only member of
   `ICoopMissionAuthority` is `IsLocallyControlled(Agent?)`): ownership is read at the point of use and never
   cached across frames, because a host handoff moves authority mid-battle (`BattleAuthorityMigrator`). A behavior
   whose agents are owned by an invariant instead (an AI-controller gate, the player team) carries no check, and its
   table row names the invariant.

**How ownership is read** (`CoopMissionAuthority`, bound by reflection, compiled delegates, no `MethodInfo.Invoke`
per call). No session: owned, with no reflection and no engine read. A mission without a `CoopMissionController`
(a plain tournament, a custom battle): owned. Otherwise `INetworkAgentRegistry.TryGetAgentInfo` separates the
three states: registered here (owned), registered to another peer (a puppet), unregistered. An unregistered agent
follows co-op's own fallback in `BattleBlowInterceptPatch`: a human is owned when its engine controller is not
`None`; a mount follows its rider; a masterless mount is owned. The registry is resolved once per mission. **When a
read fails:** any failure to read the registry (a bind failure, a registry resolve that throws, a registry probe that
throws, or a missing probe or registry) falls back to the engine controller (`HasLiveController`); only an unexpected
throw caught in `IsLocallyControlled` answers owned. A bind failure warns once per process (the binding is a `Lazy`);
the other failures warn once per mission, and the latch is re-armed only after a mission's behavior list was read.

**Cost.** `IsOwnedHere` can run every frame for an agent: a creature tree is due every tick, because
`BehaviorTreeAgentComponent.TickOnMissionThread` compares `_rootEvaluationDelay / 1000` in integer math (10 / 1000
is 0) and `BehaviorTree.ShouldRunNextTick` is set by `HandleNotification` and never reset. A skipped (non-owner) tick
zeroes the cadence timer, which throttles only a tree whose delay is 1000 ms or more. Keep the check allocation-free.

**Never decide at build time.** Inside `OnAgentBuild` the registry has not heard of the agent yet, so it answers
"not local" for every agent: co-op registers puppets only after `SpawnAgent` returns. The engine controller is no
better there. A human's controller is already right at build, but `Agent.Build` fixes a non-humanoid's controller to
AI whatever the spawn asked for, so every mount reads "AI". Every check below runs on a tick or an event, after the
registry has the agent.

**Mounts.** "Controller `None` means puppet" holds for humans. An owned mount can read `None` for up to 2 seconds
during co-op's synthetic mount turn (`AgentMovementHandler.cs:1530-1533` sets the controller to `None`; the turn lasts
`SyntheticMountTurnDurationSeconds = 2f`, `:81`), so
no check may treat a mount's `None` as proof it is another peer's. The ownership read follows the rider for that
reason.

| Behavior | Role | What happens in a session |
|---|---|---|
| `ShaderPrecompilePlayerAgentGuard` | Unsafe | Not added. It exists only for the shader-precompile walk's own battle. |
| `SiegeDismountMissionBehavior` | Unsafe | Not added. Unsafe because `ISiegeDismountService.OnMissionStart` clears the main hero's `BattleEquipment` horse slot and deposits the horse into the party inventory, a write to shared campaign state from a peer. |
| `EnlistmentMeritMissionBehavior` | Unsafe | Not added. It scores the enlisted player's battle merit into this save's enlistment state, so a session scores no battle merit. |
| `FieldCommissionMissionLogic` | Unsafe | Not added. It already required `IsAuthority`, which is false on every peer that runs a mission, so a session runs no field commission logic. |
| `WeaponChoiceMissionBehavior` | Unsafe | Not added. It gives soldiers a wield order when cavalry rides at their formation; whether an order given on the owning peer reaches the other peers' copies of the soldier is not known (#1666). The favour half of Weapon Choice needs no behaviour: it runs in the stat pass for AI-controlled soldiers only, and a puppet has no AI controller. |
| `FellFoesMissionLogic` | Unsafe | Not added. Mike kept the stand-down on 2026-10-19 (`FellFoesWiringTests`); co-op has no "stopped fleeing" message, so a rally would not replicate. |
| `LostFootingMissionLogic` | Unsafe | Not added. It reuses Fell Foes' gate (`LostFootingModule`). |
| `StagedSiegeMissionBehavior` | Unsafe | Not added. A staged siege moves flags, gates, a defender detachment and the reinforcement timer, none of which replicate to the other peers; the behavior also arms only on a non-client wall assault. |
| `SiegeGateLinkMissionBehavior` | Unsafe | Not added ([Siege gate link](siege-gate-link.md)). It gives AI soldiers scripted positions and a gate target. Only the battle host may order them, and TAOM's agent-ownership probe does not name the battle host. The engine's client and replay check alone does not cover a co-op guest. A verified battle-host binding and a replicated order remain owed. |
| `TrainingWavesMissionLogic` | Unsafe | Not added ([Training Waves](training-waves.md)). A wave run spawns the player's body and a team of fighters on the peer that runs it, and moves the player's gold and the town's coffers through the stake, the payout and the forfeit; none of that replicates. The offer is also closed in a session by `CoopSessionPolicy.IsSinglePlayerAuthority`, so the logic would have no run to drive. |
| `CultureDoctrineMissionLogic` | Local | Added everywhere, no check. Tactics move only AI-controlled agents, and on a guest the host's AI teams are puppets (`Controller` `None`), so a tactic has no agent of the host's to move there. The per-unit riding and firing orders it sets (`Formation.RidingOrder`, `FiringOrder`) only set values. Not checked in game: see the owed list. |
| `BehaviorTreeMissionLogic` | AgentOwner | The tree seam: `BehaviorTreeAgentComponent.TickOnMissionThread` skips `RunTree` when the agent is not owned, and restarts its cadence, which throttles only a tree whose delay is 1000 ms or more (see Cost above). Every row below marked "tree seam" is covered by it. |
| `AdvancedCombatBehavior` | AgentOwner | `BoneCheck` drops a hit whose attacker is not owned (a bite or slam in flight across an ownership change) and ends the check. |
| `WargMissionBehavior` | AgentOwner | Tree seam; `OnWargDied` acts only when the rider is owned. The other tree listeners (`WargTryToGoRage`, `OnSpiderDied`) only write a blackboard or log, so `NotifyAll` stays ungated. |
| `SpiderMissionBehavior`, `WarRamMissionBehavior`, `ElkMissionBehavior`, `AnimaliaMissionBehavior`, `TrollBruteForceMissionBehavior` | AgentOwner | Tree seam. |
| `DwarfAttacksMissionBehavior` | AgentOwner | Runs its own trees (no agent component, so the race-ability tree keeps its slot); `DwarfTreeHost` applies the same `CoopMissionOwnership.IsOwnedHere` gate as the tree seam. |
| `TrollSkillsMissionLogic` | AgentOwner | Runs the stomp, the troll skills and Troll Strikes' block follow-through only for trolls this peer owns (`CoopMissionOwnership.IsOwnedHere` in `TrollSkillRunner` and `TrollFollowThroughRunner`). |
| `ElephantMissionBehavior` | AgentOwner | Tree seam; the howdah crew spawns only when the mahout is owned (`HowdahCrewSpawner.SpawnQueued`), so the owner's peer adds the crew once and co-op replicates it. |
| `MumakilMissionBehavior` | AgentOwner | Tree seam; the platform crew spawns only when the rider is owned (`MumakilCrewSpawner.SpawnQueued`). |
| `CreatureBanditMissionBehavior` | AgentOwner | Tree seam. The routed-removal backstop has no ownership check, by an invariant: a puppet's origin has no troop supplier, so `CoopAgentOrigin.SetRouted` latches nothing and does nothing (`CoopAgentOrigin.cs:139-147`; the puppet origin is built at `PuppetSpawner.cs:439`). Co-op never replicates creature bandits either, because `SpawnMonster` bypasses `SpawnAgent`. Pinned: `CreatureBanditBackstop_StaysUngated`. |
| `MixedFormationsMissionBehavior` | AgentOwner | Player team only, so owned by an invariant: co-op keeps other owners' puppets off `PlayerTeam` (`PuppetSpawner.cs:1031-1054`). No check. |
| `SmartCavalryAIMissionBehavior` | AgentOwner | Player team only, the same invariant (`PuppetSpawner.cs:1031-1054`), so `ApplyCollisionAvoidance` has no check. Pinned for both rows by `PlayerTeamBehaviors_StayUngated`: they read only `Mission.Current?.PlayerTeam` and contain no `CoopMission` call. |
| `BannerBearerAssignmentMissionLogic` | AgentOwner | No check, by an invariant: vanilla promotes a bearer only through `CanAgentBecomeBannerBearer`, which needs `IsAIControlled`, and a puppet is not AI-controlled. Pinned: `TaomBattleBannerBearersModel.CanAgentBecomeBannerBearer` calls the base first in both branches (the TAOM race and formation gates only narrow it). |
| `DreadAuraMissionLogic` | AgentOwner | No check, by an invariant: `DreadAgentGate.CanAffect` needs `IsAIControlled` and a `CommonAIComponent`, which a puppet lacks (co-op builds a human puppet with `Controller` `None`, and `AgentCommonAILogic` removes the component when the controller leaves AI). Pinned: `DreadAgentGate_CanAffect_RequiresAnAIController`. |
| `SignatureStrikesMissionLogic` | AgentOwner | `OnMeleeHit` and `SignatureStrikeRunner.Run` need an owned attacker. The fear drain goes through `DreadAgentGate`, the same AI-controller invariant, so it frightens no puppet. The ring's blow on a puppet reaches the victim's owner through co-op's own victim-side routing. |
| `CareerPerkMissionBehavior` | AgentOwner | `MissionAbilityExecutionContext.ApplyAoeBuff` buffs only owned allies (a live check). `HealCaster` (#1747) heals the caster only when this peer owns it; whether that `Agent.Health` write reaches the other peers is UNVERIFIED, as for `TroopRoleHitLogic` below. The morale burst has none, by the same AI-controller invariant: it reads the ally's `CommonAIComponent`, which a human puppet lacks (puppet mounts are AI at build and keep the component until co-op sets them `None`, so the burst on a horse is inert). |
| `CreatureSiegeRoleMissionBehavior` | AgentOwner | Already safe: it excludes ladder faces only for `agent.IsAIControlled`, and a puppet is `Controller None`. Pinned. Caveat: an owned mount reads `None` for up to 2 s during co-op's synthetic mount turn (see Mounts above), and a non-AI agent releases its role (`RoleReason.NotAIControlled`), so a mount may drop its siege role for that window (not checked in game). |
| `HeroAurasMissionLogic` | AgentOwner | `HeroAuraPulse.Run` stamps only allies for which `CoopMissionOwnership.IsOwnedHere` holds, as the career area buff does, so each peer gives the aura to its own soldiers near any hero it can see. The morale top-up also needs `IsAIControlled`, which a puppet lacks. |
| `TroopRolesMissionLogic` | AgentOwner | Since #1719 its tick also gives the wheel blows of chariots: each peer sweeps every cart it sees and floors only the men it owns (`EffectVictims.CanAffect`, asked at the roll and again at the blow), so a man is floored by his owner alone; a co-op run is owed. Otherwise Troop Roles (#1649) is Local in everything but its rally aura, which `AuraPulse` applies from the mission tick: each pulse lifts the morale of the allied soldiers near a source, whoever owns the source. No ownership check, by the Dread Aura's invariant: the write goes only to a soldier that passes `DreadAgentGate.CanAffect`, which needs `IsAIControlled` and a `CommonAIComponent`, and a co-op puppet has neither (a human puppet has `Controller` `None`, and `AgentCommonAILogic` removes the component when the controller leaves AI). So each peer rallies its own soldiers near any source it can see, and a soldier another peer owns is left to his owner. A routing soldier (`IsPanicked`) is skipped. Since #1652 slice 7 the same pulse also writes timed boosts for melee, charge and stamina recovery to the live humans it reaches, owned here or not: a boost changes no agent state, it is read by the damage and stamina hooks of this peer, so it needs no ownership check. The damage and stamina traits act in the shared models and are deterministic from data. Nothing is synced: both peers need the same `EnableTroopRoles` value, which the settings fingerprint covers. Pinned: `CoopRole_IsAgentOwner_ByTheAiControllerInvariant`, `DreadAgentGate_CanAffect_RequiresAnAIController`. Since #1652 slice 8 a weapon's bane is one more factor in the shared damage models, deterministic from data and the item, so it needs no ownership check and, like the other damage traits, both peers need the same data. The shieldbearer's wall rule (#1690 slice 4) reads the formation's arrangement on the peer that computes the blow: if that peer's copy of the formation has another arrangement, the blow gets no 25 percent (UNVERIFIED in a co-op run). The steady block (`holdBlock`, #1727) reads the defender's arrangement the same way: a guest's Shield Wall must also stand on the host's copy, or the host's soldiers break it (UNVERIFIED in a co-op run). The module also adds `TroopRoleHitLogic` (next row). When the gate opens, `TroopRoleHooks.RefreshMarksmen` asks for one stat update of every live human with the marksman trait, puppets included, and since #1680 it reads the native missile range before and after for the range check line. Since 2026-12-04 the mission tick also reads longbowmen built after the gate, one a frame until one soldier's range has grown (`RangeProbeRunner`: one stat update without his range percent, then the same `Refresh`), puppets included. No ownership check: the second update computes the same values from the same data that each peer's engine computes at spawn, the values without the range percent last only between the two updates of one call, and the range read writes nothing. UNVERIFIED in a co-op run. The morale drift and the chieftain pass of #1652 slices 5 and 6 (`SwayRunner`) write morale through the same `DreadAgentGate.CanAffect` gate, so each peer moves only its own AI soldiers. The scaling of the per-death morale loss and gain in the two morale models changes only the size of the engine's own write on the peer that makes it, and hold nerve (`CanPanicDueToMorale`) is a read. Which peer computes a blow, and so applies the bane, the set spear and the poison, is UNVERIFIED: no co-op run was made. Since #1690 slice 5 `TroopRoleRuntime.Warm(Agent)` also fills a table of the men a career leads, from this peer's own career book (career sync relays each player's career to every peer), at each spawn on the main thread; a puppet's party is known at his spawn. Where Coop falls back to another party of the side (`PuppetSpawner.cs`), that soldier may have a wrong share or none for that battle. UNVERIFIED in co-op: whether a guest's career has reached each peer before the first spawn (a late one means no share for the men who spawned before it). |
| `TroopRoleHitLogic` | AgentOwner | Troop Roles' poisoned missiles (#1652 slice 9) and blades (#1720), since #1720 in the same store as the other role effects. Its `OnScoreHit` runs on a thread native chooses and only posts a poisoning hit into the runtime's inbox: it writes no agent. A spider's bite is posted by the peer that owns the spider, so whether it poisons another peer's man is UNVERIFIED. The payment on the main thread lowers a health only for a man that passes `EffectVictims.CanAffect`: the occupant of his slot who is this peer's own player, or a soldier with an AI controller and a morale component (`DreadAgentGate.CanAffect`), which a puppet lacks. So each peer poisons the soldiers it owns and, since #1719, its own player, and a hit posted for a puppet, another peer's player included, is dropped when the main thread reads it. Whether a health written through `Agent.Health` reaches the other peers is UNVERIFIED: `SyncHealthToClients` runs only under `GameNetwork.IsServerOrRecorder`, and the Coop sources (`Missions/`, `GameInterface/`, read 2026-11-29) have no patch on `Agent.Health` or `OnAgentHealthChanged`, while the damage router forwards blows to the owner. A co-op run must check the owner's soldier, the puppet on the other peer, and that the death by the next blow is mirrored. Pinned: `TheRunner_LowersHealthOnlyThroughTheSetter_AndGatesEveryVictim`, `TheHitLogic_IsAMissionLogic_ThatOnlyHandsTheHitToTheHook`. Since #1690 the same callback also posts a melee hit of a troop with a `bleed` or `sunder` row into that inbox, and since #1719 piercing melee hits and wounding missiles of a troop with `puncture` post into the same bleed stack. The runner's victim gate is the same plus an enemy side, so each peer bleeds and dents the soldiers it owns and its own player (whose wound it scales by his own damage setting), and a hit on a puppet is dropped. The owed two-player session has to look at a player who is hit by the other peer's men. A dent is read by the peer that computes the blow: a blow that a peer computes on another peer's soldier meets his full armour, so a dent counts only for the blows that his owner computes (UNVERIFIED in co-op, as the poison's health is). Slice 2 of #1690 posts missile hits of a `suppress` row and melee hits of a `demoralize` row into the same inbox and takes morale through `Agent.ChangeMorale` behind the same victim gate, so each peer shakes only its own AI soldiers; since #1719 the Shield Wall check that shuts out missile `suppress` is asked on the main thread of the peer that owns the victim behind the same gate (UNVERIFIED in co-op). The slow of slice 3 takes a mount only behind its rider's gate, and the peer that owns the rider asks the stat update of his mount; whether another peer's copy of the mount then rides slower too is UNVERIFIED. Unsteadied (#1719) is one more member of the same posted hit: the peer that owns the victim draws the roll, takes the morale and keeps the state, and the same peer computes that man's later blows and fears; that a charge of another peer's rider reaches it with the rider on its mount is UNVERIFIED (`charged` with `rolls=` above 0 on the victim's peer settles it). The stun is one more answer of the shared `DecideAgentKnockedDownByBlow`, rolled by the peer that computes the blow, as the charge knockdown. Pinned: `TheRunner_LowersHealthOnlyThroughTheSetter_AndGatesEveryVictim`. The career innate of #1690 slice 5 changes only which effects a hit posts, not who pays: the peer that owns the victim still decides, so a hit must not be paid twice. Owed: one session with two players. |
| `HeroAbilitiesMissionLogic` | AgentOwner | `HeroAbilityHost.RunAll` casts only for a hero for which `CoopMissionOwnership.IsOwnedHere` holds, and `HeroAbilityCaster` buffs only owned allies of the hero's own team (a live check). The enemy shock goes through `MoraleShock` and `DreadAgentGate` (the AI-controller invariant), so it frightens no puppet ([hero-abilities.md](hero-abilities.md)). |
| `StaminaMissionLogic` | AgentOwner | `StaminaTicker.Visit` asks `CoopMissionOwnership.IsOwnedHere` for each soldier on every pass, before it publishes a band, adds the AI input component or claims the AI input callback; a soldier another peer owns reads Fresh, so anything stamina took from him is given back on that pass. `taom.set_stamina` skips soldiers this peer does not own. The player strip acts only on a soldier the ticker put on the player lock path. Nothing is synced: each peer tires its own soldiers, so both peers need the same `EnableStamina` value, which the settings fingerprint covers. |
| `DeadTargetResetMissionBehavior` | AgentOwner | No check, by an invariant: it resets only agents with `IsAIControlled`, and a puppet is `Controller None` (the same AI-controller invariant as `CreatureSiegeRoleMissionBehavior`). Pinned by `DeadTargetResetWiringTests`. |
| `AutonomousMovementPlayerController`, `SiegePropDiagnosticsMissionBehavior`, `MissionPerfHeartbeatBehavior`, `MissionTickProfilerBehavior`, `BattleActionBarMissionView`, `MissionDiagnosticBehavior`, `CrashReportDevTriggerMissionBehavior`, `AnimMemoryProbeMissionBehavior`, `SkeletonBufferWatchMissionBehavior`, `CreatureBanditDiagnosticsBehavior` | Local | This peer's own view, log or diagnostics. Unchanged. |
| `SeatView`, `SeatBannersView` | Local | The Seat of Seeing's camera and company standards overlay ([seat-of-seeing.md](seat-of-seeing.md)): one peer's own screen, built by the engine as a `[DefaultView]` in TAOM.Client. It moves this peer's camera and gates this peer's hero controller, and writes no campaign or battle state; the lift of the third-person view with the order panel (`SeatRiseWithPanel`) writes only this peer's camera target offset. In a session the policy (`SeatMissionPolicy`) gives the camera and the orders its kind allows, never the hero hand-off or mission time, so a `FightOn` hand-off never runs there. A session is the engine's network session or a live co-op session, host or client (`SeatMissionClassifier.InNetworkSession`): the engine's flag alone reads false in a co-op battle. A dedicated server builds no screen, so core's null screen adapter stays. |
| `MarshalView` | Local | Marshal's Word's orders view ([marshals-word.md](marshals-word.md)): one peer's own screen, built by the engine as a `[DefaultView]` in TAOM.Client. It reads this peer's keys, draws this peer's flags and, while live, queues orders of this peer's own player controller and re-issues them on the team's master controller. It is off whenever a network session is active, the engine's or a co-op one (`MayRun` takes the fact from `SeatMissionClassifier.ReadFacts`, which ORs in `ICoopSessionProvider.IsSessionActive`), so it never runs in a session and writes no campaign state. A dedicated server builds no screen. |
| `CompanyMarksView` | Local | The role and effect marks of each company (#1722, [battle-hud-look.md](battle-hud-look.md)): one peer's own screen, built by the engine as a `[DefaultView]` in TAOM.Client. It counts the men of the formations this peer sees and writes nothing but its own view models. |
| `BattleCheatMenuView` | Local | The battle cheat menu's key ([cheat-menu.md](cheat-menu.md)): one peer's own screen, built by the engine as a `[DefaultView]` in TAOM.Client. It reads this peer's key only while Enable Cheat Menu is on and `CoopSessionPolicy.IsSinglePlayerAuthority` holds (`BattleCheatOpener.TryOpenOnKey`), so in a co-op session it reads nothing and runs no cheat. Its tick also keeps god mode (`BattleCheatService.TickGodMode`), which is a no-op in a session: god mode can only be turned on in single player, and the tick turns it off when single player no longer holds. A dedicated server builds no screen. |
| `MountDespawnMissionBehavior`, `BattleCorpseMissionBehavior`, `AnimVarietyMissionBehavior`, `GaitVarietyMissionBehavior` | Local | Presentation on this peer's own agents (a dead mount fades on each peer). Unchanged. |
| `LightenTheHostMissionBehavior` | Local | Presentation on this peer's own graphics options ([lighten-the-host.md](lighten-the-host.md)): lowers six graphics options for a big field battle and restores them on teardown or the next main menu. `LightenTheHostMissionGate` stands down whenever `GameNetwork.IsSessionActive` is true or `CoopSessionPolicy.IsSinglePlayerAuthority` is false, so a co-op session or dedicated server never lightens or writes options. |
| `OrcBattleVoiceMissionBehavior` | Local | Sets the battle voice on the visuals of each orc this peer spawns or re-equips ([orc-battle-voice.md](orc-battle-voice.md)): sound on this peer only, no campaign or battle state. The pitch comes from `BodyPropertiesSeed`. It is not kept across peers: Coop builds puppets with `new AgentBuildData(character)`, which sets `AgentEquipmentSeed` to 0, so client orcs all get the lowest pitch. An agent without `AgentVisuals` is skipped. Server safety comes from the ADR-013 gate (no TAOM feature behaviors run on a dedicated server), not from that check. |
| `EnlistmentBattleRoleMissionBehavior`, `EnlistmentBattleFormationMissionBehavior` | Local | They shape this peer's own player slot. Unchanged. |
| `HeroKillCounterMissionLogic` | Local | The consumer is already gated (`LordsLadderBehavior` defers to the host). |
| `BattleLoadPhaseBehavior`, `CustomBattleTeamFixBehavior`, `HostReviewMissionLogic` | Local | Added outside `AddTaomBehavior`; loading, custom battle and host review missions have no co-op controller. |

**Tests and pins.**

| Test class | What it holds |
|---|---|
| `CoopMissionRolePolicyTests` | The truth table, table coverage, `Table_UnsafeSet_IsExactlyTheTenDroppedInASession`, `Table_CultureDoctrine_IsLocalAndNotGated`. |
| `CoopMissionAuthorityTests` | The bind, the three registry states, the mount-to-rider rule, the per-mission resolve, live answers, `Decide_CleanBind_LogsNoWarning`, and the failure paths: `Decide_TypeFinderThrows_FallsBackToControllerAndWarnsOnce`, `Decide_RegistryMemberRenamed_FallsBackToControllerAndWarnsOnce`, registry resolve throws, rider probe throws, a null agent in a session, a registry that throws in two missions (two warnings), and `LinkFor_BehaviorEnumerationAlwaysThrows_DoesNotReArmTheWarning`. |
| `CoopMissionOwnershipTests` | The static face, including a resolver that returns null. |
| `CoopMissionBindingTests` | Loads the installed Coop DLLs (skipped when absent) and asserts the members `CoopMissionAuthority` binds still exist with the shapes it expects, plus the two `CoopSessionProvider` members. |
| `CoopSessionProviderCompiledProbeTests` | The compiled probe answers equal the reflection answers on a fake or no-Coop host. |
| `CoopMissionSeamPinTests` | Each remaining check sits before the action it guards (comments stripped); the `IsLocallyControlled` source has no `() => mission`. |
| Invariant pins | `DreadAgentGate_CanAffect_RequiresAnAIController`, `CreatureBanditBackstop_StaysUngated`, `PlayerTeamBehaviors_StayUngated`, `BannerBearers_StayUngated_BecauseThePromotionModelCallsBaseFirst` (`TaomBattleBannerBearersModel.CanAgentBecomeBannerBearer` calls the base first in both branches), and the pin that `SubModule.cs` resolves `SpecialResourceEarningService` once per campaign. |

The tests for the checks removed in the C7 follow-up (`DreadPulse_DrainsOnlyOwnedTargets`,
`RaceAbilityFear_FrightensOnlyOwnedVictims`, `SmartCavalryAvoidance_SteersOnlyOwnedRiders`,
`BannerBearers_TryAssignBanner_SkipsAFormationThisPeerDoesNotOwn`, `CreatureBanditBackstop_NeverRoutsAPuppet`) are gone
with them.

**Known limits.** The `SubModule.cs` add-time filter is the one edit outside these files. Morale is not replicated by
co-op, so a puppet's morale is whatever its own peer computes. An effect an event starts (a signature strike, a hero
ability's fear shock) reaches only the troops of the peer that ran it; the dread aura is the exception, because every peer
pulses it over its own AI troops.

After a battle-host migration, the new host adopts replicated elephant and mumakil crew as AI with no seat link. The
crew are spawned and seated only on the owning peer (`HowdahCrewSpawner`, `MumakilCrewSpawner`), co-op's spawn message
(`NetworkSpawnBattleAgents`) carries no seat identity, and adoption (`BattleAuthorityMigrator`) converts the crew to AI.
The fix needs a seat relay (#967 C3). Before C7 every peer spawned its own crew.

**Owed by #967 C7 (in-game checks):**

1. One `[CoopMission] skipped` line per Unsafe behavior: eight in an ordinary battle, nine only when the shader guard
   claims the mission.
2. Creature trees (host-owned creatures, idle non-owner copies, adopted creatures after a handoff) act only on owned
   creatures: a host-owned creature attacks once on a guest.
3. No banner churn, and banners present in a two-guest battle.
4. Dread, hero-ability and signature morale lands only on the peer's own troops.
5. Career buffs reach only the peer's own troops.
6. CultureDoctrine host tactics do not move the guests' puppets.
7. Siege dismount is absent in a session.
8. Dead mounts fade on both peers.
9. A guest's signature strike frightens no host AI.
10. Howdah and mumakil crews stand on the deck for puppets, once, on every peer.
11. After a battle-host migration, the adopted elephant and mumakil crew: expect them off their seats (see Known limits).

## Battles between players (#1139)

Coop lets two players fight each other in a field battle. Its encounter handler opens one when both
sides are players (`ConversationRequestHandler.cs:314-317` on Coop `bannerlord-1.5.x` e9906952a) and
refuses one while either player is in a siege. Coop's `doc/PlayerEncounterSync.md` section 6.4 still
calls this "future"; the code is past it. In towns, villages and castle courtyards no blow to or from
another player's agent lands (`LocationPvpBlockPatch`).

**The battle.** The mission model above needs no change. Each peer owns its own troops, and the other
player's troops are puppets on the enemy team, so the player-team and AI-controller invariants hold
when the players are enemies. Two limits follow from it:

- Fear from a hero ability's shock or a signature strike reaches only the troops of the peer that ran
  it, so it never frightens the other player's troops. The dread aura is the exception, because every
  peer pulses it over its own AI troops.
- `DreadAuraAffectsPlayerTroops` is read on each peer for its own troops, so a player who turns it off
  is immune to the other player's dread.

**The defeat.** Coop's server takes a defeated player hero prisoner itself
(`PlayerStartCaptivityPatches.CaptureDefeatedPlayerHeroes`, which calls `TakePrisonerAction.Apply`),
whoever beat him, a player or the AI. Both [Uncapturable Heroes](uncapturable-heroes.md) seams ask
`IPlayerControlQuery.OfHero` and leave a player's hero, or one whose status is `Unknown`, to vanilla
and Coop. Before #1139 they compared with `Hero.MainHero`, which on the server is the server's own
hero. A player who is Sauron or a Nazgûl was then made a fugitive, so Coop's captivity flow ran only
half, and `MakeHeroFugitiveAction` destroys a party its fugitive leads. A co-op mod TAOM cannot see
(BannerlordTogether, or a failed Coop bind) still gets the `Hero.MainHero` comparison.

**Who can fight.** Any two players in different factions. The war veto ([diplomacy](diplomacy.md),
`WarOfTheRingService.GetWarVeto`) runs on the server, where `ShouldDeferToHost` is false, so a war
declared through `DeclareWarAction` (a kingdom decision, for example) stays refused between permanent
allies, and between two lore kingdoms of the same side before `WarEnded`. It does not stop a battle
between players: Coop's hostile demand calls `DeclareWarAction.ApplyByPlayerHostility`, which TAOM may
refuse, then sets the war stance itself (`VillageHostileFactionStanceHelper.ApplyWarStance`, from
`PlayerPartyHostileEncounterService.DeclareWar`) and starts the battle. That war raises no
`OnWarDeclared`. A clan outside any kingdom is never vetoed: the prefix passes a faction that is not a
kingdom to vanilla (`DeclareWarAction_ApplyInternal_Patch.cs:41-42`). UNVERIFIED: whether
`EndWarsForbiddenByPhase` later ends such a war.

In-game checks owed: the list on #1139.

## Client-side object creation

[Source-verified, runtime-unconfirmed] Constructing any `MBObjectBase` on a client inside
`CampaignState` throws: `MBObjectBasePatches` prefixes the `StringId` **setter** and returns `false`
when the sync policy disallows the write, so `CreateObject<T>` leaves `StringId` null and
`MBObjectManager.cs:215` calls `Dictionary<string,T>.TryGetValue(null, …)` → `ArgumentNullException`.
Full chain in the internals doc. **Not TAOM-specific** — any mod creating an `MBObjectBase` on a
client hits it. TAOM's known paths in are gated; the creature spawners were one more, found at runtime on a
dedicated server client (#1084: `MobileParty.CreateParty` reached `WarPartyComponent.OnInitialize`, which calls
`Clan.OnWarPartyAdded`, and threw a caught `NullReferenceException`).

## Client-reachable entry points the gate later blocks

These share one shape, and it is the **opposite** of the divergence the gates were built for. The
gate correctly stops a client mutating shared state — but the *entry point* is still
client-reachable, so a client can start something it can never finish, and pay for it. Nobody
desyncs; the client just quietly gets nothing.

| Area | What a client could do | What it never got | Status |
|---|---|---|---|
| Messengers | Pay `MessengerGoldCost` and enqueue a `PendingMessenger` | Hourly processing is authority-only, so it never advanced or arrived — gold simply lost | **Fixed 2026-08-01** — the send refuses on a non-authority peer and logs `[Messengers][coop] send refused on non-authority peer — delivery is host-side` |
| Elite emissary | Pay special resources for an elite troop | The troop landed in a client-side roster the next resync overwrote: pay real, get phantom | **Fixed 2026-08-03**: `ExecutePurchase` refuses before charging when `ShouldDeferToHost`. **Since 2026-11-15 (#1329)**, with `TAOM.CoopCompat` the guest's purchase runs on the host instead |
| Siege defence | Be prompted, accept, and be tracked | Reward tick is authority-only | Partly addressed by `_locallyClaimed`; the prompt/accept path still needs an owner check |
| Career quests | Be offered and accept | The engine rewards (an item, renown, influence) on completion: the host owns the hero | Offer **fixed 2026-08-01** (the dedup scan filters by owner); engine rewards **switched off for guests 2026-11-06 (#1091)**, career-data rewards still apply |
| Field camp | Press the camp button and establish a camp through the local camp service | A camp the host knows about: the camp book is this peer's own TAOM `SyncData` | **Switched off for guests 2026-10-21 (#966)**: the button hides and `ExecuteOpenCampMenu` refuses |
| Enlistment | Be offered and take enlistment | Per-player service: `EnlistmentPlayerActionService.cs:96` is host-only, and on a server the host is the placeholder hero | **Switched off for guests 2026-10-21 (#966)**: the offer is hidden |
| Supply orders | Order supplies in a town | A caravan the server has, and the gold moved | **Switched off for guests and the human host 2026-11-06 (#1086)**: the option shows disabled |
| Refuge menu | Click a refuge on the map | Upgrade gold, a dismantle that destroys the party and moves the warden | **Switched off for guests and the human host 2026-11-06 (#1086)**: vanilla's meeting runs instead |
| Player alliance | Propose an alliance to a ruler | An alliance on the server | **Switched off for guests and the human host 2026-11-06 (#1086)**: the line is hidden |
| Career switch and retrain | Pay gold to switch or retrain | Gold the host owns | **Switched off for guests and the human host 2026-11-06 (#1086)**: the paid change is refused with a message; a free switch still goes through |
| Tournament prize and skill | Pick a prize and a skill at Join, then win | The town's prize, and skill XP the host owns | **Switched off for guests and the human host 2026-11-06 (#1086)**: Join runs vanilla's way, with no TAOM skill XP |

**Inside TAOM.dll both fixes decline rather than forward.** Granting either authoritatively needs a
message across the co-op layer, and TAOM.dll names no Coop type. The separate `TAOM.CoopCompat` module
can send one: since #1329 it forwards the emissary purchase and the armoury upgrade to the host
([coop-compat.md](coop-compat.md)). Without that module the decline stays.

The emissary decline shows the player `{=taom_emissary_coop_guest}` *"The emissary only deals with
the host of this campaign."* **That string is not yet localized** — it appears only at
`EliteEmissaryInquiryPresenter.cs`, in no localization XML, so `/localize` is owed for it.

**Do not simply ungate the messenger hourly body** if the send is ever re-opened: arrival calls
`target.ChangeState(...)` and `EnterSettlementAction.ApplyForCharacterOnly(...)`, which are
shared-state mutations, and `PendingMessenger` still has no owner field (`TargetHeroId`,
`DispatchTimeDays`, `Position`, `Arrived`) for processing to filter on.

**Also open — `CareerQuest` construction on a client [P1].** `new CareerQuest` on player acceptance
is client-side `MBObjectBase` construction during a live campaign: Coop's `MBObjectBasePatches`
prefixes the `StringId` setter and returns false when the sync policy disallows the write, and
`QuestManager.OnQuestStarted` then adds the object anyway. It does not go through
`MBObjectManager.CreateObject<T>`, so the exact `TryGetValue(null, …)` chain is not proven for this
path — but "per-player, therefore safe" is not a sufficient defence, and this needs a live session
to characterise. The existing try/catch around acceptance is containment, not correctness.

## What is NOT done

- **No MCM settings parity: reported, not yet exchanged.** TAOM ships **616** settings across
  four MCM classes (the 284 here counted `[SettingPropertyGroup]` lines alongside the properties;
  the split is 581 in `TaomSettings`, 21 in `BattleLoadDiagnosticsSettings`, 13 in
  `CrashReportSettings` and 1 in `BlowDiagnosticsSettings`).
  **387 are simulation-relevant**, traced to the feature that consumes each one and kept when that feature
  ships a GameModel, CampaignBehavior, MissionBehavior or Harmony patch; all 387 are in
  `TaomSettings`. The 229 excluded (including the Host Size Limit dropdown and the Dynamic Shadow Motion Fix toggle added 2026-12-03, the Marshal Paths of the Host toggle added 2026-11-28 and the Marshal stances toggle, Guard radius and Range arcs toggle added 2026-11-29; 67 counted 2026-09-22, plus the two Large Battles settings added 2026-11-28, plus the Marshal's Word Keep the Shape toggle added 2026-11-28, less the three Stall Watchdog settings removed 2026-11-12 with the load watchdog, less the Native Skin Fixes toggle removed with the feature 2026-10-05, the 38 Realm Borders settings added from 2026-09-30 to 2026-10-08, the Crash Report AfterStart dev trigger added 2026-10-01, the Battle Corpses advice toggle and button added 2026-10-01, and the thirteen Menus & Loading Screens settings added 2026-10-01, #704, and the three tick profiler settings added 2026-10-02, and the hitch probe toggle added 2026-10-02, and the Animation Clip Memory probe toggle added 2026-10-02, and the map profiler toggle added 2026-10-03, and the Load-Time Stamps toggle added 2026-10-03, and the Race Abilities war cry, message and debug-log toggles added 2026-10-04, and the Race Abilities glow toggle added 2026-10-04, and the Crash Report mission-start survival toggle added 2026-10-08, and the Crash Report skeleton buffer guard and watch toggles added 2026-10-08, and the Map Performance nameplate cull and map view release settings added 2026-10-08, and the War Chronicle announcements toggle added 2026-10-08, and the three Animation Variety settings and the swing alternative probe toggle added 2026-10-17, and the Hidden Hosts toggle added 2026-10-18, and the Fell Foes debug log toggle added 2026-10-19, the two Telchar's Mark settings added 2026-10-19, #875, the two Reeve's Ledger switches added 2026-10-19, #857, and the Lost Footing census toggle added 2026-10-20, #894, the Watch-Silver and Tidings of the Lists switches added 2026-10-21, #859, less the two Quick Actions "include equipped" toggles removed 2026-10-23, #925, and the Cardolan and Rhudaur realm colours added 2026-10-23, #978, and the Loremaster's Line switch added 2026-10-23, #877, and the Hearth Roll tint toggle added 2026-10-23, #906, and the six camp work, rest healing and start-in-camp settings added 2026-10-24, #860, and the Notable Services switch added 2026-10-24, #899, and the Harvest Road notices toggle added 2026-10-26, #912, and the Make Tools switch added 2026-10-26, #910, and the two Many Hammers switches added 2026-10-26, #911, and the Bandit Voices greetings toggle added 2026-10-26, #900, less the two Auto-Resolve Diagnostics toggles removed with the feature 2026-10-26, and the Inn Rounds switch and its two scales added 2026-10-26, #901, and the Prisoner Banners toggle added 2026-10-27, #902, and the Ered Luin realm colour added 2026-10-27, and the Warden's Tally switch added 2026-10-27, #903, and the Anduin Vale and Angáladh realm colours added 2026-10-28, and the Dorwinion and South Rhovanion realm colours added 2026-10-29, and the two Seat of Seeing settings added 2026-11-03, and the two Seat of Seeing pointer settings added 2026-11-04, and the three Marshal's Word settings added 2026-11-04 and the Outlines switch added with its stage M4, and the Hollow Square and Spacing Repair switches added with its stage M5 (the repair is read once at patch time and stays off whenever co-op is present, so no value of it reaches a co-op simulation), and the Throwers Throw First switch added 2026-11-05 (read only by a live session, which is off online), and the two Seat of Seeing settings for the hero's hand-off and the take of a soldier added 2026-11-04, and the Seat of Seeing rise setting added with its stage S7, and the Realms title styles toggle added 2026-11-11 (it renames parties and the conversation header only), and the Battle HUD Colours dropdown added 2026-11-12 (it recolours three rings of each player's own battle HUD), and the Hall Seats switch added 2026-11-13 (it decides which lords get an agent in the player's own lord's hall mission and writes no campaign state), and the Encounter Lines switch added 2026-11-13 (Patch149, conversation text only), the Offer Story Missions switch added 2026-11-13 (#1105; no story offer opens in a co-op session, so no value of it reaches a co-op simulation), the Crash Report bug report button and its next-start offer toggle added 2026-11-14 (a zip of logs and a main-menu notice), the Enable Cheat Menu switch added 2026-11-14 (every cheat refuses outside single player), and the five Screen Performance settings in `BattleLoadDiagnosticsSettings` added 2026-10-19, #851 to #854, and the Realm Name Size slider added 2026-11-16, #1380, and the IME guard switch added 2026-11-18, #1447, a local window setting, and the Show Stamina Bar switch added 2026-11-19, #1497, which draws or hides the player's own stamina bar, the two Battle Gear Loot settings added 2026-11-21, read only behind the single-player predicate, and the Co-op load order warning switch added 2026-11-17, which gates log lines and one notice to the joining player and is read by the co-op server only, and the Team Practice Fights switch added 2026-11-22, #1528, which no co-op session reads, and the Wave Fights at the Training Grounds switch added 2026-11-22, #1529, which only gates a player's click, every write being behind the single-player predicate, and the Wanderers Stay On Their Side switch added 2026-11-26, read only behind the single-player predicate, and the Seat of Seeing Edge scroll switch and Pan speed slider added 2026-11-26, which change only how fast this player's own free camera flies, and the Seat of Seeing Command with the mouse switch added 2026-11-27, which changes only which mouse buttons this player's own Seat reads and is live only with no network session, and the Seat of Seeing Company cards switch added 2026-11-28, which draws a strip from reads of this player's own companies and never runs in a network session, and the Seat of Seeing Time buttons switch added 2026-11-28, which shows three buttons on this player's own screen that press the time keys, which the Seat denies in a network session, and the Marshal's Word Hover Outline switch added 2026-11-29, which paints only this player's own outline and is live only in a single-player battle, and the eight Lighten the Host settings (seven added 2026-11-29 and Shadow Type added 2026-12-03), which lower and restore the player's own graphics options, and the Interface Tour offer switch and its Start button added 2026-12-01, #882, which show a popup and hints on this player's own screen, less the two Race Abilities message and debug-log toggles removed 2026-12-03, #1727) are instrumentation, player-local convenience,
  presentation, four action buttons, and the three time-acceleration knobs, which do nothing on a co-op
  peer because `TimeAccelerationService` writes no multiplier while it defers; the list with its reasons is
  `Main/Features/CoopInterop/CoopSettingsRelevance.cs`.

  Those numbers are pinned per class in `SettingsFingerprintTests`, which is the guard that a new
  setting cannot arrive unclassified: "relevant or excluded" is true of everything by construction
  — classification is include-by-default — so only the count can fail, and adding a setting
  anywhere moves one and forces the decision. Two further tests keep the list itself honest: no
  excluded name may stop matching a real property, and no two settings classes may share a
  property name.

  `SettingsFingerprint` hashes those 387: one code per MCM group plus a global, culture-invariant
  so a comma decimal separator cannot fake a mismatch — and `SettingsFingerprintLog` writes them
  to each peer's log under the co-op gate. Floats and doubles hash as their IEEE bit patterns
  (-0 folded to 0), not as runtime-formatted text, so a .NET 6 server and a net472 client agree on
  the same values; hashes from older builds differ for any group that contains a float, which is
  harmless because nothing stores a hash. It reads all four classes, not just `TaomSettings`:
  every diagnostics property is excluded so this moves no hash today (a test asserts exactly
  that), and it means a simulation-affecting setting added to a diagnostics page later is covered
  the day it lands. That makes the "compare settings manually" workaround a comparison of a few
  short strings instead of 388 values read off two screens.

  **All four classes are `AttributeGlobalSettings<T>`, and the reasoning above depends on it.**
  MCM has three scopes, and only one of them travels with a save. Verified against MCM 5.12.1:
  `MCM.Internal.GameFeatures.PerSaveCampaignBehavior : CampaignBehaviorBase` carries
  `SyncData<Dictionary<string, string>>("_settings", ref _settings)`, so **PerSave** is in the
  savegame. **PerCampaign** is not, despite the name — `PerCampaignSettingsContainer` roots at a
  `PerCampaign` directory, then `GetOrCreateDirectory(RootFolder, GetCurrentCampaignId())`, and
  loads through `ISettingsFormat.Load(…)`: a per-machine file keyed by campaign id. It would NOT
  arrive in parity with the host's save — the campaign id matches while the local file may not
  exist at all, which is worse than global rather than better. TAOM declares neither:
  the only `AttributePerCampaignSettings` reference in the tree is a reflection target string in
  `McmSettingsCollector.cs`, which since B8's `Instance` hide finds TAOM's own four classes
  (it reads only TAOM's own assembly, so no third-party settings class is read and no third-party value is copied, #982). So nothing here is save-inherited and
  nothing arrives guaranteed-equal. **If a PerSave or PerCampaign settings class ever lands in
  TAOM, this paragraph stops being true and the fingerprint's meaning changes with it** — a
  PerSave class would be equal by construction and need not be hashed; a PerCampaign one would
  need hashing more urgently than a global, not less.

  **A matching fingerprint means the MCM settings agree, and nothing wider.** It covers the 388
  values on the four settings pages. It does not cover the `ModuleData` JSON/XML that several
  features fall back to when a setting is unset (on a client only; a server never reads them for an
  MCM-backed field), the `TAOM.Dependencies` flag files
  (`patchshield-disabled.flag`, `saveshield-swallow-disabled.flag`, `coop-force-active.flag`),
  or any difference outside TAOM. None of those three flags gates a setting in the 388 (each
  governs a Dependencies-side shield with no MCM property), but the general point holds: read the
  log line as "our settings pages match", not as "our installs are equivalent".

  **On a dedicated server the values come from a file.** MCM is not loaded there, so each settings
  class's `Instance` reads `taom-server-settings.json` on the first read in the process and falls
  back to the server defaults (compiled, except `EnableHitchProbe` off) for every key the file leaves out
  ([server-settings.md](server-settings.md)). The fingerprint reads `X.Instance`, so a server's
  fingerprint hashes the file's values; a client still hashes its MCM values. The counts above do
  not change: the file covers the same settings.

  **Compared at join, not enforced:** with `TAOM.CoopCompat` installed, a joining client sends its
  fingerprint and the server answers with `FingerprintReport.DivergentGroups`; the client shows the
  player which groups differ ([coop-compat.md](coop-compat.md)). It warns and never disconnects, and
  nothing copies the server's values to the client. Not yet checked with two machines in a session.
- **No ModuleData content hash.** Coop's handshake compares module ids and version strings only, and
  disconnects on mismatch — so identical TAOM versions on all peers are mandatory, and a TAOM version
  bump is a co-op compatibility break.
- **Little sync of TAOM's own campaign state.** Clients get the join-time baseline from the host's
  save. `TAOM.CoopCompat` relays the War of the Ring momentum state; culture-conversion deltas and
  every other TAOM state still never reach a client.
- **War of the Ring participation: attribution fixed, state still per peer (#966).**
  `WarEventSnapshotAdapter.FromSiege` applies the same `IsPlayerRelated` test as the battle
  snapshot beside it (fixed 2026-08-03). Since #966 the test also counts any party on either side
  whose `OfParty` is `Player`, and any kingdom holding a player's clan, so a remote player in a
  different kingdom is credited when the event is scored on the authority; `Unknown` counts as not
  involved. The old local kingdom check stays, so on a dedicated server the local kingdom clause still names the world-gen hero's kingdom (`OfClan` answers Player only for a registered clan in a session, and that clan is not in the registry). The momentum state is TAOM `SyncData` that Coop does not replicate;
  `TAOM.CoopCompat` sends it from the server to the clients, so without that module a client never
  sees the meter move. The `IsAuthority` gates on the scoring handlers are unchanged.
- **Dedicated server: no longer "unsupported", but not supported either.** The 2026-08-03 field
  group ran TAOM on a BannerlordCoop dedicated server by hand-copying the client binaries into
  `bin/Win64_Shipping_Server/`, and that session is the evidence source for the race-capture,
  SpecialResources and `action_sets.xml` findings on this page. The build now does that copy: both
  `Main/TAOM.csproj` and `Dependencies/TAOM.Dependencies.csproj` carry a
  `MirrorWin64ShippingClientToServer` target modelled on the existing `…ToEditor` mirror. It
  mirrors the **assembled** client folder because the vendored natives and NuGet companions only
  exist there after `PostBuildCopyToModules`. TAOM's mirror excludes `TAOM.Client.*` and deletes
  stale copies from its server bin (`Main/TAOM.csproj:216,220`). A verified
  deploying build mirrored 10 files for TAOM and 42 for TAOM.Dependencies. A server that boots also
  needs the `LOTRLOME_Armory` `action_sets.xml` fix: build 117131, which the dedicated-server engine
  ships, throws `KeyNotFoundException` in `MBObjectManager.MergeElements` at schema path
  `/action_sets/action` on data that 1.4.7.117484 tolerates. What is still true: the client-only
  submodules carry `DedicatedServerType=none` (`TAOM.Client` in `Main/_Module/SubModule.xml`, the six
  library entries in `Dependencies/_Module/SubModule.xml`; the core `TAOM` and `TAOM.Dependencies`
  submodules carry no server tag since B9), the appliance's `engine/Modules` ships no TAOM, and its
  `default_new_game.sav` bootstrap is a vanilla world. **Update 2026-10-23:** a spike build of TAOM
  reached SERVING on the v1.5.5 co-op dedicated server (2026-10-22, 2026-10-23), and so did the
  committed build (2026-10-23), with one client joined and playing. The load work is
  [ADR-013](../adrs/013-server-safe-core-client-ui-submodule.md) and the operator steps are in
  [coop-dedicated-server](coop-dedicated-server.md). A staging that honours each module's own tags
  therefore loads `TAOM.Dependencies` and `TAOM` and skips the rest; until the server repo's staging
  does that ([server PR #104](https://github.com/Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer/pull/104),
  open), `-KeepSubModules` names them. The earlier
  remark that the appliance runs on `Microsoft.NETCore.App` against TAOM's .NET Framework 4.7.2 is
  resolved for the v1.5.5 server: the staged host is .NET 6.0.36 and TAOM loads on it (v1.5.6 moves the
  server to .NET 8, see "Verification status"). In-game checks with two clients are owed. The listen-host path remains the one that carries TAOM into the spawned
  server process with no copying at all.

## PatchShield is skipped under co-op

`PatchShield.Install()` is suppressed whenever a co-op module is active
(`PatchShieldPolicy.ShouldInstall`). This is a **performance** fix, not a safety one.

Until plan 034 the shield finalizer took `__originalMethod`, so Harmony's generated wrapper paid a
`MethodBase.GetMethodFromHandle` **on every call** (measured at about 63 ns per call, 1,145 ns
contended, plan 034), the same mechanism that turned a millisecond tournament teardown into a measured
104 to 109 s freeze in #331. Co-op amplifies it: Coop's AutoSync transpiles every declared method and
constructor of 43 campaign types, and Coop's `PatchAll` runs on connect, *before* TAOM's
`OnGameInitializationFinished` pass, so pass 2 shielded that entire surface. Those methods are the
campaign hot path, so the symptom was frame rate rather than a single stall. A player profiled it and
traced it here. Plan 034 removed the parameter: the finalizer now takes only `__exception`. Its
benchmark, with a stand-in finalizer of that shape on a trivial patched method, measured 5.4 ns per
call in a Debug build (what players run) against 1.9 ns with the postfix alone, about 3.5 ns more (1.3
against 0.7 ns optimized); the shipped finalizers were not benchmarked themselves. The skip was decided
under the old cost and stands; whether to revisit it is a separate decision.

Extending `ExcludedTargetNamespacePrefixes` would have been the wrong lever: adding
`TaleWorlds.CampaignSystem` there suppresses shielding **in solo play too**, because that list is not
co-op-scoped.

**What this gives up:** the swallow half — surviving `MissingMethodException` /
`MissingFieldException` / `TypeLoadException` from engine drift. Under co-op that is the right trade
and matches SaveShield, which already rethrows save-load faults on the same reasoning: a visible
crash beats a silent divergence between two campaigns. The unpatch half was already withheld.

**Known cost:** a player with the co-op module merely *enabled* but playing solo also loses the
shield, for no benefit — Coop only calls `PatchAll` on connect. Unavoidable here, because install
runs before any session can exist, so there is nothing session-scoped to read. This is the one place
where **module presence is the correct signal** and `ICoopSessionProvider` is not; `CoopPresence`'s
class docs explain why a patch-application site needs a process-constant fact.

**This makes two steps in community dedicated-server recipes redundant.** Those recipes tell
operators to drop `patchshield-disabled.flag` and `saveshield-swallow-disabled.flag` into
`Modules/TAOM.Dependencies/`. Under co-op both are already the default:
`PatchShieldPolicy.ShouldInstall(coopActive, disabledByFlag) => !disabledByFlag && !coopActive`
skips install outright, and `SaveShieldPolicy.ShouldSwallow` returns false for the `SAVE-LOAD`
category only. `MISSION-INIT` keeps swallowing under co-op (see "Why the other rethrows were
reverted" below). The flags still work, and `saveshield-swallow-disabled.flag` still does strictly
more, because it also rethrows the `MISSION-INIT` chain. Do not set it in a co-op session: a rethrow
from a mission tick hangs the next frame.

**PatchShield has no removal path.** On v1.5.5 `Module.Initialize` fills the module list (`Module.cs:301`)
before `LoadSubModules` (`:307`), so pass 1 already sees co-op and skips the install. Commit `6ce20f6ed`
(shipped, then reverted in #965) unpatched shields when pass 2 saw co-op; that code and its tests were
deleted.

**Assembly type loading.** `CollectAssemblyTypesShim` stops swallowing a `ReflectionTypeLoadException`
only when the BannerlordCoop module (id `Coop`) is among `CoopPresence.ActiveCoopModuleIds` and the
assembly is one of Coop's (its project names plus `AutoSync`, which Coop compiles at runtime). The
force flag's `(forced-by-flag)` marker does not count, and neither does BannerlordTogether. The shim
rethrows through `RethrowStackPreserver.PreserveForRethrow`. `SaveDefinerCollisionGuard` catches the
exception itself and keeps `tle.Types`, so its preflight no longer relies on the shim swallowing.

**The tournament guard.** `Patch69_TournamentEndGuard` swallows a `NullReferenceException` in every
mode, co-op included, and returns anything else. The swallowed NRE costs only the local winner panel:
the prize, the leaderboard and `OnTournamentFinished` run before the event
(SandBox `TournamentBehavior.cs:252-264`).

**Why the other rethrows were reverted.** Commit `6ce20f6ed` (shipped, then reverted in #965) rethrew `MISSION-INIT` faults and the
Patch69 NRE under co-op. In v1.5.5 `Mission.OnTick` sets `tickCompleted = false` (`Mission.cs:3749`)
once per frame, before the `OnMissionTick` loop, and only the agent tick sets it true (`:3622`). The next frame's
`OnPreTick` waits in `WaitTickCompletion` (`:3594-3599`), so an exception rethrown out of
`OnMissionTick` skips the agent tick and hangs the game. `SpawnTroop`, `SetMissionMode` and the
tournament-end event can all run inside `OnMissionTick`. A rethrow from `MissionState.OnInitialize`
leaves an inactive state on top of the stack, and the loading-time rethrows leave the mission as
half-initialised as the swallow does. Only `SAVE-LOAD`, which runs outside any mission tick, is
rethrown.

## Verification status

**Bannerlord v1.5.6 (2026-10-27): co-op is blocked until Coop is rebuilt.** The installed Coop
`GameInterface.dll` (built 2026-10-22 against v1.5.5) calls `MobileParty.HasPerk(perk, out Hero, …)`
and the four-argument `PerkHelper.AddPerkBonusForParty`, which v1.5.6 removed, so those paths throw
`MissingMethodException`; the rebuild belongs in `E:\repos\BannerlordCoop`. The v1.5.6 patch notes also
move the dedicated server from .NET 6 to .NET 8, while BannerlordCoop.DedicatedServer's staging
accepts only a .NET 6.0.x host (`scripts/prepare-dotnet-runtime.ps1`). The installed server was still
the .NET 6 build (app 1863440, build 25805354) on 2026-10-27. Details: [v1.5.6-impact.md](../migration/v1.5.6-impact.md) "Owed".

Confirmed by a player (2026-08-02):

- TAOM + BannerlordCoop launches, connects and plays.
- The PatchShield frame-rate collapse is fixed by skipping install.

Still unconfirmed — worth walking if you have two machines:

1. `[CoopPresence] EnsureProbed: co-op module(s) ACTIVE: Coop` in `Modules/TAOM.Dependencies/diag.log`,
   and `[PatchShield] co-op module(s) active … install skipped` alongside it.
2. A `[HarmonyCensus]` block naming `Bannerlord.Coop`; check its `TRANSPILER CONFLICT` rows against
   TAOM's own transpilers (`grep -rl 'IEnumerable<CodeInstruction> Transpiler(' Main`; 20 methods in 18 files
   on 2026-11-03). One conflict is expected: TAOM's Patch169 and Coop both transpile
   `MapEventSide.HandleMapEventEndForPartyInternal`, and both apply in either order
   ([registry](../reference/harmony-patch-registry.md#patch169_battledeathrostersnapshot)).
3. TAOM behaves identically **solo** with the Coop module merely enabled — what the `IsAuthority`
   fail-open direction protects, and now also where the PatchShield cost above lands.
4. The spawned `/server` process starts TAOM cleanly (no blocking UI).
5. No `ArgumentNullException` from `MBObjectManager` on a client load — the `CultureConversion`
   chain, still source-verified only.
6. Several in-game days, then Coop's `coop.debug.hero audit` / `coop.debug.settlements audit` to
   compare object sets between peers.

Owed by the 2026-08-03 work specifically, none of it run:

7. A dedicated-server boot against the mirrored `Win64_Shipping_Server` binaries **and** the fixed
   `action_sets.xml` — the two together are what a server needs to start with TAOM's simulation.
   Done 2026-10-23: the committed build (`0fb0e6c13`) on the mirrored binaries reached SERVING, and
   one client played on it ([coop-dedicated-server](coop-dedicated-server.md), "Status").
8. A two-client join where the joiner keeps their character-creation race, culture startup gold,
   career and special-resource seed. The line to look for is
   `[Possession] Controlled hero changed 'X' -> 'Y'`.
9. An emissary purchase attempted on a guest without `TAOM.CoopCompat`: it must decline, and no
   resources may be deducted. With `TAOM.CoopCompat`, see [coop-compat.md](coop-compat.md), "How to
   verify in game" step 4.
10. A dedicated server with no session live logs the one-shot `[SpecRes] Dedicated server —` line and
    credits nobody. Once a session is live the registered players earn on the server, with the hero id
    on the `Co-op <source>: credited hero` lines ([special-resources.md](special-resources.md#per-player-earning-under-co-op-967-c1)).

Owed by the #966 work (Batch B, co-op player attribution), none of it run in game:

11. A guest on a dedicated server recruits a `recruit_cost` volunteer: the server log shows a
    `[SpecRes] RECRUIT:` line (it does not name the hero, so read the guest hero's balance), no
    `Recruit not charged` warning, and nothing charged to the placeholder hero. Expect the stale
    client balance and the zero floor described under Patch113 until #967 lands.
12. A recruit during a session with no Patch113 scope charges nobody: no `[SpecRes] RECRUIT:` line and no
    toast (the rule on the [#967 design comment](https://github.com/haterade22/TAOM/issues/967#issuecomment-6328464305)). A recruit by the hosting player is expected to arrive scoped like a guest's and charge that player's hero, with no toast on the server.
13. A guest sees no camp button and no enlist offer; a player host still sees both.
14. A remote player's troops do not desert for alignment and are not shed for weight across a
    day tick, while an AI lord of the same kingdom still loses opposed troops.
15. A two-client test on a save that restores races: the steps are in the co-op paragraph of
    [hero-race.md](hero-race.md) (`Restored race for N heroes`, zero
    `Client updated managed BasicCharacterObject.Race` lines, restored living and dead heroes match on both clients).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/adrs/013-server-safe-core-client-ui-submodule.md](../adrs/013-server-safe-core-client-ui-submodule.md)
- [docs/adrs/014-separate-coop-compat-module.md](../adrs/014-separate-coop-compat-module.md)
- [docs/ai-includes/orientation.md](../ai-includes/orientation.md)
- [docs/features/alignment-desertion.md](./alignment-desertion.md)
- [docs/features/animation-variety.md](./animation-variety.md)
- [docs/features/bandit-voices.md](./bandit-voices.md)
- [docs/features/bannerlord-together-compat.md](./bannerlord-together-compat.md)
- [docs/features/bond-of-hire.md](./bond-of-hire.md)
- [docs/features/coop-compat.md](./coop-compat.md)
- [docs/features/coop-dedicated-server.md](./coop-dedicated-server.md)
- [docs/features/dread-aura.md](./dread-aura.md)
- [docs/features/encyclopedia.md](./encyclopedia.md)
- [docs/features/enlistment.md](./enlistment.md)
- [docs/features/eye-of-sauron.md](./eye-of-sauron.md)
- [docs/features/far-watch.md](./far-watch.md)
- [docs/features/fief-granting.md](./fief-granting.md)
- [docs/features/field-camp.md](./field-camp.md)
- [docs/features/fire-and-tribute.md](./fire-and-tribute.md)
- [docs/features/from-the-ashes.md](./from-the-ashes.md)
- [docs/features/good-deeds.md](./good-deeds.md)
- [docs/features/harvest-road.md](./harvest-road.md)
- [docs/features/hearth-roll.md](./hearth-roll.md)
- [docs/features/hero-race.md](./hero-race.md)
- [docs/features/hidden-hosts.md](./hidden-hosts.md)
- [docs/features/hold-the-walls.md](./hold-the-walls.md)
- [docs/features/inn-rounds.md](./inn-rounds.md)
- [docs/features/kings-muster.md](./kings-muster.md)
- [docs/features/lines-of-descent.md](./lines-of-descent.md)
- [docs/features/long-memory.md](./long-memory.md)
- [docs/features/lord-courtesies.md](./lord-courtesies.md)
- [docs/features/lord-face-variety.md](./lord-face-variety.md)
- [docs/features/minor-clan-migration.md](./minor-clan-migration.md)
- [docs/features/namegiving.md](./namegiving.md)
- [docs/features/notable-services.md](./notable-services.md)
- [docs/features/oaths-of-service.md](./oaths-of-service.md)
- [docs/features/player-possession.md](./player-possession.md)
- [docs/features/player-switcher.md](./player-switcher.md)
- [docs/features/prisoner-banners.md](./prisoner-banners.md)
- [docs/features/provender.md](./provender.md)
- [docs/features/red-arrow.md](./red-arrow.md)
- [docs/features/reeves-ledger.md](./reeves-ledger.md)
- [docs/features/seasoned-hosts.md](./seasoned-hosts.md)
- [docs/features/settlement-services.md](./settlement-services.md)
- [docs/features/siege-dismount.md](./siege-dismount.md)
- [docs/features/smart-cavalry-ai.md](./smart-cavalry-ai.md)
- [docs/features/special-resources.md](./special-resources.md)
- [docs/features/sworn-anew.md](./sworn-anew.md)
- [docs/features/tokens-of-esteem.md](./tokens-of-esteem.md)
- [docs/features/troop-weight-system.md](./troop-weight-system.md)
- [docs/features/unlooked-for-aid.md](./unlooked-for-aid.md)
- [docs/features/war-chronicle.md](./war-chronicle.md)
- [docs/features/war-of-the-ring-momentum.md](./war-of-the-ring-momentum.md)
- [docs/features/wardens-tally.md](./wardens-tally.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/migration/dr3-maintenance.md](../migration/dr3-maintenance.md)
- [docs/modding/module-dependencies.md](../modding/module-dependencies.md)
- [docs/modding/modules-overview.md](../modding/modules-overview.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reference/feature-map.md](../reference/feature-map.md)
- [docs/reference/harmony-patch-registry.md](../reference/harmony-patch-registry.md)
- [docs/research/bannerlordcoop-internals.md](../research/bannerlordcoop-internals.md)
- [docs/research/coop-compat-gap-ledger.md](../research/coop-compat-gap-ledger.md)
- [docs/research/taom-headless-server.md](../research/taom-headless-server.md)

<!-- backlinks-end -->
