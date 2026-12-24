import bpy, os, re
from mathutils import Matrix, Quaternion
B="/home/user/fdht/NurmadogUnity/Assets/Nurmadog/Resources"
BONE=lambda n:"mixamorig:"+n
def rename_rig(arm):
    def m(n): return n if n.startswith("mixamorig:") else "mixamorig:"+n
    for b in arm.data.bones: b.name=m(b.name)
    for o in bpy.data.objects:
        if o.type=='MESH':
            for vg in o.vertex_groups: vg.name=m(vg.name)

for state, srcname in [("walk_left","standing-walk-left"),("walk_right","standing-walk-right")]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=B+"/Characters/Sery.fbx")
    our=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
    rename_rig(our)
    bpy.ops.object.select_all(action='DESELECT'); our.select_set(True)
    bpy.context.view_layer.objects.active=our
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.import_scene.fbx(filepath=f"/tmp/anims/{srcname}.fbx")
    src=[o for o in bpy.data.objects if o.type=='ARMATURE' and o is not our][0]
    act=src.animation_data.action
    # re-target
    Q_OUR={b.name:(our.matrix_world @ b.matrix_local).to_quaternion() for b in our.data.bones}
    fmap={}
    for l in act.layers:
        for s in l.strips:
            for cb in s.channelbags:
                for fc in cb.fcurves:
                    mm=re.match(r'pose\.bones\["([^"]+)"\]\.rotation_quaternion$',fc.data_path)
                    if mm: fmap.setdefault(mm.group(1),{})[fc.array_index]=fc
    nb=0
    for bone,comps in fmap.items():
        if bone not in Q_OUR or len(comps)!=4: continue
        Qsrc_rest=(src.matrix_world @ src.data.bones[bone].matrix_local).to_quaternion()
        K=Q_OUR[bone].inverted() @ Qsrc_rest
        times=sorted({round(kp.co.x,4) for ai in range(4) for kp in comps[ai].keyframe_points})
        vals={ai:[] for ai in range(4)}
        for t in times:
            q=Quaternion((comps[0].evaluate(t),comps[1].evaluate(t),comps[2].evaluate(t),comps[3].evaluate(t)))
            qn=K @ q.to_matrix().to_quaternion()
            for ai in range(4): vals[ai].append(qn[ai])
        for ai in range(4):
            fc=comps[ai]; fc.keyframe_points.clear()
            for t,v in zip(times,vals[ai]): fc.keyframe_points.insert(t,v)
        nb+=1
    # drop loc/scale
    for l in act.layers:
        for s in l.strips:
            for cb in s.channelbags:
                for fc in list(cb.fcurves):
                    if fc.data_path.endswith(".location") or fc.data_path.endswith(".scale"):
                        cb.fcurves.remove(fc)
    act.name=state
    slot=None
    for l in act.layers:
        for s in l.strips:
            for cb in s.channelbags:
                if cb.fcurves: slot=cb.slot; break
    our.animation_data_create()
    our.animation_data.action=act
    if slot: our.animation_data.action_slot=slot
    bpy.ops.object.select_all(action='DESELECT')
    our.select_set(True); bpy.context.view_layer.objects.active=our
    out=f"{B}/Animations/{state}.fbx"
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, apply_scale_options='FBX_SCALE_ALL',
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
        object_types={'ARMATURE'}, use_mesh_modifiers=False)
    print("BUILT",state,os.path.getsize(out),"bones",nb)
