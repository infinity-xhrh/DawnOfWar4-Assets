"""Inspect local Unity clips. Report timing, excursion and pose ranges, never export tracks."""
import sys,struct,glob
import numpy as np
sys.path.insert(0,'../_work/texfix/pydeps')
import UnityPy
def load(prefix):
 return UnityPy.load(glob.glob('../Addressables/Base/'+prefix+'*.bundle')[0])
rig=load('6b7870e28db16ec2')
avatars={o.read().m_Name:o.read() for o in rig.objects if o.type.name=='Avatar'}
clips=load('24606cdea43e63e4')
def rot(x,y,z,w):
 return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+w*y)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-w*x)],[2*(x*z-w*y),2*(y*z+w*x),1-2*(x*x+y*y)]])
def matrix(q):
 if len(q)==4:return rot(*(q/np.linalg.norm(q)))
 x,y,z=np.radians(q)*.5
 return rot(0,np.sin(y),0,np.cos(y)) @ rot(np.sin(x),0,0,np.cos(x)) @ rot(0,0,np.sin(z),np.cos(z))
def channels(clip,t):
 c=clip.m_MuscleClip.m_Clip.data
 stream=c.m_StreamedClip
 keys=[[] for i in range(stream.curveCount)]
 raw=np.asarray(stream.data,'<u4').tobytes()
 p=0
 while p<len(raw):
  sec,n=struct.unpack_from('<fi',raw,p);p+=8
  for j in range(n):
   k,a,b,deriv,val=struct.unpack_from('<i4f',raw,p);p+=20
   keys[k].append((sec,val))
 out=[np.interp(t,*zip(*k)) for k in keys]
 dense=c.m_DenseClip
 out.extend(np.array(dense.m_SampleArray).reshape(dense.m_FrameCount,-1).T[:,:len(t)])
 out.extend(np.full(len(t),x) for x in c.m_ConstantClip.data)
 offset=0
 for b in clip.m_ClipBindingConstant.genericBindings:
  size=({1:3,2:4,3:3,4:3}.get(b.attribute,1) if b.typeID==4 else 1)
  if b.typeID==4:yield b.path,b.attribute,np.array(out[offset:offset+size]).T
  offset+=size
 assert offset==len(out),(offset,len(out))
def measure(actor,folder,name):
 av=next(a for k,a in avatars.items() if k.startswith(actor))
 path=next(p for p in clips.container if ('/'+actor.split('_hyper')[0]+'/') in p and p.endswith('/'+folder+'/'+name+'.anim'))
 clip=clips.container[path].read();length=clip.m_MuscleClip.m_StopTime
 t=np.arange(round(length*clip.m_SampleRate)+1)/clip.m_SampleRate
 table=dict(av.m_TOS);b=av.m_Avatar
 base={table[k]:x for k,x in zip(b.m_AvatarSkeleton.data.m_ID,b.m_AvatarSkeletonPose.data.m_X)}
 vars={(table[k],a):v for k,a,v in channels(clip,t) if k in table}
 staff='chrono' in actor
 names=['ROOT','root_JNT','spline03_JNT','R_hand_JNT']+(['eff_staff'] if staff else ['R_ankle_JNT','L_ankle_JNT','R_knee_JNT'])
 def vec(v):return np.array([getattr(v,x) for x in 'xyzw' if hasattr(v,x)])
 data={n:[] for n in names}
 for i in range(len(t)):
  p={};q={}
  for path in sorted(base,key=len):
   bone=path.split('/')[-1]
   parent=path.rpartition('/')[0]
   tr=base[path]
   a=vars.get((path,1));r=vars.get((path,2),vars.get((path,4)))
   rotation=matrix(vec(tr.q) if r is None else r[i])
   pos=vec(tr.t) if a is None else a[i]
   p[path]=p[parent]+q[parent]@pos if path else pos
   q[path]=q[parent]@rotation if path else rotation
   if bone in data:data[bone].append(p[path])
 xyz={k:np.array(v) for k,v in data.items()}
 print(actor,name,'duration %.3fs'%length,'fps',clip.m_SampleRate,'root displacement',np.round(xyz['ROOT'][-1]-xyz['ROOT'][0],3))
 def report(label,track):
  print(' ',label,'range xyz',np.round(np.ptp(track,axis=0),3),'peak z %.3fs'%t[track[:,2].argmax()],'peak y %.3fs'%t[track[:,1].argmax()])
 report('hips',xyz['root_JNT']-xyz['ROOT'])
 report('grip',xyz['R_hand_JNT']-xyz['root_JNT'])
 if staff:
  tip=xyz['eff_staff']-xyz['root_JNT']
  report('staff socket',tip)
  speed=np.linalg.norm(np.diff(tip,axis=0),axis=1)
  print('  peak speed at %.3fs, %.2f units/s'%(t[speed.argmax()],speed.max()*clip.m_SampleRate))
 else:
  for k in ['R_ankle_JNT','L_ankle_JNT','R_knee_JNT']:report(k,xyz[k]-xyz['ROOT'])
for actor in ['nec_lychguard_hyperphaseswd','nec_warrior']:
 measure(actor,'motion','default_move_F')
for name in ['SG_HI_HI','SG_HI_HI_var01','SH_HI_HI']:
 measure('nec_chronomancuniq','sync-combat',name)
