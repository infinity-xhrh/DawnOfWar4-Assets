"""Bake the uploaded Alaitoc Standard set and RHKA clips for DoW IV.
Run Checks/Original/{details,materials}.py in Blender first. The source meshes
must agree with the supplied scene on every position, triangle, UV and influence.
"""
from motion import *
from PIL import Image
import gzip,rgm,hashlib,json
out=Path('payload')
original=Path('Checks/Original/base')
author=np.load(original/'source.npz',allow_pickle=False)
audit={'scene':'WKFX.blend','geometry':[],'markers':[]}
parts=['wraithknight_standard_common','wraithcannon_standard_common_left','wraithcannon_standard_common_right']
keys=[28,12,11,30,29,9]
_,names,_,idle=parse(28)
N=len(names)
parents=numbers(ptr[ptr[0x60+24*28]+24],N,'<i2')
assert N==67 and all(p<j for j,p in enumerate(parents))
bind=parse(24)[3][0].copy()
mir=np.diag([-1.,1.,1.])
mesh=[]
def source(i):
 name=parts[i]
 digest,streams=rgm.read_rgm('src3/'+name+'.rgm')
 (s,faces),=[(s,f) for s in streams for group,f in s.parts if group.startswith('geo_')]
 pal=s.meta['palette']
 for bone in pal[1:]:
  k=names.index(bone['name']);bind[k,:3]=np.array(bone['matrix_a']).reshape(4,3).T
 ids,f=np.unique(faces,return_inverse=True)
 pos,normal,uv,skin=zip(*[s.vertex(x) for x in ids])
 j=np.zeros((len(ids),4),int);w=np.zeros_like(j)
 for a,inf in enumerate(skin):
  for t,(index,value) in enumerate(sorted(inf,key=lambda x:-x[1])):
   j[a,t]=names.index(pal[index]['name']);w[a,t]=value
 # Axis conversion and winding reversal only. All three objects are intact.
 p=np.array(pos)@mir
 n=np.array(normal)@mir
 f=f.reshape(-1,3)[:,::-1]
 assert np.array_equal(p[:,[0,2,1]]*[1,-1,1],author[f'p{i}'])
 assert np.array_equal(f,author[f't{i}'])
 for k,channel in enumerate(np.array(uv).transpose(1,0,2)):
  mapped=channel*[1,-1]+[0,1]
  assert np.array_equal(mapped.astype('<f4'),author[f'u{i}_{k}'])
 u=author[f'u{i}_0']
 for v,(jj,ww) in enumerate(zip(author[f'j{i}'],author[f'w{i}'])):
  assert sorted((names[x],y)for x,y in zip(j[v],w[v]) if y)==sorted((x,y)for x,y in zip(jj,ww) if y)
 assert np.all(w.sum(1)==255) and np.all(np.linalg.norm(n,axis=1)>.99)
 print(name,len(p),len(f),'verified')
 audit['geometry'].append(dict(name=name,rgm_sha256=digest,vertices=len(p),triangles=len(f),uv_sets=len(uv[0]),triple_weights=int((w[:,2]>0).sum()),head_vertices=int(((j==names.index('head_m'))&(w>0)).any(1).sum()),different_positions=0,different_triangles=0,different_uvs=0,different_weights=0))
 mesh.append((p,f,n,u,j,w))
for i in range(3):source(i)
assert tuple((len(x[0]),len(x[1]))for x in mesh)==((11588,14798),(1648,1860),(1648,1860))
assert np.max(abs(np.linalg.det(bind)-1))<1.e-4
def unit(v):return v/max(np.linalg.norm(v),1e-10)
# Attach effects at the two independent, bone-relative fx_muzzle markers.
tips=[]
for i,(side,k) in enumerate([('l',25),('r',48)]):
 m=author['tip'+side]
 end=m[:3,3][[0,2,1]]*[1,1,-1]
 axis=unit(m[:3,2][[0,2,1]]*[1,1,-1])
 base=bind[k,:3,3]@mir
 tip=end-base
 r=float(np.linalg.norm(np.cross(tip,axis)))
 assert axis@unit(tip)>.99999 and r<.0001
 tips.append((tip,axis))
 vertices=mesh[i+1][0]
 advance=float(((vertices-end)@axis).max())
 assert 0<=advance<.16
 audit['markers'].append(dict(name='fx_muzzle_'+side,bone=names[k],offset=tip.tolist(),axis=axis.tolist(),offset_from_axis=r,remaining_to_end=advance))
