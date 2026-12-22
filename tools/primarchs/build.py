"""Blender background entry point for the three portrait miniatures."""
import bpy,sys,os,time
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
bpy.ops.wm.read_factory_settings(use_empty=True)
from core import *
import heads
names={'G':'01-Roboute-Guilliman','S':'02-Sanguinius','K':'03-Jaghatai-Khan'}
assets={}
def obj(col,label,source,p):
 o=bpy.data.objects.new(label,source);col.objects.link(o);o.location=p;return o
def aim(o,t):o.rotation_euler=(V(t)-o.location).to_track_quat('-Z','Y').to_euler()
def studio(focus,r):
 global cam,wall,deck,lamps
 group=bpy.data.collections.new('Studio | Cameras and light');scene.collection.children.link(group)
 def area(name,offset,power,h,size):
  l=bpy.data.lights.new(name,'AREA');l.energy=power*r*r;l.color=rgb(h)[:3];l.shape='DISK';l.size=size*r
  o=obj(group,name,l,V(focus)+V(offset)*r);aim(o,focus)
  return o
 lamps=[area('01 | Key',(-.89,-1.22,1.41),43,'FFE1C4',.93),
 area('02 | Ice silk',(.98,-1.49,.58),15.6,'D2E4FF',1.2),
 area('03 | Silver rim',(-.64,.70,1.22),56,'CBE0FF',.85),
 area('04 | Top bevel',(.79,.56,1.54),51,'FFF0D8',.79),
 area('05 | Face reflector',(-.1,-1.38,.07),3.5,'FFEBD4',.86)]
 c=bpy.data.cameras.new('Atelier Orthographic');cam=obj(group,'Hero camera',c,(0,-24,3));c.type='ORTHO';scene.camera=cam
 bg=make('Studio | Deep charcoal','181F2A',.097,.704,grain=0)
 def floor(name,pts):
  m=bpy.data.meshes.new(name);m.from_pydata(pts,[],[(0,1,2,3)]);m.materials.append(bg)
  return obj(group,name,m,(0,0,0))
 deck=floor('Tabletop',[(-60,-60,-.003),(60,-60,-.003),(60,60,-.003),(-60,60,-.003)])
 wall=floor('Backdrop',[(-80,38,-10),(80,38,-10),(80,38,80),(-80,38,80)])
def camera(target,scale,ratio=1,azimuth=0,tilt=10):
 angle=radians(azimuth);a=radians(tilt);wall.rotation_euler.z=angle
 cam.location=V(target)+V((sin(angle)*cos(a),-cos(angle)*cos(a),sin(a)))*32
 aim(cam,target);cam.data.ortho_scale=scale
 size=config['size'];scene.render.resolution_x=round(size*min(1.,ratio));scene.render.resolution_y=round(size/max(1.,ratio))
def draw(base):
 scene.render.filepath=str(base)+'.png'
 bpy.ops.render.render(write_still=True)
 note('Rendered '+str(base.name))
def prep():
 if quality>=5:
  for material in palette.values():
   if material.users>0:patina(material)
def headtest():
 for i,c in enumerate('GSK'):
  root,group=start(c,names[c])
  heads.portrait(c,((i-1)*127,0,66),(0,0,-7 if i!=0 else 6),1.)
  assets[c]=root,group
 studio((0,0,.78),2.61)
 prep()
 for label in config['views'].split(','):
  if label=='front':camera((0,0,.786),3.89,2.44,0,2)
  if label=='side':camera((0,0,.80),3.9,2.27,31,7)
  if label=='hair':camera((.55,0,1.17),5.06,2.2,0,6)
  if label=='back':camera((.59,0,1.12),5.28,2.42,180,13)
  if label in names:camera((('GSK'.index(label)-1)*1.27,0,.782),1.62,.85,12,4)
  draw(work/('Head-'+label))
if action=='check':
 from fittings import fresh_ids,J,raw,U,C,BONE
 from director import write_inputs
 for role in sel:
  fresh_ids(role)
  write_inputs(role)
  A=C@raw['att_R_hand'].to_3x3()
  mat=align(A@-Z,A@X)
  scale={'G':.562,'S':.92,'K':.756}[role]*.01
  tip={'G':(0,0,394),'S':(0,0,231),'K':(127,0,267)}[role]
  anchors={'edge':list(U@(mat@V(tip)*scale)),'heel':list(U@(mat@V((0,0,32))*scale))}
  if role=='G':
   for i in range(2):
    anchors['muzzle'+str(i)]=list(U@(rot((8,0,-13))@V((3.64+19.8*i,-63.21,-29.1))*.00612))
  (work/(role+'.sockets.json')).write_text(json.dumps(anchors,indent=2),'utf8')
elif sel=='heads':headtest()
else:
 from figures import build_figures
 build_figures(globals())
note('Done')
