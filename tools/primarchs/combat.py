"""Game mesh conversion and armature binding for the workshop figures.
Binary P4M4 is a little-endian, fixed-layout interchange for our own plug-in.
"""
from core import *
import struct,hashlib,collections
from fittings import BONE,J,raw,U,C
from mathutils.bvhtree import BVHTree
out=work/'out';out.mkdir(exist_ok=True)
def blend(a,b,x):
 x=sat((x-a)/(b-a));return x*x*(3-2*x)
def weights(c,name,p,parent,root=-1.):
 # Two-influence skinning. Armour remains rigid, cloth, chain, feather and
 # plume motion is smoothly attenuated at their roots.
 x,y,z=p;second=parent;amount=0.
 if c=='S':
  if parent in ('R_wing','L_wing'):
   elbow,carpal,tail=[parent[0]+'_'+k for k in ('elbow_wing','pinions','bladelets')]
   u=abs(x)+.081*(min(3.82,max(2.37,z))-2.57)
   if root>=0:
    # Continuous across feather roots, rigid across each individual vane.
    # The previous X-coordinate threshold split a single feather between two pivots.
    if root<.152:
     parent=carpal;second=tail;amount=blend(2.678,1.083,z)*(.9+.1*blend(.15,.065,root))
    elif root<=.68:
     parent=elbow;second=carpal;amount=1.-blend(.151,.677,root)
    else:
     second=elbow;amount=1.-blend(.677,.997,root)
   elif 'fan 0'in name or ('fan 1'in name and u>.925):
    parent=carpal;second=tail;amount=blend(2.68,1.127,z)
   elif u>.607:
    parent=elbow;second=carpal;amount=blend(.607,.925,u)
   else:
    second=elbow;amount=blend(.216,.607,u)
  if name.startswith('Sash'):
   second='S_ribbon';amount=blend(1.806,1.015,z)
  if name.startswith('Head · hair'):
   second='S_locks';amount=blend(.048,.251,y)*blend(3.32,3.07,z)
 elif c=='K':
  if name.startswith('Cape'):
   dist=(2.75-z)*.897+.19*max(x,0)
   if dist<.97:second='K_cape';amount=blend(.028,.97,dist)
   else:parent='K_cape';second='K_hem';amount=blend(.97,1.98,dist)
  if name.startswith('Head ·'): 
   second='K_knot'
   amount=max(blend(.149,.55,x),blend(3.492,3.641,z)*.4)
 elif c=='G':
  if name.startswith('Waist'):
   second='G_chain';amount=blend(.495,.721,-y)*blend(1.939,1.618,z)
  if name.startswith('Right · blade'):
   q=raw['att_R_hand'].to_3x3().transposed()@(U@(p-J['att_R_hand']))
   second='G_flare';amount=blend(.048,.218,q.x)*blend(.174,.394,-q.z)
 if amount<1./65535:return parent,parent,0
 if amount>.99999:return second,second,0
 return parent,second,int(amount*65535+.5)
def islands(me):
 bm=bmesh.new()
 bm.from_mesh(me)
 bmesh.ops.dissolve_degenerate(bm,dist=.000002,edges=bm.edges[:])
 orphan=[v for v in bm.verts if not v.link_faces]
 if orphan:bmesh.ops.delete(bm,geom=orphan,context='VERTS')
 bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
 bm.to_mesh(me);bm.free();me.update()
def reduce(ob,c,factor):
 if factor>=1:return
 md=ob.modifiers.new('In game detail','DECIMATE')
 md.decimate_type='COLLAPSE';md.ratio=max(.024,min(.92,factor));md.use_collapse_triangulate=True
 with bpy.context.temp_override(object=ob,active_object=ob,selected_objects=[ob],selected_editable_objects=[ob]):
  bpy.ops.object.modifier_apply(modifier=md.name)
 islands(ob.data)
def prune(ob,level):
 # Far levels do not spend the budget on isolated bolt heads smaller than a pixel.
 bm=bmesh.new();bm.from_mesh(ob.data)
 limit=(.038 if level==1 else .093)
 if 'hair' in ob.name or 'blade'in ob.name:limit*=.62
 remove=[]
 for v in bm.verts:
  if v.tag:continue
  v.tag=True;part=[v];stack=[v];xmin=ymin=zmin=77;xmax=ymax=zmax=-77
  while stack:
   curr=stack.pop()
   x,y,z=curr.co
   xmin=min(xmin,x);ymin=min(ymin,y);zmin=min(zmin,z);xmax=max(xmax,x);ymax=max(ymax,y);zmax=max(zmax,z)
   for edge in curr.link_edges:
    other=edge.other_vert(curr)
    if not other.tag:
     other.tag=True;part.append(other);stack.append(other)
  if max(xmax-xmin,ymax-ymin,zmax-zmin)<limit:remove.extend(part)
 if remove and len(remove)<len(bm.verts)-4:bmesh.ops.delete(bm,geom=remove,context='VERTS')
 bm.to_mesh(ob.data);bm.free();ob.data.update()
