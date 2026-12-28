from pathlib import Path
import json,hashlib,bpy,numpy as np
folder=Path(__file__).resolve().parent
out=folder/'base'
src=folder.parent/'FXPair/work/WKFX.blend'
bpy.ops.wm.open_mainfile(filepath=str(src),load_ui=False,use_scripts=False)
scope=next(g for g in bpy.data.collections if g.name.startswith('01  |'))
arm,=[ob for ob in scope.objects if ob.type=='ARMATURE']
parts=sorted([ob for ob in scope.objects if ob.type=='MESH'],key=lambda ob:ob.name)
import sys
# Isolate source geometry. Never save edits over the supplied scene.
s=bpy.context.scene
for ob in list(bpy.data.objects):
 if ob not in parts:bpy.data.objects.remove(ob,do_unlink=True)
s.render.engine='CYCLES'
s.cycles.samples=1
s.cycles.use_adaptive_sampling=False
s.cycles.use_denoising=False
s.cycles.bake_type='EMIT'
s.render.bake.use_pass_direct=False
s.render.bake.use_pass_indirect=False
s.render.bake.use_pass_color=True
s.render.bake.use_selected_to_active=False
s.render.bake.use_clear=True
s.render.bake.margin=8
s.render.bake.margin_type='EXTEND'
s.render.bake.target='IMAGE_TEXTURES'
s.render.bake.use_cage=False
s.render.use_compositing=False
s.render.use_sequencer=False
s.cycles.device='CPU'
if 'optix' in sys.argv:
 prefs=bpy.context.preferences.addons['cycles'].preferences
 prefs.compute_device_type='OPTIX'
 prefs.refresh_devices()
 if any(d.type=='OPTIX' for d in prefs.devices):
  for d in prefs.devices:d.use=d.type=='OPTIX'
  s.cycles.device='GPU'
for i,ob in enumerate(parts):
 ob.modifiers.clear()
 ob.parent=None
 ob.hide_render=False
 ob.hide_viewport=False
 ob.hide_select=False
 ob.hide_set(False)
 bpy.ops.object.select_all(action='DESELECT')
 ob.select_set(True)
 bpy.context.view_layer.objects.active=ob
 me=ob.data
 me.uv_layers.active_index=0
 me.uv_layers[0].active_render=True
 mat=ob.data.materials[0]
 tree=mat.node_tree
 nrm,=[n.image for n in tree.nodes if n.type=='TEX_IMAGE' and n.image and n.image.name.lower().endswith('_nrm.png')]
 assert nrm.packed_file
 (out/f'input_{i}_6.png').write_bytes(bytes(nrm.packed_file.data))
 gr,=[n for n in tree.nodes if n.type=='GROUP']
 group=gr.node_tree=gr.node_tree.copy()
 bsdf,=[n for n in group.nodes if n.type=='BSDF_PRINCIPLED']
 target,=[n for n in group.nodes if n.type=='GROUP_OUTPUT']
 emit=group.nodes.new('ShaderNodeEmission')
 group.links.new(emit.outputs[0],target.inputs[0])
 comb=group.nodes.new('ShaderNodeCombineXYZ')
 for j,name in enumerate(['Metallic','Roughness','Emission Strength']):
  group.links.new(bsdf.inputs[name].links[0].from_socket,comb.inputs[j])
 size=2048 if i==0 else 512
 for key,src,color in [('base',bsdf.inputs['Base Color'].links[0].from_socket,'sRGB'),('pbr',comb.outputs[0],'Non-Color'),('lights',bsdf.inputs['Emission Color'].links[0].from_socket,'sRGB')]:
  group.links.new(src,emit.inputs[0])
  im=bpy.data.images.new('stock%d-%s'%(i,key),width=size,height=size,alpha=False,float_buffer=False)
  im.colorspace_settings.name=color
  for node in tree.nodes:node.select=False
  dest=tree.nodes.new('ShaderNodeTexImage')
  dest.image=im
  dest.select=True
  tree.nodes.active=dest
  bpy.context.view_layer.update()
  result=bpy.ops.object.bake(type='EMIT',uv_layer='UV0',margin=10 if i==0 else 5,margin_type='EXTEND',use_clear=True)
  assert 'FINISHED' in result
  im.file_format='PNG'
  im.filepath_raw=str(out/('%s%d.png'%(key,i)))
  im.save()
  print('BAKE',ob.name,key,im.filepath_raw,flush=True)
  tree.nodes.remove(dest)
  bpy.data.images.remove(im)
print('BAKE OK')
