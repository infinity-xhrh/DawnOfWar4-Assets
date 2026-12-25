"""Import the supplied Relic Chunky DOW3 mesh and texture streams for the walker."""
import sys,zlib
sys.path.insert(0,r'D:\Ai Work\MekGunz\lib')
import texture2ddecoder as tc
from PIL import Image
from pathlib import Path;from struct import unpack_from
def texture(i,codec=None):
 b=Path('src3/'+str(i)+'.rgt').read_bytes()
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
 f=codec or {19:tc.decode_bc1,22:tc.decode_bc3,23:tc.decode_bc3,28:tc.decode_bc7}[fmt]
 pic=Image.frombytes('RGBA',(w,h),f(data[-l:],w,h),'raw','BGRA')
 return pic