def near(ob,c):
 f=ob['reduction']*1.06
 n=ob.name
 if 'wing ' in n:f*=1.39 if 'fan' in n else 1.13
 if 'Backpack' in n:f*=1.228
 if 'bracer' in n or 'pauldron joint' in n:f*=.86
 if 'hair' in n:f*=1.161
 if 'Head · portrait'in n:f=.506 if c=='K' else .794
 if 'blade' in n:f=.561
 if 'Cape' in n:f=.357
 if 'honour guard' in n:f=.82
 if 'wing · mantle' in n:f=.402
 return min(.824,f)
def armature(c,root,col):
 data=bpy.data.armatures.new(c+'.Rig')
 rig=bpy.data.objects.new(c+'.Skeleton',data);col.objects.link(rig)
 rig.parent=root;rig.show_in_front=False
 bpy.ops.object.select_all(action='DESELECT')
 rig.select_set(True);bpy.context.view_layer.objects.active=rig
 bpy.ops.object.mode_set(mode='EDIT')
 for key,(p,par) in BONE.items():
  b=data.edit_bones.new(key);b.head=p;b.tail=p+Y*(.232 if 'hand' not in key else .123)
  b.roll=0
  if par:b.parent=data.edit_bones[par]
 bpy.ops.object.mode_set(mode='OBJECT');rig.select_set(False)
 rig.data.display_type='OCTAHEDRAL'
 for ob in col.objects:
  if ob.type!='MESH':continue
  pa=ob['anchor'];name=ob.name.split('Figure.',1)[1]
  values=collections.defaultdict(list)
  attr=ob.data.attributes.get('FeatherRoot')
  for v in ob.data.vertices:
   a,b,r=weights(c,name,v.co,pa,attr.data[v.index].value if attr else -1.);values[(a,65535-r)].append(v.index)
   if r:values[(b,r)].append(v.index)
  for (bone,k),ids in values.items():
   group=ob.vertex_groups.get(bone)or ob.vertex_groups.new(name=bone)
   group.add(ids,k/65535.,'REPLACE')
  ob.parent=rig
  mod=ob.modifiers.new('Lion mounts','ARMATURE');mod.object=rig
 bpy.context.view_layer.update()
 return rig
def bind_record(key):
 p,par=BONE[key];pos=U@p
 # A rest basis is included only for the 11 public animation sockets.
 reading=key in ('root_JNT','spline03_JNT','head_JNT')or key.endswith(('pauldron_JNT','_elbow_JNT','_knee_JNT','_hand'))
 r=raw[key].to_quaternion()if reading else Quaternion((1.,0.,0.,0.))
 return {'name':key,'parent':par,'native':reading,'p':list(pos),'q':[r.x,r.y,r.z,r.w]}
def pigments(col):
 mats=sorted({m for ob in col.objects if ob.type=='MESH'for m in ob.data.materials},key=lambda m:m.name)
 def colr(m):
  h=m['pigment']
  emit=m.node_tree.nodes.get('Principled BSDF').inputs['Emission Strength'].default_value
  return [*(int(h[i:i+2],16)for i in (0,2,4)),int(m.metallic*255),int(m.roughness*255),min(255,round(emit*88))]
 assert len(mats)<=128
 return mats,[dict(name=m.name,val=colr(m))for m in mats]
def corners(obs,c,mats):
 # Vertex split at material boundaries so all colours and metallic edges
 # survive the engine's texture filtering and LOD changes.
 ids={key:i for i,key in enumerate(BONE)}
 points=[];tri=[];parts=[];pal={m:i for i,m in enumerate(mats)}
 for ob in obs:
  base=len(points);start=len(tri)
  me=ob.data;me.calc_loop_triangles()
  name=ob.name.split('Figure.',1)[1]
  slots=[pal[m]for m in me.materials]
  used={};verts=me.vertices;attr=me.attributes.get('FeatherRoot')
  for t in me.loop_triangles:
   s=slots[t.material_index];indices=[]
   if t.area<=1.e-11:continue
   j1,j2,j3=t.vertices
   face=(verts[j2].co-verts[j1].co).cross(verts[j3].co-verts[j1].co).normalized()
   if face.length_squared<.9:continue
   for j in t.vertices:
    v=verts[j];n=v.normal.normalized()
    # Segments collapsed to two opposite faces must not share lighting normals.
    # Keep a hard corner when the smoothed normal would point behind the face.
    if n.dot(face)<.105:
     n=face;key=(j,s,*(round(x*12)for x in n))
    else:key=(j,s)
    ind=used.get(key,-1)
    if ind<0:
     p=v.co.copy()
     a,b,w=weights(c,name,p,ob['anchor'],attr.data[j].value if attr else -1.)
     ind=len(points);used[key]=ind;points.append([p,n,ids[a],ids[b],w,s,0])
    indices.append(ind)
   tri.append(tuple(indices))
  assert base<len(points)and start<len(tri),ob.name
  parts.append(dict(part=name,anchor=ob['anchor'],vertices=len(points)-base,triangles=len(tri)-start))
 return points,tri,parts
