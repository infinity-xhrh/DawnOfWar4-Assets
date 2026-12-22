"""Read the actual output of the native-facing C# solver. Bake into the Blender
armature for editing and skin the same game-ready byte stream for QA renders.
"""
from core import *
from fittings import U,C,J,raw,sidecodes,BONE
from director import write_inputs,SHOTS,FPS,ease
from combat import armature,islands,out
import struct,collections
def stream(c):
 buf=(work/(c+'.pose')).read_bytes()
 nf=struct.unpack_from('<I',buf)[0]
 pose=np.frombuffer(buf,dtype='<f4',offset=4).reshape(nf,len(BONE),7)
 begin=0;clips={}
 for title,N in (dict(SHOTS, Intercept=72) if nf==636 else SHOTS).items():
  tape=[]
  for i,frame in enumerate(pose[begin:begin+N+1]):
   row=[]
   for j,(x,y,z,qx,qy,qz,qw)in enumerate(frame):
    p=C@V((x,y,z))
    r=(C@Quaternion((qw,qx,qy,qz)).to_matrix()@U).to_quaternion()
    if i and r.dot(tape[-1][j][1])<0:r.negate()
    if i and title!='Exhibition' and i/N>(.96 if title.startswith('Pattern') else .86):
     # Loop correction for cloth, chain and other secondary motions at the cut.
     q=ease(.96 if title.startswith('Pattern') else .86,1,i/N);p=p.lerp(tape[0][j][0],q);r=r.slerp(tape[0][j][1],q)
    row.append((p,r))
   tape.append(row)
  clips[title]=tape;begin+=N+1
 assert begin==nf
 return clips
def animate(rig,c):
 skeleton=list(BONE);parents={t:(skeleton.index(p)if p else -1)for t,(_,p) in BONE.items()}
 rig.animation_data_create();scene.render.fps=FPS;scene.frame_start=1;scene.frame_end=SHOTS['Exhibition']+1
 actions={}
 for title,tape in stream(c).items():
  act=bpy.data.actions.new(c+'.'+title);act.use_fake_user=True
  act['role']=title;actions[title]=act
  rig.animation_data.action=act
  last={}
  for t,row in enumerate(tape,1):
   for j,key in enumerate(skeleton):
    p,q=row[j];a=parents[key]
    if a>=0:
     pos,rotq=row[a]
     q=rotq.inverted()@q
     p=rotq.inverted()@(p-pos)+BONE[skeleton[a]][0]
    if key in last and last[key].dot(q)<0:q=-q
    last[key]=q
    pb=rig.pose.bones[key]
    pb.rotation_mode='QUATERNION';pb.rotation_quaternion=q;pb.location=p-BONE[key][0]
    pb.keyframe_insert(data_path='location',frame=t,group=key)
    pb.keyframe_insert(data_path='rotation_quaternion',frame=t,group=key)
  for fc in act.fcurves:
   for pt in fc.keyframe_points:pt.interpolation='LINEAR'
  note(f'{c} {title} baked {len(tape)} frames. Curves {len(act.fcurves)}')
 rig.animation_data.action=actions['Exhibition']
 for k,n in [('Guard',1),('Advance',39),('Plant',83),('Wind up',104),('Impact',115),('Recovery',139)]:
  scene.timeline_markers.new(k,frame=n)
 scene.frame_set(1)
 bpy.context.view_layer.update()
 # Confirm the author's Blender rig follows every socket as the engine solver does.
 peak=0.
 for n,row in enumerate(stream(c)['Exhibition']):
  if n%6 and n not in (112,113,114,116):continue
  scene.frame_set(n+1)
  for j,k in enumerate(skeleton):
   b=rig.pose.bones[k];p,q=row[j]
   peak=max(peak,(b.head-p).length,(b.matrix.to_quaternion()@Z-q@Z).length)
 assert peak<.00017,(c,'pose reconstruction',peak)
 note(f'{c} solved -> Blender maximum deviation {peak:.3g}')
 scene.frame_set(1)
 return actions
