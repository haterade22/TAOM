"""Headless Blender step of tools/tpac_write_mesh.py (#1676): an FBX's meshes as submesh arrays.

    blender-launcher.exe -b -P tools/blender/mesh_to_arrays.py -- --fbx <file.fbx> --bones <bones.json> --out <work folder>

Imports the FBX into an empty scene and runs the add-on's own converter
(tools/mesh_package/vendor/bannerlord_blender_mesh.py, unchanged) on every mesh object, in Blender
world space. It writes `<out>/arrays.npz` and the report `<out>/_report/DONE.txt`, and nothing
else. The frame, the weld, the names and the materials are tools/mesh_package/arrays.py, outside
Blender, where they are tested.

`--bones` is a JSON file {"names": [bone names in the skeleton's order]}: the converter maps a
vertex group to a bone index by name. Each armature's bone heads in world space go into the
arrays file, for the frame fit.
"""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PACKAGE = os.path.join(os.path.dirname(HERE), "mesh_package")
for folder in (HERE, PACKAGE, os.path.join(PACKAGE, "support"), os.path.join(PACKAGE, "vendor")):
    if folder not in sys.path:
        sys.path.insert(0, folder)

import blender_job as bj  # noqa: E402


def main():
    args_in = bj.script_args()
    out = bj.flag_value(args_in, "--out") or os.getcwd()
    with bj.job(bj.report_path(out)) as report:
        ap = argparse.ArgumentParser()
        ap.add_argument("--fbx", required=True)
        ap.add_argument("--bones", required=True)
        ap.add_argument("--out", required=True)
        ap.add_argument("--importer", choices=("new", "legacy"), default="new")
        a = ap.parse_args(args_in)

        import bpy
        import arrays
        import bannerlord_blender_mesh as converter

        with open(a.bones, encoding="utf-8") as fh:
            names = json.load(fh)["names"]
        bpy.ops.wm.read_factory_settings(use_empty=True)
        before = set(bpy.data.objects)
        if a.importer == "legacy":
            bpy.ops.import_scene.fbx(filepath=a.fbx)
        else:
            bpy.ops.wm.fbx_import(filepath=a.fbx)
        report["importer"] = a.importer
        meshes = sorted((o for o in bpy.data.objects if o not in before and o.type == "MESH"), key=lambda o: o.name)
        if not meshes:
            raise RuntimeError("no mesh object in " + a.fbx)
        scale = bpy.context.scene.unit_settings.scale_length
        report["blender"] = bpy.app.version_string
        report["scale_length"] = scale

        subs, rows, armatures = [], [], {}
        for obj in meshes:
            arm = next((m.object for m in obj.modifiers if m.type == "ARMATURE" and m.object is not None), None)
            if arm is not None and arm.name not in armatures:
                armatures[arm.name] = {b.name: list((arm.matrix_world @ b.head_local) * scale) for b in arm.data.bones}
            got = converter.object_submeshes(obj, names, scale, armature=None)
            for s in got:
                s["object"] = obj.name
            subs.extend(got)
            rows.append({"object": obj.name, "armature": arm.name if arm is not None else None, "submeshes": len(got),
                         "skinned": bool(got) and got[0].get("W") is not None})
        report["objects"] = rows
        arrays.save_arrays(os.path.join(a.out, "arrays.npz"), subs,
                           {"fbx": os.path.abspath(a.fbx), "objects": rows, "armatures": armatures,
                            "blender": bpy.app.version_string})
        report["submeshes"] = len(subs)


main()
