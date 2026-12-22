"""Cast metal emblems, feathered pectorals, seals and stone relics."""
from core import *
def skull(p,R=None,k=1,m=ivory,empty=ink,teeth=True):
 with frame(p,R,k):
  orb((0,.47,2.7),(8.35,7.37,8.22),m,17)
  orb((0,-2.8,-1),(7.17,5.03,5.17),m,17)
  profile([(-8.2,4.14,3.22,0,-4.79),(-6,4.67,3.77,0,-4.75),(-2.65,4.59,4.32,0,-3.7)],m,n=16,k=2.96)
  for s in (-1,1):
   orb((s*3.74,-6.66,1.2),(2.83,1.23,2.53),empty,14,R=(0,-18*s,0))
   sweep([(s*1.08,-7.,2.69),(s*4.16,-7.,3.84),(s*6.83,-5.09,4.31)],[1.22,1.43,.53],m,8,3)
   orb((s*5.79,-5.35,-1.53),(1.99,1.73,1.48),m,12)
   pole((s*.84,-8.27,-3.99),(0,-8.26,-.29),.88,empty,.06,8)
   if teeth:
    for j in range(3):
     t=j/3;cube((s*(.71+1.37*j),-8.1+t*t*1.49,-7.43+.46*t),(1.24,1.37,2.92-.41*j),m,.21)
  if micro:sweep([(-2.5,-5.09,8.26),(-.52,-5.74,7.83),(-.35,-6.14,6.74),(1.14,-6.4,5.76)],[.09,.261,.23,.02],darkgold,5,1)
def relief_wings(p,k=1,R=None,body='bird',m=gold,hi=bright,fold=.0):
 with frame(p,R,k):
  for s in (-1,1):
   with frame((s*3,0,0),(0,0,s*fold)):
    seq=[(s*u,v)for u,v in [(1,3),(6,8),(25,9),(39,15),(38,9),(29,-4),(15,-9),(2,-5)]]
    panel(seq,darkgold,3.84,bevel=.78)
    for j in range(7):
     x=40-3.58*j;z=14.97-3.26*j-.1*j*j
     p0=V((s*(3+j*.49),-1.63,6.55-j*1.86))
     p1=V((s*(x*.65),-2.17,5.-j*2.26))
     tip=V((s*x,-1.1,z))
     bladepath([p0,p1,tip],[2.47,2.58,.09],1.54,m,hi,Z)
     if micro:sweep([p0-Y,p1-Y*1.45,tip],[.66,.45,.05],hi,5,3)
    for j in range(5):
     x=24-2.19*j;z=7.41-j*2.29
     bladepath([(s*2,-3.7,5.15-j*2.41),(s*10,-3.82,5.2-j*2.4),(s*x,-3,z)],[.56,2.47,.09],1.65,hi,m,Z)
    sweep([(s*2,-3,5),(s*9,-3.7,9),(s*25,-2,8.5),(s*39,-1,14.6)],[2.2,2.15,1.27,.22],hi,8,3)
  if body=='skull':skull((0,-4.5,1.86),k=1.02,m=hi,empty=darkgold)
  elif body=='gem':drip((0,-6,0),11,ruby)
  elif body=='drop':drip((0,-6,0),10,gold)
  else:
   for s in (-1,1):
    bladepath([(0,-2,-1),(s*5.4,-3,-5),(s*10,-3,-10.1)],[.59,2.65,.13],1.75,m,hi)
    orb((s*3,-5,5.33),(4.25,3.4,5.22),m,16)
    pole((s*4.65,-5.68,7.5),(s*10.6,-6,5.17),2.47,hi,.2,8)
    orb((s*3.7,-8.27,7.21),.65,darkgold,9)
   orb((0,-4,-.75),(5.1,4.04,7.8),m,14)
   for j in range(-2,3):
    bladepath([(j*1.4,-4,-2),(j*2,-4.6,-8),(j*3.18,-4.86,-15+abs(j))],[.71,1.81,.116],1,m,hi)
   jewel((0,-7.56,-.12),2.36,ruby)
