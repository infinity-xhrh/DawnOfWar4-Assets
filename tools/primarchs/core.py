"""Miniature surface tools. X right, the viewer looks toward +Y. Z up.
Units are workshop coordinates. One unit is 0.1 mm at the nominal display scale."""
import bpy,math,bmesh,sys,os,random,contextlib,json
import numpy as np
from math import pi,sin,cos,sqrt,radians,atan2,floor,exp,tau
from mathutils import Vector,Matrix,Euler,Quaternion,geometry
from pathlib import Path
V=Vector
O=V((0,0,0));X=V((1,0,0));Y=V((0,1,0));Z=V((0,0,1))
here=Path(__file__).resolve().parent
rootdir=here.parents[1]
work=rootdir/'.build'/'primarchs'
dest=rootdir/'outputs'/'Primarchs'
config=json.loads(sys.argv[sys.argv.index('--')+1])
action=config['action'];lite=action=='lod';micro=not lite
sel=config['selection'];quality=config['samples']
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=.01
scene.unit_settings.length_unit='MILLIMETERS'
scene.render.engine='CYCLES';scene.cycles.device='CPU'
if os.environ.get('ATELIER_OPTIX','1')=='1':
 try:
  pref=bpy.context.preferences.addons['cycles'].preferences
  pref.compute_device_type='OPTIX';pref.refresh_devices()
  for device in pref.devices:device.use=device.type=='OPTIX'
  if any(d.use for d in pref.devices):scene.cycles.device='GPU'
 except Exception as ex:print('CPU mode',ex)
scene.cycles.samples=quality;scene.cycles.use_denoising=True
scene.cycles.max_bounces=5;scene.cycles.diffuse_bounces=2;scene.cycles.glossy_bounces=3
scene.cycles.use_adaptive_sampling=True;scene.cycles.adaptive_threshold=.03
scene.cycles.use_persistent_data=True
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.image_settings.color_mode='RGB'
scene.render.image_settings.compression=20
scene.render.film_transparent=False
scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast'
scene.view_settings.exposure=.02
scene.world=bpy.data.worlds.new('Studio dusk');scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.18,.20,.25,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.45
def note(s):print('ATELIER '+str(s),flush=True)
def mix(a,b,u):return a*(1-u)+b*u
def sat(x):return max(0,min(1,x))
def rand(a=-1,b=1):return random.uniform(a,b)
def rot(v):
 if v is None:return Matrix.Identity(3)
 if isinstance(v,Matrix):return v.to_3x3()
 if isinstance(v,Quaternion):return v.to_matrix()
 return Euler([radians(a)for a in v],'XYZ').to_matrix()
def axis(axis,deg):return Matrix.Rotation(radians(deg),3,axis)
def align(direction,x=X):
 n=V(direction).normalized()
 x=V(x)
 if abs(n.dot(x.normalized()))>.986:x=Y if abs(n.y)<.9 else Z
 y=n.cross(x).normalized();x=y.cross(n).normalized()
 return Matrix((x,y,n)).transposed()
def across(a,b,x=X):
 return align(V(b)-V(a),x)
def fromfront(v,up=Z):
 v=V(v).normalized();x=V(up).cross(v).normalized()
 if x.length<.001:x=X
 z=v.cross(x)
 return Matrix((x,-v,z)).transposed()
def lin(u):
 v=u/255
 return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
def rgb(h):return tuple(lin(int(h[i:i+2],16))for i in (0,2,4))+(1.,)
palette={}
def make(tag,h,metal=.15,rough=.4,glow=0,coat=0,grain=.19,domain=1):
 m=bpy.data.materials.new(tag)
 m.use_nodes=True
 m.diffuse_color=rgb(h);m.metallic=metal;m.roughness=rough
 bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=m.diffuse_color
 bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=rough
 bs.inputs['Coat Weight'].default_value=coat;bs.inputs['Coat Roughness'].default_value=.26
 if glow:
  bs.inputs['Emission Color'].default_value=m.diffuse_color
  bs.inputs['Emission Strength'].default_value=glow
 m['pigment']=h;m['grain']=grain;m['domain']=domain
 palette[tag]=m
 return m
