"""Assemble the custom models for the actual exposed Lion joints and hand sockets.

U converts a vertex in the rig's Blender frame to Unity local space. The
unmodified model stays in the game. All geometry created here is original.
"""
from core import *
from heads import portrait
from torso import *
from weapons import *
from wingmarch import groundwing,pivots
import angel,khan
U=Matrix(((-1.,0,0),(0,0,1.),(0,-1.,0)))
C=U.transposed()
raw={k:Matrix(v)for k,v in json.loads((work/'attachment.json').read_text()).items()}
J={k:C@m.translation for k,m in raw.items()}
units={'G':.636,'K':.692,'S':.808}
sidecodes=[(-1,'R','Right'),(1,'L','Left')]
BONE={};SAFETY={}
def fresh_ids(c):
 BONE.clear()
 for name in ['root_JNT','spline03_JNT','head_JNT']:
  BONE[name]=[J[name],None if name=='root_JNT'else 'root_JNT'if name=='spline03_JNT'else 'spline03_JNT']
 for i,q,label in sidecodes:
  def add(key,parent):
   n=q+'_'+key+'_JNT';BONE[n]=[J[n],parent];return n
  add('shoulderpauldron','spline03_JNT')
  a=add('arm','spline03_JNT')
  b=add('elbow',a)
  h='att_'+q+'_hand';BONE[h]=[J[h],b]
  a=add('leg','root_JNT');b=add('knee',a);add('ankle',b)
  if c=='S':
   pr='spline03_JNT'
   for tail,(x,y,z) in pivots.items():
    cur=q+'_'+tail;BONE[cur]=[V((i*x*.01,y*.01,z*.01)),pr];pr=cur
 if c=='K':
  BONE['K_cape']=[V((.29,.29,2.76)),'spline03_JNT']
  BONE['K_hem']=[V((.84,.84,1.652)),'K_cape']
  BONE['K_knot']=[V((0,-.117,3.564)),'head_JNT']
 if c=='G':
  BONE['G_chain']=[V((-.15,-.524,1.938)),'root_JNT']
  BONE['G_flare']=[J['att_R_hand'],'att_R_hand']
 if c=='S':
  BONE['S_ribbon']=[V((-.27,.17,1.926)),'root_JNT']
  BONE['S_locks']=[J['head_JNT']+V((0,.089,.165)),'head_JNT']
def body(c):
 s=units[c]
 if c=='G':torsoG()
 if c=='S':angel.waist(True);angel.armour();groundwing(-1);groundwing(1)
 if c=='K':khan.jacket();khan.cape()
 bpy.context.view_layer.update()
 for ob in list(g.collection.objects):
  if ob.type!='MESH':continue
  n=ob.name.partition('Figure.')[2]
  R=Matrix.Identity(3);p=V((0,-.117,2.476));k=s
  bone='spline03_JNT'
  if n.startswith('Waist'):
   p=V((0,-.123,1.944));bone='root_JNT'
  elif n.startswith('Cuirass'):
   p=V((0,-.122,2.469));R=rot((2,0,0));k*=1.025
  elif n.startswith('Gorget'):
   p=J['neck_JNT']-Y*.038-Z*(.074 if c=='K' else .018)
   if c=='K':k*=1.062
  elif n.startswith('Shoulder'):
   side=-1 if '-1' in n else 1;id='R'if side<0 else 'L'
   bone=id+'_shoulderpauldron_JNT'
   p=J[id+'_arm_JNT']+X*(side*.019)+Z*.084
   R=rot((5,-side*(12 if c=='G' else 8),side*(20 if c=='G'else 13)));k*={'G':1.048,'S':.957,'K':1.014}[c]
  elif n.startswith('Backpack'):
   p=V((0,.123,2.501));R=rot((-7,0,0))
  elif n.startswith('Back '):
   p=V((0,.152,2.502));R=rot((-5,0,0))
  elif n.startswith('Halo'):
   p=V((0,.295,3.236));R=rot((4,0,0));k*=.993
  elif n.startswith('Cinctorium'):
   p=V((-.016,-.32,1.853));bone='root_JNT';R=rot((-6,0,0))
  elif n.startswith('Belt'):
   p=V((0,-.123,1.922));bone='root_JNT'
  elif n.startswith('Sash ground'):
   k=1.;p=O.copy();bone='root_JNT'
  elif n.startswith('Aegis'):
   off=V((.37,-.07,4.84)) if c=='S'else V((-.25,.03,5.62))
   R=rot((5,16,20) if c=='S'else(-2,-4,-16)).transposed()
   p=V((0,-.123,2.469))-R@off*s
  elif ' wing 'in n:
   i=-1 if n.startswith('Right')else 1
   bone=('R' if i<0 else 'L')+'_wing'
   k=1.;R=Matrix.Identity(3);p=O.copy()
  elif n.startswith('Cape'):
   p=V((0,-.04,2.465))-V((-.25,.03,5.62))*s
   R=rot((0,0,0))
  else:raise RuntimeError(n)
  ob['anchor']=bone
  ob.matrix_world=Matrix.Translation(p)@R.to_4x4()@Matrix.Scale(k,4)
