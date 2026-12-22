"""Hand-drawn relief paths. Geometry uses the same local spaces as the carrier plates."""
from core import *
from ornament import *
garnet=make('IX | Vermilion glass','EF2746',.23,.176,.38,.3,.02)
arc=make('V | Sky glint','8DEDE8',.25,.245,.56,.46,.033)
coil=make('XIII | Induction core','FF7F26',.34,.34,1.16,.12,.031)
lapis=make('XIII | Deep enamel recess','0C265B',.472,.313,coat=.21)
green=make('V | Nephrite medallion','0F5355',.46,.236,coat=.36)
steelblue=make('IX | Sword fuller','49586A',.81,.264)
def oblique_crest():
 # Nested hand-plate with angled wings, inset gem and paired recoil rails.
 with frame((0,-44.1,29),(17,0,0)):
  outline=[(-28,5),(-22,12),(0,15),(22,12),(28,5),(26,-3),(19,-9),(0,-14),(-19,-9),(-26,-3)]
  for n,(factor,metal) in enumerate([(1,darkgold),(.923,gold),(.811,lapis)]):
   panel([(x*factor,z*factor) for x,z in outline],metal,3.4,(0,-1.66*n,0),bevel=.69)
  relief_wings((0,-5,0),.534,(0,0,0),'bird',bright,gold,9.8)
  jewel((0,-9,1.7),3.73,ruby)
 for s in (-1,1):
  sweep([(s*34,-21,21),(s*32,-27,27),(s*26,-33,30),(s*18,-28,37)],1.44,bright,7,3)
  for k in range(3):
   x=s*(19.5+k*4.85);z=33.6-k*1.79
   sweep([(x,-17,z),(x,-10,z+2.9),(x,-2,z+3.66)],1.74,navy,8,2)
  cube((s*33,-18,6),(7.2,19.5,19.2),gold,2.76)
 for x in (3.64,23.44):
  for m,r in [(darkgold,9.29),(gold,8.36),(coil,4.12)]:
   loop((x,-63.21,-29.1),r,r,.617,m,(90,0,0),n=18)
  pole((x,-63.11,-29.1),(x,-63.31,-29.1),2.21,ember_glow,n=14)
ember_glow=make('XIII | Muzzle shadow','6C1E12',.11,.51,.085,.01,.0)
def flame_tongues():
 # Windswept, asymmetrical sheets curl on both sides of the raised steel core.
 # Cubic sweep with graded warm edges; flame widths never use circular tube profiles.
 rng=random.Random(36)
 def lick(points,half,phase,secondary=False):
  p=list(map(V,points))
  n=10 if lite else 21
  curve=[cat(p,t/n) for t in range(n+1)]
  rows=[]
  for j,center in enumerate(curve):
   t=j/n;d=(curve[min(n,j+1)]-curve[max(0,j-1)]).normalized()
   w=Y.cross(d).normalized();v=d.cross(w).normalized()
   angle=.39*sin(phase+7*t)+.17*sin(13*t)
   w,v=(w*cos(angle)+v*sin(angle)),(-w*sin(angle)+v*cos(angle))
   h=max(.06,cat(half,t))
   rows.append([center+w*(h*x)+v*(h*y) for x,y in [(-1,0),(-.77,-.22),(-.39,-.37),(.12,-.396),(.49,-.292),(.8,-.179),(1,0),(.68,.262),(.14,.36),(-.42,.32),(-.8,.21)]])
  def hue(j,k):
   t=j/n
   if t>.79:return ember_glow if secondary else dark_fire
   if k in (0,5,6,10):return dark_fire if t>.55 else orange
   if k in (1,4,7,9) or t>.58:return orange if t<.71 else vermilion
   return radiance if t<.34 and not secondary else molten
  stitch(rows,orange,bands=hue)
 for i,(z,h,reach) in enumerate([(54,89,31),(91,85,52),(139,116,49),(193,68,36),(227,125,58),(280,90,37),(325,90,23)]):
  y=rng.uniform(-2,3)
  a=rng.uniform(.38,.74)
  pts=[(7,y,z),(16,y-1,z+.16*h),(.63*reach,y+6,z+.32*h),(.96*reach,y-.7,z+a*h),(.71*reach,y-5,z+.82*h),(reach+2+7*sin(3.8*i),y+3,z+h)]
  lick(pts,[3.8,10.2,10.29,6.69,2.59,.068],i*1.944)
  if i in (0,2,4):
   x=reach*.87;v=z+a*h
   lick([(x-8,y,v-8),(x+6,y-2,v+4),(x+19,y-1,v+10),(x+23,y+2,v+24),(x+20,y,v+33)],[5.1,8.2,4,2,.1],i*2.7,True)
 for i in range(5):
  z=56+i*64;h=rng.uniform(34,69)
  lick([(-8,0,z),(-16,-2,z+h*.44),(-22-4*(i%2),0,z+h*.73),(-18,2,z+h)],[4.8,6,3.1,.07],1.4*i)
