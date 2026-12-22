"""Forged profiles, greaves, sabatons and the anatomy of the hands."""
from core import *
from ornament import *
def bodycol(c):
 return {'G':(blue,navy,gold,ivory),'S':(sun,honey,bright,bright),'K':(milk,slate,bronze,gold)}[c]
def finial(a,x0,z,h,w,m=gold):
 pts=[a(x0+x*w,z+y*h,1.13)for x,y in [(0,-.58),(-.13,-.18),(-.27,.11),(-.19,.31),(.03,.53)]]
 sweep(pts,[.18,.89,1.42,1.82,.16],m,7,3)
 for s in (-1,1):
  uv=[(x0+s*x*w,z+y*h)for x,y in [(0,-.34),(.08,-.19),(.32,-.02),(.43,.22),(.385,.44)]]
  trimline(a,uv,1.24,m,3,1.03)
  sweep([a(u,v,1)for u,v in uv[2:]],[1.11,2.34,.088],m,7,2)
def joint(p,r=24,length=.72,angle=None):
 with frame(p,angle):
  orb(O,(r,r,r*length),carbon,n=22)
  for i in (-2,-1,0,1,2):
   band((0,0,i*r*length*.306),r*sqrt(1-(i*.24)**2)+.27,r*.146,gun,n=21,b=.85)
def foot(code,side,ank,yaw,tilt=0,bank=0):
 primary,secondary,dec,hi=bodycol(code)
 sc={'G':1.05,'K':.94,'S':.716}[code]
 with piece('Foot '+str(side)+' · laminated sabaton',ank,(tilt,bank,yaw),sc,rate=.31):
  # ankle origin 40 above sole
  def shoe(z,r,x,shift,m):
   profile([(z,r-1,x-1,0,-shift),(z+1,r,x,0,-shift),(z+4,r,x,0,-shift),(z+5,r-.82,x-.78,0,-shift)],m,n=32,k=3.1)
  shoe(-40,31,53,19,carbon)
  shoe(-35,31.65,53.15,19,gun if code!='S'else darkgold)
  shoe(-30.7,30.88,52.9,19,dec)
  for k in range(7):
   y=-65+k*14.5
   cube((0,y,-39.8),(50 if k not in(0,6)else 37,8.6,3.2),carbon,.92)
  profile([(-26.8,30.7,52.5,0,-18.85),(-21,31,52.6,0,-19),(-9,30,49.88,0,-18),(-2,29,41,0,-15),(8,25,32,0,-8),(15,23,24,0,-4)],secondary,n=32,k=2.77)
  rows=[(-25.64,30.31,32.9,0,-39.1),(-23.92,30.7,33.22,0,-39.1),(-17.4,30.12,33.31,0,-39.1),(-10,28.89,31.78,0,-38.2),(-4,24.2,24.2,0,-37),(1,17.11,18,0,-35)]
  profile(rows,primary,n=30,k=2.92)
  for j in range(3):
   y=-34+j*12.7;z=-4+j*5.25
   with frame((0,y,z),(18,0,0)):
    profile([(-8,29.65,16),(-4,30.46,16.85),(1,29.55,14.46),(6,26.63,10.07),(9,18,6)],primary if code!='S'or j%2 else gold,n=24,k=2.7)
    loop((0,0,-5.91),30,16.87,1.47,hi if code=='S'else dec,n=27,k=2.7)
  for s in (-1,1):
   pole((24*s,0,0),(32.2*s,0,0),12.17,darkgold,n=20,edge=1.)
   pole((30.3*s,0,0),(33.77*s,0,0),9.83,dec,n=18,edge=.8)
   pole((33.5*s,0,0),(34.4*s,0,0),6.71,secondary,n=14)
   if micro:
    for i in range(5):
     y=-50+15*i;orb((29.89*s,y,-22),1.62,hi,9)
  if code=='S':drip((0,-71,-15.2),6.06,ruby)
  if code=='K':sweep([(-22,-48,-6),(-12,-58,-5),(0,-64,-6),(12,-58,-5),(22,-48,-6)],1.47,bronze,8,3)
