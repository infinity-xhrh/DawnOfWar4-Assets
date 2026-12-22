import bpy,math,os,bmesh,struct,random
from mathutils import Vector,Matrix,Quaternion
from math import sin,cos,pi,sqrt,atan2,radians
from pathlib import Path
D=Path(r'E:/SteamLibrary/steamapps/common/DawnOfWar4/Trazyn')
S=bpy.context.scene
assert not list(S.objects)
S.name='SOLEMNACE | The Infinite'
S.unit_settings.system='METRIC'
C=bpy.data.collections.new('01   •   Trazyn   /   Necrodermis')
S.collection.children.link(C)
mats=[];colors=[]
def metal(name,h,m=.8,r=.33,glow=0):
 col=tuple((x/255)**2.2 for x in bytes.fromhex(h))+(1,)
 a=bpy.data.materials.new(name);mats.append(a);colors.append((*col[:3],m,r,glow));a.use_nodes=True
 a.diffuse_color=col;a.metallic=m;a.roughness=r
 tree=a.node_tree;p=tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=col;p.inputs['Metallic'].default_value=m;p.inputs['Roughness'].default_value=r
 if glow:
  p.inputs['Emission Color'].default_value=col;p.inputs['Emission Strength'].default_value=glow
 else:
  tex=tree.nodes.new('ShaderNodeTexNoise');tex.location=(-760,-160);tex.inputs['Scale'].default_value=145;tex.inputs['Detail'].default_value=3
  bump=tree.nodes.new('ShaderNodeBump');bump.location=(-330,-200);bump.inputs['Strength'].default_value=.24;bump.inputs['Distance'].default_value=.0025
  tree.links.new(tex.outputs['Fac'],bump.inputs['Height']);tree.links.new(bump.outputs['Normal'],p.inputs['Normal'])
  ramp=tree.nodes.new('ShaderNodeValToRGB');ramp.location=(-490,180);ramp.color_ramp.elements[0].color=(r*.45,)*3+(1,);ramp.color_ramp.elements[1].color=(r*1.65,)*3+(1,)
  tree.links.new(tex.outputs['Fac'],ramp.inputs['Fac']);tree.links.new(ramp.outputs['Color'],p.inputs['Roughness'])
 return len(mats)-1
black=metal('Obsidian • recess','101823',.52,.48)
iron=metal('Gunmetal','384553')
sil=metal('Polished necrodermis','b8c3c8',.84,.32)
edge=metal('Rhodium • honed edge','e6eeed',.78,.27)
gold=metal('Antique gold','d78b40',.8,.31)
glint=metal('Electrum • filigree','ffd789',.74,.27)
teal=metal('Nihilakh • turquoise lacquer','06869d',.54,.28)
rim=metal('Turquoise edge','39c3cc',.64,.26)
cloth=metal('Mantle • blue black','1a2c41',.43,.46)
scale=metal('Mantle • slate','374d62',.69,.34)
jade=metal('Blade • greenstone','105639',.7,.22)
light=metal('Gauss circuit','39fa72',.26,.23,2.4)
core=metal('Phase core','afff70',.25,.24,5.8)
bone=metal('Ancient bone','dbc79d',.45,.44)
bronze=metal('Bronze oxide','805331')
V=Vector;parts={};rig={};joint='Spine'
def part(label,origin):
 global joint
 joint=label;rig[label]=V(origin)
def geom(verts,faces,m,bev=0,smooth=False):
 k=(joint,bev,smooth)
 x,y,z=parts.setdefault(k,([],[],[]));off=len(x);x.extend(verts);y.extend([tuple(j+off for j in f) for f in faces]);z.extend([m]*len(faces))
def shell(rings,m,bev=0,smooth=False,loop=False):
 n=len(rings[0]);l=len(rings);f=[]
 for j in range(l if loop else l-1):
  for i in range(n):
   u=(i+1)%n;a=j*n;b=((j+1)%l)*n;f.append((a+i,a+u,b+u,b+i))
 if not loop:f.extend([tuple(range(n))[::-1],tuple(range(n*l-n,n*l))])
 geom([p for r in rings for p in r],f,m,bev,smooth)
