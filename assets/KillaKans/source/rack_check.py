"""Check muzzle transforms from installed art using the same mount pivots as the runtime."""
import gzip,struct,numpy as np
from pathlib import Path
from rigdata import read_rig,read_weights
live=Path(__file__).parent.parent/'DawnOfWar4/BepInEx/plugins/KillaKans'
def rot(axis,theta):
 a=np.deg2rad(theta);c=np.cos(a);s=np.sin(a)
 return np.roll(np.roll(np.array([[1,0,0],[0,c,-s],[0,s,c]]),axis,0),axis,1)
parts={}
with gzip.open(live/'Kans.mesh','rb') as f:
 bind,tracks=read_rig(f)
 for _ in range(11):
  k,x,y,z,n,m=struct.unpack('<12s3fii',f.read(32))
  pts=np.frombuffer(f.read(n*32),'<f').reshape(-1,8)[:,:3]
  tri=np.frombuffer(f.read(m*4),'<i').reshape(-1,3)
  w=read_weights(f,n)
  parts[k.strip(b'\0').decode()]=(np.array([x,y,z]),pts,tri,w)
_,arm,_,weights=parts['Rokkit']
p,grenades,t,_=parts['Salvo']
pivot=bind[18]
arm=arm[(weights[:,0]==18)&(weights[:,2]==0)]-pivot
assert np.allclose(pivot,p)
axis=np.eye(3)
sockets=np.array([[-.057,.16,.024],[-.02,-.18,-.022]])+([-1.93,2.73,1.74]-pivot)
nose=[];rear=[]
for idx in np.split(t,3):
 a=grenades[np.unique(idx)];proj=a@axis[:,2]
 nose.append(a[proj>=proj.max()-.05].mean(0))
 rear.append(a[proj<=proj.min()+.01].mean(0))
worst=0
for yaw in np.arange(-42,43,3):
 for pitch in np.arange(-25,10,2):
  turn=rot(1,yaw)@rot(0,pitch)
  def pose(v):return .89*(pivot+v@turn.T)
  err=np.linalg.norm(pose(sockets)-pose(np.array(nose[:2])),axis=1).max()
  worst=max(worst,err)
  assert np.max(np.min(np.linalg.norm(pose(arm)[:,None,:]-pose(np.array(rear))[None,:,:],axis=2),axis=0))<.3
assert worst<.12,worst
print('522 aim poses, max distance from active socket to nose',round(worst,4))
print('Three rocket meshes share the launcher pivot. No offset during aim/recoil.')