def greave(code,side,ank,knee,yaw=0):
 primary,secondary,dec,hi=bodycol(code)
 a,b=V(ank),V(knee);L=(b-a).length
 s={'G':1.0,'K':.89,'S':.688}[code]
 with piece('Greave '+str(side)+' · calf',a,align(b-a)@rot((0,0,yaw)),s,rate=.245):
  h=L/s
  profile([(-7,22,25),(15,25,25),(h*.59,29,32),(h-4,24,26)],carbon,n=24)
  for z in (2,9,16,23,h-23,h-16,h-9):
   band((0,0,z),27.6,4.2,gun,b=1)
  rows=[(10,41.2,42,0,-4.6),(13,43.4,44,0,-4.4),(23,43.1,44.5,0,-3.7),(h*.29,39.7,40.5,0,-2.1),(h*.52,36.4,37.7),(h*.67,37.6,40.9,0,1.9),(h*.798,37.3,39.2,0,3.2),(h*.857,34.9,36.42,0,2.6),(h*.891,32.2,33,0,2)]
  # Angel's pointed, fitted armour tapers to the instep.
  if code=='S':
   rows=[(z,rx*(.695+.214*z/h),ry*(.745+.177*z/h),*tail)for z,rx,ry,*tail in rows]
  v=wrap(rows)
  profile(rows,primary,n=39)
  for z,w,metal in [(13.92,2.82,dec),(18.5,1.25,hi),(h*.856,2.94,dec),(h*.831,1.1,hi)]:
   ringrow(v,z,w,metal)
  for sg in (-1,1):
   # cast side ribs, mechanical piston and aft panel lines
   edge=[(sg*1.42,16.83),(sg*1.46,h*.28),(sg*1.21,h*.51),(sg*1.09,h*.73),(sg*1.23,h*.842)]
   trimline(v,edge,3.24,darkgold,3)
   trimline(v,edge,1.95,dec,3,2.)
   trimline(v,[(sg*1.61,20),(sg*1.48,h*.43),(sg*1.43,h*.62),(sg*1.42,h*.84)],1.18,secondary,3,.29)
   u,w=v(2.25*sg,18,.3),v(2.52*sg,h*.76,1.53)
   pole(u,w,4.4,darkgold,n=12);pole(mix(u,w,.08),mix(u,w,.68),4.7,gun,n=12,edge=.46)
   pole(mix(u,w,.64),mix(u,w,.95),3.72,steel,n=12)
   if micro:
    for t in (.11,.19,.62,.69,.94):pole(mix(u,w,t-.021),mix(u,w,t+.021),5.13,dec,n=10,edge=.37)
   for z in [h*.22,h*.47,h*.79]:
    orb(v(1.31*sg,z,1.3),2.24,hi,10)
   if code=='G':
    # Polished baroque inlay with mirrored volutes on each side.
    curl(v,.68*sg,h*.405,1.1,h*.483,-sg,2.27,ivory)
    curl(v,.85*sg,h*.704,.68,h*.235,sg,1.56,gold)
    engrave(v,[(sg*1.25,21),(sg*.92,28),(sg*.52,29),(sg*.25,h*.29),(0,h*.34)],2.42,dec)
    trimline(v,[(0,h*.31),(.21*sg,h*.414),(.17*sg,h*.545),(.33*sg,h*.661),(.77*sg,h*.68)],1.84,hi)
    curl(v,2.02*sg,h*.45,.68,h*.42,sg,1.11,gold)
   elif code=='S':
    curl(v,.57*sg,h*.51,1.42,h*.583,sg,1.36,bright)
    trimline(v,[(sg*1.128,20),(sg*.52,37),(0,h*.4)],2.22,bright)
    trimline(v,[(sg*.8,h*.8),(sg*.51,h*.65),(.04*sg,h*.51)],1.47,darkgold)
   else:
    curl(v,.87*sg,h*.596,1.038,h*.37,sg,1.63,bronze)
    pts=[(sg*1.4,h*.29),(sg*1.036,h*.318),(sg*.842,h*.389),(sg*.61,h*.341),(sg*.74,h*.27),(sg*.51,h*.235),(sg*.205,h*.27)]
    trimline(v,pts,2.43,darkgold,3,.03);trimline(v,pts,1.37,gold,3,1.87)
    for t in range(8 if micro else 4):
     z=h*(.22+t*.071);orb(v(1.669*sg,z,1.22),1.94,bright,8)
  for z in ([h*.30,h*.4,h*.50,h*.6]if code!='S'else[h*.33,h*.44]):
   trimline(v,[(t,z+3*cos(2*(t-pi)))for t in np.linspace(pi*.77,pi*1.23,8)],1.37,dec,2,.67)
  if code=='G':
   relief_wings(v(0,h*.693,3),.843,body='bird',fold=19)
   if side>0:scrollplate(v(0,h*.513,3),1.27,-9)
   else:relic(v(.641,h*.842,2),1.23,(9,-5,10),length=52)
  elif code=='S':
   drip(v(0,h*.425,2),9.56,ruby);finial(v,0,h*.659,h*.25,.79,bright)
  else:
   if side<0:streak(v(0,h*.515,3),1.23,(0,-9,0),bronze,bright)
   else:finial(v,0,h*.41,h*.37,1.06,bronze)
   for i in range(-2,3):orb(v(.31*i,h*.211,.61),1.94,dec,9)
