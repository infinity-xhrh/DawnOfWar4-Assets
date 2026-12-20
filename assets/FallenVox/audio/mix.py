"""Trinity VO. Dry edit, one shared space, an octave shadow and a reverse impulse.
No soundtrack, game audio or external effects are sampled. All accents are procedural.
"""
from pathlib import Path
import json,math,sys,os,hashlib,subprocess,argparse
import numpy as np
import soundfile as sf
from scipy import signal as sp, ndimage as nd
import soxr,pyloudnorm as pyln,parselmouth as pm
home=Path(__file__).resolve().parent
ff=os.environ.get('FFMPEG','ffmpeg')
rate=24000
meter=pyln.Meter(rate)
def J(p):return json.loads(p.read_text('utf-8-sig'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def db(v):return 10**(np.array(v)*.05)
def log(v):return 20*np.log10(np.maximum(v,1e-9))
def N(s):return int(round(s*rate))
def rms(x):return np.sqrt(np.mean(x*x)+1e-12)
def tick(n):return np.arange(n)/rate
def filt(x,freq,order=2,kind='lowpass'):
 return sp.sosfilt(sp.butter(order,freq,btype=kind,fs=rate,output='sos'),x)
def bp(x,l,h,order=2):
 return filt(x,[l,h],order,'bandpass')
def eq(x,freq,Q,gain):
 A=10**(gain/40);w0=math.tau*freq/rate;c=-2*math.cos(w0);a=math.sin(w0)/(2*Q)
 return sp.lfilter([1+a*A,c,1-a*A],[1+a/A,c,1-a/A],x)
def lvl(x,y,d):
 return x*(rms(y)*db(d)/rms(x))
def smooth(x,d):
 return nd.uniform_filter1d(x,size=N(d),mode='nearest')
def shift(x,d):
 n=N(d);y=np.zeros_like(x)
 if n>=len(x) or n<=-len(x):return y
 if n>=0:y[n:]=x[:len(x)-n]
 else:y[:len(x)+n]=x[-n:]
 return y
def edges(x,s=.01,e=.02):
 x=x.copy()
 for source,sec in [(x,s),(x[::-1],e)]:
  a=min(len(x)//2,N(sec))
  if a:source[:a]*=np.sin(np.linspace(0,np.pi/2,a))**2
 return x
def rubber(x,tempo,pitch):
 # Keep the leading plosive away from the Rubber Band analysis window.
 if abs(tempo-1)<.002 and abs(pitch-1)<.002:return x.copy()
 inp=np.pad(x,(N(.15),N(.22)))
 params=f'rubberband=tempo={tempo:.7f}:pitch={pitch:.7f}:pitchq=quality:formant=shifted:transients=mixed:window=standard'
 spec=['-f','f32le','-ac','1','-ar',str(rate)]
 z=subprocess.run([ff,'-hide_banner','-loglevel','error',*spec,'-i','pipe:0','-af',params,*spec,'pipe:1'],input=np.asarray(inp,'<f4').tobytes(),stdout=subprocess.PIPE,check=True).stdout
 start=N(.15/tempo)
 n=round(len(x)/tempo)
 return np.frombuffer(z,dtype='<f4').astype(float)[start:start+n]
def retime(x,tempo,pitch):
 # Prefer a physically pitched main voice, with a single gentle timing adjustment.
 z=soxr.resample(x,rate,round(rate/pitch),quality='VHQ')
 return rubber(z,tempo/pitch,1.0) if abs(tempo/pitch-1)>.007 else z
def stats(x):
 y=pm.Sound(x,sampling_frequency=rate).to_pitch(pitch_floor=54,pitch_ceiling=260,time_step=.01)
 f=y.selected_array['frequency']
 if np.sum(f>0)<1:return [0]*3
 return np.round(np.percentile(f[f>0],[10,50,90])).astype(int).tolist()
def spans(y):
 d=np.pad(y,(0,-len(y)%120)).reshape(-1,120)
 vol=np.sqrt(np.mean(d*d,axis=1))
 v0=np.percentile(vol,94)
 idx=np.where(vol>v0*db(-43))[0]
 lo=max(0,(idx[0]-9)*120);hi=min(len(y),(idx[-1]+14)*120)
 # Measure the local noise floor, then splice at the centre of quiet spans.
 q=np.where(nd.uniform_filter1d(vol,5)>v0*db(-26))[0]
 gaps=[(120*(i+1),120*j)for i,j in zip(q,q[1:]) if j-i>=37]
 return int(lo),int(hi),[(int(a),int(b))for a,b in gaps if lo<a<b<hi]
def edit(y,n,opt,budget):
 if 'trim' in opt:
  a,b=opt['trim'];y=y[N(a):N(b) if b else None]
 lo,hi,gaps=spans(y)
 dest=[]
 for j,(a,b) in enumerate(gaps):
  d=(b-a)/rate
  keep=min(d,opt.get('gapmax',.80))
  keep=opt.get('pauses',{}).get(str(j),keep)
  dest.append(float(keep))
 if (hi-lo)/rate+sum(dest)-sum((b-a)/rate for a,b in gaps)>budget:
  # Condense excess silence before considering even a small tempo adjustment.
  need=(hi-lo)/rate+sum(dest)-sum((b-a)/rate for a,b in gaps)-budget
  ds=[max(0,v-.36) if str(j) not in opt.get('pauses',{}) else 0 for j,v in enumerate(dest)]
  delta=min(1,need/(.00001+sum(ds)))
  dest=[v-r*delta for v,r in zip(dest,ds)]
 z=[];at=lo;after=[];count=0
 for (a,b),keep in zip(gaps,dest):
  ndur=N(keep)
  if abs(ndur-(b-a))<80:
   after.append((round((a-count-lo)/rate,3),round((b-count-lo)/rate,3)))
   continue
  pad=min(ndur//2,(b-a)//2)
  z.append(edges(y[at:a+pad],0 if at==lo else .015,.015))
  z.append(np.zeros(ndur-2*pad))
  at=b-pad
  after.append((round((a-count-lo)/rate,3),round((a-count-lo)/rate+keep,3)))
  count+=b-a-ndur
 z.append(edges(y[at:hi],.014,.035))
 return edges(np.concatenate(z),.008,.016),after
def dynamics(x):
 x=bp(x,58,10050,3)
 x=eq(eq(eq(eq(x,138,.95,1.5),310,1.0,-1.9),1610,1.25,1.25),3210,.87,2.1)
 x*=db(-16)/np.percentile(abs(x),97)
 # Mild band-limited sibilance reduction, followed by a soft knee.
 ac=filt(x,4780,2,'highpass')
 det=np.sqrt(np.maximum(0,smooth(ac**2,.018)))
 x-=ac*np.clip((log(det)+31)*.032,0,.58)
 env=np.sqrt(np.maximum(1e-9,smooth(x*x,.045)))
 above=log(env)+22
 gain=db(smooth(-.53*np.logaddexp(0,above*.65)/.65,.038))
 main=x*gain
 main=np.tanh(main*3.0)
 return main*db(-17-meter.integrated_loudness(main))
def reverb(x,seed,t60,predelay,low,high):
 rng=np.random.default_rng(seed);n=N(t60*.87)
 t=tick(n)
 noise=rng.normal(size=n)
 ir=bp(noise,low,high,2)*np.exp(-6.9*t/t60)*np.minimum(1,t/.024)
 ir+=bp(rng.normal(size=n),low,high*.46,2)*np.exp(-6.0*t/t60)*np.minimum(1,t/.057)
 ir/=np.linalg.norm(ir)
 return shift(sp.fftconvolve(x,ir,mode='full')[:len(x)],predelay)
def phase(x,t,d,depth,rate1,phase1):
 r=d+depth*(np.sin(math.tau*rate1*t+phase1)+.514*np.sin(math.tau*rate1*1.791*t-phase1))
 return np.interp(t-r,t,x,left=0,right=0)
def limit(x,target=-17.4):
 x=x.copy()
 # Transparent lookahead limiting with a true peak check (4x sinc conversion).
 for _ in range(3):
  x*=db(target-meter.integrated_loudness(x))
  a=abs(x)if x.ndim==1 else np.max(abs(x),axis=1)
  det=nd.maximum_filter1d(a,N(.022))
  gain=smooth(np.minimum(1,db(-2.32)/np.maximum(1e-8,det)),.016)
  x*=gain if x.ndim==1 else gain[:,None]
 peak=np.max(np.abs(soxr.resample(x,rate,rate*4,quality='VHQ')))
 x*=min(1,db(-1.92)/peak)
 return x
def metal(n,T,pauses,end,rng):
 # Tapered, low-level diegetic details. Frequencies are not sampled assets.
 def strike(at,root,partials,tail,attack=.009,hit=0.,bend=0.):
  x=T-at;t=np.maximum(x,0)
  body=np.zeros_like(T)
  for j,(mult,amp) in enumerate(partials):
   phase=math.tau*root*mult*(t+bend*.071*(1.-np.exp(-t/.071)))
   body+=amp*np.sin(phase+rng.random()*math.tau)*np.exp(-t*(4+.41*j)/tail)
  if hit:
   sound=bp(rng.normal(size=len(T)),100,2450)
   body+=hit*sound*np.exp(-t*32.)
  return body*(1.-np.exp(-t/attack))
 def pulse(at,fr,fr2,d):
  t=np.clip((T-at)/d,0,1)
  return np.sin(math.tau*d*(fr*t+(fr2-fr)*t*t*.5))*np.sin(np.pi*t)**2
 fx=np.zeros_like(T)
 s=(pauses[-1][1] if pauses else .7*end)
 if n in (10,19):
  # Three dissonant foundry bells struck in perspective.
  parts=[(1,.72),(2,1),(2.38,.66),(3.02,.48),(4.27,.29),(5.18,.28),(7.22,.16),(10.73,.08)]
  for j,at in enumerate([.06,end*.37,end*.71]):
   fx+=strike(at,67.2-j*.48,parts,2.35,.012,1.6,.085)
 elif n in (13,15,16,21,23):
  steps=[.09,.85,1.54] if n==21 else ([s-.42,s+.28,s+.97] if n==15 else [.05,1.05])
  for j,at in enumerate(steps):
   fx+=strike(at,57+j*1.03,[(1,1),(1.52,.48),(2.05,.31),(6.18,.12),(8.3,.05)],.83,.007,2.8,1.12)
   fx+=.32*strike(at+.089,225,[(1,.48),(2.87,.28),(5.12,.17)],.62,.006,1.6,.32)
 elif n in (5,18):
  for j,at in enumerate([.03,s-.2]):
   base=166 if j==0 else 126
   fx+=strike(at,base,[(1,1),(1.025,.45),(2.97,.2),(4.27,.1)],2.25,.064,0,.52)
   fx+=pulse(at+.04,940,335,1.24)*.046+pulse(at+.04,528,140,1.4)*.12
 elif n in (0,20,22,25,26):
  at=max(.025,s-.045) if n in (20,26) else .04
  fx+=strike(at,58,[(1,1),(1.99,.65),(3.02,.26),(6.16,.10)],1.77,.012,.48,.48)
  if n==26:
   fx+=strike(.045,287,[(1,.24),(1.61,.1),(2.73,.07),(6.01,.05)],.98,.005,1.7,.09)
  if n in (22,25):
   fx+=pulse(at,432,438,1.23)*.16+pulse(at+.075,439,441,1.57)*.16
 return bp(fx,45,5400)
def space(dry,n,pre,tail,pauses,opt):
 # Mix onto a time line with headroom for the reverse impulse and the trailing answer.
 L=len(dry)+N(pre)+N(tail);t=tick(L);end=pre+len(dry)/rate
 pad=lambda x:np.pad(x,(N(pre),max(0,L-len(x)-N(pre))))[:L]
 rng=np.random.default_rng(8021+19*n)
 x=pad(dry)
 env=np.sqrt(np.maximum(0,smooth(x*x,.053)))
 duck=smooth(np.interp(log(env),[-80,-47,-32,-14],[1,.99,.60,.32]),.086)
 strength=opt.get('fx',1)
 # Under-voice from the same performance. Depth remains centred and phase-safe.
 low=pad(rubber(dry,1,.751))
 low=bp(low,58,3480,2)
 low=.8*np.tanh(2.9*low)+.2*low
 low=lvl(phase(low,t,.031,.00098,.31,.2),x,-10.5)
 undertone=bp(shift(pad(rubber(dry,1,.502)),.059),55,1070)
 undertone=lvl(undertone,x,-17)
 grit=bp(np.tanh(x*8),440,3400)
 grit=lvl(grit,x,-19.0)
 # A narrow metallic colour at the edge of the voice, not over the consonants.
 ring=bp(x,143,2540)*np.sin(math.tau*42.6*t+.7*np.sin(math.tau*t*.75))
 ring=lvl(ring,x,-22.5)
 center=x+strength*(low+undertone+grit+ring)
 # Stereo reflections collapse to a strong mono centre for Unity.
 airy=bp(x,340,5850)
 breath=bp(airy*(.37+rng.normal(size=L)*.43),495,3900)
 path=bp(center+breath,127,4500)
 bright=bp(pad(rubber(dry,1,1.19)),380,5190)
 rev=reverb((bright+breath)[::-1],724,.94,.037,320,4240)[::-1]
 rev=lvl(rev,x,-13.4)
 mist=bp(rng.normal(size=L),120,1020)
 wind=mist*(np.exp(-((t-pre)/.184)**2)+.6*np.exp(-((t-end)/.28)**2))
 wind=lvl(wind,x,-34)
 hits=metal(n,t,pauses,end,rng)
 if np.max(abs(hits))>0:
  hits=hits+.37*reverb(hits,933,1.7,.068,124,3700)
  hits=hits*min(.141/np.max(abs(hits)),rms(x)*db(opt.get('hit',-19))/rms(hits))
 out=[]
 for i,side in enumerate((-1,1)):
  a=phase(path,t,.081+.022*side,.00135,.61,side*2.1)
  choir=phase(bright,t,.148+.049*side,.0022,.29,side*.65)
  delay=shift(path,.248+.014*side)+shift(.64*path,.483-.033*side)+shift(.31*path,.777+.016*side)
  hall=reverb(path,903+i,2.04,.072+i*.007,107,5000)
  diffuse=reverb(choir*.62+low+undertone,222+i,2.3,.112-i*.014,94,3800)
  r=phase(rev,t,.002+.012*side,.001,.62,side*.95)
  wet=(lvl(hall,x,-10.4)+lvl(diffuse,x,-13.0)+lvl(delay,x,-11.4)+lvl(choir,x,-17.4)+r)*duck
  wet+=lvl(a,x,-18.5)+wind+hits
  z=bp(center+wet*strength,46,10510,order=3)
  out.append(edges(z,.042,min(.32,.43*tail)))
 return np.column_stack(out)

def main():
 ap=argparse.ArgumentParser(description='Apply the commander sound to a clean 24 kHz mono recording.')
 ap.add_argument('source',type=Path)
 ap.add_argument('dest',type=Path)
 ap.add_argument('--cue',type=int,choices=range(27),required=True)
 ap.add_argument('--strength',type=float,default=.945)
 args=ap.parse_args()
 if args.dest.exists():ap.error('Choose a new output directory.')
 n=args.cue
 raw,sr=sf.read(args.source)
 if raw.ndim!=1 or sr!=rate or not np.isfinite(raw).all() or np.max(np.abs(raw))<.005 or not .5<len(raw)/rate<18:
  ap.error('Need a mono 24 kHz PCM take between 0.5 and 18 seconds.')
 limit_s={21:7.85,22:10.35,23:8.65,24:5.72,25:6.2,26:5.62}.get(n,11.)
 cfg={'fx':args.strength}
 pre=.20;tail=1.12
 limit_s-=pre+tail+.07
 y,gaps=edit(raw,n,cfg,limit_s)
 tempo=max(.97,len(y)/rate/limit_s)
 if tempo>1.20:ap.error('Shorten the read before time compression.')
 dry=dynamics(retime(y,tempo,.97))
 pauses=[(a/tempo+pre,b/tempo+pre)for a,b in gaps]
 stereo=space(dry,n,pre,tail,pauses,cfg)
 mono=limit(np.mean(stereo,axis=1),-17.65)
 args.dest.mkdir(parents=True)
 sf.write(args.dest/f'{n:02}.wav',mono,rate,subtype='PCM_16')
 sf.write(args.dest/f'{n:02}-stereo.wav',limit(stereo,-14.93),rate,subtype='PCM_24')
 print(f'{len(mono)/rate:.3f} seconds')
if __name__=='__main__':main()
