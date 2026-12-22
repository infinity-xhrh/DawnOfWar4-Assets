"""Decode local ArtOrk Havok quantized animation tracks from the Killa Kan's rig."""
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
 skeleton=ptr[p+16]
 anim=ptr[ptr[ptr[p+8]+24]+56]
 parents=numbers(ptr[skeleton+24],32,'<i2')
 names=[name(ptr[ptr[skeleton+40]+16*i]) for i in range(32)]
 rest=numbers(ptr[skeleton+56],32*12).reshape(32,12).astype(float)
 size,n,_,frames,duration,sc,sr,_,_,nc,nr,_,_,stride,si,di,sv,lo,step=read(anim,'4Hf14H')
 assert n==32 and sr==0
 ids=numbers(anim+di,nc+nr,'<u2')
 assert np.all(ids[nc:]%3==1)
 def build(local):
  m=np.tile(np.eye(4),(32,1,1))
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
if __name__=='__main__':
 for k in [17,16,15,11]:
  label,names,rest,a=parse(k);print(label)
  if k==17:
   for i in range(len(names)):print(i,names[i],rest[i,:3,3].round(2),a[0,i,:3,3].round(2))
  for j in [0,1,9,10,11,13,14,17,18,20,24,29]:
   xyz=a[:,j,:3,3]
   print(j,xyz.min(0).round(2),xyz.max(0).round(2),'jump',np.max(np.linalg.norm(np.diff(xyz,axis=0),axis=1)).round(2))