def knee_cap(code,side,knee,yaw=0):
 primary,secondary,dec,hi=bodycol(code)
 sc={'G':1.,'K':.886,'S':.757}[code]
 with piece('Knee '+str(side)+' · reliquary',knee,(0,0,yaw),sc,rate=.28):
  joint(O,32,.94)
  for s in (-1,1):
   pole((s*21,-5,0),(s*37,-5,0),18,gun,n=19,edge=.73)
   pole((s*36,-5,0),(s*39,-5,0),14.62,dec,n=21,edge=1.0)
   pole((s*38,-5,0),(s*40,-5,0),11.6,secondary,n=18,edge=.78)
   pole((s*39,-5,0),(s*40.8,-5,0),6.25,steel,n=10)
  f=(0,-25,1)
  orb(f,(36.25,22.6,35.52),darkgold,30)
  orb((0,-29,1),(35,21.2,34.25),primary,32)
  loop((0,-37,1),32.24,31.77,2.94,dec,(90,0,0))
  loop((0,-39,1),30.1,30.01,.91,hi,(90,0,0))
  if code=='G':
   if side<0:omega((0,-50,1),1.39,(0,-9,0))
   else:
    for a in range(-2,3):
     t=radians(a*32);pole((11*sin(t),-49,2+11*cos(t)),(24*sin(t),-45,2+24*cos(t)),3.,gold,.26,n=8)
    skull((0,-50,-4.65),k=1.29,m=ivory);loop((0,-49,-1),15.6,15.67,1.72,gold,(90,0,0))
    relic((29,-40,-6),1.01,(10,69,5),length=47)
  elif code=='S':
   wreath((0,-48,0),20.14)
   drip((0,-54,1),12.62,ruby)
   bladepath([(0,-44,13),(0,-39,28),(0,-26,53)],[18,15,.12],5,gold,bright)
  elif side>0:
   for s in (-1,1):
    for z in [0,-9]:
     sweep([(0,-51,-11+z),(.354*s*36,-48,-3+z),(s*28,-44,22+z)],2.41,bright,9,2)
    curl(ribs(-46),15.7*s,6,28,22,s,1.67,bronze)
   teethplate((0,-51,1),11)
  else:
   relief_wings((0,-48,2),.727,(0,0,0),'skull',fold=21)
def thigh(code,side,hip,knee):
 primary,secondary,dec,hi=bodycol(code)
 sc={'G':1.03,'K':.93,'S':.731}[code]
 a,b=V(knee),V(hip)
 M=align(b-a)
 with piece('Thigh '+str(side)+' · cuisse',a,M,sc,rate=.214):
  h=(b-a).length/sc
  pole((0,0,1),(0,0,h+2),24.2,carbon,28.65,n=22)
  rows=[(14,31.65,30.29),(22,35.6,35.28),(.42*h,38.68,39.57),(.57*h,39.7,40.53),(.859*h,38.75,39),(.96*h,31.8,33)]
  profile(rows,primary,n=32);v=wrap(rows)
  for z,m,r in [(19,dec,3.0),(26,hi,1.09),(.87*h,dec,2.92),(.78*h,secondary,1.23)]:ringrow(v,z,r,m)
  for sg in (-1,1):
   curl(v,.649*sg,.51*h,1.21,h*.414,sg,1.96,hi if code!='K'else bronze)
   trimline(v,[(sg*2,20),(sg*1.72,h*.43),(sg*1.41,h*.69),(sg*1.44,h*.85)],2.26,dec)
   if code=='K':
    for i in range(4):
     trimline(v,[(sg*1.33,.67*h-7*i),(sg*.66,.52*h-7*i),(0,.47*h-7*i)],1.63,bronze)
   if code=='S':
    for i in range(3):trimline(v,[(1.05*sg,.547*h+i*8),(.273*sg,.432*h+i*8),(0,.424*h+i*8)],1.52,bright)
  for j in range(7):orb(v(pi*.6+j*.36,.759*h,1.),2.27,steel,9)
def leg(code,side,hip,knee,ank,yaw,tilt=0,bank=0):
 foot(code,side,ank,yaw,tilt,bank)
 greave(code,side,ank,knee,yaw*.65)
 thigh(code,side,hip,knee)
 knee_cap(code,side,knee,yaw*.679)
