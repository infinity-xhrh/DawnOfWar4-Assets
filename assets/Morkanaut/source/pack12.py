"""Independent compressed levels. No need to decompress or upload higher tiers."""
from pathlib import Path
import struct,gzip,numpy as np
here=Path(__file__).resolve().parent
dest=here/'assets12'
dest.mkdir(exist_ok=True)
def write(name,magic,arrays):
 chunks=[gzip.compress(a,compresslevel=4,mtime=0) for a in arrays]
 offset=4+len(chunks)*8
 with (dest/name).open('wb') as out:
  out.write(magic)
  for c in chunks:
   out.write(struct.pack('<ii',offset,len(c)))
   offset+=len(c)
  for c in chunks:out.write(c)
 with (dest/name).open('rb') as inp:
  assert inp.read(4)==magic
  parts=[struct.unpack('<ii',inp.read(8)) for c in chunks]
  for (pos,size),a in zip(parts,arrays):
   assert inp.tell()==pos and gzip.decompress(inp.read(size))==a
  assert not inp.read(1)
 print(name,offset)
def pop(blob):
 pos=nt=nv=0
 keys=[]
 for i in range(15):
  name,x,y,z,n,k=struct.unpack_from('<24s3fii',blob,pos);pos+=44
  v=np.frombuffer(blob,'<f4',8*n,pos).reshape(-1,8);pos+=n*32
  t=np.frombuffer(blob,'<u4',k,pos).reshape(-1,3);pos+=k*4
  assert 3<=n<=250000 and 3<=k<=800000 and t.max()<n and np.isfinite(v).all()
  assert np.max((v[:,:3]**2).sum(1))<260 and np.max((v[:,3:6]**2).sum(1))<1.01
  assert 0<=v[:,6:].min() and v[:,6:].max()<1
  tile=(4*v[:,6:]).astype(int)@[1,4]
  assert (tile[t[:,0]]==tile[t[:,1]]).all() and (tile[t[:,0]]==tile[t[:,2]]).all()
  keys.append((name.rstrip(b'\0').decode(),x,y,z,bool(np.isin(tile,[9,10]).any())))
  nv+=n;nt+=k//3
 print('vertices',nv,'triangles',nt)
 return blob[:pos],blob[pos:],keys
a=gzip.decompress((here/'Morkanaut-Ironjaw.mrk').read_bytes())
b=gzip.decompress((here/'levels12.lod').read_bytes())
assert struct.unpack_from('<4sii',a)==(b'MRK6',2048,15) and struct.unpack_from('<4sii',b)==(b'LOD7',4,15)
hi,extra,ref=pop(a[12+2048**2*8:])
assert not extra
levels=[hi]
b=b[12:]
for i in range(4):
 level,b,keys=pop(b)
 assert keys==ref,[(k,r) for k,r in zip(keys,ref) if k!=r]
 levels.append(level)
assert not b
write('Morkanaut.lod',b'GEO1',levels)
def scale(a,n,t):
 if n==1:return a.tobytes()
 w=2048//n
 v=a.astype(np.float32)/255
 if t==0:v[:,:,:3]**=2.2
 v=v.reshape(w,n,w,n,4).mean(axis=(1,3))
 if t==0:v[:,:,:3]**=(1/2.2)
 if t==3:
  x=v[:,:,:3]*2-1
  v[:,:,:3]=.5+.5*x/np.maximum(np.linalg.norm(x,axis=-1,keepdims=True),.01)
 return np.uint8(np.clip(v*255+.5,0,255)).tobytes()
chunks=[]
with np.load(here/'foundry-12.npz') as f:
 imgs={i:f['arr_'+str(i)] for i in (0,1,3)}
 for n in [4,2,1]:
  chunks.append(b''.join(scale(imgs[t],n,t) for t in ([0,1] if n==4 else [0,1,3])))
  assert len(chunks[-1])==(2048//n)**2*(8 if n==4 else 12)
write('Morkanaut.mrk',b'TEX1',chunks)

