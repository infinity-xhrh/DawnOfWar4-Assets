"""Apply secondary, presentation-only animation after the C# socket solve.
Never distribute saved game poses. Input here is the hand-authored 563 frame stream."""
from pathlib import Path
import json,numpy as np,math,sys
def mul(a,b):
 return np.r_[a[3]*b[:3]+b[3]*a[:3]+np.cross(a[:3],b[:3]),a[3]*b[3]-np.dot(a[:3],b[:3])]
def spin(v,q):
 t=2*np.cross(q[:3],v)
 return v+q[3]*t+np.cross(q[:3],t)
def rot(axis,t):
 return np.array([*(np.array(axis)*math.sin(t/2)),math.cos(t/2)])
def ease(a,b,x):
 r=np.clip((x-a)/(b-a),0.,1.);return r*r*(3-2*r)
def arch(a,b,c,d,x):
 return ease(a,b,x)*(1-ease(c,d,x))
def process(root,restore=False):
 f=root/'S.pose';orig=root/'S.motionbase'
 if restore and orig.exists():data=orig.read_bytes()
 else:data=f.read_bytes();orig.write_bytes(data)
 src=np.frombuffer(data[4:],dtype='<f4').reshape(563,27,7)
 meta=json.loads((root/'out'/'S.audit.json').read_text(encoding='utf8'));idx={z['name']:i for i,z in enumerate(meta['bones'])}
 m=src.copy().astype(np.float64)
 limits=[]
 for i in range(308,563):
  row=m[i];group=(i-308)//85;u=((i-308)%85)/84
  for code,s in [('L',-1),('R',1)]:
   lag=u-.013*s
   if group==0:
    # Flight feathers rotate outward from the wrist. The elbows stay bent;
    # flight is one compression, a drive, braking and a slow return to guard.
    a=arch(.036,.196,.367,.508,lag)
    b=arch(.409,.547,.634,.889,lag)
    fan=.942*a+.664*b
    flare=.272*a-.103*arch(.22,.32,.377,.51,u)+.301*b
    reef=.25*arch(.339,.455,.483,.578,lag)
   elif group==1:
    a=arch(.041,.267,.39,.631,u) if s<0 else arch(.24,.45,.55,.761,u)
    flare=.104*a;fan=.429*a;reef=.057*a
   else:
    a=arch(.1,.302,.37,.556,u) if s>0 else arch(.382,.516,.689,.92,u)
    flare=-.074*a;fan=.357*a;reef=.134*a
   keys=[idx[code+'_'+j] for j in ('wing','elbow_wing','pinions','bladelets')]
   for z,(pitch,yaw,roll) in enumerate([(flare*.34,-s*reef,-s*.053*fan),(.166*flare,s*.046*fan,-s*.178*fan),
                    (-flare*.528,s*.124*fan,s*.918*fan),(flare*.191,s*.124*fan,s*.254*fan)]):
    p0=row[keys[z],:3].copy()
    q=mul(mul(rot([0,1,0],yaw),rot([1,0,0],pitch)),rot([0,0,1],roll))
    for j in keys[z:]:
     row[j,:3]=p0+spin(row[j,:3]-p0,q);nq=mul(q,row[j,3:]);row[j,3:]=nq/np.linalg.norm(nq)
  if group==0:
   for name,scale in [('S_ribbon',.72),('S_locks',.27)]:
    j=idx[name];row[j,3:]=mul(rot([1,0,0],scale*arch(.155,.314,.514,.704,u)),row[j,3:])
 assert np.max(np.abs(m[:308]-src[:308]))==0
 for a,bd in enumerate(meta['bones']):
  if bd['native']:assert np.max(np.abs(m[:,a,:]-src[:,a,:]))==0
  if bd['name'].endswith(('wing','pinions','bladelets')) and not bd['name'].endswith(('_R_wing','_L_wing')):
   par=idx[bd['parent']]
   err=np.abs(np.linalg.norm(m[:,par,:3]-m[:,a,:3],axis=1)-np.linalg.norm(src[:,par,:3]-src[:,a,:3],axis=1))
   limits.append(float(err.max()))
 assert max(limits)<2e-5
 f.write_bytes(data[:4]+m.astype('<f4').tobytes())
 print('Clips 1-4 unchanged. Wing link length drift',max(limits))
if __name__=='__main__':process(Path(sys.argv[1]),'--restore' in sys.argv)
