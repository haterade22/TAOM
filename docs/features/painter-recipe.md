# Painter material recipe

## Overview

`tools/painter/painter_recipe.py` writes the fill layers of one group of an open Substance Painter project to a JSON
file (a recipe), and builds a recipe again as a new group in any project, from the stock shelf of this computer.
It is a tool for artists' work and for our own stacks: a material that reads well on one asset can go onto the next
one by one command.

## Why this exists

- **Before:** `painter_stacks.py` builds five fixed recipes written in code, each mask one effect. A stack with 18
  layers and masks of 16 effects, as the best artists' projects have, could not be written by hand in that form.
- **The trial behind it** (2026-11-30, record
  [2026-11-30-painter-stacks-armour.md](../knowledge/teardowns/2026-11-30-painter-stacks-armour.md), section "The
  trial"): a steel written from a table of layer roles came out chrome white. The same steel replayed from the
  layer data, with the maps below, matched the artist's layers one by one.
- **Without it:** each new material is written again in code, and what a good stack holds in its content effects,
  anchors and generator inputs is lost.

## How it works

One file. The maps at its top are pure Python and have tests; the rest runs inside Painter through
`painter_run.py`.

```
open project --export--> recipe.json --build--> a new group in any project
                              |                      ^
                              |                 stock shelf of this computer
                         calibration.json (optional)
```

A recipe layer holds its channels (a colour, or a resource with parameters), the blend mode and opacity of each
channel, the projection, the content effects, and the mask: every effect with its resource, parameters, blend,
projection, anchor points and the image inputs of a generator.

Build maps an older project's resources to the stock shelf:

| Difference | Example | Handled by |
|---|---|---|
| Another name | `grunge_map_004/ratio_grunge_map_004` is `noise_grunge_map_004/grunge_map_004`; `fx_blur` is `blur` | `stock_name` |
| Letter case of a parameter | `Balance` and `balance` | `map_params` |
| The older mask editor | `curv` is `curvature_opacity`; 72 names | `EDITOR`, used only for the stock mask editor |
| Another result with the same numbers | `grunge_dust_spread` is brighter: on one layer half the Balance gave the old result | a calibration file, fitted per layer |

A layer that the stock shelf cannot build is skipped, and `RESULT` gives the reason (`skip_reason`).

## Usage

Painter must run with remote scripting, with the project open
([substance-painter-mcp-setup.md](../reference/substance-painter-mcp-setup.md)).

```
python tools/painter/painter_run.py tools/painter/painter_recipe.py --arg do=export --arg group=<group> --arg out=<file>
python tools/painter/painter_run.py tools/painter/painter_recipe.py --arg do=build --arg recipe=<file> --arg name=<new group>
```

Build also takes `into=<group>` (build inside an existing group, so that group's mask applies), `set=<texture set>`
and `calibration=<file>`. A calibration file:

```json
{ "*/grunge_dust_spread": {"Balance": ["x", 0.5]}, "grunge/noise_cells_1": {"scale": 20} }
```

The key is `<layer name or *>/<resource base name>`, with the base name as the recipe holds it (the source
project's name). A value replaces the parameter; `["x", f]` multiplies it. The `*` key acts first, then the
layer's key.

Build removes a group of the same name first, so a second run replaces the first.

## Limits and traps

- **A recipe made from an artist's project is a copy of that artist's work.** Keep it out of this repository, which
  is public. The steel recipe of the trial is on the build machine only.
- A recipe cannot hold paint strokes, a colour selection mask, a bitmap of the project, or an anchor that another
  layer defines. Build skips such a layer. A fill effect on a layer's content and the mask of an inner group are
  left out, and the layer is built: `notes` says so.
- A parameter that is text or a vector is not in a recipe. No note names it.
- If a layer fails during a build, its half-built fill is removed and `skipped` holds the error. A failure before
  the first layer leaves the old group of that name deleted.
- The API does not say which anchor a generator input reads. Export takes the nearest visible anchor below the
  generator in the same mask (`anchor_below`). The three masks of the trial have one anchor each, so a mask with
  two anchors, or an input that reads another layer's anchor, is not proven.
- A fill colour is written as sRGB. The same numbers as working space gave a chrome white steel (Painter 12.2.0).
- A recipe carries no number for the stock version of a resource. A new Painter version can change a result: build
  on a known mesh and compare.
- Build drops a channel that the target texture set does not have, and says so in `notes`.
- Not checked: more than one texture set in one run, UDIMs, a project with another shader than metallic roughness.

## How to check a build against its source

Not by eye alone. The trial used two probes (on the build machine, not yet in the repository):

1. The effect of each layer alone, source against build: the mean change of colour, roughness, metalness and height
   over the material's area, and the correlation of the two changes.
2. For a layer that differs: cut both mask chains after each effect and compare the coverage. The first stage that
   differs names the resource.

## Tests

`python -m unittest tools.tests.test_painter_recipe` covers `stock_name`, `map_params`, `skip_reason`,
`anchor_below` and `calibrated`. The Painter side has no unit test. Its check was the trial: an export of 27 layers, a build of 18,
the same viewport picture as the hand-run replay (mean difference 0.0 of 255), and a build on a second project.

## How to verify in game

Not applicable: the tool writes Painter layers, and no game file changes. Check a build in Painter against its
source as the section above says, then judge the exported textures on the asset in the Kit.
