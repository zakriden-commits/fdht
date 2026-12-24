import bpy, math, os
from mathutils import Vector, Matrix

OUT = "/home/user/fdht/NurmadogUnity/Assets/Nurmadog/Resources/Characters/Referee.fbx"
TEX = "/home/user/fdht/NurmadogUnity/Assets/Nurmadog/Resources/Textures/referee_label.png"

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
    obj.parent = arm; obj.parent_type='BONE'; obj.parent_bone = bone_name
    obj.matrix_parent_inverse = bm.inverted() @ world
    obj.matrix_basis = Matrix.Identity(4)

def tint(mat, mul):
    if not mat.use_nodes: return
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None: return
    inp = bsdf.inputs["Base Color"]
    if inp.is_linked:
        src = inp.links[0].from_socket
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type='RGBA'; mix.blend_type='MULTIPLY'
        mix.inputs["Factor"].default_value=1.0
        mix.inputs[6].default_value=(mul[0],mul[1],mul[2],1.0)
        nt.links.new(src, mix.inputs[7])
        nt.links.new(mix.outputs[2], inp)
    else:
        c=inp.default_value
        inp.default_value=(c[0]*mul[0],c[1]*mul[1],c[2]*mul[2],c[3])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath="/tmp/assets/readyplayer.me.glb")
arm = find("Armature"); rename_rig(arm); arm.name="Armature"
for junk in ("Wolf3D_Headwear","Icosphere","Wolf3D_Hair"):
    o=find(junk)
    if o: bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); bpy.context.view_layer.objects.active=arm
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

# dark suit tint on outfit + body materials
for m in bpy.data.materials:
    n=m.name.lower()
    if "outfit" in n or "body" in n:
        tint(m, (0.16,0.17,0.22))
    elif "skin" in n:
        tint(m, (0.95,0.93,0.90))
    elif "beard" in n:
        tint(m, (0.25,0.22,0.20))

# label plane on chest
bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0,-0.19,1.44))
lab = bpy.context.view_layer.objects.active
lab.name="RefereeLabel"
lab.scale=(0.17,0.085,1.0)
lab.rotation_euler=(math.radians(90),0,0)
mat=bpy.data.materials.new("RefereeLabel"); mat.use_nodes=True
nt=mat.node_tree
bsdf=nt.nodes.get("Principled BSDF")
tex=nt.nodes.new("ShaderNodeTexImage")
tex.image=bpy.data.images.load(TEX)
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
if "Roughness" in bsdf.inputs: bsdf.inputs["Roughness"].default_value=0.6
lab.data.materials.append(mat)
bpy.ops.object.select_all(action='DESELECT')
lab.select_set(True); bpy.context.view_layer.objects.active=lab
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
w = Matrix.Translation(Vector((0.0,-0.195,1.44))) @ Matrix.Rotation(math.radians(90),4,'X')
bone_parent(lab, arm, "mixamorig:Spine2", w)

arm.scale=(0.98,0.98,1.03)
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); bpy.context.view_layer.objects.active=arm
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

bpy.ops.object.select_all(action='DESELECT')
def sel_tree(o):
    o.select_set(True)
    for c in o.children: sel_tree(c)
sel_tree(arm)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, apply_scale_options='FBX_SCALE_ALL',
    mesh_smooth_type='FACE', embed_textures=True, path_mode='COPY', add_leaf_bones=False,
    bake_anim=False, object_types={'ARMATURE','MESH'}, use_mesh_modifiers=True)
print("EXPORTED", OUT, os.path.getsize(OUT))
