# Dev Console (`taom.*` commands)

**Status:** Phase 0 (shared contract) built 2026-07-31 (#369, successor to #365). In-game discovery gate PASSED 2026-08-23 (log: "Console discovery PROVEN: the engine registered all 25 taom.* commands", vanilla control present); 29 commands as of 2026-09-04, adding `taom.service_status` / `taom.rescue_service` to the `taom.time_status` / `taom.rescue_time` pair; **33 as of 2026-09-06**, one of them `taom.print_marriages` (#542); `taom.career_perks` added 2026-09-17 (#613). Recount with `grep -rhoE 'CommandLineArgumentFunction\("[a-z_]+", ?"taom"\)' --include=*.cs Main Client | sort -u | wc -l` rather than by hand. Gate mechanics: [The launch gate](#the-launch-gate).

## Overview

The `taom.*` console command group and the shared contract every command in it routes through. The
commands exist to collapse in-game smoke tests that currently cost minutes-to-hours of manual setup —
"start a siege and survive a reinforcement wave", "play ~50 in-game days until the momentum payload
crosses 32 KB" — into a single console line.

This doc owns the **engine contract** for console commands. Individual commands are documented in
their own feature's doc; the per-command reference table below links out.

## Why This Exists

- **Vanilla behavior:** ships 80 `campaign.*` and 10 `mission.*` cheats in the shipping client. They
  cover gold, troops, prisoners, settlement ownership and prosperity well.
- **TAOM requirement:** none of them can spawn a troop into an open mission, dump TAOM's own
  subsystem state (momentum payload size, banner-bearer spawn verdicts, weight-deflated party
  limits), or reload a TAOM config without restarting the process.
- **Without this feature:** every one of those checks is a manual play session, and several are
  measured in hours.

**Commands that duplicate vanilla are not built.** Before adding one, check the vanilla list — the
following already exist and must not be reimplemented: `campaign.add_troops`,
`campaign.add_prisoner_to_party`, `campaign.give_settlement_to_player`,
`campaign.give_settlement_to_kingdom`, `campaign.set_prosperity_of_settlement`,
`campaign.set_hero_culture`, `campaign.set_clan_culture`, `campaign.print_tournaments`,
`campaign.print_strength_of_lord_parties`, `campaign.declare_war`, `campaign.declare_peace`,
`mission.kill_all_allies`, `mission.kill_n_allies`, `mission.flee_team`, `mission.flee_enemies`,
`mission.killAgent`.

**Check the SHIPPING build, not the dump root, when deciding whether vanilla already has a command.**
`E:\Decompiled_Bannerlord\` contains a dual `{_shipping_build,_editor_build}` pair, and a naive grep
across the tree returns editor-only commands that do not exist in the game TAOM ships against.
`mission.list_agent_ids` is exactly that trap — it appears in `_editor_build` and **zero** times in
`_shipping_build`, and it was wrongly listed here as already-existing until the Phase 0 review caught
it. An agent-listing diagnostic is therefore still an open gap TAOM may want to fill. Grep
`_shipping_build/TaleWorlds.MountAndBlade.cs` specifically.

## The engine contract

Read from the v1.4.7 dump, `Core/TaleWorlds.Library/TaleWorlds.Library/CommandLineFunctionality.cs`.

### Discovery

`CollectCommandLineFunctions` walks every loaded assembly that references `TaleWorlds.Library`, then
every type via `GetTypesSafe()`, then every method with
`BindingFlags.Static | Public | NonPublic`. For each method carrying
`[CommandLineFunctionality.CommandLineArgumentFunction(name, group)]` it:

1. skips the method if `ReturnType != typeof(string)` — silently, no throw;
2. builds the key `group + "." + name`;
3. **if that key is already present, skips it entirely** — `if (!AllFunctions.ContainsKey(text))`;
4. otherwise calls `Delegate.CreateDelegate(typeof(Func<List<string>, string>), method)` and adds it.

**No registration is needed anywhere.** The attribute *is* the registration — nothing goes in
`SubModule.cs`, `IoC.cs`, or the csproj.

### The two hazards this doc exists to prevent

**1. A wrongly-shaped method can take out more than the console.** Step 4 has no try/catch. A static
`string`-returning method whose parameter list is anything other than `(List<string>)` throws there.
That exception escapes into `ManagedExtensions.CollectCommandLineFunctions` — an `[EngineCallback]`
invoked from `TaleWorlds.Native.dll` through a bare `[MonoPInvokeCallback]` — and there is no managed
backstop anywhere in the decompiled tree (no `AppDomain.UnhandledException`, no
`FirstChanceException`). `Utilities.AddCommandLineFunction` only runs *after* the collect returns, so
even the commands that did bind never reach native autocomplete.

What the native side does with that exception could not be determined from the managed dump. We plan
for a startup crash rather than a degraded console, which is why the binding test is treated as
protecting game launch, not just convenience.

**2. Duplicate names are silent and non-deterministic.** Step 3 keeps whichever colliding method the
walk reaches first. Nothing is logged. Neither `AppDomain.GetAssemblies()`, `GetTypesSafe()`, nor
`Type.GetMethods()` specifies an order, so *which* one wins can change between runs. Cross-group
collision is harmless (`taom.add_gold_to_hero` and `campaign.add_gold_to_hero` coexist fine); it is
only within-group collision that bites.

### Dispatch

`native → Managed_CallCommandlineFunction → Managed.CallCommandlineFunction →
CommandLineFunctionality.CallFunction → the delegate`. There is no try/catch at any level, so a
command body that throws crosses the same native boundary as hazard 1. **A read-only command is not
a safe command** — these walk `Settlement.All`, `Mission.Agents` and similar, and TaleWorlds computed
getters routinely throw before your null check (`.claude/rules/adapters.md`).

Arguments arrive as a space-split `List<string>`.

## Authoring a command

### Shape

```csharp
[CommandLineFunctionality.CommandLineArgumentFunction("print_something", "taom")]
public static string PrintSomething(List<string> strings) =>
    TaomConsole.RunInCampaign(strings, Usage, args =>
    {
        // gate, help and the catch-all already ran. Just do the work.
        return "…";
    });
```

`public static string Name(List<string> strings)`, always. Never touch engine state from a static
field initializer — the class's `.cctor` runs during reflection, before any gate. (TOR_Core's command
class opens with a static field initialised from its ability factory; that pattern fails our tests,
which is why we do not copy it.)

### Gates — pick one

`CampaignCheats.CheckCheatUsage` requires `Campaign.Current != null`, which would lock mission
commands out of **custom battles** — TAOM's primary venue for testing creatures, mounts and
equipment. So [`DevConsoleGuard`](../../Main/Features/DevConsole/DevConsoleGuard.cs) offers three,
reached through [`TaomConsole`](../../Main/Features/DevConsole/TaomConsole.cs):

| Entry point | Requires | For |
|---|---|---|
| `TaomConsole.RunInCampaign` | campaign + cheat mode (vanilla's gate) | settlements, clans, heroes, the map |
| `TaomConsole.RunInMission` | cheat mode + an open mission, **no campaign** | agents, spawning, scenes — works in custom battles |
| `TaomConsole.RunAnywhere` | cheat mode only | config, registries, the Harmony patch table |
| `TaomConsole.RunAtMainMenu` | cheat mode (`NativeConfig.CheatMode`) and **no game yet** | a command that starts a game (`taom.fords_start`) |

The first three answer `"Campaign was not started."` at the main menu, which is what lets the binding test
assert a single value. `RunAtMainMenu` is the exception: it answers `"Cheat mode is disabled!"` in the test host
(no game, cheat flag off), so `ConsoleCommandBindingTests` carries a short list of main-menu commands that expect
that string instead.

> **Consequence worth stating once: a diagnostic cannot be a console command at the main-menu station.** `RunAnywhere`
> is the loosest of the first three gates and it still refuses before a game loads (`RunAtMainMenu` exists, but
> only for a command that starts a game), so a diagnostic that needs a
> main-menu reading cannot be a console command at all — it has to be a timer or a hook. That is why
> `taom.print_memory` is paired with `[MemSample]` (started from
> `OnBeforeInitialModuleScreenSetAsRoot`) rather than replacing it: the sampler covers the menu, the
> command covers map and battle. See [battle-load-diagnostics.md](battle-load-diagnostics.md).

But note the three gates do not check the *same* thing to get there. `RunInCampaign`
delegates to vanilla's gate, which keys off `Campaign.Current`; the other two key off `Game.Current`.
Those two states coincide at the main menu and nowhere else is currently reachable, so the gates agree
in practice rather than by construction. A hypothetical live-Campaign-with-torn-down-Game state would
NRE inside vanilla's own gate (it dereferences `Game.Current.CheatMode` unguarded after its
`Campaign.Current` check) — caught by `TaomConsole`'s catch-all, which returns a `Command failed:`
string instead.

`RunInMission` is strictly tighter than vanilla's own `mission.*` cheats, which gate on nothing but
`!GameNetwork.IsSessionActive` — several do not even null-check `Mission.Current` before iterating
`Mission.Current.AllAgents`. TAOM's gate deliberately does **not** replicate the multiplayer check,
because TAOM has no multiplayer mode; if that ever changes, add it here.

### Argument parsing

Use [`DevConsoleArgs`](../../Main/Features/DevConsole/DevConsoleArgs.cs) — `TryParseCount` and
`TryParseAmount`. Two rules are encoded there so no command author has to remember them:

- **Invariant culture, always.** Current-culture parsing reads `"12.5"` as `125` on a comma-decimal
  locale.
- **Non-finite floats are rejected, not clamped.** `float.TryParse` accepts `"NaN"` and `"Infinity"`,
  and every subsequent comparison against a NaN returns `false`, so the value sails past whatever
  range check comes next. That bug class has shipped five times in TAOM
  (`.claude/rules/csharp-architecture.md`, "Engine-Float Decision Gates").

When you add a parser for an enum-ish argument, an unrecognised value must be an **error**, never a
silent fall-through to a default — a typo'd `"enemey"` quietly spawning allies is the
parsed-but-unresolvable trap. `DevConsoleArgs` holds only the parsers that have a caller today;
per-command parsers land with the command that needs them, not ahead of it.

For id resolution use `CampaignCheats.TryGetObject<T>`: it matches StringId then name across eight
case/space permutations and hands back a ready error string. Not the `taom-moduledata` MCP or
`tools/validate_*.py` — those are build-time XML tools, and a console command must resolve against
the live `CampaignObjectManager`.

### Naming

Enumerated across all 130 vanilla commands in the v1.4.7 dump: `print_` appears **9 times**, `dump_`
appears **zero times**.

| Rule | Value |
|---|---|
| Group | `taom`, always |
| Case | `^[a-z][a-z0-9_]*$` |
| Order | `<verb>_<object>[_of_<owner>\|_to_<target>]`, matching vanilla (shipped exceptions with the verb last: `war_effect_add`, `chronicle_open` and the `realm_*` commands such as `realm_borders_rebuild`; with a feature prefix before the verb: `fc_grant_merit`) |
| Read-only verb | **`print_` by default.** `audit_` is admitted for a command that returns a verdict plus a computed replacement value rather than printing current state (`audit_settlement_entrances`). Shipped exceptions, kept rather than renamed and not a precedent: the `<subject>_status` reports (`time_status`, `service_status`, `fc_status`, `tactic_status`, `rally_status`, `chronicle_status`) and the noun-only `career_perks` and `war_effects`. `dump_`, `list_`, `get_` stay banned: they are pure synonyms for `print_`, and admitting synonyms is how the convention drifts |
| Mutating verbs | `add_ set_ remove_ clear_ give_ toggle_ spawn_ damage_ requeue_ start_` (`start_` begins a timed process that may re-task an existing party rather than spawn one, `taom.start_eye_hunt`; `spawn_` would misname the re-task). Shipped exceptions with a verb outside this list, kept rather than renamed and not a precedent: `grant_` (`fc_grant_merit`), `nudge_`, `save_` and `reload_` (`nudge_race_offset`, `save_race_offsets`, `reload_race_offsets`, and `save_probe`, where the save is the object) and `rescue_` (`rescue_service`, `rescue_time`) |
| `show_` / `hide_` | Reserved for genuine visibility toggles, as in `campaign.show_settlements` |
| `play_` | Opens a one-off scene or cinematic and changes no campaign state (`play_coronation`); Tier A. `show_` would misname it (reserved for toggles), `print_` prints text only, and `open` already names the Tier C `chronicle_open` |
| Redundancy | Never put `taom` in the name; the group carries it |
| Mirroring vanilla | Encouraged — `taom.add_special_resources` deliberately echoes `campaign.add_gold_to_hero` |

`print_` also sorts adjacent to `campaign.print_*` in console autocomplete, which is a real
discoverability win.

`ConsoleCommandBindingTests` enforces the ban list on every `_`-separated token of a name, so `dump`,
`list` and `get` fail anywhere in it (`war_ledger_dump` as much as `dump_war_ledger`), but it does not
enforce the `print_`-first rule, so any other new read-only verb compiles and passes the suite. It has to be
argued into the table above first; that argument is the only gate there is.

### Risk tiers — apply ceremony only where it is earned

Cheat mode is a per-install flag in `engine_config.txt`, not a per-command intent signal. A player who
enabled it to add gold has not consented to an irreversible mutation of persisted state.

| Tier | Definition | Safeguard |
|---|---|---|
| **A** | Read-only or display-only (`print_*`, `audit_*`, `play_*`, and the shipped read-only exceptions in the naming table) | Cheat gate only. Nothing else. |
| **B** | Reversible, clamped mutation | Cheat gate + an honest before→after echo |
| **C** | Mutates **persisted** state, not undoable from the console | Cheat gate + dry-run default + a literal positional `confirm` token + validate-before-lookup + an Entity State Matrix (`.claude/rules/csharp-architecture.md`) |

Known Tier C territory: settlement culture conversion (`ICultureConversionStore` persists and
re-applies on load), hero race change (`RacePersistenceService`; `CharacterObject.Race` accepts
arbitrary integers and `GetRaceNameFromId` coerces unknown ids to `"human"`), career set/switch,
opening a chronicle event (`taom.chronicle_open`), adding a war pledge (`taom.add_war_pledge`), and anything
removing roster entries.
`taom.add_special_resources` is explicitly **not** Tier C: it is clamped to the XML cap, floored at 0,
and reversible with a negative amount.

**Not built, deliberately:** a `trigger_fatal_crash` equivalent (TOR ships one). In a publicly
released mod it would generate crash reports indistinguishable from real ones and pollute
`Main/Features/CrashReport/`'s signal. TAOM already has MCM dev triggers for that
(`CrashReportSettings`, group "QA — Dev Triggers").

### Localization: raw English, by decision

Console output is **not** wrapped in `{=KEY}` and must not be swept into the localization pipeline.

Vanilla's own `CampaignCheats` strings are raw English consts (`"Please enter a number"`,
`"Campaign was not started."`, `"Cheat mode is disabled!"`) and TAOM commands return several of them
verbatim through the shared gate. Localizing ours would produce a mixed-language console — the
player's language for `taom.*` lines interleaved with English for every `campaign.*` line in the same
session. For an audience that has hand-edited `engine_config.txt` to get here, uniform English is
better. `docs/localization/TRANSLATOR_GUIDE.md` has no console surface and creating one would add a
pipeline stage and a validation gate for a developer tool.

**Caveat:** this covers TAOM's *own* console prose. When printing a settlement, hero or item name,
print the `TextObject` — that content is already translated, and stripping it would be a regression.

## Architecture

```
[CommandLineArgumentFunction] static method     <- thin entry point (ADR-002)
        |  delegates immediately to
   TaomConsole.RunIn*                           <- gate, help, catch-all
        |                       \
   DevConsoleGuard          DevConsoleArgs      <- gates            parsers (pure)
        |
   feature service / adapter                    <- all real logic (ADR-007)
```

`IoC.Resolve<T>()` inside a command body is the sanctioned service-locator exception: a static console
method has no constructor to inject through. Convert sealed TaleWorlds types to string ids **in the
entry point** so only primitives cross into services.

### Why a shared dispatch shell

Per `.claude/rules/simplicity-criterion.md`, stated so it stays re-evaluable:

- **Win:** converts an unguarded exception at a native reverse-P/Invoke boundary into a printed string
  for every command, and makes the cheat gate structurally unforgettable.
- **Cost:** one ~40-line static helper plus a lambda per command.
- **Verdict:** *improvement dominates complexity cost → keep, flag the trade-off.* It is also net
  line-negative, replacing a `private static string _errorType` field plus two guard lines per command.

**At one or two commands this helper would be a REJECT** — a tiny win for a new indirection. It earns
its place only at suite scale and because the downside it contains is unbounded. If the suite ever
shrinks back to a handful, inline it again.

## The launch gate

Whether the engine's discovery pass ever reaches the TAOM assembly **has never been proven**. The
call site is in `TaleWorlds.Native.dll` and is not decompilable
(`docs/reviews/rca-specialresources-cheat-2026-07-30.md` rates it `[Likely]`). It cannot be settled by
disassembly in a way that generalises either, because module load order is data-dependent. It can
only be answered at runtime.

**The field check:** at the main menu with no campaign loaded, open the console with
<kbd>Alt</kbd>+<kbd>~</kbd> and type `taom.add_special_resources`.

- `"Campaign was not started."` → discovery found it. Proven.
- `"Could not find the command"` → discovery never saw the TAOM assembly.

**The durable check:** [`DevConsoleDiscoveryAudit`](../../Main/Features/DevConsole/DevConsoleDiscoveryAudit.cs),
run from `SubModule.OnBeforeInitialModuleScreenSetAsRoot`. `HasFunctionForCommand` is public, so TAOM
asks the engine directly — for every `taom.*` command *and* for a vanilla control command
(`campaign.add_gold_to_hero`). The control is what makes a negative reading decisive:

| Control | All `taom.*` | Reading | Level |
|---|---|---|---|
| found | found | Discovery proven | Info |
| found | any missing | Discovery ran and **dropped** a command — duplicate name or partial abort | **Error** |
| missing | all missing | Collect pass has not run yet; inconclusive, will re-check | Warn |
| missing | any found | The control command was renamed by an engine bump | Warn |

Beyond the one-time proof, this is the only mechanism that surfaces a silent duplicate-name drop on a
player's machine, and it re-proves the assumption after every engine bump. It goes quiet once the
answer is conclusive and fails open in every path.

## Command reference

A feature doc pairs these commands with the observable result that proves each step in its "How to verify in game" section ([TEMPLATE.md](TEMPLATE.md)).

| Command | Tier | Gate | What it replaces |
|---|---|---|---|
| `taom.add_special_resources [amount]` | B | campaign | — (see [special-resources.md](special-resources.md)) |
| `taom.print_special_resources` | A | campaign | Read-only balance/cap/tier plus the daily breakdown (income with town count, one upkeep line per troop type, net) since 2026-09-11. **Not** `GrantAmount(…, 0f)` — that clamps and writes back |
| `taom.print_momentum [keys]` | A | campaign | ~50 in-game days of play to reach the 32 KB save-corruption threshold |
| `taom.war_effects` | A | campaign | Nothing else shows the War Chronicle registry: every active timed effect with its time left, plus each affected kingdom's volunteer and escape multiplier with the MCM strength applied. See [war-chronicle.md](war-chronicle.md) |
| `taom.war_effect_add <kingdomId> <VolunteerRate\|PrisonerEscape> <magnitude> <days>` | B | campaign | Hand-editing a save. Adds a timed effect from source `console` (magnitude -1 to 1, days above 0 up to 365, kingdom must exist), echoes the multiplier before and after; run it again to refresh. Refused on a BannerlordCoop client |
| `taom.rally_status` | A | campaign | Per kingdom: fortification points, baseline, share lost, stored rally tier (0 to 2) and eligibility, plus whether the rally is on. Reads the tier the last daily tick left |
| `taom.print_war_ledger` | A | campaign | Waiting a day for the log. Prints the `[WarLedger]` lines the daily tick would write now; logs and changes nothing |
| `taom.chronicle_status` | A | campaign | Nothing else shows the War Chronicle's event chain: every event with its state (Pending, Active, Occurred, Held, Fell, Lapsed, Skipped), its open, close or resolution day, whether an Active siege was assaulted, and the army focus the open windows set. See [war-chronicle.md](war-chronicle.md) |
| `taom.chronicle_open <id> [confirm]` | C | campaign | Waiting for an event's day. Without `confirm` it is a dry run: it runs the same checks, says what would happen (occurs, opens its window, resolves Fell, or why it stays Pending) and changes nothing. With the literal `confirm` it opens a Pending chronicle event now, still checking its preconditions; a resolved event's row, effects and momentum award are saved and nothing undoes them. A narrative occurs at once and applies its effects. A siege needs the Full War; it then opens its window when the defender holds the target and is at war with a live attacker, or resolves Fell at once, paying its Fell outcome, when an attacker already holds the target. A failed check leaves the event Pending and says why. Refused on a co-op client, while the chronicle is off in MCM, and after the War of the Ring has ended |
| `taom.print_war_pledges` | A | campaign | Nothing else shows the [War Pledge](war-pledge.md) state: the switches, the momentum balance and the side that courts now, the day the AI may court again, and every realm of the lean table with its lean and its pledge |
| `taom.add_war_pledge <kingdom id> <free\|evil> [confirm]` | C | campaign | Waiting for the AI's courting (30 days into Full War, with the meter 25 or more against a side). Without `confirm` it is a dry run through the same checks. With the literal `confirm` it pledges a Neutral realm to that side now, ignoring the MCM switch, the lean table, the balance and the wait: the realm makes peace with that side and goes to war with every realm of the other side. The pledge, the peace and the wars are saved and nothing undoes them. Needs the Full War, a live kingdom with no side and no pledge, and no Hostile row with a realm of that side. Refused on a co-op client |
| `taom.campaign_option list` or `set <name> <value>` | B | campaign | Hand-editing a save: shows this campaign's pinned start choices next to MCM, and changes one with validation ([campaign-start-options.md](campaign-start-options.md)) |
| `taom.print_party_size` | A | campaign | The #337 weight-deflation chain, invisible in-game. Distinguishes a light party from a degenerate base limit, and since #545 prints the ENFORCED frame (`raw/deflated`) beside the DISPLAYED one (`weighted/true-base`) so the two can be compared in one line |
| `taom.print_ai_food_relief [count]` | A | campaign | Nothing else shows it: each AI party's daily food consumption as a fraction of the vanilla members/20 rate, split by whether the party is eligible for the AI food relief; the count caps the per-party table (default 25), and the summary covers every party. See [ai-party-size.md](ai-party-size.md) |
| `taom.print_siege_clock` | A | campaign | Nothing else shows a siege's clock: one line for each besieged fort with owner, siege days, store and limit, food change, the market food the engine's market step sums, days starving, the clock hours, the besieger to defender strength ratio, the besieger leader's days of food and the army cohesion, then the count and the median market food of the besieged towns whose store is empty. Read-only. See [siege-clock.md](siege-clock.md) |
| `taom.print_village_output [id]` | A | campaign | Nothing else shows it: every village's daily output at base item value from the game's own production model, town against castle villages, how many castle villages have the castle bonus and why the rest do not (garrison, siege, switched off), the median output over base of each group, the bonus each of the top 10 trade towns receives, and the totals by owner culture; with a village, fort or trade town id (any case), those villages one by one. The values are the model's, before the warehouse limit and without hearth food. Read-only (the model may draw one random number for some mounts). See [fort-production.md](fort-production.md) |
| `taom.print_clan_income` | A | campaign | Nothing else counts it: the median daily income and fief income of the AI clans of a realm that own a town, own castles only or own no fief, the castle to town ratios, the towns at zero gold and the castle villages with no trade bound, then one `[ClanIncome]` line for a script. Read-only. See [fort-production.md](fort-production.md) |
| `taom.print_garrison [settlementId ...]` | A | campaign | Opening tooltips across forts by hand: for each named fort (or a ten-fort sample), prints its rank, the owner's, realm's and fort's cultures, the garrison count and enforced limit, and every line of its size limit, wage, daily garrison change and food tooltips, then one `[Garrison]` line for a script. Read-only. See [garrison-strength.md](garrison-strength.md) |
| `taom.tactic_status` | A | mission | Turning Culture Doctrine Debug on and reading the log: every team AI's current tactic and each formation's active behaviour and arrangement; works in Custom Battle. See [culture-doctrine.md](culture-doctrine.md) |
| `taom.fc_status` | A | campaign | Field Commission config, banked merit per troop, promoted-companion count, and whether an offer is queued or showing. See [field-commission.md](field-commission.md) |
| `taom.fc_grant_merit <troopId> <amount>` | C | campaign | Playing out battles to test a promotion offer: adds 1 to 100,000 merit to a troop type's saved bank (`_taom_fc_merits`). Nothing undoes it from the console, and it ships without the Tier C dry run and `confirm` |
| `taom.fc_add_companion <troopId> [name]` | C | campaign | Testing a promoted companion without a battle or an offer (#1544): promotes one soldier of that troop from the main party now, through the same creation steps as an accepted offer, with no merit deduction. It refuses any troop the offer path would refuse (`CanPromote`: a hero character, a prison guard, a race not allowed). The soldier leaves the roster and the companion stays; dismiss them to undo. Ships without the Tier C dry run and `confirm`, like `fc_grant_merit` |
| `taom.print_town_economy [town]` | A | campaign | A 4–8 in-game-day observation for #317, plus the vanilla side-by-side that answers "is the buff doing anything" |
| `taom.print_town_ledger [town]` | A | campaign | Where the town's gold actually went, by day and by flow. **No engine code logs a gold movement at all** — the alternative is inferring the drain from a balance that changes once a day. See [economy-diagnostics.md](economy-diagnostics.md) |
| `taom.time_status` | A | campaign | Dump every state that can freeze campaign time (menu context, time lock, engine pause, waiting flag, encounter) in one shot; built for the 2026-08-23 camp-menu freeze, replaces a decompile-and-guess loop |
| `taom.rescue_time` | B | campaign | Recover a frozen session in the field: exit a stuck menu context, release the time lock, unpause the engine, force-resume time. Unstuck the first field-camp save without abandoning it |
| `taom.set_term_end` | C | campaign | Testing the end-of-term offer (#836) without waiting a year: sets the enlisted player's `ContractEndDay` to today (host only), so the next daily tick makes the renew-or-leave offer. Ships without the Tier C dry run and `confirm`, like `fc_grant_merit`: it only moves one saved day, and a renewal restarts the term. See [enlistment.md](enlistment.md) |
| `taom.service_status` | A | campaign | Dump every state that can strand an enlisted player (service state, presence, open `PlayerEncounter`, commander fitness, current menu) in one shot. The encounter line is the one that matters: an open one holds the map, blocks every future encounter, and blocks the battle-latch break |
| `taom.rescue_service` | B | campaign | Free a stranded enlisted player: close the open encounter, re-park on the commander (or restore presence and defer to the grace path if he is unfit), reopen the service menu. Exists because a stranded player has no menu and therefore no discharge dialog either, so a code fix reaches their next campaign and not the save they are stuck in (#538) |
| `taom.print_caravans [settlement]` | A | campaign | Which engine gate is holding each parked caravan. Every one of them is a silent early-return, and four of them have different fixes — the gate histogram is the money output |
| `taom.print_marriages` | A | campaign | Every married couple whose cultures sit on opposite sides of the Free/Evil line, with child counts. The #542 marriage block covers FUTURE marriages only, so the fix working looks like nothing happening: this is the measurement. Take a count, run the campaign forward, confirm it has not grown. The header reports the current toggle state, so a count taken with the feature off is not misread as the fix having broken. Read-only, annuls nothing. See [marriage-alignment.md](marriage-alignment.md) |
| `taom.print_patches [filter]` | A | cheat mode | Grepping `taom_debug` for "did this category apply?" |
| `taom.save_probe <day> [name] [full\|slim\|compare] [keep]`, `taom.save_probe delete` | B | campaign | Waiting at the keyboard for the day and saving by hand. Writes a save on a campaign day (0: at once), or with `compare` two of the same moment, one without the empty links between factions, and one `[Check]` line with the difference. Every save the probe writes carries a metadata marker; unmarked `taom_probe*` files are never overwritten or deleted, and the active save slot returns to what it was before. Refused outside the map state or during a map conversation. See [save-slimming.md](save-slimming.md) |
| `taom.print_memory [label] [gpu]` | A | cheat mode | Nothing: **no TAOM or vanilla surface exposed the engine's own memory accounting at all.** `[MemSample]` reports OS totals on a timer; this asks the engine what those bytes are *for*, on demand, per station. Optional `label` names the station in the log; `gpu` also asks the engine for a GPU dump (the shipping client has been observed to write none, and the probe says so rather than claiming a path). Since 2026-09-12 also reports the vertex-buffer system memory and the GPU render-target / depth / SRV / buffer split, raw engine units. Mirrored into `taom_debug` under `[MemProbe]`. See [battle-load-diagnostics.md](battle-load-diagnostics.md) |
| `taom.print_races` | A | cheat mode | — (registry + the hero's race, validated before lookup) |
| `taom.career_perks` | A | campaign | Whether a career perk is doing anything (#613). Lists every passive the player holds with its consumer, the effective Damage / Resistance magnitude per hit kind (the class-filtered types TroopDamage, TroopResistance, TroopFearResistance, TroopKnockdownResistance, TroopCrushHold and TroopTraining also per troop class: army-wide, Infantry, Ranged, Cavalry and Ranged+Cavalry, collapsed to one entry when all read the same, #769; the three troop counters and TroopTraining print no hit-kind list because they read no hit), the campaign numbers that carry a Career line (max hitpoints, party speed, seeing range, party size, morale, wages, inventory, hero healing, daily food change, regulars healing, the clan's daily gold change, companion limit), and in a battle the player agent's driven properties, the mount's, the consumable slots and the live buff. Row gathering lives in `CareerPerkRows`, the mission block in `CareerPerkMissionProbe`. Every line also lands in the TAOM debug log as `[CareerPerks]`, beside the runtime lines the service writes (stat application once per change, mount application, ammo refill, per-hit amplification and reduction at DEBUG, once per combination per battle, with the troop class in the tally key (`None` for heroes), an INFO summary of every hit at mission end, and a `troop counter summary` line per leader and class counting fear scaled, knockdown scaled and crush held). See [career-system.md](career-system.md) "Testing a perk" |
| `taom.print_player_state` | A | campaign | Nothing. The engine holds "who is the player" in four places updated by different code (`Hero.MainHero`, `Clan.PlayerClan`, `MobileParty.MainParty`, `Game.Current.PlayerTroop`), and a Player Switcher takeover repoints the player at an existing lord then deletes the throwaway creation hero and clan. A link left pointing at a deleted object throws nowhere the TAOM log can see, so the only symptom is that things resolving the player quietly misbehave. Reports every disagreeing link, not just the first |
| `taom.print_stuck_battles` | A | campaign | Nothing: an AI battle with one side at 0 healthy troops, or a destroyed party still attached, never ends and never logs. Every live map event with its healthy counts, age, attached destroyed parties and the [stuck-battle](map-event-guard.md#stuck-ai-battles) verdict. In a co-op session it says first that the hourly sweep is standing down; an event that cannot be read is left out (#748) |
| `taom.print_battle_scene` | A | campaign | Which battle terrain a fight here loads. **Zero candidates is the money output** — the stale-scene-ref class an engine bump introduces silently |
| `taom.print_kept_pairs <lang> [subjects]` | A | campaign | Reading 108 Italian and 172 Portuguese vanilla rows against TAOM's by hand (#1023). Renders vanilla's row and TAOM's row of every kept pair with the variables bound to the real Name, InformalName, FormalName, link and culture TextObjects of up to `subjects` kingdoms (default 4, at most 12), each plain kingdom or clan variable once as Name and once as InformalName, each `FACTION` variable also as a clan, and writes both lines of each pair to `Logs\taom_kept_pairs_<lang>_<time>.txt` in the game folder, each block marked SAME, DIFFERENT or FAILED. The report header names the text processor and a canary that must say PASS. The game must be running in that language; otherwise it says which to switch to. Writes only the report. See [name-grammar-tags.md](name-grammar-tags.md) |
| `taom.print_eye_of_sauron` | A | campaign | Nothing: the [Eye of Sauron](eye-of-sauron.md) scores decay unseen and a hunt runs off-screen. Scores, threshold, cooldown, the player's kingdom and side, and the hunter, party, live pin and engage state, day, in-sight state and last hourly step |
| `taom.add_eye_score <evil\|free> <n>` | B | campaign | Winning battles until the score crosses the threshold. Reversible with a negative amount; between -1000 and 1000; never below zero |
| `taom.start_eye_hunt [confirm]` | C | campaign | The same, plus the cooldown. Dry run without `confirm` (who rides, re-task or spawn, a governorship given up, the top-up). Ignores the score and the cooldown; the switch, single-player, kingdom and war gates still hold, and it is refused while you ride in another lord's army (dry run included). The party, its troops and grain, and a lost governorship persist after `taom.clear_eye_hunt` |
| `taom.clear_eye_hunt` | B | campaign | Waiting out a hunt. Releases the hunter's AI pin and starts the cooldown; a spawned hunter stays as an ordinary lord party |
| `taom.print_fire_and_tribute` | A | campaign | Nothing: the [Fire and Tribute](fire-and-tribute.md) hosts ride and raid off-screen. The switches, the spawn window, the tribute envoy switch and seized count, any grudges, each side's host (party, target, raids against its quota) with its envoy (due hour, stored quote, haggled, settled, spared clan) and cooldown, and today's counters |
| `taom.spawn_raid_host <free\|neutral\|evil> [confirm]` | C | campaign | Waiting for the daily roll. Dry run without `confirm` (which host, from where, against whom, how many men, what quota). With `confirm` it sends the side's host now, ignoring the phase, the chance and the cooldown; the switches, single-player and one host per side still hold. The party and its troops persist; switching the feature off sends a live host away at its next hourly step |
| `taom.set_envoy_due [confirm]` | C | campaign | Waiting for the scheduled hour, and a free map, of the tribute envoy of a [Fire and Tribute](fire-and-tribute.md) host. Dry run without `confirm` (the quote, and what blocks it: the player's clan is in another kingdom than the host's target, enlisted, no village, the host in a battle, map busy, which an open popup also causes). With `confirm` it sets that envoy due at once and shows the popup if nothing blocks it, else reports the blocker and leaves it to the hourly retry. Refused for a settled envoy, a host going home, a host whose side is switched off, the "Tribute Envoys" switch off and a co-op session. Paying, haggling and seizing really change gold and the save |
| `taom.audit_settlement_entrances` | A | campaign | Nothing — an unreachable settlement entrance never crashes and never logs, it only makes AI parties fail their path query every tick. Three were caught in the field solely because the testers had written their own pathfinding instrumentation. See below |
| `taom.play_coronation [kingdom]` | A | campaign | Winning a king election to see the become-king scene ([Crown Guard](crown-guard.md), #825). Opens it for the named kingdom, or yours with no argument, with that kingdom's ruler in the crowned spot, and refuses an eliminated kingdom. Reports the kingdom, its culture id and the guard troop the scene draws. Display only: nobody joins a kingdom or is crowned, and no campaign state changes |
| `taom.print_mission_scene` | A | mission | Scene name + player/camera position |
| `taom.staged_siege_record <A-D> point\|defender\|detachment [radius]` | B | mission | Recording a scene for [Staged Siege](staged-siege.md) (#1054), siege only (the full recording steps are in that doc). Appends your position and facing to `Documents\Mount and Blade II Bannerlord\TAOM\staged_siege_records.jsonl`. A defender frame is for B to D, the detachment for A only; a point records a radius only when one is typed (2 to 30), otherwise it follows the `captureRadius` tunable; a look too close to straight up or down is refused |
| `taom.staged_siege_export` | B | mission | The same: folds the file's newest records for this scene into `staged_siege_<scene>.json` next to it, and lists any piece still unrecorded. Merge its entry into `staged_siege.json` by hand; a game restart loads it |
| `taom.staged_siege_show` | B | mission | The same: queues a flag at each recorded point of this scene, to check heights and spacing before the scene is shipped. Replies "Queued"; the mission behavior applies it on the main thread at the start of the next mission tick |
| `taom.staged_siege_open_gates` | B | mission | The same: queues the opening of every `CastleGate` that is neither destroyed nor disabled, for testing the courtyard stages without a ram. Queued like `staged_siege_show` |
| `taom.staged_siege_stage <A-D\|end>` | C | mission | The same: forces an armed staged siege forward to a stage (capturing each point on the way, opening the gates past B), or `end` to capture D. Refuses a backward jump. Queued like `staged_siege_show`, so the result sentence goes to the log (`[StagedSiege] console:`) |
| `taom.staged_siege_status` | A | mission | The same ([Staged Siege](staged-siege.md)): why the feature is inert or, when armed, the stage, capture progress, detachment, spawn counts and the tactic state; in the lord's hall mission, the hall state (settlement, area, markers, progress, captured) |
| `taom.fords_start [westFaction] [eastFaction] [aiProfile] [scene]` | B | main menu | Clicking through the three or four [Fords of War](fords-of-war/build-spec.md) prompts. Starts a match through the path the prompts end in; every argument is optional (West the first faction, East the first other one, `normal`, the first map) and a named one must exist, the reply lists the valid ids. Refused while a game is running |
| `taom.ld_start <fortress> [waves] [class]` | B | main menu | Starting [The Long Defeat](long-defeat.md) by hand (#1079), with no prompt, through the same start path the autorun uses. The fortress is an id from `long_defeat/fortresses.json` (case does not matter); without `waves` the run plays until it is lost. The class is an id from `long_defeat/classes.json` that the fortress offers (case does not matter); it may stand in the second place when there is no `waves`, and with none the lord takes the first class on offer. An unknown id answers with the known ones, an unknown class (a second word that is not a whole number counts as one) answers with the classes in the file, and a count outside 1 to 1000 is refused. |
| `taom.ld_record <kind> [word]` | B | mission | Recording a fortress for [The Long Defeat](long-defeat.md) (#1079), siege only. Kinds: `keep [radius]`, `muster_foot`, `muster_archers`, `sally`, `post <tower>`, `tower_volley <tower>`, `volley`, `armoury` and `yard`. Appends your position and look to `Documents\Mount and Blade II Bannerlord\TAOM\long_defeat_records.jsonl`. A radius (2 to 50) applies to `keep` only and is written only when typed, otherwise the rules' `keepRadius` stays in charge; a muster, sally, post, armoury or yard record with a look too close to straight up or down is refused, while `keep`, `volley` and `tower_volley` keep no facing and record anyway. A `sally` is the place a mounted class rides out to at each wave's start (stand outside the walls, inside the play area, facing the way the rider should face); it is optional, and the boot line `[LongDefeat][Sally] point (..) navmesh yes|no boundary yes|no` says whether it can be used. A `post` is one archer's spot on a tower top (facing out over the approach), a `tower_volley` a spot behind that tower's parapet, and a `volley` a spot behind the parapet along the wall walk for the Elven Volley; the first two need a tower name after the kind, lowercase letters and underscores only (`hornburg`), and `volley` takes none. An `armoury` and a `yard` are the places the lord walks to for his own gear and for siege engines in Phase 4, each with its facing; nothing reads them before Phase 4. No argument, a bad kind or a missing tower answers with the usage, which names every kind with an example. `taom.ld_record clear <kind> [tower]` removes this scene's records of that kind (only that tower's when one is named) from the file; it reads only the scene, so it works with no soldier under your control. |
| `taom.ld_export` | B | mission | The same: folds this scene's records into `long_defeat_<scene>.json` next to it and lists any of keep, muster_foot and muster_archers still unrecorded. The keep, muster, sally, armoury and yard keep the newest record of each; `post`, `tower_volley` and `volley` keep every record in the order recorded. The reply also gives the counts per kind and per tower (`post 16 (hornburg 8, wall 8)`), names the optional fortification kinds and the Phase 4 places (`armoury`, `yard`) with no record yet, and prints one paste-ready block under its own `Paste as the "<field>" field` line for each of the `keep`, `muster`, `sally`, `towers`, `volley`, `armoury` and `yard` fields that has a record; the same data is in the file. Paste the blocks into the fortress row of `fortresses.json` with a comma between fields (a second copy of a key in one row replaces the first); a game restart loads them. A sally, a tower point and a volley origin are never listed as unrecorded. |
| `taom.fords_gold <amount>` | B | mission | Earning gold the slow way during a Fords of War match. Adds 1 to 99,999 gold to the human commander (the purse stops at its cap) and echoes the balance; refused when no match is running |
| `taom.cheat_gold`, `taom.cheat_influence`, `taom.cheat_renown`, `taom.cheat_troops`, `taom.cheat_heal`, `taom.cheat_relation`, `taom.cheat_teleport` | B | campaign | The Cheat Menu's campaign buttons, from the console; they ignore the MCM switch on purpose. Arguments and refusals: [cheat-menu.md](cheat-menu.md) |
| `taom.cheat_battle_heal`, `taom.cheat_battle_god`, `taom.cheat_battle_kill`, `taom.cheat_battle_rout`, `taom.cheat_battle_spawn` | B | mission | The Cheat Menu's battle list, from the console; they ignore the MCM switch on purpose ([cheat-menu.md](cheat-menu.md)) |
| `taom.print_hud_layout [maxNodes] [layerNameFilter]` | A | cheat mode | Widget-tree dump with real on-screen rectangles (`Logs/taom_hud_layout.log`, bounded, collapsed-tree warning). Ported from the career-UX reference module's diagnostic, whose dumps found three UI bugs code reading did not (#384). Walks `ScreenManager.SortedLayers`, so **global** layers are included: a top-screen-only walk cannot see `Tooltip` or `MapBar` at all. Those two sort last, so pass a filter (`taom.print_hud_layout Tooltip`) rather than risking truncation before reaching them. A layer with no widget tree is reported rather than skipped, distinguishing a null `UIContext` from a null `Root`: that is what an unloaded movie looks like, and it is a finding, not noise |
| `taom.print_input_state [label]` | A | cheat mode | Reading the code, which got this exact question wrong once. Alt-hover nameplates are focus-gated keyboard input; the map bar's hover hints are hit-test-gated mouse input. They fail independently, so a report of "no tooltips anywhere" needs the live state of both gates, not a decompile. Appends focus plus a per-layer table to `Logs/taom_input_state.log`, so a dump taken while tooltips work and one taken after they die can be diffed |
| `taom.print_agent_info [name\|*]` | A | mission | Race, monster, action set, skeleton, mount/rider, spawn equipment. Pairs with `spawn_troops` |
| `taom.print_stamina` | A | mission | Guessing from the fight. The [Combat Stamina](stamina.md) mission gate, how many soldiers are in each band, how many are locked on the player and the AI input path, how many the console forced, the cost scale, the counters per people (fighters, soldiers ever exhausted, exhaustions), and the counters: actions (by kind) and stopped blows charged, soldiers exhausted, recovered and stuck, ready checks of a special attack (a dwarf's, a troll's) that an exhausted soldier failed, input strips (and how many ran off the main thread), stat recomputes and their measured cost |
| `taom.set_stamina <fresh\|winded\|tired\|exhausted\|auto> <player\|allies\|enemies\|all>` | B | mission | Fighting until a soldier tires. Puts the target's owned soldiers that have stamina into a band, never a mount; a forced band neither drains nor comes back, and `auto` gives the soldiers back to the rules. Echoes how many it changed and the bands they were in. The band reaches each soldier at the next sweep (0.25 s), from the mission tick |
| `taom.spawn_troops <id> <n> [enemy\|ally]` | B | mission | Composing a specific fight. **Vanilla ships no mission spawn at all**. A creature bandit troop (the spider broods) always spawns as an enemy; `ally` gets a note saying so (#742) |
| `taom.spawn_creature_band trolls\|broods [confirm]` | C | campaign | Testing [Creature Bandits](creature-bandits.md) on the map (#694): one Wild Troll band or spider brood within a quarter of the player's sight, through the daily spawners' own `CreatureBandParties.Spawn`, homed on the nearest town, castle or village; it takes a slot of its spawner's cap and ignores the MCM spawn switches. Dry run without `confirm`; refused before the map starts, as a prisoner, in a battle, or in a siege on either side; while enlisted it spawns beside the commander's column. **Vanilla ships no bandit-party spawn** |
| `taom.print_realm_borders` | A | campaign | Nothing: whether [Realm Borders](realm-borders.md) (#698) built its provinces, how long the terrain sampling, the partition and the last repaint (on the worker) took, how many tiles are drawn or queued, the slowest single tile upload, the fade and the material. The first real timings of the feature come from this line |
| `taom.print_realm_province_map` | A | campaign | Guessing where a border should run. Writes `Logs/taom_realm_provinces.bmp`, the province map as a picture: realms in their colours with dark edges, a fief without an owner white, wild land parchment, water slate blue, north up |
| `taom.realm_borders_rebuild` | B | campaign | A restart. Samples the terrain again, recomputes the provinces and redraws; nothing saved changes. Also retries a build that failed |
| `taom.realm_borders_material <name>` | B | campaign | A rebuild per guess. Redraws the borders from another engine material, refused when none has that name; for the in-game look session |
| `taom.realm_borders_blend <mode>` | B | campaign | A rebuild per guess. Redraws the borders with another engine blend mode (the MCM Border Blend Mode does the same); the first look showed an additive glow |
| `taom.print_realm_atlas` | A | campaign | Nothing: whether the [Realm Borders](realm-borders.md) parchment map is switched on in MCM, built (and how long that took) or failed, its material, picture and opacity, the camera's zoom against its furthest, the fade band and colours |
| `taom.realm_atlas_rebuild` | B | campaign | A restart. Draws the parchment map again on the next frame that needs it; also retries a build that failed |
| `taom.realm_atlas_tint <paper> [ink]` | B | campaign | A rebuild per guess. Redraws the parchment map in another paper colour and, if given, ink colour, until the game restarts |
| `taom.realm_atlas_fade <start> <full>` | B | campaign | A rebuild per guess. Moves where the parchment map fades in, as fractions of the furthest zoom, until the game restarts |
| `taom.start_map_tour [plan file \| stop]` | B | campaign | Flying over the map with a frame counter. The [Map Tour](map-tour.md) (#1709): stops time, moves the camera over the plan's places (with no plan, the main party's place) and logs the frame and processor time with the settlements' models shown and hidden. `stop` ends it and the models are back; time stays stopped. Refused outside single player |
| `taom.damage_agent <amount> [name]` | B | mission | HP attrition and death thresholds. **Cannot test shrug-off / unstoppable** — a synthetic blow bypasses the hit path those models run on |
| `taom.requeue_settlement <settlement>` | B | campaign | A siege plus a day's wait to re-check #333. Refuses settlements with no existing record, so it verifies a timer rather than arming one |
| `taom.print_race_offsets [avatar\|image]` | A | anywhere | Every configured per-race framing offset, plus which race the on-screen tableau is showing |
| `taom.set_race_offset <avatar\|image> <race> <h> <v> <z>` | B | anywhere | Sets a race's three framing offsets outright and redraws the open tableau. In memory until saved |
| `taom.nudge_race_offset <avatar\|image> <race> <h\|v\|z> <delta>` | B | anywhere | Nudges one axis and redraws. `.` targets the race on screen. A nudge past the range is refused, not clamped, so the key never silently stops working |
| `taom.save_race_offsets` | C | anywhere | Writes both framing configs into the GAME INSTALL, keeping the previous file as `.prev`. Copy them back into the repo to keep them |
| `taom.reload_race_offsets` | A | anywhere | Re-reads both framing configs from disk, discarding unsaved edits |

> **Race framing (2026-08-21).** Only one of the fifteen races in a TAOM client ships framing
> offsets, because the documented way to author one was edit JSON, restart, look, repeat. These five
> commands close that loop: open a character preview, nudge, watch it move. Race names are validated
> against the engine's own table, so a typo is refused rather than persisted as a row nothing will
> ever read. `mount_` is accepted only on `avatar`; the 2D portrait path never looks up a mount row.

**Still unbuilt from Phase 1:** `print_town_mercenaries`, `print_banner_bearers`, `print_wotr`.
**Phase 2 remaining:** `convert_settlement`. **Phase 3:** untouched.

> This table has gone stale twice — both times because it was written alongside the code rather than
> re-read against it afterwards. When you add a command, edit this table in the same commit.

### `taom.audit_settlement_entrances`

The one command with no feature doc to link out to — no single feature owns settlement navmesh — so it
is documented here.

Each settlement's entrance is its `GatePosition`: `gate_posX`/`gate_posY` when the row has them, else
`posX`/`posY` (v1.5.7 `Settlement.cs:961-967`). It is resolved to a `PathFaceRecord` through
`IMapScene.GetFaceIndex`, and three checks run, cheapest first:

1. **Island.** `FaceIslandIndex` is the engine's connected-component id. The main landmass is the island
   index the most settlements agree on, derived rather than hardcoded so it survives map edits and engine
   bumps. `IsValid()` is true for a face on another island, so an off-mesh check alone finds nothing.
2. **Terrain.** A face whose group is in
   `PartyNavigationModel.GetInvalidTerrainTypesForNavigationType(Default)` is one land parties may not use.
3. **Path.** Each entrance that passes the first two is path-tested from its three nearest town or castle
   entrances, with the excluded terrain, region-switch costs, agent radius 0.3 and
   `Campaign.PathFindingMaxCostLimit` that vanilla's distance cache uses (v1.5.7 `SandBoxNavigationCache`
   :23-25, :84, :89). Each successful path joins two entrances into a group, and the largest group is the
   main map. A smaller group that no main-map entrance was tested against gets one try from the nearest
   one. Two pocket entrances that reach only each other therefore fail (the Orthanc and Isengard gates
   are 2.7 apart). The pure rules are in `SettlementEntranceRules`.

The island check alone passed every entrance Silas He's report named (#1434). The new audit's run of
2026-11-17 reported 14: five of his seven and nine more; Orthanc and Isengard passed its path check. Their
faces are on the main island, but on excluded terrain or cut off by it, so the distance cache holds them at 1E+30 and
armies never arrive. For each failure the audit probes `GetAccessiblePointNearPosition` at radii 0.5 to
32 and prints the first point that passes the island and terrain checks and that a path from the
nearest main-map towns or castles reaches. A point the engine finds stays on the input's island. An off-mesh entrance gets no suggestion: the engine
returns the input unchanged, so the report says to move it by hand.

Run it unattended with `python tools/run_scenario.py --days 1 --command taom.audit_settlement_entrances`
(it needs `cheat_mode = 1`); the output goes to `commands.txt` in the run folder. Fix each entrance in
the map editor, or in `scene.xscene` and the LIVE `TAOM_Map/ModuleData/settlements.xml` together, never in
the XML alone, then rebuild the distance
cache ([settlements.md](../modding/settlements.md) step 7). `python tools/check_settlement_entrances.py
--check` (data gate `map-entrances`) fails while any of the 14 old values remains. The three
destinations reported on 2026-08-03 were `town_MM2`, `hideout_desert_7` (also one of the 14) and
`castle_village_MM1_2`.

## Files

| File | Role |
|---|---|
| `Main/Features/DevConsole/TaomConsole.cs` | Dispatch shell: gate → help → body inside a catch-all |
| `Main/Features/DevConsole/DevConsoleGuard.cs` | The three cheat gates |
| `Main/Features/DevConsole/DevConsoleArgs.cs` | Pure argument parsers (invariant culture, finite floats) |
| `Main/Features/DevConsole/DevConsoleDiscoveryAudit.cs` | Startup self-audit with the vanilla control |
| `Main/Features/DevConsole/HarmonyPatchInspector.cs` | Reflection walk: declared categories vs what Harmony applied |
| `Main/Features/DevConsole/PatchReportFormatter.cs` | Pure renderer for `print_patches` |
| `Main/Features/DevConsole/Cheats/DiagnosticCheats.cs` | `print_patches`, `print_races` |
| `Main/Features/DevConsole/InputStateDiagnosis.cs` | Pure reading of a captured input snapshot: one verdict for the focus-gated Alt path, one for the hit-test-gated map-bar path. Engine-free, so the interpretation is unit-tested directly |
| `Main/Features/DevConsole/PlayerStateDiagnosis.cs` | Pure consistency check across the player's identity links. Reports every mismatch, since a half-finished handover breaks several at once and the first alone misleads |
| `Main/Features/DevConsole/Cheats/PlayerStateDumpCheats.cs` | `print_player_state`: reads the links defensively, because the whole point is surviving a player state already suspected of being malformed |
| `Main/Features/DevConsole/Cheats/InputStateDumpCheats.cs` | `print_input_state`: captures `ScreenManager.FocusedLayer` plus `SortedLayers` and appends the layer table. Walks `SortedLayers` rather than the top screen's own layers because its getter appends the global layers, and the campaign-map resource bar lives on one of those |
| `Main/Features/BattleLoadDiagnostics/Cheats/MemoryProbeCheats.cs` | `print_memory` — thin entry point over `IEngineMemoryStatsReader` + `MemoryProbeReportFormatter`. No static fields at all, deliberately: a `.cctor` touching engine or IoC state runs during the engine's own discovery pass |
| `Main/Features/DevConsole/Cheats/SettlementEntranceCheats.cs` | `audit_settlement_entrances`: island, terrain and path check over every settlement entrance, with the engine calls. DevConsole-owned because no feature owns settlement navmesh |
| `Main/Features/DevConsole/Cheats/SettlementEntranceRules.cs` | The audit's pure rules: the verdict, the nearest references, and the path groups that decide which entrances reach the main map (#1434) |
| `Main/Features/MarriageAlignment/Cheats/MarriageAlignmentCheats.cs` | `print_marriages`: cross-alignment married couples, with the feature's toggle state in the header. Feature-owned. Exists because the #542 block covers FUTURE marriages only, so the fix working looks like nothing happening and needs a measurement rather than an observation |
| `Main/Features/<X>/Cheats/` | Feature-owned commands (momentum, party size, town economy, special resources) |
| `Main/SubModule.cs` | Calls the audit from `OnBeforeInitialModuleScreenSetAsRoot`, fail-open |

## Tests

| File | Covers |
|---|---|
| `TAOM.Tests/Features/DevConsole/ConsoleCommandBindingTests.cs` | Assembly-wide: delegate shape, `taom` group, **unique names**, **name convention**, **invoke-with-no-campaign**. Auto-covers every new command — no per-command wiring |
| `TAOM.Tests/Features/DevConsole/DevConsoleArgsTests.cs` | Every parser branch, including `NaN`/`Infinity` rejection, invariant-culture decimals, and float-spellings refused rather than truncated |
| `TAOM.Tests/Features/DevConsole/DevConsoleDiscoveryAuditTests.cs` | All four audit verdicts plus the zero-commands case |
| `TAOM.Tests/Features/DevConsole/PlayerStateDiagnosisTests.cs` | Each identity link broken in isolation (stale `PlayerTroop`, surviving creation clan, wrong clan leader, wrong party leader, hero in another party, dead hero, inactive party), plus the all-consistent case and the rule that every mismatch is reported rather than only the first |
| `TAOM.Tests/Features/DevConsole/InputStateDiagnosisTests.cs` | Both verdicts across their branches: no focus holder, focus pinned to a layer that is gone or inactive, healthy focus, map bar absent / inactive / mouse-masked / healthy, the non-`MapScreen` top-screen note, and an empty snapshot |

The binding tests live under `Features/DevConsole/` rather than beside any one command because they
are a whole-assembly invariant. All five guards were verified RED by injecting their defects before
acceptance (`docs/reviews/lessons/testing-qa.md`: a guard never seen failing is not a guard).

**Deliberately not tested:** an IL scan asserting every command routes through `TaomConsole`. The
invoke-with-no-campaign test gets ~90% of that enforcement for ~5% of the machinery.

**Not unit-testable, verify in-game:** the gates themselves (need a live `Game`), the audit's
engine-querying half (the *interpretation* is tested), and `TaomConsole`'s help branch — in a test
host the gate always fails first, so the `usage ?? string.Empty` guard on that path is defensive code
with no reachable test. Adding a seam purely to reach it would be ceremony; it is one line.

`TAOM.Tests/Features/DevConsole/SettlementEntranceRulesTests.cs` covers the audit's rules: each verdict,
the reference choice, and the path groups (a pocket that reaches only itself, a cluster that needs the
extra try, an entrance that failed a cheap check, a village no path reaches). The engine calls and the
output text are verified in game only.

## Changelog

- **2026-12-03** (#1709): Added `taom.start_map_tour` (Tier B, campaign gate), the first command in `TAOM.Client.dll`. The discovery audit now
  asks for the commands of both assemblies (`ClientComposition.LoadedTaomAssemblies`), and the recount command reads `Client` too.
- **2026-11-17** (#1434): `taom.audit_settlement_entrances` adds the terrain and path checks vanilla's
  distance cache applies. The island check alone passed the unreachable entrances in Silas He's
  report; the first run found 14 and the entrances were moved in `scene.xscene` and `settlements.xml`. Paths join entrances into groups, and only the largest group counts as the main map.
  Unattended runs reach it through `run_scenario.py --command`.
- **2026-11-10**: Added `taom.print_war_pledges` (Tier A) and `taom.add_war_pledge` (Tier C) for War Pledge (#1113).
- **2026-08-07** — Added `taom.print_memory [label] [gpu]` (Tier A, cheat gate) for the commit-attribution
  matrix in `docs/investigations/native-commit-audit-2026-08.md`. Recorded above that **`RunAnywhere`
  structurally cannot serve the main-menu station** — a fact that shapes instrument design, not just
  this one command. The station label is validated (`A-Z a-z 0-9 _ . : -`, ≤32) because it is echoed
  into `taom_debug`, which `tools/triage_battle_load.py` parses line by line; an unvalidated label is
  a log-forgery vector. 19 tests on the pure formatter, including the control-character rejection.
- **2026-08-03** — Added `taom.audit_settlement_entrances` (Tier A, campaign gate) after field testers
  reported three settlement entrances wedging AI pathfinding. Not part of any phase plan. Admitted
  `audit_` as the second read-only verb, in the naming table and the Tier A definition; the binding
  test's ban list already permitted it.
- **2026-07-31** (#369) — Phase 0: shared contract (`TaomConsole`, `DevConsoleGuard`, `DevConsoleArgs`),
  startup discovery audit, hardened + relocated binding tests, `add_special_resources` migrated onto
  the shell. Naming convention, risk tiers and the localization exemption settled. Reviewed by a
  5-agent `/deep-review`; RCA at `docs/reviews/rca-devconsole-phase0-2026-07-31.md`.

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/orientation.md](../ai-includes/orientation.md)
- [docs/features/battle-load-diagnostics.md](./battle-load-diagnostics.md)
- [docs/features/special-resources.md](./special-resources.md)
- [docs/features/war-chronicle.md](./war-chronicle.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/body-properties.md](../modding/body-properties.md)
- [docs/modding/settlements.md](../modding/settlements.md)
- [docs/modding/validation-and-testing.md](../modding/validation-and-testing.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reference/feature-map.md](../reference/feature-map.md)
- [docs/reference/taom-map-settlement-naming.md](../reference/taom-map-settlement-naming.md)

<!-- backlinks-end -->
