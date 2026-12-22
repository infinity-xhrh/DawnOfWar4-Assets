from pathlib import Path
import struct,gzip,sys,math
from PIL import Image
from rigdata import read_rig,read_weights
folder=Path(sys.argv[1]) if len(sys.argv)>1 else Path('payload')
for key in ('portrait','bust'):
 im=Image.open(folder/(key+'.png'));assert im.width==im.height>=384;im.verify()
assert len(gzip.decompress((folder/'steel.bin').read_bytes()))==4194304
names={}
with gzip.open(folder/'Kans.mesh','rb') as f:
 bind,tracks=read_rig(f)
 for _ in range(11):
  k,x,y,z,n,m=struct.unpack('<12s3fii',f.read(32))
  key=k.rstrip(b'\0').decode()
  assert 3<n<65536 and m%3==0 and key not in names
  for a,b,c,nx,ny,nz,s,t in struct.iter_unpack('<8f',f.read(n*32)):
   assert 0<=s<=1 and 0<=t<=1 and .99<nx*nx+ny*ny+nz*nz<1.01
   assert abs(a+x)<3.1 and abs(b+y)<4.2 and abs(c+z)<3.1
  tri=struct.unpack('<%di'%m,f.read(4*m))
  assert min(tri)>=0 and max(tri)<n
  read_weights(f,n)
  names[key]=m//3
 assert f.read()==b''
core=sum(names[x] for x in ['Hull','Klaw','Left','Right'])
for x in ['Dakka','Rokkit','Shokk','Saw','Skorcha']:print(x,core+names[x]+{'Saw':names['Blade'],'Rokkit':names['Salvo']}.get(x,0),'triangles')
print('PASS',folder)