def skeleton_fit(c):
 # A rigid cuirass, gorget, lamellar skirt and shoulder cups. Rebuild every
 # limb at the rig's actual bone lengths. The long sabatons are ground-aligned.
 fresh_ids(c);body(c)
 s=units[c]
 def tag(f,p):
  n=len(g.collection.objects);f()
  for ob in list(g.collection.objects)[n:]:
   name=ob.name.partition('Figure.')[2]
   ob['anchor']=p(name)if callable(p)else p
 for i,q,label in sidecodes:
  hip,knee,ank,a,e,h=[J[q+'_'+k+'_JNT']for k in ('leg','knee','ankle','arm','elbow','hand')]
  scale={'G':.614,'S':.793,'K':.669}[c]
  with frame(s=scale):
   z=scale*{'G':1.05,'K':.94,'S':.716}[c]*.414+.0024;feet=V((ank.x,ank.y,z))
   tag(lambda:leg(c,i,*[v*100/scale for v in (hip,knee,feet)],-i*5.8,0,0),
       lambda n:q+('_ankle_JNT'if n.startswith('Foot')else '_leg_JNT'if n.startswith('Thigh')else '_knee_JNT'))
  scale=s*(1.21 if c=='G'and q=='L'else 1.088)
  with frame(s=scale):
   tag(lambda:arm_sleeve(c,label,*[v*100/scale for v in (a,e,e.lerp(h,.84))],i*7),
       lambda n:q+('_arm_JNT'if 'joint'in n else '_elbow_JNT'))
  with frame(h*100):
   if q=='R':
    # The stock sword collider extends along local minus Z. Its crossguard runs along local X.
    A=C@raw['att_R_hand'].to_3x3()
    tip=A@-Z;u=A@X;mat=align(tip,u)
    sw={'G':.562,'S':.92,'K':.756}[c]
    tag(lambda:sword(c,O,tip,sw,mat),'att_R_hand')
   elif c=='G':
    with frame(s=.612):tag(lambda:dominion(O),'att_L_hand')
   elif c=='S':
    with piece('Left · reaching hand',O,(9,-19,-12),.676,rate=.45):
     hand(O,None,1.,sun,openhand=True)
    g.collection.objects[-1]['anchor']='att_L_hand'
   else:
    with frame(O,(1,-2,51),.623):tag(lambda:scabbard(O),'att_L_hand')
 k={'G':.617,'S':.614,'K':.588}[c]
 tag(lambda:portrait(c,(J['head_JNT']+V((0,-.087,.133)))*100,{'G':(0,-2,-7),'S':(6,8,9),'K':(1,1,-6)}[c],k,True),'head_JNT')
 bpy.context.view_layer.update()
 for ob in list(g.collection.objects):
  if ob.type=='MESH':
   assert ob['anchor']in BONE,ob.name
   ob.data.transform(ob.matrix_world)
   if ob.name.partition('Figure.')[2].startswith(('Thigh ','Knee ','Foot ','Greave ')):
    origin=J[ob['anchor']].x
    for v in ob.data.vertices:
     v.co.x=origin+(v.co.x-origin)*(.927 if c!='S'else .954)
   if ob.name.partition('Figure.')[2].startswith('Cape'):
    for v in ob.data.vertices:
     drop=sat((2.76-v.co.z)/1.96)
     v.co.x*=.915-.13*drop;v.co.y+=.28*drop
     v.co.z-=.038*drop
   ob.matrix_world=Matrix.Identity(4);ob.data.update()
def show(e,c,view,label=None):
 a={'front':0,'angle':-28,'left':-67,'right':81,'rear':180,'high':-26,'top':-16,'low':18,'edge':-46,'face':8,'hands':48,'game':-34,'side':106}
 cam=e['camera']
 target=V((0,-.1,1.86))
 scale=4.55
 ratio=.886
 if c=='K':target=V((.28,0,1.91));scale=4.83;ratio=1.04
 if c=='S':target=V((0,.19,2.13));scale=5.56;ratio=1.06
 if view in ('angle','rear','left','right','side','edge','game','high','top'):ratio=1.16;scale*=1.25
 tilt=51 if view in ('game','high')else 71 if view=='top'else 4 if view=='low'else 11
 if view=='face':target=V((0,-.14,2.955));scale=2.52;ratio=1.43
 if view=='hands':target=V((-.56,-.43,2.061));scale=3.08;ratio=.938
 cam(target,scale,ratio,a[view],tilt)
 e['draw'](work/(c+'-'+(label or action)+'-'+view))
def run(e):
 for c in sel:
  ob,col=e['assets'][c]=start(c,e['names'][c])
  skeleton_fit(c)
  note(c+' native sockets fitted. '+str(sum(len(o.data.vertices)for o in col.objects if o.type=='MESH'))+' vertices')
  if 'cam'not in e:e['studio']((0,0,2.05),4.63)
  if action!='scene':
   import combat
   combat.compile(e,c,ob,col)
   if action in ('turn','check','inspect'):continue
  e['prep']()
  for view in config['views'].split(','):
   if view!='none':show(e,c,view)
  col.hide_render=True
