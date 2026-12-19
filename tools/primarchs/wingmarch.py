"""Anatomical ground rig for the playable angel. The tabletop dive is kept in wings.py.
The carpal joint is high and forward, the long primaries point down behind the pauldrons.
Each fan root pivots at its own wrist. Short coverts remain free to slide over the vanes.
All measures in this file are centimetres, in the Blender rig frame."""
from core import *
from wings import feather,white0,white1,white2,white3,spine
# Root at the thoracic plate. Folded elbow, wrist and long outer feather flex origin.
pivots={'wing':(17,32,251),'elbow_wing':(60,71,308),'pinions':(102,58,381),'bladelets':(126,104,241)}
# Leading edge seen from the back, from the wrist pad to the thoracic shield.
rail=[(105,61,387),(95,58,390),(85,57,382),(77,63,362),(68,68,340),(60,73,319),(48,71,304),(38,63,294),(29,55,280),(21,42,264),(17,32,251)]
# All long primaries sweep backward and slightly inward, as on a resting bird.
# The first three blades overhang the rest. Shorter secondaries form a broad overlapping fan.
tips=[(148,152,151),(139,164,113),(126,174,89),(113,176,81),(102,173,82),(91,165,93),
      (82,158,105),(74,148,115),(65,141,126),(57,132,136),(49,124,146),(43,117,157),
      (38,111,167),(34,105,177),(30,100,188),(27,94,197),(24,92,206),(21,88,213),
      (17,85,218),(14,81,223),(12,76,227),(11,73,231)]
def point(s,v):return V((v[0]*s,v[1],v[2]))
def line(s,pts,t):return point(s,cat([V(v) for v in pts],sat(t)))
def groundwing(s):
 side='Right' if s<0 else 'Left'
 def wrist(t):return line(s,rail,t)
 def end(t):return line(s,tips,t)
 # The wing structure is cupped by the back, with the alula hugging the inside fold.
 with piece(side+' wing · brachium',rate=.247):
  p=[wrist(t) for t in np.linspace(0,1,24)]
  sweep(p,[5.3+8.3*sin(k*pi/23)**.501 for k in range(24)],white2,13,2)
  with frame(wrist(.971),(37,s*27,s*23)):
   orb(O,(19.1,20.3,23.8),white2,16)
   for z in (-12,-5.4,3.1):
    band((0,0,z),17.85,3.41,gold,17.3,n=24)
   for i in range(8):
    t=i*tau/8;orb((17.9*sin(t),18.1*cos(t),-8.23),1.98,bright,9)
 for group,(first,stop) in enumerate([(0,6),(6,13),(13,22)]):
  with piece(side+' wing · fan '+str(group),rate=.287):
   for j in reversed(range(first,stop)):
    u=j/21.;a=wrist(.036+.899*u);b=end(u)
    # Rolled near the leading edge, more flex near the end of each primary.
    a.y+=j*.311
    feather(a,b,(10.97+3.44*math.sin(u*pi))*(.784 if j<2 else .928),
            s*(-22.4+18.5*u),[white0,white1,white1,white0,white1,white2][j%6],0,s,j)
 for layer,n in [(1,21),(2,25),(3,25)]:
  for group,(first,stop) in enumerate([(0,int(n*.434)),(int(n*.434),n)]):
   with piece(side+' wing · coverts '+str(layer)+'-'+str(group),rate=.187):
    for sign in (-1,1):
     for j in reversed(range(first,stop)):
      t=(j+.572)/n
      a=wrist(t);b=end(t)
      along=([1,.664,.421,.246][layer]+rand(-.034,.029))*(1-.18*math.exp(-t*15))
      o=a.lerp(b,along)
      a.y+=sign*(3.6*layer+2.61)
      o.y+=sign*(4.7*layer+9.515)
      o.x+=s*(8.51*(1.-t)+3.01*layer)
      a.z+=3.11*layer
      feather(a,o,[0,11.97,10.57,9.68][layer],s*(-13.64+9.6*t)/layer,
       [white0,white1,white0,white2 if layer==1 else white1][(j+3*layer)%4],layer,-sign,j)
 with piece(side+' wing · mantle',rate=.196):
  for j in reversed(range(26)):
   t=.049+j*.035
   a=wrist(t)
   for sign in (-1,1):
    b=wrist(max(0.,t-.144))+V((s*8.71,sign*10.8,12.9-7*t))
    a0=a+Y*(sign*7.64)
    if j<4:b.z+=10.-j*1.1
    feather(a0,b,7.36+1.84*t,-s*5.6,white0 if j%3 else white1,3,-sign,j)
  # Small scapulars over the junction, tapered into the inner seams.
  for j in range(18):
   t=.31+j*.037;q=wrist(t)
   for sign in (1,-1):
    a=q+Y*sign*10.1;b=a+V((-s*(7.7+5.9*math.sin(t*5)),sign*4.26,-22.791+9*t))
    feather(a,b,7.2,s*2.34,white1 if j%2 else white0,2,-sign,j)
