"""Build an editable motion study from this mod's own local skirmish samples."""
import bpy,struct,math
from pathlib import Path
from mathutils import Quaternion as Quat, Vector as Vec
from bisect import bisect_left
D=Path(bpy.data.filepath).parent
S=bpy.context.scene
with open(D/'study.bin','rb') as f:
 n=struct.unpack('<i',f.read(4))[0]
 bones=[f.read(f.read(1)[0]).decode() for _ in range(n)]
 fmt='<fi'+('f'*(12+n*4))
 rows=list(struct.iter_unpack(fmt,f.read()))
assert len(rows)>150
def orient(x,y,z,w):return Quat((w,x,z,-y)).normalized()
def pos(x,y,z):return Vec((-x,-z,y))
def setup(rows):
 objects=[S.objects[k] for k in bones]
 base=[o.rotation_euler.to_quaternion() for o in objects]
 for obj in objects:obj.rotation_mode='QUATERNION'
 prev={}
 times=[r[0] for r in rows]
 fps=24
 S.render.fps=fps;S.frame_start=1;S.frame_end=round((times[-1]-times[0])*fps)+1
 for frame in range(1,S.frame_end+1):
  t=times[0]+(frame-1)/fps
  hi=min(len(rows)-1,max(1,bisect_left(times,t)))
  row=rows[hi];lo=rows[hi-1]
  frac=min(1,max(0,(t-lo[0])/max(.000001,row[0]-lo[0])))
  for i,o in enumerate(objects):
   idx=12+i*4
   q=orient(*lo[idx:idx+4]).slerp(orient(*row[idx:idx+4]),frac) @ base[i]
   if o.name in prev and q.dot(prev[o.name])<0:q.negate()
   prev[o.name]=q.copy()
   o.rotation_quaternion=q
   o.keyframe_insert(data_path='rotation_quaternion',frame=frame)
   if o.name in ('Mantle','Apron'):
    k=-2 if o.name=='Mantle' else -1
    o.scale.z=lo[k]+frac*(row[k]-lo[k])
    o.keyframe_insert(data_path='scale',frame=frame)
   if o.name=='Pelvis':
    o.location=pos(*lo[9:12]).lerp(pos(*row[9:12]),frac)
    o.keyframe_insert(data_path='location',frame=frame)
 S.frame_set(1)
# Root motion removed for a steady inspection of the footwork and arcs.
setup(rows[192:])
S.camera.location=(7,-11,4.4)
S.camera.rotation_euler=(Vec((0,-.34,2.30))-S.camera.location).to_track_quat('-Z','Y').to_euler()
S.camera.data.ortho_scale=8.55
S.render.resolution_percentage=100;S.render.resolution_x=1008;S.render.resolution_y=704
S.render.engine='BLENDER_WORKBENCH'
sh=S.display.shading
sh.light='STUDIO';sh.studio_light='studio.sl';sh.color_type='MATERIAL';sh.show_specular_highlight=True
sh.show_shadows=True;sh.show_cavity=True;sh.cavity_type='BOTH';sh.show_object_outline=False
S.display.render_aa='5'
S.view_settings.view_transform='Standard';S.view_settings.look='None';S.view_settings.exposure=.5
for mat in bpy.data.materials:
 if 'Phase' in mat.name or 'Emerald' in mat.name:mat.diffuse_color=(.07,.95,.23,1)
S.render.image_settings.media_type='VIDEO'
S.render.image_settings.file_format='FFMPEG'
S.render.ffmpeg.format='MPEG4';S.render.ffmpeg.codec='H264';S.render.ffmpeg.constant_rate_factor='HIGH'
S.render.filepath='//Solemnace-Motion.mp4'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(D/'MotionStudy.blend'))
result={'frames':S.frame_end,'secs':rows[-1][0]-rows[0][0],'samples':len(rows),'joints':bones}