def game_surface(root,col,c,level=0):
 # Decode the exact mesh used in-game. Re-use the matching PBR swatches in Blender.
 meta=json.loads((out/(c+'.audit.json')).read_text('utf8'))
 with (out/(c+'.p4m')).open('rb')as f:
  assert f.read(5)==b'P4M4'+c.encode()
  b,k,l=f.read(3)
  for j in range(b):
   name=f.read(f.read(1)[0]).decode('ascii');assert name==list(BONE)[j]
   f.read(30)
  f.read(k*6)
  for i in range(level+1):
   v,m=struct.unpack('<ii',f.read(8))
   ar=np.frombuffer(f.read(v*24),dtype=[('pos','<f4',(3,)),('normal','<i2',(3,)),('bone','u1',(2,)),('weight','<u2'),('color','u1'),('ao','u1')])
   ix=np.frombuffer(f.read(m*4),dtype='<u4').reshape(-1,3)[:,[0,2,1]]
 for ob in list(col.objects):
  if ob.type=='MESH':
   me=ob.data;bpy.data.objects.remove(ob,do_unlink=True);bpy.data.meshes.remove(me)
 rig=armature(c,root,col)
 me=bpy.data.meshes.new(c+'.Surface.LOD'+str(level))
 mat=np.array(C)
 me.from_pydata((ar['pos']@mat.T).tolist(),[],ix.tolist())
 for pigment in meta['colors']:me.materials.append(palette[pigment['name']])
 me.polygons.foreach_set('material_index',np.array(ar['color'][ix[:,0]],dtype=np.int32))
 me.polygons.foreach_set('use_smooth',np.ones(len(ix),dtype=bool));me.update()
 normals=(ar['normal']@mat.T)/32767
 me.normals_split_custom_set_from_vertices(normals.tolist())
 shade=me.color_attributes.new(name='Recess',type='FLOAT_COLOR',domain='POINT')
 vcol=np.ones((v,4),dtype=np.float32);vcol[:,:3]=.54+.46*ar['ao'][:,None]/255
 shade.data.foreach_set('color',vcol.ravel())
 ob=bpy.data.objects.new(me.name,me);col.objects.link(ob);ob.parent=rig
 for index,name in enumerate(BONE):
  vg=ob.vertex_groups.new(name=name)
  group=collections.defaultdict(list)
  for j in np.nonzero((ar['bone'][:,0]==index)|(ar['bone'][:,1]==index))[0]:
   w=int(ar['weight'][j])
   if int(ar['bone'][j,0])==index:w=65535-w
   if w:group[w].append(int(j))
  for w,inds in group.items():vg.add(inds,w/65535,'REPLACE')
 mod=ob.modifiers.new('Two joint armour','ARMATURE');mod.object=rig
 bpy.context.view_layer.update()
 return rig
def collection_select(col,rig):
 bpy.ops.object.select_all(action='DESELECT')
 for o in col.objects:o.select_set(True)
 bpy.context.view_layer.objects.active=rig
def view(e,c,style,frame):
 scene.frame_set(frame)
 aim=V((0,-.209,2.04));z=5.61;ratio=1.03
 if c=='K':aim.x=.174;z=5.95
 if c=='S':aim=V((.015,.18,2.13));z=5.80;ratio=1.098
 angle=-15
 if style in ('left','top','right','back','side','shoulder','face','game','guard','rise','strike','cut','march','walk','hero'):
  angle={'left':-50,'right':46,'back':177,'side':-87,'top':-31,'game':-33,'face':-12,'hero':-18,'walk':-32,'rise':-16,'strike':-41,'cut':-46,'march':28,'guard':9,'shoulder':19}[style]
 tilt=52 if style=='game'else 73 if style=='top'else 8
 if style=='face':aim=V((-.06,-.24,2.937));z=2.99;ratio=1.386
 if style=='shoulder':aim=V((0,-.23,2.56));z=3.32;ratio=1.17
 if style in ('left','side','right','strike','cut','top','game'):ratio=1.22;z*=1.28
 if style in ('rise','strike','cut'):aim.z+=.374
 e['camera'](aim,z,ratio,angle,tilt)
