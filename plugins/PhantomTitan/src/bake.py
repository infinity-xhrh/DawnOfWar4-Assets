"""Offline RHKA clips, weighted RGM streams and custom armour for the Phantom."""
from motion import *
from tex import texture, Image
import gzip,rgm
from math import sin,cos,pi
out=Path('payload')
parts=['wraithknight_standard_common','wraithcannon_standard_common_left','wraithcannon_standard_common_right']
keys=[28,12,11,30,29,9]
_,names,_,idle=parse(28)
N=len(names)
parents=numbers(ptr[ptr[0x60+24*28]+24],N,'<i2')
assert N==67 and all(p<j for j,p in enumerate(parents))
bind=parse(24)[3][0].copy()
mir=np.diag([-1.,1.,1.])
mesh=[]
def addmat(i,points,faces,normals,uv,j,w):
 mesh.append((i,np.array(points),np.array(faces),np.array(normals),np.array(uv),np.array(j),np.array(w)))
def source(i):
 streams=rgm.read_rgm('src3/'+parts[i]+'.rgm')[1]
 (s,faces),=[(s,f) for s in streams for name,f in s.parts if name.startswith('geo_')]
 pal=s.meta['palette']
 for bone in pal[1:]:
  k=names.index(bone['name']);bind[k,:3]=np.array(bone['matrix_a']).reshape(4,3).T
 ids,f=np.unique(faces,return_inverse=True)
 pos,normal,uv,skin=zip(*[s.vertex(x) for x in ids])
 j=np.zeros((len(ids),4),int);w=np.zeros_like(j)
 for a,inf in enumerate(skin):
  for t,(index,value) in enumerate(sorted(inf,key=lambda x:-x[1])):
   j[a,t]=names.index(pal[index]['name']);w[a,t]=value
 p=np.array(pos)
 f=f.reshape(-1,3)
 if i==0:
  # Remove sealed original helm, replace with masked head. Enlarge shoulder cowls.
  f=f[~np.isin(j[f,0],[15,16,18,65,66]).all(1)]
  for k in [20,43]:
   p[j[:,0]==k]=(p[j[:,0]==k]-bind[k,:3,3])*[1.27,1.30,1.32]+bind[k,:3,3]
  for k in [65,66]:
   x=p[j[:,0]==k]-bind[k,:3,3];x[:,1]-=x[:,2]*.53;x[:,2]*=.73
   p[j[:,0]==k]=x+bind[k,:3,3]
 else:
  # Shorten the original exaggerated barrel, leave a socket for the new muzzle.
  k=[0,25,48][i]
  p[j[:,0]==k]=(p[j[:,0]==k]-bind[k,:3,3])*[1,.78,.78]+bind[k,:3,3]
 used,f=np.unique(f,return_inverse=True)
 print(parts[i],len(used),f.size//3)
 addmat(i,p[used],f.reshape(-1,3),np.array(normal)[used],np.array(uv)[used,0],j[used],w[used])
for i in range(3):source(i)
assert np.max(abs(np.linalg.det(bind)-1))<1.e-4

def unit(v):return v/max(np.linalg.norm(v),1e-10)
def norm(p,f):
 n=np.zeros_like(p,dtype=float)
 for a,b,c in f:
  t=np.cross(p[b]-p[a],p[c]-p[a])
  n[[a,b,c]]+=t
 return np.array([unit(x) for x in n])
def loft(k,color,sections,steps=20,axis=(1,0,0)):
 # sections consist of a centre and two radii orthogonal to the spine
 pos=[];tri=[]
 for i,(ctr,r1,r2) in enumerate(sections):
  d=unit(np.subtract(sections[min(len(sections)-1,i+1)][0],sections[max(i-1,0)][0]))
  z=unit(np.cross(d,axis));x=np.cross(z,d)
  for j in range(steps):
   a=2*pi*j/steps;pos.append(ctr+cos(a)*r1*x+sin(a)*r2*z)
   if i:
    u=(i-1)*steps+j;v=(i-1)*steps+(j+1)%steps
    tri.extend([(u,v,v+steps),(u,v+steps,u+steps)])
 n=len(pos)
 for j in range(1,steps-1):tri.extend([(0,j+1,j),(n-steps,n-steps+j,n-steps+j+1)])
 pos=np.array(pos);tri=np.array(tri)
 if k==18:
  # A Wraithknight's face is on the crown of the sloped helmet. The new
  # mask sits in front. Align the shell to the animated head pivot once.
  a=-38.5*pi/180
  m=np.array([[1,0,0],[0,cos(a),-sin(a)],[0,sin(a),cos(a)]])
  pivot=bind[18,:3,3]
  pos=((pos-pivot)*[1.06,1.05,1.04])@m.T+pivot+[0,.14,.065]
 addmat(color,pos,tri,norm(pos,tri),np.tile([.5,.5],(n,1)),np.tile([k,0,0,0],(n,1)),np.tile([255,0,0,0],(n,1)))
def jewel(k,color,c,r):
 loft(k,color,[([c[0],c[1]+sin(t)*r[1],c[2]],r[0]*cos(t),r[2]*cos(t)) for t in np.linspace(-1.53,1.53,10)],16)
# teal, bone, gold, carbon, glow, dark teal, ruby
paint=[(12,144,156),(239,235,211),(200,146,70),(19,37,50),(82,249,255),(14,110,124),(184,22,38)]
loft(18,8,[([0,y,z],x,r) for y,z,x,r in [(12.47,-.14,.33,.39),(12.69,-.16,.57,.65),(13.27,-.26,.67,.78),(13.65,-.44,.64,.88),(14,-.63,.54,.87),(14.45,-1,.31,.53),(14.72,-1.23,.045,.14)]],32)
loft(18,4,[([0,y,z],x,r) for y,z,x,r in [(12.40,.50,.17,.075),(12.58,.51,.41,.17),(13.08,.495,.5,.215),(13.32,.45,.55,.19),(13.43,.43,.44,.1)]],28)
for side in [-1,1]:
 def wing(k,color,rows,steps=16,axis=(0,0,1)):
  loft(k,color,[([side*x,y,z],r,w) for x,y,z,r,w in rows],steps,axis)
 for col,scale in [(6,1),(7,.49)]:
  wing(18,col,[(.035,13.22,.65,.035*scale,.025*scale),(.25,13.30,.62+(.058 if col==7 else 0),.075*scale,.104*scale),(.5,13.43,.49,.03*scale,.04*scale)],12)
 jewel(18,5,[side*.557,12.92,.086],[.102,.206,.23])
 # Crested rear fins, a contrasting swept shoulder blade and slotted breast vents.
 wing(14,8,[(1.12,11.9,-1.42,.16,.29),(1.02,13.74,-1.93,.13,.29),(.92,16.3,-2.39,.085,.13),(.88,17.78,-2.69,.012,.012)],12,(1,0,0))
 wing(14,4,[(1.18,12.2,-1.12,.39,.38),(2.49,13.12,-1.74,.37,.42),(3.38,13.93,-2.15,.29,.31),(3.89,14.92,-2.43,.17,.2),(4.15,16.1,-2.5,.015,.01)])
 wing(14,8,[(1.19,12.08,-1.2,.41,.39),(2.5,12.88,-1.75,.38,.34),(3.42,13.78,-2.15,.25,.14),(3.93,14.93,-2.45,.08,.045)])
 k=20 if side<0 else 43
 wing(k,3,[(1.32,12.24,-.63,.84,.34),(2.19,12.42,-.56,1.02,.49),(3.12,12.59,-.63,.74,.33),(3.91,12.83,-.84,.12,.086),(4.06,12.93,-.92,.01,.014)])
 jewel(14,4,[side*1.02,12.38,.86],[.276,.93,.288])
 for j in range(6):
  for x in [-.085,.085]:jewel(14,6,[side*(1.02+x),11.87+.203*j,1.12-.045*abs(j-2.5)**1.3],[.058,.082,.045])
 jewel(14,5,[side*1.16,11.46,1.17],[.21,.28,.094])
 jewel(14,9,[side*1.16,11.46,1.235],[.16,.22,.088])
# Barrel axis in bind space derived from the terminal ring and barrel pivot.
tips=[]
for side,k in [(-1,25),(1,48)]:
 end=np.array([side*2.979,.340,.483])
 base=bind[k,:3,3];a=unit(end-base);end=base+(end-base)*[1,.78,.78]
 def ring(c,seq):
  loft(k,c,[(end+a*z,r,r) for z,r in seq],20)
 ring(4,[(-3.7,.36),(-3.28,.44),(-2.91,.31),(-.61,.29),(-.39,.37),(.32,.35),(.4,.31)])
 for k1 in [-3.26,-2.97,-1.86,-.56,.26]:ring(5,[(k1-.035,.45 if k1<-2.9 else .378),(k1+.035,.45 if k1<-2.9 else .378)])
 ring(6,[(.398,.261),(.428,.26)])
 ring(7,[(.42,.202),(.445,.199)])
 tips.append(((end+a*.46-base)@mir,a@mir))
print('tips',tips)


def texture_set(i):
 def read(ch):
  im=texture(parts[i]+'_'+ch)
  if i==0:im=im.resize((1024,1024),Image.Resampling.LANCZOS)
  return np.array(im).astype(np.float32)/255
 dif,ptn,nrm,spc=map(read,['dif','ptn','nrm','spc'])
 # Approximate the paint banks in colour space, preserve original panel shading.
 grey=dif[:,:,:3].mean(axis=2,keepdims=True)
 masks=[ptn[:,:,j:j+1] for j in range(3)]+[1-ptn[:,:,3:4]]
 colors=[(12,164,177),(227,222,184),(197,47,44),(45,77,88)] if not i else [(239,236,210),(33,153,159),(191,120,52),(45,77,88)]
 rgb=dif[:,:,:3]*.95+[.009,.08,.107]
 for m,col in zip(masks,colors):
  rgb=rgb*(1-m)+m*(np.array(col)/255*np.clip(grey*1.9,.09,1.12)+np.maximum(0,grey-.53)*.52)
 rgb=np.clip(rgb,0,1)
 x=np.where(nrm[:,:,3]==1,nrm[:,:,0],nrm[:,:,3]);y=nrm[:,:,1]
 mask=np.stack([spc[:,:,0]*.68,np.ones_like(x),x*0,.17+.52*spc[:,:,3]],-1)
 norm=np.stack([x,y,1+0*x,1+0*x],-1)
 def encode(a):return np.clip(a*255+.5,0,255).astype('u1')
 im=Image.fromarray(encode(rgb)).convert('RGBA')
 im.save('preview%d.png'%i)
 return [np.array(im),encode(mask),encode(norm)]
ik=parse(24)[3][0]
def align(a,b):
 a,b=unit(a),unit(b)
 x,y,z=np.cross(a,b);K=np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
 return np.eye(3)+K+K@K/(1+a@b)
def clip(key):
 _,bones,rest,g=parse(key)
 assert names==bones and np.array_equal(parents,numbers(ptr[ptr[0x60+24*key]+24],N,'<i2'))
 if key in (28,12,11,9):
  # Base shoulder pose follows animated clavicles. Derive neutral elbow roll from IK setup.
  for side,sh,el,bar,stop in [(-1,21,23,25,42),(1,44,46,48,65)]:
   start=g[0].copy()
   target=unit(np.array([side*.39,-1,.19])) if key!=9 else unit(np.array([side*.31,-1,.34]))
   swing=align(ik[el,:3,3]-ik[sh,:3,3],target)
   for j in [sh,sh+1]:
    R=swing@ik[j,:3,:3]@start[j,:3,:3].T
    g[:,j,:3,:3]=R@g[:,j,:3,:3]
    g[:,j,:3,3]=g[:,sh,:3,3]+(g[:,j,:3,3]-g[:,sh,:3,3])@R.T
   wrist=g[:,sh,:3,3]+(start[el,:3,3]-start[sh,:3,3]).dot(start[sh,:3,:3])@g[:,sh,:3,:3].transpose(0,2,1)
   d=(ik[bar,:3,:3]@bind[bar,:3,:3].T)@(tips[0 if side<0 else 1][1]@mir)
   goal=[side*.13,-.29 if side<0 else .025,1] if key!=9 else [0,-.1,1]
   R=align(d,goal)@ik[el,:3,:3]@start[el,:3,:3].T
   g[:,el:stop,:3,3]=wrist[:,None,:]+(g[:,el:stop,:3,3]-g[:,el,None,:3,3])@R.T
   g[:,el:stop,:3,:3]=R@g[:,el:stop,:3,:3]
 a=g.copy()
 a[:,:,:3,:3]=mir@g[:,:,:3,:3]@bind[:,:3,:3].transpose(0,2,1)@mir
 a[:,:,:3,3]=g[:,:,:3,3]@mir
 global_pose=a.copy()
 for j,p in enumerate(parents):
  if p>=0:a[:,j]=np.linalg.inv(global_pose[:,p])@global_pose[:,j]
 q=np.array([[np.r_[m[:3,3],quat(m[:3,:3])] for m in frame] for frame in a])
 return q.astype('<f'),global_pose
def recoil(i):
 anim=ptr[ptr[ptr[0x58+i*24]+24]+56]
 size,n,_,frames,duration,sc,sr,_,_,nc,nr,_,_,stride,si,di,sv,lo,step=read(anim,'4Hf14H')
 ids=numbers(anim+di,nc,'<u2')
 assert ids[3]==12 and frames==17
 data=np.array([numbers(anim+lo,nc)+numbers(anim+step,nc)*numbers(anim+size+stride*i,nc,'<u2') for i in range(frames)])
 # Relative curve from the barrel travel track. Limit to the new shroud clearance.
 x=(data[:,3]-data[0,3])*(-1 if i==4 else 1)
 return (x*.21).astype('<f')
def merge(index):
 parts=[m for m in mesh if m[0]==index]
 base=0;tri=[]
 for _,p,t,*_ in parts:
  tri.append(t+base);base+=len(p)
 p,n,u,j,w=[np.vstack([m[k] for m in parts]) for k in [1,3,4,5,6]]
 f=np.vstack(tri)
 assert np.all(w.sum(1)==255) and np.all(np.linalg.norm(n,axis=1)>.99)
 return p@mir,f[:,::-1],n@mir,u*[1,-1]+[0,1],j,w
def build():
 preview={}
 with gzip.GzipFile('payload/Phantom.mesh','wb',mtime=0) as fp:
  write=fp.write
  def pack(fmt,*args):write(struct.pack('<'+fmt,*args))
  write(b'PHT1');pack('iii',N,len(keys),10)
  for j,name in enumerate(names):pack('32si3f',name.encode(),int(parents[j]),*(bind[j,:3,3]@mir))
  for key in keys:
   q,g=clip(key)
   print(key,len(q),'root',q[0,0,:3])
   pack('i',len(q));write(q.tobytes())
   if key==28:pose=g[0]
  for i,k in enumerate([4,1]):
   pack('6f',*tips[i][0],*tips[i][1]);write(recoil(k).tobytes())
  for i in range(10):
   p,f,n,u,j,w=merge(i)
   pack('ii',len(p),len(f)*3)
   write(np.hstack((p,n,u)).astype('<f').tobytes())
   write(f.astype('<i').tobytes());write(np.hstack((j,w)).astype('u1').tobytes())
   m=pose[j]
   v=m[:,:,:3,:3]@(p[:,None,:,None]-(bind[j,:3,3]@mir)[:,:,:,None])
   v=((v[...,0]+m[:,:,:3,3])*w[:,:,None]).sum(1)/255
   print(i,len(f),v.min(0).round(2),v.max(0).round(2))
   preview['v%d'%i]=v[:,[0,2,1]]*[1,-1,1];preview['t%d'%i]=f;preview['u%d'%i]=u
  for col in paint:pack('3B',*col)
  preview['paint']=paint
  np.savez('preview.npz',**preview)
 with gzip.GzipFile('payload/Phantom.tex','wb',mtime=0) as fp:
  for i in range(3):
   for img in texture_set(i):fp.write(img[::-1].tobytes())
if __name__=='__main__':build()

