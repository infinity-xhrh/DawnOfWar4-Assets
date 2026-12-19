"""Three separate blade designs, grips, guards, fuel chain and bolt gauntlet."""
from core import *
from ornament import *
from armour import hand
ember=make('XIII | Embers','C03912',.26,.36,.37,.14,0)
flame=make('XIII | Solar orange','FF770C',.18,.32,.84,.13,0)
yellow=make('XIII | White hot blade','FFCE46',.16,.337,1.42,.13,0)
fire=make('XIII | Flame core','FFEE9B',.16,.292,2.28,.21,0)
smoke=make('XIII | Blackened tips','491516',.27,.581)
saber=make('V | Folded steel','667C8D',.7,.317,coat=.28)
def plume(curve,widths,smoky=False):
 p=list(map(V,curve))
 for j,(m,ratio) in enumerate([(smoke if smoky else ember,1.),(ember if smoky else flame,.81),(flame if smoky else yellow,.562),(yellow if smoky else fire,.266)]):
  if lite and j==3:break
  c=[cat(p,i/(len(p)-1)*(1-.093*j))-X*(widths[i]*.15*j)for i in range(len(p))]
  rr=[u*ratio for u in widths];rr[-1]=.091
  # offset identical tongues on both faces to stay visible in a turntable
  for s in ((1,)if j==0 else (-1,1)):
   seq=[u+Y*(s*w*.22*j)for u,w in zip(c,widths)]
   sweep(seq,rr,m,10,4,thin=.61,guide=X)
def flaming_sword():
 profile([(33,11.81,4.38),(43,14.96,5.36),(73,15.14,5.16),(165,15.32,5.12),(342,14.24,5.09),(363,11.18,4.19),(391,.12,.09)],flame,n=8,k=2.67)
 bladepath([(0,0,34),(0,0,76),(0,0,307),(0,0,346),(0,0,394)],[14.31,16.52,16.31,15.23,.19],6.94,yellow,fire,X,2)
 for s in (-1,1):
  sweep([(0,s*6.68,48),(0,s*6.41,128),(0,s*6.77,224),(0,s*6.26,339),(0,s*1.32,383)],[2.57,2.,1.64,1.07,.09],fire,8,2)
  sweep([(s*13,0,51),(s*16.37,0,138),(s*16.61,0,267),(s*15,0,352),(0,0,393)],[1.8,1.64,1.47,1.19,.08],yellow,8,2)
 for j,(z,h,w,k) in enumerate([(46,92,19,1.1),(84,89,26,1.18),(118,132,24,1.51),(149,87,20,1.47),(185,119,29,1.16),(213,80,21,1.36),(244,86,18,1.42),(269,72,16,1.21),(311,64,10,1.12)]):
  y=-3 if j%2 else 3
  plume([(6,y,z),(13+k*5,y+2,z+h*.264),(k*23,y+6,z+h*.48),(k*32,y+1,z+h*.689),(k*28,y-4,z+h*.83),(k*37,y+2,z+h)],[6,w*.76,w*.59,w*.355,w*.216,.05])
  if j in (1,2,4,6):
   plume([(23*k,y,z+h*.48),(32*k,y,z+h*.53),(44*k,y+1,z+h*.74),(49*k,y+1,z+h*.808)],[8.2,6.8,2.86,.051])
 for i in range(4):
  a=63+i*71
  plume([(-9,0,a),(-14,0,a+15),(-18,0,a+33),(-12,0,a+52)],[5.35,6.46,3.1,.032])
 # little fastening channels disappear under the fire
 for s in (-1,1):
  for f in (-1,1):
   pole((s*9,f*5,34),(s*10,f*4.8,122),2.64,darkgold,1.71,n=10)
   orb((s*10,f*5.32,124),2.82,bright,12)
 for s in (-1,1):
  panel([(s*x,z)for x,z in [(6,26),(28,34),(39,40),(44,35),(35,32),(34,24),(23,25),(17,17)]],gold,9,bevel=1.19)
  bladepath([(s*12,0,27),(s*29,0,32),(s*39,0,46)],[11,6,.15],4.03,bright,gold)
  jewel((s*26,-5,32),3.2,ruby)
 for f in (-1,1):relief_wings((0,7*f,32),.91,(0,0,180 if f>0 else 0),'bird')
