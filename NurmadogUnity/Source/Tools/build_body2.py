import bpy, sys, math, os
from mathutils import Vector, Matrix, Quaternion

FIGHTERS = {
    "Sery":  dict(scale=(1.00,1.00,1.00), hair=(0.30,0.30,0.32), beard=0.0,  scar=False, patch=False),
    "Beliy": dict(scale=(0.86,0.90,0.99), hair=(0.05,0.045,0.04), beard=0.55, scar=False, patch=True),
    "Shram": dict(scale=(1.16,1.08,0.93), hair=(0.72,0.58,0.24), beard=1.0,  scar=True,  patch=False),
}
OUT = "/home/user/fdht/NurmadogUnity/Assets/Nurmadog/Resources/Characters"

def rename_rig(arm):
    def to_mix(n): return n if n.startswith("mixamorig:") else "mixamorig:"+n
    for b in arm.data.bones: b.name = to_mix(b.name)
    for o in bpy.data.objects:
        if o.type=='MESH':
            for vg in o.vertex_groups: vg.name = to_mix(vg.name)

def find(n): return bpy.data.objects.get(n)

def bone_parent(obj, arm, bone_name, world):
    bone = arm.data.bones.get(bone_name)
    bm = arm.matrix_world @ bone.matrix_local
    obj.parent = arm
    obj.parent_type = 'BONE'
    obj.parent_bone = bone_name
    obj.matrix_parent_inverse = bm.inverted() @ world
    obj.matrix_basis = Matrix.Identity(4)

def make_hair(arm, color):
    head = find("Wolf3D_Head")
    bpy.ops.object.select_all(action='DESELECT')
    head.select_set(True); bpy.context.view_layer.objects.active = head
    bpy.ops.object.duplicate()
    hair = bpy.context.view_layer.objects.active
    hair.name = "HairCap"; hair.data.name = "HairCapMesh"
    me = hair.data
    for p in me.polygons:
        c = p.center
        p.select = (c.z > 1.685 and (c.y < 0.055 or c.z > 1.725))
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='INVERT')
    bpy.ops.mesh.delete(type='FACE')
    bpy.ops.object.mode_set(mode='OBJECT')
    mat = bpy.data.materials.new("Hair")
    mat.use_nodes = True
    b = mat.node_tree.nodes.get("Principled BSDF")
    if b:
        b.inputs["Base Color"].default_value = (color[0],color[1],color[2],1.0)
        if "Roughness" in b.inputs: b.inputs["Roughness"].default_value = 0.8
    me.materials.clear(); me.materials.append(mat)
    for p in me.polygons: p.material_index = 0
    return hair

def scale_beard_about_chin(beard, factor):
    pts = [beard.matrix_world @ v.co for v in beard.data.vertices]
    chin = Vector((sum(p.x for p in pts)/len(pts), sum(p.y for p in pts)/len(pts), min(p.z for p in pts)))
    inv = beard.matrix_world.inverted()
    chin_local = inv @ chin
    for v in beard.data.vertices:
        v.co = chin_local + (v.co - chin_local) * factor

def build(fid):
    cfg = FIGHTERS[fid]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath="/tmp/assets/readyplayer.me.glb")
    arm = find("Armature"); rename_rig(arm); arm.name="Armature"
    for junk in ("Wolf3D_Headwear","Icosphere"):
        o = find(junk)
        if o: bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    make_hair(arm, cfg["hair"])
    beard = find("Wolf3D_Beard")
    if beard:
        if cfg["beard"] <= 0.0:
            bpy.data.objects.remove(beard, do_unlink=True)
        elif cfg["beard"] != 1.0:
            scale_beard_about_chin(beard, cfg["beard"])
    if cfg["patch"]:
        bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.052, depth=0.014, location=(0,0,1.80))
        patch = bpy.context.view_layer.objects.active
        patch.name = "WhitePatch"
        patch.rotation_euler = (math.radians(8), 0, 0)
        mat = bpy.data.materials.new("PatchWhite"); mat.use_nodes=True
        b = mat.node_tree.nodes.get("Principled BSDF")
        if b: b.inputs["Base Color"].default_value=(0.95,0.95,0.93,1.0)
        patch.data.materials.append(mat)
        bpy.ops.object.select_all(action='DESELECT')
        patch.select_set(True); bpy.context.view_layer.objects.active = patch
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        bone_parent(patch, arm, "mixamorig:Head", Matrix.Translation(Vector((0.0,0.015,1.805))) @ Matrix.Scale(1.0,4))
    if cfg["scar"]:
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.062,-0.118,1.70))
        scar = bpy.context.view_layer.objects.active
        scar.name = "Scar"
        scar.scale = (0.055,0.012,0.011)
        scar.rotation_euler = (math.radians(18), math.radians(12), math.radians(-22))
        mat = bpy.data.materials.new("ScarRed"); mat.use_nodes=True
        b = mat.node_tree.nodes.get("Principled BSDF")
        if b:
            b.inputs["Base Color"].default_value=(0.42,0.09,0.08,1.0)
            if "Roughness" in b.inputs: b.inputs["Roughness"].default_value=0.45
        scar.data.materials.append(mat)
        bpy.ops.object.select_all(action='DESELECT')
        scar.select_set(True); bpy.context.view_layer.objects.active = scar
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        w = Matrix.Translation(Vector((0.062,-0.118,1.70))) @ Euler((math.radians(18),math.radians(12),math.radians(-22)),'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((0.055,0.012,0.011,1.0))
        bone_parent(scar, arm, "mixamorig:Head", w)
    arm.scale = cfg["scale"]
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True); bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    out = os.path.join(OUT, fid + ".fbx")
    bpy.ops.export_scene.fbx(filepath=out, use_selection=False, apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE', embed_textures=True, path_mode='COPY', add_leaf_bones=False,
        bake_anim=False, object_types={'ARMATURE','MESH'}, use_mesh_modifiers=True)
    print("EXPORTED", out, os.path.getsize(out))

from mathutils import Euler
for fid in ["Sery","Beliy","Shram"]:
    build(fid)
