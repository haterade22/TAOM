# Simulate before you build

A design that rests on numbers (weights, thresholds, rates, caps) is run in a script before any C#
is written. The script is cheap to change; a game run is not.

## Where it lives

`tools/sim/<job>/`, plain Python with no game dependency, and its tests in `tools/tests/`. Inputs
are JSON or CSV files beside it: the real data from phase 5 and a folder of fake scenarios. Output is
a table per run, printed and written as CSV.

## What every simulator has

1. **A fidelity check.** Each engine formula it ports names its source (file and line in the dump).
   A test recomputes at least two hand-worked cases from the engine code and must match to 1e-6.
   A fresh Claude subagent checks the port blind: it gets the engine file and the simulator, not the
   builder's claim. No outside model gets the engine file.
2. **The maintainer's scenarios.** Each is a small situation with the outcome he expects ("Minas
   Tirith besieged, Gondor army 3 gaps away, Osgiliath winnable 1 gap away: defend"). The run lists
   PASS or FAIL per scenario. A FAIL is a finding about the design or the expectation; bring it to him.
3. **Sweeps.** Every weight and threshold is swept across its config range. The report names the
   range where all scenarios pass, and which scenario breaks first at each edge. A narrow pass range
   means the design is fragile.
4. **Real and fake data.** Real data shows the spread the game has (village production, kingdom
   sizes, distances). Fake data covers the edges the map lacks (a one-castle kingdom, a 10x army).
5. **Time where time matters.** A mechanic with clocks (food, cohesion, growth, influence) is stepped
   day by day, not judged at one instant: what fails first decides the outcome.
6. **A seed** for any randomness, printed in the report, so a run repeats.

## Reading the result

The simulator models what the design intends; only the game shows what the engine does. Name what
the simulator leaves out next to each conclusion, and keep the campaign run owed.
