from pathlib import Path
from struct import unpack_from
import numpy as np
base=Path(__file__).parent/'geo3'
def take(idx=362):
 t=(base/f'{idx}.txt').read_text().splitlines()
 start,lenb=max((tuple(map(int,x.split()[2:4])) for x in t if 'DATA 8 ' in x),key=lambda p:p[1])
 b=(base/f'{idx}.bin').read_bytes()[start:start+lenb]
 def u(p):return unpack_from('<I',b,p)[0]
 assert u(1)==1
 tris=np.frombuffer(b,'<u2',u(5),9).reshape(-1,3)
 p=9+tris.size*2+13
 p+=u(p)+4
 p+=u(p)*12+4
 n,sz=u(p),u(p+4);p+=8
 assert n>tris.max() and 32<=sz<=64
 v=np.ndarray((n,3),'<f',b,p,(sz,4))
 joint=np.ndarray((n,4),'u1',b,p+12,(sz,1));wt=np.ndarray((n,4),'u1',b,p+16,(sz,1))
 j=joint[np.arange(n),wt[:,[2,1,0,3]].argmax(axis=1)]
 p=b.index(b'identity',p+n*sz)-104
 m=u(p);p+=4
 names=[]
 for i in range(m):
  p+=96
  names.append(b[p+4:p+4+u(p)].decode())
  p+=4+u(p)
 assert j.max()<m
 return v,tris,j,names
if __name__=='__main__':
 for idx in (362,359,360):
  v,t,j,names=take(idx)
  print(idx,len(v),len(t))
  for i,name in enumerate(names):
   if not any(s in name for s in ('head','jaw','eyetraktor','chest_m','scapula','neck','shoulderpad')): continue
   pts=v[j==i]
   if len(pts):print(name,len(pts),pts.min(axis=0).round(3),pts.max(axis=0).round(3))
