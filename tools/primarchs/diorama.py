"""Separate display bases. Hand-placed support stones, debris and architecture."""
from core import *
from ornament import *
from weapons import plume
from functools import lru_cache
lichen=make('Scenery | Moss','6B7243',.022,.847,grain=.31)
straw=make('Scenery | Straw','C6A068',.01,.758)
olive=make('Scenery | Olive','9C854C',.024,.832)
jade=make('Scenery | Serpentine stone','3B696B',.2,.581,grain=.41,domain=2)
jade_dark=make('Scenery | Deep jade','244246',.2,.674,grain=.5,domain=2)
chalk=make('Scenery | Pale marble','C5BCA9',.116,.63,grain=.32)
copperplate=make('Scenery | Fire-worn copper','834B32',.42,.551,grain=.39)
@lru_cache(None)
def ico(level):
 bm=bmesh.new();bmesh.ops.create_icosphere(bm,subdivisions=level,radius=1.)
 bm.verts.ensure_lookup_table();bm.verts.index_update()
 p=[v.co.copy() for v in bm.verts];fs=[tuple(v.index for v in f.verts) for f in bm.faces];bm.free()
 return p,fs
def crag(p,sc,m,level=1,R=None,irreg=.18):
 pts,fs=ico(level if micro else 1)
 if R is None:R=(rand(-12,12),rand(-12,12),rand(0,360))
 M=rot(R);v=V(p)
 verts=[v+M@V((x*sc[0],y*sc[1],z*sc[2]))*rand(1-irreg,1+irreg)for x,y,z in pts]
 geo(verts,fs,m,False)
def tuft(p,sz,col=olive):
 with frame(p,None,sz):
  for j in range(28 if micro else 7):
   a=rand(0,tau);v=V((cos(a),sin(a),0));l=rand(5.5,20.1)
   start=v*rand(.1,4);end=start+v*rand(2,16)+Z*l
   bladepath([start,mix(start,end,.46)+Z*2,end],[.68,.891,.06],.22,col if j%3 else straw,steps=1)
def disk(code,r):
 g.kind='Base'
 with piece('Turned rim and gravel',O,rate=.176):
  profile([(0,r-4,r-4),(1.3,r-.83,r-.83),(3.5,r,r),(7,r,r),(33,r-6.7,r-6.7),(38,r-9.3,r-9.3),(40,r-12,r-12)],obsidian,n=128)
  for z,k,rad,m in [(4.7,.5,1.34,bras),(8.5,1.,.86,darkgold),(32,6.75,1.41,bras),(36.4,8.6,.92,bright)]:
   loop((0,0,z),r-k,r-k,rad,m,n=132)
  band((0,0,40),r-10.75,7.3,terra,n=128,b=2)
  for j in range(19):
   t=tau*j/19;d=r*.59*sqrt(rand(.45,1.72))
   crag((d*sin(t),d*cos(t),43),(rand(38,68),rand(34,59),rand(8,23)),random.choice([rock,ash,terra,stone]),2,(0,0,rand(0,360)))
  for i in range(424 if micro else 81):
   r0=rand(2.14,11)**1.14;dist=sqrt(rand(0,1))*(r-16-r0);t=rand(0,tau)
   m=random.choice([rock,ash,stone,terra,stone,terra,ash])
   crag((sin(t)*dist,cos(t)*dist,42),(r0*1.12,r0*.88,r0*rand(.41,.94)),m)
  for i in range(18 if micro else 4):
   t=rand(0,tau);d=rand(.49*r,r-33)
   tuft((d*sin(t),d*cos(t),43),rand(.42,1.28))
def slab(pos,size,m,R=None,rough=1):
 with frame(pos,R):
  x,y,z=[a/2 for a in size]
  w=[(-.87,-.99),(.66,-1.),(.941,-.79),(1.,.52),(.83,.964),(-.65,1),(-1,.87),(-.95,-.76)]
  rows=[]
  for u,s in [(-1,.89),(-.74,1.),(.66,1.),(1,.89)]:
   rows.append([(x*a*s+rand(-4,4)*rough,y*b*s+rand(-4,4)*rough,z*u+rand(-2,2)*rough)for a,b in w])
  stitch(rows,m,smooth=False)
def firebowl(pos,scale=1):
 with frame(pos,None,scale):
  pole(O,(0,0,88),7.9,gun,6.2,14)
  for z in (5,11,64,69,83,89):band((0,0,z),10.,4,darkgold if z%2 else gold,n=14)
  band((0,0,91),15.6,7.5,gold,n=14,b=1.74)
  for j in range(6):
   t=tau*j/6;d=V((cos(t),sin(t),0))
   sweep([d*11+Z*92,d*16+Z*109,d*17+Z*131,d*15+Z*135],2.06,gun,8,2)
  loop((0,0,128),17,17,2.74,darkgold,n=20)
  plume([(0,0,91),(-.5,0,115),(7,2,141),(34,4,170),(48,8,177),(68,8,204)],[8,13,9.67,8.13,4.57,.19],True)
  plume([(-6,-4,99),(-3,-7,122),(1,-6,140),(9,-4,157)],[4,8,6,.14])
  skull((0,-7,52),(.0,.0,8),1.56,ivory)
  for side in (-1,1):
   for z in [43,53,60]:pole((side*8,0,z),(side*23,0,z+13),2.83,gun,.12,9)
