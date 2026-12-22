"""Cuirasses, gorgets and field packs. Leaf-gold trim follows the armour surfaces."""
from core import *
from ornament import *
from armour import *
def pack(code,p,angle):
 sc={'G':.959,'S':.69,'K':.85}[code]
 primary,secondary,dec,hi=bodycol(code)
 with piece('Backpack · power plant',p,angle,sc,rate=.264):
  cube((0,40,17),(129,79,133),carbon,15)
  cube((0,64,21),(89,54,142),primary,12)
  band((0,57,79),43,37,secondary,36,n=22)
  band((0,57,95),44,9.37,dec,37,n=24,b=1.56)
  for s in (-1,1):
   a=(s*49,59,47);b=(s*104,61,64)
   pole(a,b,33.46,primary,29.84,n=19,edge=3.11)
   q=(s*121,59,62)
   orb(q,(38.43,35.92,33.79),primary,28)
   loop(q,34.79,32.03,3.14,gold if code!='K'else bronze,(0,90,0),n=28)
   for t in range(7):orb((s*128,59-33*cos(t*.44),57+31*sin(t*.44)),2.52,bright,9)
   v=V((s*.28,.25,-1)).normalized();q=V(q)
   tip=q+v*62
   pole(q,tip,28.1,steel,24.43,n=27,edge=2.)
   for z,r,m in [(21,28.77,dec),(49,24.71,gun),(59,26.79,bright)]:pole(q+v*(z-2),q+v*(z+2),r,m,n=26,edge=.72)
   pole(tip,tip+v*1.4,22.88,carbon,n=26)
   # Recess a vent between the outer heat fins. The metal tube is mostly
   # hidden in top view, so also give each engine a readable shoulder cap.
   with frame(q+v*38.5,align(v)):
    for i in range(14):
     a=tau*i/14.
     with frame((26.8*cos(a),26.8*sin(a),0),(0,0,360*i/14)):
      cube(O,(4.1,4.16,14.81),gun if i%2 else slate,.83)
    for n in (-9.8,9.8):loop((0,0,n),28.5,28.5,1.61,dec,n=20)
   with frame(q+V((0,32.5,3)),(-90,0,0)):
    band(O,14.1,5,dec,14.1,n=18)
    band((0,0,3.6),11.7,3.05,carbon,11.7,n=18)
    for j in range(-2,3):cube((0,j*3.9,5.3),(20.2-2.1*abs(j),1.75,1.87),steel,.51)
   with frame(tip+v,align(v)):
    for k in range(-3,4):
     l=sqrt(20**2-(5*k)**2)
     cube((0,5*k,0),(l*2,2,3),steel,.65)
   for t in (-1,1):
    cable([(s*109,66,73+t*8),(s*92,81,83+t*7),(s*71,81,76+t*7),(s*48,72,48+t*6)],4.12,11,carbon,steel)
   for z in (-28,0,28):
    pole((s*48,53,z),(s*48,93,z),13,gun,n=18,edge=1.1)
    pole((s*48,93,z),(s*48,95,z),10,steel,n=17)
    pole((s*48,95,z),(s*48,96,z),8,carbon,n=16)
  for s in (-1,1):
   for i in [0,1,2]:
    with frame((s*48,94,-28+28*i),(90,0,0)):
     loop(O,9.6,9.6,1.28,steel,n=19)
     for k in range(-2,3):cube((0,k*2.71,-2.72),(13.82,1.08,1.94),slate,.23)
   for i in (-1,1):
    for k in range(4):
     v=V((s*119,59,63));t=(.32+k*.273)*i;d=V((s*sin(t),cos(t),.1))
     pole(v+d*32,v+d*37,2.49,bronze,n=9)
   for phi in (.62,1.593,2.5):
    q=V((s*121,59,62))
    sweep([q+V((sin(phi)*cos(t)*38.9,cos(phi)*cos(t)*36.4,sin(t)*33.96)) for t in np.linspace(-.372,1.49,13)],1.71,gold,7,1)
  for z in (101,105):band((0,57,z),30,4.33,gun if z==101 else darkgold,23,n=24,b=1.1)
  for k in range(7):
   cube((0,92,-37+k*7),(58,8.16,5.23),gun,1.17)
  with frame((0,98,37),(0,0,180)):
   if code=='G':omega(O,1.7)
   if code=='S':relief_wings(O,.883,body='gem')
   if code=='K':streak(O,1.4)
  for s in (-1,1):
   cable([(s*27,58,-42),(s*34,69,-72),(s*56,46,-83),(s*46,15,-62)],7.93,14,carbon,steel)
