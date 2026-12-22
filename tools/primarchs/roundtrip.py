"""Start with saved files. Check imported armatures and all eight clips in Blender.
Never saves the imported objects back to the source files."""
from pathlib import Path
import sys,bpy,numpy as np,json,hashlib
here=Path(__file__).resolve().parent
root=here.parents[1];cache=root/'.build/primarchs';dest=root/'outputs/Primarchs'
req=json.loads(sys.argv[-1]);report={}
actframes={'Idle':73,'March':33,'Strike':57,'Exhibition':145,'PatternA':85,'PatternB':85,'PatternC':85,'Intercept':73}
def note(a):print('ATELIER '+str(a),flush=True)
def points(meshes):
 out=[]
 graph=bpy.context.evaluated_depsgraph_get()
 for o in meshes:
  ev=o.evaluated_get(graph);me=ev.data
  pos=np.empty(len(me.vertices)*3,dtype=np.float32)
  me.vertices.foreach_get('co',pos)
  M=np.array(ev.matrix_world)
  out.append(pos.reshape(-1,3)@M[:3,:3].T+M[:3,3])
 p=np.concatenate(out);assert np.all(np.isfinite(p))
 return np.array([p.min(0),p.max(0)])
def check(c,f,kind,ideal):
 doc=json.loads((cache/'out'/(c+'.audit.json')).read_text('utf8'))
 names=[v['name']for v in doc['bones']]
 if kind=='glb':
  bpy.ops.wm.read_factory_settings(use_empty=True)
  bpy.context.scene.render.fps=24
  assert 'FINISHED' in bpy.ops.import_scene.gltf(filepath=str(f),import_pack_images=False,merge_vertices=False)
 else:
  assert 'FINISHED' in bpy.ops.wm.open_mainfile(filepath=str(f),load_ui=False,use_scripts=False)
 sc=bpy.context.scene
 assert sc.render.fps==24
 rigs=[o for o in sc.objects if o.type=='ARMATURE']
 assert len(rigs)==1
 obj=rigs[0];keys=[b.name for b in obj.data.bones]
 assert sorted(keys)==sorted(names),(keys,names)
 meshes=[o for o in sc.objects if o.type=='MESH'and any(m.type=='ARMATURE'and m.object==obj for m in o.modifiers)]
 assert meshes
 if kind=='glb':assert len(meshes)==1
 tri=sum(len(me.data.loop_triangles) for me in meshes)
 if kind!='Workshop':assert tri==doc['levels'][0]['tri'],(f,tri)
 w=0;skin=0;dual=0;used=set()
 for o in meshes:
  table={g.index:g.name for g in o.vertex_groups}
  for pt in o.data.vertices:
   weights=[q.weight for q in pt.groups if q.weight>.000001]
   used.update(table[q.group]for q in pt.groups if q.weight>.000001)
   w=max(w,abs(sum(weights)-1.))
   assert len(weights)<=2
   skin+=1;dual+=len(weights)>1
 assert w<.0001 and not used.difference(names)
 assert {'head_JNT','att_R_hand','L_knee_JNT','R_knee_JNT','spline03_JNT','root_JNT'}<=used
 if c=='S':assert {'L_wing','R_wing','L_pinions','R_pinions'}<=used
 if c=='K':assert {'K_cape','K_knot','K_hem'}<=used
 if c=='G':assert {'G_chain','G_flare'}<=used
 anim=obj.animation_data
 assert anim,kind
 anim.use_nla=False
 for t in anim.nla_tracks:t.mute=True
 out={};summary=dict(file=f.name,sha256=hashlib.sha256(f.read_bytes()).hexdigest(),mesh_objects=len(meshes),triangles=tri,vertices=skin,dual=dual,max_weight_error=w,bones=len(keys),used=len(used),clips={})
 for k,n in actframes.items():
  cand=[a for a in bpy.data.actions if c+'.'+k in a.name]
  assert len(cand)==1,(k,[a.name for a in bpy.data.actions])
  a=cand[0];anim.action=a
  if len(a.slots):anim.action_slot=a.slots[0]
  start,end=map(round,a.frame_range)
  assert abs(end-start+1-n)<=1,(k,n,a.frame_range)
  locs=[];bounds=[]
  for i in range(n):
   sc.frame_set(i+start)
   coords=np.array([list(obj.matrix_world@obj.pose.bones[name].head) for name in names])
   assert np.all(np.isfinite(coords))
   locs.append(coords)
   if i in (0,(n-1)//4,(n-1)//2,3*(n-1)//4,n-1):bounds.append(points(meshes))
  locs=np.array(locs);bounds=np.array(bounds)
  armMove=np.linalg.norm(locs[:,names.index('att_R_hand')]-locs[0,names.index('att_R_hand')],axis=1).max()
  assert armMove>.0001,(c,k,armMove)
  info=dict(samples=n,first=start,last=end,hand_movement=float(armMove))
  if ideal:
   pivotError=float(np.max(np.abs(ideal[k][0]-locs)))
   bboxError=float(np.max(np.abs(ideal[k][1]-bounds)))
   info.update(joint_error=pivotError,bounds_error=bboxError)
   if kind=='glb':assert bboxError<.0032,(kind,k,'bounds',bboxError)
   assert pivotError<.0008,(kind,k,'joints',pivotError)
  summary['clips'][k]=info
  out[k]=(locs,bounds)
 report[c][kind]=summary
 note('%s %s %dv %dt bones %d weighted %d dual %d error %.3g frames %d'%(c,kind,skin,tri,len(keys),len(used),dual,w,sum(actframes.values())))
 return out
for c in req['selection']:
 report[c]={}
 folder=next(dest.glob('0%d-*'%('GSK'.index(c)+1)))
 baseline=check(c,next(folder.glob('*-Field.blend')),'Field',None)
 check(c,next(folder.glob('*.glb')),'glb',baseline)
 check(c,next(folder.glob('*-Workshop.blend')),'Workshop',baseline)
 path=cache/(c+'-roundtrip.json');path.write_text(json.dumps(report[c],indent=2),'utf8')
note('Reimported '+req['selection']+' on '+bpy.app.version_string)
