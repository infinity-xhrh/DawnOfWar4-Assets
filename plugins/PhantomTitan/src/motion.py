"""Decode local ArtEldar Havok quantized animation tracks from the Wraithknight's rig."""
from hk import *
import numpy as np
def numbers(off,count,t='<f4'):
 return np.frombuffer(b,t,count,off)
def rotation(q):
 x,y,z,w=q
 return np.array([[1-2*y*y-2*z*z,2*x*y-2*z*w,2*x*z+2*y*w],
                  [2*x*y+2*z*w,1-2*x*x-2*z*z,2*y*z-2*x*w],
                  [2*x*z-2*y*w,2*y*z+2*x*w,1-2*x*x-2*y*y]])
def unpackrot(v):
 a,b,c=map(int,v)
 skip=(a>>15)+2*(b>>15)
 q=((np.array([a,b,c])&32767)-16383)/ (16383*np.sqrt(2))
 return np.insert(q,skip,(-1 if c>>15 else 1)*np.sqrt(max(0,1-q@q)))
def name(i):return b[i:i+50].split(b'\0')[0].decode().lower()
def parse(track):
 p=0x50+track*24
 skeleton=ptr[p+16];NB=read(skeleton+32,'I')[0]
 anim=ptr[ptr[ptr[p+8]+24]+56]
 parents=numbers(ptr[skeleton+24],NB,'<i2')
 names=[name(ptr[ptr[skeleton+40]+16*i]) for i in range(NB)]
 rest=numbers(ptr[skeleton+56],NB*12).reshape(NB,12).astype(float)
 size,n,_,frames,duration,sc,sr,_,_,nc,nr,_,_,stride,si,di,sv,lo,step=read(anim,'4Hf14H')
 assert n==NB and sr==0
 ids=numbers(anim+di,nc+nr,'<u2')
 assert np.all(ids[nc:]%3==1)
 def build(local):
  m=np.tile(np.eye(4),(NB,1,1))
  for j,parent in enumerate(parents):
   m[j,:3,3]=local[j,:3]
   m[j,:3,:3]=rotation(local[j,4:8])
   if parent>=0:m[j]=m[parent]@m[j]
  return m
 a=[]
 for i in range(frames):
  t=rest.copy()
  f=anim+size+stride*i
  t.ravel()[numbers(anim+si,sc,'<u2')]=numbers(anim+sv,sc)
  t.ravel()[ids[:nc]]=numbers(anim+lo,nc)+numbers(anim+step,nc)*numbers(f,nc,'<u2')
  for j,v in zip(ids[nc:]//3,numbers(f+nc*2,nr*3,'<u2').reshape(-1,3)):t[j,4:8]=unpackrot(v)
  a.append(build(t))
 return name(ptr[p]),names,build(rest),np.array(a)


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


