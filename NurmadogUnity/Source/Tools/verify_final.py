import bpy, os
B="/home/user/fdht/NurmadogUnity/Assets/Nurmadog/Resources"
def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    return bpy.data.objects
# characters
for f in ["Sery","Beliy","Shram","Referee"]:
    obs=load(f"{B}/Characters/{f}.fbx")
    arms=[o for o in obs if o.type=='ARMATURE']
    meshes=[o for o in obs if o.type=='MESH']
    bones=set()
    for a in arms:
        bones |= {b.name for b in a.data.bones}
    imgs={i.name for i in bpy.data.images if i.name!='Render Result'}
    mats={m.name for m in bpy.data.materials}
    print("CHAR",f,"arm",len(arms),"mesh",len(meshes),"bones",len(bones),"imgs",len(imgs),"mats",len(mats),
          "LHand", "mixamorig:LeftHand" in bones, "Icosphere", any(o.name=="Icosphere" for o in obs))
# anims
for f in sorted(os.listdir(f"{B}/Animations")):
    if not f.endswith(".fbx"): continue
    obs=load(f"{B}/Animations/{f}")
    arms=[o for o in obs if o.type=='ARMATURE']
    nstack=sum(1 for o in bpy.data.objects if o.type=='ARMATURE')
    acts=[a for a in bpy.data.actions]
    tot=0
    for a in acts:
        for l in a.layers:
            for s in l.strips:
                for cb in s.channelbags:
                    tot+=len(cb.fcurves)
    print("ANIM",f,"acts",len(acts),acts[0].name if acts else None,"curves",tot)
