"""A material recipe for Painter: export the fill layers of one group to a JSON file, and build a recipe again from
the stock shelf in any project. Painter-side script (run through painter_run.py); the maps at the top are pure.

    python tools/painter/painter_run.py tools/painter/painter_recipe.py \\
        --arg do=export --arg group=SM_Metal_Dain_01 --arg out=E:/.../steel.recipe.json
    python tools/painter/painter_run.py tools/painter/painter_recipe.py \\
        --arg do=build --arg recipe=E:/.../steel.recipe.json --arg name="TAOM steel" [--arg into=<group>]

ARGS: do ("export" or "build"); set (texture set name, default the first).
  export: group (name of the group to read, at any depth), out (the recipe file).
  build:  recipe (the file), name (the new group), into (an existing group to build inside, so its mask applies;
          default the top of the stack), calibration (a JSON file, optional; see calibrated()).
RESULT: export: the layer count and what the recipe cannot hold. build: the layers built, the layers skipped with
the reason, and the notes (parameters and inputs the stock shelf does not have).

A recipe made from an artist's project is a copy of that artist's work: keep it out of the repository.
What a recipe cannot hold: paint strokes, colour selection masks, bitmaps of the project, an anchor that another
layer defines, and the mask of an inner group. A layer that needs one of the first four is skipped at build with
the reason. A fill effect on a layer's content is left out and the layer is built: RESULT notes it.

Why the maps: a project made in an older Painter holds older versions of the shelf resources. Their names differ
(grunge_map_004 is noise_grunge_map_004), the letter case of parameters differs (Balance), the mask editor has
other parameter names, and a few give another result with the same numbers (grunge_dust_spread is brighter: on one
layer half the Balance gave the old result). A calibration file holds the last kind. A fill colour is sRGB: the same numbers
tagged as working space gave a chrome white steel (Painter 12.2.0).
Feature doc: docs/features/painter-recipe.md.
"""
import json

ALIAS = {"fx_blur/blur": "blur/blur"}
# parameter names of the older mask editor -> the stock mask editor of Painter 12.2
EDITOR = {"invert_tex": "texutre_invert", "tex_blend_mode": "texture_blendmode", "scale_tex": "texture_scale",
          "tex_contrast": "texture_contrast", "tex_lum": "texture_brightness", "tex1_trip": "texture_triplanar",
          "tex1_trip_control": "texture_triplanar_contrast", "tex": "texture_opacity",
          "invert_tex_sec": "texture2_invert", "tex2_blend_mode": "texture2_blendmode", "tex2_scale": "texture2_scale",
          "tex2_contrast": "texture2_contrast", "tex2_lum": "texture2_brightness", "tex2_trip": "texture2_triplanar",
          "tex2_trip_control": "texture2_triplanar_contrast", "tex2": "texture2_opacity", "invert_ao": "ao_invert",
          "ao_blend_mode": "ao_blendmode", "ao": "ao_opacity", "invert_invert": "curvature_invert",
          "curv_blend_mode": "curvature_blendmode", "curv_contrast": "curvature_contrast",
          "curv_lum": "curvature_brightness", "curv": "curvature_opacity", "ws_blend": "ws_blendmode",
          "world_balance": "ws_balance", "ws_lum": "ws_brightness", "ws": "ws_opacity",
          "grad_invert": "position_invert", "Gradient_Direction_Balance": "position_balance",
          "grad_contrast": "position_contrast", "grad_lum": "position_brightness", "grad_blend": "position_blendmode",
          "Position_Gradient": "position_opacity", "thick_invert": "thickness_invert", "thick_blur": "thickness_blur",
          "Thickness_thick_Contrast": "thickness_contrast", "Thickness_thick_Luminosity": "thickness_brightness",
          "thick": "thickness_opacity"}
