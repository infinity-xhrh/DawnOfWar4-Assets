"""Build a single, offline bilingual listening page from the release stems archive.
Python 3.10+ and FFmpeg with libmp3lame. Audio never leaves this machine.
"""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import argparse,wave,math,hashlib,io,json,base64,subprocess,zipfile,struct,array,sys
def enc(raw):return base64.b64encode(raw).decode('ascii')
def sign(raw):return hashlib.sha256(raw).hexdigest()
def curve(raw):
 with wave.open(io.BytesIO(raw),'rb') as f:
  assert (f.getframerate(),f.getnchannels(),f.getsampwidth())==(24000,1,2)
  samples=f.readframes(f.getnframes());a=array.array('h',samples)
 if sys.byteorder!='little':a.byteswap()
 m=172
 level=[math.sqrt(max(map(abs,a[(i*len(a))//m:((i+1)*len(a))//m]),default=0))for i in range(m)]
 return [max(2,round(99*k/max(level)))for k in level],sign(samples)
def build(archive,source,ff,dest):
 # Seekable MP3 with a Xing header, so switching from PCM does not move the spoken line.
 import tempfile
 def mp3(raw,rate,tmp):
  with tempfile.TemporaryDirectory(dir=tmp)as d:
   p=Path(d)/'track.mp3'
   subprocess.run([ff,'-nostdin','-loglevel','error','-i','pipe:0','-threads','1','-ar','48000','-c:a','libmp3lame','-b:a',str(rate)+'k','-map_metadata','-1',p],input=raw,check=True)
   return p.read_bytes()
 src=source
 template=(src/'player.tpl').read_text('utf8')
 rows=json.loads((src/'lines.json').read_text('utf8'))
 assert len(rows)==27 and ''.join(x['pick'] for x in rows)=='DABAAOBBAOADAABOBODBBOCABOA'
 with zipfile.ZipFile(archive)as z,tempfile.TemporaryDirectory()as tmp:
  assert z.testzip() is None
  header=json.loads(z.read('索引.json'))
  def single(n):
   row=rows[n].copy()
   part=lambda k: z.read(next(x for x in z.namelist() if x.startswith(k+' ')and x.split('/')[-1].startswith('%02d '%n)))
   raw=part('01');bands,h=curve(raw)
   assert h==header[n]['pcmSHA256'] and row['n']==n and row['en']==header[n]['en'] and row['zh']==header[n]['zh']
   row.update(slot=header[n]['slot'],duration=header[n]['seconds'],game=enc(raw),wave=bands,wide=enc(mp3(part('02'),160,tmp)),dry=enc(mp3(part('03'),96,tmp)))
   return row
  with ThreadPoolExecutor(3) as pool:payload=list(pool.map(single,range(27)))
 html=template.replace('@@POSTER@@',enc((src/'poster.png').read_bytes())).replace('@@PORTRAIT@@',enc((src/'portrait.webm').read_bytes())).replace('@@DATA@@',json.dumps(payload,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c'))
 assert '@@' not in html and all(c in html for c in ['TG5-2FDC-6E58-4C15','盾会碎。承诺，也一样。'])
 dest.parent.mkdir(exist_ok=True,parents=True)
 dest.write_text(html,encoding='utf8',newline='')
 print(dest.name,dest.stat().st_size,sign(dest.read_bytes()))
if __name__=='__main__':
 p=argparse.ArgumentParser()
 p.add_argument('archive',type=Path)
 p.add_argument('--source',type=Path,default=Path(__file__).resolve().parent)
 p.add_argument('--ffmpeg',type=Path,default=Path('ffmpeg'))
 p.add_argument('--out',type=Path,default=Path('FallenVox-5.1.1-Listen.html'))
 a=p.parse_args()
 build(a.archive,a.source,a.ffmpeg,a.out)
