# Closing the gap between Bannerlord's engine and current hardware (2026-12-02)

Written for: TAOM maintainers who decide which engine performance work to start. The maintainer asked if the engine can be
rewritten or only patched, and how TAOM can use more threads, the GPU and video memory. Procedure: the `/outside-team` process
(Gemini designed, Kimi and Codex checked narrow questions, Claude read the binary and the logs and reviewed every claim used
here). Game v1.5.7, TAOM v2.0.43. The first half of the page is the study of the morning; the game runs of the evening and what was
built from them are under "Measured the same evening" and "Built". Three debates of 2026-12-03 corrected some of its sentences and chose the next
steps ("What the debates of 2026-12-03 decided").

## Answer

The engine cannot be rewritten: no source is available. Small native sites can be patched in memory, and managed code through
Harmony. The largest gains come from what TAOM gives the engine to draw and simulate. The engine already spreads its work over all cores
and already skins characters, culls lights and can simulate particles on the GPU.

## What was found

| Question | Finding | Evidence |
|---|---|---|
| Graphics API | Direct3D 11 only, one render thread, no multithreaded command submission found | imports of `TaleWorlds.Native.dll`; trace of the context calls |
| Frame queue | The engine limits it to one frame: `SetMaximumFrameLatency(1)` | `IDXGIDevice1` slot 12, called after `D3D11CreateDevice` (`0x8F533`) |
| GPU particles | A complete GPU system ships and vanilla's rain uses it; TAOM's maps and armour use it zero times. Capacity 524,288 particles | `0xED430`, `0x80000` elements of `0x50` bytes; `particle_census.py` |
| Texture cache | The streamed texture cache holds 78, 156 or 312 MB for each tile set by the Texture Budget option, times a layer weight | `0x17EA10`, constants `0x4E`, `0x9C`, `0x138` |
| Particle load | Black Gate 101,487 live CPU particles at steady state; the Mordor arena 28,672; the campaign map 12,090 | `particle_census.py`, 2026-12-02, three known cases pass; 335 uses with partial overrides are estimates |
| TAOM code per frame | 132 TAOM methods run on every frame, 9 loop over agents, parties or settlements. All mission behaviours together, vanilla included, took about 0.7 ms of a 7.4 to 8.3 ms frame with 432 agents | Codex census, each row checked by script; `[TickProfile]` of two debug runs |
| Clip memory | 73 KB of the 12 MiB budget in use, and no hitch with a clip loading, in every recent log | `[AnimMem]`, `[HitchDetail]`; no creature battle among them |

## Ranking before the runs