for _old, _new in (("Object_Space_Direction", "ws_direction"), ("Gradient_Direction", "position_direction")):
    for _a, _b in (("Right_to_Left", "rightleft"), ("Top_To_Bottom", "topbottom"), ("Front_to_Back", "frontback")):
        EDITOR[f"{_old}_{_a}_Invert"] = f"{_new}_{_b}_invert"
        EDITOR[f"{_old}_{_a}_Blending_Mode"] = f"{_new}_{_b}_blendmode"
        EDITOR[f"{_old}_{_a}"] = f"{_new}_{_b}_opacity"
for _k in ("Mode", "Sharp", "Fine", "Soft", "Medium", "Large", "Big", "Huge"):
    EDITOR["Curvature_" + _k] = "curvature_" + _k.lower()
for _k in ("Micro_Height", "Micro_Normal"):
    EDITOR["Micro_Details_" + _k] = "microdetails_" + _k.split("_")[1].lower()
for _k in ("Curvature_Type", "Curvature_Intensity", "Height_Details_Intensity", "AO_Radius", "AO_Depth"):
    EDITOR["Micro_Details_" + _k] = "microdetails_" + _k.lower()
STOCK_EDITOR_MARK = "texutre_invert"   # a parameter only the stock mask editor has (the misspelling is Adobe's)
INPUT_ALIAS = {"micro_height_1": "micro_height"}


def _tail(name):
    return name.split("/")[-1].replace("ratio_", "")


def stock_name(name, shelf):
    """The shelf resource that stands for `name` of an older project, or None. `shelf`: identifier names."""
    name = ALIAS.get(name, name)
    if name in shelf:
        return name
    tail, family = _tail(name), name.split("/")[0]
    for full in shelf:      # the same family, or the family with the "noise_" that newer shelves put before it
        if _tail(full) == tail and full.split("/")[0] in (family, "noise_" + family):
            return full
    return None


def map_params(params, have):
    """(keep, lost): the parameters that the stock resource has, under its own names, and the names it lacks.
    Numbers and colours are kept; a seed that is missing is not reported."""
    have = set(have)
    editor = STOCK_EDITOR_MARK in have
    lower = {k.lower(): k for k in have}
    keep, lost = {}, []
    for key, value in (params or {}).items():
        name = EDITOR.get(key, key) if editor else key
        name = name if name in have else lower.get(name.lower())
        if name is None:
            if not key.startswith("$"):
                lost.append(key)
        elif isinstance(value, (int, float)) or (isinstance(value, dict) and "Color" in value):
            keep[name] = value
    return keep, sorted(lost)


def skip_reason(layer, shelf):
    """Why a recipe layer cannot be built from the stock shelf, or None."""
    if not layer.get("visible", True):
        return "hidden in the source"
    mask = layer.get("mask")
    effects = [e for e in (mask or {}).get("effects", []) if e.get("visible", True)]
    if mask and not effects and mask.get("background") == "Black":
        return "a black mask with paint only"
    for e in effects:
        if e["kind"] == "colour_selection":
            return "a colour selection mask"
        if e["kind"] == "fill" and e.get("anchor"):
            return "a mask fill that reads the anchor " + str(e["anchor"])
        if e["kind"] in ("fill", "generator", "filter") and stock_name(e.get("resource") or "", shelf) is None:
            return "resource not in the stock shelf: " + str(e.get("resource"))
    for e in layer.get("content") or []:
        if e.get("visible", True) and e["kind"] == "filter" and stock_name(e.get("resource") or "", shelf) is None:
            return "filter not in the stock shelf: " + str(e.get("resource"))
    for ch, src in (layer.get("channels") or {}).items():
        if "colour" not in src and stock_name(src.get("resource") or "", shelf) is None:
            return f"channel {ch}: resource not in the stock shelf: {src.get('resource')}"
    return None


