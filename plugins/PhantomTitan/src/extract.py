from pathlib import Path
import sys, struct, hashlib, zlib, re
sys.path.insert(0,'../KillaKans')
from parts3 import z
def records(s):
 h=s.read(428);assert h.startswith(b'_ARCHIVE\t')
 toc,sz,base=struct.unpack_from('<QIQ',h,140);s.seek(toc);b=s.read(sz)
 _,_,d0,dirs,f0,files,s0,_=struct.unpack_from('<8I',b)
 def name(p):return b[s0+p:b.index(b'\0',s0+p)].decode().replace('\\','/').lower()
 for j in range(dirs):
  di,_,_,first,end=struct.unpack_from('<5I',b,d0+j*20)
  folder=name(di)
  for i in range(first,end):
   k,_,pos,n,m,date,fl,chk=struct.unpack_from('<IIQIIIHI',b,f0+34*i)
   yield base+pos,n,m,folder+'/'+name(k)
def grab(archive,pattern):
 with z.open(next(n for n in z.namelist() if n.endswith('/DoW3/archives/'+archive+'.sga'))) as s:
  index=sorted(records(s))
  Path('src3/'+archive+'.txt').write_text('\n'.join(p for _,_,_,p in index),'utf8')
  for pos,n,m,path in index:
   if re.search(pattern,path):
    s.seek(pos);raw=s.read(n)
    if n!=m:raw=zlib.decompress(raw)
    assert len(raw)==m
    out=Path('src3')/path.split('/')[-1]
    print(archive,path,len(raw))
    out.write_bytes(raw)
if __name__=='__main__':
 for a in ['ArtHigh','ArtEldar','Art','Attrib']:grab(a,r'/wraithknight/(?:armour/wraithknight_standard_common|archetypes/wraithknight_2range|weapons_ranged/wraithcannon_standard_common_(left|right))/.*\.(rgm|rhka|rgt|rgo|abp)$')
