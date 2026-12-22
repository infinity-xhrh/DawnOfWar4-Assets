"""Three authored motion studies and a continuous action reel.
Generate only the exposed socket samples. Probe.cs then runs the production
decoder, joint solver and skinning checks before Blender admits any animation.
These clips contain no recorded animation from the game.
"""
from core import *
from fittings import U,C,J,raw,sidecodes,BONE
from combat import bind_record
import struct
FPS=24
SHOTS={'Idle':72,'March':32,'Strike':56,'Exhibition':144,'PatternA':84,'PatternB':84,'PatternC':84}
def ease(low,high,x):
 t=sat((x-low)/(high-low));return t*t*(3-2*t)
def between(v,w):
 q=V(v).rotation_difference(V(w))
 return q.to_matrix()
def orient(base,dest,twist):
 return between(twist@base,dest)@twist
def swing(q,a):
 return Matrix.Identity(3).to_quaternion().slerp(q.to_quaternion(),a).to_matrix()
def reach(start,target,hinge,end,pole):
 a=(hinge[1]-hinge[0]).length;b=(end-hinge[1]).length
 line=target-start
 L=max(abs(a-b)+.011,min(line.length,a+b-.0041))
 d=line.normalized()
 across=(V(pole)-d.dot(V(pole))*d).normalized()
 if across.length<.5:across=d.cross(Y).normalized()
 f=(a*a-b*b+L*L)/(2*L)
 return start+d*f+across*sqrt(max(0,a*a-f*f)),start+d*L
def track(u,stops):
 for (at,x),(t,y)in zip(stops,stops[1:]):
  if u<t:return mix(x,y,ease(at,t,u))
 return stops[-1][1]
def envelope(mode,u):
 x=u*SHOTS[mode]/FPS
 if mode=='March':return x,u*tau,1.,0.
 if mode=='Strike':return x,x*4.,0.,u
 if mode=='Exhibition':
  return x,3.88*(x-.706),ease(.51,1.24,x)*(1-ease(3.23,3.88,x)),sat((x-3.58)/2.26)
 return x,x*.51,0.,0.
