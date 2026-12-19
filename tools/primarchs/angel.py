from core import *
from heads import portrait
from torso import *
from weapons import *
from wings import wing
from diorama import baseS
spotted=make('IX | Ermine spots','453630',.09,.533)
pelt=make('IX | Panther hide','D9B694',.088,.553,grain=.23)
trimfur=make('IX | Pale tufts','EEE1C7',.04,.622,grain=.19)
silk=make('IX | Royal amethyst silk','652847',.125,.448,coat=.19)
linen=make('IX | Sash highlights','A05472',.14,.396)
def streamer(path,width,m,trim,vertical=True):
 # double-sided sculpted strip with hem and alternating fold directions
 t=list(map(V,path))
 def P(u,k):
  c=cat(t,u)
  n=align(cat(t,min(1,u+.02))-cat(t,max(0,u-.02)),Z if vertical else X)
  spread=width*(.74+sin(pi*u)*.36)
  return c+n@V((k*spread,spread*(.124*k*k+sin(3*u*pi)*k*.378),0))
 rings=[]
 for u in np.linspace(0,1,27 if micro else 12):
  pts=[P(u,x)for x in (-1,-.5,0,.5,1)]
  pathdir=cat(t,min(1,u+.02))-cat(t,max(0,u-.02));v=pathdir.cross(pts[4]-pts[0]).normalized()
  rings.append([p-v*.51 for p in pts]+[p+v*.51 for p in reversed(pts)])
 stitch(rings,m)
 for k in (-.91,.91):sweep([P(u,k)for u in np.linspace(0,1,25)],1.23,trim,6,1)
def waist(field=False):
 corset('S',(17,11,420),14,.752)
 with piece('Belt · jewelled links', (14,4,425),(0,17,13),.827,rate=.198):
  for s in (-1,1):
   path=list(map(V,[(3,-49,-14),(s*22,-53,-32),(s*46,-43,-42),(s*56,-22,-31),(s*59,4,-14)]))
   sweep(path,1.41,darkgold,8,3)
   for i in range(12):
    a=cat(path,i/11);orb(a,(2.8,3.7,2.83),ruby if i%4==1 else bright,10)
   bladepath([(0,-44,-22),(s*17,-41,-29),(s*26,-37,-54)],[.84,6.29,.12],2.63,bright,gold)
  drip((0,-50,-33),11.23,ruby)
  for j in range(4):
   with frame((-57,-6,-11*j),(0,-4*j,-44)):
    panel([(-21,0),(21,0),(39,-21),(19,-23),(0,-30),(-23,-21),(-36,-18)],honey,12,bevel=2)
    sweep([(-35,-6,-18),(-19,-6,-20),(0,-6,-29),(22,-6,-22),(38,-6,-21)],2.1,bright,7,2)
    jewel((0,-8,-16),4.13,ruby)
 if field:
  from fieldangel import dress
  dress()
  return
 with piece('Sash · ribbons and skirt',rate=.148):
  streamer([(15,5,433),(-24,18,417),(-76,26,392),(-111,51,413),(-138,72,430)],27,pelt,trimfur)
  streamer([(18,7,418),(-9,20,412),(-41,13,385),(-81,17,368),(-128,48,386)],19,trimfur,ochre)
  streamer([(7,7,444),(-59,7,454),(-86,-2,443),(-124,6,452),(-167,32,469)],12,silk,gold)
  streamer([(81,18,469),(132,4,445),(154,-36,468),(147,-54,474),(101,-64,451),(90,-48,465)],8,silk,linen)
  streamer([(-11,12,528),(-56,19,562),(-8,18,571),(33,25,591)],7,silk,gold)
def armour():
 with piece('Cuirass · solar plate',(37,-7,484),(5,16,20),.804,rate=.253):
  rows=[(-78,45,37),(-67,51,41),(-51,57,44),(-29,64,47),(-8,72,50),(14,76,52),(31,64,47),(51,49,39),(66,31,29)]
  profile(rows,honey,n=36);v=wrap(rows)
  for s in (-1,1):
   orb((s*26,-38,11),(38,18,25),sun,28,R=(7,-s*9,0))
   for j in range(5):
    z=-16-j*11
    with frame((s*20,-42+.154*j,z),(0,s*-19,17*s)):
     orb(O,(24.71-j*.96,9-j*.24,11.61),sun,22)
     sweep([(-s*16,-6,-5.6),(s*4,-7,-9.61),(s*19,-2,-1)],1.34,bright,7,3)
     stud((0,-9,0),1.81)
   for j in range(5):
    t=1.016+.288*j
    curl(v,s*t,-5,.41,64,s,1.09,bright)
   for j in range(5):
    z=15-j*12.9
    trimline(v,[(1.81*s,z+32),(1.36*s,z+6),(1.13*s,z-5),(.67*s,z-16)],2.03,bright,3,.5)
  relief_wings((0,-59.2,11),1.258,(0,0,0),'gem',gold,bright,15)
  for s in (-1,1):drip((s*13,-63,9.7),7.93,ruby)
  drip((0,-63,-8),7.47,ruby)
  for j in [-1,1]:sweep([(j*49,-21,37),(j*30,-49,39),(0,-51,24)],2.67,bright,9,4)
  loop((0,-3,48),42,40,3.46,gold,n=28)
 neck((52,-21,524),'S',.78,21)
 pauldron('S',-1,(-17,6,508),(12,17,-16),.767)
 pauldron('S',1,(97,5,499),(14,-21,22),.745)
 with piece('Aegis · panther mantle',rate=.16):
  r=list(map(V,[(19,62,530),(71,40,547),(87,-6,535),(85,-24,507),(75,-40,485),(64,-48,453),(74,-39,427),(88,-21,407)]))
  furpath(r,8.55,pelt,trimfur)
  sweep(r,9.29,pelt,12,4)
  rng=random.Random(918)
  for j in range(36 if micro else 14):
   e=cat(r,rng.uniform(.26,.95));e.x+=rng.uniform(-7.3,6.2);e.y-=11.16
   orb(e,(rng.uniform(1.3,3.1),1.89,rng.uniform(1.35,4.1)),spotted,8)
  jewel((69,-51,494),6.74,ruby)
 with piece('Back · wing harness',(41,32,486),(19,17,12),rate=.26):
  profile([(-49,36,23),(-31,49,25),(5,55,37),(27,46,33),(39,27,22)],gold,n=22)
  for j in range(6):loop((0,0,-31+j*9),47,30,2.28,bright,n=22)
  relief_wings((0,38,0),1.06,(0,0,180),'gem',fold=19)
  for s in (-1,1):
   pole((s*13,14,0),(s*47,28,35),17.83,honey,21,n=18)
def S():
 baseS()
 leg('S',-1,(-11,16,409),(-47,-44,374),(-85,10,303),-22,41,-18)
 leg('S',1,(38,7,412),(56,-28,304),(48,-11,220),5,55,-3)
 waist();armour()
 arm_sleeve('S','Right',(-14,10,497),(-57,-12,498),(-48,-73,566),-12)
 arm_sleeve('S','Left',(96,0,498),(103,-10,435),(125,-28,379),26)
 sword('S',(-52,-79,575),(.458,-.15,-.876),.931)
 with piece('Left · reaching hand',(134,-32,365),(15,-48,-11),.829,rate=.441):
  hand(O,None,1.,sun,openhand=True)
 portrait('S',(63,-46,542),(8,19,17),.702)
 wing(-1);wing(1)
