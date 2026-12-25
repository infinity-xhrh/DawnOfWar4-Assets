import bpy,numpy as np,sys
from mathutils import Vector
from pathlib import Path
base=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.engine='CYCLES';sc.cycles.samples=5;sc.cycles.use_denoising=True
sc.world=bpy.data.worlds.new('Void');sc.world.color=(.043,.069,.11)
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
data=np.load(str(base/'preview.npz'))
for i in range(10):
 name=['Wraithbone','Distortion','Lance','Pauldrons','Ivory','Aurum','Obsidian','Optics','Jade','Soulstone'][i]
 me=bpy.data.meshes.new(name)
 me.from_pydata(data['v%d'%i].tolist(),[],data['t%d'%i].tolist())
 ob=bpy.data.objects.new(name,me);sc.collection.objects.link(ob)
 layer=me.uv_layers.new();uv=data['u%d'%i]
 for l in me.loops:layer.uv[l.index].vector=uv[l.vertex_index]
 for p in me.polygons:p.use_smooth=True
 mat=bpy.data.materials.new(name);mat.use_nodes=True;me.materials.append(mat)
 nodes=mat.node_tree.nodes;bs=nodes.get('Principled BSDF')
 bs.inputs['Metallic'].default_value=.4 if i!=4 else .12
 bs.inputs['Roughness'].default_value=.35 if i!=5 else .25
 if i<3:
  tx=nodes.new('ShaderNodeTexImage');tx.image=bpy.data.images.load(str(base/f'preview{i}.png'));tx.image.pack()
  mat.node_tree.links.new(tx.outputs[0],bs.inputs[0])
 else:bs.inputs[0].default_value=(*((data['paint'][i-3]/255)**2.2),1)
 if i==7:
  bs.inputs['Emission Color'].default_value=(.05,1,1,1);bs.inputs['Emission Strength'].default_value=3
for v,en,col,size in [((-9,-16,20),7000,(1,.91,.78),10),((10,-9,13),3800,(.46,.76,1),12),((1,6,18),8400,(.39,.81,1),7),((-8,4,9),4000,(1,.54,.27),5)]:
 bpy.ops.object.light_add(type='AREA',location=v);a=bpy.context.object
 a.data.energy=en;a.data.color=col;a.data.shape='DISK';a.data.size=size
 a.rotation_euler=(Vector((0,0,9))-a.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;sc.camera=cam;cam.data.type='ORTHO'
def shot(file,focus,direction,span,res):
 cam.location=Vector(focus)+Vector(direction)
 cam.rotation_euler=(-Vector(direction)).to_track_quat('-Z','Y').to_euler()
 cam.data.ortho_scale=span;sc.render.resolution_x,sc.render.resolution_y=res
 sc.render.filepath=str(base/file);bpy.ops.render.render(write_still=True)
if 'icons' in sys.argv:
 sc.cycles.samples=14
 sc.render.film_transparent=True
 shot('payload/bust.png',(0,0,8.8),(-9,-21,4),21,(640,640))
 sc.render.film_transparent=False
 shot('payload/portrait.png',(-.24,-1.5,11.6),(-6,-21,2),9.2,(448,448))
 sc.cycles.samples=16
 shot('Phantom.png',(.42,-1.2,8.45),(-10,-23,4),20.6,(1120,1280))
else:
 shot('study.png',(0,0,8.7),(-10,-23,4),22,(560,700))
 shot('side.png',(0,0,8.7),(15,-12,6),22,(560,700))
