"""Bake the supplied walker's rig into Unity coordinates with neutral bind rotations."""
from motion import parse,ptr,numbers,rotation
from relic import mesh
import numpy as np
from struct import pack
source=[mesh(i,p,True) for i,p in [(343,304202),(344,50597),(345,3856)]]
clips=[parse(t) for t in [15,11,17,16]]
names=clips[0][1]
parents=numbers(ptr[ptr[0x60]+24],32,'<i2')
bind=np.tile(np.eye(4),(32,1,1))
for _,_,_,_,keys,poses,_,_ in source:
 for k,w in zip(keys[1:],poses[1:]):bind[names.index(k),:3]=w
# No vertices on the two toe-end markers.
for i in (26,31): bind[i]=bind[i-1]
assert np.allclose(np.linalg.det(bind),1,atol=1e-4)
mirror=np.diag([-1,1,1])
def to_local(a):
 out=np.empty_like(a)
 for j,p in enumerate(parents):
  out[:,j]=a[:,j] if p<0 else np.linalg.inv(a[:,p])@a[:,j]
 return out
def convert(clip):
 _,keys,_,a=clip
 assert keys==names
 out=a.copy()
 # Relic mesh coordinates are the bind pose. Havok's reference pose is an
 # animated idle, so use the RGM matrices to recover joint axes instead.
 out[:,:,:3,:3]=mirror@a[:,:,:3,:3]@bind[:,:3,:3].transpose(0,2,1)@mirror
 out[:,:,:3,3]=a[:,:,:3,3]@mirror
 local=to_local(out)
 if 'attack_basic' in clip[0]:
  # The source has a few smear frames where the finger pivots travel over a
  # metre away from the wrist. Keep the rotations and lock the steel hinges.
  for j,limit in [(1,.09),(12,.035),(13,.025),(14,.025),(17,.06),(18,.045)]:
   d=local[:,j,:3,3]-local[0,j,:3,3]
   local[:,j,:3,3]=local[0,j,:3,3]+d/np.maximum(1,np.linalg.norm(d,axis=1,keepdims=True)/limit)
 return local
def saw(a):
 # Mirror the lunge for a right-arm saw. Keep the lengths of the actual
 # asymmetric arm links, the left claw and all its fingers.
 m=a.copy()
 for l,r in [(0,0),(1,1),(2,5),(3,6),(4,7),(8,16),(9,17),(10,18),(15,21),
             (22,27),(23,28),(24,29),(25,30),(26,31)]:
  for i,j in [(l,r),(r,l)]:
   m[:,i,:3,:3]=mirror@a[:,j,:3,:3]@mirror
   if i in [0,1,22,27]:m[:,i,:3,3]=a[:,j,:3,3]@mirror
 for j in [11,12,13,14]:m[:,j]=a[0,j]
 return m
def quat(r):
 # Pick the largest quaternion component for stability around half turns.
 x,y,z=np.diag(r)
 v=np.array([[1+x-y-z,r[0,1]+r[1,0],r[0,2]+r[2,0],r[2,1]-r[1,2]],
             [r[0,1]+r[1,0],1-x+y-z,r[1,2]+r[2,1],r[0,2]-r[2,0]],
             [r[0,2]+r[2,0],r[1,2]+r[2,1],1-x-y+z,r[1,0]-r[0,1]],
             [r[2,1]-r[1,2],r[0,2]-r[2,0],r[1,0]-r[0,1],1+x+y+z]])
 q=v[np.argmax(v.diagonal())]
 q/=np.linalg.norm(q)
 assert np.allclose(rotation(q),r,atol=1.e-4)
 return q
def tracks():
 a=[convert(c) for c in clips]
 return a+[saw(a[3])]
def write(f):
 for j,n in enumerate(names):
  f.write(pack('<16si3f',n.encode(),parents[j],*(mirror@bind[j,:3,3])))
 for data in tracks():
  f.write(pack('<i',len(data)))
  for frame in data:
   for m in frame:f.write(pack('<7f',*m[:3,3],*quat(m[:3,:3])))
def weights(i):
 _,_,_,_,keys,_,ji,w=source[i]
 assert (ji[:,0]>0).all() and (ji[w>0,1]>0).all()
 table=np.array([0]+[names.index(n) for n in keys[1:]])
 return np.column_stack([table[ji],w]).astype('u1')
if __name__=='__main__':
 for k,x in enumerate(tracks()):
  for j,p in enumerate(parents):
   if p>=0:x[:,j]=x[:,p]@x[:,j]
  print('track',k,len(x),'feet',np.round(x[:,[24,29],1,3].min(1).min(),2),
   'elbow tip range',np.round((x[:,18]@[-.21,0,2.07,1])[:,:3].max(0),2))
 for i in range(3):print(weights(i).shape)