print('tips',tips)

def texture_set(i):
 # Cycles evaluates the original material graph, including faction and unit
 # decals in UV1 and UV2. Preserve the authored tangent normal and glow masks.
 def read(stem):return np.array(Image.open(original/(stem+'.png')),dtype=np.uint8)
 rgb=read(f'base{i}')
 pbr=read(f'pbr{i}')
 glow=read(f'lights{i}')
 nrm=read(f'input_{i}_6')
 size=512 if i else 2048
 assert rgb.shape==glow.shape==pbr.shape==(size,size,3) and nrm.shape==(size,size,4)
 x=nrm[:,:,3];y=255-nrm[:,:,1]
 assert pbr[:,:,0].max()==(143 if i else 87)
 one=np.full_like(x,255)
 def encode(a):return np.clip(a*255+.5,0,255).astype('u1')
 nx=x.astype('f')/127.5-1; ny=y.astype('f')/127.5-1
 nz=encode((1+np.sqrt(np.maximum(0,1-nx*nx-ny*ny)))*.5)
 mask=np.stack([pbr[:,:,0],one,one*0,255-pbr[:,:,1]],-1)
 norm=np.stack([x,y,nz,one],-1)
 # Emissive colour is sRGB; multiplication of light strength happens in linear.
 lin=glow.astype('f')/255
 lin=np.where(lin<.04045,lin/12.92,((lin+.055)/1.055)**2.4)*pbr[:,:,2:3].astype('f')/255
 emit=encode(np.where(lin<.0031308,lin*12.92,1.055*lin**(1/2.4)-.055))
 Image.fromarray(rgb).save('preview%d.png'%i)
 for name,img in [('normal',norm[:,:,:3]),('metalrough',np.stack([one,pbr[:,:,1],pbr[:,:,0]],-1)),('emission',emit)]:
  Image.fromarray(img).save(original/f'{name}{i}.png')
 # Model-only indirect fill for the warm IV lighting rig. Use the material's
 # blue-paint mask to retain detail in shadow. Do not lift the visor, gold
 # trim, silver weapon metal, terrain, or unrelated objects in the scene.
 srgb=rgb.astype('f')/255
 paint=np.clip((srgb[:,:,2]-srgb[:,:,0]-.04)*9,0,1)[:,:,None]
 albedo=np.where(srgb<.04045,srgb/12.92,((srgb+.055)/1.055)**2.4)
 fill=lin+albedo*paint*[.52,2.35,5.85]
 hdr=encode(np.where(fill<.0031308,fill*12.92,1.055*fill**(1/2.4)-.055))
 return [np.dstack([rgb,one]),mask,norm,np.dstack([hdr,one])]
ik=parse(24)[3][0]
def align(a,b):
 a,b=unit(a),unit(b)
 x,y,z=np.cross(a,b);K=np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
 return np.eye(3)+K+K@K/(1+a@b)
