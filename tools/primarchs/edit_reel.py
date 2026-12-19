"""A short edit of the animated, rigged figures. The 24fps frames come directly from Cycles.
All captions are rendered by ffmpeg/libass. All sounds are procedurally synthesized here."""
from pathlib import Path
import os,sys,wave,numpy as np,subprocess,json,struct,re
root=Path(__file__).parents[2].resolve()
pc=root/'.build'/'primarchs'
out=root/'outputs'/'Primarchs'
ffmpeg=root/'.build'/'media'/'ffmpeg.exe'
work=pc/'reels'
tags={
 'ALL':('XIII    •    IX    •    V','三位忠嗣','原体试兵场'),
 'G':('XIII   /   ULTRAMARINES','罗伯特·基里曼','极限战士'),
 'S':('IX   /   BLOOD ANGELS','圣吉列斯','圣血天使'),
 'K':('V   /   WHITE SCARS','察合台可汗','白色伤疤'),
}
def tc(t):
 cent=int(round(t*100))
 return '0:%02d:%02d.%02d'%(cent//6000,cent//100%60,cent%100)
def titles(k,frames):
 lead,body,badge=tags[k];end=tc(frames/24)
 rows=r"""[Script Info]
Title: Primarch Atelier
ScriptType: v4.00+
PlayResX: 1280
PlayResY: 720
ScaledBorderAndShadow: yes
WrapStyle: 2
[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Roman,Georgia,19,&H0084BBE2,&H000000FF,&H00301B10,&H9F0B0A05,0,0,0,0,100,100,1.9,0,1,0,0.5,7,0,0,0,1
Style: Name,SimSun,38,&H00E0ECF5,&H000000FF,&H000E0E0D,&H99070100,-1,0,0,0,100,100,2.5,0,1,0.45,1,7,0,0,0,1
Style: Mode,Microsoft YaHei,18,&H00B6BFCB,&H000000FF,&H00161112,&H8F0B0704,0,0,0,0,100,100,2,0,1,0.5,0.6,7,0,0,0,1
Style: Mark,Microsoft YaHei,16,&H00BFC8D2,&H000000FF,&H00211D16,&H9F0B0A05,0,0,0,0,100,100,2,0,1,0.3,0.4,9,0,0,0,1
[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""
 def sub(style,x,y,s,more='',fade=True):
  nonlocal rows
  coords=(r'\pos(%d,%d)'%(x,y))+(r'\fad(190,225)'if fade else '')+more
  rows+='Dialogue: 0,0:00:00.00,'+end+','+style+',,0,0,0,,{'+coords+'}'+s+'\n'
 sub('Roman',46,38,lead)
 sub('Name',44,69,body)
 sub('Mode',47,129,badge,r'\fsp4')
 sub('Mode',46,116,'m 0 0 l 105 0 109 1 105 2 0 2 m 115 -3 l 119 1 115 5 111 1 m 123 0 l 136 0 136 2 123 2',r'\p1\c&H649DC7&\bord0\shad0')
 sub('Mark',1235,39,'离线动作检阅',r'\fsp2',False)
 sub('Mark',1237,68,'BLENDER   /   24 FPS',r'\fnGeorgia\fs13\fsp1.65\c&H87AACA&',False)
 path=work/(k+'.ass');path.write_text(rows,encoding='utf-8-sig')
 return path.name
sr=48000
def foxtrot(letters,save):
 rng=np.random.default_rng(21633)
 n=int(sr*len(letters)*6)
 signal=np.zeros((n,2),float)
 def add(piece,at,amp,pan=0):
  t=int(at*sr);w=min(len(piece),n-t)
  if t<0 or w<=0:return
  piece=piece[:w]*amp
  signal[t:t+w,0]+=piece*np.sqrt((1-pan)*.5)
  signal[t:t+w,1]+=piece*np.sqrt((1+pan)*.5)
 def domain(s):return np.arange(int(sr*s))/sr
 def attack(t,s):return (1-np.exp(-t/s))
 def noise(t,f,octave=.75):
  x=rng.normal(size=len(t));v=np.fft.rfftfreq(len(t),1/sr)
  bell=np.exp(-.5*(np.log2(np.maximum(v,.001)/f)/octave)**2)
  y=np.fft.irfft(np.fft.rfft(x)*bell,n=len(t))
  return y/np.sqrt(np.mean(y*y))
 def pair(at,level,pan,tone=1.):
  t=domain(.64)
  result=np.zeros(len(t))
  for a,r,decay in [(1.,175,.078),(.43,325,.048),(.33,607,.074),(.16,729,.092),(.082,1151,.144),(.044,2937,.051),(.048,4743,.042)]:
   result+=a*np.sin(2*np.pi*r*tone*t+rng.uniform(0,6.28))*np.exp(-t/decay)
  result+=noise(t,1650,1.12)*(.55*np.exp(-t/.0075)+.156*np.exp(-t/.049))
  add(result*attack(t,.00131),at,level,pan)
 def step(at,amp,pan,tone):
  t=domain(.68)
  f=2*np.pi*(tone*(48*t+.96*(1-np.exp(-t*57))))
  thud=np.sin(f)*np.exp(-t/.119)+.29*np.sin(f*1.97)*np.exp(-t/.066)
  thud+=noise(t,112,.62)*.56*np.exp(-t/.09)+.12*noise(t,478,.98)*np.exp(-t/.057)
  add(thud*attack(t,.00251),at,amp*.892,pan)
  pair(at+.012,amp*.32,pan,tone)
  pair(at+.053,amp*.145,pan,tone*1.25)
  t=domain(.293)
  precursor=(.41*noise(t,753,1.05)+noise(t,168,.61))*np.exp(-((t-.17)/.072)**2)
  add(precursor,at-.251,amp*.102,pan)
 def swish(at,amp,pan,tone,reverse=False):
  t=domain(.681);change=(-1 if reverse else 1)
  env=np.exp(-((t-.315)/(.149 if reverse else .109))**2)
  b=.475*noise(t,117,.69)*np.exp(-((t-.374)/.129)**2)
  b+=.335*noise(t,453,.74)*env+.093*noise(t,1583,1.06)*np.exp(-((t-.262)/.15)**2)
  a=tone*(265*t+change*68*(t-1.65*t*t))
  b+=.164*np.sin(2*np.pi*a)*env
  add(b,at-.335,amp,pan+change*.08)
  if not reverse:
   t=domain(1.08)
   for f in (519,968,1206,2034,3690):
    glint=np.sin(2*np.pi*f*t*tone)*np.exp(-t/(.195*(520/f)**.28))*attack(t,.007)
    add(glint,at+.058,amp*.024*(550/f)**.1,pan*.42)
 def feather(at,scale,pan,f):
  t=domain(.9);b=noise(t,f,.85)*np.sin(np.pi*t/.9)**3
  add(b,at,scale,pan)
 # Mechanical ambience. No game sample or musical recording is used.
 t=domain(n/sr)
 for loc in (-.8,.8):
  air=noise(t,127,.73)*.0105+noise(t,899,.88)*.0024
  air+=.011*np.sin(2*np.pi*54.98*t+.283*np.sin(t*1.1)+loc*1.4)
  air+=.006*np.sin(2*np.pi*82.49*t+.031*np.sin(t*6.42)+loc*1.65)
  add(air,0,.889,loc)
 for j,k in enumerate(letters):
  for nick in ('GSK'if k=='ALL'else k):
   tone={'G':.846,'S':1.182,'K':.961}[nick]
   pos={'G':-.5,'S':0,'K':.49}[nick]if k=='ALL'else .033
   off=6*j+({'G':-.022,'S':0.,'K':.043}[nick] if k=='ALL'else 0.)
   amp={'G':.358,'S':.241,'K':.311}[nick]*(.564 if k=='ALL'else 1)
   if nick=='G':
    for drag in (.02,1.33,2.39,3.57,4.77,5.916):feather(max(.01,off+drag-.315),.030*amp,pos-.26,1424)
    for spread in (1.57,2.396,3.215,3.835,4.79):
     pair(off+spread,amp*.076,pos+.165,2.59)
     pair(off+spread+.064,amp*.053,pos+.21,3.2)
   if nick=='S':
    for drag,side in zip([.05,.9,2.24,3.044,4.232,5.22],[1,-1,1,-1,1,-1]):
     feather(off+drag,amp*.081,pos+side*.177,493)
     feather(off+drag+.052,amp*.024,pos+side*.35,1912)
   if nick=='K':
    for drag in (.46,1.728,2.942,4.02,4.91):feather(off+drag,.073*amp,pos+.246,352)
   for count,(heel,power)in enumerate([(1.483,.86),(2.302,1.),(3.128,1.),(3.756,.737)]):
    step(off+heel,amp*power,pos+(.105 if count%2 else -.105),tone)
   swish(off+4.068,amp*.30,pos-.16,tone,True)
   pair(off+4.225,amp*.162,pos-.24,tone)
   swish(off+4.667,amp*1.27,pos,tone)
   step(off+4.789,amp*1.12,pos-.053,tone*.96)
   swish(off+5.44,amp*.383,pos-.105,tone,True)
   step(off+5.679,amp*.488,pos-.079,tone)
 # Early reflections and a pair of decorrelated, filtered decay tails.
 mono=signal.mean(axis=1)
 t=domain(1.22)
 size=1<<(len(mono)+len(t)-1).bit_length()
 spec=np.fft.rfft(mono,size)
 for ch in (0,1):
  tail=.44*noise(t,174,.999)+.54*noise(t,913,1.59)
  tail*=np.exp(-t*5.83)*attack(t,.024)
  tail*=.183/np.linalg.norm(tail);tail[:672]=0
  for dt,w in [(.027,.092),(.051,-.06),(.082,.053),(.169,.031)]:tail[int((dt+ch*.0048)*sr)]+=w
  signal[:,ch]+=np.fft.irfft(spec*np.fft.rfft(tail,size),size)[:n]
 fading=np.minimum(1,np.arange(n)/(sr*.224))*np.minimum(1,np.arange(n)[::-1]/(sr*.315))
 signal*=fading[:,None]
 signal=np.tanh(signal/max(.26,np.max(np.abs(signal)))*1.249)*.921
 with wave.open(str(save),'wb')as wav:
  wav.setnchannels(2);wav.setsampwidth(2);wav.setframerate(sr)
  wav.writeframes((signal*32766).astype('<i2').tobytes())
 print('SFX',len(letters)*6,'s RMS',round(20*np.log10(np.mean(signal**2)**.5),2),'dB peak',round(20*np.log10(np.max(np.abs(signal))),2),'dB')

def ff(args,log='error'):
 r=subprocess.run([str(ffmpeg),'-y','-nostdin','-threads','2','-hide_banner','-filter_threads','2','-loglevel',log,*map(str,args)],
  cwd=work,stdin=subprocess.DEVNULL,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,creationflags=subprocess.CREATE_NO_WINDOW|subprocess.BELOW_NORMAL_PRIORITY_CLASS)
 raw=r.stdout.decode('utf-8',errors='replace')
 if r.returncode:raise RuntimeError(raw[-1800:])
 return raw
def encode(k,probe=False):
 frames=144;folder=work/(k+'new'if k in ('ALL','S')else k)
 sub=titles(k,frames)
 if probe:
  source=[folder/('p0039.png'if k!='ALL'else 'take0045.png')]
  args=['-i',source[0],'-vf','setpts=PTS+1/TB,ass='+sub,'-frames:v','1',work/(k+'-letter.png')]
  print('\n'.join(x for x in ff(args,'info').splitlines()if 'fontselect' in x)[:440])
  return
 for t in range(frames):
  f=folder/('take%04d.png'%t)
  with f.open('rb')as src:
   assert src.read(8)==b'\x89PNG\r\n\x1a\n'
   src.seek(16);assert struct.unpack('>II',src.read(8))==(1280,720)
   src.seek(-8,2);assert src.read(4)==b'IEND'
 path=work/(k+'-clean.mp4')
 sequence=folder/'take%04d.png'
 ff(['-framerate','24','-start_number','0','-i',sequence,'-an','-vf',
   "scale=w=1280:h=720:in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv444p,hqdn3d=0.43:0.44:1.16:1.1,ass="+sub+",format=yuv420p",
   '-frames:v',frames,'-c:v','libx264','-preset','slow','-crf','15','-tune','film','-threads','3',
   '-color_primaries','bt709','-colorspace','bt709','-color_trc','bt709','-color_range','tv','-g','48','-movflags','+faststart',path])
 print('Encoded',k,path.stat().st_size,flush=True)
def join(acts,output):
 m=work/('join-%d.ffconcat'%len(acts))
 m.write_text('ffconcat version 1.0\n'+''.join('file '+k+'-clean.mp4\n'for k in acts),'ascii')
 sfx=work/('sound-%d.wav'%len(acts));foxtrot(acts,sfx)
 path=work/('combined-%d.mp4'%len(acts))
 ff(['-f','concat','-safe',1,'-i',m,'-i',sfx,'-map','0:v:0','-map','1:a:0','-c:v','copy','-c:a','aac','-b:a','192k','-ar','48000',
  '-metadata','title=三位忠嗣 · 离线动作检阅','-metadata','comment=Blender 4.5, Cycles, 24 frames per second. Offline animation study.','-movflags','+faststart',path])
 raw=ff(['-i',path,'-map','0:v','-map','0:a','-f','null','-'],'info')
 frames=int(re.findall(r'frame=\s*(\d+)',raw)[-1])
 assert frames==144*len(acts) and '1280x720' in raw and '48000 Hz' in raw
 assert 'error while decoding'not in raw.lower()
 assert not re.search(r'non[- ]monotonic',raw,re.I),raw[-512:]
 dst=out/output
 path.replace(dst)
 print('PASS',dst.name,frames,'frames',dst.stat().st_size,'bytes',raw.splitlines()[-1][-168:])
if __name__=='__main__':
 action=sys.argv[1]
 if action=='probe':
  for k in tags:encode(k,True)
 elif action=='group':
  encode('ALL')
  join(['ALL'],'三人同场-离线动作检阅.mp4')
 elif action=='full':
  for k in tags:
   if not (work/(k+'-clean.mp4')).is_file():encode(k)
  join(list(tags),'三原体-离线动作检阅.mp4')
 elif action in tags:encode(action)
 else:raise SystemExit('unknown edit')