def angel_sword():
 # Local +Z goes from grip to blade point, downward across the body.
 bladepath([(0,0,32),(0,0,55),(1.6,0,165),(1.81,0,199),(0,0,231)],[10.77,10.22,8.7,8.44,.066],4.21,steel,silver,X,2)
 for f in (-1,1):
  sweep([(0,3.96*f,39),(.61,4.236*f,134),(1.28,3.91*f,194),(0,1.34*f,223)],[.97,.76,.41,.03],bright,7,2)
  jewel((0,4.26*f,43),4.363,ruby,(0,0,180 if f>0 else 0))
 for s in (-1,1):
  for i in range(5):
   bladepath([(s*5,0,20-i*.62),(s*(18-i*1.44),0,19-i*3),(s*(33-i*1.97),0,3.31-5.12*i),(s*(39-2.5*i),0,-6.23-5.1*i)],[3.4,4.28,2.55,.061],2.94,gold,bright,Z)
  sweep([(s*8,-1,23),(s*24,-2.,18),(s*38,-2,4),(s*46,-2,-12)],[4.5,4.68,3.48,.32],bright,9,4)
 jewel((0,-4.2,23),7.33,ruby)
 drip((0,4.1,25),6.3,ruby)
def dao():
 points=[(0,0,30),(2,0,65),(13,0,115),(35,0,167),(63,0,212),(93,0,245),(127,0,267)]
 path=list(map(V,points));widths=[12.2,13.04,13.58,13.84,12.6,9.2,.095]
 bladepath(path,widths,4.688,saber,silver,X,6)
 for sign in (-1,1):
  path2=[V((x-3,4.09*sign,z))for x,y,z in points]
  sweep(path2[:-1],[1.64,1.51,1.24,.851,.422,.087],steel,8,5)
  for s in (-1,1):
   pole((s*8,3.7*sign,32),(s*8+3,3.66*sign,85),2.14,darkgold,.2,10)
  for j in range(3):jewel((.23+j,4.63*sign,40+j*10),3.07,teal,(0,0,180 if sign>0 else 0))
 for s in (-1,1):
  bladepath([(s*6,0,17),(s*22,0,23),(s*29,0,44)],[6.56,5.09,.081],4.3,bronze,bright)
  bladepath([(s*7,0,13),(s*22,0,16),(s*37,0,23)],[5.58,6.26,.046],5.6,gold,bright,Z)
  jewel((s*17,-6,20),4.28,teal)
 teethplate((0,-7,22),8.9);orb((0,0,17),(14,8,5),bright)
def sword(code,p,tip,sc=1,R=None):
 M=align(tip)if R is None else rot(R)
 with piece('Right · blade, guard and pommel',p,M,sc,rate=.302):
  length={'G':-77,'S':-64,'K':-61}[code]
  pole((0,0,length),(0,0,36),6.8,leather if code=='G'else wine if code=='S'else carbon,n=18)
  for j in range(13):
   z=length+5+(22-length)*j/13
   band((0,0,z),7.1,2.61,darkgold if j%4 else gold,n=15,tilt=(0,8,0))
  for z in (length+1,length+5,-21,18,22,27,31):band((0,0,z),9.19,3.39,gold if z%2 else bright,n=14)
  orb((0,0,length-6),(10,10,9),gold,16)
  if code=='G':flaming_sword()
  if code=='S':angel_sword()
  if code=='K':
   dao()
   for s in (-1,1):pole((0,0,length-8),(16*s,0,length+1),6,bright,.39,10)
  jewel((0,-8,length-7),5.2,teal if code=='K'else ruby)
 with piece('Right · gauntlet and fingers',p,M,sc,rate=.28):
  hand(O,(0,0,180)if code=='S'else None,1.13 if code=='G'else .92,blue if code=='G'else sun if code=='S'else red,reverse=code=='S')