def patina(m):
 if m.get('treated',False)or not m.get('grain',0):return
 m['treated']=True
 nt=m.node_tree;bs=nt.nodes.get('Principled BSDF')
 def node(t,x,y):
  a=nt.nodes.new(t);a.location=(x,y);return a
 def inp(a,b):
  if isinstance(b,bpy.types.NodeSocket):nt.links.new(b,a)
  else:a.default_value=b
 def mathn(op,a,b,x,y):
  n=node('ShaderNodeMath',x,y);n.operation=op;inp(n.inputs[0],a);inp(n.inputs[1],b);return n.outputs[0]
 def tint(a,b,w,x,y):
  n=node('ShaderNodeMixRGB',x,y);inp(n.inputs[1],a);inp(n.inputs[2],b);inp(n.inputs[0],w);return n.outputs[0]
 t=node('ShaderNodeTexCoord',-1740,90).outputs['Object']
 def noise(s,y):
  n=node('ShaderNodeTexNoise',-1480,y)
  inp(n.inputs['Vector'],t);n.inputs['Scale'].default_value=s/m['domain'];n.inputs['Detail'].default_value=4.8;n.inputs['Roughness'].default_value=.7
  return n.outputs[0]
 wide=noise(10.3,700);fine=noise(164,-190)
 c=tuple(m.diffuse_color)
 def tone(x):return tuple(min(1,a*x)for a in c[:3])+(1,)
 # Keep the deepest shadow colour in the gaps. Smooth, brighter edges read on a game camera.
 mild=m.name.startswith(('Portrait','Tress','IX | Wh','IX | Ic','IX | Li'))
 civil=m.metallic<.24 and 'blue' not in m.name
 worn=tint(tone(.69 if mild else .38 if civil else .22),tone(1.295 if mild else 1.52),wide,-1200,620)
 edge=node('ShaderNodeNewGeometry',-1450,1190).outputs['Pointiness']
 power=mathn('SUBTRACT',edge,.5,-1180,1120)
 edgepatch=mathn('MULTIPLY',power,.94,-1000,1140)
 wear=mathn('ADD',fine,edgepatch,-845,1000)
 ramp=node('ShaderNodeValToRGB',-660,980)
 ramp.color_ramp.elements[0].position=.704;ramp.color_ramp.elements[1].position=.839
 inp(ramp.inputs[0],wear)
 amount=mathn('MULTIPLY',ramp.outputs[0],min(.41,m['grain']*1.73),-410,850)
 worn=tint(worn,rgb('E3D8BA'if m.metallic>.23 else'CEC6B3'),amount,-358,617)
 edge_boost=mathn('MULTIPLY',power,.28 if mild else 1.9,-815,1282)
 edge_boost=mathn('MAXIMUM',edge_boost,0,-550,1268)
 edge_boost=mathn('MINIMUM',edge_boost,.28,-344,1299)
 worn=tint(worn,tone(1.85),edge_boost,-121,1143)
 age=mathn('MULTIPLY',power,-.51 if mild else -1.51,-820,505)
 inp(bs.inputs['Base Color'],tint(worn,tone(.12),age,-128,536))
 rough=mathn('MULTIPLY',fine,.21,-900,212);inp(bs.inputs['Roughness'],mathn('ADD',rough,max(.075,m.roughness-.105),-655,183))
 bump=node('ShaderNodeBump',-350,-198);bump.inputs['Strength'].default_value=m['grain'];bump.inputs['Distance'].default_value=(.0019 if mild else .0033)*m['domain']
 inp(bump.inputs['Height'],fine);inp(bs.inputs['Normal'],bump.outputs[0])