def arm_sleeve(code,label,shoulder,elbow,wrist,twist=0,bulk=1):
 primary,secondary,dec,hi=bodycol(code)
 if code=='K':primary=red;secondary=wine
 sc={'G':1.,'K':.92,'S':.67}[code]*bulk
 arm,el,wr=map(V,(shoulder,elbow,wrist))
 with piece(label+' · pauldron joint',el,across(el,arm),sc,rate=.295):
  h=(arm-el).length/sc
  joint(O,22.5,1.0)
  pole(O,(0,0,h),18.83,carbon,23.)
  profile([(12,21,22),(18,25,25),(h*.54,27,26.2),(h*.88,28,28),(h,24,23)],primary,n=26)
  for z in (16,22,h*.68):band((0,0,z),26 if z<h*.67 else 28,3.34,dec,n=24)
  band((0,0,5),22.4,4,steel)
 with piece(label+' · bracer',wr,align(el-wr)@rot((0,0,twist)),sc,rate=.261):
  h=(el-wr).length/sc
  pole((0,0,-4),(0,0,h),18.5,gun,17.7,n=22)
  joint(O,17.5)
  rows=[(1,18.31,18.93),(h*.114,21.32,21.49),(h*.4,24.68,25.13),(h*.754,29.23,29.37),(h*.843,28.93,28.02),(h*.96,22.81,23.13)]
  profile(rows,primary,n=29);v=wrap(rows)
  for z,r,m in [(h*.111,2.56,dec),(h*.194,1.11,hi),(.742*h,2.93,dec),(.68*h,1.19,hi)]:ringrow(v,z,r,m)
  for s in (-1,1):
   curl(v,1.1*s,h*.481,1.15,h*.45,-s,1.53,hi)
   trimline(v,[(1.64*s,.145*h),(s*1.85,h*.46),(s*2.2,h*.72)],1.73,dec)
   curl(v,s*2.45,h*.44,.87,h*.4,-s,1.12,dec)
   for i in range(3):orb(v(s*(.24+i*.26),.218*h,.73),1.57,hi,9)
  if code=='S':drip(v(0,.457*h,2),9.6,ruby)
  if code=='K':streak(v(0,h*.454,2),.706,(0,0,0),bright,leather)
  if code=='G':finial(v,0,h*.451,h*.471,1.45)
def hand(pos,orient,sc,m,reverse=False,openhand=False):
 # Fist around a local vertical sword hilt. Individual phalanges and thumb.
 with frame(pos,orient,sc):
  if openhand:
   orb((0,0,0),(17,9.3,18),gun,n=20)
   orb((0,-4,0),(16.95,7.1,16.3),m,n=20)
   for j in range(4):
    x=(j-1.5)*6.28
    sweep([(x,-11+abs(x)*.19,-1),(x*1.08,-10.37+abs(x)*.19,-8),(x*1.23,-8.21+abs(x)*.19,-13)],1.17,bright,7,1)
   for i in range(4):
    k=i-1.5;L=[22,27,29,26][i]
    a=V((k*6.77,-2,-9+.42*k*k));b=V((k*11,0,-12-.56*L));c=V((k*13,6,-10-L))
    for u,v in [(a,b),(b,c)]:
     pole(u,v,3.2,gun,2.78,n=10);pole(mix(u,v,.14),mix(u,v,.89),3.74,m,3.17,10,.68)
     orb(v,3.1,m,10)
    orb(a,(3.41,4.79,4.21),gold,10)
   from regalia import angel_gauntlet
   angel_gauntlet()
   sweep([(-12,0,5.9),(-20,-1,.4),(-26,2.5,-7.3),(-26,8,-11.4)],[5.48,4.7,4.1,2.32],m,10,2)
   return
  s=-1 if reverse else 1
  orb((s*4,2.5,0),(17.67,13.28,19),carbon,18)
  orb((s*8,0,0),(15.49,14.1,18.9),m,18)
  for j in range(4):
   z=13.8-j*8.98
   a=V((s*11,-7.64,z));b=V((s*2,-13.21,z-.52));c=V((-s*9,-10.88,z-1.06));d=V((-s*13,-3.05,z-.65))
   for i,(u,v)in enumerate(((a,b),(b,c),(c,d))):
    pole(u,v,4.15,carbon,n=9);pole(mix(u,v,.026),mix(u,v,.879),4.55,m,4.22,n=10,edge=.77)
    orb(u,4.9 if not i else 4.38,m,10)
   if micro:orb((b.x,b.y-4.07,b.z),1.42,bright if m==sun else steel,8)
  sweep([(s*13.1,-2,13),(s*8,-8,18),(1,-13,15),(-s*7.79,-16.9,7.11)],[7,6.6,5.2,4.22],m,12,3)
