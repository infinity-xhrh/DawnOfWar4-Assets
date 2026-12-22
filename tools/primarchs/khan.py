"""White Scars. Lion rig fittings for the two-handed scabbard pose."""
from core import *
from heads import portrait
from torso import *
from weapons import *
from diorama import disk,crag,slab,tuft,olive,straw,copperplate
oxblood=make('V | Oxblood velvet lining','390D19',.009,.84,grain=.18)
scarlet=make('V | Silk of Chogoris','801623',.006,.901,grain=.32)
wolf=make('V | Wolf fur','797069',.04,.78,grain=.23)
wolf2=make('V | Silver-tipped wolf fur','D4C9B6',.04,.62,grain=.32)
sand=make('Scenery | Old ivory','C9A785',.25,.45,grain=.57)
crimson=make('Scenery | Torn cable','69202C',.06,.51)
def cape():
 # Surface parameter u follows the fall. Both panels meet behind the shoulders.
 # v runs around the back and toward the visible fur trim on the long edge.
 with piece('Cape · silk and ermine',(0,0,0),rate=.28):
  long_edge=list(map(V,[(31,25,619),(98,18,566),(137,20,494),(174,13,403),(196,20,326),(187,28,268)]))
  short_edge=list(map(V,[(-63,22,618),(-82,40,555),(-64,73,470),(-55,114,398),(-34,177,328),(23,184,283)]))
  wind=list(map(V,[(1,46,615),(53,114,562),(140,168,494),(221,180,411),(287,164,367),(326,148,327)]))
  def P(u,v,side=0):
   t=.63+.09*u
   a,b,c=cat(short_edge,u),cat(wind,u),cat(long_edge,u)
   if v<t:
    x=v/t;q=a.lerp(b,x);normal=V((-.18,1.,.18))
    q+=V((0,26,10))*sin(x*pi)
   else:
    x=(v-t)/(1-t)
    q=b.lerp(c,x);q+=V((41,-32,-14))*sin(pi*x);normal=V((.94,-.38,.13))
   R=sin(v*tau*3.+u*.87)+.53*sin(v*tau*7.7-.88*u)+.281*sin(v*tau*5.+u*1.32)+.17*sin(v*tau*9.-u*2)
   q+=V((.32,1.,.31))*R*(6.+18.*u)*sin(pi*v)**.41
   q+=V((6.,3.,11.))*sin(2.3*pi*v+.77)*(u**2)+V((-9,13,20))*sin(7*pi*v+1.73*u)*u*u
   return q+normal*side
  U,W=(42,96)if micro else(25,63);rings=[]
  for i in range(U+1):
   u=i/U
   rings.append([P(u,j/W,1.56) for j in range(W+1)]+[P(u,j/W,-1.56) for j in reversed(range(W+1))])
  stitch(rings,scarlet,bands=lambda i,j:oxblood if j>=W or j<=round(W*.047) or j>=round(W*.925) or i>=U*.94 else scarlet)
  # Twin lightning inlays will still read at RTS distance if a small
  # thread disappears from the silk brocade under the silhouette.
  for sign in (-1,1):
   for u,v,sz in [(.653,.445,1.43),(.691,.182,.73)]:
    coords=[(-.139,-.025),(-.009,.041),(-.017,-.011),(.114,.032)]
    # Subdivide the lightning at the silk surface so its centre cannot
    # disappear into the deep folds. The two borders follow the same path.
    q=[];width=[]
    for j in range(3):
     for h in np.linspace(0.,1.,7,endpoint=False):
      a,b=mix(V(coords[j]),V(coords[j+1]),h)
      q.append(P(u+a*sz,v+b*sz,sign*3.18))
      width.append(mix([.74,8.3,7.05,.44][j],[.74,8.3,7.05,.44][j+1],h))
    q.append(P(u+coords[-1][0]*sz,v+coords[-1][1]*sz,sign*3.18));width.append(.24)
    sweep(q,width,darkgold,8,1)
    sweep([a+V((0.,sign*3.1,0.))for a in q],[t*.79 for t in width],ivory,8,1)
   for t in (.866,.906):
    sweep([P(t,v,sign*2.18) for v in np.linspace(.098,.671,46)],1.89,bronze,7,1)
  # Broad backing seam for the gold meander and a pair of fine selvedges.
  for sign in (-1,1):
   for v in (.072,.831):
    sweep([P(u,v,sign*2.58) for u in np.linspace(.17,.87,22)],2.15,oxblood,7,2)
    sweep([P(u,v,sign*3.81) for u in np.linspace(.17,.87,22)],1.17,bronze,6,2)
   for u,r,m in [(.998,3.57,darkgold),(.992,1.45,bright),(.968,4.42,gold),(.949,2.31,bright)]:
    sweep([P(u,v,sign*1.98)for v in np.linspace(0,1,53)],r,m,7,2)
   for u in [.876,.896]:
    sweep([P(u,v,sign*1.7)for v in np.linspace(.08,.732,39)],1.61,bronze,7,2)
   for i in range(19):
    f=.11+i*.032
    sweep([P(.87+y*.066,f+x*.032,sign*1.94)for x,y in [(0,1),(.2,1),(.2,.21),(.92,.21),(.92,.89),(.53,.89),(.53,.49)]],1.63,bright,6,1)
  thickedge=[P(u,1) for u in np.linspace(0,1,20)]
  sweep(thickedge,8.91,wolf,10,3);furpath(thickedge,7.95,wolf,wolf2,12)
  sweep([P(u,0) for u in np.linspace(0,1,19)],3.7,bronze,8,3)
  with frame(P(.881,.907,3),(17,13,20)):
   streak(O,1.16,(0,-13,0),bright,carbon)
  for side in (1,-1):
   for i in range(6):
    pts=[P(.38+i*.068+x,.939+v,3.72*side) for x,v in [(0,0),(.019,-.018),(.039,-.004),(.019,.012),(0,0)]]
    sweep(pts,1.32,bright,6,2)
   teethplate(P(.912,.32,4.7*side),24,(0,0,180 if side>0 else 0))
  p=P(.982,.70,0)
  loop(p,18,18,2.36,bright,(90,13,34),n=20)
  teethplate(p-Z*16,18,(12,-19,35))