gold=make('01 | Emperor gold','D6A251',.79,.342,coat=.12)
bright=make('02 | Polished gilt highlights','FFE1AA',.79,.312,coat=.21,grain=.074)
darkgold=make('03 | Burnt umber recess','724020',.74,.41)
bras=make('04 | Aged brass','A26939',.72,.34)
bronze=make('05 | Old copper relief','A96740',.755,.377)
ivory=make('06 | Warm bone enamel','E7DFD0',.17,.427,coat=.19)
gun=make('07 | Oil blued steel','38414F',.79,.338)
carbon=make('08 | Articulation rubber','181721',.12,.545)
steel=make('09 | Brushed steel','9BABB8',.82,.31)
silver=make('10 | Cold silver edges','E0E6E9',.85,.224)
ink=make('11 | Deep shade','0C0B12',.06,.65,grain=0)
leather=make('12 | Mahogany hide','512725',.07,.55,grain=.25)
seal=make('13 | Wax','9C152D',.16,.36)
red=make('14 | Carmine','AF172A',.22,.334,coat=.14)
velvet=make('15 | Crimson velvet','84172B',.045,.58,grain=.18)
velight=make('16 | Raised red folds','BA2835',.09,.52)
wine=make('17 | Wine shadows','430F21',.12,.52)
page=make('18 | Vellum','DBC69B',.025,.566)
ochre=make('19 | Vellum shade','A68059',.14,.52)
ruby=make('20 | Garnet','BA0630',.31,.196,.11,.53,.0)
pearl=make('21 | Reflection','FFEEDD',.28,.19,.26,.4,0)
teal=make('22 | Chrysoprase','299993',.45,.203,.075,.44,.0)
deepteal=make('23 | Dark jade','0A494C',.41,.26)
blue=make('XIII | Macragge blue','275890',.37,.391,coat=.17)
navy=make('XIII | Cobalt wash','081D3C',.39,.4,coat=.11)
azure=make('XIII | Azure edges','437FCE',.49,.31,coat=.25)
sun=make('IX | Solar plate','C79044',.718,.42,coat=.19)
honey=make('IX | Rich gold glaze','75441E',.653,.419)
milk=make('V | Ivory white plate','E3E5DC',.31,.389,coat=.23)
slate=make('V | Iron grey lining','79797C',.37,.4)
terra=make('Diorama | Old soil','53453C',.045,.899,grain=.54,domain=2)
rock=make('Diorama | Slate','575865',.052,.793,grain=.56,domain=2.72)
stone=make('Diorama | Limestone','968B7C',.05,.764,grain=.44,domain=2.4)
ash=make('Diorama | Soot grey','34343D',.14,.715,grain=.5,domain=1.8)
ceram=make('Diorama | Blue-grey marble','80909C',.21,.499,grain=.297,domain=2)
obsidian=make('Diorama | Blackened plinth','1C191D',.27,.458,grain=.082)
class Group:
 def __init__(self,name,center,axes,parent,rate):
  self.name=name;self.p=center;self.R=axes;self.parent=parent;self.rate=rate
  self.v=[];self.vane=[];self.origin=-1.;self.f=[];self.mat=[];self.smooth=[];self.mats=[];self.map={}
 def add(self,pts,faces,m,smooth=True):
  if not len(pts)or not len(faces):return
  n=len(self.v)
  self.vane.extend([self.origin]*len(pts))
  loc=self.R.transposed()@(g.position-self.p)
  r=self.R.transposed()@g.axis*g.scale
  self.v.extend([tuple(.01*(loc+r@V(p))) for p in pts])
  self.f.extend([tuple(a+n for a in f)for f in faces])
  def slot(material):
   if material not in self.map:self.map[material]=len(self.mats);self.mats.append(material)
   return self.map[material]
  if isinstance(m,(list,tuple)):self.mat.extend([slot(a)for a in m])
  else:self.mat.extend([slot(m)]*len(faces))
  if isinstance(smooth,(list,tuple)):self.smooth.extend(smooth)
  else:self.smooth.extend([smooth]*len(faces))
 def commit(self):
  if not self.v:return
  mesh=bpy.data.meshes.new(self.name)
  mesh.from_pydata(self.v,[],self.f)
  for v in self.mats:mesh.materials.append(v)
  mesh.polygons.foreach_set('material_index',np.asarray(self.mat,dtype=np.int32))
  mesh.polygons.foreach_set('use_smooth',np.asarray(self.smooth,dtype=bool))
  if ' wing ' in self.name and max(self.vane)>-.5:
   wing=mesh.attributes.new(name='FeatherRoot',type='FLOAT',domain='POINT')
   wing.data.foreach_set('value',np.asarray(self.vane,dtype=np.float32))
  mesh.update()
  if mesh.validate(verbose=False):note('repaired '+self.name)
  ob=bpy.data.objects.new(self.name,mesh);g.collection.objects.link(ob);ob.parent=self.parent
  ob.location=self.p*.01
  ob.rotation_mode='QUATERNION';ob.rotation_quaternion=self.R.to_quaternion()
  ob['reduction']=self.rate
  return ob
