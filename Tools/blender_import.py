"""
Nurmadog — Blender import helper.
Run inside Blender (Scripting workspace > Run Script) OR headless:
    blender --background --python Tools/blender_import.py -- <character_id> <output_blend>

Imports the generated OBJ (Tools/ObjModels/<id>.obj) and builds an armature
from the skeleton JSON (Tools/ObjModels/<id>_skeleton.json), assigning every
vertex to its nearest bones with smooth falloff so the mesh can be posed and
re-exported. Save the .blend to keep editing the fighters like any other model.
"""
import bpy
import json
import math
import os
import sys
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in dir() else os.getcwd()
OBJ_DIR = os.path.join(os.path.dirname(HERE), "Tools", "ObjModels") if os.path.basename(HERE) == "Tools" else HERE


def nearest_bones(vert, bones, segments):
    """Return up to 4 (bone_name, weight) for a vertex by distance to segments."""
    scored = []
    for (bname, a, b) in segments:
        pa, pb = Vector(a), Vector(b)
        ab = pb - pa
        t = 0.0 if ab.length < 1e-9 else max(0.0, min(1.0, (vert - pa).dot(ab) / ab.length_squared))
        closest = pa + ab * t
        d = (vert - closest).length
        scored.append((bname, d))
    scored.sort(key=lambda s: s[1])
    top = scored[:4]
    ws = [math.exp(-(d * d) / (2 * 0.09 ** 2)) + 1e-6 for _, d in top]
    tot = sum(ws)
    return [(name, w / tot) for (name, _), w in zip(top, ws)]


def build(char_id):
    obj_path = os.path.join(OBJ_DIR, char_id + ".obj")
    skel_path = os.path.join(OBJ_DIR, char_id + "_skeleton.json")
    with open(skel_path) as f:
        skel = json.load(f)
    bones = skel["bones"]
    pos = {b["name"]: Vector(b["pos"]) for b in bones}
    parent = {b["name"]: b["parent"] for b in bones}

    # clean scene
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)

    bpy.ops.wm.obj_import(filepath=obj_path)
    mesh_obj = bpy.context.selected_objects[0]
    mesh_obj.name = char_id

    # armature
    arm_data = bpy.data.armatures.new(char_id + "_armature")
    arm_obj = bpy.data.objects.new(char_id + "_rig", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones
    created = {}
    for b in bones:
        name = b["name"]
        p = pos[name]
        par = parent[name]
        if par >= 0:
            base = pos[bones[par]["name"]]
            direction = p - base
        else:
            direction = Vector((0, 0.1, 0))
        e = eb.new(name)
        e.head = p
        e.tail = p + direction.normalized() * 0.08 if direction.length > 1e-6 else p + Vector((0, 0, 0.08))
        if par >= 0:
            e.parent = created[bones[par]["name"]]
            e.use_connect = False
        created[name] = e
    bpy.ops.object.mode_set(mode="OBJECT")

    # segments for skinning (bone -> child bone), leaves point down the limb dir
    segments = []
    children = {}
    for b in bones:
        if b["parent"] >= 0:
            children.setdefault(bones[b["parent"]]["name"], []).append(b["name"])
    for b in bones:
        name = b["name"]
        kids = children.get(name, [])
        # pick the longest child segment as primary for weighting
        if kids:
            nxt = max(kids, key=lambda k: (pos[k] - pos[name]).length)
            segments.append((name, pos[name], pos[nxt]))
        else:
            d = (pos[name] - pos[parent[name]]) if parent[name] >= 0 else Vector((0, -1, 0))
            segments.append((name, pos[name], pos[name] + d.normalized() * 0.12))

    # vertex groups with smooth weights
    for b in bones:
        mesh_obj.vertex_groups.new(name=b["name"])
    for v in mesh_obj.data.vertices:
        weights = nearest_bones(v.co, bones, segments)
        for name, w in weights:
            if w > 0.001:
                mesh_obj.vertex_groups[name].add([v.index], w, "REPLACE")

    mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj
    mesh_obj.parent = arm_obj
    print("[Nurmadog] Built", char_id, "with armature. Save the .blend to edit.")


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    build(args[0] if args else "seriy")
    if len(args) > 1:
        bpy.ops.wm.save_as_mainfile(filepath=args[1])
