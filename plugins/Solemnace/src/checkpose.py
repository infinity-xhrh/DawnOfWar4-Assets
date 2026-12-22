import sys,gzip,struct,numpy as np
with gzip.open('Solemnace.mesh') as m:
 m.read(312)
 p={k.decode().rstrip('\0'):np.array(v) for k,*v in (struct.unpack('<16s3f',m.read(28)) for i in range(18))}
with open(sys.argv[1] if len(sys.argv)>1 else 'movement.bin','rb') as f:
 n=struct.unpack('<i',f.read(4))[0]
 names=[f.read(f.read(1)[0]).decode() for _ in range(n)]
 rows=np.array(list(struct.iter_unpack('<fi'+'f'*(12+n*4),f.read())))
def rot(q):
 x,y,z,w=q.T
 return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+w*y)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-w*x)],[2*(x*z-w*y),2*(y*z+w*x),1-2*(x*x+y*y)]]).transpose(2,0,1)
Q={k:rot(rows[:,12+4*i:16+4*i]) for i,k in enumerate(names)}
world={'Pelvis':rows[:,9:12]}
def link(k,parent):
 world[k]=world[parent]+Q[parent]@(p[k]-p[parent])
 Q[k]=Q[parent]@Q[k]
link('Spine','Pelvis')
for k in ['Mask','Mantle']:link(k,'Spine')
link('Apron','Pelvis')
for s in ['1','-1']:
 link('Upper'+s,'Spine');link('Forearm'+s,'Upper'+s);link('Hand'+s,'Forearm'+s)
 link('Femur'+s,'Pelvis');link('Tibia'+s,'Femur'+s);link('Foot'+s,'Tibia'+s)
link('Obliterator','Hand1')
def report(n,v):
 assert np.isfinite(v).all() and v.min()>=-0.002,(n,v.min())
 i=v.argmin();print(n,'min %.3f frame %d max %.3f'%(v[i],rows[i,1],v.max()),'below zero',(v<0).sum())
assert len(rows)>150 and np.isfinite(rows).all()
assert np.linalg.norm(world['Obliterator']-world['Hand1'],axis=1).max()<1e-5
print('poses',len(rows),'duration',rows[-1,0]-rows[0,0])
print('grip separation',np.linalg.norm(world['Obliterator']-world['Hand1'],axis=1).max())
staff=world['Obliterator'][:,None,:]+np.linspace(-2.08,2.77,91)[None,:,None]*Q['Obliterator'][:,None,:,1]
report('shaft y',staff[:,:,1].min(1))
for k,r in [('Spine',.35),('Mask',.27),('Pelvis',.29),('Tibia1',.15),('Tibia-1',.15),('Hand-1',.1)]:
 c=world[k]
 if k=='Spine':c=c+Q[k]@np.array([0,.57,0])
 dist=np.linalg.norm(staff-c[:,None,:],axis=2).min(axis=1)
 report('shaft clearance '+k,dist-r-.07)
for k in ['Foot1','Foot-1','Apron','Mantle']:
 if k.startswith('Foot'):
  offset=[(0,-.23,.5),(0,-.215,-.18)]
 elif k=='Apron':offset=[(0,-1.48,.048)]
 else:offset=[(-1.18,-2.961,.184),(1.18,-2.961,.184),(0,-2.961,-1.269)]
 scale=rows[:,-2 if k=='Mantle' else -1] if k in ('Mantle','Apron') else np.ones(len(rows))
 def y(o):return world[k][:,1]+Q[k][:,1,0]*o[0]+Q[k][:,1,1]*o[1]*scale+Q[k][:,1,2]*o[2]
 report(k+' vs ground',np.min(np.array([y(o) for o in offset]),axis=0))
assert np.max(abs(np.linalg.det(Q['Obliterator'])-1))<.001
print('OK')
