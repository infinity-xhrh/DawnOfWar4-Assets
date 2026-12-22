"""Inspect the model records in the user's split archive, without installing the game."""
from parts3 import z
from struct import unpack_from as unpack
from pathlib import Path
import zlib,re,sys
def records():
 with z.open(next(i for i in z.namelist() if i.endswith('/DoW3/archives/ArtHigh.sga'))) as s:
  h=s.read(428)
  assert h.startswith(b'_ARCHIVE\t')
  toc,sz,base=unpack('<QIQ',h,140)
  s.seek(toc)
  b=s.read(sz)
  _,_,d0,dirs,f0,files,s0,_=unpack('<8I',b)
  def name(n):return b[s0+n:].split(b'\0')[0].decode()
  for j in range(dirs):
   p,_,_,first,end=unpack('<5I',b,d0+j*20)
   if '\\troops\\killa_kan\\' not in name(p): continue
   for i in range(first,end):
    k,_,pos,n,m,date,fl,chk=unpack('<IIQIIIHI',b,f0+34*i)
    yield i,name(p)+'\\'+name(k),base+pos,n,m,fl
def chunks(b,offset=24,end=None,depth=0):
 if end is None:end=len(b)
 while offset<end:
  kind,tag,v,size,l=unpack('<4s4sIII',b,offset)
  p=offset+20+l
  assert kind in (b'DATA',b'FOLD') and p+size<=end,(offset,kind,tag,size,l)
  name=b[offset+20:p].strip(b'\0').decode('ascii','replace')
  yield depth,tag.decode(),v,p,size,name
  if kind==b'FOLD':yield from chunks(b,p,p+size,depth+1)
  offset=p+size
if __name__=='__main__':
 data=sorted(records(),key=lambda r:r[2])
 Path('geo3').mkdir(exist_ok=True)
 with z.open(next(i for i in z.namelist() if i.endswith('/DoW3/archives/ArtHigh.sga'))) as s, open('geo3/index.txt','w') as idx:
  for i,n,path,c,d,fl in data:
   print(i,d,n,file=idx)
   print(i,n,d);
   s.seek(path);b=s.read(c)
   if c!=d:b=zlib.decompress(b)
   assert len(b)==d
   if n.endswith(('.rgo','.abp')):print(i,n.split('\\')[-1],d,b[:17])
   Path(f'geo3/{i}.bin').write_bytes(b)
   if b.startswith(b'Relic Chunky'):
    with open(f'geo3/{i}.txt','w') as log:
     for level,t,v,p,sz,n in chunks(b):print(' '*level+t,v,p,sz,n[:120],file=log)