| # | Lever | Who gains | Size, and its basis | Verdict |
|---|---|---|---|---|
| 1 | Measure GPU load beside the render thread, without ReShade | decides rows 3, 5, 6 and 7 | none by itself | first |
| 2 | Black Gate ash (#738): shorter particle life, then the GPU system | everyone in that scene | 21.0 to 12.2 ms with a life of 30 s (upstream, one run each) | do, with the scene's author |
| 3 | Fewer parts and materials on each armoured soldier, and visible distances on small props | large battles | armour draws at about 3.3 ms per 1,000 soldiers (upstream, one PC); the frame-time share is unproven | test on one culture |
| 4 | Texture size and format audit | 8 GB cards | 8.2 to 12.3 GB in use on the map (upstream, whole card); paging on 8 GB is untested | audit, then decide |
| 5 | .NET garbage collector settings | hitches, saves | unmeasured in battle; a save fell to about 1.05 s with server GC for about 1.5 GB more RAM (upstream) | A/B run |
| 6 | Frame queue of 2 | PCs limited by neither side alone | unmeasured; adds input delay | A/B run if row 1 shows a gap |
| 7 | DXVK | PCs limited by the render thread | unmeasured; no Bannerlord benchmark was found | only if row 1 shows driver time |
| 8 | Distant soldiers as one baked mesh | wide views of 1,000 soldiers and more | 61 to 64 fps up to 108 to 117 fps, 0 in a close melee (upstream, one PC) | prototype after row 3; upstream's version froze several times |

Rejected: more AI threads (AI is about 4 % of busy CPU), a new renderer, a move to .NET 6, frame generation (it adds no real
frames), and a larger streamed texture cache (no measured stall, and it takes memory from 8 GB cards).

## Corrections to the outside reports

- Gemini named `Bannerlord.exe.config` for the garbage collector. With the stock launcher the launcher process hosts the game
  (`Program.cs:147`), so `TaleWorlds.MountAndBlade.Launcher.exe.config` counts.
- Gemini wrote that the ash edit fixes other scenes and can be undone in git. The override sits in one prefab, and `TAOM_Map` is not versioned.
- Kimi found that the GPU system has no terrain emission and no sprite animation in the files it read, and the ash uses both. So a GPU ash changes the look. Its one open
  condition, the capacity, is settled above. Its copy of the base effect was cut short, so the parameter map is incomplete.

## Measured the same evening

Two long series on one fast desktop at 1920 x 1080, optimized builds, every run recorded with frame times, the three threads, the graphics
card, the memory and samples of the running C# code. NVIDIA Smooth Motion was on in every run, and the frame rate then stops at about 115 in
an easy scene, so 110 to 116 means "at the limit".

| Run | Frames per second | Main thread | Render thread | Graphics card busy |
|---|---|---|---|---|
| Field battle, 1,116 agents | 110 (at the limit) | 6.9 ms | 8.1 ms | 61 % |
| Wargs against spiders, 398 agents | 115 (at the limit) | 5.2 ms | 8.4 ms | 57 % |
| Trolls against mûmakil, 182 agents | 116 (at the limit) | 4.8 ms | 8.4 ms | 58 % |
| Black Gate, ash life 100 s, 1,113 agents | 82 | 11.1 ms | 9.4 ms | 46 % |
| Black Gate, ash life 30 s, 1,108 agents | 102 | 8.4 ms | 7.8 ms | 53 % |
| Mordor Plains III, 527 lights, 1,061 agents | 86 | 8.8 ms | 10.7 ms | 55 % |
| Campaign, 20 days in fast forward, about 3,500 parties | 69 | not split | not split | 39 % |

- **The graphics card was not the limit in these runs.** Large battles wait for the main thread and the render thread. The 39 % holds for the
  fast forward run, where the processor sets the pace.
- **On the map with time stopped the card works hard.** Measured on 2026-12-03 on the same PC (RTX 5080, 1920 x 1080, `nvidia-smi` joined with the
  5 s windows of the log): 78 % busy (median) at 127 frames per second, the highest window 92 %. The number does not show which part of the picture
  costs the time, and it is UNVERIFIED whether the driver's frame generation was on.
- **TAOM's own battle code is small in a battle without many wargs.** All mission behaviours together, vanilla included, take 0.41 ms of a 9.1 ms
  frame with 1,116 agents. With 200 creatures among 398 agents the attack trees take 0.36 ms on average and 0.82 ms in the window where the sides
  meet. No run in the table had wargs among 1,000 soldiers and more.
- **With many wargs it is up to a third of the frame.** One player's log (v1.5.7) holds 20 battles with 1,000 to 2,032 agents. The managed mission
  tick grows with wargs times soldiers (correlation 0.89). Cause and repair: #1717.
- **Memory clean-up is small:** 0.12 % of the time in a battle, 1.2 % on the map.

| Wargs at the start | Battles | Mission tick per frame, median of the 6 slowest windows |
|---|---|---|
| none | 4 | 0.8 to 1.6 ms |
| 1 to 44 | 8 | 0.6 to 2.7 ms |
| 50 to 91 | 3 | 2.2 to 3.1 ms |
| 131 to 228 | 5 | 2.9 to 7.3 ms; the highest is in a 19.7 ms frame, of which the main thread is busy for 19.5 ms |

`j_warg_fit.py` printed the battles (it read the log; deleted on 2026-12-05, its quoted output is in `E:/TAOM_Simulations/soldiers-2026-12-03/verdict.json`, desktop only). The log does not name the parts of the tick.

What the runs decide, against the ranking above:

| Row | Decision | Reason |
|---|---|---|
| 1 Measure first | done | the table above |
| 2 Black Gate ash | life 30 s; the scene's author decides (#738) | 82 to 102 frames per second, more than twice the noise of 3 to 3.5 |
| 3 Fewer parts on each soldier | waits for the planned trial step `far_cost` | a table of small parts to hide takes 5.6 % of the render items at level 3 in the test battle (simulated), and all of `CameraTick` and `PreDisplay`, which prepares the items, is 1.1 to 1.2 ms of a frame with 1,947 agents (measured in six battles) |
| 4 Textures | interface pictures built, waits for a look (#1093) | memory of the map pictures 64 MiB, before 170 and 130 MiB |
| 5 Garbage collector settings | no | the clean-ups take 0.12 % and 1.2 % |
| 6 Frame queue of 2 | no | in the recorded battles the card waits for the processor |
| 7 DXVK | not tried | it needs its own test on a weaker PC |
| 8 Distant soldiers as one mesh | waits for `far_cost` too | no TAOM run has shown what the soldiers beyond 30 m cost |
| Optimized builds for players | no | six clean battles of 1,850 soldiers: 93.0 frames per second optimized, 94.6 debug; the noise is 3 to 3.5. The rule in `release-process.md` stays |

## Built

| Issue | Commit | Result in the game |
|---|---|---|
| #1702 realm borders | 8adbc5d7c | slowest call 124 ms, now 10 ms; 2.74 s in 20 days, now 0.41 s; 11 % more frames in the same time |
| #1697 war votes | b71e45fcb | 92 and 84 votes in two campaigns, one for each tick, slowest 11.8 ms |
| #1696 conversions, stylesheet | 95b8f2319 | merge of the data files 7,693 ms, now 5,971 ms; the release of the interface pictures is not in it |
| #1694 small fixes | 534b71351 | less repeated work in battles, saves and on the map; no number of its own |
| #1698 server windows | ddb3928f6 | a fault found on the way: the dedicated server answered question windows with yes |

What is left on the map above 70 ms in the recorded run, which makes no save: frames that compile code (172 and 123 ms in the first 35 seconds), and
the start of a war phase. 61 wars in one second took 319 ms, because the engine's `VillageTradeBoundCampaignBehavior.UpdateTradeBounds` looks for the trade town of every castle village again after each
war. It happens two or three times in a campaign, so no patch was made. The longest known stop on the map is the save (next section).

## What the debates of 2026-12-03 decided

Three debates (a plan, an attack on it, a judge who checked both) covered soldiers in large battles, mesh versions without the Modding Kit, and the
campaign map. "Measured" is a log or a recording, "simulated" a calculation from the files or a copy of the code outside the game, "read in code" the
decompile. No decision in the table has run in the game yet.

| Topic | Decision | Issue | What a game run must prove |
|---|---|---|---|
| Wargs in large battles | The 60 m scan of each ridden warg stops at the first enemy; the 10 m scan shrinks to the reach of the bite. Simulated, unoptimized, 184 wargs and 2,000 agents: 6.6 to 7.4 ms and 1.3 to 1.5 ms a frame today, 0.08 ms for the 60 m scan with the stop | #1717 | Trial step `warg_full` (planned), before and after: the trees cost at least 3 ms a frame less with both armies in contact, and the bites fall by a quarter at most. Under 2 ms before the change, the cause is another one |
| Far soldiers | No table of hidden parts, no merged armour and no baked figures before one measurement with standing armies and live switches | none yet | Trial step `far_cost` (planned): hiding all soldiers beyond 30 m saves 2 ms of the frame or more. If not, this work stops |
| Shadow Type in great battles | A sixth option of [Lighten the Host](../features/lighten-the-host.md), "Leave as is" by default. Measured: Static Only takes the frame from 4.26 to 4.01 ms at a peak of 462 agents. Read in code: the change is live ([shadows](../reference/engine/dynamic-shadows-and-posed-meshes.md)) | #1103 | The moving shadows go away in a running battle and come back after it. `far_cost` gives the gain with the armies of the 1,850 soldier battle |
| Mesh versions written by a tool | One battle shows every version of the real candidates under new names. Then the mumak platform loses its heaviest version: about 442,000 to 221,000 triangles inside the first switch distance (counted in the files) | #1676 | Each version is drawn with the right outline and textures, and none has a default material |
| Settlement models on the map | Measure before any map package changes. The Gundabad package follows alone, and only if the models cost something | #1709 | Map tour at Western Moria, models shown against hidden: the difference is larger than the spread of five repeats at an empty place. If not, the map work stops |
| Saves | First a log line and a table of what fills a save, then leave out the empty stance links. Measured in the logs of two players (v1.5.7): 2.0 to 3.1 s a save in one, 9.6 to 10.6 s in the other. Counted in a new campaign's save: 44,025 empty links, 23 % of 132 MB | #1713 | The engine writes the filtered save at least 15 % faster than the unfiltered one, and it loads with the same war state for each pair. Why one player needs 10 s is not known |
| First seconds on the map | Compile the known map code behind the loading window. Measured: 1,023 ms of compile time on the main thread up to the end of the first day | #1714 | At most 300 ms are left there, and the loading window stays at most 0.5 s longer |
| Weekly tick | Each AI clan makes its realm claims on its own day of the week. Measured: 33 to 36 ms in one frame each week, optimized build | #1715 | The claims take at most 10 ms on each day |

Dropped: indexes for the weekly claims, a faster search for trade towns (two frames in 100 days), the .NET runtime's own warm-up (about half the effect in
a small program), far versions for all 89 map models at once, and the option Dynamic Physics Simulation Frame Rate, which the engine sets itself in a
battle ([threads](../reference/engine/mission-frame-threads-and-native-costs.md), section 1).

## Limits of this study

- One fast PC. A weaker graphics card can be the limit where this one is not.
- The sampler names the first C# method only; it does not follow the stack through compiled C# code.
- No cavalry battle, no siege, no battle with wargs among 1,000 soldiers and more, and no save was in the runs.
- The frame times in "What was found" come from debug builds with ReShade and four add-ons around the graphics device.
- "Upstream" figures are another modder's, from one PC, and TAOM did not repeat them, except the ash: 21.0 to 12.2 ms there, 12.3 to 9.8 ms here.
- "No multithreaded submission found" comes from a linear trace that can miss a call.

## Undo

Each row of "Built" is one commit. The study itself changed only this page and section 12 of
[mission-frame-threads-and-native-costs.md](../reference/engine/mission-frame-threads-and-native-costs.md).
