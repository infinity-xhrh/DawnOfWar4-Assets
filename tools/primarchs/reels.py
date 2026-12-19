"""Offline QA reel. The solver's full pose sequence, no deformation of still images."""
from core import *
import time
rootstage=work/'reels';rootstage.mkdir(exist_ok=True)
actors={}
def setup(e):
 # A real stage and a slowly moving orthographic camera.
 # Faint lathed rings below the model give a fixed reference for its planted feet.
 global floor
 e['wall'].hide_render=True
 e['deck'].hide_render=True
 e['cam'].data.clip_end=245
 scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.112,.139,.207,1.)
 scene.world.node_tree.nodes['Background'].inputs[1].default_value=.626
 for j,l in enumerate(e['lamps']):
  l.data.energy*=[.94,.916,1.155,1.04,1.12][j]
  l.data.size*=1.116
 scene.cycles.max_bounces=3;scene.cycles.diffuse_bounces=1;scene.cycles.glossy_bounces=2
 scene.cycles.use_adaptive_sampling=False
 scene.render.image_settings.compression=6
 stage=make('Stage | Gunmetal stone','222738',.24,.582,grain=0)
 rim=make('Stage | Tarnished bronze','836042',.74,.37,grain=0)
 groove=make('Stage | Fine engraving','111622',.21,.443,grain=0)
 floor,group=start('P','Plinth')
 with piece('Brushed slate'):
  band((0,3,-5.5),1122,9.36,stage,n=112,b=.35)
  for radius in (202,222,516,536,987,1016):
   loop((0,0,-.83),radius,radius,.672 if radius%10==2 else 1.18,groove if radius%10==2 else rim,n=164)
  for j in range(48):
   for r in (212,526):
    a=j*pi/24.
    cube((sin(a)*r,-cos(a)*r,-.742),(3.6 if j%4 else 7,11,1),rim if j%4==0 else groove,.483,(0,0,360*j/48.))
  for j in range(12):
   a=j*pi/6.
   for r in (602,882):
    cube((sin(a)*r,-cos(a)*r,-.741),(1.71,121,1),groove,.49,(0,0,360*j/12.))
  # Wings and a lightning-shaped inlay are engraved, flush with the deck.
  for s in (-1,1):
   for j in range(3):
    path=[(s*47,-99-j*14,-.614),(s*79,-89-j*14,-.614),(s*(154-j*16),-43-j*20,-.614)]
    bladepath(path,[1.2,3.05,.1],.55,groove,guide=Y)
  for s in (-1,1):
   a=V((s*28,-111,-.583));loop(a,7.7,7.7,.562,rim,n=16)
 # Physical camera sweep is backed by a seamless horizon.
 with piece('Cyclorama'):
  rows=[(-.95,900),(-.4,1106),(.17,1166),(16.,1277),(55.,1362),(136,1445),(246,1506),(390.,1534),(980,1548),(2100,1552)]
  rings=[]
  for z,r in rows:rings.append(oval(z,r,r,n=160))
  stitch(rings,stage,cap=False,reverse=True)
 note('Stage ready')
def sat2(u):
 u=sat(u);return u*u*(3.-2.*u)
def path(u):
 # Integrate speed so that the stationary foot rests on the plinth.
 return .0 if u<.071 else 3.41*sat2((u-.071)/.635)
def frame(e,c,f):
 u=f/144;t=u*6.
 scene.frame_set(f+1)
 d=1.41-path(u)
 for k,(root,col,rig)in actors.items():
  if c!=k and c!='ALL':col.hide_render=True;continue
  col.hide_render=False
  angle=0
  if c=='ALL':
   pos={'G':(-3.17,-.231,0),'S':(0,.549,0),'K':(3.127,-.195,0)}[k]
   angle={'G':-6,'S':-1,'K':5}[k]
  else:pos=(0,0,0)
  root.rotation_euler.z=radians(angle);root.location=V(pos)+Y*d
 e['cam'].data.clip_start=23.0
 if c=='ALL':
  yaw=-11.7+22.4*sat2(u);size=12.56-.23*sin(u*pi)
  tilt=11.3+3.86*sin(u*pi)
  mid=V((.121,d+.103,2.301))
 else:
  zoom=sat2((t-.12)/1.05)
  pull=sat2((t-3.07)/1.16)
  left={'G':-23.,'S':-12.,'K':19.}[c]
  yaw=left*(1-zoom)+zoom*((-12. if c!='K'else -22.)+18.*sin(u*pi*1.46))
  yaw+=(-22 if c!='K'else -4)*sat2((t-3.58)/1.14)
  tilt=6.75+10.5*sin(pi*u)**2-3.8*pull
  target={'G':(0,2.04),'S':(.08,2.126),'K':(.26,2.104)}[c]
  height={'G':4.967,'S':5.149,'K':5.39}[c]
  base={'G':2.77,'S':3.27,'K':2.907}[c]
  destH=height+(1.21 if c!='S' else .975)*pull
  size=(base*(1-zoom)+destH*zoom)*16/9
  mid=V((target[0]*zoom,d-.225,(1-zoom)*2.827+zoom*(target[1]+pull*.46)))
  side=V((cos(radians(yaw)),sin(radians(yaw)),0))
  mid+=side*(-.306-(.39 if c=='S' else .57)*(1.-zoom))
 # Track lights loosely with the blocking, no uniform light attached to the skin.
 for j,l in enumerate(e['lamps']):
  l.location.y=l.get('y0',l.location.y)+d*.8
  if not l.get('y0',False):l['y0']=l.location.y-d*.8
 e['camera'](mid,size,16/9,yaw,tilt)
 bpy.context.view_layer.update()
def capture(e,c,col,rig,flags):
 actors[c]=e['assets'][c]+(rig,)
 if c!=sel[-1]:return
 setup(e)
 if len(sel)>1:which=['ALL'] if 'line'in flags else ['ALL','G','S','K']
 else:which=[c]
 if 'ground'in flags:which=['ALL','S']if 'still'not in flags else ['ALL']
 for k in which:
  renderdir=rootstage/(k+'new'if 'ground'in flags else k);renderdir.mkdir(exist_ok=True)
  indices=range(144)
  if 'test'in flags:indices=[0,35,105,116]
  if 'quick'in flags:indices=[39]
  if 'still'in flags:indices=[2]
  for f in indices:
   label='take'
   if 'test'in flags or 'quick'in flags:label='p'
   if 'still'in flags:label='cover'
   target=renderdir/(label+'%04d'%f)
   if (target.with_suffix('.png')).exists()and label=='take':continue
   frame(e,k,f)
   scene.render.filepath=str(target)+'.png'
   bpy.ops.render.render(write_still=True)
   if f%6==0 or f==143:note('REEL '+k+' frame '+str(f+1))