def axes(d):
 d=V(d).normalized();v=V((0,1,0)) if abs(d.y)<.94 else V((1,0,0));u=v.cross(d).normalized()
 return u,d.cross(u)
def rod(a,b,r,m,r2=None,n=12,bev=.003):
 a,b=V(a),V(b);u,v=axes(b-a)
 shell([[p+(u*cos(t*2*pi/n)+v*sin(t*2*pi/n))*s for t in range(n)] for p,s in [(a,r),(b,r if r2 is None else r2)]],m,bev,True)
def wire(path,r,m,n=8,loop=False):
 path=list(map(V,path));rings=[]
 for j,p in enumerate(path):
  d=(path[(j+1)%len(path)] if loop or j<len(path)-1 else p)-(path[j-1] if loop or j else p)
  if not j:u,v=axes(d)
  else:v=d.cross(u).normalized();u=v.cross(d).normalized()
  rings.append([p+(u*cos(i*2*pi/n)+v*sin(i*2*pi/n))*r for i in range(n)])
 shell(rings,m,0,True,loop)
def ring(p,r,t,m,axis=(0,1,0),n=32):
 u,v=axes(axis);wire([V(p)+(u*cos(i*2*pi/n)+v*sin(i*2*pi/n))*r for i in range(n)],t,m,8,True)
