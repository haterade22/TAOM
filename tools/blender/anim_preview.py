"""Play a game animation clip on a rig in Blender, to judge weight paint and deformation before a
Modding Kit import. Any skeleton of any module: the base game's human, a TAOM creature or mount.

IN AN OPEN BLENDER (the Blender MCP's `execute_blender_code`, or the Python console):

    import sys; sys.path.insert(0, r"E:/repos/TAOM/tools/blender")
    import anim_preview
    report = anim_preview.apply_clip(bpy.data.objects["Armature"], "human_skeleton", "walk_forward")
    anim_preview.restore(bpy.data.objects["Armature"])        # the rig's own action back, the preview removed
    anim_preview.clip_names("horse_skeleton", contains="gallop")
    anim_preview.make_armature("human_skeleton")              # the game's skeleton as a reference armature

`apply_clip` writes one key per scene frame into a new action named `preview:<clip>` and sets the
scene frame range to it. The rig's own action, its bones' rotation modes and the scene range are
remembered on the first call and given back by `restore`. Applying another clip replaces the
preview. `modules=("Native", "LOTRLOME_Armory")` adds a module's packages to the search; the first
module that has a skeleton or clip of a name wins.

The report names the bones matched, the rig bones with no game bone (they keep their rest pose) and
the game bones the rig lacks, the size ratio and the facing found. The math and its tests are in
tools/anim_retarget.py; the package reader is tools/tpac_anim.py.

HEADLESS (Windows, Blender from the Microsoft Store: the launcher detaches, so read the report file):

    "%LOCALAPPDATA%\\Microsoft\\WindowsApps\\blender-launcher.exe" -b <rig.blend> -P tools/blender/anim_preview.py -- ^
        --armature <object name> --skeleton <skeleton> --clip <clip> --out <folder> [--modules Native ...] ^
        [--mode aim|delta] [--save <copy.blend>]
    "...\\blender-launcher.exe" -b --factory-startup -P tools/blender/anim_preview.py -- --selftest ^
        --skeleton human_skeleton --clip walk_forward --out <folder>

`--out` gets `_report/DONE.txt` (tools/blender/blender_job.py): "ok" with the report, or "error"
with the trace. The source .blend is never saved; `--save` writes a copy with the preview in it.

`--selftest` proves the whole chain inside Blender: it builds an armature from the game skeleton,
applies the clip, and on every frame compares each pose bone's head, as Blender evaluates it, with
the game's own bone position. The report holds the largest difference in metres; over 1 mm fails.

Limits. Bones are matched by name. Twist bones play as stored: in many human clips the game does not
animate `*_twist1` while the hand rolls, so a wrist can look twisted here; what the game does at run
time is not known. Additive clips (`*_adder`) are layers and look broken alone. A clip whose master
animation is in a module you did not name is not found.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
sys.path.insert(0, HERE)

import numpy as np  # noqa: E402

import anim_retarget as ar  # noqa: E402
import tpac_anim as ta  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402

PREVIEW_PREFIX = "preview:"
_LIBRARIES = {}


def library(modules=("Native",), game=None):
    """The package library for these modules, scanned once per Blender session."""
    key = (str(game or game_dir(DEFAULT_GAME_ROOT)), tuple(modules))
    if key not in _LIBRARIES:
        _LIBRARIES[key] = ta.Library.for_modules(key[0], key[1])
    return _LIBRARIES[key]


def clip_names(skeleton_name, contains="", modules=("Native",)):
    return [c.name for c in library(modules).clips_for(skeleton_name) if contains.lower() in c.name.lower()]


def target_of(arm_obj):
    """The armature's rest pose as an anim_retarget.Target, parents first."""
    bones = list(arm_obj.data.bones)
    order, seen = [], set()

    def visit(bone):
        if bone.name not in seen:
            if bone.parent:
                visit(bone.parent)
            seen.add(bone.name)
            order.append(bone)
    for bone in bones:
        visit(bone)
    index = {b.name: i for i, b in enumerate(order)}
    rest = [np.array(b.matrix_local) for b in order]
    return ar.Target([b.name for b in order], [index[b.parent.name] if b.parent else -1 for b in order],
                     np.stack([m[:3, :3] for m in rest]), np.stack([m[:3, 3] for m in rest]))


