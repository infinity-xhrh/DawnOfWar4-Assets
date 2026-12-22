"""Offline regression for the rig including all three melee tracks and original skin."""
import struct,gzip,sys
from pathlib import Path
import numpy as np
from rigdata import read_rig,read_weights
from motion import parse
source=Path(sys.argv[1]) if len(sys.argv)>1 else Path('payload')
parts={}
with gzip.open(source/'Kans.mesh','rb') as f:
 bind,tracks=read_rig(f)
 for _ in range(11):
  name,x,y,z,n,m=struct.unpack('<12s3fii',f.read(32))
  geometry=np.frombuffer(f.read(32*n),'<f4').reshape(n,8)
  triangles=np.frombuffer(f.read(4*m),'<i4').reshape(-1,3)
  weights=read_weights(f,n)
  parts[name.rstrip(b'\0').decode()]=(geometry[:,:3]+np.array([x,y,z]),triangles,weights,geometry[:,6:])
def skin(name,pose):
 v,t,w,uv=parts[name]
 def point(j):
  a=pose[w[:,j]]
  return (a[:,:3,:3]@(v-bind[w[:,j]])[:,:,None])[:,:,0]+a[:,:3,3]
 a,b=point(0),point(1)
 return a+(b-a)*(w[:,2:3]/255)
def main():
 for i,track in enumerate(tracks):
  if i<4:
   label,names,_,ref=parse([15,11,17,16][i])
   from skin import bind as sourceBind,mirror
   rotations=mirror@ref[:,:,:3,:3]@sourceBind[:,:3,:3].transpose(0,2,1)@mirror
   assert np.max(abs(track[:,:,:3,:3]-rotations))<.001
   free=list(range(32)) if i<2 else [0,22,23,24,25,26,27,28,29,30,31]
   assert np.max(abs(track[:,free,:3,3]-ref[:,free,:3,3]*[-1,1,1]))<.001
  else:label='mirrored saw'
  travel=np.ptp(track[:,13,:3,3],axis=0)
  if i in (2,3):
   assert travel.max()>3.5
  if i==4:assert (track[:,18]@[-.21,0,2.07,1])[:,2].max()>4.5
  gaps=[];worst={}
  for k in parts:
   v,t,w,_=parts[k]
   edges=np.column_stack((t.ravel(),t[:,[1,2,0]].ravel()))
   mixed=(w[edges[:,0]]!=w[edges[:,1]]).any(axis=1)
   ii,jj=edges[mixed].T
   if len(ii)==0:continue
   start=np.linalg.norm(v[ii]-v[jj],axis=1)
   extent=[]
   for frame in track:
    def subset(ids,col):
     j=w[ids,col]
     return (frame[j,:3,:3]@(v[ids]-bind[j])[:,:,None])[:,:,0]+frame[j,:3,3]
    def place(ids):
     a=subset(ids,0)
     return a+(subset(ids,1)-a)*(w[ids,2:3]/255)
    extent.append((np.linalg.norm(place(ii)-place(jj),axis=1)-start).max())
   worst[k]=round(float(max(extent)),3)
  for frame in track:
   gaps.append(min(skin(n,frame)[:,1].min() for n in ['Left','Right']))
  assert max(gaps)<.08 and min(gaps)>-.23
  assert worst['Klaw']<.48 and worst['Rokkit']<.25
  print(label,len(track),'foot contact',np.round([min(gaps),max(gaps)],3),'claw travel',np.round(travel,2),'stretch',worst)
if __name__=='__main__':main()
