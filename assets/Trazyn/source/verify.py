import gzip,struct,math
import numpy as np
import pathlib
f=gzip.open(pathlib.Path(__file__).with_name('Solemnace.mesh'))
def read(fmt):
 return struct.unpack(fmt,f.read(struct.calcsize(fmt)))
magic,count,lods=read('<4sii')
assert magic==b'SOL4' and count==18 and lods==3
palette=np.frombuffer(f.read(15*20),dtype='<f4').reshape(15,5)
assert np.isfinite(palette).all()
nodes={a.decode('ascii').strip(chr(0)):np.array(b) for a,*b in (read('<16s3f') for i in range(count))}
assert len(nodes)==count
assert np.linalg.norm(nodes['Hand1']-nodes['Obliterator'])<1e-6
print('Sockets',*nodes)
bounds=[]
for i in range(lods):
 verts=tris=0;pts=[];deg=0;miss=0
 for key,p in nodes.items():
  v,n=read('<2i')
  assert 0<v<300000 and 0<n<600000 and n%3==0
  a=np.frombuffer(f.read(v*32),dtype='<f4').reshape(v,8)
  ix=np.frombuffer(f.read(n*4),dtype='<i4').reshape(-1,3)
  assert np.isfinite(a).all() and ix.max()<v and ix.min()>=0
  assert (a[:,6:]>=0).all() and (a[:,6:]<1).all()
  tiles=(a[:,6:]*4).astype(int)@np.array([1,4])
  assert np.max(tiles)<15 and (np.ptp(tiles[ix],axis=1)==0).all()
  tri=a[ix,:3]
  normal=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
  deg+=np.count_nonzero(np.linalg.norm(normal,axis=1)<1e-10)
  miss+=np.count_nonzero((normal*a[ix,3:6].mean(axis=1)).sum(axis=1)>0)
  pts.append(a[:,:3]+p)
  verts+=v;tris+=n//3
 ps=np.concatenate(pts);size=np.ptp(ps,axis=0)
 assert 4.8<size[1]<5.2 and ps[:,1].min()>-.1
 print('LOD',i,'vertices',verts,'faces',tris,'bounds',size,'degenerate',deg,'triangles aligned with vertex normals',miss)
 assert deg==0 and miss/tris>.99
 bounds.append(size)
assert f.read()==b'' and np.max(np.ptp(bounds,axis=0))<.04
print('OK')
