import bpy, os, re
from mathutils import Matrix, Quaternion

BASE = "/home/user/fdht/NurmadogUnity/Assets/Nurmadog/Resources"
BODY = BASE + "/Characters/Sery.fbx"
ANIMS = "/tmp/anims"
OUTDIR = BASE + "/Animations"
os.makedirs(OUTDIR, exist_ok=True)

CLIPS = [
 ("idle_fight","fight-idle",0),("idle_normal","standing-idle",0),("tired_idle","idle-crouching",0),
 ("walk_forward","standing-walk-forward",0),("walk_backward","standing-walk-back",0),
 ("walk_left","standing-walk-left",0),("walk_right","standing-walk-right",0),
 ("run_forward","standing-run-forward",0),("run_backward","standing-run-back",0),
 ("block","standing-block",0),("hit_head","standing-react-small-from-front",0),("hit_heavy","stunned",0),
 ("knockdown","falling",0),("lying","fallen",0),("getup","kip-up",0),
 ("getup_quick","standing-land-to-standing-idle",0),("ko","falling",0),
 ("celebrate_flip","front-flip",0),("sit_idle","kneeling-idle",0),
 ("u_punch_left_straight","standing-melee-punch",0),("u_punch_right_straight","standing-melee-punch",1),
 ("u_punch_left_hook","outward-slash",1),("u_punch_right_hook","outward-slash",0),
 ("u_punch_left_uppercut","uppercut_pistol",1),("u_punch_right_uppercut","uppercut_pistol",0),
 ("referee_idle","standing-idle-01",0),
]
MIRROR = Matrix(((-1,0,0),(0,1,0),(0,0,1)))

def rename_rig(arm):
    def to_mix(n): return n if n.startswith("mixamorig:") else "mixamorig:"+n
    for b in arm.data.bones: b.name = to_mix(b.name)
    for o in bpy.data.objects:
        if o.type=='MESH':
            for vg in o.vertex_groups: vg.name = to_mix(vg.name)

for state, srcname, mirror in CLIPS:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=BODY)
    our = [o for o in bpy.data.objects if o.type=='ARMATURE'][0]
    rename_rig(our)
    bpy.ops.object.select_all(action='DESELECT')
    our.select_set(True); bpy.context.view_layer.objects.active = our
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    Q_OUR = {b.name: (our.matrix_world @ b.matrix_local).to_quaternion() for b in our.data.bones}

    try:
        bpy.ops.import_scene.fbx(filepath=os.path.join(ANIMS, srcname + ".fbx"))
    except Exception as e:
        print("SKIP", state, repr(e)); continue
    src = None
    for o in bpy.data.objects:
        if o.type=='ARMATURE' and o is not our: src = o
    if src is None: print("SKIP", state, "no src armature"); continue
    act = src.animation_data.action if src.animation_data else None
    if act is None: print("SKIP", state, "no action"); continue

    cbs = [cb for l in act.layers for s in l.strips for cb in s.channelbags if cb.fcurves]
    fmap = {}
    for cb in cbs:
        for fc in cb.fcurves:
            m = re.match(r'pose\.bones\["([^"]+)"\]\.rotation_quaternion$', fc.data_path)
            if m: fmap.setdefault(m.group(1), {})[fc.array_index] = fc
    nb = 0
    for bone, comps in fmap.items():
        if bone not in Q_OUR or len(comps) != 4: continue
        Qsrc_rest = (src.matrix_world @ src.data.bones[bone].matrix_local).to_quaternion()
        K = Q_OUR[bone].inverted() @ Qsrc_rest
        # mirror in OUR rest frame (anatomical left/right), applied after retargeting
        N_our = Q_OUR[bone].inverted().to_matrix() @ MIRROR @ Q_OUR[bone].to_matrix()
        times = sorted({round(kp.co.x,4) for ai in range(4) for kp in comps[ai].keyframe_points})
        if not times: continue
        vals = {ai: [] for ai in range(4)}
        for t in times:
            q = Quaternion((comps[0].evaluate(t), comps[1].evaluate(t), comps[2].evaluate(t), comps[3].evaluate(t)))
            qret = K @ q.to_matrix().to_quaternion()
            qn = (N_our @ qret.to_matrix() @ N_our).to_quaternion() if mirror else qret
            for ai in range(4): vals[ai].append(qn[ai])
        for ai in range(4):
            fc = comps[ai]; fc.keyframe_points.clear()
            for t, v in zip(times, vals[ai]): fc.keyframe_points.insert(t, v)
        nb += 1
    for cb in cbs:
        for fc in [f for f in cb.fcurves if f.data_path.endswith(".location") or f.data_path.endswith(".scale")]:
            try: cb.fcurves.remove(fc)
            except Exception: pass
    act.name = state
    slot = None
    for l in act.layers:
        for s in l.strips:
            for cb in s.channelbags:
                if cb.fcurves: slot = cb.slot; break
    our.animation_data_create()
    our.animation_data.action = act
    if slot is not None: our.animation_data.action_slot = slot
    bpy.ops.object.select_all(action='DESELECT')
    our.select_set(True); bpy.context.view_layer.objects.active = our
    out = os.path.join(OUTDIR, state + ".fbx")
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, apply_scale_options='FBX_SCALE_ALL',
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
        object_types={'ARMATURE'}, use_mesh_modifiers=False)
    print("OK", state, os.path.getsize(out), "bones", nb)
print("DONE")