def halo(p,angle,sc=1):
 with piece('Halo · aureole and rays',p,angle,sc,rate=.34):
  for rr,ww,m in [(43,4.87,darkgold),(44.4,3.84,gold),(39,1.71,bright),(50,1.76,bright)]:
   loop(O,rr,rr,ww,m,(90,0,0),n=49)
  for j in range(15):
   a=radians((j-7)*22.5)
   z=(83 if j%2 else 68)+(13 if j==7 else 0)
   with frame(O,(0,(j-7)*22.5,0)):
    if j in range(2,13):
     bladepath([(0,0,46),(0,0,55),(0,0,z)],[3,5.54,.14],4,gold,bright,X)
    jewel((0,-4.18,44.55),3.23 if j%2 else 2.51,ruby if j==7 else bright)
  pole((0,0,-92),(0,0,-44),8.2,darkgold,n=15)
def pauldron(code,side,pos,rotation,sc=1):
 primary,secondary,dec,hi=bodycol(code)
 if code=='K':primary=bronze;secondary=leather;dec=gold
 if code=='S':primary=sun
 with piece('Shoulder '+str(side)+' · arch',pos,rotation,sc,rate=.289):
  orb(O,(44,47,41),gun,26)
  rows=[(-48,48,53,5,0),(-45,53,56.13,5,0),(-30,57.8,60.6,4,0),(0,59.6,63,1,0),(19,57,60,-2,0),(32,52,55,-4,0),(45,42,43.6,-6,0),(53,30,31,-6,0),(58,18,18,-5,0),(59.5,9,9,-5,0)]
  rows=[(z,x,y,s*side,dy)for z,x,y,s,dy in rows]
  profile(rows,primary,n=40);a=wrap(rows)
  for z,r,m in [(-45,4.33,darkgold),(-42,3.33,dec),(-39,1.16,bright),(-34,1.03,hi),(35.9,2.83,dec),(39.5,1.35,hi)]:
   ringrow(a,z,r,m,0,n=40)
  for i in range(22):
   t=i/22*tau;orb(a(t,-41.56,2.46),2.16,bright,8)
  crest=[(-.93*side,-44),(-.96*side,-14),(-.9*side,18),(-.82*side,33),(-.63*side,47),(-.33*side,56),(0,59.23)]
  for sg in (-1,1):
   curve=[(t if sg<0 else pi-t,z)for t,z in crest]
   trimline(a,curve,7.05,darkgold)
   trimline(a,curve,5.91,dec,4,2.42)
   trimline(a,[(t+side*sg*.092,z)for t,z in curve],1.49,bright,3,5.86)
   for j,(t,z)in enumerate(dense(list(map(V,curve)),3)[::2]):
    orb(a(t,z,8.09),2.12,bright,9)
  # Raised panel swags on the outer side and back.
  for s in [1,-1]:
   curl(a,pi+.71*s,-1,1.05,62,s,2.31,hi)
   trimline(a,[(pi+s*.91,31),(pi+s*.52,23),(pi+s*.34,6),(pi,0)],2.67,dec,4,1.16)
  if code=='G':
   for j in range(9):
    z=41+j*1.41
    t=(j-4)*.282
    trimline(a,[(t,39),(t+.03,49),(t+.15,54.3)],1.31,dec,2,1)
   for j in range(13):orb(a(1.31*(j-6)/6,31.2,.42),2.,bright,9)
   for s in (-1,1):
    curl(a,.72*s,2,.841,55,s,1.94,ivory)
    trimline(a,[(.83*s,-31),(.59*s,-27),(.34*s,-29),(0,-32)],1.23,bright)
   # A protected open U, set lower than the banner. The banner is a separate
   # shell so its flat vellum and angled gold pegs survive edge collapse.
   with piece('Shoulder '+str(side)+' · honour guard',rate=.72):
    with frame((0,-63.41,1),(2,0,0)):
     omega((0,-2.33,-6.88),1.49,(0,-5,0),ivory,darkgold)
     scrollplate((0,-5.12,20.14),1.356,-11,'ULTRAMAR'if side>0 else'MACRAGGE')
     for d in (-1,1):
      with frame((d*26.28,0,19.77+d*4.86),(0,-11,0)):
       pole((0,8,0),(0,-4,0),3.08,bronze,n=9)
       orb((0,-4.87,0),2.16,bright,8)
   with frame((side*57,0,-4),(0,0,side*90)):
    relief_wings((0,-2,0),.891,(0,0,0),'bird',fold=18.5)
   with frame((0,60,1),(0,0,180)):
    if side<0:omega((0,-4,3),1.36)
    else:romannumeral((0,-5,3),1.48,m=bright)
   for j in range(4):
    t=.139+j*.32
    bladepath([(side*8,26*t,55),(side*(24+3*j),39*t,53),(side*(49+6*j),52*t,34)], [5.,8.,.09],3.,dec,bright,Y)
  elif code=='S':
   for sg in (-1,1):
    curl(a,.557*sg,0,1.11,62,-sg,1.96,bright)
   # Edge treatment must also read from the RTS top view. Rays converge
   # around a single faceted ruby, leaving the lion mask clear below.
   for d in (-1,1):
    for j in range(4):
     t=d*(.79+j*.416)
     trimline(a,[(t,36),(t-d*.13,43),(t-d*.26,51),(t-d*.44,55)],1.55,darkgold,3,1.2)
     trimline(a,[(t,36),(t-d*.13,43),(t-d*.26,51),(t-d*.44,55)],.93,bright,3,2.46)
   with frame((-5*side,0,59)):
    band(O,11,4.2,bronze,8,n=16)
    orb((0,0,2.3),(7.83,8.54,5.6),ruby,12)
   with frame((0,-61,0)):
    if side>0:
     # Mask of the lion with layered mane, open mouth and sculpted teeth.
     for j in range(15):
      t=tau*j/15;d=V((sin(t),0,cos(t)))
      bladepath([d*16,d*29-Y*4,d*42+X*(6*sin(2*t))+Z*3],[7.84,7.97,.15],6.2,darkgold,gold,Y)
     orb((0,-7,3),(21,18,21.83),steel,n=22)
     orb((0,-18,-12),(12.27,7.78,15.13),carbon,20)
     for s in (-1,1):
      orb((s*13,-11,16),(8.2,8.56,10.21),silver,14)
      sweep([(s*1,-23,3.91),(s*11,-22,9.2),(s*19,-15,14)],[3.7,5.2,.37],silver,10,3)
      orb((s*8,-22.65,4.23),(4.84,1.33,2.74),ink,n=13)
      orb((s*8,-23.76,4.1),1.66,ruby,9)
      orb((s*6,-22,-4.03),(7.13,8.69,6.97),silver,n=16)
      pole((s*7,-27,-6),(s*8,-28,-17),2.52,ivory,.22,n=10)
     orb((0,-29,-2),(6.98,2.5,4.68),gun,12)
     orb((0,-18,-23),(11,6.7,5),steel,14)
    else:relief_wings((0,-5,0),1.12,body='gem',fold=18)
   with frame((side*58,0,-4),(0,0,side*90)):
    drip((0,-3,0),17,ruby);wreath(O,27)
   with frame((0,60,-3),(0,0,180)):drip((0,-4,0),16,ruby)
  else:
   for sg in (-1,1):
    pts=[(0,37),(.26*sg,20),(.52*sg,16),(.84*sg,-2),(1.22*sg,-24),(.69*sg,-20),(.329*sg,-28),(0,-32)]
    trimline(a,pts,4.1,darkgold);trimline(a,pts,2.05,bright,3,3.03)
    curl(a,.581*sg,5,.887,35,sg,1.94,bright)
    trimline(a,[(sg*.04,27),(sg*.16,7),(sg*.124,-7),(sg*.33,-14),(sg*.49,-6)],2.33,gold)
    for i in range(3):
     trimline(a,[(sg*.14,-i*5.5),(sg*.38,-i*5.5-6.2),(sg*.78,-i*5.5-4.32)],1.83,bright,3,3)
   streak((0,-65,2),.994,(0,0,0),ivory,darkgold)
   with frame((side*58,0,-4),(0,0,side*90)):
    streak((0,-4,0),1.3);wreath(O,29,0,gold,bright)
   with frame((0,60,0),(0,0,180)):streak((0,-4,0),1.38,None,ivory,gold)
  # underside laminae
  for j in range(2):
   band((side*4,0,-47-j*6.5),49-j*2,7.44,secondary if j%2==0 else darkgold,53.32-j*2.3,n=27,b=1.24)