def jacket():
 corset('K',(-21,3,492),-16,.973)
 with piece('Cuirass · cloud-pattern lamellar',(-25,3,562),(-2,-4,-16),.923,rate=.24):
  rows=[(-64,54,43),(-45,56,43),(-29,65,49),(-9,72,53),(18,74,55),(45,63,48),(60,43,36)]
  profile(rows,carbon,n=35,k=2.41)
  v=wrap(rows)
  from regalia import gorget_v
  gorget_v(v)
  for j in range(5):
   t=10.-14*j
   ringrow(v,t,2.1,bronze,.11)
   for i in range(-8,9):
    w=.156*i;loc0=v(w,t-6,1.62)
    with frame(loc0,(0,i*.47,w*57.2958)):
     panel([(-4.1,6),(4.1,6),(5,-4),(0,-6),(-5,-4)],gun if i%2 else leather,5.17,bevel=.68)
     stud((0,-3.1,1),1.4,gold)
  for side in (-1,1):
   for j in range(3):
    a=side*(1.44+.35*j);curl(v,a,-.4,.78,61,side,1.85,gold)
   for j in range(9):orb(v(1.5*side,36.-j*8.73,.61),2.66,bright,8)
   trimline(v,[(side*1.2,44),(side*.82,23),(side*.46,14),(0,14)],5.51,bronze)
  with frame((0,-56.,1),(-5,0,0)):
   outer=[(-31,23),(31,23),(21,-13),(0,-29),(-21,-13)]
   for j,m in enumerate([darkgold,bright,bronze,leather]):
    f=1-j*.093
    panel([(a*f,b*f) for a,b in outer],m,6,(0,-2*j,0),bevel=1.19)
   relief_wings((0,-9,2),.704,(0,0,0),'drop',bronze,bright,19)
   teethplate((0,-14,-1),10.41)
   streak((0,-21,-1),.488,None,milk,darkgold)
  for s in (-1,1):
   with frame((s*29,-50,21),(0,-s*17,21*s)):
    teethplate((0,-2,0),11.41)
    tassel((s*2,-5,-8),1.31,(0,-s*27,0),teal)
   trimline(v,[(s*.92,42),(s*.56,29),(0,26)],3.61,bright,3,4.7)
 neck((-29,-9,612),'K',.925,-16)
 pack('K',(-2,42,564),(-13,-4,-28))
 beltstrings('K',(-26,-27,472),1.04)
 pauldron('K',-1,(-82,30,597),(14,34,-57),.861)
 pauldron('K',1,(46,-16,576),(15,-19,-6),.91)
 with piece('Aegis · fur and straps',rate=.177):
  for s in (-1,1):
   seq=[(-10+s*42,68,602),(-20+s*39,33,620),(-28+s*40,-15,612),(-42+s*48,-45,590),(-41+s*46,-51,557),(-33+s*49,-37,516),(-28+s*51,-22,488)]
   seq=list(map(V,seq));furpath(seq[:4],12.91,wolf,wolf2,91)
   tip=[p-Y*10 for p in seq]
   sweep(tip,6.97,leather,10,6,.59,guide=X)
   for k in (-1,1):sweep([q+X*6*k-Y*2 for q in tip],1.63,bronze,7,4)
   for n in range(24):
    q=cat(tip,n/23.)
    orb(q-Y*5,1.96,bright,9)
   q=cat(tip,.75)
   cube(q-Y*7,(16,4,13),bronze,1.44,(8,s*7,-7));stud(q-Y*10,3.16)
