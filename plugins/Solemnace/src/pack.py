import bpy,struct,numpy as np,gzip,os
from pathlib import Path
D=Path(bpy.data.filepath).parent
collection=next(c for c in bpy.data.collections if c.name.startswith('01'))
nodes=[o for o in collection.objects if o.type=='EMPTY']
objs=[o for o in collection.objects if o.type=='MESH']
def engine(v):return -v[0],v[2],-v[1]
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from math import sin,cos,sqrt
# Cast ambient rays in the rest pose against the complete high-detail assembly.
dg=bpy.context.evaluated_depsgraph_get()
world=[];faces=[]
for obj in objs:
 o=obj.evaluated_get(dg);me=o.data;me.calc_loop_triangles();start=len(world)
 world.extend([engine(o.matrix_world@v.co) for v in me.vertices])
 faces.extend([tuple(start+j for j in tri.vertices) for tri in me.loop_triangles])
bvh=BVHTree.FromPolygons(world,faces,all_triangles=True)
directions=[]
for j in range(32):
 z=(j+.5)/16-1;t=j*2.399963;u=sqrt(1-z*z)
 directions.append(Vector((u*sin(t),z,u*cos(t))))
def ambient(key,offset):
 pos=Vector(key[:3])+offset;normal=Vector(key[3:6]);pos+=.0018*normal
 s=0
 for d in directions:
  weight=normal.dot(d)
  if weight<=.05:continue
  _,_,idx,r=bvh.ray_cast(pos,d,.245)
  if idx is not None:s+=weight*(1-r/.245)
 return min(.94,max(.035,.85-.82*s/8+.082*normal.y))
assert len(nodes)==18
with gzip.open(str(D/'Solemnace.mesh'),'wb',compresslevel=5) as f:
 f.write(struct.pack('<4sii',b'SOL4',len(nodes),3))
 for m in objs[0].data.materials:
  f.write(struct.pack('<5f',*m.diffuse_color[:3],m.metallic,m.roughness))
 for n in nodes:f.write(struct.pack('<16s3f',n.name.encode(),*engine(n.matrix_world.translation)))
 for level in range(3):
  for o in objs:
   for m in o.modifiers:
    if m.type=='BEVEL':m.segments=2 if not level else 1
    m.show_viewport=level<2
   if level==2:
    mod=o.modifiers.new('RTS','DECIMATE');mod.ratio=.35
  bpy.context.view_layer.update()
  dg=bpy.context.evaluated_depsgraph_get();total=0
  for n in nodes:
   verts={};ix=[]
   for obj in n.children:
    if obj.type!='MESH':continue
    o=obj.evaluated_get(dg);me=o.data;me.calc_loop_triangles()
    mat=o.matrix_world.to_3x3();norm=mat.inverted().transposed()
    ps=[engine(mat@v.co) for v in me.vertices]
    ns=[engine((norm@v.vector).normalized()) for v in me.corner_normals]
    for tri in me.loop_triangles:
     if tri.area<1e-10:continue
     k=tri.material_index
     for l in reversed(tri.loops):
      p=ps[me.loops[l].vertex_index];nn=ns[l]
      key=(*p,*nn,((k%4)+.5+.073*p[0]+.024*p[2])*.25,((k//4)+.5+.095*p[1])*.25)
      ix.append(verts.setdefault(key,len(verts)))
   total+=len(ix)//3
   f.write(struct.pack('<2i',len(verts),len(ix)))
   vtx=np.asarray(list(verts),dtype='<f4')
   offset=Vector(engine(n.matrix_world.translation))
   for j,key in enumerate(verts):
    tile=int(4*key[6])+4*int(4*key[7])
    vtx[j,7]=((tile//4)+(.91 if tile in [11,12] else ambient(key,offset)))*.25
   f.write(vtx.tobytes());f.write(np.asarray(ix,dtype='<i4').tobytes())
  print('Level',level,total,flush=True)
