"""Anatomical ground rig for the playable angel. The tabletop dive is kept in wings.py.
The carpal joint is high and forward, the long primaries point down behind the pauldrons.
Each fan root pivots at its own wrist. Short coverts remain free to slide over the vanes.
All measures in this file are centimetres, in the Blender rig frame."""
from core import *
from wings import feather,white0,white1,white2,white3,spine
# Root at the thoracic plate. Folded elbow, wrist and long outer feather flex origin.
pivots={'wing':(17,32,251),'elbow_wing':(60,71,308),'pinions':(102,58,381),'bladelets':(126,104,241)}
# Leading edge seen from the back, from the wrist pad to the thoracic shield.
rail=[(120,66,378),(103,59,388),(87,58,381),(75,63,361),(68,68,340),(60,73,319),(48,71,304),(38,63,294),(29,55,280),(21,42,264),(17,32,251)]
# All long primaries sweep backward and slightly inward, as on a resting bird.
# The first three blades overhang the rest. Shorter secondaries form a broad overlapping fan.
tips=[(157,151,175),(151,164,140),(139,174,117),(123,177,103),(109,179,95),(96,170,101),
      (85,158,109),(77,148,122),(67,141,134),(57,132,136),(49,124,146),(43,117,157),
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
    a.y+=j*.491
    # Stagger the primaries in depth and height, keeping their roots fast.
    b.y+=3.82*sin(j*1.92)
    b.z+=3.37*sin(j*2.48+.3)
    b.x+=s*2.24*sin(2.31*j)
    g.group.origin=.036+.899*u
    feather(a,b,(10.97+3.44*math.sin(u*pi))*(.852 if j<2 else (1.057 if j<5 else 1.214)),
            s*(-26.51+20.*u+2.67*sin(2.6*j)),[white0,white1,white1,white0,white1,white2][j%6],0,s,j)
 # Half-step overlap between long secondaries. Attach every vane at its own rachis.
 with piece(side+' wing · fan 1 underwing',rate=.207):
  for j in range(3,16):
   u=(j+.48)/21;w=.036+.899*u
   a=wrist(w);b=a.lerp(end(u),.866+.051*sin(u*8))
   a.y+=j*.491+4.68;b.y+=5.84
   g.group.origin=w
   feather(a,b,12.93+2.21*sin(u*pi),s*(-22.4+17.91*u),[white2,white1,white2][j%3],1,s,j)
 for layer,n in [(1,21),(2,25),(3,25)]:
  for group,(first,stop) in enumerate([(0,int(n*.434)),(int(n*.434),n)]):
   with piece(side+' wing · coverts '+str(layer)+'-'+str(group),rate=.187):
    for sign in (-1,1):
     for j in reversed(range(first,stop)):
      t=(j+.572)/n
      a=wrist(t);b=end(t)
      along=([1,.654,.41,.232][layer]+rand(-.028,.022)+.046*sin(t*10.4+layer*.65))*(1-.18*math.exp(-t*15))
      o=a.lerp(b,along)
      a.y+=sign*(4.26*layer+3.3)
      o.y+=sign*(5.52*layer+10.53)
      o.x+=s*(8.51*(1.-t)+3.01*layer)
      a.z+=2.74*layer
      g.group.origin=t
      feather(a,o,[0,11.31,9.74,8.64][layer],s*(-12.34+10.5*t)/layer,
       [white0,white1,white0,white2 if layer==1 else white1][(j+3*layer)%4],layer,-sign,j)
 with piece(side+' wing · mantle',rate=.196):
  for j in reversed(range(26)):
   t=.039+j*.0356
   a=wrist(t)
   for sign in (-1,1):
    b=wrist(max(0.,t-.133))+V((s*(9.91-7.2*t),sign*11.2,10.6-7*t))
    a0=a+Y*(sign*7.64)
    if j<6:
     b.z+=sin(pi*(j+1)/7)*7.34;b.x+=s*(j*.88+2.1)
     b.y+=sign*(j*.67)
    g.group.origin=t
    feather(a0,b,7.36+1.84*t,-s*5.6,white0 if j%3 else white1,3,-sign,j)
  # Hand-shaped wrist tufts turn the sharp elbow into a feathered arc.
  for j in range(7):
   t=.177-.026*j
   for sign in (-1,1):
    a=wrist(t)+Y*sign*5
    b=a+V((s*(25.3-1.63*j),sign*(9.81+.51*j),8.8-j*4.37))
    g.group.origin=t
    feather(a,b,7.72,-s*4.3,white0 if j%2 else white1,2,-sign,j)
  # Both sides of the wrist. A low pillow carries three concentric rows
  # of overlapping rounded vanes along the outside of the arc.
  for j in range(11):
   t=.169-.016*j
   for sign in (-1,1):
    base=wrist(t)+V((s*1.26,sign*9.6,1.22))
    tip=base+V((s*(20.1-j*.91),sign*(8.8+j*.55),6.9-2.42*j))
    g.group.origin=t
    feather(base,tip,8.55,-s*2.7,white2 if j%4==1 else white1 if j%3 else white0,2,-sign,j)
  # Wrap the exposed ridge between the front and rear rows at the wrist.
  for j in range(15):
   t=.214-.0133*j
   g.group.origin=t
   a=wrist(t)+V((s*1.22,0.,9.7))
   b=a+V((s*(22.46-j*.71),sin(1.71*j)*2.14,5.62-1.96*j))
   feather(a,b,9.81,-s*3.9,white1 if j%3 else white0,2,s,j)
  # Small scapulars over the junction, tapered into the inner seams.
  for j in range(18):
   t=.31+j*.037;q=wrist(t)
   for sign in (1,-1):
    a=q+Y*sign*10.1;b=a+V((-s*(7.7+5.9*math.sin(t*5)),sign*4.26,-22.791+9*t))
    g.group.origin=t
    feather(a,b,7.2,s*2.34,white1 if j%2 else white0,2,-sign,j)