def export(e,c,col,rig,high):
 label=e['names'][c];path=dest/label;path.mkdir(exist_ok=True,parents=True)
 name='Workshop' if high else 'Field'
 collection_select(col,rig)
 scene.frame_set(1);bpy.context.view_layer.update()
 if not high:
  glb=path/(label+'.glb')
  bpy.ops.export_scene.gltf(filepath=str(glb),export_format='GLB',use_selection=True,
     export_materials='EXPORT',export_extras=False,export_animations=True,export_skins=True,
     export_cameras=False,export_lights=False,export_animation_mode='ACTIONS',
     export_force_sampling=True,export_frame_range=False,export_yup=True)
  note('GLB '+str(glb.name)+' '+str(glb.stat().st_size))
 if high:e['prep']()
 view(e,c,'hero',1)
 scene.unit_settings.scale_length=1
 scene.unit_settings.length_unit='METERS'
 bpy.context.preferences.filepaths.save_version=0
 scene.render.filepath='//frames/'
 scene.render.resolution_x=1920;scene.render.resolution_y=1920
 scene.cycles.samples=32
 bpy.ops.object.select_all(action='DESELECT')
 rig.select_set(True);bpy.context.view_layer.objects.active=rig
 for screen in bpy.data.screens:
  for a in screen.areas:
   if a.type=='VIEW_3D':
    sp=a.spaces.active;sp.overlay.show_overlays=False;sp.shading.type='SOLID';sp.shading.color_type='MATERIAL';sp.shading.show_cavity=True
    sp.region_3d.view_location=(0,-.17,2.35);sp.region_3d.view_distance=9.32
    sp.region_3d.view_rotation=e['cam'].rotation_euler.to_quaternion();sp.region_3d.view_perspective='ORTHO'
   for sp in a.spaces:
    if sp.type=='FILE_BROWSER' and sp.params is not None:
     # Clear the whole previous path buffer, including unused bytes after the terminator.
     sp.params.directory=b'/'*max(64,len(sp.params.directory))
     sp.params.directory=b'//'
     if sp.params.filename:sp.params.filename=''
 bpy.ops.wm.save_as_mainfile(filepath=str(path/(label+'-'+name+'.blend')),compress=True,copy=True)
 scene.cycles.samples=quality
 note('Saved '+label+' '+name)
def process(e,c,root,col):
 if action=='check':
  write_inputs(c);col.hide_render=True
  return
 flags=config['views'].split(',')
 high='workshop'in flags
 if high:
  for ob in list(col.objects):
   if ob.type=='MESH':islands(ob.data)
  rig=armature(c,root,col)
 else:
  rig=game_surface(root,col,c,(2 if 'far'in flags else 1 if 'mid'in flags else 0))
 actions=animate(rig,c)
 if 'save'in flags:export(e,c,col,rig,high)
 if action=='turn':
  import reels
  reels.capture(e,c,col,rig,flags)
  return
 e['prep']()
 fr={'hero':1,'left':1,'right':1,'top':1,'guard':3,'walk':43,'march':53,'side':62,'shoulder':6,
     'face':3,'rise':105,'strike':113,'cut':121,'game':10,'back':12}
 for mode in flags:
  if mode in ('card','panel','profile'):
   # Matched in-camera framing of the three playable sculptures for the
   # unit bar. The small panels prioritise face, livery and silhouette.
   scene.frame_set(3)
   isCard=mode=='card'
   aim=V(rig.pose.bones['head_JNT'].head)+V((0,-.112,.11 if c!='K' else .116))
   if isCard:aim.z-=.056
   if mode=='panel': aim.z-=.12
   az={'G':-21,'S':24,'K':-22}[c] if mode!='profile' else -31
   scale={'G':1.12,'S':1.24,'K':1.365}[c]
   e['camera'](aim,scale if isCard else scale*1.38,.778 if isCard else 1.24,az,4.2)
   scene.view_settings.exposure=.246 if c=='K'else .116
   e['draw'](work/(c+'-bust-'+mode));continue
  if mode[0:1] in ('A','B','C','P','I') and mode[1:].isdigit():
   name='Intercept' if mode[0]=='I' else 'Strike' if mode[0]=='P' else 'Pattern'+mode[0]
   rig.animation_data.action=actions[name]
   scene.frame_set(int(mode[1:])+1)
   sp= c=='S' and name=='PatternA'
   order=c=='G' and name=='PatternC'
   wide=c=='S' and name in ('PatternB','PatternC')
   z=2.74 if sp else 2.64 if order else 2.33 if c=='K' else 2.15
   scale=9.88 if sp else 8.68 if order else 8.32 if wide else 7.94 if c=='K' else 7.36
   e['camera']((0 if c!='K'else .25,-.22,z),scale,1.326,-25 if mode[0]!='C'else 19,12)
   e['draw'](work/(c+'-demo-'+mode));continue
  if mode not in fr:continue
  view(e,c,mode,fr[mode])
  e['draw'](work/(c+('-HQ-'if high else '-skin-')+mode))
 col.hide_render=True