class Context:
 position=O.copy();axis=Matrix.Identity(3);scale=1;group=None
 collection=None;root=None;code='';kind='';rate=1.
g=Context()
def start(code,label):
 g.position=O.copy();g.axis=Matrix.Identity(3);g.scale=1.;g.code=code;g.group=None;g.kind='Figure'
 g.collection=bpy.data.collections.new(label);scene.collection.children.link(g.collection)
 g.root=bpy.data.objects.new(label,None);g.collection.objects.link(g.root);g.root.empty_display_type='PLAIN_AXES';g.root.empty_display_size=.22
 random.seed(ord(code[0])*753)
 return g.root,g.collection
def loc(p):return g.position+g.axis@V(p)*g.scale
def back(p):return g.axis.transposed()@(V(p)-g.position)/g.scale
@contextlib.contextmanager
def frame(p=O,R=None,s=1):
 old=g.position,g.axis,g.scale
 g.position,g.axis,g.scale=loc(p),g.axis@rot(R),g.scale*s
 try:yield
 finally:g.position,g.axis,g.scale=old
@contextlib.contextmanager
def piece(name,p=O,R=None,s=1,rate=.22):
 with frame(p,R,s):
  old=g.group
  g.group=Group(g.code+'.'+g.kind+'.'+name,g.position.copy(),g.axis.copy(),g.root,rate)
  try:yield
  finally:g.group.commit();g.group=old
def detail(n,minimum=5):return max(minimum,int(n*.55))if lite else n
def geo(pts,faces,m,smooth=True):
 assert g.group is not None
 g.group.add(pts,faces,m,smooth)
def cat(a,t):
 t=float(t);n=len(a)-1;i=min(n-1,int(t*n));u=t*n-i
 p,q,r,s=a[max(0,i-1)],a[i],a[i+1],a[min(n,i+2)]
 return q+.5*u*((r-p)+u*((2*p-5*q+4*r-s)+u*(3*(q-r)+s-p)))
def dense(rows,steps):
 if steps<2:return rows
 return [cat(rows,i/((len(rows)-1)*steps))for i in range((len(rows)-1)*steps+1)]
def circ(t,k=2):return math.copysign(abs(t)**(2/k),t)
def stitch(rings,m,cap=True,smooth=True,reverse=False,bands=None):
 n=len(rings[0]);a=len(rings);f=[];colors=[];sm=[]
 for j in range(a-1):
  for k in range(n):
   u=j*n+k;v=j*n+(k+1)%n
   f.append((u,v,v+n,u+n));sm.append(smooth)
   if bands is not None:colors.append(bands[j]if not callable(bands)else bands(j,k))
 if cap:
  f.extend((tuple(reversed(range(n))),tuple(range((a-1)*n,a*n))))
  sm.extend((False,False))
  if bands is not None:colors.extend((m,m))
 if reverse:f=[tuple(reversed(t))for t in f]
 geo([p for ring in rings for p in ring],f,colors if bands is not None else m,sm)
