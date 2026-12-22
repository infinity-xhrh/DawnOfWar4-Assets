"""Import the supplied Relic Chunky DOW3 mesh and texture streams for the walker."""
import sys,zlib
sys.path.insert(0,r'D:\Ai Work\MekGunz\lib')
import texture2ddecoder as tc
from PIL import Image
from measure3 import *
def texture(i,codec=None):
 b=Path('reference3/'+str(i)+'.bin').read_bytes()
 p=b.index(b'TMAN')+16;t=b.index(b'TDAT')+20
 u=lambda p:unpack_from('<I',b,p)[0]
 w,h,fmt,n=u(p+4),u(p+8),u(p+24),u(p+29)
 a=p+33+4*n
 data=b''
 for m in range(sum(u(p+33+4*j) for j in range(n))):
  l,c=u(a),u(a+4);a+=8
  block=b[t:t+c];t+=c
  data+=block if l==c else zlib.decompress(block)
 assert t==len(b)
 ix,x,y,l=unpack_from('<4I',data,len(data)-(w*h//2 if fmt==19 else w*h)-16)
 assert (ix,x,y)==(0,w,h),(ix,x,y,fmt,w,h)
 f=codec or {19:tc.decode_bc1,23:tc.decode_bc3,28:tc.decode_bc7}[fmt]
 pic=Image.frombytes('RGBA',(w,h),f(data[-l:],w,h),'raw','BGRA')
 return pic
def mesh(i,p,skin=False):
 b=(base/f'{i}.bin').read_bytes()[p:]
 def u(p):return unpack_from('<I',b,p)[0]
 p=5;faces=[]
 for k in range(u(1)):
  count=u(p);faces.append(np.frombuffer(b,'<u2',count,p+4).reshape(-1,3))
  p+=4+2*count+13;p+=u(p)+4
 p+=u(p)*12+4
 n,sz=u(p),u(p+4);p+=8
 a=lambda dim,off,fmt='<f':np.ndarray((n,dim),fmt,b,p+off,(sz,np.dtype(fmt).itemsize))
 v=a(3,0)
 uv=a(2,32).copy()
 joint=a(4,12,'u1');wt=a(4,16,'u1')
 j=joint[np.arange(n),wt[:,[2,1,0,3]].argmax(axis=1)]
 p=b.index(b'identity',p+n*sz)-104
 m=u(p);p+=4
 names=[];bind=[]
 for k in range(m):
  bind.append(np.frombuffer(b,'<f4',12,p).reshape(4,3).T.copy())
  p+=96
  names.append(b[p+4:p+4+u(p)].decode());p+=4+u(p)
 assert j.max()<m
 if skin:
  assert np.all(wt[:,[0,3]]==0) and np.all(wt.sum(1)==255)
  return v,uv,faces,j,names,bind,joint[:,:2],wt[:,1]
 return v,uv,faces,j,names
if __name__=='__main__':
 for i,p in [(343,304202),(344,50597),(345,3856),(343,4000)]:
  v,uv,t,j,names=mesh(i,p);print(i,len(v),uv.min(0),uv.max(0),v.min(0),v.max(0))
  if i==345:
   for k,s in enumerate(names):
    a=v[j==k]
    if len(a): print(s,len(a),a.mean(0))
 for i in [621,623,634,636,647,649,629,631]:
  pic=texture(i);print(i,pic.getextrema());pic.save(f'reference3/{i}.png')