def calibrated(params, layer_name, resource, calibration):
    """`params` with the overrides for a stock resource whose result differs from the older version.
    calibration: {"<layer or *>/<resource base name>": {parameter: value or ["x", factor]}}. The base name is the
    one the recipe holds (the source project's name). The key for every layer acts first, then the layer's key."""
    out = dict(params)
    base = resource.split("/")[0]
    for key in ("*/" + base, layer_name + "/" + base):
        for name, value in (calibration or {}).get(key, {}).items():
            if isinstance(value, (list, tuple)):
                if len(value) != 2 or value[0] != "x":
                    raise ValueError(f"calibration {key} {name}: a list must be [\"x\", factor], got {value!r}")
                if name in out:
                    out[name] = out[name] * value[1]
            else:
                out[name] = value
    return out


def anchor_below(rows, index):
    """The name of the nearest visible anchor below effect `index`. `rows`: the effects of one mask, top first.
    The API does not name the anchor that a generator input reads; this is the assumption the export makes."""
    for row in rows[index + 1:]:
        if row.get("kind") == "anchor" and row.get("visible", True):
            return row.get("name")
    return None


# ---------------------------------------------------------------- Painter side
def _painter():
    import substance_painter.colormanagement as cm
    import substance_painter.layerstack as ls
    import substance_painter.resource as res
    import substance_painter.textureset as ts
    return cm, ls, res, ts


def _enum(value):
    return str(value).split(".")[-1]


def _plain(params):
    out = {}
    for k, v in (params or {}).items():
        if isinstance(v, bool):
            out[k] = int(v)
        elif isinstance(v, (int, float)):
            out[k] = v
        elif hasattr(v, "sRGB"):
            out[k] = {"Color": [round(x, 5) for x in v.sRGB]}
    return out


def _find_group(ls, nodes, name):
    for n in nodes:
        if isinstance(n, ls.GroupLayerNode):
            if n.get_name() == name:
                return n
            hit = _find_group(ls, n.sub_layers(), name)
            if hit is not None:
                return hit
    return None


def _stack(ts, args):
    sets = ts.all_texture_sets()
    pick = [s for s in sets if s.name() == args.get("set")] or sets[:1]
    return pick[0].all_stacks()[0]


def _projection_out(node):
    try:
        p = node.get_projection_parameters()
        uv = p.uv_transformation
        return {"mode": _enum(node.get_projection_mode()), "scale": list(uv.scale), "rotation": uv.rotation,
                "offset": list(uv.offset)}
    except Exception:
        return None


def _source_out(src, notes, where):
    """A channel or input source as recipe data, or None."""
    kind = type(src).__name__
    if kind == "SourceUniformColor":
        return {"colour": [round(x, 5) for x in src.get_color().sRGB]}
    if kind == "SourceSubstance":
        return {"resource": src.resource_id.name, "params": _plain(src.get_parameters())}
    notes.append(f"{where}: source {kind} not in the recipe")
    return None