def shade(points,tri,count):
 # Measured per-vertex contact shade in the assembled rest stance.
 # The runtime HDRP pass supplies directional lighting.
 tree=BVHTree.FromPolygons([a[0]for a in points],tri,all_triangles=True)
 radii=[];rang=.243
 for k in range(count):
  a=2.399963*k;x=sqrt((k+.38)/count)
  radii.append((cos(a)*x,sin(a)*x,sqrt(1-x*x)))
 cache={}
 for t in points:
  p,n=t[0],t[1];idx=(*p,*n)
  if idx not in cache:
   orig=p+n*.0013;side=n.cross(Y if abs(n.y)<.81 else Z).normalized()
   up=n.cross(side);q=0.
   for x,y,z in radii:
    _,__,___,d=tree.ray_cast(orig,side*x+up*y+n*z,rang)
    if d is not None:q+=(1-d/rang)**1.65
   cache[idx]=max(22,min(255,round(255*(1.-.791*q/count))))
  t[6]=cache[idx]
def write_lod(f,c,meshes,pal,level):
 pts,tris,parts=corners(meshes,c,pal)
 shade(pts,tris,19 if level==0 else 8)
 # Bake a restrained vertical glaze on contiguous surfaces. Keep armour readable
 # at the mid LOD, with no frame-random or screen-dependent data.
 for p in pts:
  sw=pal[p[5]].name
  v,n=p[0],p[1];ao=p[6]
  if sw.startswith(('Tress','Portrait')):vital=.93+.07*max(n.z,0);p[6]=round(max(44,ao*vital))
  elif 'IX | Icy' in sw or 'IX | White' in sw or 'IX | Lilac' in sw:
   p[6]=min(255,round(max(79,ao*.90+4+19*sat((v.z-1.0)/2.1))))
  elif sw.startswith('V | Silk'):
   p[6]=round(max(30,min(255,ao*(.85+.106*max(0,n.z)+.032*sin(17*v.x+4*v.z)))))
  elif pal[p[5]].metallic>.2:
   p[6]=round(max(24,ao*(.932+.055*n.z+.012*sin(v.x*47.+v.z*25.+v.y*14.))))
 counts=collections.Counter(v[2] for v in pts)
 info=dict(lod=level,verts=len(pts),tri=len(tris),parts=parts,influences={k:counts[i] for i,k in enumerate(BONE)},
   dual=sum(0<v[4]<65535 for v in pts))
 note(f'{c} lod={level} v={len(pts)} tri={len(tris)} dual={info["dual"]}')
 f.write(struct.pack('<II',len(pts),len(tris)*3))
 # Vertex. 12 bytes position, 6 normal, 4 joint slots/blend, 2 palette/ao.
 pack=struct.Struct('<fffhhhBBHBB').pack
 for p,n,a,b,w,k,v in pts:
  f.write(pack(*(U@p),*(max(-32767,min(32767,int(round(l*32767))))for l in U@n),a,b,w,k,v))
 # U reverses handedness. Supply the winding expected by Unity's backface culler.
 f.write(np.asarray(tris,dtype='<u4')[:,[0,2,1]].tobytes())
 return info
def bake(e,c,root,col):
 meshes=[o for o in col.objects if o.type=='MESH']
 for ob in meshes:
  islands(ob.data);reduce(ob,c,near(ob,c))
 bpy.context.view_layer.update()
 palette,cols=pigments(col)
 rec=[bind_record(key)for key in BONE]
 meta=dict(code=c,name=e['names'][c],bones=rec,colors=cols,levels=[])
 assert sum(o['native']for o in rec)==11
 path=out/(c+'.p4m')
 with (out/(c+'.p4tmp')).open('wb')as f:
  f.write(b'P4M4'+c.encode('ascii')+bytes([len(rec),len(cols),3]))
  for row in rec:
   name=row['name'].encode('ascii');f.write(bytes([len(name)])+name)
   par=list(BONE).index(row['parent'])if row['parent']else 255
   f.write(struct.pack('<BB7f',par,row['native'],*row['p'],*row['q']))
  for v in cols:f.write(bytes(v['val']))
  for i in range(3):
   obs=meshes
   if i:
    obs=[]
    for ob in meshes:
     dup=ob.copy();dup.data=ob.data.copy();col.objects.link(dup)
     prune(dup,i)
     reduce(dup,c,([1,.422,.177][i])*(1.22 if 'blade'in ob.name or 'wing 'in ob.name else (.69 if 'Head ·' in ob.name else 1)))
     obs.append(dup)
   meta['levels'].append(write_lod(f,c,obs,palette,i))
   if i:
    for dup in obs:
     mesh=dup.data;bpy.data.objects.remove(dup,do_unlink=True);bpy.data.meshes.remove(mesh)
 (out/(c+'.p4tmp')).replace(path)
 meta['sha256']=hashlib.sha256(path.read_bytes()).hexdigest()
 (out/(c+'.audit.json')).write_text(json.dumps(meta,ensure_ascii=False,indent=1),'utf8')
 return meta
def compile(e,c,root,col):
 if action=='lod':bake(e,c,root,col)
 else:
  from motion import process
  process(e,c,root,col)