def corset(code,p,rz=0,sc=1):
 primary,secondary,dec,hi=bodycol(code)
 with piece('Waist · belt and faulds',p,(0,0,rz),sc,rate=.256):
  profile([(-59,33,28),(-53,54,37),(-41,63,42),(-18,68,44),(0,58,41),(43,49,39),(65,59,40)],carbon,n=30)
  for j in range(4):
   z=6+j*12.4
   profile([(z,51,38),(z+2,53.5,42.29),(z+9.73,54.1,43.89),(z+19,53.03,41)],primary if code!='K'else leather,n=30)
   loop((0,0,z+2),53.1,42.56,1.88,dec,n=31)
  band((0,0,-1.23),64,19,leather,49,k=2.29,n=35,b=2.)
  for z in (-10.7,8):loop((0,0,z),64,49,1.47,gold,n=32,k=2.3)
  for i in range(16):
   t=tau*i/16.
   with frame((61*sin(t),-48*cos(t),-1.03),(0,0,i*22.5)):
    cube(O,(16.67,6.78,18.28),darkgold,1.4);cube((0,-3.84,0),(13.71,3.58,15.4),dec if i%2 else gun,1.11)
    stud((0,-5.75,0),2.05)
  # tapered tassets with ridged borders
  for s in (-1,1):
   with frame((s*51,-15,-16),(-14,4*s,54*s)):
    for j in range(3):
     z=-11*j
     panel([(-19,3+z),(-17,-14+z),(0,-21+z),(17,-14+z),(19,3+z)],secondary if code!='S'else honey,11.9,(0,-j*2,0),bevel=1.8)
     sweep([(-16,-6.7-2*j,-12+z),(0,-6.7-2*j,-20+z),(16,-6.7-2*j,-12+z)],1.62,dec,8,1)
   cube((s*37,45,-16),(26,20,35),leather,4.2)
   cube((s*37,52,-10),(29,8,18),bras,2.1)
  with frame((0,-47,-36)):
   sp=[(-27,24),(27,24),(24,-15),(0,-32),(-24,-15)]
   panel(sp,dec,10,bevel=1.14)
   panel([(x*.864,z*.884)for x,z in sp],primary,8.2,(0,-3.8,0),bevel=1.16)
   for s in (-1,1):
    engrave(ribs(-8),[(s*2.3,-17),(s*17,-10),(s*18,6),(s*8,7),(s*10,-2),(s*13,-2)],1.8,hi)
  with frame((0,-55,-.86)):
   if code=='G':
    shape=[(-28,13),(-15,14),(-12,20),(12,20),(15,14),(28,13),(28,-5),(21,-5),(8,-17),(-8,-17),(-21,-5),(-28,-5)]
    panel(shape,gold,9,bevel=1.28)
    panel([(x*.9,z*.872)for x,z in shape],navy,7,(0,-4,0),bevel=1.18)
    romannumeral((0,-9,4),1.17,m=ivory)
    relief_wings((0,-9.57,-10),.508)
    for side in (-1,1):jewel((side*22.32,-8,5.),3.22,ruby)
    for j in range(2):
     path=list(map(V,[(-23,-7,0),(-22-j*6,-45,-18),(-17-j*6,-74,-48-j*3),(-7+j*4,-79,-78-j*9),(6+j*17,-78,-91-j*15)]))
     sweep(path,1.34,gun,7,3)
     for n in range(18):
      t=n/17.;a=cat(path,t)
      if micro:loop(a,2.61,3.54,.95,gold if n%4==1 else steel,(90,60*t*t,n%2*76),n=9)
      else:orb(a,1.9,steel,6)
     skull(path[-1],k=.45)
   if code=='S':
    teethplate(O,21);drip((0,-9,0),10.64,ruby)
   if code=='K':
    relief_wings((0,-5,0),.947,body='drop',fold=13)
    jewel((0,-14,0),11,bronze)
