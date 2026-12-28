"""Offline model demonstration. Only the imported 1.2.0 GLB is animated."""
import bpy,math,sys
from mathutils import Vector
from pathlib import Path
base=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
model=base/'PhantomTitan-1.2.0.glb'
if not model.exists():model=base.parent/'model'/'PhantomTitan-1.2.0.glb'
(base/'payload').mkdir(exist_ok=True)
bpy.ops.import_scene.gltf(filepath=str(model),import_pack_images=True)
rig,=[o for o in sc.objects if o.type=='ARMATURE']
skin,=[o for o in sc.objects if o.type=='MESH' and o.find_armature()==rig]
for o in list(sc.objects):
 if o.type=='MESH' and o!=skin:o.hide_render=True
for face in skin.data.polygons:face.use_smooth=True
rig.animation_data.use_nla=False
rg=rig.animation_data
def action(name,frame=0):
 rg.action=bpy.data.actions[name]
 if len(rg.action.slots):rg.action_slot=rg.action.slots[0]
 sc.frame_set(frame)
action('Idle')
sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=4;sc.cycles.use_denoising=True
sc.cycles.use_adaptive_sampling=False;sc.cycles.max_bounces=2;sc.cycles.diffuse_bounces=1;sc.cycles.glossy_bounces=1
sc.render.use_persistent_data=True
sc.render.resolution_x=1024;sc.render.resolution_y=640;sc.render.resolution_percentage=100
sc.render.film_transparent=False
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
sc.world=bpy.data.worlds.new('Atelier')
sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs['Color'].default_value=(.018,.029,.05,1)
for xyz,en,col,size in [((-9,-16,20),7600,(1,.963,.92),10),((10,-9,13),4320,(.65,.79,1),12),((1,6,18),8400,(.53,.72,1),7),((-8,4,9),3800,(.73,.79,1),5)]:
 bpy.ops.object.light_add(type='AREA',location=xyz);o=bpy.context.object
 o.data.energy=en;o.data.color=col;o.data.shape='DISK';o.data.size=size
 o.rotation_euler=(Vector((0,0,9))-o.location).to_track_quat('-Z','Y').to_euler()
if 'optix' in sys.argv:
 prefs=bpy.context.preferences.addons['cycles'].preferences
 prefs.compute_device_type='OPTIX';prefs.refresh_devices()
 assert any(d.type=='OPTIX' for d in prefs.devices)
 for d in prefs.devices:d.use=(d.type=='OPTIX')
 sc.cycles.device='GPU'
 sc.cycles.denoiser='OPTIX'
 sc.cycles.samples=20
 sc.render.resolution_x=1280;sc.render.resolution_y=800
bpy.ops.object.camera_add();cam=bpy.context.object;sc.camera=cam;cam.data.type='ORTHO'
sc.render.image_settings.file_format='PNG'
import numpy as np
def shot(file,focus,direction,span,res,auto=False):
 q=(-Vector(direction)).to_track_quat('-Z','Y')
 cam.rotation_euler=q.to_euler()
 if auto:
  mesh=skin.evaluated_get(bpy.context.evaluated_depsgraph_get())
  v=np.empty(len(mesh.data.vertices)*3,'f');mesh.data.vertices.foreach_get('co',v)
  bbox=v.reshape(-1,3)@np.array(q.to_matrix())
  lo,hi=bbox.min(0),bbox.max(0)
  span=max((hi-lo)[0],(hi-lo)[1]*res[0]/res[1])*span
  focus=q@Vector((lo+hi)*.5)
  print('FIT',file,focus,span)
 cam.location=Vector(focus)+Vector(direction).normalized()*45
 cam.data.ortho_scale=span;sc.render.resolution_x,sc.render.resolution_y=res
 sc.render.filepath=str(base/file);bpy.ops.render.render(write_still=True)
sc.cycles.samples=24
sc.render.film_transparent=True
shot('payload/bust.png',None,(-12,-21,4),1.08,(640,640),True)
sc.render.film_transparent=False
shot('payload/portrait.png',(-.04,-1.24,11.8),(-8,-21,2.56),7.6,(448,448))
sc.cycles.samples=36
shot('Phantom.png',None,(-14,-21,4),1.115,(1200,1280),True)
shot('Checks/Original/helmet.png',(.1,-1.15,11.95),(-7,-21,6),10.8,(1280,896))
action('Aim',12)
shot('Checks/Original/aim.png',None,(18,-16,4),1.125,(1280,1050),True)
