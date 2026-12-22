"""Grounded IX Legion details, independent of the diving tabletop composition."""
from core import *
def tresses():
 from heads import locks,strand,laurel
 warm=(strand[0],strand[1],strand[2]);light=(strand[1],strand[7],strand[2])
 rng=random.Random(4731)
 orb((0,6.1,16.8),(26.8,32.7,28.7),strand[0],32)
 # Overlapping locks cross the crown and curl back behind the temples.
 # Keep the part over the centre of the laurels, no exposed scalp above it.
 for i in range(-5,6):
  t=i/5.0
  x=t*11.4;z=abs(t)
  p=[(x*.33,-25.8,24.1+z*1.4),(x*.62-1.3,-22.4,34.8+z*1.1),
     (x-2.2,-13,42.6-3.2*z),(x+.62,0,46.65-1.9*z),
     (x+3.7,12.5,46.9-2.1*z),(x+4.43,24.2,42.1-z),
     (x+3.7,31.8,36.3),(x*.86,40,27.5)]
  locks(p,[.19,2.13,2.44,2.36,2.65,2.93,2.46,.06],light if i in (-4,1,3)else warm,X,2,3)
 for i in (-1,1):
  locks([(i*1.9,-27,27),(i*7,-26,36),(i*15,-22,40),(i*22,-18,31),(i*25.6,-17,17),(i*24,-21,7),(i*22.94,-21.6,4.2)],
        [.11,2.2,2.62,2.78,2.2,1.65,.056],warm,X,2,4)
 # Centre-parted hair brushed above a close laurel, then falling in loose
 # waves against the gorget. Follow the curve of the skull over the temples.
 for side in (-1,1):
  for j in range(14):
   t=j/13;d=side
   f=rng.uniform(-3.7,3.3);a=rng.uniform(-2.8,2.9);r=4.6+1.74*math.sin(t*5)
   p=[(d*(1+5*t),-25+41*t,22+17*t),(d*(4+6*t),-24+48*t,32+11*t),
      (d*(15-9*t),-18+53*t,37+5*t+f),
      (d*(24-11*t),-8+51*t,32+3*t),(d*(29-15*t),-1+50*t,20+f*1.27),
      (d*(29-24*t+3*math.sin(5*t)),9+42*t,9),
      (d*(35-23*t+a),14+43*t,-3+f),(d*(33-29*t-f),21+39*t,-15+a),
      (d*(36-32*t+a),24+39*t,-26+f*2),
      (d*(35-31*t+f),32+33*t,-34+rng.uniform(-6,8))]
   locks(p,[2.1,4.35,5.11,6.4,r+1.8,r+1.3,r+.9,r,r*.51,.08],warm if j%4 else light,Y,2,4)
  # Distinct face-framing twists pass behind ears and finish over the collar.
  for j in range(6):
   t=j/6;d=side;r=rng.uniform(-2.8,2.3)
   p=[(d*16,-18+j,21),(d*(20+2*t),-18+7*t,18),
      (d*(25+3*t),-16+9*t,10+r),(d*(25+4*t),-12+16*t,2),
      (d*(29+5*t),-7+18*t,-8+r),(d*(29+3*t),-2+20*t,-14+r),
      (d*(27+4*t),-5+22*t,-23-r),(d*(31+2*t),-6+19*t,-28-j*1.63),
      (d*(34+3*t),-9+23*t,-26-j*1.61)]
   locks(p,[1.2,2.7,3.17,3.,3.45,3.26,2.75,1.88,.071],warm if j%3 else light,X,2,4)
 for j in range(8):
  t=(j-3.5)*.25;dx=21*t
  f=rng.uniform(-2,5)
  p=[(dx*.45,13,37),(dx*.72,25,42+f),(dx,38,32+f),(dx+3,42,17+f),
     (dx-2,46,3),(dx-3,49,-11),(dx+5,51,-29),(dx,56,-44+f),(dx+6,63,-48+f)]
  locks(p,[1.5,4.83,5.3,5.36,6.02,5.31,4.22,2.76,.08],warm if j%3 else light,Y,2,4)
 laurel(28.31,15,-4.2,True)
 for i in range(-3,4):
  x=i*5.13
  bladepath([(x,-30,15+abs(i)*.41),(x*1.12,-29.6,21),(x*1.29,-26,38-abs(i)*4.91)],[1.2,2.64,.05],1.42,gold,bright)
 with frame((0,-31.4,17.6)):
  orb(O,(4.64,2.14,6.23),gold,15);orb((0,-1.84,0),(3.42,1.633,5.12),ruby,15)

def dress():
 from angel import streamer,pelt,trimfur,silk,linen,spotted
 # Anchors in model centimetres. The loose tails are behind the legs and
 # flow to the left. No remnants of airborne strips above the shoulders.
 with piece('Sash ground · waist and pennants',rate=.329):
  for j in range(3):
   line=[]
   for a in np.linspace(-1.88,2.41,26):
    line.append((47*sin(a),-10-36*cos(a),192+j*4-6*cos(a*2.1+.43*j)))
   sweep(line,3.71,silk if j!=1 else linen,9,2)
  streamer([(-23,17,190),(-46,36,168),(-58,54,139),(-65,68,110),(-72,73,90),(-65,82,74)],22,pelt,trimfur,False)
  streamer([(-21,18,183),(-39,48,151),(-37,61,120),(-45,74,98),(-56,81,82)],15,trimfur,gold,False)
  streamer([(-36,15,191),(-56,32,165),(-71,52,142),(-82,63,118),(-89,67,106),(-88,78,86)],8.8,silk,gold,False)
  streamer([(-32,24,196),(-48,44,177),(-60,60,159),(-71,72,154),(-82,78,131)],6.5,silk,linen,False)
  for x,y,z in [(-65,47,136),(-68,56,116),(-61,52,127),(-79,60,106),(-58,69,94)]:
   orb((x,y,z),(1.98,1.33,2.82),spotted,9)
