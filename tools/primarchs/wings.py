"""Swept feather vanes grouped for a two-joint flapping rig on each side."""
from core import *
white0=make('IX | White coverts','EDE8E0',.021,.683,grain=.079)
white1=make('IX | Icy primary','BFC8DC',.015,.725,grain=.081)
white2=make('IX | Lilac half-tone','939EB8',.029,.731,grain=.079)
white3=make('IX | Muted feather shade','706D86',.037,.766,grain=.12)
spine=make('IX | Feather spines','E3E0D9',.061,.564,grain=.051)
barb=make('IX | Cold barbs','B2B7C7',.15,.479,grain=.051)
# Values follow the two visible wing arcs independently. Secondary rows are
# built both ventrally and dorsally, with arched and tapered overlapping vanes.
left=[(-158,966),(-193,954),(-209,921),(-213,875),(-211,827),(-205,783),(-198,737),(-188,701),(-173,661),(-162,629),(-158,605),(-149,579),(-141,559),(-131,542),(-113,521),(-93,503),(-79,489),(-66,474),(-44,463),(-22,453)]
right=[(421,740),(472,781),(502,744),(516,704),(504,674),(492,652),(479,626),(459,604),(442,582),(421,561),(395,540),(366,522),(339,502),(309,479),(276,459),(248,445),(218,434),(191,426),(161,422),(134,426),(105,432)]
def feather(a,b,w,bend,col,layer,sg,j):
 a,b=V(a),V(b);vec=b-a;length=vec.length
 if length<5:return
 direction=vec.normalized();across=Y.cross(direction).normalized()
 control=(a+b)*.5+bend*across+Y*(length*.042)
 def point(u):
  return a*(1-u)**2+control*(2*u*(1-u))+b*u*u
 W=w*rand(.94,1.03)
 def pos(u,k=0,d=0):
  n=Y.cross(mix(control-a,b-control,u)).normalized()
  width=W*(.39+.61*max(0,sin(pi*(.058+.889*u)))**.66)*(.998-.96*u**(5.2 if layer==0 else 5.8))
  if layer==0 and j<5:width*=1-.213*u
  elif layer==0:width*=1+.12*u
  if layer>=2:
   width*=1+.154*u+.29*max(0.,sin(pi*max(0.,(u-.52)/.48)))
  elif layer==1:
   width*=1+.186*sin(pi*max(0.,(u-.48)/.52))
  down=.174*W*k*k+.035*W*k*sin(u*7+j*.713)
  return point(u)+n*(k*width)+Y*(down+d*min(1.3+W*.085,width*.7))
 pts=[];ribs=[];N=detail((19 if layer==0 else (12 if layer==1 else 9)),5)
 notch=(j*7+4)%(N//2)+N//2-2
 cross=[(-1.,0),(-.76,-.6),(-.31,-.81),(0,-1.),(.4,-.81),(.79,-.51),(1.,0),(.64,.6),(0,.812),(-.64,.6)]
 if lite and layer>=2:cross=[(-1.,0),(0,-1.),(1.,0),(0,.814)]
 for k in range(N+1):
  u=k/N
  rows=[]
  for x,d in cross:
   if layer==0 and j%3!=1 and k==notch and x*sg>.9:x*=.64
   if layer==0 and k==notch+3 and x*sg<-.94:x*=.78
   rows.append(pos(u,x,d))
  pts.append(rows)
 def barbcolor(k,i):
  if i in (0,5,9) and len(cross)>4 and k<N*.77:return white2 if layer>0 else white3
  if i in (2,3,7,8) and k>N*.41 and len(cross)>4:return white0 if col!=white2 else white1
  return col
 stitch(pts,col,bands=barbcolor)
 # Quill and tapered diagonal grooves are physical relief, not a flat texture.
 if not lite or layer==0:
  for face in ((-1,1) if layer==0 and not lite else (-1 if sg==1 else 1,)):
   us=np.linspace(.018,.964,18 if micro else 7)
   sweep([pos(u,0,face*.99)for u in us],[(.97-u*.898)*min(1.71,W*.102)+.098 for u in us],spine if layer<2 else white0,6,1)
 if micro and layer<2:
  for z in range(1,15 if layer==0 else 8):
   u=z/(17 if layer==0 else 10.1)
   for d in (-1,1):
    e=.091 if layer==0 else .144
    q=[pos(u,d*.075,-.91),pos(u+e*.39,d*.51,-.79),pos(min(.967,u+e),d*.946,-.25)]
    sweep(q,[.24,.57 if layer==0 else .351,.053],white2 if z%2 else spine,4,1)
def arc(s,t):
 if s<0:
  p=[(-103,83,702),(-93,86,647),(-75,88,604),(-51,78,555),(-19,65,511),(22,63,469)]
 else:
  p=[(285,96,614),(240,86,599),(193,82,592),(164,66,572),(113,56,518),(57,56,478)]
 return cat(list(map(V,p)),t)
def tip(s,t):
 pts=left if s<0 else right
 w=cat([V((x,(79+sin(i*.28)*16 if s<0 else 79-sin(i*.25)*17),z))for i,(x,z)in enumerate(pts)],t)
 w.y+=38*(1-t)**2+(23 if s<0 else 47)*sin(pi*t)
 return w
def wing(s):
 side='Right'if s<0 else 'Left'
 points=left if s<0 else right
 with piece(side+' wing · carpals and primaries',rate=.244):
  p=[arc(s,t)for t in np.linspace(0,1,12)]
  sweep(p,[6+j*1.69 for j in range(len(p))],white2,15,2)
  for j in reversed(range(len(points))):
   t=j/(len(points)-1)
   a=arc(s,t*.948);b=tip(s,t);a.y+=j*.64
   w=(18 if s>0 else 15.8)*(1+.32*sin(t*pi))*(1.03 if j<12 else .912)
   if j<4:w*=.815
   feather(a,b,w,(-30 if s<0 else -24)*(1.2-t)*(.69 if j>1 else .96)*(1 if s<0 else -.7),[white1,white0,white1,white1][j%4],0,1,j)
 for layer,count in [(1,24),(2,26),(3,23)]:
  with piece(side+' wing · coverts '+str(layer),rate=.19):
   for sign in (-1,1):
    for j in reversed(range(count)):
     t=(j+.46)/count
     q=arc(s,t);end=tip(s,t);d=end-q
     ratio=[0,.608,.383,.215][layer]
     if j<4:ratio*=.81
     a=q+Y*(sign*(layer*3.01+2))
     a.z+=2+3.2*layer
     b=q+d*(ratio+rand(-.032,.042))+Y*sign*(layer*5+4.71)
     if layer>1:
      prev=arc(s,max(0,t-.037));b+=.66*(prev-q)
     W=([0,16.46,12.72,10.62][layer]if s>0 else [0,14.28,11.71,9.69][layer])
     feather(a,b,W,(-14.72 if s<0 else -12.96)*(1.27-t)/layer,[white0,white1,white0,white2 if layer==1 else white1][(j+layer)%4],layer,-sign,j)
 with piece(side+' wing · leading plumage',rate=.215):
  for j in range(31):
   t=.019+j*.0318;a=arc(s,t);b=arc(s,max(t-.186,.001))+V((s*8,1,20-7*t))
   if j<5:b.z+=21-3*j
   for sign in (-1,1):
    c=Y*sign
    feather(a+c*8,b+c*13,7.94+3*t,-6 if s<0 else 5,white0 if j%2 else white1,3,-sign,j)
  # Small fan of overlapping feathers at the joint
  for j in range(17):
   t=.42+j*.035
   q=arc(s,t)
   for f in [-1,1]:
    a=q+Y*(13*f)
    b=a+V((s*(11+7*sin(6*t)),16*f,-32+19*t))
    feather(a,b,10.02,-3,white1 if j%2 else white0,2,-f,j)
  # the socket sits behind the pauldrons
  with frame(arc(s,.972),(22,s*18,-7)):
   orb(O,(34,31,46),white2,16)
   for z in [-22,-14,9]:band((0,0,z),33,5.6,gold,30,n=24)
   for i in range(9):
    t=i*tau/9;orb((33*sin(t),30*cos(t),-12),3.1,bright,9)