def _remember(arm_obj, scene):
    if "taom_preview_modes" in arm_obj:
        return
    data = arm_obj.animation_data
    arm_obj["taom_preview_action"] = data.action.name if data and data.action else ""
    arm_obj["taom_preview_modes"] = {pb.name: pb.rotation_mode for pb in arm_obj.pose.bones}
    arm_obj["taom_preview_range"] = [scene.frame_start, scene.frame_end]


def apply_clip(arm_obj, skeleton_name, clip_name, modules=("Native",), mode=ar.AIM, start=1, in_place=False, game=None):
    """Key the clip onto the armature, one key per scene frame from `start`. Returns the report dict."""
    import bpy
    scene = bpy.context.scene
    lib = library(modules, game)
    skeleton, clip = lib.skeleton(skeleton_name), lib.clip(clip_name)
    animation = lib.animation(clip.master_guid)
    if animation.skeleton_guid != skeleton.guid:
        raise ta.AnimError(f"clip {clip_name} is for another skeleton than {skeleton_name}")
    fps = scene.render.fps / scene.render.fps_base
    rotations, root = ta.sample(skeleton, animation, ta.clip_times(clip, fps))
    if in_place:
        root = root.copy()
        root[:, :2] = 0
    target = target_of(arm_obj)
    result = ar.solve(skeleton, rotations, root, target, mode=mode)
    if not result.names:
        raise ta.AnimError(f"no bone of {arm_obj.name} has the name of a {skeleton_name} bone")

    _remember(arm_obj, scene)
    data = arm_obj.animation_data_create()
    old = data.action
    action = bpy.data.actions.new(PREVIEW_PREFIX + clip_name)
    data.action = action
    if old and old.name.startswith(PREVIEW_PREFIX) and old.users == 0:
        bpy.data.actions.remove(old)
    bones = [arm_obj.pose.bones[n] for n in result.names]
    for pb in bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0, 0, 0)
    root_pb = arm_obj.pose.bones[result.root_bone] if result.root_bone else None
    frames = result.quats.shape[0]
    for f in range(frames):
        for k, pb in enumerate(bones):
            pb.rotation_quaternion = result.quats[f, k]
            pb.keyframe_insert("rotation_quaternion", frame=start + f)
        if root_pb is not None:
            root_pb.location = result.locations[f]
            root_pb.keyframe_insert("location", frame=start + f)
    scene.frame_start, scene.frame_end = start, start + frames - 1
    scene.frame_set(start)
    return {"clip": clip_name, "skeleton": skeleton_name, "action": action.name, "frames": frames, "fps": fps,
            "matched": len(result.names), "rig_bones_without_game_bone": result.unmatched_rig,
            "game_bones_the_rig_lacks": result.unmatched_game, "scale": round(result.scale, 4),
            "facing": np.round(result.facing, 3).tolist(), "root_bone": result.root_bone}


def restore(arm_obj):
    """Remove the preview and give the rig its own action, rotation modes and the scene range back."""
    import bpy
    if "taom_preview_modes" not in arm_obj:
        return False
    data = arm_obj.animation_data
    preview = data.action if data else None
    own = bpy.data.actions.get(arm_obj["taom_preview_action"]) if arm_obj["taom_preview_action"] else None
    if data:
        data.action = own
    if preview and preview.name.startswith(PREVIEW_PREFIX) and preview.users == 0:
        bpy.data.actions.remove(preview)
    for name, rotation_mode in dict(arm_obj["taom_preview_modes"]).items():
        pb = arm_obj.pose.bones.get(name)
        if pb:
            pb.rotation_mode = rotation_mode
            pb.rotation_quaternion = (1, 0, 0, 0)
            pb.location = (0, 0, 0)
    scene = bpy.context.scene
    scene.frame_start, scene.frame_end = list(arm_obj["taom_preview_range"])
    for key in ("taom_preview_action", "taom_preview_modes", "taom_preview_range"):
        del arm_obj[key]
    return True


