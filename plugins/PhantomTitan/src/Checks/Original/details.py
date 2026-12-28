from pathlib import Path
import json,hashlib,bpy,numpy as np
folder=Path(__file__).resolve().parent
out=folder/'base'
src=folder.parent/'FXPair/work/WKFX.blend'
bpy.ops.wm.open_mainfile(filepath=str(src),load_ui=False,use_scripts=False)
scope=next(g for g in bpy.data.collections if g.name.startswith('01  |'))
arm,=[ob for ob in scope.objects if ob.type=='ARMATURE']
parts=sorted([ob for ob in scope.objects if ob.type=='MESH'],key=lambda ob:ob.name)
s=bpy.context.scene
s.frame_set(19)
data={}
for i,ob in enumerate(parts):
 me=ob.data
 data['p'+str(i)]=np.array([v.co[:] for v in me.vertices],dtype='<f4')
 data['t'+str(i)]=np.array([p.vertices[:] for p in me.polygons],dtype='<i4')
 idx=np.array([l.vertex_index for l in me.loops])
 for l,uv in enumerate(me.uv_layers):
  t=np.array([x.uv[:] for x in uv.data],dtype='<f4')
  a=np.zeros([len(me.vertices),2],dtype='<f4')
  a[idx]=t
  data[f'u{i}_{l}']=a
  print('geom',i,l,a.min(axis=0),a.max(axis=0),np.max(abs(a[idx]-t)),np.count_nonzero((a>=0).all(1)&(a<=1).all(1)))
 mat=ob.data.materials[0]
 gr,=[n for n in mat.node_tree.nodes if n.type=='GROUP']
 print('params',i,[(p.name,tuple(p.default_value)if hasattr(p.default_value,'__len__')else p.default_value)for p in gr.inputs if not p.is_linked])
 print('map',[(n.name,n.image.alpha_mode,n.interpolation,n.extension) for n in mat.node_tree.nodes if n.type=='TEX_IMAGE'])
 print('verts',i,data['p'+str(i)][:2],data['t'+str(i)][:2])
 data['j'+str(i)]=np.array([[ob.vertex_groups[g.group].name for g in v.groups if g.weight>0]+['']*(4-len([g for g in v.groups if g.weight>0])) for v in me.vertices])
 data['w'+str(i)]=np.array([[round(255*g.weight) for g in v.groups if g.weight>0]+[0]*(4-len([g for g in v.groups if g.weight>0])) for v in me.vertices])
for side in ['l','r']:
 o=bpy.data.objects['fx_muzzle_'+side]
 bone=arm.pose.bones[o.parent_bone]
 rest=arm.data.bones[o.parent_bone]
 for frame in [0,19,25]:
  s.frame_set(frame)
  bpy.context.view_layer.update()
  q=rest.matrix_local@(arm.matrix_world@bone.matrix).inverted()@o.matrix_world
  print('marker',side,frame,tuple(q.translation),tuple(rest.matrix_local.translation))
  data['tip'+side]=np.array(q)
np.savez_compressed(out/'source.npz',**data)