def omega(p,k=1,R=None,m=ivory,edge=darkgold):
 with frame(p,R,k):
  outline=[(-15,15),(-5,15),(-5,10),(-8,9),(-8,2),(-7,-4),(-4,-7),(0,-8),(4,-7),(7,-4),(8,2),(8,9),(5,10),(5,15),(15,15),(15,10),(13,10),(13,1),(12,-5),(9,-10),(5,-12),(0,-13),(-5,-12),(-9,-10),(-12,-5),(-13,1),(-13,10),(-15,10)]
  panel([(x*1.122,z*1.102)for x,z in outline],edge,2.9,bevel=.38)
  panel(outline,m,2.84,(0,-1.04,0),bevel=.37)
def streak(p,k=1,R=None,m=red,hi=bright):
 with frame(p,R,k):
  route=[(-.36,19),(13.16,19),(2.5,5.1),(9.3,5.1),(-13.66,-20.3),(-5.4,-3.8),(-12.4,-3.8)]
  panel([(x*1.2,z*1.13)for x,z in route],hi,2.6,bevel=.3)
  panel(route,m,2.2,(0,-1.13,0),bevel=.42)
def wreath(p,r,angle=0,m=gold,hi=bright):
 with frame(p,(0,angle,0),r/24):
  for s in (-1,1):
   def c(t):return V((s*sin(t)*23.22,-1.,-cos(t)*23.22))
   path=[c(v)for v in np.linspace(.02,2.55,15)]
   sweep(path,1.11,darkgold,7,2)
   for j in range(10):
    a=.067+j*.225;e=c(a);t=c(a+.365)
    for k in (-1,1):
     d=t+V((k*s*sin(a+.24)*4.7,-.57,-k*cos(a+.24)*4.7))
     bladepath([e,mix(e,d,.49)-Y*.63,d],[.56,2.01,.06],1.14,m,hi,steps=2)
def romannumeral(p,k=1,R=None,m=ivory,letters='XIII'):
 with frame(p,R,k):
  x=-sum(6 if a=='I'else 10 for a in letters)/2
  for char in letters:
   w=6 if char=='I'else 10;x+=w*.5
   for j in ([-1,1]if char=='X'else[0]):pole((x+3*j,0,6),(x-3*j,0,-6),.86,m,n=7)
   for t in (-6.16,6.16):cube((x,0,t),(w-1,.94,1.04),m,.178)
   x+=w*.5
def relic(p,k=1,R=None,length=46,roll=1):
 with frame(p,R,k):
  for j in range(2):
   r=[(0,0,0),(-1+j*6,.75,-9),(-3+j*7,-4,-16),(-1+j*10,-1,-24),(3+j*10,2,-31),(4+j*11,1,-38),(4+j*12,-2,-44)]
   q=[V((x*roll,y+j*1.89,z*length/44*(1-.19*j)))for x,y,z in r]
   route=dense(q,3 if micro else 1)
   rings=[]
   for i,co in enumerate(route):
    sx=6.9-1.94*j;v=X*sx+Z*sin(i/4)*2;d=Y*.56
    rings.append([co-v-d,co-v+d,co+v+d,co+v-d])
   stitch(rings,page,bands=lambda u,v:page if v in(1,3)else ochre)
   if micro:
    for n in range(8):
     e=cat(q,.216+n*.091)-Y*.75
     sweep([e-X*(4.55-1.45*j),e+Z*rand(-.53,.53),e+X*rand(.72,4.36-1*j)],.29,leather,5,1)
  for j in range(8):
   t=tau*j/8;orb((6*cos(t),-1,6*sin(t)),(3.1,2.26,2.82),seal,9)
  pole((0,1,0),(0,-4.1,0),7.4,seal,n=16,edge=.7)
  loop((0,-4.5,0),6.45,6.45,1.35,red,(90,0,0),n=25)
  skull((0,-4.71,0),k=.407,m=velight,empty=wine,teeth=False)