def make_armature(skeleton_name, modules=("Native",), name=None, game=None):
    """The game skeleton as a Blender armature in game space (Z up, the creature faces +Y). A bone's tail points
    at its first child, or continues its parent's direction."""
    import bpy
    skeleton = library(modules, game).skeleton(skeleton_name)
    _, heads = ta.fk(skeleton.parents, skeleton.rest_rot, skeleton.rest_pos)
    arm = bpy.data.armatures.new(name or skeleton_name)
    obj = bpy.data.objects.new(name or skeleton_name, arm)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    made = []
    for i, bone_name in enumerate(skeleton.names):
        bone = arm.edit_bones.new(bone_name)
        parent = skeleton.parents[i]
        child = next((k for k, p in enumerate(skeleton.parents) if p == i), None)
        if child is not None and np.linalg.norm(heads[child] - heads[i]) > 1e-4:
            reach = heads[child] - heads[i]
        elif parent >= 0 and np.linalg.norm(heads[i] - heads[parent]) > 1e-4:
            reach = (heads[i] - heads[parent]) * 0.5
        else:
            reach = np.array([0.0, 0.05, 0.0])
        bone.head, bone.tail = heads[i], heads[i] + reach
        if parent >= 0:
            bone.parent = made[parent]
        made.append(bone)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def selftest(skeleton_name, clip_name, modules=("Native",), game=None):
    """Build the game skeleton, apply the clip, and compare Blender's evaluated bone heads with the game's own
    bone positions on every frame. Returns the report with `max_error_m`; raises when it is over 1 mm."""
    import bpy
    obj = make_armature(skeleton_name, modules, game=game)
    report = apply_clip(obj, skeleton_name, clip_name, modules, game=game)
    lib = library(modules, game)
    skeleton, clip = lib.skeleton(skeleton_name), lib.clip(clip_name)
    scene = bpy.context.scene
    fps = scene.render.fps / scene.render.fps_base
    rotations, root = ta.sample(skeleton, lib.animation(clip.master_guid), ta.clip_times(clip, fps))
    _, want = ta.fk(skeleton.parents, rotations, skeleton.rest_pos, root)
    worst, where = 0.0, ""
    for f in range(report["frames"]):
        scene.frame_set(scene.frame_start + f)
        bpy.context.view_layer.update()
        for i, bone_name in enumerate(skeleton.names):
            got = np.array(obj.pose.bones[bone_name].head)
            error = float(np.linalg.norm(got - want[f, i]))
            if error > worst:
                worst, where = error, f"{bone_name} on frame {f}"
    report.update(max_error_m=worst, worst_at=where, bones=len(skeleton.names), blender=bpy.app.version_string)
    if worst > 0.001:
        raise AssertionError(f"Blender puts {where} {worst:.4f} m from the game's position")
    if not restore(obj) or (obj.animation_data and obj.animation_data.action):
        raise AssertionError("restore did not remove the preview action")
    report["restored"] = True
    return report


def main():
    import argparse

    import bpy

    import blender_job
    args = blender_job.script_args()
    out_dir = blender_job.flag_value(args, "--out") or os.getcwd()
    with blender_job.job(blender_job.report_path(out_dir)) as report:
        ap = argparse.ArgumentParser(prog="anim_preview.py")
        ap.add_argument("--out", required=True)
        ap.add_argument("--skeleton", required=True)
        ap.add_argument("--clip", required=True)
        ap.add_argument("--armature")
        ap.add_argument("--modules", nargs="+", default=["Native"])
        ap.add_argument("--mode", choices=[ar.AIM, ar.DELTA], default=ar.AIM)
        ap.add_argument("--save", help="write a copy of the .blend with the preview in it")
        ap.add_argument("--selftest", action="store_true")
        a = ap.parse_args(args)
        if a.selftest:
            report.update(selftest(a.skeleton, a.clip, tuple(a.modules)))
        else:
            arm_obj = bpy.data.objects.get(a.armature or "")
            if arm_obj is None or arm_obj.type != "ARMATURE":
                raise ValueError(f"--armature {a.armature!r} is not an armature object in this file")
            report.update(apply_clip(arm_obj, a.skeleton, a.clip, tuple(a.modules), a.mode))
            if a.save:
                if bpy.data.filepath and os.path.abspath(a.save) == os.path.abspath(bpy.data.filepath):
                    raise ValueError("--save is the source file; give another path")
                bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(a.save), copy=True)
                report["saved"] = os.path.abspath(a.save)


if __name__ == "__main__":
    main()