def neck(pos,palette,sc=1,angle=0):
 primary,secondary,dec,hi=bodycol(palette)
 with piece('Gorget · rings',pos,(0,0,angle),sc,rate=.33):
  band((0,0,3),25.82,32.2,gun,n=27,b=1.57)
  profile([(-13,43,39),(4,44,38),(9,42,36),(10,38,34),(4,33,31),(-11,30,29)],primary,n=38,cap=False,warp=lambda j,t:-8*cos(t))
  for i in range(3):
   edge=[(42.3*sin(t),-36.6*cos(t),9.3-i*3.84-8*cos(t))for t in np.linspace(0,tau,39)]
   sweep(edge,2.18 if i!=1 else 1.18,[gold,bright,darkgold][i],9,1,cyclic=True)
  for z in (-5,1,7,13):band((0,0,z),27.79,2.45,gun,n=24)
  profile([(-25,48,45),(-14,49,44),(1,46,41),(2,43,38),(2.3,36,34),(-15,31,28)],secondary,34,cap=False,warp=lambda j,t:-8*cos(t)+2*(j>1)**2)
  for i in [0,1]:
   path=[(44*sin(t),-40*cos(t),2.12-i*4.73-8*cos(t))for t in np.linspace(0,tau,36)]
   sweep(path,2.51 if i==0 else 2.25,dec if i==0 else hi,9,1,cyclic=True)
