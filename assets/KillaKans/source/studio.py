import bpy,sys,numpy as np
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.engine='CYCLES';sc.cycles.samples=15;sc.cycles.use_denoising=True
sc.world=bpy.data.worlds.new('Oil');sc.world.color=(.29,.27,.26)
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
mat=bpy.data.materials.new("Speed Freeks | iron and enamel")
mat.use_nodes=True
n=mat.node_tree.nodes
p=n.get('Principled BSDF')
p.inputs['Metallic'].default_value=.32;p.inputs['Roughness'].default_value=.46
tex=n.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(root/'steel.png'));tex.image.pack()
mat.node_tree.links.new(tex.outputs[0],p.inputs[0])
data=np.load(root/'kan.npz')
guns=['Dakka','Rokkit','Shokk','Saw','Skorcha']
def kan(x,y,k):
 for name in ['Hull','Left','Right','Klaw',k]+{'Saw':['Blade'],'Rokkit':['Salvo']}.get(k,[]):
  me=bpy.data.meshes.new(name);me.from_pydata(data[name+'v'].tolist(),[],data[name+'t'].tolist())
  layer=me.uv_layers.new()
  uv=data[name+'uv']
  for loop in me.loops:layer.data[loop.index].uv=uv[loop.vertex_index]
  for poly in me.polygons:poly.use_smooth=True
  ob=bpy.data.objects.new(name,me);sc.collection.objects.link(ob);me.materials.append(mat);ob.location=(x,y,0)
for pos,energy,col,size in [((-4,-5,7),950,(1,.84,.69),5),((6,-3,4),490,(.74,.84,1),5),((0,4,6),1260,(1,.73,.43),4)]:
 bpy.ops.object.light_add(type='AREA',location=pos);l=bpy.context.object;l.data.energy=energy;l.data.color=col;l.data.size=size
 l.rotation_euler=(Vector((0,0,2))-l.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add()
cam=bpy.context.object;sc.camera=cam;cam.data.type='ORTHO'
def shot(file,focus,direction,w,h,span):
 cam.location=Vector(focus)+Vector(direction)
 cam.rotation_euler=(-Vector(direction)).to_track_quat('-Z','Y').to_euler()
 cam.data.ortho_scale=span;sc.render.resolution_x=w;sc.render.resolution_y=h
 sc.render.filepath=str(root/file);bpy.ops.render.render(write_still=True)
kan(0,0,guns[0])
sc.render.film_transparent=True
shot('payload/bust.png',(0,0,2),(-4,-10,3.6),600,600,5.9)
sc.render.film_transparent=False
shot('payload/portrait.png',(-.15,-.32,2.34),(-4,-10,3.3),384,384,4.7)
for i,(x,y) in enumerate([(-6.2,0),(6.2,0),(-3.35,7.8),(3.35,7.8)]):kan(x,y,guns[i+1])
for ob in sc.objects:
 if ob.type=='MESH':ob.rotation_euler.z={0:.0, -6:.34,6:-.35,-3:.63,3:-.43}[round(ob.location.x)]
bpy.ops.mesh.primitive_plane_add(size=100)
ground=bpy.data.materials.new("Slate");ground.use_nodes=True;ground.node_tree.nodes.get('Principled BSDF').inputs[0].default_value=(.031,.038,.05,1);bpy.context.object.data.materials.append(ground)
for pos in [(-7,-5,9),(7,-5,9),(-5,4,9),(6,4,9)]:
 bpy.ops.object.light_add(type='AREA',location=pos);l=bpy.context.object;l.data.energy=770;l.data.size=6
 l.rotation_euler=(Vector((pos[0],pos[1]+4,1.7))-l.location).to_track_quat('-Z','Y').to_euler()
shot('Kans.png',(0,3.65,1.99),(0,-16,9.6),1560,850,19.25)
bpy.ops.wm.save_as_mainfile(filepath=str(root/'KillaKans.blend'))