def eagle_stone():
 # Ruined marble aquila fragment under Guilliman's lifted sabaton.
 with frame((-152,-21,95),(2,5,-6)):
  silhouette=[(-116,-10),(-111,13),(-100,28),(-81,39),(-45,49),(14,62),(66,55),(101,29),(81,9),(45,5),(26,-34),(-9,-45),(-54,-27),(-84,-5),(-100,0)]
  panel(silhouette,ceram,105,bevel=8.)
  for sy in (-1,1):
   with frame((0,sy*52,0),(0,0,0 if sy<0 else 180)):
    s=1 if sy<0 else -1
    def L(points,m,w):sweep([(s*x,-1,z)for x,z in points],w,m,8,3)
    L([(-101,24),(-83,32),(-65,33),(-41,27),(-8,20),(22,23)],ash,3.24)
    L([(-101,28),(-85,36),(-65,37),(-43,31),(-8,24),(22,27)],stone,2.66)
    L([(-82,36),(-79,15),(-71,-4),(-63,-20)],ash,2.57)
    orb((-52*s,-1,16),(8.91,4.13,7.24),ash,13)
    orb((-52*s,-4,17),(5.2,2.,4.31),stone,12)
    for j in range(3):
     L([(-36+17*j,18),(-20+18*j,8),(8+22*j,-2),(30+21*j,1)],stone,2.01)
    L([(-20,-30),(-25,-19),(-19,-13),(-33,-7),(-28,4),(-34,11)],rock,1.28)
  for i in range(13):
   p=(rand(-56,49),rand(-56,57),rand(-42,-21))
   crag(p,(rand(11,32),rand(13,33),rand(12,28)),random.choice([ash,rock,ceram,stone]),2)
def baseG():
 disk('G',298)
 with piece('Aquila steps',rate=.22):
  slab((122,36,77),(152,163,65),rock,(4,-1,-9))
  slab((135,0,114),(124,126,39),stone,(2,-1,8))
  eagle_stone()
  slab((-156,-20,146),(90,65,23),ceram,(0,8,-23),.33)
  slab((-180,-43,146),(76,53,24),ceram,(1,8,-23),.31)
  for j in range(32):
   t=tau*j/32;a=rand(61,196)
   crag((a*sin(t),a*cos(t),59),(rand(19,55),rand(18,49),rand(20,48)),random.choice([ash,rock,stone]),2)
  firebowl((201,54,61),1.03)
  skull((207,18,64),(21,-16,38),2.2,ivory)
  skull((-34,-152,56),(10,22,-16),1.87,ivory)
  for xy in [(-161,-129),(-131,-137),(107,-170),(142,-140),(201,-64),(-175,91)]:
   tuft((*xy,45),rand(1.04,1.42))
 with piece('Traitor helm · buried trophies',(47,-192,64),(16,-12,12),rate=.314):
  orb(O,(31,27,29),gun,23)
  cube((0,-17,-6),(37,31,30),carbon,5.29)
  for side in (-1,1):
   pole((side*19,-6,1.2),(side*33,-6,1.2),14,bronze,11,15,1.67)
   sweep([(0,-31,4),(side*12,-28,8),(side*23,-19,14)],4.,darkgold,9,2)
   sweep([(side*5,-32,2),(side*13,-29,4),(side*20,-26,7)],[2.,2.,.216],red,8,2)
   cable([(side*10,-26,-9),(side*26,-29,-14),(side*46,-11,-8),(side*45,14,6)],4.62,8)
   spike=side*1.
   sweep([(side*18,-6,17),(side*36,1,23),(side*37,9,37),(side*30,18,47)],[7.6,6.15,3.14,.22],ivory,10,4)
  for i in range(-2,3):pole((4*i,-33,-16),(4*i,-34,-4),1.17,steel,n=9)
  pole((0,0,20),(0,0,49),7.45,darkgold,1.1,12)
 g.kind='Figure'
def baseS():
 disk('S',218)
 with piece('Riven spire · flight support',rate=.19):
  # A single broken column rises to meet the left sabaton from behind.
  slab((-22,42,62),(144,169,46),jade_dark,(0,-12,19))
  for i in range(18):
   t=tau*i/18;r=rand(70,152)
   crag((r*cos(t),r*sin(t),58),(rand(23,46),rand(17,36),rand(19,54)),random.choice([jade_dark,rock,ash]),2)
  with frame((17,51,53),(1.4,-17,10)):
   profile([(0,71,63),(48,77,62),(131,52,42),(184,44,42),(211,33,31),(274,28,20),(301,21,14),(319,12,7)],jade_dark,n=9,sm=False)
   for j in range(11):
    t=tau*j/11
    for z,w,sz in [(52,51,36),(101,45,29),(154,40,22),(207,31,17.3),(265,19,13.01)]:
     crag((w*sin(t),w*cos(t),z+rand(-13,13)),(sz*.72,sz*.95,rand(32,51)),random.choice([jade_dark,jade,ash,rock]),1,(12,-9,12))
   for j in range(4):
    band((0,0,96+6.72*j),60-2*j,6.01,jade if j%2 else jade_dark,52-j,n=9,b=.82)
  for j in range(4):
   crag((-65+j*3,12+j*8,303+j*8),(20,39,22),jade_dark,1)
  skull((101,-44,60),(4,24,12),1.64)
 with piece('Ruined arch · tesserae',(42,-85,59),(12,17,-23),rate=.174):
  for k in range(4):slab((41-k*30,1,4.83),(31,52,21),chalk,(0,0,rand(-10,10)))
  for j in range(4):
   t=j*.241-.65
   with frame((48+122*sin(t),19-122*cos(t),12+3*j),(-2,5,math.degrees(t))):
    cube(O,(26,36,16),stone,2.45);cube((0,-1,9.5),(21,33,6),ceram,1.6)
    cube((0,-7,13),(19,2.4,2),gold,.41)
  for j in range(10):
   x=rand(-82,36);y=rand(-14,21)
   bladepath([(x,y,16),(x+4,y+6,21),(x+11,y+8,22)],[2.7,6,.19],1.73,chalk,ivory,Y)
 g.kind='Figure'
