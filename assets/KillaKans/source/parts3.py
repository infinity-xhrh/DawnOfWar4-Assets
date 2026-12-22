import io, zipfile, bisect, pathlib, os, re, struct, sys
class Parts(io.RawIOBase):
 def __init__(self,parts):
  self.ends=[];self.parts=[];self.pos=0;self.size=0
  for i,p in enumerate(parts):
   assert int(p.suffix[1:])==i+1
   self.parts.append(p.open("rb"))
   self.size+=p.stat().st_size;self.ends.append(self.size)
 def readable(self):return True
 def seekable(self):return True
 def tell(self):return self.pos
 def seek(self,n,w=0):
  p=n+(0,self.pos,self.size)[w]
  if p<0:raise OSError('seek')
  self.pos=p;return p
 def read(self,n=-1):
  if n<0:n=self.size-self.pos
  out=[]
  while n>0 and self.pos<self.size:
   i=bisect.bisect_right(self.ends,self.pos)
   p=self.parts[i];p.seek(self.pos-(self.ends[i-1] if i>0 else 0))
   a=p.read(min(n,self.ends[i]-self.pos))
   if not a:raise IOError()
   self.pos+=len(a);n-=len(a);out.append(a)
  return b''.join(out)
 def close(self):
  for p in self.parts:p.close()
  super().close()
parts=sorted(pathlib.Path(r'E:\DOW3').glob('*/*/*.zip.[0-9][0-9][0-9]'))
f=Parts(parts)
if __name__=='__main__':print(len(parts),f.size,f.read(10),f.seek(-22,2),f.read(10))
z=zipfile.ZipFile(f)
if __name__=='__main__':
 print('entries',len(z.infolist()))
 for a in sorted(z.infolist(),key=lambda x:-x.file_size)[:30]:
  print(a.file_size, a.compress_type,a.flag_bits,a.filename[-102:])

