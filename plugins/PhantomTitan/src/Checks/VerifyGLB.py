import bpy
import numpy as np
from pathlib import Path
root=Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(root.parent/"model"/"PhantomTitan-1.1.1.glb"),import_pack_images=True)
rig,=[o for o in bpy.context.scene.objects if o.type=="ARMATURE"]
print([(o.name,len(o.data.polygons)) for o in bpy.context.scene.objects if o.type=="MESH"][:10])
ob,=[o for o in bpy.context.scene.objects if o.type=="MESH" and o.find_armature()==rig]
m=ob.data
print('Joints, polygons, materials, textures',len(rig.data.bones),len(m.polygons),len(m.materials),len([i for i in bpy.data.images if i.packed_file]))
print('Actions',[(a.name,list(a.frame_range)) for a in bpy.data.actions])
print('Triple influences',sum(sum(g.weight>0 for g in v.groups)==3 for v in m.vertices))
assert len(rig.data.bones)==67 and len(m.polygons)==30553 and len(m.materials)==10
assert len(bpy.data.actions)==8 and sum(sum(g.weight>0 for g in v.groups)==3 for v in m.vertices)==88
assert len([i for i in bpy.data.images if i.packed_file])==3
assert ob.find_armature()==rig
scene=bpy.context.scene
rig.animation_data.use_nla=False
action=next(a for a in bpy.data.actions if a.name.startswith("Idle"))
rig.animation_data.action=action
if len(action.slots):rig.animation_data.action_slot=action.slots[0]
def readback(i):
    scene.frame_set(i)
    deps=bpy.context.evaluated_depsgraph_get()
    obj=ob.evaluated_get(deps)
    arr=np.array([obj.matrix_world@v.co for v in obj.data.vertices])
    assert np.all(np.isfinite(arr))
    return arr
p=readback(0)
ref=np.load(root/"preview.npz")
v=np.vstack([ref['v%d'%i] for i in range(10)])
print('Readback',len(p),'reference',len(v),'extrema',p.min(0),p.max(0))
assert p.shape==v.shape
mx=np.max(np.linalg.norm(p-v,axis=1))
print('Idle peak error',mx)
assert mx<.01
for a in bpy.data.actions:
    rig.animation_data.action=a
    if len(a.slots):rig.animation_data.action_slot=a.slots[0]
    start=readback(0)
    delta=np.linalg.norm(start-readback(int(a.frame_range[1]*.4)),axis=1).max()
    print(a.name,'animated movement',round(delta,4))
    assert delta>.0001
print('PASS Blender GLB import')