def battlefield():
 disk('K',281)
 with piece('Ruin · broken rampart',rate=.26):
  slab((3,-6,94),(465,330,107),ash,(3,2,-11),4)
  slab((-63,-2,155),(416,307,102),rock,(3,4,-6),3)
  slab((-99,22,224),(235,243,96),rock,(0,1,-8),2)
  slab((105,21,180),(214,232,102),ash,(-2,1,-9),2)
  for j in range(46):
   t=rand(-pi,pi);r=rand(22,68)
   pos=(232*sin(t),166*cos(t),rand(65,105))
   crag(pos,(r*.94,r*.77,r*1.41),random.choice([rock,ash,rock,stone]),1,(rand(0,31),rand(0,20),rand(0,177)),.38)
  for j in range(36):
   t=rand(-pi,pi);r=rand(5,31)
   crag((-21+rand(-24,24)+72*sin(t),65*cos(t),rand(212,244)),(r*1.4,r,r*.92),random.choice([rock,ash,stone,rock]),1,(0,0,rand(-70,70)),.31)
  # Wrecked reinforcement; capital blocks and studs continue on the rear.
  def girder(a,b,r=1,R=0):
   L=(V(b)-V(a)).length
   with frame(a,across(a,b)@axis(Z,R),r):
    L=L/r
    for s in (-1,1):
     cube((0,s*12,L/2),(33.5,5.4,L),slate,2.1)
     for i in range(1,int(L/44)+1):
      h=L*i/(int(L/44)+1)
      pole((0,s*14,h),(0,s*17,h),5.3,gun,n=9);pole((0,s*16,h),(0,s*21,h),4.3,steel,n=6,edge=.8)
    cube((0,0,L/2),(6,23,L),gun,1.6)
    cube((0,-16,28),(38,4,40),steel,1.14)
  girder((-287,-151,153),(240,-149,109),1.07,1)
  girder((-165,123,144),(239,135,106),.96,5)
  for x in (-216,-76,196):
   girder((x,-181,48),(x-10,-159,198 if x<0 else 151),.971,x*.14)
  for i in range(3):
   p=[(-214,-175,158+i*9),(-140,-141,147+i*9),(-111,-139,149+i*9),(-37,-173,153+i*10),(48,-172,118+i*10),(200,-168,113+i*10)]
   sweep(p,5.7 if i!=2 else 4.23,carbon if i else gun,9,4)
  girder((-191,40,176),(-258,41,423),1.03,21)
  girder((-197,53,194),(-313,32,324),.92,-11)
  for i in range(4):
   q=V((-221-13*i,54+i*2,296+28*i))
   sweep([q+X*35-Z*6,q+Z*9,q-X*33,q-X*54-Z*11+Y*6],2.93,copperplate,9,4)
  for j in range(13):
   t=rand(0,pi)+pi
   pos=(238*cos(t),206*sin(t),50)
   if j%4==0:skull(pos,(rand(-18,27),rand(-75,51),rand(-46,21)),rand(.8,1.67))
   else:tuft(pos,rand(.63,1.41),olive if j%3 else straw)
 with piece('Casualty · broken helm and plate',(102,-165,134),(4,12,9),rate=.265):
  # Hollow helmet, buckled gorget and a severed shoulder cable, all scenery only.
  with frame((20,-17,-10),(21,35,53)):
   orb(O,(32,39,33),sand,26)
   band((0,0,-21),31,11,carbon,31,n=23)
   loop((0,1,-21),33,33,3.16,bronze,n=25)
   cube((0,0,29),(23,54,10),milk,3.4)
   for s in (-1,1):
    pole((s*27,-2,-5),(s*36,-2,-5),17,bronze,n=15,edge=1.7)
    pole((s*35,-2,-5),(s*37,-2,-5),11,gun,n=15)
    with frame((s*13,-34,1),(0,-s*17,s*18)):
     orb(O,(13,4,6.6),carbon,13);orb((0,-2,0),(11,2.9,3.81),deepteal,12)
     cube((0,-1,8.75),(27,10,5.26),bronze,1.67)
   cube((0,-36,-12),(26,13,16),sand,4.9)
   for i in range(-2,3):cube((i*4,-42.6,-13),(2.1,4,12),carbon,.54)
  for s in (-1,1):
   with frame((s*65,21,-8),(s*23,69,13)):
    profile([(-33,32,33),(-12,39,39),(4,40,40),(23,31,33),(31,24,27),(36,2,3)],sand,n=22)
    for z,r,m in [(-28,35,bronze),(-23,37,gun),(6,39,bronze),(10,38,bronze)]:loop((0,0,z),r,r,3.04,m,n=24)
    for i in range(12):orb((cos(i*pi/6)*39,sin(i*pi/6)*39,7),2.11,bright,8)
    teethplate((0,-36,-8),16)
  pole((-54,-32,-59),(27,-63,-46),17,sand,20,n=18)
  for i in range(4):pole((-29-i*6,-42+2*i,-54),(-32-i*6,-41+2*i,-55),21.5,gun if i%2 else bronze,n=18)
  for j in range(6):
   d=V((j*6.,0,0))
   sweep([V((20,34,-10))+d,V((25,0,23))+d,V((45,-5,41))+d,V((74,14,8))+d],3.4,crimson,9,4)
 g.kind='Figure'
def K():
 battlefield()
 leg('K',-1,(-56,7,465),(-124,-41,403),(-133,-7,310),-46,1,1)
 leg('K',1,(14,8,458),(58,-46,373),(111,-2,268),18,1,1)
 cape();jacket()
 arm_sleeve('K','Right',(-76,23,589),(-151,15,637),(-163,-16,683),11)
 arm_sleeve('K','Left',(42,-11,574),(89,-32,524),(39,-70,459),16)
 sword('K',(-165,-20,699),(.308,-.078,.948),.997)
 scabbard((30,-81,449))
 portrait('K',(-24,-22,652),(4,-1,-19),.839)