def oval(z,rx,ry,x=0,y=0,n=32,k=2,phi=0,warp=None):
 return [(x+rx*circ(sin(t),k),y-ry*circ(cos(t),k),z+(warp(t)if warp else 0))for t in [tau*j/n+phi for j in range(n)]]
def profile(rows,m,n=36,k=2,cap=True,sm=True,warp=None,bands=None):
 rings=[]
 for j,row in enumerate(rows):
  z,rx,ry,*extra=row
  x,y=(extra+[0,0])[:2]
  rings.append(oval(z,rx,ry,x,y,n=detail(n),k=k,warp=(lambda t:warp(j,t))if warp else None))
 stitch(rings,m,cap,sm,bands=bands)
def band(c,r,h,m,y=None,k=2,b=.45,n=32,tilt=None):
 if y is None:y=r
 b=min(h*.38,r*.35,y*.35,b)
 with frame(c,tilt):
  rows=[(-h/2,r-b,y-b),(-h/2+b,r,y),(h/2-b,r,y),(h/2,r-b,y-b)]if b>0 and not(lite and h<3)else[(-h/2,r,y),(h/2,r,y)]
  profile(rows,m,n,k)
def cube(c,d,m,b=.55,R=None):
 x,y,z=(i*.5 for i in d);b=max(.005,min(b,.44*x,.44*y,.44*z))
 def loop(z,sz):
  return [
   (x-b-sz,-y+sz,z),(x-sz,-y+b+sz,z),(x-sz,y-b-sz,z),(x-b-sz,y-sz,z),
   (-x+b+sz,y-sz,z),(-x+sz,y-b-sz,z),(-x+sz,-y+b+sz,z),(-x+b+sz,-y+sz,z)]
 with frame(c,R):
  stitch([loop(-z,.49*b),loop(-z+b,0),loop(z-b,0),loop(z,.49*b)],m,smooth=False)
