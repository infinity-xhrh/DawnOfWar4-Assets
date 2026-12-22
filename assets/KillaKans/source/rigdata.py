"""Read back the same bind poses, hierarchical tracks and weights as Motion.cs."""
import numpy as np,struct
def read_rig(f):
 assert f.read(8)==b'KAN3\x0b\0\0\0'
 parents=[];bind=[]
 for j in range(32):
  name,p,x,y,z=struct.unpack('<16si3f',f.read(32))
  assert -1<=p<j and (p==-1)==(j==0)
  if j==18:assert name.rstrip(b'\0')==b'elbow_r'
  parents.append(p);bind.append([x,y,z])
 tracks=[]
 for frames in [30,54,46,46,46]:
  assert struct.unpack('<i',f.read(4))[0]==frames
  v=np.frombuffer(f.read(frames*32*28),'<f4').reshape(frames,32,7)
  assert np.isfinite(v).all() and np.max(abs(np.linalg.norm(v[:,:,3:],axis=2)-1))<1.e-5
  x,y,z,w=v[:,:,3:].transpose(2,0,1)
  m=np.tile(np.eye(4),(frames,32,1,1))
  m[:,:,:3,3]=v[:,:,:3]
  m[:,:,:3,:3]=np.array([[1-2*y*y-2*z*z,2*x*y-2*z*w,2*x*z+2*y*w],
    [2*x*y+2*z*w,1-2*x*x-2*z*z,2*y*z-2*x*w],
    [2*x*z-2*y*w,2*y*z+2*x*w,1-2*x*x-2*y*y]]).transpose(2,3,0,1)
  for j,p in enumerate(parents):
   if p>=0:m[:,j]=m[:,p]@m[:,j]
  tracks.append(m)
 return np.array(bind),tracks
def read_weights(f,n):
 w=np.frombuffer(f.read(n*3),'u1').reshape(n,3)
 assert w[:,:2].max()<32 and w[:,2].max()<=127
 return w