def _effect_out(ls, e, in_mask, below, notes, where):
    row = {"visible": e.is_visible()}
    if isinstance(e, ls.AnchorPointEffectNode):
        row.update(kind="anchor", name=e.get_name())
        return row
    if isinstance(e, ls.LevelsEffectNode):
        p = e.get_parameters()
        row.update(kind="levels", levels={a: getattr(p, a) for a in ("input_min", "input_max", "gamma", "output_min",
                                                                     "output_max", "clamp")})
        if not in_mask:
            row["channel"] = _enum(e.affected_channel)
        return row
    kind = type(e).__name__
    if kind == "ColorSelectionEffectNode":
        row["kind"] = "colour_selection"
        return row
    if kind not in ("FillEffectNode", "GeneratorEffectNode", "FilterEffectNode"):
        row["kind"] = "paint" if "Paint" in kind else kind
        return row
    row["kind"] = {"FillEffectNode": "fill", "GeneratorEffectNode": "generator", "FilterEffectNode": "filter"}[kind]
    if in_mask:
        row["blend"] = [_enum(e.get_blending_mode()), e.get_opacity()]
    if row["kind"] == "fill" and not in_mask:
        notes.append(f"{where}: a fill effect on the content is not in the recipe")
        row["kind"] = "content_fill"
        return row
    try:
        src = e.get_source()
    except Exception:
        src = None
    if type(src).__name__ == "SourceReference" or src is None or not hasattr(src, "resource_id"):
        row["anchor"] = "another layer or a bitmap"        # the build skips the layer
        return row
    row["resource"] = src.resource_id.name
    # a bitmap (SourceBitmap) has a resource and no parameters
    row["params"] = _plain(src.get_parameters()) if hasattr(src, "get_parameters") else {}
    if row["kind"] == "fill":
        row["projection"] = _projection_out(e)
    if not in_mask and hasattr(e, "active_channels"):
        row["channels"] = sorted(_enum(c) for c in e.active_channels)
    inputs = {}
    for name in list(getattr(src, "image_inputs", []) or []):
        try:
            sub = src.get_source(name)
        except Exception:
            continue
        sub_kind = type(sub).__name__
        if sub_kind == "SourceReference":
            # the API does not name the anchor: a generator reads the anchor below it in the same mask
            inputs[name] = {"anchor": below}
        elif sub_kind == "SourceSubstance":
            inputs[name] = {"resource": sub.resource_id.name, "params": _plain(sub.get_parameters())}
    if inputs:
        row["inputs"] = inputs
    return row


def _effects_out(ls, effects, in_mask, notes, where):
    """Effects top first, as Painter lists them. An anchor input binds to the nearest anchor BELOW the effect."""
    effects = list(effects)
    kinds = [{"kind": "anchor", "name": x.get_name(), "visible": x.is_visible()}
             if isinstance(x, ls.AnchorPointEffectNode) else {"kind": "other"} for x in effects]
    return [_effect_out(ls, e, in_mask, anchor_below(kinds, i), notes, where) for i, e in enumerate(effects)]


def export(args):
    cm, ls, res, ts = _painter()
    stack = _stack(ts, args)
    group = _find_group(ls, ls.get_root_layer_nodes(stack), args["group"])
    if group is None:
        raise LookupError("no group named " + args["group"])
    notes, layers = [], []

    def walk(nodes, visible):
        for n in nodes:
            shown = visible and n.is_visible()
            if isinstance(n, ls.GroupLayerNode):
                if n.has_mask():
                    notes.append(f"{n.get_name()}: the mask of this inner group is not in the recipe")
                walk(n.sub_layers(), shown)
            elif isinstance(n, ls.FillLayerNode):
                where = n.get_name()
                row = {"name": where, "visible": shown, "channels": {}, "blend": {}, "projection": _projection_out(n)}
                for ch in n.active_channels:
                    key = _enum(ch)
                    try:
                        src = _source_out(n.get_source(ch), notes, where + "/" + key)
                    except Exception as exc:        # a fill in material mode has no source per channel
                        notes.append(f"{where}/{key}: {type(exc).__name__}")
                        src = None
                    row["channels"][key] = src or {"resource": None}
                    row["blend"][key] = [_enum(n.get_blending_mode(ch)), n.get_opacity(ch)]
                row["mask"] = None
                if n.has_mask():
                    row["mask"] = {"background": _enum(n.get_mask_background()),
                                   "effects": _effects_out(ls, n.mask_effects(), True, notes, where + " mask")}
                row["content"] = _effects_out(ls, n.content_effects(), False, notes, where + " content")
                layers.append(row)
            else:
                notes.append(f"{n.get_name()}: {type(n).__name__} not in the recipe")

    walk(group.sub_layers(), True)
    import substance_painter.application as app
    recipe = {"format": 1, "group": args["group"], "painter": app.version(), "layers": layers}
    with open(args["out"], "w", encoding="utf-8") as handle:
        json.dump(recipe, handle, indent=1)
    return {"out": args["out"], "layers": len(layers), "visible": sum(1 for x in layers if x["visible"]), "notes": notes}