def scrollplate(p,k,angle=0,txt='G'):
 with frame(p,(0,angle,0),k):
  path=[]
  def to(t):return V(((t-.5)*44,10*(t-.5)**2,2.8*cos((t-.5)*4.6)))
  for t in np.linspace(0,1,19):
   v=to(t);path.append([v-Z*4.8-Y,v-Z*4.8+Y,v+Z*4.8+Y,v+Z*4.8-Y])
  stitch(path,page)
  for s in (-1,1):sweep([to(t)+Z*4.6*s-Y for t in np.linspace(0,1,15)],.51,bright,6,1)
  # Raised, curved capitals. Coordinates as centreline strokes in the vellum surface.
  glyph={
   'A':['00 24 40','12 32'],'C':['44 14 03 01 10 40'],'E':['44 04 00 40','02 32'],
   'G':['44 14 03 01 10 40 42 22'],'I':['04 44','24 20','00 40'],'L':['04 00 40'],
   'M':['00 04 22 44 40'],'R':['00 04 34 43 32 02','22 40'],
   'T':['04 44','24 20'],'U':['04 01 10 30 41 44'],'V':['04 20 44'],'X':['04 40','00 44']}
  word=txt if txt in ('ULTRAMAR','MACRAGGE','XIII') else 'XIII'
  if word:
   for i,ch in enumerate(word):
    for stroke in glyph[ch]:
     q=[]
     for x,z in stroke.split():
      t=.5+((i+.5-len(word)*.5)*4.85+(int(x)-2)*.825)/44.
      q.append(to(t)-Y*1.38+Z*((int(z)-2)*1.27))
     sweep(q,.359 if micro else (.433 if len(word)>4 else .49),carbon,7,1)
  for t in (.025,.975):orb(to(t)-Y*1.18,1.02,bright,8)
def furpath(pts,r,m=stone,light=ivory,seed=1):
 rng=random.Random(seed);seq=list(map(V,pts));n=max(3,int(sum((x-y).length for x,y in zip(seq,seq[1:]))/(r*.56)))
 sweep(seq,r*.848,m,10,3)
 for j in range(n):
  t=(j+.16)/n;p=cat(seq,t)
  tangent=(cat(seq,min(1,t+.04))-cat(seq,max(0,t-.04))).normalized();M=align(tangent)
  for i in range(6 if micro else 4):
   a=i*2.4+t*16;u=M@V((cos(a),sin(a),0))
   start=p+u*r*.48
   d=(u*rng.uniform(.48,1.13)-Z*rng.uniform(.54,1.33)+tangent*rng.uniform(.2,.62))*r
   tip=start+d
   bladepath([start,(tip+start)*.5+u*r*.23,tip],[r*.36,r*.39,.046],r*.29,light if rng.random()>.61 else m,guide=Y,steps=2 if micro else 1)
def tassel(p,k=1,R=None,m=teal):
 with frame(p,R,k):
  jewel((0,0,0),4.87,ruby)
  band((0,.5,-7),5.3,5.19,bright)
  for i in range(14):
   t=tau*i/14
   sweep([(cos(t)*3,sin(t)*3,-9),(cos(t)*5+2,sin(t)*5,-17),(cos(t)*5.81+6,sin(t)*5.81,-25),(cos(t)*7.9+7.2,sin(t)*7.6,-31-rand(0,3))],[1.24,1.85,2.26,.94],m if i%4 else deepteal,6,2)
def teethplate(p,r,R=None,n=11):
 with frame(p,R):
  pole((0,3,0),(0,-3,0),r,darkgold,n=22,edge=.7)
  loop((0,-3,0),r*.95,r*.95,.108*r,bright,(90,0,0),n=28)
  loop((0,-3.35,0),r*.49,r*.49,.087*r,gold,(90,0,0),n=25)
  for i in range(n):
   t=tau*i/n;cube((sin(t)*r*.73,-3.,cos(t)*r*.73),(.172*r,r*.198,r*.38),bright,.54,(0,360*i/n,0))
  jewel((0,-3.8,0),.36*r,steel)