def cuirassG(pos):
 with piece('Cuirass · Armour of Fate',pos,(0,-3,-19),rate=.29):
  rows=[(-66,56,45),(-48,62,49),(-38,71,50),(-30,77,55),(-12,84,60.54),(4,85,60),(24,76.87,56.6),(42,61,44),(53,42,35)]
  profile(rows,blue,n=44)
  v=wrap(rows)
  # High arched undercut of the chest plate.
  for i in range(3):
   pts=[v(t,-47+16*cos(2*t)-i*4.47,1.2)for t in np.linspace(-1.1,1.1,45)]
   sweep(pts,[5.93,4.05,1.64][i],[navy,gold,bright][i],10,1)
  for s in (-1,1):
   curl(v,s*.672,-12,.893,46,s,2.37,ivory)
   trimline(v,[(s*.285,-26),(s*.64,-33),(s*.912,-43),(s*1.059,-48)],2.74,gold)
   trimline(v,[(s*.23,42),(s*.39,32),(s*.76,22),(s*1.03,21)],2.46,bright)
   for j in range(5):
    t=.54+.135*j;orb(v(t*s,25-j*2,.7),2.21,bright,9)
   # Flank vents and armoured supply hoses.
   for j in range(3):
    cable([(s*70,-24,-16-j*6),(s*(83+5*j),-18,-29-j*9),(s*(86+5*j),8,-45-j*8),(s*66,42,-51-j*7),(s*45,48,-51-j*7)],5.55,15,carbon,steel if j==1 else gun)
   pole((s*72,-22,-24),(s*84,-22,-34),13.28,darkgold,12,n=16,edge=1)
   for j in range(6):
    with frame((s*60,-1,-58-j*3.75),(0,0,s*72)):
     cube(O,(30,21,3.5),steel if j%3==1 else gun,.54)
  relief_wings((0,-60.77,7),1.349,None,'bird',gold,bright,16.3)
  omega((0,-57,30.4),.806,(5,0,0),bright,darkgold)
  for s in (-1,1):
   for j in range(4):
    t=.24+j*.068
    a=v(s*t,24+j*1.93,2.52)
    b=v(s*(t+.108),28+j*2.61,3.45)
    bladepath([a,(a+b)*.5-Y*.81,b],[.28,1.89,.043],.91,gold,bright,Z,steps=3)
   path=[(s*9,-61,-6),(s*14,-61.44,-10),(s*21,-60.72,-14),(s*25,-59.37,-11)]
   sweep(path,[.39,1.62,1.28,.057],bright,8,3)
  relic((45,-47,22),1.38,(-11,11,12),42)
def torsoG():
 corset('G',(-5,12,401),-12,1.02)
 cuirassG((-12,3,482))
 neck((-15,-1,537),'G',1.04,-19)
 pack('G',(-2,38,477),(1,-1,-18))
 halo((12,66,600),(12,14,-41),1.197)
 pauldron('G',-1,(-101,37,515),(15,28,-44),1.017)
 pauldron('G',1,(79,-24,519),(8,-11,-12),1.042)
def beltstrings(code,origin,sc=1):
 with piece('Cinctorium · hanging strips',origin,(0,0,-6),sc,rate=.176):
  for j in range(-2,3):
   side=1 if j>=0 else -1
   with frame((j*17,0,-5),(-11+abs(j)*6,-6*j,6*j)):
    length=122-abs(j)*23
    pts=[(0,0,0),(0,-4,-17),(j*2,-6,-length*.73),(8*j,-11,-length)]
    qs=dense(list(map(V,pts)),4 if micro else 2)
    rings=[]
    for k,p in enumerate(qs):
     w=7.69;v=X*w+Z*(k/len(qs))*side
     rings.append([p-v-Y,p-v+Y,p+v+Y,p+v-Y])
    stitch(rings,velvet if j%2 else leather)
    for k in (-1,1):
     sweep([p+X*k*7.46-Y for p in qs],.897,gold,6,1)
    for k in range(5):
     t=.15+k*.19;p=cat(list(map(V,pts)),t)
     stud(p-Y*1.1,2.13,bright)
    cube(qs[-1],(15.4,6.8,13.8),bronze,1)
    stud(qs[-1]-Y*4,2.87)