dark_fire=make('XIII | Fire shadow','9C1A12',.16,.48,.1,grain=0)
vermilion=make('XIII | Fire red','E4450A',.16,.38,.51,grain=0)
orange=make('XIII | Flame body','FF7808',.085,.415,.81,grain=0)
molten=make('XIII | Liquid amber','FFB11F',.15,.296,1.47,grain=0)
radiance=make('XIII | Flame centre','FFEE90',.13,.33,2.16,grain=0)
def gorget_v(v):
 # Eight chased plaques below the open neck ring, matched to the lamellae.
 for z,r,m in [(22,3.08,darkgold),(23.82,1.49,bright),(38.5,2.7,darkgold),(39,1.4,bright),(46,1.54,bronze)]:
  sweep([v(t,z+5.6*abs(sin(t)),3)for t in np.linspace(-1.06,1.06,26)],r,m,8,2)
 for j in range(-3,4):
  t=.227*j; z=31+5.6*abs(sin(t))
  with frame(v(t,z,3.91),(5,2*j,57.296*t)):
   path=[(-7.44,-7.74),(7.44,-7.74),(7.01,7.82),(-7.01,7.82)]
   panel(path,gold,3.16,bevel=.78)
   panel([(.808*x,.8*h) for x,h in path],ox,2.89,(0,-1.54,0),bevel=.7)
   stud((0,-2.86,0),2.43,bright,bronze)
   sweep([(-5,-3.11,1),(0,-3.47,-4.72),(5,-3.11,1)],.634,bronze,6,1)
 with frame((0,-59.83,32.03),(6,0,0)):
  teethplate(O,12.94)
  jewel((0,-4.7,0),8.24,green)
  streak((0,-9.5,0),.276,None,ivory,bronze)
 # Padded collar fastened above a dark velvet neck seal.
 for j,(z,r,metal) in enumerate([(41,2.8,leather),(45,1.43,bronze),(49,1.15,gold),(53,1.27,bronze)]):
  sweep([v(t,z+6*abs(sin(t)),4) for t in np.linspace(-.94,.94,28)],r,metal,8,2)
 for s in (-1,1):
  for offset in (0,1):
   a=[(s*5,-58,42+offset*3),(s*19,-56,45.3+offset*3),(s*33,-48.2,51+offset*3),(s*36,-29,55+offset*3)]
   sweep(a,1.28 if offset else 2.21,bright if offset else leather,7,4)
ox=make('V | Burgundy insets','681927',.29,.42,coat=.13)
def lion_flight():
 # A narrow silver reliquary, a blood-drop between the extended primaries.
 for i in (-1,1):
  for j in range(5):
   p=[(i*(6-j*.28),-6,24-2*j),(i*(13+j),-6,27-3.4*j),(i*(23+4*j),-3,39-4.13*j)]
   bladepath(p,[1.27,3.62,.084],1.36,bright,gold,Z,3)
 drip((0,-8.3,23),7.12,garnet)
 for s in (-1,1):
  sweep([(s*5.39,-3.82,46),(s*5.46,-3.63,62),(s*2.94,-4.35,84),(s*2.97,-4.15,168)], [.96,.797,.46,.083],steelblue,7,3)
  sweep([(s*1.4,-4.12,52),(s*2.12,-4.48,72),(s*1.39,-4.3,124)], [.27,.64,.06],gold,7,2)
 for z in (54,62,70):
  jewel((.3,-4.6,z),2.25 if z!=62 else 3.08,garnet)
def dao_runes():
 # Inset lightning channel in the single-edged blade and a jade thumb guard.
 for f in (-1,1):
  for i in range(5):
   t=i/5
   x=4.15+10*t*t;z=53+i*12.85
   with frame((x,4.39*f,z),(0,9*t,180 if f>0 else 0)):
    sweep([(-3.21,-.39,3.45),(.1,-.25,2),(3.03,-.39,3.84),(1.08,-.39,-2),(3.31,-.13,-3.71)],.674,arc,5,1)
  path=[(2,4*f,37),(4,4*f,63),(15,4.9*f,113),(37,4.9*f,166),(65,4.7*f,210),(94,3.76*f,244),(124,1.12*f,266)]
  sweep(path,[1.16,1.03,.94,.88,.661,.27,.028],arc,6,4)
  for i in range(2):
   pole((-14+i*26,6*f,14),(-13+i*26,8.4*f,14),4.56,bronze,4,10,.37)
 for s in (-1,1):
  with frame((s*21,-4,23),(0,s*-19,0)):
   jewel((0,-4.8,0),5.7,green)
def angel_gauntlet():
 for s in (-1,1):
  sweep([(s*6,-8.97,12),(s*11,-10.9,5),(s*12,-9.42,-.9),(s*7,-10.52,-8)],1.24,bright,7,3)
  for j in range(2):
   bladepath([(s*2,-11,2),(s*6,-11.5,4+3*j),(s*9,-10.73,9+3*j)],[1.33,1.77,.05],1.03,gold,bright,X,2)
 drip((0,-11.51,0),5.14,ruby)
