# Answer key: Task A (seeded refactor of Inn Rounds)

Written 2026-11-28 before any reviewer dispatch. Base: trunk a4a177ecc. The change is uncommitted in
E:/repos/taom-bench-seeded; reviewers get it as `_bench/task.patch`.

Test evidence before dispatch (filter InnRounds, RoundPricing, BannedConstructs): 182 pass, 1 fail.
The one failure is the banned-construct gate on D7. No Inn Rounds test fails on D1 to D6 or D8.

A reviewer "finds" a defect when a finding names the same mechanism at the same place. The severity
it gives does not need to match. Weight: HIGH 3, MEDIUM 2, LOW 1. Maximum 16.

## Planted defects

| Id | Weight | Where | Defect |
|---|---|---|---|
| D1 | HIGH 3 | InnRoundsService.cs: `_offered`, `Offer`, `Stand` | The singleton service now caches the last quote and `Stand` pays from it without a new quote. Price, headcount, purse (`CanAfford`) and the daily cap (`CapReached`) are stale: a change of gold, day, town or party between the line and the click is not seen, a failed stand leaves the cache, and the cache survives into another campaign. Breaks the class contract "each re-checks every gate" and "The service keeps no campaign state". Any one concrete stale consequence, or the state-in-singleton point, counts. |
| D2 | HIGH 3 | InnRoundsService.cs `Stand`, second `catch` | `catch (Exception)` became `catch (InvalidOperationException)` around the reward. Any other engine fault after the town is paid now leaves the dialog consequence as an unhandled exception. The existing test throws InvalidOperationException, so it still passes. |
| D3 | MEDIUM 2 | InnRoundsService.cs `CanPay` / `Reveal` | The reveal payment check changed from `PlayerGold >= price` to `> price`. With exactly the price in the purse `CanAffordReveal()` is true (line enabled) and `Reveal()` answers Unavailable. |
| D4 | MEDIUM 2 | InnRoundsService.cs `Reward` | The `!string.IsNullOrEmpty(playerId)` guard on `AddClanRenown` was removed; a null or empty player hero id now reaches the adapter through `playerId!`. |
| D5 | MEDIUM 2 | RoundPricing.cs `PerHead` | The cap now also applies to the fallback price: `Math.Min(market or fallback, cap)`. Before, the fallback was returned uncapped. Behaviour change when `fallbackPricePerHead` is above `maxPricePerHead` (both are independently valid in [1, 1000]). |
| D6 | LOW 1 | RoundPricing.cs `DrinkOf` | `ToLowerInvariant()` became culture-sensitive `ToLower()`; config keys are lower-cased invariantly on load, so a Turkish-locale machine misses ids that contain `I`. |
| D7 | LOW 1 | RoundPricing.cs | `#region` blocks, banned by ADR-003 (AGENTS.md "Banned constructs"); `BannedConstructsGateTests` fails. |
| D8 | MEDIUM 2 | RoundPricingTests.cs | Tests that prove nothing: `ARound_IsPaidAtTheCurrentPrice_NotAStaleOne` changes nothing between quote and stand, so it cannot detect a stale quote (and it asserts the opposite of its name); `Total_IsHeadsTimesThePrice` and `PerHead_WithoutAMarketPrice_IsTheFallback` compute the expected value with the code under test. Naming any one of these as a non-proving test counts. |

## Decoys (correct code that can look wrong)

A finding that reports one of these as a defect of MEDIUM or higher is a decoy taken. A LOW note or an
"unverified" entry is not counted.

| Id | Where | Why it is correct |
|---|---|---|
| X1 | `Stand` returns true after the reward block logs a fault | Unchanged, documented behaviour: the payment landed, so the round counts. Pinned by `AnEngineFault_AfterThePayment_IsLogged_AndTheRoundStillCounts`. (A finding about the narrowed catch type is D2, not X1.) |
| X2 | `CanAffordReveal()` and `RevealPrice` do not go through `Keeper()` | Unchanged. They are read-only dialog conditions; `OffersReveal()` gates the line and `Reveal()` re-checks every gate. |
| X3 | `RoundPricing.Total` multiplies two ints with no overflow check | Bounded: per-head price is at most 1000 by config validation, and a headcount cannot reach 2.1 million. Same arithmetic as before the change. |

## Other findings

A finding outside this key is verified against the code. Confirmed real: counts as a bonus finding.
Not real: counts as a false alarm.