def underslung(g,key):
 # Guns have their own branch, parallel to the wrist branch. Roll the
 # assembly around its bore direction in the neutral forearm orientation.
 # Never change the hand, the elbow or the weapon's axial recoil track.
 for side,tag in enumerate(('l','r')):
  elbow,base,bar,wrist=[names.index(part+'_'+tag) for part in ('elbow','armcannon','armcannonbarrel','wrist')]
  assert parents[bar]==base and parents[base]==elbow and parents[wrist]!=base
  axis=unit(ik[bar,:3,:3]@bind[bar,:3,:3].T@(tips[side][1]@mir))
  def project(v):return unit(v-axis*(axis@v))
  old=project(ik[bar,:3,3]-ik[wrist,:3,3])
  down=project(np.array([0.,-1.,0.]))
  roll=align(old,down)
  # Retain the neutral forearm roll for idle/aim.
  R=g[:,base,:3,:3]@ik[base,:3,:3].T
  twist=R@roll@R.transpose(0,2,1)
  # The grip can twist independently during a swing. The underside of
  # the hand is defined in the neutral wrist frame, never by world Y.
  # Project it perpendicular to each sampled bore and roll *only* about
  # the bore through the pivot. All firing directions stay unchanged.
  if key not in (28,9):
   grip=idle[0,wrist,:3,:3].T@idle[0,base,:3,:3]@ik[base,:3,:3].T@roll@project(ik[bar,:3,3]-ik[base,:3,3])
   for n,frame in enumerate(g):
    a=unit(frame[bar,:3,:3]@bind[bar,:3,:3].T@(tips[side][1]@mir))
    v=frame[bar,:3,3]-frame[base,:3,3]
    dest=frame[wrist,:3,:3]@grip
    v-=a*(a@v);dest-=a*(a@dest)
    assert np.linalg.norm(v)>.6 and np.linalg.norm(dest)>.6
    # Construct orthogonal frames even if their radial axes oppose.
    v=unit(v);dest=unit(dest)
    twist[n]=np.column_stack([dest,np.cross(a,dest),a])@np.column_stack([v,np.cross(a,v),a]).T
  g[:,bar,:3,3]=g[:,base,:3,3]+np.einsum('fij,fj->fi',twist,g[:,bar,:3,3]-g[:,base,:3,3])
  for j in (base,bar):
   g[:,j,:3,:3]=twist@g[:,j,:3,:3]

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
 underslung(g,key)
 # The uncut left barrel is longer. Lift the whole forearm through the low
 # point of the first sweep; rotate wrist, fingers and gun together (<=2.25°).
 if key==30:
  for f,degrees in [(29,.18),(30,1.15),(31,2.25),(32,1.45),(33,.25)]:
   arm=g[f,23:42]
   pivot=arm[0,:3,3].copy()
   tip=arm[2,:3,3]+arm[2,:3,:3]@bind[25,:3,:3].T@(tips[0][0]@mir)
   axis=unit(tip-pivot)
   up=np.array([0.,1.,0.]);up=unit(up-axis*axis[1])
   angle=np.deg2rad(degrees)
   R=align(axis,axis*np.cos(angle)+up*np.sin(angle))
   arm[:,:3,:3]=R@arm[:,:3,:3]
   arm[:,:3,3]=pivot+(arm[:,:3,3]-pivot)@R.T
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
 # Relative curve from the barrel travel track. Preserve the calibrated in-game stroke.
 x=(data[:,3]-data[0,3])*(-1 if i==4 else 1)
 return (x*.21).astype('<f')
def build():
 preview={}
 with gzip.GzipFile('payload/Phantom.mesh','wb',mtime=0) as fp:
  write=fp.write
  def pack(fmt,*args):write(struct.pack('<'+fmt,*args))
  write(b'PHT1');pack('iii',N,len(keys),len(mesh))
  for j,name in enumerate(names):pack('32si3f',name.encode(),int(parents[j]),*(bind[j,:3,3]@mir))
  for key in keys:
   q,g=clip(key)
   print(key,len(q),'root',q[0,0,:3])
   pack('i',len(q));write(q.tobytes())
   if key==28:pose=g[0]
  for i,k in enumerate([4,1]):
   pack('6f',*tips[i][0],*tips[i][1]);write(recoil(k).tobytes())
  for i,(p,f,n,u,j,w) in enumerate(mesh):
   pack('ii',len(p),len(f)*3)
   write(np.hstack((p,n,u)).astype('<f').tobytes())
   write(f.astype('<i').tobytes());write(np.hstack((j,w)).astype('u1').tobytes())
   m=pose[j]
   v=m[:,:,:3,:3]@(p[:,None,:,None]-(bind[j,:3,3]@mir)[:,:,:,None])
   v=((v[...,0]+m[:,:,:3,3])*w[:,:,None]).sum(1)/255
   print(i,len(f),v.min(0).round(2),v.max(0).round(2))
   preview['v%d'%i]=v[:,[0,2,1]]*[1,-1,1];preview['t%d'%i]=f;preview['u%d'%i]=u
  (original.parent/'geometry.json').write_text(json.dumps(audit,indent=2)+'\n','utf8')
  np.savez('preview.npz',**preview)
 with gzip.GzipFile('payload/Phantom.tex','wb',compresslevel=5,mtime=0) as fp:
  fp.write(b'PTX2')
  for i in range(3):
   for img in texture_set(i):fp.write(img[::-1].tobytes())
if __name__=='__main__':build()
