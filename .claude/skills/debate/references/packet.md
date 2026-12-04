# Debate: <the fault in one line, with its number>

You are a senior <role> and an adversarial reviewer. Read only files in this checkout (or in this folder when
you have only copied files). Write nothing to disk. Run no build and no test suite.
A statement about the game engine that you cannot quote from a file here is UNVERIFIED: mark it so.

## The project

<Two or three sentences: what TAOM is, and the part of it that this question is about.>

Read these files first:

- `<path>`: <what it holds>

## What the maintainer wants (fixed, not open for debate)

1. <one wish for each line, in his sense and not in yours>

## The problem

<What happens now, measured, and how. What should happen. Say what each number counts, and which numbers come
from a model and which from the game.>

Why:

- <each cause, with its file and line or its number>

## The two plans

**Plan A.** <The exact values, key or seam, and the argument for it in two sentences.>

**Plan B.** <The same.>

<The result table: one row for "change nothing", one for each plan, the same columns. Under it: the number of
runs, the seeds and what the model leaves out.>

## What you owe

1. **Attack both plans.** For each: the strongest reason why it fails, with the second and the third consequence
   (on the other realms or troops, on the player, on the run time, on saved games). Quote file and line for each
   claim about our code or values.
2. **A better plan of your own.** Not "A and B". Give exact values, the place in the code or config, what it must
   change in the table above, and its cost at run time. A model must be able to test it.
3. **The trap.** One effect that none of the numbers above can show.
4. **The decision rule.** Which measured numbers would make you choose no change, plan A, plan B or your plan. Give
   thresholds.

Give at most 900 words. Order your points by weight. No praise and no summary of the task.