def orb(c,rad,m,n=16,rings=None,R=None):
 if isinstance(rad,(int,float)):rad=(rad,rad,rad)
 a,b,z=rad
 n=detail(n,5);rows=(max(4,n//2)if rings is None else detail(rings,3))
 M=rot(R);c=V(c);pts=[c+M@V((0,0,-z))];fs=[]
 for j in range(1,rows):
  v=-pi/2+pi*j/rows
  for i in range(n):
   u=tau*i/n
   pts.append(c+M@V((a*cos(u)*cos(v),b*sin(u)*cos(v),z*sin(v))))
 pts.append(c+M@V((0,0,z)));top=len(pts)-1
 for j in range(rows-2):
  for i in range(n):
   u=j*n+i+1;v=j*n+(i+1)%n+1;fs.append((u,v,v+n,u+n))
 for i in range(n):
  u=i+1;v=(i+1)%n+1;fs.append((0,v,u));fs.append((top,u+(rows-2)*n,v+(rows-2)*n))
 geo(pts,fs,m)
def pole(a,b,r,m,r1=None,n=16,edge=0,smooth=True):
 a,b=V(a),V(b)
 if (a-b).length<1.e-5:return
 if r1 is None:r1=r
 h=(b-a).length
 with frame(a,align(b-a)):
  if edge:
   k=min(edge,r*.48,r1*.48,h*.33)
   rows=[(0,r-k,r-k),(k,r,r),(h-k,r1,r1),(h,r1-k,r1-k)]
  else:rows=[(0,r,r),(h,r1,r1)]
  profile(rows,m,n=n,sm=smooth)
def sweep(points,r,m,n=9,steps=2,thin=1,guide=None,smooth=True,cyclic=False):
 if not micro:steps=max(1,steps//2)
 path=dense([V(x)for x in points],steps);N=detail(n,4)
 if isinstance(r,(float,int)):rr=[r]*len(path)
 elif callable(r):rr=[r(i/(len(path)-1))for i in range(len(path))]
 else:rr=dense(list(r),steps)
 if len(rr)!=len(path):raise ValueError(('path radii count',len(path),len(rr)))
 ring=[];lx=X if guide is None else V(guide)
 for j,c in enumerate(path):
  t=path[min(len(path)-1,j+1)]-path[max(0,j-1)]
  if cyclic and j in(0,len(path)-1):t=path[1]-path[-2]
  if t.length<.0001:t=Z
  rot0=align(t,lx if guide is None else V(guide));lx=rot0@X;ly=rot0@Y
  a=max(.012,rr[j]);b=a*(thin(j/(len(path)-1))if callable(thin)else thin)
  ring.append([c+lx*(a*cos(tau*i/N))+ly*(b*sin(tau*i/N))for i in range(N)])
 if cyclic:
  ring.pop()
  count=len(ring);fs=[]
  for j in range(count):
   for i in range(N):
    u=j*N+i;v=j*N+(i+1)%N;fs.append((u,v,(v+N)%(N*count),(u+N)%(N*count)))
  geo([a for k in ring for a in k],fs,m,smooth)
 else:stitch(ring,m,True,smooth)
def loop(c,rx,ry,t,m,R=None,n=38,k=2):
 c=V(c);M=rot(R);n=detail(n,12)
 pts=[c+M@V((rx*circ(cos(tau*i/n),k),ry*circ(sin(tau*i/n),k),0)) for i in range(n)]
 sweep(pts+[pts[0]],t,m,8,1,cyclic=True)
def stud(c,r,m=bright,shadow=darkgold,n=9):
 if shadow:orb(c,(r*1.32,r*.71,r*1.32),shadow,n=n,rings=5)
 orb(V(c)-Y*(r*.28),r,m,n=n,rings=5)
def panel(path,m,thickness=1.8,center=(0,0,0),R=None,bevel=.0):
 # Outline in local x,z. Thickness extends symmetrically about the origin.
 outline=[V((v[0],0,v[1]))for v in path]
 if sum(a.x*b.z-b.x*a.z for a,b in zip(outline,outline[1:]+outline[:1]))<0:outline.reverse()
 with frame(center,R):
  n=len(outline);h=thickness*.5
  b=min(h*.65,bevel);o=sum(outline,O.copy())/n
  scale=1-b/max(1,max((q-o).length for q in outline))
  rings=[[o+(q-o)*scale-Y*h for q in outline],[q-Y*(h-b)for q in outline],[q+Y*(h-b)for q in outline],[o+(q-o)*scale+Y*h for q in outline]]if b else[[q-Y*h for q in outline],[q+Y*h for q in outline]]
  fs=[];k=(len(rings)-1)*n
  for j in range(len(rings)-1):
   for i in range(n):
    u=j*n+i;v=j*n+(i+1)%n;fs.append((v,u,u+n,v+n))
  for tri in geometry.tessellate_polygon([outline]):
   ids=[j if isinstance(j,int)else outline.index(j)for j in tri]
   a,d,f=(outline[i] for i in ids)
   if (d-a).cross(f-a).y>0:ids.reverse()
   fs.extend((tuple(ids),tuple(i+k for i in reversed(ids))))
  geo([q for row in rings for q in row],fs,m,False)
def cable(points,radius,num,m=gun,trim=steel):
 path=list(map(V,points));sweep(points,radius,m,12,3)
 for k in range(num):
  t=(k+.52)/num;delta=.32/num
  pole(cat(path,max(0,t-delta)),cat(path,min(1,t+delta)),radius*1.12,trim,n=10,edge=radius*.097)
def bladepath(points,widths,thick,m,edge=None,guide=None,steps=3):
 a=dense(list(map(V,points)),steps if micro else 1);w=dense(widths,steps if micro else 1)
 rings=[];u=X if guide is None else V(guide)
 for j,p in enumerate(a):
  R=align(a[min(len(a)-1,j+1)]-a[max(0,j-1)],u if guide is None else V(guide));u=R@X;v=R@Y
  r=max(.03,w[j]);q=thick(r)if callable(thick)else min(r,thick)
  rings.append([p+u*(r*x)+v*(q*y)for x,y in [(1,0),(.72,.6),(0,1),(-.72,.6),(-1,0),(-.72,-.6),(0,-1),(.72,-.6)]])
 stitch(rings,m,smooth=False,bands=(lambda j,k:edge if k in(0,3,4,7)else m)if edge else None)
def drip(c,r,m=ruby):
 with frame(c):
  orb((0,0,-r*.29),(r*.71,r*.46,r*.91),darkgold,16)
  orb((0,-r*.26,-r*.31),(r*.59,r*.37,r*.81),m,18)
  pole((0,-r*.22,0),(0,-r*.18,1.23*r),.51*r,m,.045*r,n=14)
  if micro:orb((-r*.21,-r*.58,-r*.06),(.111*r,.064*r,.21*r),pearl,9)
def jewel(c,r,m=ruby,R=None):
 with frame(c,R):
  pole((0,1,0),(0,-.39*r,0),1.22*r,darkgold,1.11*r,n=18)
  loop((0,-.38*r,0),r,r,.14*r,bright,(90,0,0),n=22)
  orb((0,-.33*r,0),(.91*r,.65*r,.91*r),m,16)
  if micro:orb((-.35*r,-.917*r,.31*r),(.132*r,.058*r,.198*r),pearl,9,R=(0,32,0))
def scroll(points,r=.93,m=bright):sweep(points,r,m,7,3)
def fitz(s,z):
 for a,b in zip(s,s[1:]):
  if a[0]<=z<=b[0]:
   u=(z-a[0])/(b[0]-a[0])
   return [mix(i,j,u)for i,j in zip(a,b)]
 return s[0]if z<s[0][0]else s[-1]
def wrap(rows):
 def at(t,z,pad=0):
  row=fitz(rows,z);rx,ry=row[1:3];x,y=(list(row[3:])+[0,0])[:2]
  return V((x+(rx+pad)*sin(t),y-(ry+pad)*cos(t),z))
 return at
def trimline(a,points,r,m=bright,steps=3,pad=.3):
 controls=list(map(V,points));u=dense(controls,steps if micro else 1)
 sweep([a(w.x,w.y,pad)for w in u],r,m,7,1)
def ringrow(a,z,r,m,sine=0,n=36):
 pts=[a(tau*j/n,z+sine*cos(2*tau*j/n),.2)for j in range(n)]
 sweep(pts+[pts[0]],r,m,8,1,cyclic=True)
def curl(a,mid,z,span,h,turn=1,weight=1.3,m=bright):
 M=[(-.45,-.55),(-.29,-.48),(.05,-.30),(.05,-.01),(-.20,.24),(-.14,.44),(.06,.51),(.21,.39),(.16,.28),(.035,.29)]
 pts=[(mid+x*span*turn,z+y*h)for x,y in M]
 trimline(a,pts,weight*1.46,darkgold,3,.21)
 trimline(a,pts,weight,m,3,weight*.86)
 if micro:
  sweep([a(mid+x*span*turn,z+y*h,.6)for x,y in [(-.11,.20),(-.38,.28),(-.45,.44)]],[weight*.52,weight*2.5,.055],m,7,3)
def ribs(flat):
 return lambda x,z,d=0:V((x,flat-d,z))
def stamp(a,path,r,m,pad=1,close=False):
 uv=list(map(V,path))
 if close:uv.append(uv[0])
 pts=[a(p.x,p.y,pad)for p in uv]
 sweep(pts,r,m,7,1,cyclic=close)
def xform(fn,xf=1,zf=1,x0=0,z0=0):return lambda x,z,d=0:fn(x0+x*xf,z0+z*zf,d)
def motiftube(a,xy,r,m,pad=.92,steps=3):
 p=dense([V(x)for x in xy],steps if micro else 1)
 sweep([a(x,z,pad)for x,z in p],r,m,7,1)
def engrave(a,xy,r,m=bright):
 motiftube(a,xy,r*1.44,darkgold,.3);motiftube(a,xy,r,m,.68*r+.52)