def sample(c,mode,u):
 t,phase,move,at=envelope(mode,u)
 if mode=='Exhibition':at=0.
 breath=sin(tau*u*(2 if mode=='Exhibition'else 1))
 turn=sin(tau*u)
 inhale=cos(tau*u)
 load=ease(.08,.321,at)*(1-ease(.334,.581,at))
 cut=ease(.337,.618,at)*(1-ease(.69,.978,at))
 lunge=ease(.285,.56,at)*(1-ease(.668,.932,at))
 swingBack=track(at,[(0,0),(.083,0),(.3,-1.),(.351,-.99),(.574,.98),(.641,1.),(.71,.795),(.965,0),(1,0)])
 # Both legs are solved by two-link IK with a planted phase and a toe lift.
 pose={}
 root=J['root_JNT']+V((.018*turn+.043*cos(phase)*move,-.039-.173*lunge,
                    -.102+.016*breath-.043*load-.074*cut-.071*move-.037*cos(phase*2)*move))
 rootD=rot((2+2*move,1.2*turn+2.2*move*sin(phase),-3+3*turn+11*swingBack+5*sin(phase)*move))
 pose['root_JNT']=(root,rootD)
 for i,q,label in sidecodes:
  leg,knee,ankle=[J[q+'_'+v+'_JNT']for v in ('leg','knee','ankle')]
  h=root+rootD@(leg-J['root_JNT'])
  play=phase+pi*(i>0)
  x=i*({'G':.486,'S':.392,'K':.521}[c]-.136*move+.035*cut)
  y=ankle.y+i*({'G':.25,'S':.223,'K':.314}[c])*(1-move)+.484*cos(play)*move-.275*lunge*(i<0)
  z=ankle.z+(.274*max(0,sin(play))**1.56)*move+(.175*sin(pi*lunge))*(i<0)
  kn,ft=reach(h,V((x,y,z)),(leg,knee),ankle,(i*.37,-1.,0))
  D=orient(ankle-knee,ft-kn,axis(Z,i*(14-6*move)+1.7*turn))
  pose[q+'_knee_JNT']=(kn,D)
 spine=root+rootD@(J['spline03_JNT']-J['root_JNT'])
 pitch=3.31+.88*inhale+8.2*move-9*load+13.4*cut
 yaw={'G':-6,'K':-14,'S':-8}[c]+3.43*turn+31*swingBack-8.3*sin(phase)*move
 R=rot((pitch,-2.7-4.5*load+6*cut+1.68*turn,yaw))
 pose['spline03_JNT']=(spine,R)
 head=spine+R@(J['head_JNT']-J['spline03_JNT'])
 pose['head_JNT']=(head,rot((4+2.66*inhale+6*cut,-2*turn+3*swingBack,yaw*.281+7*turn+7*cut)))
 # Sync the crossguard, fingers and sword. Separate guards share a single socket.
 rest_offset={'G':(-.446,-.693,-.196),'S':(-.36,-.649,.272),'K':(-.459,-.468,.375)}
 rest_tip={'G':(-.24,-.348,.911),'K':(.05,-.409,.946),'S':(.346,-.633,-.773)}
 for i,q,label in sidecodes:
  isR=i<0
  arm,el,h,cap=[J[q+'_'+name+'_JNT']for name in ('arm','elbow','hand','shoulderpauldron')]
  origin=spine+R@(arm-J['spline03_JNT'])
  f=sin(phase)*move
  if isR:
   s=V(rest_offset[c])+V((.033*turn,.017*breath+.28*f,.047*breath-.144*move))
   off=track(at,[(0,s),(.071,s),(.291,V((-.523,.096,.674))),(.352,V((-.491,-.07,.728))),
               (.445,V((-.306,-.651,.545))),(.562,V((.269,-.838,-.158))),(.673,V((.49,-.593,-.427))),
               (.771,V((.18,-.532,-.581))),(.964,s),(1,s)])
  else:
   s=V({'G':(.253,-.766,-.34),'K':(.265,-.583,-.527),'S':(.393,-.477,-.566)}[c])
   off=s+V((.04*inhale+.141*load,-.295*f-.06*load+.351*cut,.038*inhale+.223*load-.139*cut))
  e,w=reach(origin,origin+R@off,(arm,el),h,R@V((.572*i,.32,-.949)))
  upper=orient(el-arm,e-origin,R);fore=orient(h-el,w-e,R)
  caprot=R@swing(R.transposed()@upper,.38)
  pose[q+'_shoulderpauldron_JNT']=(origin+caprot@(cap-arm),caprot)
  pose[q+'_elbow_JNT']=(e,fore)
  if isR:
   tip=V(rest_tip[c])+V((.065*turn,-.045*breath,.07*f))
   tip=track(at,[(0,tip),(.103,tip),(.26,V((-.448,.47,.934))),(.356,V((-.442,.6,.91))),
           (.41,V((-.508,-.04,.898))),(.508,V((.04,-.99,.177))),(.589,V((.512,-.77,-.483))),
           (.657,V((.377,-.635,-.761))),(.75,V((-.114,-.752,-.642))),(.863,V((-.526,-.782,.085))),
           (.99,tip),(1,tip)])
   src=C@raw['att_R_hand'].to_3x3();A=align(src@-Z,src@X)
   direction=R@tip.normalized()
   # Transport a tangential axis with the blade, keeping it well-defined as the blade
   # passes through vertical at the apex.
   width=R@(axis(Y,22*turn+19*load)@X)
   if abs(width.normalized().dot(direction))>.954:width=R@X
   handD=align(direction,width)@A.transposed()
  else:
   handD=R@rot((-11+8*breath+8*move,-8-12*load,3+7*turn))
   if c=='G':handD=R@rot((4*breath+24*load-21*cut,12+7*turn,4-8*cut))
  pose['att_'+q+'_hand']=(w,handD)
 return pose,(t,move,cut+load*.443)
def write_inputs(c):
 keys=[key for key in BONE if bind_record(key)['native']]
 assert len(keys)==11
 total=sum(n+1 for n in SHOTS.values())
 with (work/(c+'.test')).open('wb')as f:
  f.write(struct.pack('<I',total))
  for name,N in SHOTS.items():
   for i in range(N+1):
    if name.startswith('Pattern'):
     from choreography import move
     poses,v=move(c,name,i/N,sample)
    elif name=='Strike' or (name=='Exhibition' and i>=93):
     from choreography import move
     if name=='Strike':poses,v=move(c,'PatternD',i/N,sample)
     else:
      def endguard(role,mode,u):return sample(role,'Exhibition',i/N)
      poses,v=move(c,'PatternD',(i-93)/(N-93),endguard)
     v=(i/FPS,v[1],v[2])
    else:poses,v=sample(c,name,i/N)
    f.write(struct.pack('<3f',*v))
    for key in keys:
     p,D=poses[key]
     q=(U@D@C@raw[key].to_3x3()).to_quaternion()
     f.write(struct.pack('<7f',*(U@p),q.x,q.y,q.z,q.w))
 note(c+' synthetic socket frames '+str(total))
