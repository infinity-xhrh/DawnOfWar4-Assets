"""Morkanaut-Ironjaw. Standalone model for the Ork skirmish unit."""
import os,sys,struct,gzip,math,random
from pathlib import Path
import bpy,bmesh,numpy as np
from mathutils import Vector as V, Euler
from math import pi,sin,cos,radians
from collections import defaultdict
out=Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
random.seed(817)
R,A,D,K,S,T,B,Y,C,L,E,F,H,Q,O,W=range(16)
pal=[('Blood red','9b3028',.028),('Scarlet','b33b2c',.022),('Dried red','732621',.036),
     ('Black oxide','242324',.6),('Gunmetal','515154',.82),('Rubbed steel','97928b',.81),
     ('Old copper','925836',.68),('Ochre','dba331',.04),('Bone','dfc494',.015),
     ('Arc','00b1df',.08),('Core','ffd472',.06),('Hot','ff340e',.12),
     ('Blue steel','193946',.62),('Brown iron','47332d',.69),('Burnt orange','cc7125',.042),
     ('Bare edges','948979',.81)]
def atlas():
 rng=np.random.default_rng(93)
 N=512
 def field(k,l=None):
  l=l or k
  a=rng.normal(0,1,(k+1,l+1))
  def weights(m):
   u=np.arange(N)*m/N;i=np.int32(u);t=u-i
   return i,t*t*(3-2*t)
  j,y=weights(k);i,x=weights(l)
  b=a[:,i]*(1-x)+a[:,i+1]*x
  return b[j]*(1-y[:,None])+b[j+1]*y[:,None]
 base=np.zeros((N*4,N*4,4),np.uint8)
 mask=np.empty_like(base)
 emissive=np.zeros_like(base);normals=np.full_like(base,(128,128,255,255))
 yy,xx=np.mgrid[0:N,0:N]*.5
 for n,(label,h,met) in enumerate(pal):
  region=np.s_[(n//4)*N:(n//4+1)*N,(n%4)*N:(n%4+1)*N]
  c=np.array(list(bytes.fromhex(h)))
  a=field(6);b=field(26);f=field(164);g=field(488);streak=field(18,154)
  # Corrosion under paint, broken contact edges and directional tool scratches.
  lacquer=n in (R,A,D,Y,O,C)
  pit=field(112);grain=field(222);stain=field(15,68)
  rough=np.clip((.814 if lacquer else .694)+.051*a+.048*b+.037*f+.037*streak,.49,.961)
  v=np.clip(.96+.091*a+.073*b+.079*f+.041*g+.055*streak+.057*stain,.45,1.252)
  color=c*v[...,None]
  metal=np.full_like(a,met if lacquer else met*.78)
  chisels=np.zeros_like(a)
  for _ in range(218):
   u,z=rng.uniform(2,254,2);k=rng.uniform(-1.28,1.28);length=rng.uniform(1.4,21.2)
   xi=int(u*2);yi=int(z*2);side=int(length*3.2)+3
   chunk=np.s_[max(yi-side,0):min(yi+side,N),max(xi-side,0):min(xi+side,N)]
   dist=np.absolute((yy[chunk]-z)-k*(xx[chunk]-u)+.48*f[chunk]+.125*g[chunk])
   chisel=np.clip((rng.uniform(.24,.9)-dist)*2.1,0,1)*np.clip((length-np.abs(xx[chunk]-u))*.33,0,1)
   chisels[chunk]=np.maximum(chisels[chunk],chisel*rng.uniform(.8,1.42))
  wear=.32*a+.49*b+.43*f+.21*g+.21*pit+chisels*1.827
  ash=np.clip((-stain*.44-a*.35-.45)*.73,0,.48)
  color*=1-ash[...,None]
  depth=.045*f+.015*g+.028*b+.022*a
  if n in (R,A,D,Y,O,H):
   rust=np.array([84.,47.,26.])*(.94+.18*b[...,None]+.114*grain[...,None])
   color=np.where((wear>.638)[...,None],rust,color)
   color=np.where((wear>.913)[...,None],np.array([40.,34.,30.])*(1+.163*f[...,None]),color)
   color=np.where((wear>1.096)[...,None],np.array([86.,84.,79.])*(.773+.25*grain[...,None]),color)
   color=np.where((wear>1.53)[...,None],np.array([163.,155.,139.])*(.967+.116*f[...,None]),color)
   depth-=np.clip((wear-.59)*2.33,0,1)*.4
   metal[wear>1.12]=.621;rough[wear>1.12]=.611
   metal[wear>1.59]=.718;rough[wear>1.59]=.511
  elif n not in (L,E,F):
   color=np.where((wear>.867)[...,None],color*np.array([.69,.48,.341]),color)
   color=np.where((wear>1.28)[...,None],color*.59+np.array([76.,74.,71.]),color)
   depth-=np.clip((wear-.668)*2,0,1)*.192
  if n==W:
   color*=np.clip(.78+.41*a+.46*b+.32*g,.154,1.728)[...,None]
   color[wear>.8]*=np.array([.717,.46,.282])
  if n not in (L,E,F):
   sy,sx=np.gradient(depth)
   scale=1.59
   nz=1/np.sqrt(1+(sx*sx+sy*sy)*scale**2)
   normals[region]=np.uint8(np.clip(np.stack((.5-.5*scale*sx*nz,.5-.5*scale*sy*nz,.5+.5*nz,nz*0+1),axis=-1)*255,0,255))
  if n in (L,E,F):
   color=c*np.ones((N,N,1));emissive[region][:,:,:3]=c;rough[:]=.46
  base[region][:,:,:3]=np.uint8(np.clip(color,0,255));base[region][:,:,3]=255
  mask[region]=np.uint8(np.clip(np.stack((metal,np.clip(.95+a*.044,.55,1),a*0,1-rough),axis=-1),0,1)*255)
 emissive[:,:,3]=255
 return base,mask,emissive,normals
# Only the LOD replay reuses the freshly baked atlas.
if 'limit' not in globals() or not (out/'foundry-12.npz').exists():
 np.savez(out/'foundry-12.npz',*atlas())
with np.load(out/'foundry-12.npz') as cached:textures=[cached[k] for k in cached.files]
def bitmap(name,ar,linear):
 im=bpy.data.images.new(name,width=2048,height=2048,alpha=True,is_data=linear)
 im.alpha_mode='CHANNEL_PACKED'
 im.pixels.foreach_set(np.ascontiguousarray(ar/255,dtype=np.float32).ravel());im.update();im.pack()
 return im
m=bpy.data.materials.new('Matte oxide paint • worn edges');m.use_nodes=True
bs=m.node_tree.nodes.get('Principled BSDF');nodes=m.node_tree.nodes;lk=m.node_tree.links.new
def tex(name,ar,linear=False):
 t=nodes.new('ShaderNodeTexImage');t.image=bitmap(name,ar,linear);return t
al=tex('Pigment',textures[0]);mk=tex('Iron and wear',textures[1],True);em=tex('Hot coils',textures[2])
al.location=(-950,500);mk.location=(-950,90);em.location=(-950,-310)
lk(al.outputs[0],bs.inputs['Base Color'])
sp=nodes.new('ShaderNodeSeparateColor');sp.location=(-540,130);lk(mk.outputs[0],sp.inputs[0]);lk(sp.outputs[0],bs.inputs['Metallic'])
inv=nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;inv.location=(-530,-90)
lk(mk.outputs['Alpha'],inv.inputs[1]);lk(inv.outputs[0],bs.inputs['Roughness'])
lk(em.outputs[0],bs.inputs['Emission Color']);bs.inputs['Emission Strength'].default_value=2.15
bump=nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.34;bump.inputs['Distance'].default_value=.025
bump.location=(-415,-330);lk(mk.outputs['Alpha'],bump.inputs['Height']);lk(bump.outputs[0],bs.inputs['Normal'])
nm=tex('Hammered steel • cuts and pits',textures[3],True);nm.location=(-950,-755)
nnode=nodes.new('ShaderNodeNormalMap');nnode.location=(-658,-755);nnode.inputs['Strength'].default_value=.84
lk(nm.outputs[0],nnode.inputs['Color']);lk(nnode.outputs['Normal'],bump.inputs['Normal'])
bump.inputs['Strength'].default_value=.128
data=defaultdict(lambda:[[],[],[]])

def mesh(verts,faces,mat,bev=False):
 vs,fs,ms=data[(part,bev)];j=len(vs)
 vs.extend(verts);fs.extend([[j+i for i in f] for f in faces]);ms.extend([mat]*len(faces))
def solid(a,b,m,bev=True):
 n=len(a);mesh(a+b,[list(range(n))[::-1],list(range(n,n*2))]+[[i,(i+1)%n,(i+1)%n+n,i+n] for i in range(n)],m,bev)
def plate(poly,y,t,m,bev=True):
 solid([(x,y-t/2,z) for x,z in poly],[(x,y+t/2,z) for x,z in poly],m,bev)
def box(p,d,m,rot=(0,0,0),bev=True):
 q=Euler(tuple(map(radians,rot))).to_matrix();x,y,z=[s/2 for s in d]
 def face(h):return [V(p)+q@V((a,b,h)) for a,b in ((-x,-y),(x,-y),(x,y),(-x,y))]
 solid(face(-z),face(z),m,bev)
def cyl(a,b,r,m,r2=None,n=16,bev=False):
 a,b=V(a),V(b);q=(b-a).to_track_quat('Z','Y').to_matrix()
 def ring(p,w):return [p+q@V((w*cos(2*pi*i/n+pi/n),w*sin(2*pi*i/n+pi/n),0)) for i in range(n)]
 solid(ring(a,r),ring(b,r if r2==None else r2),m,bev)
def disk(x,y,z,r,t,m,n=20):
 cyl((x,y+t/2,z),(x,y-t/2,z),r,m,n=n)

def ring(x,y,z,ro,ri,th,mat,n=36,start=0,end=360,bevel=False):
 count=n if end-start==360 else n+1
 vs=[];fs=[]
 for j in range(count):
  a=radians(start+(end-start)*j/n)
  for r,v in [(ro,th/2),(ro,-th/2),(ri,-th/2),(ri,th/2)]:
   vs.append((x+r*cos(a),y+v,z+r*sin(a)))
 for j in range(n):
  a,b=j*4,(j+1)%count*4
  for k in range(4):fs.append([a+k,b+k,b+(k+1)%4,a+(k+1)%4])
 if count!=n:fs+=[[0,1,2,3],[n*4+i for i in (3,2,1,0)]]
 mesh(vs,fs,mat,bevel)
def bolt(x,y,z,r=.05,m=T,washer=True):
 if washer:disk(x,y,z,r*1.29,.036,K,8)
 disk(x,y-.021,z,r,.058,m,6)
def wire(points,r,mat,collars=False,step=3):
 vs=[];fs=[];c=8
 for i,pt in enumerate(points):
  d=(V(points[min(i+1,len(points)-1)])-V(points[max(i-1,0)])).normalized()
  if not i:l=d.orthogonal().normalized()
  u=d.cross(l).normalized();l=u.cross(d).normalized()
  for j in range(c):
   a=j*2*pi/c;vs.append(V(pt)+r*(cos(a)*l+sin(a)*u))
   if i:
    b=i*c;fs.append([b-c+j,b+j,b+(j+1)%c,b-c+(j+1)%c])
  if collars and i%step==0:cyl(V(pt)-d*r*.38,V(pt)+d*r*.38,r*1.21,collars,n=8)
 fs.extend([list(range(c))[::-1],list(range(len(vs)-c,len(vs)))])
 mesh(vs,fs,mat)
def curve(p,a,b,q,r,mat,band=None,d=16,step=3):
 wire([V(p)*(1-t)**3+V(a)*3*t*(1-t)**2+V(b)*3*t*t*(1-t)+V(q)*t**3 for t in [i/d for i in range(d+1)]],r,mat,band,step)
def tooth(base,tip,rad,mat,bend=0):
 p,q=V(base),V(tip);v=q-p
 a=p.lerp(q,.32)+V((bend*.58,-.075,0));b=p.lerp(q,.73)+V((bend,-.08,0))
 cyl(p,p.lerp(a,.49),rad*1.26,Q,rad*1.16,n=8)
 cyl(p.lerp(a,.35),a,rad*1.07,mat,rad*.8,n=8)
 cyl(a,b,rad*.81,mat,rad*.43,8)
 cyl(b,q,rad*.44,mat,rad*.034,8)
def studs(poly,y,mat=T,r=.04):
 for x,z in poly:bolt(x,y,z,r*random.uniform(.87,1.1),mat)
def edge(poly,y,d,m,mat,bev=True):
 plate(poly,y,d,m,bev)
 cen=sum((V(p) for p in poly),V((0,0)))/len(poly)
 studs([tuple(V(p).lerp(cen,.215)) for p in poly[::2]],y-d*.5-.01,mat,.043)
def pad(x,z,a,r,width,length,y,depth,m):
 t=radians(a)
 box((x+r*cos(t),y,z+r*sin(t)),(width,depth,length),m,(0,-a,0),width>.06)
# All local frames come from in-engine joint measurements. No stock mesh in file.
frames={}
for line in (out.parent/'MorkWorkshop'/'fitting.log').read_text().splitlines():
 if line.startswith('B '):
  k=line.split();p=list(map(float,k[2:5]));frames[k[1]]=V((-p[0],-p[2],p[1]))
part='head_JNT'
# New topology, fitted to the cockpit. The Wazzmaka common upper jaw is
# 1.708 wide for a .82 optic. Two inclined planes meet in a central ridge.
def folded(poly,d,th,ma,slope=.289,lean=.0,bev=True):
 a=[(u,-d+abs(u)*slope+(v-7)*lean,v) for u,v in poly]
 solid(a,[(u,y+th,v) for u,y,v in a],ma,bev)
def cutstud(u,v,d,r=.045,ma=T):
 bolt(u,-d+.289*abs(u),v,r,ma,True)
def diamond(u,v,d,r,ma):
 folded([(u-r,v),(u,v+r),(u+r,v),(u,v-r)],d,.046,ma,bev=False)
 shell=[(u-r*.74,v),(u,v+r*.74),(u+r*.74,v),(u,v-r*.74)]
 mesh([(a,-d-.004+abs(a)*.289,h) for a,h in shell]+[(u,-d-.078+abs(u)*.289,v)],[[0,1,4],[1,2,4],[2,3,4],[3,0,4],[0,3,2,1]],T)
plate([(-.965,7.19),(-1.027,7.814),(-.852,8.199),(-.045,8.382),(.851,8.172),(1.028,7.795),(.965,7.127),(.699,7.003),(-.716,7.012)],-1.094,1.239,K)
for sign in (-1,1):
 for j in range(3):
  cyl((sign*.901,-1.073,7.408),(sign*(1.065+.073*j),-1.073,7.408),.407-.072*j,[Q,S,T][j],n=14)
 for j in range(4):
  box((sign*1.007,-1.562,7.435+j*.119),(.164,.486,.078),Q if j%2 else S,(0,0,-12*sign),False)
 # The brow, eye well and ragged upper jaw sit at separate depths.
 def half(poly,d,t,ma,bev=True):
  folded([(sign*u,h) for u,h in poly],d,t,ma,bev=bev)
 half([(0,7.046),(0,8.362),(.823,8.197),(1.026,7.895),(.961,7.098),(.783,7.033)],2.084,.433,K)
 half([(0,7.737),(0,8.429),(.851,8.229),(.983,7.87),(.511,7.786)],2.192,.172,S)
 half([(.006,7.788),(.006,8.418),(.835,8.218),(.945,7.915),(.641,7.863)],2.233,.102,R)
 half([(0,7.686),(0,7.813),(.945,7.943),(.981,7.833),(.585,7.771)],2.276,.168,Q)
 half([(0,7.712),(0,7.777),(.946,7.911),(.971,7.857)],2.292,.046,T,False)
 half([(.092,7.094),(.096,7.567),(.177,7.652),(.343,7.48),(.75,7.542),(.968,7.758),(.971,7.192),(.848,7.032),(.758,7.185),(.593,7.008),(.491,7.198),(.325,6.964),(.241,7.16)],2.176,.188,S)
 half([(.119,7.214),(.128,7.524),(.177,7.588),(.342,7.445),(.754,7.509),(.93,7.68),(.943,7.281),(.841,7.172),(.764,7.248),(.608,7.122),(.508,7.25),(.336,7.094),(.236,7.25)],2.197,.053,D if sign<0 else R)
 for u,v in ((.788,8.149),(.869,8.001),(.89,7.361),(.487,7.332),(.206,7.4)):
  cutstud(u*sign,v,2.244 if v>8 else 2.208,.032,S)
 # The middle is left open, with a black vertical slit under the ridge.
 half([(.072,7.497),(.159,7.661),(.186,7.597),(.111,7.471),(.092,7.142),(.062,7.181)],2.21,.086,T,False)
for j in range(3):
 diamond(.002 if j<2 else .153,[8.282,8.037,8.223][j],2.257,.076 if j==0 else .057,Q)
# Weathered lightning, narrow ember and a dark angular eye socket.
folded([(.431,8.273),(.667,8.204),(.463,8.121),(.577,8.092),(.213,7.899),(.361,8.068),(.275,8.096)],2.25,.031,W,bev=False)
folded([(.433,8.257),(.608,8.207),(.415,8.112),(.54,8.089),(.268,7.944),(.394,8.076),(.319,8.105)],2.261,.02,C,bev=False)
folded([(.163,7.706),(.9,7.826),(.773,7.587),(.349,7.536)],2.123,.089,Q)
folded([(.225,7.692),(.832,7.784),(.72,7.601),(.389,7.565)],2.142,.073,D,bev=False)
folded([(.29,7.672),(.793,7.759),(.708,7.663),(.396,7.615)],2.166,.06,F,bev=False)
# Eye traktor. Broad riveted socket, short central emitter, four radial forks.
x,z=-.568,7.837
disk(x,-1.993,z,.488,.37,K,24)
disk(x,-2.165,z,.473,.113,Q,24)
ring(x,-2.244,z,.473,.393,.098,T,28)
disk(x,-2.277,z,.396,.128,S,24)
ring(x,-2.364,z,.397,.304,.064,B,28)
ring(x,-2.407,z,.314,.251,.062,Q,24)
disk(x,-2.425,z,.243,.211,K,16)
cyl((x,-2.466,z),(x,-2.749,z),.219,B,.165,12)
ring(x,-2.725,z,.184,.122,.109,S,16)
ring(x,-2.791,z,.151,.113,.048,W,16)
disk(x,-2.793,z,.117,.057,E,16)
for i in range(12):
 a=2*pi*i/12+.21
 bolt(x+.431*cos(a),-2.304,z+.431*sin(a),.032,S,False)
for i in range(4):
 a=i*90+1.8
 pad(x,z,a,.354,.184,.139,-2.365,.245,K)
 pad(x,z,a,.314,.118,.114,-2.508,.288,B)
 pad(x,z,a,.323,.144,.135,-2.62,.089,Q)
 pad(x,z,a,.319,.102,.091,-2.678,.04,E)
for i in range(2):
 curve((-1.038,-1.203,7.692-i*.18),(-1.231,-1.773,7.446-i*.131),(-.93,-1.935,7.373-i*.089),(-.795,-2.185,7.513-i*.082),.059,[B,K][i],T,12,4)
part='jaw_JNT'
# Set-back lower hinge, two welded saw plates and a folded chin. The
# high teeth taper back towards the face and clear the optic when open.
plate([(-.909,6.882),(-.812,6.657),(-.122,6.492),(.79,6.64),(.919,6.889),(.021,6.858)],-1.993,1.271,K)
def rake(poly,ma,d=2.866,th=.114,bev=True):
 folded(poly,d,th,ma,.468,.183,bev)
for sign in (-1,1):
 def blade(poly,ma,d=2.866,th=.114,bev=True):
  # Offset only the tall lateral blade, not the hinge or chin.
  if d>2.9:d+=.163
  rake([(sign*u,v) for u,v in poly],ma,d,th,bev)
 blade([(0,6.478),(.801,6.604),(1.102,6.793),(.997,7.118),(.687,6.985),(.16,6.938),(0,6.943)],Q,2.808,.381)
 blade([(0,6.511),(.826,6.646),(.982,6.781),(.967,7.089),(.696,6.979),(.003,6.912)],D,2.865,.153)
 # Shoulder of the jaw at the hinge; two plates protect the side cutouts.
 solid([(sign*.934,y,h) for y,h in [(-2.382,6.744),(-2.303,7.041),(-1.45,6.839),(-1.162,6.973),(-1.094,6.747),(-1.6,6.529)]],
       [(sign*1.108,y,h) for y,h in [(-2.382,6.744),(-2.303,7.041),(-1.45,6.839),(-1.162,6.973),(-1.094,6.747),(-1.6,6.529)]],S)
 for q in range(2):
  cyl((sign*1.054,-1.266,6.822),(sign*(1.172+q*.053),-1.266,6.822),.139-.061*q,Q if not q else T,n=10)
 # Long triangular black tusks with narrow worn cutting edges.
 end=7.858 if sign>0 else 7.537
 blade([(.79,6.854),(.912,7.266),(1.004,end), (1.074,7.372),(1.154,6.992),(1.039,6.681)],S,2.928,.163)
 blade([(.792,6.866),(.988,end-.101),(.969,7.064),(1.034,6.745)],Q,2.955,.05,False)
 blade([(.984,7.067),(.994,end-.058),(1.055,7.355),(1.136,7.022),(1.042,6.766)],T,2.947,.038,False)
 blade([(.838,6.787),(.98,6.716),(1.116,6.823),(1.143,7.042),(.971,6.986)],K,2.993,.091)
 # Short lower spikes at the corners of the jaw, framing the rivet strip.
 cyl((sign*.754,-2.609,6.766),(sign*1.163,-2.879,6.965),.113,Q,.016,5)
 for k in range(2):
  bolt(sign*(.531+k*.225),-2.789+k*.097,6.7+k*.066,.046,S,False)
# Unequal peaks, not identical cones. Split at the central keel to keep the
# facets planar and preserve the silhouette in the coarsest level.
for a,b,h,tip,offset in [(-.863,-.576,7.226,-.754,.035),(-.61,-.299,7.292,-.485,.009),(-.345,.019,7.619,-.128,.016),(-.014,.307,7.314,.128,0),(.261,.575,7.373,.412,.032),(.531,.834,7.267,.689,.028)]:
 mid=(a+b)*.5;v=6.917+.071*abs(mid)+offset
 rake([(a,6.756+abs(a)*.136),(b,6.759+abs(b)*.136),(b,v-.015),(tip,h),(a,v)],S,2.917,.137)
 rake([(a+.011,6.771+abs(a)*.136),(b-.011,6.776+abs(b)*.136),(b-.01,v-.023),(tip,h-.069),(a+.014,v-.011)],R if mid<.3 else A,2.939,.042,False)
 bolt(mid,-2.951+.468*abs(mid)+.183*(v-.132-7),v-.125,.059 if abs(mid)<.6 else .048,T)
for side in (-1,1):
 rake([(side*.006,6.496),(side*.115,6.512),(side*.083,6.733),(side*.004,6.775)],R,2.931,.111)
 bolt(side*.37,-2.767,6.676,.038,Q,False)
part='L_elbow_JNT'
# The entire lower arm, recoil block, gun breech, shoulder linkage and cable bundles.
x,z=4.38418,6.36531
def shaft(a,b,r,m,n=28):cyl((x,a,z),(x,b,z),r,m,n=n)
def axle(a,b,y,h,r,m,n=24):cyl((a,y,h),(b,y,h),r,m,n=n)
def lug(s,y,h,r):
 for i,(d1,d2,sz,m) in enumerate([(.78,1.033,1.18,K),(1.033,1.143,1,R),(1.143,1.192,.82,S),(1.192,1.221,.48,Q),(1.221,1.283,.33,T)]):
  axle(x+s*d1,x+s*d2,y,h,r*sz,m,8 if i==4 else 24)
shaft(2.793,-1.613,.81,K,36)
for y,r,t,m in [(2.657,.973,.33,Q),(2.512,1.061,.178,S),(2.289,1.113,.286,D),(1.981,1.039,.388,S),(1.692,1.152,.182,B),(.803,1.127,1.546,R),(-.027,1.183,.166,D),(-.176,1.144,.174,S),(-.327,1.031,.171,K),(-.551,.949,.278,H),(-1.438,.904,.151,S),(-1.556,.847,.187,Q)]:
 disk(x,y,z,r,t,m,48)
for k in range(6):
 a=k*60+8
 ring(x,.919,z,1.227,1.089,1.185,R if k not in (2,4) else D,8,a,a+56,True)
 ring(x,.176,z,1.196,1.112,.242,D if k%3 else S,8,a+6,a+54,True)
 for t in [a+7,a+48]:
  pad(x,z,t,1.221,.107,.132,1.328,.13,T)
  pad(x,z,t,1.221,.101,.123,.454,.111,S)
for i in range(9):
 pad(x,z,59+i*7,1.238,.039,.136,.258,.437,Y if i%2 else K)
for s in [-1,1]:
 lug(s,.926,6.478,.32)
 curve((x+s*.69,2.677,z-.513),(x+s*1.756,2.652,z-1.292),(x+s*1.513,1.278,z-1.094),(x+s*.974,.516,z-.706),.087,K,B,19,3)
# Buried blue coils inside a wide segmented red jacket and twin corrugated hoses.
for j in range(6):
 ring(x,-.432-.157*j,z,.955,.801,.084,S if j in (0,2,5) else B,44)
 ring(x,-.514-.157*j,z,.928,.793,.072,L,40)
for j in range(5):
 a=j*72+19
 ring(x,-.814,z,1.067, .94,.924,R if j!=2 else D,7,a,a+43,True)
 ring(x,-.389,z,1.097,1.042,.173,A,7,a,a+43,True)
 for q in (a+5,a+38):
  h=radians(q);bolt(x+1.003*cos(h),-1.282,z+1.003*sin(h),.048,T,False)
 for i in range(3):pad(x,z,a+13+8*i,1.069,.036,.074,-.841,.405,K)
for q in (7,67,123,190,270,337):
 a=radians(q)
 for r,y1,y2,mat,l in [(.74,-1.46,-1.936,T,.115),(.745,-1.611,-1.764,K,.132),(.75,-1.731,-1.954,B,.086)]:
  cyl((x+r*cos(a),y1,z+r*sin(a)),(x+r*.697*cos(a),y2,z+r*.72*sin(a)),l,mat,n=12)
disk(x,-1.785,z,.556,.536,S,24)
# Deep square gun carriage, an inset heavy bore and exposed return pipes.
def rect(w,h,ch=.105):
 return [(x+a,z+b) for a,b in [(-w+ch,h),(w-ch,h),(w,h-ch),(w,-h+ch),(w-ch,-h),(-w+ch,-h),(-w,-h+ch),(-w,h-ch)]]
disk(x,-1.955,z,.758,.34,K,20)
plate(rect(.732,.634,.162),-2.224,.708,D)
plate(rect(.776,.684,.131),-2.472,.281,R)
plate(rect(.721,.648,.131),-2.637,.113,W)
plate(rect(.665,.581,.097),-2.728,.111,Q)
# offset bore recessed into a thick fillet of heat-stained steel
cx=x-.108;cz=z+.06
disk(cx,-2.811,cz,.545,.13,K,28)
ring(cx,-2.903,cz,.536,.371,.212,S,24)
ring(cx,-2.979,cz,.568,.454,.112,B,12)
ring(cx,-3.071,cz,.512,.401,.169,T,32)
ring(cx,-3.169,cz,.463,.32,.069,Q,32)
ring(cx,-3.138,cz,.357,.28,.119,K,28)
ring(cx,-3.033,cz,.337,.25,.036,L,32)
disk(cx,-3.024,cz,.259,.044,H,28)
disk(cx,-3.052,cz,.19,.02,K,20)
disk(cx,-3.069,cz,.128,.012,L,18)
for j in range(10):
 a=j*36+9
 pad(cx,cz,a,.518,.094,.127,-2.968,.187,S if j%3 else T)
for s in (-1,1):
 box((x+s*.726,-2.267,z),(.199,.794,1.117),A if s>0 else R)
 for i in range(5):
  box((x+s*.834,-2.329,z-.34+.174*i),(.049,.469,.095),K,bev=False)
 for k in (-1,1):bolt(x+s*.593,-2.81,z+k*.477,.057,T,True)
 curve((x+s*.768,.484,z-.618),(x+s*1.503,-.526,z-1.902),(x+s*.881,-2.678,z-1.481),(x+s*.438,-2.212,z-.479),.097,K,T,22,3)
 cyl((x+.46*s,-2.266,z-.817),(x+.46*s,-2.271,z-.521),.155,B,n=10)
 for i in range(3):
  box((x+.536*s,-2.47,z+.343+i*.119),(.218,.315,.057),T,bev=False)
# Secondary arc isolator and cable descending from the gun.
disk(x+.458,-2.865,z-.263,.216,.291,K,12)
ring(x+.458,-3.029,z-.263,.207,.112,.112,T,12)
disk(x+.458,-3.082,z-.263,.098,.068,S,12)
curve((x+.451,-3.092,z-.297),(x+.625,-3.356,z-1.424),(x-.522,-2.014,z-1.479),(x-.174,-1.958,z-.522),.062,B,T,16,3)
for j in range(6):
 u=x-.425+j*.175
 plate([(u-.088,z+.684),(u+.075,z+.687),(u+.13,z+.771),(u-.056,z+.767)],-2.515,.216,K if j%2 else Y,False)
for j in range(5):
 h=z-.084+j*.108
 box((x+.549,-2.809,h),(.164,.079,.048),S,bev=False)
# Braced beam and relief bands
for side in (-1,1):
 for i in range(6):
  a=(12+5*i)*side+90
  pad(x,z,a,1.231,.036,.068,.858,.53,Q)
 for j in range(3):
  a=radians(90+side*(33+j*48))
  bolt(x+1.086*cos(a),-.285,z+1.086*sin(a),.059,S)

# Twin field generators with coils, copper buses, insulating bushings and feeds
part='back_JNT'
x,y,z=1.167,1.294,9.114
box((x,y,z),(1.626,1.759,.34),Q,(0,0,4))
box((x,y,z+.185),(1.498,1.678,.16),D,(0,0,4))
box((x,y,z+.515),(1.164,1.313,.611),S,(0,0,3))
box((x,y-.651,z+.496),(.916,.183,.511),K)
for s in (-1,1):
 box((x+.545*s,y-.536,z+.526),(.198,.351,.697),R,(0,0,2))
 for h in (.34,.72):bolt(x+s*.542,y-.736,z+h,.043,T)
 disk(x+.204*s,y-.762,z+.55,.174,.137,B,12)
 disk(x+.204*s,y-.843,z+.55,.123,.086,S,12)
 disk(x+.204*s,y-.902,z+.55,.081,.045,L if s==1 else F,12)
 box((x+s*.594,y+.064,z+.515),(.103,.787,.434),B)
 for j in range(5):
  box((x+s*.662,y-.294+j*.178,z+.498),(.084,.086,.321),S,(0,0,11))
 box((x,y+.582,z+.532),(.819,.447,.653),D)
for j,(a,b) in enumerate([((.866,1.337,9.788),(.592,1.354,11.943)),((1.548,1.247,9.756),(2.292,1.123,11.467))]):
 a,b=V(a),V(b);d=(b-a).normalized()
 def step(f,t,r,mat,r2=None,n=14):cyl(a.lerp(b,f),a.lerp(b,t),r,mat,r2,n)
 step(-.1,.131,.28,K,.216,10);step(.063,.158,.272,B);step(.152,.955,.09,T)
 for h in range(5):
  f=.212+.127*h;r=.285-.021*h
  step(f-.033,f+.038,r*.51,L)
  step(f+.035,f+.055,r,Q,r*.94);step(f+.055,f+.089,r*.94,B,r*.51)
  step(f+.091,f+.11,r*.56,S)
 step(.812,.894,.124,Q);step(.91,.969,.129,B,.182,10);step(.967,1.023,.178,T,.098,10)
 p=a.lerp(b,.91)
 cyl(p-V((.394,0,0)),p+V((.394,0,0)),.077,S,n=10)
 for s in (-1,1):
  u=p+V((.233*s,0,0));v=p+V((.461*s,0,0))
  cyl(u,v,.144,B,.116,n=10);cyl(v,v+V((.031*s,0,0)),.091,L,n=10)
 curve((x+(-.564 if j==0 else .551),1.83,9.514),(x+(-1.1 if j==0 else .97),2.357,10.227),tuple(a+V((0,.555,.665))),tuple(a+d*.513),.058,K,B,13,3)
for i in range(2):
 curve((1.641,1.762,9.52-i*.106),(2.66,2.719,9.43),(2.064,3.383,8.155),(1.232+i*.258,3.526,8.436),.09 if i==0 else .059,K,S if i else B,22,3)
# the upper roof, with stacked plates, cable trays and hinge straps.
part='back_JNT'
for i in range(6):
 box((1.172,.957+i*.164,9.984),(.998,.074,.087),S,(0,0,0),False)
for s in (-1,1):
 for j in range(5):
  cyl((1.167+.65*s,.646+.308*j,9.191),(1.167+.65*s,.646+.308*j,9.384),.061,T,n=6)
 for i in range(2):
  curve((1.167+.39*s,1.18,9.83),(1.167+.83*s,.52,10.09),(1.167+1.06*s,.45,9.417),(1.167+s*.767,.827,9.267+i*.209),.045,Q,T,19,4)
# Sloped front doors have separate kick guards, recessed red field, lip and hinges.
part='hip_JNT'
def forward(x,z):return 4.714-.169*z-.351*abs(x)
def relief(poly,depth,t,mat,bev=True):
 solid([(x,-forward(x,z)-depth+t,z) for x,z in poly],[(x,-forward(x,z)-depth,z) for x,z in poly],mat,bev)
def fasten(x,z,r=.053,mat=T,depth=.214):
 y=-forward(x,z)-depth
 pole=V((.351*(1 if x>0 else -1),-1,.169)).normalized();p=V((x,y,z))
 cyl(p-pole*.034,p+pole*.043,r*1.34,Q,n=10)
 cyl(p+pole*.023,p+pole*.087,r,mat,n=6)
for s in (-1,1):
 def panel(p,d,t,m,bev=True):relief([(s*x,z) for x,z in p],d,t,m,bev)
 outline=[(.016,.579),(.271,.432),(1.988,.563),(2.133,.858),(2.037,3.961),(1.782,4.968),(.94,4.732),(.62,4.655),(.017,4.578)]
 panel(outline,.026,.754,Q)
 panel([(.036,.625),(.265,.479),(1.904,.637),(2.024,.831),(1.984,3.829),(1.768,4.891),(.956,4.693),(.035,4.527)],.084,.145,R)
 panel([(1.858,.694),(2.024,.886),(1.971,3.888),(1.875,4.236),(1.736,4.298),(1.801,3.623)],.135,.085,D)
 panel([(.044,4.488),(.963,4.664),(1.77,4.864),(1.729,4.584),(.833,4.398),(.424,4.427),(.343,4.349),(.036,4.367)],.163,.22,D)
 panel([(.176,.514),(1.93,.638),(1.855,.769),(.956,.727),(.783,.65),(.225,.697)],.154,.12,D)
 for j in range(5):fasten(s*(.179+.376*j),4.476+j*.069,.047,T,.157)
 for j in range(7):fasten(s*(.271+.234*j),.603+j*.019,.033,B,.143)
 for j in range(6):
  h=.998+j*.569
  fasten(s*1.88,h,.066,S,.138)
 for j in range(2):
  h=1.615+1.446*j
  panel([(1.644,h-.177),(2.136,h-.142),(2.193,h+.117),(1.758,h+.205),(1.62,h+.023)],.226,.297,R)
  fasten(1.809*s,h,.081,T,.231)
  for k in range(3):
   p=V((s*2.004,-forward(2.004,h)-.217,h));u=V((0,.253,1))
   cyl(p+u*(-.214+.146*k),p+u*(-.091+.146*k),.101 if k!=1 else .096,S if k==1 else Q,n=10)
# Large asymmetric glyph with open eye, its lower teeth riveted into the split doors
bones=[[(.062,4.131),(.416,4.104),(.568,4.197),(1.216,4.054),(1.35,3.804),(1.289,3.335),(1.091,3.177),(.439,3.451),(.057,3.283)],
 [(.057,3.299),(.447,3.461),(.352,3.091),(.678,2.872),(.373,2.539),(.069,2.669)],
 [(1.098,3.187),(1.32,3.403),(1.389,3.02),(1.296,2.557),(.672,2.866),(.929,2.852)],
 [(.068,2.71),(.353,2.545),(.68,2.878),(1.305,2.596),(1.349,2.153),(1.205,2.042),(1.176,.96),(.884,1.408),(.672,.662),(.445,1.218),(.064,.934)],
 [(-.433,1.323),(-.421,.853),(-1.097,.962),(-1.295,1.395),(-1.09,1.329),(-1.173,2.225),(-.94,2.396),(-.765,1.646)]]
for i,poly in enumerate(bones):
 relief(poly,.186,.112,Q)
 relief(poly,.239,.077,Y)
relief([(.381,3.515),(1.132,3.358),(1.038,2.706),(.683,2.539),(.291,3.062)],.14,.102,D)
for x,z in ((.158,3.905),(.794,4.001),(1.172,3.656),(.164,3.062),(1.209,2.932),(.172,2.481),(.874,2.312),(1.169,2.415),(.994,1.62),(.681,1.25),(-.621,1.102),(-1.052,1.879)):
 fasten(x,z,.047,T,.244)
for i in range(5):
 for j in range(3):
  x=-1.639+.278*i;z=2.998+j*.281+.034*i
  if (i+j)%2==0:
   relief([(x,z),(x+.281,z+.038),(x+.282,z+.324),(x,z+.278)],.1,.039,K,False)
# brush strokes, shell impacts and chipped yellow edges
for j in range(128):
 x=random.uniform(.113,1.105);z=random.uniform(1.366,3.954)
 if 2.531<z<3.493:continue
 w=random.uniform(.01,.049);l=random.uniform(.016,.096)
 relief([(x,z),(x+w*.5,z+l*.45),(x+w*1.23,z+l*.78),(x+w*.73,z+l*.18),(x+w*.63,z-l*.12)],.244,.016,random.choice([Q,D,S,O]),False)
for x,z in ((-.33,3.927),(-1.299,3.911),(-1.528,2.443),(1.116,4.29)):
 fasten(x,z,.054,S,.108)
for j in range(2):
 x,z=-1.552,1.226+j*.488
 relief([(x-.191,z-.184),(x+.168,z-.154),(x+.144,z+.166),(x-.166,z+.151)],.159,.081,Q)
 for k in range(3):
  a=x-.105+.083*k
  relief([(a,z+.039),(a+.061,z+.03),(a+.042,z-.101)],.166,.023,C,False)
 relief([(x-.113,z+.053),(x-.115,z+.103),(x+.111,z+.103),(x+.111,z+.011),(x-.111,z-.004)],.162,.017,T,False)
# This instance has the left gun and right claw, keeping the lightning rack over the claw.
def reverse_section(key):
 for (p,b),(vs,fs,ms) in data.items():
  if p==key:
   vs[:]=[(-x,y,z) for x,y,z in vs]
   for face in fs:face.reverse()

# Rigid assemblies in Blender space, +X is to the viewer's right.
reverse_section('L_elbow_JNT')
for k in list(frames):
 frames[k].x*=-1
frames.update({k:V(v) for k,v in {
 'L_ankle_JNT':(-3.12,.46,.83),'R_ankle_JNT':(3.12,.46,.83),
 'L_knee_JNT':(-3.12,-.22,2.8),'R_knee_JNT':(3.12,-.22,2.8),
 'L_thigh_JNT':(-2.09,1.46,4.17),'R_thigh_JNT':(2.09,1.46,4.17),
 'R_arm_JNT':(2.72,1.65,7.72),'R_wrist_JNT':(4.72,-3.44,4.66)
}.items()})
def shift_part(key,delta):
 for (p,b),(vs,fs,ms) in data.items():
  if p==key:
   vs[:]=[V(v)+V(delta) for v in vs]
shift_part('L_elbow_JNT',(0,-.56,.04))
def slab(poly,h,d,mat,bev=True):
 solid([(x,y,h-d*.5) for x,y in poly],[(x,y,h+d*.5) for x,y in poly],mat,bev)
def sideplate(poly,x,d,mat,bev=True):
 solid([(x-d*.5,y,z) for y,z in poly],[(x+d*.5,y,z) for y,z in poly],mat,bev)
def flange(a,b,t1,t2,r,mat,rt=None,n=16):
 a,b=V(a),V(b)
 cyl(a.lerp(b,t1),a.lerp(b,t2),r,mat,rt,n)
def ram(a,b,r):
 for h,j,w,mat in [(0,.91,.64,T),(.009,.49,1.05,S),(.05,.425,1.14,D),(.118,.16,1.18,B),(.42,.49,1.23,K),(.476,.54,1.12,B),(.54,.591,.92,S),(.794,.965,.946,Q),(.874,.927,1.14,T),(.93,1,1.27,K)]:
  flange(a,b,h,j,r*w,mat)
def sidecap(x,y,z,s,r,cover=R):
 for u,v,r1,m1,n in [(-.23,.03,1.09,K,24),(-.08,.08,.99,cover,28),(.08,.14,.82,S,24),(.14,.17,.725,Q,24),(.17,.22,.602,cover,20),(.22,.283,.396,K,16),(.24,.3,.297,T,8)]:
  cyl((x+s*u*r,y,z),(x+s*v*r,y,z),r*r1,m1,n=n)
 for j in range(8):
  a=2*pi*j/8
  cyl((x+.126*s*r,y+r*.768*cos(a),z+r*.768*sin(a)),(x+s*r*.208,y+r*.768*cos(a),z+r*.768*sin(a)),r*.059,T,n=6)
def lamp(x,y,z,r,glass=L):
 for h,rr,d,ma in [(0,1.23,.6,K),(.24,1.09,.34,T),(.44,.98,.15,B),(.5,.79,.23,glass)]:
  disk(x,y-h*r,z,r*rr,d*r,ma,24)
 cyl((x,y-.604*r,z),(x,y-.774*r,z),r*.791,glass,r*.471,n=24)
def streamline(poly,mat,th=.16):
 # A folded strip follows a hand-placed line across the nose.
 a=[(x,y,z) for x,y,z in poly]
 b=[(x,y+.155,z-th) for x,y,z in poly]
 for i in range(len(poly)-1):
  solid([a[i],a[i+1],b[i+1],b[i]],[(x,y+.197,z+.027) for x,y,z in [a[i],a[i+1],b[i+1],b[i]]],mat,False)
def fin(y0,y1,x,h,w,m):
 box((x,(y0+y1)*.5,h),(w,y1-y0,.107),m,(0,0,0),False)
def shell(rows,mat):
 n=len(rows[0]);f=[list(range(n))[::-1]]
 for a in range(1,len(rows)):
  for j in range(n):
   i=(a-1)*n+j;k=(a-1)*n+(j+1)%n
   f.append([i,k,k+n,i+n])
 f.append(list(range((len(rows)-1)*n,len(rows)*n)))
 mesh([p for row in rows for p in row],f,mat)
def plateband(side,inner,outer,m,depth=.169):
 for j in range(len(inner)-1):
  points=[inner[j],inner[j+1],outer[j+1],outer[j]]
  a=[(x*side,y,z) for x,y,z in points]
  solid(a,[(x,y+depth,z) for x,y,z in a],m,False)
def crown(x,y,z,r,d,m):
 cyl((x,y,z-d*.5),(x,y,z+d*.5),r,m,n=28)
def toothcurve(a,b,c,r,ma):
 q=[]
 for i in range(7):
  t=i/6
  q.append(V(a)*(1-t)**2+V(b)*(2*t*(1-t))+V(c)*t*t)
 for i in range(6):
  rr=(1-(i/6)**1.38)*r
  rr2=(1-((i+1)/6)**1.38)*r
  cyl(q[i],q[i+1],rr,ma,max(.006,rr2),n=12)
 for j,m1 in enumerate([K,B,S]):
  cyl(q[0].lerp(q[1],j*.38-.32),q[0].lerp(q[1],j*.38+.08),r*(1.32-j*.08),m1,n=12)
# Tapered transport hull and cut-back openings for each leg
part='hip_JNT'
def hullring(z,w,front,rear):
 return [(0,-front,z),(w*.86,-front+.606,z),(w,-front+1,z),(w,.36,z),(w*.784,rear-.53,z),(w*.61,rear,z),(-w*.61,rear,z),(-w*.784,rear-.53,z),(-w,.36,z),(-w,-front+1,z),(-w*.86,-front+.606,z)]
shell([hullring(.65,1.946,4.52,.015),hullring(1.44,2.069,4.39,.54),hullring(3.997,2.043,3.948,2.15),hullring(5.748,2.238,3.551,3.05)],D)
# Upper breastplate with a central hardpoint, paired trapezoid cut-outs and chamfered rolled rim
for s in (-1,1):
 lower=[(.0,-3.843,4.421),(.942,-3.587,4.698),(1.831,-3.324,5.022),(2.259,-2.774,5.147),(2.293,-1.489,5.295)]
 belt=[(.0,-3.91,5.684),(.94,-3.663,5.792),(1.797,-3.309,6.013),(2.351,-2.788,6.126),(2.419,-1.513,6.37)]
 lip=[(.0,-3.77,6.116),(.942,-3.506,6.163),(1.797,-3.19,6.386),(2.306,-2.648,6.517),(2.327,-1.464,6.642)]
 throat=[(.0,-2.336,6.235),(.743,-2.217,6.241),(1.281,-1.996,6.319),(1.531,-1.861,6.432),(1.612,-1.021,6.75)]
 lip=[(u,v,h-.202*min(1,max(0,1-(u-1.05)*1.2))) for u,v,h in lip]
 throat=[(u,v,h-.393*min(1,max(0,1-(u-1.24)*1.4))) for u,v,h in throat]
 plateband(s,lower,belt,R,.41);plateband(s,belt,lip,A,.43)
 plateband(s,lip,throat,D,.21)
 for row in (lower,belt,lip):
  streamline([(s*x,y-.025,z+.012) for x,y,z in row],W if row==lip else Q,.064)
 for row in [belt,lip]:
  for j in range(4):
   for a in (.162,.558,.927):
    x,y,z=V(row[j]).lerp(V(row[j+1]),a)
    bolt(x*s,y-.044,z-.119,.051 if row==lip else .041,S)
 for j in range(3):
  h=5.179+.116*j
  x=(.687+.511*j)*s;y=-3.942+abs(x)*.315
  toothcurve((x,y,h),(x+s*.216,y-.271,h+.092),(x+s*.326,y-.288,h+.42-j*.081),.121+.024*(2-j),T)
 x=s*.958
 lamp(x,-3.728,5.647,.23,L if s<0 else E)
 # Exterior wheelhouse and tall outer maintenance panels
 sideplate([(-3.794,.719),(-3.419,3.963),(-3.134,5.136),(-1.855,5.21),(-1.494,3.198),(-1.622,1.071),(-2.827,.663)],s*2.004,.233,R)
 sideplate([(-3.433,4.122),(-3.099,5.483),(-2.487,5.829),(-1.253,5.27),(-1.718,3.659),(-2.637,3.84)],2.163*s,.156,D)
 sideplate([(-3.379,4.199),(-3.097,5.381),(-2.477,5.692),(-1.457,5.257),(-1.82,3.75),(-2.537,3.919)],2.239*s,.09,R)
 for y,z in [(-3.136,4.311),(-2.961,5.253),(-1.775,5.206),(-1.938,3.99),(-2.556,4.044)]:
  cyl((s*2.257,y,z),(s*2.358,y,z),.067,T,n=6)
 sidecap(2.278*s,-2.753,4.903,s,.343,D)
 for h in range(3):
  a=.996+h*.917
  sideplate([(-3.679+h*.127,a),(-3.307+h*.125,a-.015),(-3.251+h*.117,a+.272),(-3.621+h*.129,a+.328)],s*2.13,.117,S)
  for k in range(2):
   cyl((s*2.168,-3.51+h*.121,a+.084+.135*k),(s*2.26,-3.51+h*.121,a+.084+.135*k),.036,T,n=6)
 for j in range(4):
  sideplate([(-2.837+j*.199,1.513),(-2.724+j*.199,1.475),(-2.537+j*.199,3.567),(-2.666+j*.199,3.512)],s*2.121,.089,D,False)
 # Reinforced top edge over the leg
 ram((s*2.13,.559,4.215),(s*2.26,-1.97,5.95),.167)
 curve((s*2.125,-1.81,5.38),(s*2.454,-2.166,4.33),(s*2.277,-1.947,2.937),(s*2.102,-2.653,1.375),.071,K,B,18,3)
# Skorcha with trunk, pilot light, and curled tusks framing the nozzle
for y,r,h,ma in [(-3.742,.533,.581,K),(-3.983,.468,.268,S),(-4.167,.377,.173,B),(-4.367,.312,.377,K),(-4.579,.284,.225,T)]:
 disk(0,y,5.493,r,h,ma,32)
for j in range(8):pad(0,5.493,j*45,.361,.124,.102,-4.352,.409,S)
for s in [-1,1]:
 toothcurve((.335*s,-4.207,5.404),(.745*s,-4.572,5.291),(1.108*s,-4.557,5.884),.153,T)
 curve((s*.338,-3.896,5.369),(s*.48,-4.336,4.87),(s*.398,-4.399,4.797),(s*.233,-4.743,5.182),.057,Q,T,14,3)
box((0,-4.897,5.515),(.64,.547,.508),S)
box((0,-4.987,5.515),(.61,.507,.421),R)
for j in (-1,0,1):
 box((0,-5.259,5.514+j*.104),(.389,.095,.048),K,bev=False)
lamp(0,-5.021,5.204,.084,F)
for s in (-1,1):
 for i in range(2):
  bolt(s*.253,-5.25,5.375+i*.277,.028,T,False)

# Deep face recess, wedge-shaped cheek braces and crown.
part='back_JNT'
def deck(h,w,nose,rear,depth,ma):
 slab([(-w+.306,nose),(w-.244,nose),(w,nose+.331),(w,rear-.414),(w-.434,rear),(-w+.541,rear),(-w,rear-.441),(-w,nose+.51)],h,depth,ma)
deck(5.854,2.222,-1.272,3.492,.948,D)
deck(6.429,2.182,-.774,3.453,.147,S)
deck(7.592,2.212,.253,3.623,1.975,K)
deck(8.705,2.305,-1.48,3.409,.246,Q)
deck(8.842,2.344,-1.541,3.503,.257,R)
deck(9.025,2.27,-1.433,3.445,.133,A)
deck(9.125,2.137,-1.283,3.278,.086,D)
for s in (-1,1):
 edge([(s*1.521,6.417),(s*2.305,6.052),(s*2.423,7.267),(s*2.146,8.925),(s*1.851,8.891)],-.131,2.712,D,S)
 edge([(s*1.594,6.424),(s*2.312,6.095),(s*2.466,7.263),(s*2.191,8.811),(s*1.924,8.724)],-1.552,.252,R,T)
 plate([(s*1.677,6.889),(s*1.931,8.216),(s*2.253,8.31),(s*2.364,7.207)],-1.694,.106,K)
 for i in range(6):
  box((s*(1.997+.024*i),-1.783,7.185+i*.161),(.318-i*.017,.106,.078),S if i<5 else Y,(0,9*s,0))
 lamp(s*2.042,-1.773,6.674,.147,C)
 box((s*2.071,-1.663,8.434),(.43,.138,.208),Y,(0,s*8,0))
 for j in range(3):box((s*(1.94+.128*j),-1.742,8.434),(.046,.034,.186),K,(0,-21,0),False)
 for i in range(2):
  curve((1.765*s,-1.684,6.624),(s*1.859,-1.866,7.676),(s*1.988,-.842,8.271),(s*1.304,.214,8.635+i*.113),.084 if i==0 else .052,Q if i==0 else S,T,16,4)
 ram((s*1.37,.025,6.385),(s*1.53,-.489,7.319),.085)
 # triple running lights and long worn chrome horns
 toothcurve((2.083*s,-1.502,8.685),(2.515*s,-1.714,8.571),(2.779*s,-1.754,9.021),.176,T)
 lamp(s*1.519,-1.595,8.711,.128,C)
 for i in range(7):
  cyl((s*2.108,-.89+i*.628,9.109),(s*2.108,-.89+i*.628,9.236),.072,T,n=6)
 for i in range(8):
  box((s*(.142+i*.154),-1.489,8.846),(.067,.16,.116),K,(0,19*s,0),False)
lamp(1.224,-1.584,8.701,.119,C)
# Hooded gun and claw shoulders, slotted drive wheels and their rim bolts
# Deep open shoulder socket. Breech is supported on the chamber centreline.
x,z=-4.182,6.731
for a,b,r,ma in [(2.111,2.585,.839,K),(2.286,2.587,.939,S),(2.421,2.623,.982,Q)]:
 cyl((-a,.774,z+.441),(-b,.774,z+.441),r,ma,n=24)
ring(x,.672,z,1.627,1.455,3.586,K,42,-9,189,True)
ring(x,.374,z,1.734,1.585,3.081,D,42,-7,184,True)
ring(x,.317,z,1.788,1.709,2.645,R,42,1,175,True)
ring(x,-1.189,z,1.801,1.533,.246,R,40,-6,187,True)
ring(x,-1.319,z,1.765,1.584,.056,Q,40,-6,187)
ring(x,1.774,z,1.81,1.683,.251,S,40,-4,179,True)
for j in range(12):
 a=6+j*15;v=radians(a)
 bolt(x+1.694*cos(v),-1.366,z+1.694*sin(v),.063,T,False)
 pad(x,z,a,1.808,.086,.129,1.746,.122,Q)
for i in range(6):
 ring(x,-.415,z,1.798,1.78,1.033,Y if i%2==0 else K,5,32+i*6,38+i*6)
# Recessed plate and painted ork icon above the sliding barrel.
edge([(x-1.124,z+.91),(x-.817,z+1.492),(x-.344,z+1.76),(x+.386,z+1.776),(x+.938,z+1.453),(x+1.145,z+1.018),(x+.709,z+.963),(x+.324,z+1.116),(x-.38,z+1.133)],-1.234,.296,R,S)
plate([(x-.594,z+1.346),(x-.392,z+1.617),(x+.053,z+1.679),(x+.534,z+1.542),(x+.648,z+1.284),(x+.184,z+1.131),(x-.289,z+1.174)],-1.401,.067,K)
for i in (-1,1):
 plate([(x+.06*i,z+1.353),(x+.459*i,z+1.512),(x+.328*i,z+1.311),(x+.166*i,z+1.243)],-1.454,.051,C,False)
for i in range(5):
 u=x-.276+i*.124
 plate([(u,z+1.209),(u+.081,z+1.222),(u+.033,z+1.112)],-1.458,.042,T,False)
# Sides of the shoulder bearing, deep red cap and a fixed rear cover.
sidecap(-5.79,.476,6.741,-1,.689,D)
disk(x,2.584,6.444,1.139,.182,Q,32)
ring(x,2.498,6.444,1.29,1.128,.23,S,32)
for s in [1]:
 x=3.789*s;z=7.348
 for a0,a1,rr,ma in [(2.045,4.302,.788,K),(2.315,2.572,.971,S),(2.616,2.893,1.096,Q),(2.956,3.228,1.01,B),(3.222,3.417,.924,T)]:
  cyl((a0*s,1.392,z),(a1*s,1.392,z),rr,ma,n=32)
 for i in range(13):
  th=2*pi*i/13
  box((s*2.863,1.392+.978*cos(th),z+.978*sin(th)),(.308,.211,.183),S,(math.degrees(th),0,0))
 disk(x,1.396,z,.923,2.612,K,36)
 ring(x,1.178,z,1.203,.941,2.763,D,30,-11,194,True)
 ring(x,1.092,z,1.246,1.15,2.307,R,30,0,184,True)
 ring(x,-.183,z,1.248,1.106,.153,A,30,-11,195,True)
 ring(x,2.438,z,1.265,1.109,.203,S,30,5,172,True)
 ring(x,1.611,z,1.307,1.223,.277,Q,30,-3,186,True)
 for i in range(9):
  a=13+19*i
  pad(x,z,a,1.324,.08,.147,1.601,.139,W)
  t=radians(a)
  bolt(x+1.172*cos(t),-.274,z+1.172*sin(t),.044,S,False)
 # Wazzmaka style riveted spike sockets on the claw-side pauldron.
 for angle,depth,extent in [(52,.268,.658),(81,.862,.723),(43,1.571,.559),(109,1.927,.533)]:
  normal=V((cos(radians(angle)),0,sin(radians(angle))))
  start=V((x,depth,z))+normal*1.209
  barrel=normal+V((.089,-.153,0))
  cyl(start,start+normal*.144,.211,K,.172,8)
  cyl(start+normal*.091,start+normal*.175,.183,W,.143,8)
  cyl(start+normal*.161,start+barrel*extent,.137,S,.012,6)
 # Jagged black icon painted into the forward cowl
 edge([(x-.87,z+.142),(x-.737,z+.61),(x-.39,z+.889),(x+.152,z+.943),(x+.67,z+.692),(x+.864,z+.274),(x+.81,z+.013),(x-.451,z-.076)],-.221,.193,R,S)
 plate([(x-.631,z+.421),(x-.328,z+.68),(x+.067,z+.715),(x+.547,z+.453),(x+.441,z+.066),(x+.206,z+.109),(x+.189,z-.037),(x-.187,z+.101),(x-.474,z+.063)],-.339,.056,K)
 for q in [-1,1]:
  plate([(x+q*.051,z+.296),(x+q*.428,z+.46),(x+q*.316,z+.263),(x+q*.144,z+.201)],-.377,.042,C if s<0 else Y,False)
 for j in range(5):
  xx=x-.262+j*.119
  plate([(xx,z+.118),(xx+.089,z+.147),(xx+.061,z+.035)],-.378,.036,T,False)
 for j in range(5):
  a=171-j*9 if s<0 else 9+j*9
  ring(x,.897,z,1.265,1.246,.849,K if j%2 else Y,3,a,a+8.5)
 for j in range(3):
  pad(x,z,99,1.308,.111,.639,.174+j*.331,.166,S)
 sidecap(4.943*s,1.355,7.277,s,.605,D)
 # braided lines and hood fasteners
 for j in range(2):
  curve((s*2.379,-.831,7.065+j*.211),(s*3.297,-1.649,6.667),(s*3.136,-.963,7.692),(s*3.814,.672,7.697+j*.091),.081,B if j else K,T,16,3)
# Two banks of ragged boiler exhausts and engine blocks
for s in [-1,1]:
 sideplate([(.326,4.359),(1.851,3.971),(3.811,4.914),(3.651,8.541),(.529,8.502)],s*1.998,.522,R)
 for j in range(3):
  sideplate([(1.267+j*.623,5.336),(1.834+j*.623,5.515),(1.874+j*.623,8.041),(1.392+j*.623,8.101)],s*2.292,.168,D if j==0 else R)
 for j in range(8):
  box((s*2.428,2.159,5.322+j*.337),(.161,1.303,.164),K,(9,0,0))
 for j in range(2):
  x=s*(1.47+.479*j);y=3.358+j*.121
  bottom=4.662+j*.291;top=9.364+j*.341
  cyl((x,y,bottom),(x,y,top),.239,Q,n=20)
  for h in (bottom+.183,5.964,7.982,8.518,top-.15):
   crown(x,y,h,.297,.157,S)
  crown(x,y,top+.007,.254,.12,B)
  crown(x,y,top+.072,.194,.095,K)
  curve((x,3.413,bottom+.141),(x,4.123,3.887),(x*.586,3.931,4.288),(.368*s,3.072,4.536),.158,Q,T,13,2)
 for i in range(3):
  curve((s*.409,3.732,5.3+i*.29),(s*.991,4.839,5+i*.418),(s*1.839,4.267,6.811+i*.425),(s*1.602,3.454,6.661+i*.563),.102,K if i%2 else B,S,17,4)
for h,ma in [(4.872,K),(6.763,S),(8.375,K)]:
 box((0,3.377,h),(3.171,1.013,.517),ma)
box((0,3.61,6.693),(2.613,.667,3.862),D)
for j in range(12):
 box((0,4.034,5.386+j*.247),(2.202,.437,.134),S if j%3 else Q,(18,0,0))
for s in [-1,1]:
 box((1.179*s,4.091,6.694),(.189,.334,3.451),R,(0,3*s,0))
 for j in range(6):
  cyl((1.179*s,4.218,5.248+j*.552),(1.179*s,4.347,5.248+j*.552),.072,T,n=6)
# Gunner shelter and roof hatch
xx,yy=-.669,.254
for i,(h,r1,ma) in enumerate([(9.145,.718,K),(9.213,.667,B),(9.315,.592,S),(9.393,.501,K)]):
 crown(xx,yy,h,r1,.102,ma)
disk(xx,yy+.413,9.614,.669,.157,Q,18)
disk(xx,yy+.337,9.614,.556,.148,R,18)
# Crewed lookout with a steel jaw guard, small goggles and a chipped helmet
crown(xx,yy-.121,9.529,.304,.477,H)
crown(xx,yy-.119,9.747,.339,.214,K)
cyl((xx,yy-.119,9.761),(xx,yy-.119,9.982),.343,S,.139,n=16)
box((xx,yy-.433,9.485),(.564,.241,.268),Q)
for s in (-1,1):
 tooth((xx+s*.172,yy-.574,9.483),(xx+s*.201,yy-.604,9.626),.042,C)
 lamp(xx+s*.136,yy-.428,9.688,.081,L)
for i in range(6):box((xx-.235+i*.094,yy-.57,9.441),(.05,.042,.158),T,bev=False)
# Rotating four-cell rokkit rack on a boxed swivel
part='rocket_hori_JNT'
x,y=-1.63,2.145
for h,r1,ma,depth in [(9.179,.55,K,.22),(9.324,.454,S,.158),(9.529,.277,Q,.434),(9.883,.207,S,.724),(10.112,.297,D,.188)]:
 crown(x,y,h,r1,depth,ma)
part='rocket_verti_JNT'
box((x,y,10.598),(1.81,.721,.189),S)
box((x,y,10.567),(.291,.681,1.433),R)
for a in (-1,1):
 for b in (-1,1):
  u=x+a*.487;h=10.591+b*.416
  disk(u,y+.171,h,.244,1.86,K,20)
  for dy,r1,ma,wd in [(.946,.319,Q,.221),(.792,.339,S,.126),(.179,.304,R,.662),(-.144,.329,S,.171),(-.419,.284,Q,.442),(-.63,.313,T,.138)]:
   disk(u,y+dy,h,r1,wd,ma,20)
  cyl((u,y-.662,h),(u,y-1.109,h),.239,S,.089,n=12)
  disk(u,y-1.123,h,.084,.086,F,12)
  for i in range(4):
   pad(u,h,45+i*90,.292,.184,.058,y+.821,.608,S)
   pad(u,h,45+i*90,.258,.1,.049,y-.483,.394,B)
lamp(x,y-.473,10.597,.186,F)

# Outboard walking gear. Pistons, eccentric plates and split toe blocks.
for s,prefix in [(-1,'L'),(1,'R')]:
 part=prefix+'_thigh_JNT'
 x=3.113*s
 a=(s*2.12,1.446,4.177);b=(x,-.216,2.795)
 for u,v,r1,ma in [(-.242,1.112,.462,K),(-.132,.185,.646,B),(.12,.626,.628,D),(.62,.817,.577,S),(.801,1.05,.54,Q)]:
  flange(a,b,u,v,r1,ma)
 for j in [-1,1]:
  ram((x+s*.217,1.312+j*.367,5.502),(x+.21*s,-.342+j*.343,2.881),.17)
  curve((s*2.128,-.769+j*.226,5.236),(s*3.278,-1.846,4.334),(s*3.329,-1.032,3.246),(x,-.467,2.838+j*.232),.091,K,S,22,3)
 sidecap(3.547*s,.957,4.282,s,.599,Q)
 sideplate([(.445,4.095),(.866,4.872),(1.569,4.723),(1.801,3.237),(.583,2.488),(-.278,2.991)],3.302*s,.422,D)
 for j in range(3):
  box((x+.598*s,.408+j*.346,3.585+j*.018),(.188,.181,1.215),S if j==2 else R,(13,0,0))
 part=prefix+'_knee_JNT'
 ram((x,-.29,2.81),(x,.538,.677),.424)
 for u in [-1,1]:
  ram((x+s*.542,-.426+u*.331,2.62),(x+s*.563,.423+u*.756,.834),.152)
  curve((x+s*.721,.315,2.692),(x+s*1.062,.659,2.343),(x+s*.873,1.726,1.306),(x+s*.456,1.446,.631),.077,Q,B,19,2)
 cyl((x-.667,-.216,2.762),(x+.667,-.216,2.762),.553,K,n=24)
 sidecap(x+s*.647,-.216,2.762,s,.6,R)
 sideplate([(-.877,2.85),(-.475,3.331),(.063,3.396),(.562,2.721),(.283,2.126),(-.298,2.076)],x+s*.534,.21,R)
 edge([(x-.677,2.437),(x-.533,3.185),(x+.158,3.47),(x+.596,3.088),(x+.616,2.457),(x+.223,2.159),(x-.423,2.219)],-.89,.451,R,T)
 plate([(x-.575,2.598),(x-.444,3.083),(x+.087,3.292),(x+.547,3.039),(x+.472,2.551),(x+.021,2.337),(x-.438,2.423)],-1.125,.151,A)
 for j in range(3):bolt(x-.333+j*.286,-1.218,2.61+.045*j,.057,S)
 box((x,-.669,1.793),(1.202,.475,.617),D,(12,4,0))
 for j in range(4):
  box((x-.393+j*.261,-.931,1.765),(.139,.158,.471),Y if j%2 else K,(12,-16,0))
 part=prefix+'_ankle_JNT'
 sideplate([(-1.516,.113),(-1.533,.556),(-1.035,1.223),(.265,1.305),(1.761,.934),(1.992,.145),(1.581,.051)],x,1.736,Q)
 box((x,.059,.162),(1.988,3.816,.269),K)
 for j in range(9):
  box((x,-1.649+.426*j,.129),(2.016,.259,.168),S,bev=False)
 for j in [-1,1]:
  sideplate([(-1.558,.343),(-1.512,.718),(-.753,1.237),(.318,1.188),(1.389,.583),(1.573,.229),(.794,.187),(.551,.379)],x+j*.901,.246,R)
  sidecap(x+j*1.021,.454,.744,j,.48,D)
  for k in range(4):
   cyl((x+j*.993,-1.248+k*.246,.715),(x+j*1.082,-1.248+k*.246,.715),.062,T,n=6)
 for j in range(3):
  u=x+(j-1)*.648
  sideplate([(-1.998,.078),(-2.084,.423),(-1.677,1.036),(-.945,1.117),(-.692,.197)],u,.598,S if j!=1 else D)
  edge([(u-.286,.261),(u-.248,.822),(u+.256,.842),(u+.289,.343),(u+.113,.183)],-1.932,.334,R if j!=1 else Q,T)
  for k in range(3):
   box((u-.131+k*.133,-2.106,.509),(.076,.063,.279),O if j==1 else K,(0,9,0),False)
 for j in [-1,1]:
  toothcurve((x+s*.954,-1.215,.586),(x+s*1.246,-1.444,.467),(x+s*1.214,-1.795,.12),.129,T)
# Claw, elbow rams and four stubby auxiliary guns
part='R_arm_JNT'
for j in [-1,1]:
 ram((3.622,1.226+j*.373,7.633),(4.68,1.09+j*.422,4.509),.234)
 ram((4.317,.43+j*.309,7.468),(5.047,.336+j*.266,4.543),.14)
 curve((3.349,.496+j*.283,7.228),(3.76,-.591,5.31),(5.061,-.563,4.868),(4.76,.896+j*.278,4.508),.103,K,T,17,3)
for s in (-1,1):
 sideplate([(-.038,7.311),(.619,7.698),(1.772,7.26),(1.799,5.977),(.859,5.084),(.373,5.474)],4.163+s*.353,.224,D)
 sideplate([(.127,7.117),(.696,7.551),(1.487,7.141),(1.571,6.182),(.783,5.334),(.513,5.566)],4.301+s*.403,.209,R)
part='R_elbow_JNT'
x=4.727
sidecap(5.314,1.212,4.707,1,.74,R)
cyl((4.006,1.222,4.711),(5.34,1.222,4.711),.686,Q,n=28)
a=(x,1.329,4.692);b=(4.638,-1.923,3.189)
for f0,f1,r1,ma in [(0,.99,.696,K),(.105,.263,.834,Q),(.248,.36,.874,D),(.331,.552,.882,S),(.539,.594,.974,B),(.591,.915,1.061,R),(.891,.982,1.131,D),(.968,1.01,1.045,S)]:flange(a,b,f0,f1,r1,ma,n=28)
for side in [-1,1]:
 for j in range(2):
  ram((x+side*.723,.735,5.083-j*.51),(x+side*.871,-1.588,3.352-j*.427),.128)
 sidecap(x+side*1.019,-1.294,3.449,side,.362,B)
for i in range(4):
 u=3.656+i*.686
 h=4.547+.39*(i in (1,2))
 a=(u,-.173,h+.147);b=(u,-3.176,h-.524)
 for t,v,r1,ma in [(0,.821,.164,K),(.107,.274,.218,S),(.296,.61,.231,O),(.564,.692,.247,Y),(.751,.911,.139,T),(.888,.991,.182,Q),(.986,1.011,.179,T),(1.011,1.017,.111,K)]:
  flange(a,b,t,v,r1,ma,n=12)
 ring(u,-3.259,h-.542,.19,.131,.103,S,16)
 ring(u,-3.31,h-.545,.137,.089,.05,L,14)
 disk(u,-3.275,h-.54,.097,.041,K,12)
 cyl((u,-1.412,h-.28),(4.701,-1.055,3.733),.131,S,n=8)
 for j in range(3):
  box((u,-1.234-.191*j,h+.115-.048*j),(.154,.087,.095),S,(14,0,0),False)
# Heavy folded cutters. The flat inside faces meet at different depths.
for j in [-1,0,1]:
 u=4.63+j*.667
 z=.115 if j!=0 else -.071
 profile=[(-1.794,3.788),(-2.537,3.593),(-3.307,2.583),(-3.156,1.337),(-2.519,.584),(-1.821,.416),(-2.228,1.215),(-2.493,1.789),(-2.498,2.453),(-1.871,2.976)]
 if j==0:
  profile=[(-.968,2.896),(-.461,2.382),(-.292,1.466),(-.796,.762),(-1.655,.481),(-1.212,1.208),(-1.105,1.936),(-1.517,2.167),(-1.813,2.684)]
 def clawface(poly,dx,t,ma):
  sideplate([(y,z+h) for y,h in poly],u+dx,t,ma)
 clawface(profile,0,.511,K)
 for s in [-1,1]:
  if j!=0:
   clawface([(-2.413,3.201),(-3.185,2.515),(-3.067,1.415),(-2.549,.689),(-1.931,.476),(-2.453,1.498),(-2.678,1.847),(-2.614,2.536)],s*.242,.106,S)
   clawface([(-2.502,1.761),(-2.465,1.568),(-1.879,.471),(-2.531,.641),(-2.884,1.111)],s*.296,.028,T)
   clawface([(-1.834,3.719),(-2.489,3.47),(-3.114,2.712),(-2.679,2.314),(-2.191,2.898),(-1.772,3.168)],s*.304,.101,R)
   sidecap(u+s*.365,-2.343,3.19,s,.229,S)
  else:
   clawface([(-1.152,2.533),(-.647,2.282),(-.442,1.511),(-.855,.918),(-1.614,.53),(-1.057,1.658)],s*.255,.084,W)
 if j!=0:
  for k in range(3):bolt(u,-3.211-k*.039,2.783-k*.169,.051,S)
# Scuffed touch points along the lip and the steel skirt
part='hip_JNT'
for i in range(105):
 s=random.choice((-1,1))
 x=s*random.uniform(.077,1.851)
 h=random.choice([.701,4.471+.234*abs(x)])+random.uniform(-.061,.049)
 w=random.uniform(.017,.089)
 relief([(x,h),(x+w,h+.027),(x+w*1.42,h+.057),(x+w*.66,h+.012)],.176,.011,random.choice([K,T,S,B]),False)

# Rear-facing heat exchangers, burner nozzles and crew access panels.
def radiator(x,y,h,r):
 disk(x,y,h,r*.9,.079,Q,32)
 ring(x,y+.059,h,r*.97,r*.726,.153,R,36,0,360,True)
 ring(x,y+.091,h,r*.749,r*.621,.174,S,36)
 disk(x,y+.076,h,r*.65,.086,K,32)
 for k in range(10):
  a=2*pi*k/10
  pad(x,h,36*k+6,r*.423,r*.38,r*.127,y+.158,.086,S)
  cyl((x+r*.843*cos(a),y+.112,h+r*.843*sin(a)),(x+r*.843*cos(a),y+.162,h+r*.843*sin(a)),.049,T,n=6)
 disk(x,y+.207,h,.24*r,.172,D,12)
 disk(x,y+.306,h,.152*r,.111,T,6)
part='back_JNT'
for s in [-1,1]:
 radiator(-4.182 if s<0 else 3.789,2.713,6.444 if s<0 else 7.348,1.088 if s<0 else .908)
 for j in range(2):
  u=s*(1.47+.479*j);v=3.358+j*.121
  z=9.364+.341*j
  crown(u,v,z+.123,.216,.088,S)
  crown(u,v,z+.179,.158,.043,K)
  for k in [-1,0,1]:box((u+k*.074,v,z+.216),(.02,.26,.038),Q,bev=False)
 for k in range(5):
  x=s*(1.415+k*.159)
  box((x,-.188,9.174),(.087,1.034,.063),Q,bev=False)
 for k in range(5):
  x=s*(.186+k*.182)
  box((x,2.659,9.167),(.121,.816,.062),S,bev=False)
 for j in range(5):
  z=5.241+.649*j
  box((s*1.392,3.911,z),(.45,.191,.123),Q,(8,0,0))
 for j in range(2):
  a=2*pi*j/4+.786+(pi if s<0 else 0)
  cyl((-.669+cos(a)*.493,.697,9.614+sin(a)*.488),(-.669+cos(a)*.493,.823,9.614+sin(a)*.488),.059,B,n=6)
box((-.669,.829,9.605),(.632,.114,.178),D)
for x in [-.85,-.49]:box((x,.812,9.552),(.103,.182,.267),S)
# Place the complete breech inside the arch. Cap the back rather than stacking radiators.
shift_part('L_elbow_JNT',(.202,-.155,0))
part='rocket_verti_JNT'
for s in [-1,1]:
 for j in [-1,1]:
  x,h=-1.63+s*.487,10.591+j*.416
  ring(x,3.212,h,.278,.184,.225,T,16)
  disk(x,3.162,h,.172,.068,Q)
  disk(x,3.206,h,.08,.088,O,12)
part='hip_JNT'
box((0,2.455,3.849),(3.21,.556,1.163),K)
for s in (-1,1):
 sideplate([(.41,1.533),(2.179,3.774),(2.867,4.212),(.94,4.485)],s*1.621,.292,Q)
 for j in range(4):
  u=s*(.313+.318*j)
  box((u,2.8,3.816),(.266,.171,.824),D if j%2 else R,(0,6*s,0))
  for h in [3.55,4.128]:cyl((u,2.872,h),(u,2.954,h),.05,S,n=6)
 curve((s*1.712,2.112,4.632),(s*1.829,2.376,2.318),(s*2.68,1.61,2.566),(s*3.03,.958,3.493),.122,K,B,17,3)
 part=('L' if s<0 else 'R')+'_ankle_JNT'
 x=s*3.12
 box((x,1.911,.505),(1.689,.156,.562),R,(14,0,0))
 for j in range(7):
  u=x-.634+j*.213
  box((u,2.004,.517),(.093,.099,.416),K if j%2 else S,(16,-13,0),False)
 part='hip_JNT'
# Layered replaceable claw edges and bisected retaining pins
part='R_elbow_JNT'
for s in (-1,1):
 x=4.63+s*.667
 for j in range(4):
  box((x,-3.234+.03*j,2.261-.24*j),(.513,.096,.132),S if j!=3 else Q,(-6,0,0))
  for t in (-1,1):
   bolt(x+.184*t,-3.307+.03*j,2.261-.24*j,.039,T,False)
 sidecap(x+.372*s,-2.912,2.434,s,.214,Q)
# Bring the two animated rocket pivots onto the weapon side.
for key in ('rocket_verti_JNT','rocket_hori_JNT'):frames[key].x*=-1

# Material UVs projected in separate contiguous tiles. Mirror X on export to Unity.
def engine(p):return (-p[0],p[2],-p[1])
m=bpy.data.materials['Matte oxide paint • worn edges']
def surface(me,pivot):
 me.calc_loop_triangles()
 layer=me.uv_layers.new(name='Patina')
 uv=layer.data
 for face in me.polygons:
  n=face.normal;ix=max(range(3),key=lambda i:abs(n[i]))
  a,b=[j for j in (0,1,2) if j!=ix]
  k=face.material_index;center=face.center
  for l in face.loop_indices:
   p=me.vertices[me.loops[l].vertex_index].co
   # Keep each face in a single tile with an 8-pixel guard band at its edges.
   u=.5+.438*math.tanh((p[a]-center[a])*.572+.416*math.sin(center[a]*2.83+center[ix]*2.31));v=.5+.438*math.tanh((p[b]-center[b])*.572+.456*math.sin(center[b]*4.16+center[ix]*3.11))
   uv[l].uv=((k%4+u)*.25,(k//4+v)*.25)
  face.material_index=0
 me.materials.clear();me.materials.append(m);me.update()
def make(role,amount):
 bm=bmesh.new();me=bpy.data.meshes.new(role)
 pivot=frames[role];verts=[];faces=[];mi=[];indices=[]
 for (section,bev),(vs,fs,ms) in data.items():
  if section!=role:continue
  n=len(verts);verts.extend([V(p)-pivot for p in vs]);faces.extend([[n+i for i in f] for f in fs]);mi.extend(ms);indices.extend([bev]*len(fs))
 me.from_pydata(verts,[],faces)
 for i in range(16):me.materials.append(m)
 for p,k in zip(me.polygons,mi):p.material_index=k
 bm.from_mesh(me);bm.faces.ensure_lookup_table()
 bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
 if amount:
  edges=[e for e in bm.edges if len(e.link_faces)==2 and indices[e.link_faces[0].index] and e.calc_face_angle()>.53]
  if edges:bmesh.ops.bevel(bm,geom=edges,offset=amount,segments=1,affect='EDGES',clamp_overlap=False,material=W)
 bm.normal_update();bm.to_mesh(me);bm.free();surface(me,pivot)
 return me
def write_mesh(me,fp):
 me.calc_loop_triangles();uv=me.uv_layers.active.data
 idx={};indices=[]
 for tri in me.loop_triangles:
  if tri.area<.00000001:continue
  for l in reversed(tri.loops):
   v=me.loops[l].vertex_index;p=me.vertices[v].co
   key=(*engine(p),*engine(tri.normal),*uv[l].uv)
   indices.append(idx.setdefault(key,len(idx)))
 print(me.name,len(idx),len(indices)//3,flush=True)
 fp.write(struct.pack('<2i',len(idx),len(indices)))
 fp.write(np.asarray(list(idx),dtype='<f4').tobytes());fp.write(np.asarray(indices,dtype='<u4').tobytes())
def layer(name):
 c=bpy.data.collections.new(name);sc.collection.children.link(c);return c

kit=layer('Morkanaut  •  armour and mechanical assemblies')
helpers=layer('Pivots  •  weapon and leg animation')
helpers.hide_render=True
roles=list(dict.fromkeys(section for section,bev in data))
labels={'head_JNT':'Ironjaw  /  Kustom Mega-blasta','jaw_JNT':'Mandible  /  folded steel saw','L_elbow_JNT':'Plasma decimator','hip_JNT':'Transport hull  /  Skorcha','back_JNT':'Cabin  /  field generator','rocket_hori_JNT':'Rocket turret','rocket_verti_JNT':'Rokkits','R_arm_JNT':'Claw  /  suspension','R_elbow_JNT':'Klaw of Mork'}
def output():
 with gzip.open(out/'Morkanaut-Ironjaw.mrk','wb',compresslevel=3) as fp:
  fp.write(struct.pack('<4sii',b'MRK6',2048,len(roles)))
  for texels in textures[:2]:fp.write(texels.tobytes())
  anchors={}
  for role in roles:
   node=bpy.data.objects.new(role,None);node.location=frames[role];node.empty_display_size=.136;helpers.objects.link(node)
   anchors[role]=node
   hi=make(role,.012 if role not in ('hip_JNT','back_JNT') else .015)
   ob=bpy.data.objects.new(labels.get(role,role.replace('_JNT','')),hi);kit.objects.link(ob);ob.parent=node
   fp.write(struct.pack('<24s3f',role.encode(),*engine(frames[role])))
   write_mesh(hi,fp)
  for role,n in anchors.items():
   if role=='hip_JNT':continue
   parent={'head_JNT':'back_JNT','jaw_JNT':'head_JNT','rocket_verti_JNT':'rocket_hori_JNT','rocket_hori_JNT':'back_JNT','R_elbow_JNT':'R_arm_JNT','R_arm_JNT':'back_JNT','L_elbow_JNT':'back_JNT'}.get(role,'hip_JNT')
   if '_knee' in role:parent=role[0]+'_thigh_JNT'
   if '_ankle' in role:parent=role[0]+'_knee_JNT'
   n.parent=anchors[parent];n.location=frames[role]-frames[parent]
output()
sc.render.engine='CYCLES'
sc.cycles.samples=16
sc.cycles.max_bounces=5
sc.cycles.use_denoising=True
sc.cycles.use_adaptive_sampling=True
sc.cycles.adaptive_threshold=.045
try:
 cp=bpy.context.preferences.addons['cycles'].preferences
 cp.compute_device_type='OPTIX'
 cp.refresh_devices()
 devices=[d for d in cp.devices if d.type=='OPTIX']
 if devices:
  for d in cp.devices:d.use=d.type=='OPTIX'
  sc.cycles.device='GPU'
 print('Engine',sc.cycles.device,flush=True)
except Exception as e:print('Render on CPU',e)
def aim(ob,at):ob.rotation_euler=(V(at)-ob.location).to_track_quat('-Z','Y').to_euler()
def light(p,w,col,r,target=(0,-1,5.75)):
 da=bpy.data.lights.new('Area','AREA');da.energy=w;da.color=col;da.shape='DISK';da.size=r
 ob=bpy.data.objects.new('Area',da);sc.collection.objects.link(ob);ob.location=p;aim(ob,target)
light((-8,-9,16),3450,(1,.857,.729),7)
light((8,-5,11),1420,(.665,.797,1),6)
light((.5,9,5),650,(.81,.874,1),6)
light((4,6,16),4410,(.98,.837,.637),4)
light((-8,4,9),2170,(.463,.729,1),3)
light((1,-12,5),925,(1,.806,.636),6)
w=bpy.data.worlds.new('Studio');w.color=(.131,.153,.178);sc.world=w
bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,-.03));floor=bpy.context.object;floor.name='Studio floor'
fm=bpy.data.materials.new('Blackened basalt');fm.use_nodes=True
p=fm.node_tree.nodes.get('Principled BSDF')
p.inputs['Base Color'].default_value=(.046,.054,.064,1);p.inputs['Roughness'].default_value=.76
ns=fm.node_tree.nodes;ln=fm.node_tree.links.new
noise=ns.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=4.7;noise.inputs['Detail'].default_value=6
coords=ns.new('ShaderNodeTexCoord');ln(coords.outputs['Object'],noise.inputs['Vector'])
b=ns.new('ShaderNodeBump');b.inputs['Strength'].default_value=.46;b.inputs['Distance'].default_value=.068
ln(noise.outputs[0],b.inputs['Height']);ln(b.outputs[0],p.inputs['Normal'])
floor.data.materials.append(fm)
cam=bpy.data.objects.new('Morkanaut',bpy.data.cameras.new('Morkanaut'));sc.collection.objects.link(cam);sc.camera=cam
cam.location=(-13.65,-30,11.1);aim(cam,(-.03,-.281,5.962));cam.data.type='ORTHO';cam.data.ortho_scale=14.13
sc.render.resolution_x=1560;sc.render.resolution_y=1600;sc.render.resolution_percentage=100
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
sc.render.filepath=str(out/'Morkanaut-Ironjaw.png')
bpy.ops.object.select_all(action='DESELECT')
for screen in bpy.data.screens:
 for area in screen.areas:
  if area.type=='VIEW_3D':
   space=area.spaces.active
   space.region_3d.view_location=(0,-.21,5.98)
   space.region_3d.view_distance=18
   space.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
   space.region_3d.view_perspective='ORTHO'
   space.overlay.show_overlays=False;space.shading.color_type='TEXTURE'
   space.shading.show_cavity=True;space.shading.cavity_type='BOTH'
floor.hide_set(True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Morkanaut-Ironjaw.blend'))
bpy.ops.render.render(write_still=True)
