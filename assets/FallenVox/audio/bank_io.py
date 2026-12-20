"""Round-trip the TG51 voice bank. Review order is distinct from Unity's lane order."""
from pathlib import Path
from hashlib import sha256
import json,io,wave,struct,argparse
def require(ok,why):
 if not ok:raise ValueError(why)
def read_exact(f,n):
 data=f.read(n)
 require(len(data)==n,'Incomplete bank')
 return data
def parse(raw):
 f=io.BytesIO(raw)
 require(struct.unpack('<4sii',read_exact(f,12))==(b'TG51',24000,31),'Not a TG51 bank')
 rows=[]
 for slot in range(31):
  a,b,n,ms=struct.unpack('<HHii',read_exact(f,12))
  require(0<a<=256 and 0<b<=512 and 0<=n<=384000 and 200<=ms<=18000,'Invalid lengths')
  tag=read_exact(f,a).decode('utf8')
  zh=read_exact(f,b).decode('utf8')
  pcm=read_exact(f,2*n)
  require(bool(pcm)==(slot<27),'Expected 27 voice slots and four text fallbacks')
  rows.append((tag,zh,ms,pcm))
 require(not f.read(1),'Unexpected trailing bytes')
 return rows
def verify(raw,index):
 items=parse(raw)
 expected=[*range(22),23,22,24,26,25,27,28,29,30]
 require(len(index['entries'])==31,'Incorrect index size')
 for k,(title,zh,ms,pcm) in enumerate(items):
  row=index['entries'][k]
  require(row['index']==expected[k]and row['slot']==k,'Lane index')
  require(row['title']==title and row['zh']==zh,'Subtitle identity')
  require(2*row['samples']==len(pcm)and ms>=round(len(pcm)/48),'Duration')
  if pcm:require(sha256(pcm).hexdigest()==row['sha256'],'Audio identity')
 require(sha256(raw).hexdigest()==index['sha'],'Bank identity')
 return items
def main():
 ap=argparse.ArgumentParser()
 ap.add_argument('bank',type=Path)
 ap.add_argument('--index',type=Path,default=Path(__file__).with_name('index.json'))
 ap.add_argument('--extract',type=Path,help='Create a new folder of game WAVs in review order')
 ap.add_argument('--replace',type=Path,help='Folder of replacement files. Names use review order, e.g. 26.wav')
 ap.add_argument('--out',type=Path,help='New bank path. The original file cannot be overwritten.')
 a=ap.parse_args()
 if bool(a.replace)!=bool(a.out):ap.error('Use --replace and --out together')
 idx=json.loads(a.index.read_text('utf8'));raw=a.bank.read_bytes();items=verify(raw,idx)
 if a.extract:a.extract.mkdir(parents=True,exist_ok=False)
 if a.replace:require(a.replace.is_dir() and not a.out.exists(),'Use an existing source folder and new output file')
 tmp=io.BytesIO();tmp.write(raw[:12]);count=0
 for s,(name,body,ms,pcm) in enumerate(items):
  order=idx['entries'][s]['index']
  fn=f'{order:02d}.wav'
  if pcm and a.extract:
   with wave.open(str(a.extract/fn),'wb')as out:
    out.setparams((1,2,24000,0,'NONE','not compressed'));out.writeframes(pcm)
  if pcm and a.replace and (a.replace/fn).is_file():
   with wave.open(str(a.replace/fn),'rb')as wav:
    require((wav.getnchannels(),wav.getsampwidth(),wav.getframerate())==(1,2,24000),'24 kHz mono PCM16 required')
    length=wav.getnframes()
    maximum={21:8.0,22:10.5,23:9,24:6.3,25:6.3,26:6.3}.get(order,11.1)
    require(12000<=length<=maximum*24000,'Outside playback window '+fn)
    data=wav.readframes(length);require(len(data)==2*length and any(data),'Missing audio')
    if data!=pcm:
     ms=max(round(length/24),min(ms,4250));pcm=data;count+=1
  a8=name.encode();b8=body.encode()
  tmp.write(struct.pack('<HHii',len(a8),len(b8),len(pcm)//2,ms)+a8+b8+pcm)
 built=tmp.getvalue()
 parse(built)
 if count==0:require(raw==built,'Round-trip mismatch')
 if a.out:
  with a.out.open('xb')as f:f.write(built)
 print('27 voice cues, four custom subtitle fallbacks,',count,'changed.',sha256(built).hexdigest())
if __name__=='__main__':main()
