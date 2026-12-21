import bpy,bmesh,os,math,random,sys,struct,gzip
from pathlib import Path
from mathutils import Vector,Quaternion,Matrix
import numpy as np
from math import sin,cos,pi
os.chdir(Path(__file__).parent)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
def mat(name,col=(.08,.06,.045,1),metal=.28,rough=.53,photo=False):
 m=bpy.data.materials.new(name);m.use_nodes=True
 nodes=m.node_tree.nodes;bs=nodes.get('Principled BSDF')
 bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=rough
 bs.inputs['Base Color'].default_value=col
 if photo:
  n=nodes.new("ShaderNodeTexImage");n.image=bpy.data.images.load(str(Path(name+'.png').absolute()));n.location=(-420,80)
  m.node_tree.links.new(n.outputs['Color'],bs.inputs['Base Color'])
 return m
mats=[mat('Gun',photo=True),mat('Drive',photo=True),mat('Plasma',(0,.51,.69,1),.2,.27)]
bs=mats[2].node_tree.nodes['Principled BSDF'];bs.inputs['Emission Color'].default_value=(.003,.67,1,1);bs.inputs['Emission Strength'].default_value=1.9
pivots={'Hull':(0,0,0),'Kannon':(0,.22,2.556)}
rig={}
def group(k):
 if k not in rig:
  obj=bpy.data.objects.new(k,None);sc.collection.objects.link(obj);obj.location=pivots[k];obj.empty_display_size=.28;rig[k]=obj
 return rig[k]
def insert(k,o,mi):
 o.data.materials.append(mats[mi])
 o.parent=group(k);o.location-=Vector(pivots[k])
 return o
def shell(k,name,v,f,uv,nn,mi):
 me=bpy.data.meshes.new(name)
 me.from_pydata(v.tolist(),[],f.tolist());me.update()
 layer=me.uv_layers.new()
 layer.data.foreach_set('uv',np.ascontiguousarray(uv[f].reshape(-1),dtype=np.float32))
 me.polygons.foreach_set('use_smooth',np.ones(len(f),dtype=bool))
 me.normals_split_custom_set_from_vertices(nn.tolist())
 obj=bpy.data.objects.new(name,me);sc.collection.objects.link(obj)
 return insert(k,obj,mi)
def piece(k,a,b,name,offset,scale=1,mi=0):
 f=a['tri'];ids=a['bone']
 if b>=0:f=f[np.sum(ids[f]==b,1)>=2]
 i,f=np.unique(f[:,::-1],return_inverse=True);f=f.reshape(-1,3)
 v=a['v'][i][:,[0,2,1]]*scale+offset;nn=a['no'][i][:,[0,2,1]]
 uv=a['uv'][i]
 if mi:uv=uv*.5+([.5,.5] if b<0 else [0,.5])
 return shell(k,name,v,f,uv,nn,mi)
a=np.load('src/-1196872774203961017.npz')
for b in (0,1,2,3,4,7):
 piece('Kannon' if b==1 else 'Hull',a,b,str(a['names'][b]),(0,1.078,.24+(.62 if b==3 else .23 if b==4 else 0)))
a=np.load('src/-2844666238147784377.npz')
for s in (-1,1):
 for y,z,x,k in [(1.04,.805,1.54,'Front'),(-1.535,.746,1.81,'Rear')]:
  key=k+('L' if s<0 else 'R');pivots[key]=(s*x,y,z)
  scale=z/.739
  piece(key,a,5 if s<0 else 6,key+' | reinforced tyre',np.array(pivots[key])-np.array([s*1.4,.007,.83])*scale,scale,1)
piece('Hull',np.load('src/crew.npz'),-1,'Grot | operator',(1.496,-1.55,1.86),1.23,1)
if Path('parts.py').exists():exec(Path('parts.py').read_text(encoding='utf-8-sig'))
bpy.context.view_layer.update()
if Path('export.py').exists():exec(Path('export.py').read_text(encoding='utf-8-sig'))
def light(loc,energy,rgb,size):
 lamp=bpy.data.lights.new('Softbox','AREA');lamp.energy=energy;lamp.color=rgb;lamp.shape='DISK';lamp.size=size
 o=bpy.data.objects.new('Softbox',lamp);sc.collection.objects.link(o);o.location=loc
 o.rotation_euler=(Vector((0,.2,1.5))-o.location).to_track_quat('-Z','Y').to_euler()
world=bpy.data.worlds.new('Workshop');sc.world=world;world.use_nodes=True
world.node_tree.nodes.get('Background').inputs[0].default_value=(.33,.38,.46,1);world.node_tree.nodes.get('Background').inputs[1].default_value=.54
light((5,4,9),1300,(1,.85,.67),5);light((-4,3,5),690,(.66,.8,1),5);light((-3,-5,6),1380,(1,.78,.54),3.5)
bpy.ops.mesh.primitive_plane_add(size=180,location=(0,0,-.012))
floor=bpy.context.object;floor.name='Studio | ground';floor.data.materials.append(mat("Graphite",(.044,.053,.061,1),0,.83))
bpy.ops.object.camera_add()
cam=bpy.context.object;sc.camera=cam;cam.data.type='ORTHO'
sc.render.engine='CYCLES';sc.cycles.use_denoising=True;sc.cycles.samples=7;sc.cycles.max_bounces=4
sc.render.resolution_x=900;sc.render.resolution_y=680;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
def view(where,target,ortho):
 cam.location=where;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=ortho
def render(n):
 sc.render.filepath=str(Path(n+'.png').absolute());bpy.ops.render.render(write_still=True)
view((9,5.9,5.55),(0,.73,1.84),9.10)
if '--final' in sys.argv:
 sc.render.resolution_x=1560;sc.render.resolution_y=1160;sc.cycles.samples=24
 bpy.ops.file.pack_all();bpy.context.preferences.filepaths.save_version=0
 for screen in bpy.data.screens:
  for area in screen.areas:
   if area.type=='VIEW_3D':
    area.spaces.active.region_3d.view_distance=10
    area.spaces.active.region_3d.view_location=(0,0,1.8)
    area.spaces.active.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
    area.spaces.active.overlay.show_overlays=False
    area.spaces.active.shading.color_type='TEXTURE'
 bpy.ops.wm.save_as_mainfile(filepath=str(Path('MekGunz.blend').absolute()))
render('MekGunz')
view((-7,-8,6.8),(0,.23,1.77),8.5);render('Back')



