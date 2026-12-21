# Each part is local to the runtime pivot. Export right-handed Blender in Unity axis order.
def pack(k,lod):
 vs=[];ts=[[],[],[]];lut={}
 for obj in rig[k].children:
  base=obj.data
  dim=max(obj.dimensions)
  if lod>0 and dim<(.13 if lod==1 else .26):continue
  if lod==2 and obj.name.startswith(('Lug','Traction','Chequer','Heat fin','Deck tread','Power line','Bolt','Rim')):continue
  tmp=None
  if lod and len(base.vertices)>190:
   tmp=base.copy();bm=bmesh.new();bm.from_mesh(tmp)
   bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.00006);bm.to_mesh(tmp);bm.free()
   obj.data=tmp;md=obj.modifiers.new('Distance','DECIMATE');md.ratio=.55 if lod==1 else .265;md.use_collapse_triangulate=True
   dg=bpy.context.evaluated_depsgraph_get()
   ev=obj.evaluated_get(dg);mesh=ev.to_mesh()
  else:mesh=base
  mesh.calc_loop_triangles()
  mi=mats.index(base.materials[0])
  mat=obj.matrix_local
  norm=mat.to_3x3().inverted().transposed()
  uv=mesh.uv_layers.active.data
  coords=[]
  for loop in mesh.loops:
   x,y,z=mat@mesh.vertices[loop.vertex_index].co
   a,b,c=(norm@loop.normal).normalized()
   if a*a+b*b+c*c<.1:a,b,c=0,0,1
   coords.append((x,z,y,a,c,b,*uv[loop.index].uv))
  for tri in mesh.loop_triangles:
   if tri.area<1.0e-8:continue
   for j in reversed(tri.loops):
    t=coords[j]
    if t not in lut:lut[t]=len(vs);vs.append(t)
    ts[mi].append(lut[t])
  if tmp:
   ev.to_mesh_clear();obj.modifiers.remove(md);obj.data=base;bpy.data.meshes.remove(tmp)
 x,y,z=pivots[k]
 sections=[(i,t) for i,t in enumerate(ts) if t]
 print('LOD',lod,k,len(vs),[len(t)//3 for i,t in sections])
 return struct.pack('<12s3fii',k.encode(),x,z,y,len(vs),len(sections))+np.array(vs,dtype='<f4').tobytes()+b''.join(struct.pack('<ii',i,len(t))+np.array(t,dtype='<i4').tobytes() for i,t in sections)
Path('MekGunz').mkdir(exist_ok=True)
with gzip.open('MekGunz/Runts.mesh','wb',compresslevel=5) as fp:
 fp.write(b'MEK3')
 for level in range(3):
  for part in pivots:fp.write(pack(part,level))


