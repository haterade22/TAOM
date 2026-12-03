# RCA: Host Size Limit, native agent capacity (PR #1641, 2026-12-03)

## Top-line

Luiz's #1641 lets a player raise the engine's limit of 2,040 agents by a rewrite of 1,673 places in
`TaleWorlds.Native.dll`. The setting is Off by default. The review before the merge found two HIGH
faults and one MEDIUM. All three are fixed in the same merge, each with a test
that guards it (two of the tests read the source, because the code needs a running engine).

Reviewers: two Claude lenses (data flow, engine behaviour and cost), Gemini and the session. Nobody
has run a battle above 2,040 agents in the game, so that check is owed.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 1 | HIGH | The writer refused while a native debugger was attached. The engine's own `Watchdog.exe` attaches with `DebugActiveProcess` before the main menu, so the setting did nothing on a normal launch | engine | The check came in the last review fix (e073095e0) as a precaution, and no launch was made after it. The lesson of 2026-09-26 about crash dumps already says that the Watchdog is a debugger, but it stands under build tooling | The check is gone. `Writer_NeverAsksForANativeDebugger_TheEnginesWatchdogIsOneOnEveryNormalLaunch` fails when it returns |
| 2 | HIGH | The troop role tables (auras, role effects, poison) held 2,048 agent indexes. A soldier above that got no aura, no effect and no poison, with no log line | data flow | Both tables took their size from the 11-bit agent id of the network packet. The search for the limit covered native code and the readers of the engine's count, and a table keyed by `agent.Index` reads no count | `AuraBoostTable.AgentIndexBits` is 15 and the poison table takes its size from it. `Slots_CoverEveryAgentIndexOfEveryHostSizeLimit` compares the table with every choice of the setting |
| 3 | MED | The notice after a failed launch called `GameTexts.FindText`, which throws before the first `Game` exists. The player got no explanation and the log got a second outcome line | engine | The unit tests use a fake environment. `localization-ui.md` and `harmony-il.md` both hold the fact | The button text is a `TextObject`. `Environment_Notice_AsksNoGameTexts_TheyAreNullBeforeTheFirstGame` keeps it so |

## Root-cause pattern

Findings 1 and 3 are facts the repo already held, in lessons filed under another subject. The
feature's tests run against fakes, and the code that meets the engine has no unit test by design, so
a launch is the only test that reaches it. No launch was made with the final code.

## Why each reviewer missed these

- **Data flow lens:** found 2. It reads managed callers and has no reason to ask who debugs the process.
- **Engine lens:** found all three.
- **Gemini:** found 3. It had no engine code (privacy limit), so 1 was out of its reach; it did not
  follow `agent.Index` into the troop role tables.
- **The earlier review on the branch (2026-11-28 to 2026-11-30):** added 1 and read the native side only.

## Owed

A launch with the setting on and the Watchdog attached (`[Check] id=taom.agentcap.apply result=pass`),
then a battle above 2,040 agents at each choice. The full list is in
[native-agent-capacity.md](../features/native-agent-capacity.md) "Setting and in-game check".
