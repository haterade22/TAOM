# Illustrated edition of the settlement scene guide

The text is [recipe-build-a-settlement-scene.md](../../../docs/modding/recipe-build-a-settlement-scene.md), and it is the
only source. This kit draws its cards in the look of the supporters' newsletter and builds one HTML page with the
pictures inside.

| File | What it does |
|---|---|
| `_src/gen_cards.py` | Writes the twelve cards as `_src/<name>.html`. Change the guide first, then the card |
| `_src/build_guide.py` | Turns the guide into `scene-guide.html`, and puts a card at each `*[Picture NN: ...]*` line |
| `_base.css`, `render.py` | Not here: copy them from the newest newsletter edition (`tools/newsletter/<edition>/_src/`) |

## Build it

1. Make a working folder outside the repo, for example `E:\TAOM_Patreon\scene-guide\_src\`. Copy the two scripts and the
   two newsletter files into it.
2. Run `python gen_cards.py`, then `python render.py`. The cards go to `images/`.
3. Look at every card that changed.
4. Run `python build_guide.py --doc <repo>\docs\modding\recipe-build-a-settlement-scene.md`.

The numbers come from `python tools/scene_census.py`. When the game updates, run the census again before you print them.