def orb(p,r,m,n=16):
 if isinstance(r,(int,float)):r=(r,r,r)
 shell([[(p[0]+r[0]*cos(t)*cos(a),p[1]+r[1]*sin(t)*cos(a),p[2]+r[2]*sin(a)) for t in [i*2*pi/n for i in range(n)]] for a in [pi*(j/(n//2)-.5)*.995 for j in range(n//2+1)]],m,0,True)
def loft(rows,m,n=20,bev=.005,exp=1):
 def f(x):return math.copysign(abs(x)**exp,x)
 shell([[(x+w*f(cos(2*pi*i/n)),y+d*f(sin(2*pi*i/n)),z) for i in range(n)] for x,y,z,w,d in rows],m,bev,True)
def plate(out,y,depth,m,b=.006):
 shell([[(x,(y(x,z) if callable(y) else y)+d,z) for x,z in out] for d in [0,depth]],m,b)
def inset(out,y,depth,m,border,width=.009):
 plate(out,y,depth,m)
 wire([(x,(y(x,z) if callable(y) else y)-.002,z) for x,z in out],width,border,8,True)
def arc(c,r,a,b,n=20):
 return [(c[0]+r[0]*cos(t),c[1]+r[1]*sin(t)) for t in [a+(b-a)*j/n for j in range(n+1)]]
def disc(c,r,m,depth=.02):
 x,y,z=c;rod((x,y,z),(x,y+depth,z),r,m,n=24)
def seal(x,y,z,r):
 disc((x,y,z),r,black);ring((x,y-.005,z),r,.012,gold)
 ring((x,y-.008,z+r*.22),r*.42,.008,glint)
 wire([(x,y-.01,z-r*.8),(x,y-.01,z-r*.18)],.009,glint)
 for s in (-1,1):wire([(x+s*r*.65,y-.01,z-r*.05),(x+s*r*.34,y-.01,z-r*.32),(x+s*r*.34,y-.01,z-r*.63)],.006,gold)
 orb((x,y-.018,z+r*.22),r*.13,light,10)
part('Mantle',(0,.10,2.96))
# Segmented metallic burial mantle, wrapping behind the shoulders
def cape(t,z,d=0):
 k=(3.04-z)/3
 return ((.71+.43*k+d)*sin(t),.05+.27*k+(.49+.48*k+d+.037*cos(12*t))*cos(t),z+.053*cos(4*t)*(k**3))
for j in range(13):
 a=(j-6)*.303
 for i in range(10):
  z=3.05-i*.292;u=.153
  def layer(t,q,delta):return cape(t,z-q,delta)
  shell([[layer(a+t,q,d+o) for t,q,d in [(-u,0,0),(0,0,.016),(u,0,0),(u,.25,.02),(.122,.306,.025),(0,.37,.037),(-.122,.306,.025),(-u,.25,.02)]] for o in [-.042,0]],scale if (i+j)%3==1 else cloth,.009)
  wire([layer(a+t,q,d) for t,q,d in [(-u,.25,.021),(-.122,.306,.026),(0,.37,.038),(.122,.306,.026),(u,.25,.021)]],.007,gold if i==9 or j in (0,12) else iron,6)
  if j in (0,6,12):
   wire([layer(a+t,q,d) for t,q,d in [(0,.06,.032),(.068,.184,.034),(0,.273,.045),(-.068,.184,.034)]],.009,gold,6,True)
   orb(layer(a,.18,.044),.018,light if i%3==0 else glint,10)
for s in (-1,1):
 wire([cape(1.97*s,z/10,.008) for z in range(1,32)],.021,gold)
part('Spine',(0,0,1.84))
# spine
for i in range(9):
 z=1.68+i*.086
 rod((0,.04,z),(0,.04,z+.08),.155 if i%2 else .179,iron if i%2 else sil,n=16)
for s in [-1,1]:
 for j in range(3):
  wire([(s*(.06+.11*sin(t*pi)+.065*j),-.123-.075*sin(t*pi),1.73+t*.62) for t in [k/16 for k in range(17)]],.025 if j!=1 else .014, [jade,light,iron][j])
loft([(0,0,2.07,.22,.21),(0,0,2.37,.43,.3),(0,0,2.73,.47,.33),(0,0,2.92,.31,.24)],black)
# four swept enamel ribs each side, with independently curved front faces
for s in [-1,1]:
 for i in range(4):
  path=[]
  for j in range(17):
   t=j/16;a=t*1.89+.11
   x=(.49-.023*(i-1)**2)*sin(a)+.018*(1-t)
   y=-.35*cos(a)-.027+.017*i
   z=2.68-.153*i+(.242+.017*i)*sin(1.67*t)-.04*t*t
   h=(.066-.005*i)*(1-.35*t**3)
   path.append([(s*(x+d*sin(a)),y-d*cos(a),z+e*h) for e,d in [(1,0),(.8,.028),(-.69,.028),(-1,0),(-.91,-.048),(.98,-.048)]])
  shell(path,teal,.009,True)
  wire([p[1] for p in path],.008,rim)
  wire([p[2] for p in path],.008,iron)
# Collar and heraldic cartouche
for r,mat,z in [(.46,gold,2.82),(.401,glint,2.85),(.388,iron,2.89)]:
 wire([(r*sin(t),-.31*cos(t)-.025,z+.17*sin(t)**2+.14*(1-cos(t))) for t in [j*pi/24 for j in range(48)]],.024,mat,10,True)
inset([(-.125,2.75),(.125,2.75),(.109,2.49),(.046,2.28),(0,2.235),(-.059,2.28),(-.113,2.52)],-.427,.104,bronze,glint,.014)
seal(0,-.454,2.616,.09)
for i in range(3):
 a=.065-.014*i;z=2.48-.069*i;wire([(-a,-.449,z),(0,-.457,z-.045),(a,-.449,z)],.01,glint)
for s in [-1,1]:
 # Flared multi-layer pauldrons, chamfered and undercut
 orb((s*.54,0,2.69),.201,iron)
 for j in (2,1,0):
  z=2.93-.102*j
  outline=[(.344,z+.083),(.6,z+.072),(.93-.025*j,z+.173),(.984-.026*j,z-.064),(.73,z-.091),(.47,z-.174),(.377,z-.109)]
  path=[]
  for k in range(15):
   a=-1.07+2.3*k/14
   path.append([(x*s,.355*sin(a),v+.161*(cos(a)-1)-.055*(x-.38)) for x,v in outline])
  shell(path,iron if j else sil,.014)
  if j==0:
   wire(path[0],.018,iron,8,True);wire(path[0][2:6],.014,rim)
   for ix in (1,2,3):wire([p[ix] for p in path],.016,gold if ix==2 else iron)
   for x,z0 in [( .513,2.83),(.77,2.84),(.873,2.855)]:orb((s*x,-.332,z0),.021,gold,10)
   wire([(s*.735,.39*sin(t),2.93+.201*(cos(t)-1)) for t in [j/10 for j in range(-9,11)]],.017,glint)
 part('Upper'+str(s),(s*.52,0,2.65))
 rod((s*.52,0,2.65),(s*.69,-.08,2.13),.116,sil,.094)
 rod((s*.55,0,2.55),(s*.655,-.06,2.24),.147,iron,.105)
 for j in range(4):orb((s*(.59+.022*j),-.132,2.47-.068*j),(.043,.028,.033),gold if j==0 else sil,10)

 joint='Spine'
# The hood is a swept horseshoe, open at the chin
for i in range(3):
 r=.383-.039*i
 shell([[((r+d)*cos(t),y+.13*sin(t),3.137+(r+d)*sin(t)) for d,y in [(0,-.41+i*.014),(.019,-.344),(-.021,.121),(-.069,.129),(-.051,-.377+i*.014)]] for t in [-.74+j*4.62/36 for j in range(37)]],(iron,scale,black)[i],.009,True)
wire([(.346*cos(t),-.419+.13*sin(t),3.137+.346*sin(t)) for t in [-.73+j*4.6/36 for j in range(37)]],.012,sil)
orb((0,-.054,3.154),(.342,.243,.37),cloth)
for s in [-1,1]:
 for j in range(6):
  t=.13+.226*j
  wire([(s*r*cos(t),-.411+.13*sin(t),3.137+r*sin(t)) for r in [.35,.39]],.009,gold)
# Crown
inset([(-.094,3.44),(-.075,3.56),(0,3.687),(.078,3.56),(.092,3.44),(0,3.355)],-.388,.162,iron,sil,.012)
seal(0,-.405,3.514,.067)
wire([(0,-.414,3.577),(0,-.41,3.655)],.009,gold)
part('Mask',(0,-.205,3.064))
loft([(0,-.337,2.872,.088,.092),(0,-.346,3.01,.15,.12),(0,-.326,3.159,.213,.148),(0,-.312,3.309,.195,.161),(0,-.31,3.368,.13,.109),(0,-.29,3.401,.066,.064)],iron)
def fy(x,z):return -.518+.22*abs(x)+.6*(z-3.191)**2
for s in (-1,1):
 def face(path,offset,d,m,b=.004):
  plate([(x*s,z) for x,z in path],lambda x,z:fy(x,z)+offset,d,m,b)
 face([(.003,3.389),(.107,3.366),(.178,3.302),(.191,3.212),(.134,3.19),(.051,3.142),(0,3.12)],0,.083,sil)
 face([(.009,3.123),(.136,3.196),(.193,3.204),(.166,3.104),(.096,3.063),(.032,3.068)],-.001,.073,black)
 face([(.019,3.113),(.135,3.184),(.171,3.185),(.051,3.103)],-.014,.033,edge)
 orb((s*.089,-.512,3.127),(.043,.015,.022),jade)
 orb((s*.084,-.527,3.128),(.02,.012,.014),core,14)
 face([(.008,3.109),(.041,3.088),(.078,3.074),(.143,3.088),(.169,3.116),(.157,3.039),(.111,3.002),(.093,2.914),(.067,2.9),(.064,2.966),(.047,2.969),(.041,2.925),(.024,2.927),(.018,2.979),(0,2.991)],-.012,.088,sil)
 face([(.103,2.911),(.122,2.992),(.164,3.021),(.148,2.934),(.112,2.874),(.062,2.849),(.002,2.851),(.002,2.873)],.002,.067,iron)
 for k in range(3):
  x=.019+k*.032
  face([(x-.009,2.897),(x-.009,2.942-k*.008),(x+.009,2.943-k*.008),(x+.009,2.886)],.01,.036,edge)
 wire([(s*x,fy(x,z)-.006,z) for x,z in [(.085,3.35),(.061,3.235),(.022,3.17)]],.004,iron,6)
face([(-.018,3.064),(0,3.11),(.018,3.064),(.021,3.021),(0,3.033),(-.021,3.021)],-.023,.025,black)
wire([(0,-.526,3.131),(0,-.533,3.221),(0,-.512,3.32),(0,-.48,3.383)],.006,edge)

# articulated pelvic cage and the reliquary apron
part('Pelvis',(0,0,1.62))
loft([(0,0,1.47,.19,.162),(0,0,1.63,.349,.228),(0,0,1.81,.272,.168)],iron)
for s in (-1,1):
 inset([(x*s,z) for x,z in [(.08,1.734),(.286,1.868),(.439,1.769),(.383,1.595),(.174,1.536)]],-.202,.242,sil,iron,.017)
 seal(.304*s,-.233,1.724,.088)
 orb((s*.208,-.14,1.83),(.043,.079,.054),gold)
part('Apron',(0,-.29,1.61))
inset([(-.24,1.619),(.24,1.619),(.18,.386),(0,.136),(-.203,.43)],lambda x,z:-.328+.044*z,.052,bronze,gold,.014)
for s in [-1,1]:
 for j in range(6):
  z=1.57-.205*j; x=s*(.188-.006*j);y=-.343+.041*z
  inset([(x-.055,z-.063),(x-.032,z+.014),(x+.032,z+.014),(x+.055,z-.063),(x+.034,z-.171),(x-.034,z-.171)],y,.032,gold if j%2 else bronze,glint,.007)
for j in range(6):
 z=1.535-j*.207
 inset([(-.112,z-.009),(-.087,z+.063),(0,z+.108),(.087,z+.063),(.112,z-.009),(.08,z-.149),(.011,z-.247),(-.046,z-.19)],-.381-.003*j,.067,bone,gold,.009)
 wire([(0,-.39-.003*j,z+.019),(0,-.393-.003*j,z-.102),(.033,-.393-.003*j,z-.15)],.009,bronze)
seal(0,-.412,1.677,.128)
for s in (-1,1):
 Y=-.12 if s<0 else .123
 p=V((s*.28,0,1.617));q=V((s*.466,Y-.142,.861));o=V((s*.55,Y,.255))
 part('Femur'+str(s),p)
 orb(p,.151,black);rod(p,q,.128,iron,.093)
 def legpoint(t):return p.lerp(q,t)
 for a,r,mat in [(.1,.15,black),(.18,.152,gold),(.28,.16,sil),(.58,.151,iron),(.74,.124,sil)]:
  rod(legpoint(a),legpoint(a+.107),r,mat,r-.014,16)
 outline=[(.19,1.522),(.284,1.67),(.412,1.573),(.544,1.172),(.482,1.053),(.345,1.086),(.307,1.254)]
 def thigh(x,z):return Y*(1.6-z)-.206-.132*(1.63-z)
 inset([(s*x,z) for x,z in outline],thigh,.148,sil,iron,.014)
 for r,z,x in [(.061,1.433,.338),(.046,1.218,.411)]:
  y=thigh(x,z)-.021;disc((s*x,y,z),r,iron);ring((s*x,y-.003,z),r*.84,.01,edge);disc((s*x,y-.01,z),r*.39,gold)
 wire([(s*x,thigh(x,z)-.007,z) for x,z in [(.312,1.64),(.34,1.437),(.398,1.22),(.471,1.083)]],.012,iron)
 part('Tibia'+str(s),q)
 orb(q,.177,iron)
 for k in [-1,1]:rod(q+V((.12*k,0,0)),q+V((.189*k,0,0)),.116,sil,.097,16)
 loft([(q.x,q.y-.1,.725,.086,.086),(q.x,q.y-.062,.83,.188,.163),(q.x,q.y-.077,1.006,.155,.118),(q.x,q.y-.083,1.074,.095,.101)],sil,12,.009,.68)
 rod(q,o,.094,iron)
 for a in [-.083,.083]:rod(q+V((a,.035,-.058)),o+V((a,.035,0)),.045,sil,.033)
 for j in range(4):
  a=q.lerp(o,.3+.159*j);b=q.lerp(o,.446+.159*j)
  rod(a,b,.144-j*.009,iron if j%2 else scale,.11-j*.004,12)
 inset([(s*x,z) for x,z in [(.377,.734),(.552,.727),(.627,.395),(.572,.231),(.481,.316)]],lambda x,z:Y-.132-.239*(z-.24),.097,sil,iron,.012)
 part('Foot'+str(s),o)
 orb(o,.123,black)
 loft([(o.x,Y-.115,.038,.201,.305),(o.x,Y-.13,.101,.225,.322),(o.x,Y-.054,.195,.159,.227),(o.x,Y,.269,.117,.125)],iron,12,.01,.56)
 for k in [-1,0,1]:
  x=o.x+k*.134
  loft([(x,Y-.329,.025,.063,.175),(x,Y-.336,.084,.066,.165),(x,Y-.239,.163,.057,.121)],sil,8,.006,.65)
  wire([(x-.05,Y-.381,.124),(x,Y-.351,.147),(x+.05,Y-.369,.126)],.007,gold)
 joint='Tibia'+str(s)
 for j in (-1,1):
  wire([(q.x+.085*j,q.y-.205,.811),(q.x+.105*j,q.y-.202,.981),(q.x+.042*j,q.y-.19,1.037)],.009,iron)
 disc((q.x,q.y-.238,.889),.048,black)
 ring((q.x,q.y-.24,.889),.048,.008,bronze)
 disc((q.x,q.y-.244,.889),.019,jade)
# gauntlets and arms
for s in [-1,1]:
 E=V((s*.69,-.08,2.13)); H=V((1.102,-.557,2.17) if s==1 else (-.753,-.594,1.946))
 part('Forearm'+str(s),E);orb(E,.127,iron)
 for a in (-1,1):rod(E+V((a*.063,0,0)),H+V((a*.05,0,0)),.041,sil)
 for t,v,r,m in [(0,.134,.14,iron),(.148,.539,.163,sil),(.556,.694,.126,iron),(.711,.775,.119,gold),(.783,.981,.094,black)]:
  rod(E.lerp(H,t),E.lerp(H,v),r,m,r*.84,12,.008)
 if s==1:H=V((.937,-.557,2.114))
 part('Hand'+str(s),H)
 orb(H,(.116,.094,.119),iron)
 if s==1:
  for i in range(4):
   z=2.203-.056*i
   line=[(.842,-.592,z),(.884,-.646,z),(.976,-.641,z-.025),(1.025,-.581,z-.042),(1.016,-.526,z-.066)]
   for j in range(4):rod(line[j],line[j+1],.032,sil,.029,8)
   for pnt in line[1:-1]:orb(pnt,.029,iron,8)
  wire([(.82,-.523,2.061),(.84,-.535,2.186),(.909,-.582,2.246),(.99,-.598,2.212)],.039,sil)
 else:
  for i in range(4):
   x=-.829+i*.056
   line=[(x,-.63,1.981),(x,-.678,1.909),(x+.013,-.713,1.823),(x+.024,-.678,1.736+abs(2-i)*.022),(x+.037,-.632,1.725+abs(2-i)*.022)]
   for j in range(4):rod(line[j],line[j+1],.031,sil,.023,8)
   for pnt in line[1:-1]:orb(pnt,.028,iron,8)
  wire([(-.638,-.569,1.976),(-.609,-.68,1.902),(-.648,-.695,1.844)],.033,sil)
  ring((-.645,-.645,1.704),.126,.016,gold)
  seal(-.611,-.679,1.578,.075)
# Obliterator. Segmented haft, long lower ferrule, reliquary coils and bifid blade
part('Obliterator',(.937,-.557,2.114))
x=.937;y=-.557
def axis(z):return (x,y,z)
rod(axis(.092),axis(4.171),.059,iron,.061,20)
rod(axis(.032),axis(.465),.012,bronze,.073,16)
for j in range(18):
 z=.456+j*.158
 rod(axis(z),axis(z+.14),.071,gold if j%4 else bronze,.064,16)
 rod(axis(z+.142),axis(z+.152),.076,sil,.077,16)
for z in [.452,1.122,1.91,2.311,3.293,3.624,3.821]:
 rod(axis(z-.06),axis(z+.019),.088,sil,.105,12)
 rod(axis(z+.021),axis(z+.061),.107,iron,.086,12)
 ring(axis(z+.068),.078,.009,glint,(0,0,1),16)
for i in range(9):
 z=2.592+i*.069
 rod(axis(z),axis(z+.053),.114,jade,.117,16)
 ring(axis(z+.06),.104,.006,light,(0,0,1),16)
for s in (-1,1):
 wire([(x+s*(.073+.131*sin(t*pi)),y+.013,2.805+t*.709) for t in [j/18 for j in range(19)]],.035,jade)
 wire([(x+s*(.073+.131*sin(t*pi)),y-.02,2.805+t*.709) for t in [j/18 for j in range(19)]],.008,light)
 outline=[(.059,3.902),(.123,4.008),(.131,4.175),(.067,4.254),(.086,4.486),(.173,4.599),(.208,4.731),(.151,4.907),(.27,4.748),(.33,4.6),(.343,4.328),(.339,4.051),(.354,3.941),(.184,3.97)]
 inset([(x+s*a,b) for a,b in outline],y-.082,.164,jade,iron,.014)
 facet=[(.337,4.019),(.332,4.52),(.274,4.733),(.161,4.888),(.235,4.676),(.274,4.51),(.263,4.095)]
 plate([(x+s*a,b) for a,b in facet],y-.097,.021,teal,.002)
 wire([(x+s*a,y-.108,b) for a,b in [(.238,4.012),(.241,4.298),(.198,4.354),(.196,4.498),(.266,4.59),(.24,4.733)]],.009,light,8)
 for b in (4.015,4.274,4.52):
  wire([(x+s*.128,y-.104,b+.031),(x+s*.236,y-.104,b),(x+s*.343,y-.095,b)],.012,gold,8)
 rod((x+s*.11,y,4.268),(x+s*.237,y,4.268),.069,glint,.112)
for i in range(5):rod(axis(3.664+.11*i),axis(3.734+.11*i),.113-i*.007,gold,n=10)
orb(axis(4.268),.139,light,24)
orb((x,y-.105,4.268),.067,core,16)
ring(axis(4.268),.175,.018,gold)
seal(x,y-.112,3.596,.123)

nodes={}
for label,p in rig.items():
 root=bpy.data.objects.new(label,None);C.objects.link(root);root.location=p;root.empty_display_size=.075;nodes[label]=root
for (label,b,sm),(verts,faces,idx) in parts.items():
 mesh=bpy.data.meshes.new(label)
 mesh.from_pydata([V(v)-rig[label] for v in verts],[],faces)
 for m in mats:mesh.materials.append(m)
 for f,i in zip(mesh.polygons,idx):f.material_index=i;f.use_smooth=sm
 bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 for e in bm.edges:
  if e.is_manifold and e.calc_face_angle()>radians(41):e.smooth=False
 bm.to_mesh(mesh);bm.free();mesh.update()
 obj=bpy.data.objects.new(label+' • '+('Cast' if sm else 'Cut'),mesh);C.objects.link(obj);obj.parent=nodes[label]
 if b:
  mod=obj.modifiers.new('Edge grind','BEVEL');mod.width=b;mod.segments=2;mod.angle_limit=radians(38);mod.harden_normals=True
  mod=obj.modifiers.new('Surface normals','WEIGHTED_NORMAL');mod.keep_sharp=True
for k in ['Spine','Apron','Femur1','Femur-1']:
 n=nodes[k];n.parent=nodes['Pelvis'];n.location-=rig['Pelvis']
for s in ['1','-1']:
 for c,p in [('Foot','Tibia'),('Forearm','Upper')]:
  n=nodes[c+s];n.parent=nodes[p+s];n.location-=rig[p+s]
for k in ['Upper1','Upper-1','Mantle','Mask']:
 n=nodes[k];n.parent=nodes['Spine'];n.location-=rig['Spine']
for k in ['Hand1','Hand-1']:
 n=nodes[k];n.parent=nodes[k.replace('Hand','Forearm')];n.location-=rig[n.parent.name]
nodes['Obliterator'].parent=nodes['Hand1'];nodes['Obliterator'].location=(0,0,0)
nodes['Hand1'].location+=V((.165,0,.056))
nodes['Hand1'].rotation_euler.y=radians(5)
nodes['Mask'].scale=(.91,.99,.972)
nodes['Mask'].location.z-=.012
nodes['Mask'].rotation_euler.z=radians(4)
for s in ('1','-1'):
 n=nodes['Tibia'+s];n.parent=nodes['Femur'+s];n.location-=rig[n.parent.name]
bpy.context.view_layer.update()
stage=bpy.data.collections.new('02   •   The Vault    /    studio')
S.collection.children.link(stage)
def point(o,p):o.rotation_euler=(V(p)-o.location).to_track_quat('-Z','Y').to_euler()
def lamp(name,loc,tint,energy,size,target=(0,0,2.05)):
 l=bpy.data.lights.new(name,'AREA');l.energy=energy;l.color=tint;l.shape='DISK';l.size=size
 o=bpy.data.objects.new(name,l);stage.objects.link(o);o.location=loc;point(o,target)
lamp('Key',(-3.8,-4.9,6.1),(1,.865,.74),630,4)
lamp('Silver rim',(2.8,2.4,4.8),(.23,.83,1),950,3)
lamp('Silk',(3.9,-3.2,2.7),(.54,.77,1),225,2.6)
lamp('Rim',(-3,1.7,3.4),(.47,1,.75),540,1.8)
lamp('Mask',(-.4,-2,3.41),(1,.89,.74),24,1.3,(0,-.2,3.21))
lamp('Emerald',(1.18,-.79,4.25),(.1,1,.25),6,.41,(1,-.3,4.2))
S.world=bpy.data.worlds.new('Archive');S.world.use_nodes=True;S.world.node_tree.nodes['Background'].inputs[0].default_value=(.07,.094,.135,1)
def stone(name,r,z,h,mat):
 bpy.ops.mesh.primitive_cylinder_add(vertices=128,radius=r,depth=h,location=(0,0,z))
 o=bpy.context.object;o.name=name
 for c in list(o.users_collection):c.objects.unlink(o)
 stage.objects.link(o);o.data.materials.append(mats[mat]);b=o.modifiers.new('Radius','BEVEL');b.width=.012;b.segments=3
stone('Vault floor',100,-.235,.08,black)
stone('Socle',1.49,-.098,.198,iron);stone('Inlay',1.492,-.058,.016,gold);stone('Dias',1.458,.004,.034,black)
for i in range(2):
 bpy.ops.mesh.primitive_torus_add(major_radius=1.23+.111*i,minor_radius=.0045,major_segments=128,minor_segments=6,location=(0,0,.021))
 o=bpy.context.object;o.data.materials.append(mats[gold if i else light])
 for c in list(o.users_collection):c.objects.unlink(o)
 stage.objects.link(o)
cam=bpy.data.cameras.new('Display');cam.type='ORTHO';cam.ortho_scale=5.51
o=bpy.data.objects.new('Plate I   /   The Infinite',cam);stage.objects.link(o);o.location=(4.62,-12,4.64);point(o,(.235,0,2.379));S.camera=o
S.render.engine='CYCLES';S.cycles.samples=16;S.cycles.use_denoising=True;S.cycles.max_bounces=5
S.render.resolution_x=1376;S.render.resolution_y=1800;S.render.resolution_percentage=100;S.render.filepath=str(D/'Trazyn.png')
S.view_settings.view_transform='AgX';S.view_settings.look='AgX - Medium High Contrast'
for area in bpy.context.screen.areas:
 if area.type=='VIEW_3D':
  sp=area.spaces.active;sp.region_3d.view_perspective='CAMERA';sp.overlay.show_overlays=False;sp.shading.color_type='MATERIAL';sp.shading.light='STUDIO';sp.shading.studio_light='paint.sl';sp.shading.show_cavity=True
bpy.context.preferences.filepaths.save_version=0
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(D/'Trazyn.blend'))
result={'mesh_objects':len(parts),'sections':list(rig),'polygons':sum(len(a[1]) for a in parts.values())}
