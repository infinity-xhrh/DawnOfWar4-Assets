"""Build a skinned-parts atlas and independent hardpoints from the local DOW3 resources."""
from relic import *
import skin
import math,struct,gzip
from math import sin,cos,pi
out=Path('payload');out.mkdir(exist_ok=True)
rng=np.random.default_rng(413)
atlas=np.zeros((1024,1024,3),np.uint8)
for i,id in enumerate([621,634,647]):
 d=np.asarray(texture(id))[:,:,:3].astype(float)
 p=np.asarray(texture(id+2))[:,:,:2].astype(float)/255
 steel=d*1.23+[22,24,26]
 rust=np.maximum((d-89)*.88,0)
 for ch,shade in enumerate([[1.91,.39,.235],[2.24,1.53,.28]]):
  mask=p[:,:,ch:ch+1]
  steel=steel*(1-mask)+mask*(d*shade+[25,14,8]+rust)
 atlas[512*(i//2):512*(1+i//2),512*(i%2):512*(1+i%2)]=np.clip(steel,0,255)
palette=[[44,42,42],[92,88,82],[161,159,150],[203,49,24],[250,167,32],[62,207,250],[206,144,71],[16,14,15],[164,40,22],[249,218,159],[81,41,26],[226,232,224]]
for i,c in enumerate(palette):
 y,x=512+i//4*128,512+i%4*128
 a=rng.normal(0,9,(128,128,1));a[rng.random(a.shape)<.022]+=65
 atlas[y:y+128,x:x+128]=np.clip(a+c,0,255)
im=Image.fromarray(atlas);im.save('steel.png')
with gzip.open(out/'steel.bin','wb') as f:f.write(np.ascontiguousarray(np.asarray(im.convert('RGBA'))[::-1]).tobytes())
parts={}
def piece(key,v,t,uv,bones=None):
 v=np.array(v,dtype=float);t=np.array(t,dtype=int)
 if not len(t):return
 ids,tri=np.unique(t.ravel(),return_inverse=True)
 if bones is None: bones=np.tile(np.array([18,18,0],dtype='u1'),(len(v),1))
 parts.setdefault(key,[]).append((v[ids],tri.reshape(-1,3),uv[ids],bones[ids]))
for i,p in enumerate([304202,50597,3856]):
 v,uv,subs,j,n=mesh(343+i,p)
 uv=(uv+[i%2,i//2])*.5
 if i==0:
  t=subs[0]
  limbs=np.array([(1 if s.endswith('_l') else 2) if s.split('_')[0] in ('hip','knee','ankle','toes') else 0 for s in n])[j[t]]
  for k,key in enumerate(['Hull','Left','Right']):
   ids=np.argmax(np.stack([(limbs==m).sum(1) for m in range(3)],1),1)
   piece(key,v,t[ids==k],uv,skin.weights(i))
 elif i==1:piece('Klaw',v,subs[0],uv,skin.weights(i))
 else:
  piece('Rokkit',v,subs[0],uv,skin.weights(i))
  piece('Salvo',v,np.vstack(subs[1:]),uv)
  for k in ['Dakka','Shokk','Saw','Skorcha']:piece(k,v,subs[0],uv,skin.weights(i))
# Machined attachments. Relic space has +Y up and +Z forward.
def poly(v,t,paint):
 a,b=paint%4,paint//4
 v=np.asarray(v)
 for face in t:
  tri=v[list(face)]
  uv=np.array([[0,0],[1,0],[1,1],[0,1]])[:len(face)]*.7+.15
  piece(key,tri,[(0,k,k+1) for k in range(1,len(face)-1)],(uv+[a+4,b+4])/8)
def tube(pt,rad,length,paint,n=12,end=None,axis=2):
 if end is None:end=rad
 v=[]
 for k,r in enumerate([rad,end]):
  for i in range(n):
   a=2*pi*i/n
   v.append(np.array(pt)+np.roll([cos(a)*r,sin(a)*r,length*(k-.5)],axis-2))
 for i in range(n):
  j=(i+1)%n
  poly(v,[(i,j,n+j,n+i)],paint)
  if i>0 and i<n-1:poly(v,[(0,j,i),(n,n+i,n+j)],paint)
def cube(pos,size,color):
 x,y,z=np.array(size)*.5
 v=np.array([[-x,-y,-z],[x,-y,-z],[x,y,-z],[-x,y,-z],[-x,-y,z],[x,-y,z],[x,y,z],[-x,y,z]])+pos
 poly(v,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],color)
def barrel(z,r,l,c,n=12,x=1.93,y=2.73,end=None):tube((x,y,z),r,l,c,n,end)
key='Dakka'
barrel(1.15,.405,.25,1);barrel(1.28,.38,.12,3)
barrel(1.74,.22,.91,0)
for z,r,l,c in [(1.4,.275,.09,2),(1.68,.263,.39,1),(1.94,.25,.078,6),(2.12,.276,.29,0),(2.29,.293,.066,2),(2.332,.205,.028,7)]:
 barrel(z,r,l,c)
for k in range(8):
 a=k*pi/4
 for z in (1.58,1.76):
  tube([1.93+.262*cos(a),2.73+.262*sin(a),z],.042,.022,7,7,axis=0 if k%4==0 else 1)
 barrel(1.365,.036,.072,6,6,1.93+.322*cos(a),2.73+.322*sin(a))
tube((2.40,2.68,1.12),.37,.41,8,12,axis=0)
tube((2.625,2.68,1.12),.29,.05,1,12,axis=0)
tube((2.668,2.68,1.12),.133,.07,4,8,axis=0)
cube((1.93,3.03,1.81),(.082,.205,.074),2)
key='Shokk'
barrel(1.27,.288,.55,0)
for z in [1.21,1.37,1.53,1.69]:
 barrel(z,.334,.098,6);barrel(z+.078,.305,.055,5)
barrel(1.98,.259,.44,1,12,end=.44)
barrel(2.20,.46,.105,2);barrel(2.26,.38,.02,7);barrel(2.28,.256,.02,5)
for i in range(3):
 a=2*pi*i/3+pi/2
 x=1.93+cos(a)*.43;y=2.73+sin(a)*.43
 barrel(1.88,.068,.87,6,8,x,y);barrel(2.32,.11,.14,5,8,x,y,.072)
key='Skorcha'
barrel(1.51,.122,.9,1)
barrel(1.96,.193,.44,6,10,end=.295)
for z,r,c in [(1.39,.177,2),(1.57,.177,2),(1.78,.198,3),(2.17,.30,0),(2.217,.228,7),(2.25,.1,4)]:barrel(z,r,.051,c)
for x in [1.62,2.23]:
 barrel(1.28,.19,.68,3,12,x,2.59)
 for z in [1.06,1.52]:barrel(z,.203,.068,0,12,x,2.59)
 barrel(1.68,.186,.145,6,12,x,2.59,.083)
 barrel(1.81,.052,.17,2,8,x,2.59)
barrel(2.13,.04,.35,6,8,1.93,2.43)
barrel(2.32,.06,.12,4,8,1.93,2.43,.015)
key='Saw'
cube([1.94,2.71,1.35],[.38,.42,.80],8)
for x in [1.69,2.19]:
 cube([x,2.7,1.64],[.09,.20,1.12],1)
key='Blade'
for x,r,l,c in [(1.94,.71,.125,2),(1.94,.637,.15,0),(1.94,.537,.175,8),(1.94,.378,.201,1),(1.94,.20,.62,2),(1.94,.12,.68,4)]:
 tube([x,2.68,2.07],r,l,c,24 if r>.2 else 8,axis=0)
for k in range(20):
 a=pi*k/10
 v=[[1.94+d,2.68+r*cos(a+t),2.07+r*sin(a+t)] for d in [-.054,.054] for r,t in [(.68,-.16),(.85,.115),(.68,.074)]]
 poly(v,[(2,1,0),(3,4,5),(0,1,4,3),(1,2,5,4),(2,0,3,5)],11 if k%3 else 2)
 if k%2==0:tube([1.94,2.68+.465*cos(a),2.07+.465*sin(a)],.048,.204,6,6,axis=0)
# Rotate the neutral arms down and in. Preserve the mechanical shoulder axes.
def pose(x,pt,k):
 a,b=(.44,.30) if k=='Klaw' else ((.53,-.21) if k in ('Saw','Blade') else (.12,-.24))
 q=x-pt
 y=q[:,1].copy();z=q[:,2].copy()
 q[:,1]=cos(a)*y-sin(a)*z;q[:,2]=sin(a)*y+cos(a)*z
 x=q[:,0].copy();y=q[:,1].copy()
 q[:,0]=cos(b)*x-sin(b)*y;q[:,1]=sin(b)*x+cos(b)*y
 return q+pt
obj={}
with gzip.open(out/'Kans.mesh','wb') as f:
 f.write(b'KAN3');f.write(struct.pack('<i',len(parts)))
 skin.write(f)
 for key,bits in parts.items():
  loc=[0,0,0]
  if key in ('Left','Right'):loc=[-1 if key=='Left' else 1,1.61,0]
  elif key!='Hull':loc=[-.86 if key=='Klaw' else .86,2.72,-.14]
  vv,tt,xx=[],[],[];count=0
  for v,t,uv,bones in bits:
   tt.append(t+count);count+=len(v);vv.append(v);xx.append(uv)
  v=np.vstack(vv);t=np.vstack(tt);uv=np.vstack(xx);uv[:,1]=1-uv[:,1]
  preview=pose(v,loc,key) if loc[1]>2 else v
  loc=[1.94,2.68,2.07] if key=='Blade' else (skin.bind[18,:3,3] if key=='Salvo' else np.zeros(3))
  norm=np.zeros_like(v)
  ns=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]])
  for k in range(3):np.add.at(norm,t[:,k],ns)
  norm/=np.maximum(np.linalg.norm(norm,axis=1,keepdims=True),1.e-12)
  bad=np.linalg.norm(norm,axis=1)<.1;norm[bad]=[0,1,0]
  print(key,len(v),len(t),v.min(0).round(2),v.max(0).round(2))
  obj[key+'v']=preview[:,[0,2,1]]*[-1,-1,1];obj[key+'t']=t[:,::-1];obj[key+'uv']=uv
  f.write(struct.pack('<12s3fii',key.encode(),-loc[0],loc[1],loc[2],len(v),t.size))
  f.write(np.hstack(((v-loc)*[-1,1,1],norm*[-1,1,1],uv)).astype('<f').tobytes())
  f.write(t[:,::-1].astype('<i').tobytes())
  f.write(np.vstack([s[3] for s in bits]).tobytes())
np.savez('kan.npz',**obj)

