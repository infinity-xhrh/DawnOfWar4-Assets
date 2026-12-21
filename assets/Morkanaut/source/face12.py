import bpy
from pathlib import Path
from mathutils import Vector
base=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(base/'Morkanaut-Ironjaw.blend'),load_ui=False)
sc=bpy.context.scene
cam=sc.camera
cam.location=(-.8,-24,8.21);cam.rotation_euler=(Vector((0,-2,7.42))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.ortho_scale=4.65
sc.render.resolution_x=1152;sc.render.resolution_y=766
sc.cycles.samples=22;sc.render.filepath=str(base/'Ironjaw-face.png')
bpy.ops.render.render(write_still=True)