def dominion(p):
 # Four armoured digits project over a twin bolter and its curved feed.
 with piece('Left · Hand of Dominion',p,(8,0,-13),rate=.287):
  orb((0,-6,4),(36.1,37.6,27.5),gun,28)
  orb((0,-4.1,13.4),(38.74,41.17,25.1),blue,28)
  for j in range(4):
   l=j-1.5;z=8.-l*l*2.3;x=l*18.1
   pts=[(x,-23,z+.82),(x*1.11,-41,z+2.5),(x*1.14,-55,z-5.75),(x*1.07,-53,z-17.8),(x*.98,-44,z-24.9)]
   for k,(a,b)in enumerate(zip(pts,pts[1:])):
    a,b=V(a),V(b);r=[9.72,9.25,8.62,7.13][k]
    pole(a,b,r*.84,gun,n=13)
    with frame(a,align(b-a)):
     L=(b-a).length
     profile([(.6,r*.87,r*.9),(1.45,r*.95,r),(L*.71,r*.948,r*.96),(L*.873,r*.79,r*.849)],blue if k<3 else azure,n=14,k=3.7)
     if k in(0,1):band((0,0,1.46),r*.975,1.63,azure,k=3.25,n=16)
    orb(a,(r*.855,r*.862,r*.866),gun,12)
   orb((x,-32,z+10.69),2.1,bright,10)
  sweep([(-21,-1,4),(-36,-10,2),(-41,-27,-5),(-37,-34,-13),(-28,-36,-19)],[12,12,10,9,7],blue,12,3)
  # Top armour shroud, gold relief in the same orientation as the weapon.
  with frame((0,23,21),(69,0,0)):
   profile([(-34,33,14),(-29,43,21),(0,42,24),(29,39,22),(36,30,12)],blue,n=26,k=2.9)
   for z in (-24.5,22.9):loop((0,0,z),42.9,21.44,2.59,gold,n=30,k=2.9)
   relief_wings((0,-25,0),.95,None,'bird',fold=14)
   for s in (-1,1):
    for i in [-1,0,1]:orb((s*38,-15,i*14),2.48,bright,10)
  cube((6,-8,-24),(52,69,28),carbon,4.4)
  cube((14,-14,-21),(42,65,24),gun,2.89)
  for j in range(2):
   x=3.64+j*19.8;z=-29.1
   pole((x,-10,z),(x,-60,z),9.37,steel,n=20,edge=1.05)
   for y in (-31,-39,-50):
    pole((x,y,z),(x,y-3,z),10.03,gun,n=18,edge=.68)
   pole((x,-58,z),(x,-62,z),9.87,silver,n=18,edge=.54)
   pole((x,-62,z),(x,-62.8,z),6.94,ink,n=18)
   loop((x,-63,z),6.6,6.6,.71,steel,(90,0,0),n=21)
  cube((31,24,-19),(16,24,32),blue,2.77)
  # Slightly twisting feed ribbon made from separate links.
  path=list(map(V,[(25,0,-29),(31,-14,-53),(58,-4,-94),(48,17,-118),(17,37,-122),(-6,49,-94),(-13,54,-58),(-9,47,-23)]))
  sweep(path,8.21,carbon,11,3)
  for j in range(18):
   t=(j+.512)/18.;pos=cat(path,t);vec=cat(path,min(1,t+.025))-cat(path,max(0,t-.025))
   with frame(pos,align(vec,Y)):
    cube(O,(21,16.23,11.7),gun,1.51)
    cube((0,-.56,.7),(15.5,17.4,7.96),steel,1.31)
    for s in (-1,1):
     pole((s*7,0,.24),(s*11.34,0,.24),3.63,bras,3.19,n=9,edge=.51)
def scabbard(p):
 with piece('Left · White Tiger scabbard',p,(1,4,-8),rate=.255):
  # The polished throat is clasped by the second hand.
  rot1=align((1,.124,-.22),Z)
  with frame(O,rot1):
   pole((0,0,-26),(0,0,16),11.75,darkgold,n=16,edge=1.18)
   for z in (-26,-23,-16,-12,9,19,29):band((0,0,z),15.03,3.31,bright,10.2,k=3.2)
   profile([(-20,13.67,8.3),(24,15.8,10.2),(37,15.27,9.27)],carbon,n=22,k=3.3)
   hand(O,(0,0,180),1.16,red,reverse=True)
  curve=[(18,0,-5),(43,5,-14),(82,17,-21),(131,42,-18),(172,65,-11),(203,89,7),(234,110,28)]
  sweep(curve,[14.82,16,16,14.65,14.37,13.23,9.74],carbon,15,4,thin=.685,guide=Z)
  path=list(map(V,curve))
  for s in (-1,1):
   sweep([p+Z*(s*13)-Y*2 for p in path],1.76,bronze,8,4)
  for t in (.046,.09,.15,.455,.502,.89,.96):
   v=cat(path,t);M=align(cat(path,t+.01)-cat(path,t-.01),Z)
   with frame(v,M):
    band(O,17.1,5.16,bright,12,n=18)
  for j in range(4):
   a=cat(path,.21+j*.166)
   sweep([a-Y*10-Z*5-X*5,a-Y*12-Z*1,a-Y*11+Z*6+X*11],1.76,bright,7,3)
  tassel((44,-8,-22),1.03,(0,-19,0),red)
