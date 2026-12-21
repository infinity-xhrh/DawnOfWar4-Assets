"""Decode the shipping geometry and textures and compare them in a common light."""
import bpy,numpy as np,struct,gzip
from mathutils import Vector as V
from pathlib import Path
here=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(here/'Morkanaut-Ironjaw.blend'),load_ui=False)
sc=bpy.context.scene
for ob in list(sc.objects):
 if ob.type=='MESH' and ob.name!='Studio floor':ob.hide_render=True
for ob in list(sc.objects):
 if ob.type=='LIGHT':ob.hide_render=True
for p,power,col in [((-7,-8,12),7,(1,.87,.74)),((4,-2,7),3,(.76,.86,1)),((.4,4,4),5,(1,.88,.72))]:
 data=bpy.data.lights.new('Daylight','SUN');data.energy=power;data.color=col;data.angle=.21
 lamp=bpy.data.objects.new('Sun',data);sc.collection.objects.link(lamp)
 lamp.rotation_euler=(-V(p)).to_track_quat('-Z','Y').to_euler()
sc.world.color=(.255,.274,.314)
cam=sc.camera
cam.location=(-12,-31,24)
cam.rotation_euler=(V((0,0,6))-cam.location).to_track_quat('-Z','Y').to_euler()
right=cam.rotation_euler.to_quaternion()@V((1,0,0))
cam.data.ortho_scale=39.3
sc.render.resolution_x=1664
sc.render.resolution_y=616
sc.cycles.samples=12
try:
 cp=bpy.context.preferences.addons['cycles'].preferences
 cp.compute_device_type='OPTIX';cp.refresh_devices()
 for d in cp.devices:d.use=(d.type=='OPTIX')
 sc.cycles.device='GPU' if any(d.use for d in cp.devices) else 'CPU'
except:sc.cycles.device='CPU'
def chunk(ext,level):
 b=(here/'assets12'/('Morkanaut.'+ext)).read_bytes()
 off,size=struct.unpack_from('<ii',b,4+8*level)
 return gzip.decompress(b[off:off+size])
for level,tier,h in [(0,2,-13.05),(2,0,0),(4,0,13.05)]:
 m=bpy.data.materials['Matte oxide paint • worn edges'].copy()
 ns=m.node_tree.nodes
 tex=chunk('mrk',tier)
 w=512<<tier
 for node in ns:
  if node.type=='TEX_IMAGE' and node.image.name in ['Pigment','Iron and wear']:
   i=int(node.image.name!='Pigment')
   im=bpy.data.images.new(node.image.name+' sampled',width=w,height=w,alpha=True,is_data=bool(i))
   im.alpha_mode='CHANNEL_PACKED'
   a=np.frombuffer(tex,np.uint8,w*w*4,i*w*w*4).astype(np.float32)
   im.pixels.foreach_set(a/255);im.update()
   node.image=im
  if tier==0 and node.type in ['NORMAL_MAP','BUMP']:node.inputs['Strength'].default_value=0
 blob=chunk('lod',level);pos=0
 for i in range(15):
  name,x,y,z,n,k=struct.unpack_from('<24s3fii',blob,pos);pos+=44
  v=np.frombuffer(blob,'<f4',8*n,pos).reshape(-1,8);pos+=n*32
  t=np.frombuffer(blob,'<u4',k,pos).reshape(-1,3)[:,::-1];pos+=k*4
  p=(v[:,:3]+[x,y,z])[:,[0,2,1]]*[-1,-1,1]
  me=bpy.data.meshes.new('LOD'+str(level));me.from_pydata(p.tolist(),[],t.tolist())
  uv=me.uv_layers.new();uv.data.foreach_set('uv',np.ascontiguousarray(v[t,6:]).ravel())
  me.materials.append(m)
  ob=bpy.data.objects.new(name.rstrip(b'\0').decode(),me);sc.collection.objects.link(ob)
  ob.location=right*h
sc.render.filepath=str(here/'Ironjaw-lods.png')
bpy.ops.render.render(write_still=True)
