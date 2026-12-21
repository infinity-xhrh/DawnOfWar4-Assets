# Local axes X axle, +Y muzzle, Z up. All measurements in simulation units.
random.seed(109)
gold,iron,steel,red,copper,coal,teal,bone,arc=range(9)
batches={}
def shape(key,name,cen,rot,pig,edge=0):
 bm=bmesh.new()
 return bm
def build(b,key,name,center,rot,pig,edge):
 b.normal_update()
 if edge:
  bmesh.ops.bevel(b,geom=b.edges[:],offset=edge,segments=1,affect='EDGES',clamp_overlap=True)
 b.normal_update()
 uv=b.loops.layers.uv.new('UVMap')
 for face in b.faces:
  i=max(range(3),key=lambda i:abs(face.normal[i]))
  proj=[j for j in range(3) if j!=i]
  tile=2 if edge and pig==gold and len(face.verts)==3 else pig%8
  base=(tile%4*.25+.125,.375-tile//4*.25)
  du=random.uniform(-.022,.022);dv=random.uniform(-.022,.022)
  ext=max(abs(l.vert.co[j]) for l in face.loops for j in proj)
  r=min(.21,.095/max(.001,ext))
  for l in face.loops:l[uv].uv=(base[0]+du+l.vert.co[proj[0]]*r,base[1]+dv+l.vert.co[proj[1]]*r)
 b.transform(Matrix.Translation(center)@rot.to_matrix().to_4x4())
 me=bpy.data.meshes.new(name);b.to_mesh(me);b.free();me.update()
 o=bpy.data.objects.new(name,me);sc.collection.objects.link(o)
 return insert(key,o,2 if pig==arc else 1)
Q=Quaternion
def box(name,p,d,pig=iron,e=.02,q=None,key='Hull'):
 b=bmesh.new();bmesh.ops.create_cube(b,size=1)
 bmesh.ops.scale(b,vec=d,verts=b.verts[:])
 return build(b,key,name,p,q or Q(),pig,e)
def tube(name,a,end,r,pig=steel,r2=None,N=12,key='Hull',e=0):
 a=Vector(a);d=Vector(end)-a;b=bmesh.new()
 bmesh.ops.create_cone(b,cap_ends=True,cap_tris=False,segments=N,radius1=r,radius2=r if r2==None else r2,depth=d.length)
 return build(b,key,name,a+d*.5,d.to_track_quat('Z','Y'),pig,e)
def rod(name,a,b,r,pig,key='Hull'):
 a,b=Vector(a),Vector(b)
 box(name,(a+b)*.5,(r,r,(a-b).length),pig,r*.1,(b-a).to_track_quat('Z','Y'),key)
def wire(name,p,r,pig,key='Hull'):
 pts=list(map(Vector,p));b=bmesh.new();last=None
 for i,c in enumerate(pts):
  f=(pts[min(i+1,len(p)-1)]-pts[max(0,i-1)]).normalized()
  u=f.cross(Vector((1,0,0))).normalized();v=f.cross(u)
  ring=[b.verts.new(c+(u*cos(t*pi/4)+v*sin(t*pi/4))*r) for t in range(8)]
  if last:
   for j in range(8):b.faces.new((last[j-1],last[j],ring[j],ring[j-1])).smooth=True
  last=ring
 build(b,key,name,(0,0,0),Q(),pig,0)
def plate(name,x,profile,t,pig,key='Hull',e=.014):
 b=bmesh.new()
 a,c=[[b.verts.new((x+s*t*.5,y,z)) for y,z in profile] for s in [-1,1]]
 b.faces.new(a);b.faces.new(c[::-1])
 for j in range(len(a)):b.faces.new((a[j-1],a[j],c[j],c[j-1]))
 bmesh.ops.recalc_face_normals(b,faces=b.faces[:])
 return build(b,key,name,(0,0,0),Q(),pig,e)
# The second, driven axle is behind the breech, with two side rails and a reduction box.
box("Gearcase",(0,-.66,.852),(1.89,3.27,.84),iron,.09)
box("Fuel sump",(0,-1.82,.77),(1.72,1.01,.65),gold,.075)
for z in np.arange(.60,1.19,.133):
 box("Radiator louvre",(0,-2.365,z),(1.385,.105,.058),steel,.009,Q((1,0,0),.32))
box('Rear crossmember',(0,-2.37,.387),(3.14,.22,.23),iron,.032)
for s in (-1,1):
 box('Box rail',(.968*s,-.578,.66),(.24,3.99,.31),iron,.03)
 box("Rear light guard",(1.12*s,-2.347,.97),(.49,.16,.32),steel,.025)
 box("Red lens",(1.12*s,-2.44,.97),(.36,.05,.214),red,.021)
 box("Side armour",(1.22*s,-.18,1.11),(.28,1.56,.72),gold,.052)
 for z in [.89,1.35]:
  for y in [-.66,.33]:
   tube("Frame rivet",(1.34*s,y,z),(1.42*s,y,z),.055,steel,N=6)
 for j in range(4):
  box("Intake",(1.372*s,-.478+j*.201,1.15),(.065,.102,.36),coal,.009,Q((1,0,0),-.23))
 rod("Linkage",(s*1.36,-.91,.644),(s*1.36,.57,.51),.114,steel)
for key,(x,y,z) in list(pivots.items())[2:]:
 s=1 if x>0 else -1
 tube("Axle",(0,y,z),(x,y,z),.238,steel,N=12)
 t=x+s*z*.45
 def hub(offset,r,d,pig,n=16):
  tube('Hub',(t+s*offset,y,z),(t+s*(offset+d),y,z),r*z,pig,N=n,key=key,e=.009)
 hub(-.12,.621,.149,iron);hub(.024,.469,.037,steel);hub(.058,.307,.049,iron,10);hub(.09,.191,.085,steel,8)
 for j in range(16):
  ang=j*2*pi/16
  def at(u,r):return (u,y+sin(ang)*r*z,z+cos(ang)*r*z)
  box("Traction shoe",at(x, .958),(.824*z,.177*z,.125*z),coal if j%4 else iron,.015,Q((1,0,0),-ang),key)
  box("Lug",at(t,.775),(.095,.173*z,.28*z),iron if j%4 else steel,.017,Q((1,0,0),-ang),key)
  if j%2==0:
   tube("Lug nut",at(t+s*.036,.773),at(t+s*.078,.773),.043,steel,N=6,key=key)
   tube("Hub bolt",at(t+s*.059,.395),at(t+s*.097,.395),.041,iron,N=6,key=key)
# Deck, footplate, engine cooling, exhaust and hand rail.
for s in [-1,1]:
 box("Mudguard",(s*1.72,-1.55,1.635),(1.019,1.80,.139),gold,.026)
 for y,ang in [(-2.48,.51),(-.56,-.45)]:
  box('Lip',(s*1.72,y,1.553),(1.03,.37,.108),gold,.019,Q((1,0,0),ang))
 plate("Fender skirt",s*2.195,[(-2.63,1.45),(-2.44,1.72),(-.68,1.72),(-.384,1.45),(-.65,1.29),(-1.18,1.47),(-1.94,1.47),(-2.42,1.26)],.086,gold)
 for j in range(10):
  for k in range(2):
   if (j+k)%2==0:box("Chequer",(s*2.243,-2.138+j*.136,1.519+k*.119),(.014,.133,.114),coal,0)
 for y in [-.65,-2.43]:tube("Bolt",(s*2.21,y,1.468),(s*2.272,y,1.468),.061,steel,N=6)
 tube("Exhaust",(s*1.042,-2.186,1),(s*1.042,-2.328,2.26),.124,iron,N=12)
 tube("Exhaust rim",(s*1.042,-2.328,2.2),(s*1.042,-2.352,2.41),.159,copper,N=12,e=.014)
 tube("Soot",(s*1.042,-2.352,2.40),(s*1.042,-2.352,2.416),.108,coal)
 for z in [1.23,1.37,1.51,1.65,1.79,1.93]:
  y=-2.186-(z-1)*.113
  tube("Heat fin",(s*1.042,y,z),(s*1.042,y-.006,z+.061),.161,steel)
box("Operator platform",(1.52,-1.435,1.78),(1.34,1.62,.13),iron,.024)
for j in range(13):box('Deck tread',(1.58,-2.146+.118*j,1.844),(1.155,.044,.028),steel,0)
for y in [-2.14,-.785]:tube("Grab bar",(2.139,y,1.74),(2.139,y,2.421),.043,steel)
tube("Grab bar",(2.139,-2.14,2.421),(2.139,-.785,2.421),.043,red)
tube("Lever",(1.95,-1.186,1.85),(2.018,-1.149,2.53),.046,iron)
tube("Lever grip",(1.924,-1.149,2.53),(2.105,-1.149,2.53),.073,red)
# Riveted brass power regulator, induction coil and a splayed pair of jaws.
tube('Insulator',(-.13,.094,3.21),(-.13,.094,3.982),.116,iron,N=12,key='Kannon')
for j in range(4):tube('Insulator rib',(-.13,.094,3.57+.088*j),(-.13,.094,3.612+.088*j),.184,copper,N=14,key='Kannon')
b=bmesh.new();bmesh.ops.create_uvsphere(b,u_segments=14,v_segments=9,radius=.183)
build(b,'Kannon','Copper terminal',(-.13,.094,4.057),Q(),copper,0)
k='Kannon'
def muzzle(y,h,r,col,r2=None):
 tube("Emitter",(0,y,3.015),(0,y+h,3.015),r,col,r2,N=16,key=k,e=min(.009,h*.15,r*.10))
muzzle(3.507,.378,.236,iron);muzzle(3.821,.336,.143,copper,.077)
muzzle(4.104,.131,.089,steel,.057);muzzle(4.223,.044,.043,arc)
for j in range(6):
 y=2.059+j*.112
 tube('Induction coil',(0,y,2.729+(y-2.059)*.21),(0,y+.057,2.741+(y-2.059)*.21),.398-(j%2)*.022,arc if j%2==0 else copper,N=20,key=k)
for i in [-1,1]:
 def path(y,z):return (y,3.015+z*i)
 profile=[path(y,z) for y,z in [(3.12,.19),(3.523,.245),(3.95,.682),(4.391,.64),(4.229,.42),(4.204,.563),(4.02,.44),(3.797,.284),(3.505,.112),(3.174,.068)]]
 plate('Fork',0,profile,.214,gold,k)
 for y,dy in [(3.47,.244),(3.958,.585)]:
  z=3.015+dy*i
  tube('Jaw pin',(-.168,y,z),(.168,y,z),.097,iron,N=10,key=k)
  tube('Cap',(-.188,y,z),(.188,y,z),.06,steel,N=6,key=k)
 for s in [-1,1]:
  pts=[(s*.19,2.624,3.015+.18*i),(s*.292,2.72,3.015+.5*i),(s*.307,2.823,3.015+.605*i),(s*.317,3.053,3.015+.632*i),(s*.293,3.25,3.015+.534*i),(s*.129,3.505,3.015+.248*i)]
  wire("Power line",pts,.039,red,k)



