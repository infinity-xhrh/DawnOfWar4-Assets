"""Object links in the supplied Havok 2014.2 Wraithknight animation pack."""
import struct
from pathlib import Path
full=Path('src3/wraithknight_2range.rhka').read_bytes()
assert full[40:50]==b'hk_2014.2.'
assert full[192:200]==b'__data__'
base,local,shared,classes,exports,_,end=struct.unpack_from('<7I',full,212)
b=full[base:base+end]
def read(pos,fmt):return struct.unpack_from('<'+fmt,b,pos)
def table(start,end,fmt):
 n=struct.calcsize('<'+fmt)
 return {i:a[-1] for i,*a in (read(p,fmt) for p in range(start,end-n+1,n)) if i!=-1}
ptr=table(local,shared,'ii')|table(shared,classes,'iii')
obj=table(classes,exports,'iii')
def dump(p,n):
 for i in range(p,p+n,16):
  print('%05x'%i,' '.join('%08x'%x for x in read(i,'4I')), ' '.join(str(j-i)+'->%x'%ptr[j] for j in range(i,i+16) if j in ptr))
if __name__=='__main__':
 for i,j in ptr.items():
  if j in (1360,1392):
   print('clip',hex(i),hex(j)); dump(i//16*16,32)
 print([ (hex(i),hex(j)) for i,j in ptr.items() if i<0x1e0][:32])
 print([(i,full[256+i:256+i+30].split(b'\0')[0]) for i in set(obj.values())])
 dump(0x750,160)