def build(args):
    cm, ls, res, ts = _painter()
    with open(args["recipe"], encoding="utf-8") as handle:
        recipe = json.load(handle)
    calibration = {}
    if args.get("calibration"):
        with open(args["calibration"], encoding="utf-8") as handle:
            calibration = json.load(handle)
    ids = {}
    for usage in ("u:procedural", "u:texture", "u:generator", "u:filter"):
        for r in res.search(usage):
            if r.identifier().context == "starter_assets":
                ids.setdefault(r.identifier().name, r.identifier())
    shelf = list(ids)
    built, skipped, notes = [], [], []
    CT, BM = ls.ChannelType, ls.BlendingMode

    def rid(name):
        return ids[stock_name(name, shelf)]

    def colour(values):
        return cm.Color(values[0], values[1], values[2], cm.GenericColorSpace.sRGB)

    def set_params(source, params, layer_name, resource, where):
        keep, lost = map_params(calibrated(params or {}, layer_name, resource, calibration), source.get_parameters().keys())
        if lost:
            notes.append(f"{where}: {len(lost)} parameters not in the stock resource ({', '.join(lost[:4])})")
        if keep:
            source.set_parameters({k: (colour(v["Color"]) if isinstance(v, dict) else v) for k, v in keep.items()})

    def project(node, proj):
        if not proj:
            return
        node.set_projection_mode(getattr(ls.ProjectionMode, proj["mode"]))
        p = node.get_projection_parameters()
        p.uv_transformation.scale = list(proj["scale"])
        p.uv_transformation.rotation = proj.get("rotation", 0.0)
        p.uv_transformation.offset = list(proj.get("offset", [0.0, 0.0]))
        node.set_projection_parameters(p)

    def levels(node, values):
        p = node.get_parameters()
        for k, v in values.items():
            setattr(p, k, v)
        node.set_parameters(p)

    def effect(fill, stack_kind, e, anchors, lay):
        pos = ls.InsertPosition.inside_node(fill, stack_kind)
        where = lay["name"] + (" mask" if stack_kind == ls.NodeStack.Mask else " content")
        kind = e["kind"]
        if kind == "anchor":
            anchors[e["name"]] = ls.insert_anchor_point_effect(pos, e["name"])
            return
        if kind == "levels":
            node = ls.insert_levels_effect(pos)
            if e.get("channel"):
                if getattr(CT, e["channel"]) not in have_channels:
                    ls.delete_node(node)
                    return
                node.affected_channel = getattr(CT, e["channel"])
            levels(node, e["levels"])
            return
        if kind not in ("fill", "generator", "filter"):
            notes.append(f"{where}: {kind} not built")
            return
        if kind == "generator":
            node = ls.insert_generator_effect(pos, rid(e["resource"]))
        elif kind == "filter":
            node = ls.insert_filter_effect(pos, rid(e["resource"]))
        else:
            node = ls.insert_fill(pos)
            node.set_source(None, rid(e["resource"]))
            project(node, e.get("projection"))
        source = node.get_source()
        set_params(source, e.get("params"), lay["name"], e["resource"], where)
        have = list(getattr(source, "image_inputs", []) or [])
        for name, sub in (e.get("inputs") or {}).items():
            target = name if name in have else INPUT_ALIAS.get(name)
            if target is None:
                notes.append(f"{where}: input {name} not on the stock resource")
            elif "anchor" in sub:
                if sub["anchor"] in anchors:
                    source.set_source(target, anchors[sub["anchor"]])
                else:
                    notes.append(f"{where}: input {name} reads an anchor the recipe does not hold")
            elif stock_name(sub["resource"], shelf) is None:
                notes.append(f"{where}: input {name}: {sub['resource']} not in the stock shelf")
            else:
                source.set_source(target, rid(sub["resource"]))
                set_params(source.get_source(target), sub.get("params"), lay["name"], sub["resource"], where + " input")
        if e.get("blend"):
            node.set_blending_mode(getattr(BM, e["blend"][0]))
            node.set_opacity(e["blend"][1])
        if e.get("channels") and hasattr(node, "active_channels"):
            node.active_channels = {getattr(CT, c) for c in e["channels"]} & set(fill.active_channels)

    def layer(group, lay):
        f = ls.insert_fill(ls.InsertPosition.inside_node(group, ls.NodeStack.Substack))
        try:
            fill_layer(f, lay)
        except Exception:
            ls.delete_node(f)          # no half-built layer under a name that RESULT calls skipped
            raise

    def fill_layer(f, lay):
        f.set_name(lay["name"])
        channels = {ch: src for ch, src in lay["channels"].items() if getattr(CT, ch) in have_channels}
        dropped = sorted(set(lay["channels"]) - set(channels))
        if dropped:
            notes.append(f"{lay['name']}: the texture set has no channel {', '.join(dropped)}")
        f.active_channels = {getattr(CT, ch) for ch in channels}
        project(f, lay.get("projection"))
        for ch, src in channels.items():
            c = getattr(CT, ch)
            if "colour" in src:
                f.set_source(c, colour(src["colour"]))
            else:
                f.set_source(c, rid(src["resource"]))
                set_params(f.get_source(c), src.get("params"), lay["name"], src["resource"], lay["name"] + "/" + ch)
        for ch, (mode, opacity) in lay.get("blend", {}).items():
            if ch not in channels:
                continue
            f.set_blending_mode(getattr(BM, mode), getattr(CT, ch))
            f.set_opacity(opacity, getattr(CT, ch))
        for e in reversed([e for e in lay.get("content") or [] if e.get("visible", True)]):
            effect(f, ls.NodeStack.Content, e, {}, lay)
        mask = lay.get("mask")
        if mask:
            f.add_mask(getattr(ls.MaskBackground, mask["background"]))
            anchors = {}
            for e in reversed([e for e in mask["effects"] if e.get("visible", True)]):   # bottom first
                effect(f, ls.NodeStack.Mask, e, anchors, lay)

    stack = _stack(ts, args)
    have_channels = set(stack.all_channels().keys())
    name = args.get("name", "TAOM " + recipe.get("group", "recipe"))
    with ls.ScopedModification("recipe " + name):
        if args.get("into"):
            parent = _find_group(ls, ls.get_root_layer_nodes(stack), args["into"])
            if parent is None:
                raise LookupError("no group named " + args["into"])
            for n in list(parent.sub_layers()):
                if n.get_name() == name and isinstance(n, ls.GroupLayerNode):
                    ls.delete_node(n)
            group = ls.insert_group(ls.InsertPosition.inside_node(parent, ls.NodeStack.Substack))
        else:
            for n in list(ls.get_root_layer_nodes(stack)):
                if n.get_name() == name and isinstance(n, ls.GroupLayerNode):
                    ls.delete_node(n)
            group = ls.insert_group(ls.InsertPosition.from_textureset_stack(stack))
        group.set_name(name)
        for lay in reversed(recipe["layers"]):                     # bottom first; each layer goes on top
            why = skip_reason(lay, shelf)
            if why:
                skipped.append([lay["name"], why])
                continue
            try:
                layer(group, lay)
                built.append(lay["name"])
            except Exception as exc:
                skipped.append([lay["name"], f"ERROR {type(exc).__name__}: {exc}"])
    return {"group": name, "built": built, "skipped": skipped, "notes": notes}


if "ARGS" in globals():
    A = ARGS  # noqa: F821  (injected by painter_run.py)
    if A.get("do") not in ("export", "build"):
        raise ValueError("ARGS do must be export or build")
    RESULT = export(A) if A["do"] == "export" else build(A)
