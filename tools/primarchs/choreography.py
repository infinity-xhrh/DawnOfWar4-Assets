"""Offline signature moves. Preserve the bind skeleton and solve planted limbs;
the battle's damage, skill clocks and owner identifiers are never touched."""
from core import *
from fittings import J,sidecodes,C,raw
from director import reach,orient,swing,ease,track

def pulse(u,a,b,c,d):
 return ease(a,b,u)*(1-ease(c,d,u))
def bez(u,t):
 return track(u,[(q,V(p)) for q,p in t])
def point_towards(axis0,axis1,twist,t):
 m=orient(axis0,V(axis1).normalized(),twist)
 return m if t>=.99999 else twist@swing(twist.transposed()@m,t)
def move(c,role,u,base):
 idx='ABCD'.index(role[-1]); n=84
 rest,_=base(c,'Idle',u)
 def span(a,b,c,d):return pulse(u,a,b,c,d)
 def k(*pairs):return track(u,pairs)
 def p(*pairs):return bez(u,pairs)
 air,dive,brake,swipe,aim,step,recoil,brace,run=0.,0.,0.,0.,0.,0.,0.,0.,0.
 thrust,pivot,lefty=0.,0.,0.
 open_=span(.014,.254,.701,.97)
 turn=0.;roll=0.;banka=0.;lean=0.;z=0.;h=0.;dx=0.;dy=0.
 baseDir={'G':(-.24,-.35,.911),'S':(.346,-.633,-.773),'K':(.05,-.409,.946)}[c]
 blade=V(baseDir).normalized();bladeTilt=0.;lift=0.
 bladehand=V((-.39,-.668,.11));other=V((.28,-.56,-.4))
 palm=None;gaze=0.;liftleg=0.
 if idx==3:
  # Short attacks are different physical movements from the large area abilities.
  wind=span(.016,.228,.292,.465);strike=span(.292,.466,.533,.834)
  step=span(.214,.426,.59,.901);liftleg=.108*sin(pi*step)
  h=-.106*step-.054*wind;dy=-.144*step;brace=.57*wind+.791*strike
  open_=span(.0,.193,.69,.966)
  if c=='G':
   # Carry the weight with the left shoulder, then punch through the line.
   turn=18*wind-32*strike;lean=-7*wind+16*strike;roll=-6*wind+4*strike
   bladehand=V((-.526,-.467-.089*wind,-.193-.26*strike))
   blade=V((-.363-.164*strike,-.367-.18*wind,.912-.434*strike));bladeTilt=-17*strike
   other=V((.262-.176*strike,-.48+.36*wind-.559*strike,-.245+.19*wind+.195*strike))
   palm=V((-.066,-1.,.076))
  elif c=='S':
   # Reverse grip, point-first jab. The blade stays below the wrist at rest.
   turn=13*wind+34*strike;lean=-4*wind+21*strike;roll=5*wind-3*strike
   bladehand=V((-.426+.434*strike,-.486-.509*strike,.439*wind+.038*strike+.047))
   blade=p((0,baseDir),(.243,(.569,-.72,-.28)),(.433,(.129,-.97,.035)),(.57,(-.286,-.957,-.124)),(.784,(-.285,-.845,-.51)),(1,baseDir))
   bladeTilt=-22*wind+45*strike
   other=V((.493,-.49+.62*strike,-.413+.35*strike))
  else:
   turn=-33*wind+39*strike;lean=5*wind+13*strike;roll=3*wind-7*strike
   bladehand=V((-.42+.645*strike,-.484+.163*wind-.356*strike,.34+.214*wind-.55*strike))
   blade=p((0,baseDir),(.196,(-.72,-.152,.781)),(.345,(-.289,-.945,.47)),(.486,(.516,-.813,-.216)),(.754,(-.19,-.961,.138)),(1,baseDir))
   bladeTilt=24*wind+31*strike
   other=V((.527,-.31,-.41))
 elif c=='G' and idx==0:
  # Measured raise, three discrete shocks through the gun hand, heavy recovery.
  aim=span(.04,.277,.64,.86)
  for t in [27/84,36/84,45/84]:
   recoil+=span(t-.011,t+.021,t+.026,t+.092)
  turn=-22*aim-3.7*recoil;roll=-4*aim;lean=6*aim-4.3*recoil
  h=-.087*aim;dy=-.049*aim
  bladehand=V((-.439,-.421,-.595));blade=V((-.65,-.55,.282));bladeTilt=-16
  other=V((-.04,-.948+.167*recoil,.033+.071*recoil))
  palm=V((-.06,-1,-.095+.117*recoil));gaze=6.6*aim;brace=.22*aim
  open_=aim
 elif c=='G' and idx==1:
  # Long side-load. A flat cut across the front, then down into a low guard.
  load=span(.015,.273,.332,.515);swipe=span(.337,.533,.638,.96)
  brace=span(.23,.42,.569,.733)
  step=span(.241,.507,.681,.929)
  turn=-34*load+51*swipe;roll=-8*load+10*swipe;lean=-3*load+15*swipe
  dy=-.216*step;h=-.14*step-.042*load;liftleg=.12*sin(pi*step)
  bladehand=p((0,(-.39,-.73,-.18)),(.30,(-.65,.04,.38)),(.43,(-.31,-.83,.062)),(.54,(.22,-.79,-.196)),(.702,(.205,-.679,-.375)),(1,(-.39,-.73,-.18)))
  blade=p((0,baseDir),(.245,(-.86,.12,.481)),(.352,(-.938,-.207,.244)),(.445,(-.33,-.953,.07)),(.51,(.74,-.63,-.23)),(.641,(.897,-.308,-.32)),(.792,(-.119,-.94,-.26)),(.967,baseDir))
  bladeTilt=59*brace+19*swipe
  other=V((.51,-.42,-.47+.57*load));palm=V((.35,-.88,-.35))
 elif c=='G':
  # Command blade rises, fist marks the exact point to be shelled.
  lift=span(.045,.31,.532,.716);aim=span(.32,.509,.698,.889)
  turn=18*lift-22*aim;roll=6*lift-4*aim;lean=-6*lift+8*aim
  dy=-.09*aim;h=-.063*aim;gaze=9*aim-12*lift
  bladehand=V((-.39,-.494,.725*lift-.114));blade=V((-.239,-.365-.19*aim,.93));bladeTilt=-19
  other=V((.349-.53*aim,-.46-.486*aim,-.45+.497*aim));palm=V((-.16,-1.,-.192))
  brace=.55*lift+.373*aim
 elif c=='S' and idx==0:
  # Ground compression, thrust, suspended attack and a distinct two-foot landing.
  ascent=span(.129,.296,.409,.607);air=span(.13,.28,.405,.579)
  dive=span(.33,.514,.568,.735);brake=span(.529,.607,.653,.846)
  load=span(.005,.112,.126,.197);step=span(.38,.589,.698,.972)
  flight=sat((u-.127)/.447)
  z=1.033*4*flight*(1-flight)
  h=-.235*load-.213*brake;dy=.167*air-.545*step;dx=-.144*air
  lean=-14*air+47*dive+17*brake+22*load;turn=-19*air+21*dive;roll=-12*air+5*dive
  gaze=19*air+8*dive;brace=.97*ascent+.11*brake;run=.044*air
  bladehand=p((0,(-.38,-.615,.16)),(.20,(-.605,-.281,.241)),(.323,(-.431,-.285,.664)),(.439,(-.214,-.664,.476)),(.562,(.063,-.867,-.11)),(.681,(.15,-.591,-.36)),(.934,(-.34,-.596,.212)))
  blade=p((0,baseDir),(.179,(-.78,-.55,-.21)),(.302,(-.62,.21,.783)),(.37,(-.44,-.205,.794)),(.468,(.025,-.949,-.21)),(.575,(.178,-.783,-.522)),(.725,(-.105,-.866,-.522)),(.96,baseDir))
  bladeTilt=-18+7*air
  other=V((.635,.21*air-.32,.55*air-.437-.08*dive));palm=V((.37,-.824,-.51))
 elif c=='S' and idx==1:
  # A lance of light forms in the free hand, then passes through a whole column.
  wind=span(.042,.307,.391,.512);thrust=span(.382,.503,.643,.893)
  turn=27*wind-38*thrust;lean=-9*wind+19*thrust;roll=-8*wind+5*thrust
  dy=-.221*thrust;h=-.128*thrust;step=thrust;liftleg=.13*sin(pi*step)
  bladehand=V((-.406,-.473,-.374));blade=V((-.82,-.52,-.155-.19*thrust));bladeTilt=26
  other=V((.316-.47*thrust,-.471+.329*wind-.497*thrust,.48*wind+.176*thrust-.085))
  palm=V((-.1,-1.,.234-.47*thrust));brace=.56*wind+.66*thrust;gaze=6*thrust
 elif c=='S':
  dodge=span(.056,.323,.387,.593);riposte=span(.413,.539,.606,.923)
  turn=-28*dodge+39*riposte;lean=-12*dodge+19*riposte;roll=-16*dodge+8*riposte
  dx=.226*dodge-.13*riposte;dy=.127*dodge-.17*riposte;h=-.153*dodge-.145*riposte
  step=riposte;liftleg=.14*sin(pi*step);brace=.442*dodge+.931*riposte
  bladehand=V((-.29+.38*dodge+.27*riposte,-.704-.18*riposte,.051+.14*dodge-.118*riposte))
  blade=p((0,baseDir),(.24,(.506,-.581,.669)),(.385,(.64,-.459,.58)),(.529,(.24,-.93,.034)),(.652,(-.735,-.668,-.42)),(.863,(-.124,-.77,-.384)),(.986,baseDir))
  bladeTilt=33*dodge-12*riposte;other=V((.511,-.28-.419*dodge,-.34+.591*dodge));palm=V((.45,-.888,.037))
 elif c=='K':
  # Three different cavalry footwork studies, all performed on the ground.
  wind=span(.016,.203,.262,.433);a=span(.24,.412,.501,.693);b=span(.493,.628,.68,.883)
  step=span(.238,.421,.694,.934);h=-.128*step-.121*wind
  turn=-39*wind+51*a-33*b;lean=9*wind+15*a+10*b;dx=.081*wind-.158*a+.114*b;dy=-.172*step
  liftleg=.173*sin(pi*step);brace=.54*wind+.903*a+.68*b
  other=V((.539,-.288,-.381));palm=V((.69,-.871,-.44))
  bladehand=V((-.48+.719*a-.11*b,-.65+.41*wind-.173*a,-.23+.506*wind+.04*a+.408*b))
  blade=p((0,baseDir),(.236,(-.834,.014,.619)),(.34,(-.41,-.904,.14)),(.457,(.716,-.723,-.363)),(.555,(.02,-1,.05)),(.667,(-.76,-.401,.589)),(.88,(-.659,-.651,.488)),(1,baseDir))
  bladeTilt=51*wind+69*a-12*b
  if idx==1:
   turn*=.86;dx=.29*wind-.34*a+.11*b;lean+=14*wind;h-=.117*wind
   bladehand.z+=.287*wind+.36*a;blade=axis(X,34*wind-7*a+12*b)@blade
  if idx==2:
   turn=-18*wind+43*step;dy=-.39*step;roll=6*step;lean+=4*step;dx=-.15*step
   bladehand=V((-.27+.326*step,-.27-.78*step,.2-.35*step));blade=V((-.717+.5*step,-.613-.372*step,.619-.742*step))
   bladeTilt=15*step;brace=step
 # Explicit knee and elbow IK. World translation remains in this clip only.
 root=rest['root_JNT'][0]+V((dx,dy,h+z));dq=rest['root_JNT'][1]@rot((lean*.163,roll*.31,turn*.48))
 out={'root_JNT':(root,dq)}
 for i,q,name in sidecodes:
  leg,knee,ank=[J[q+'_'+k+'_JNT']for k in ('leg','knee','ankle')]
  hip=root+dq@(leg-J['root_JNT'])
  kn0,qr=rest[q+'_knee_JNT'];ft0=kn0+qr@(ank-knee)
  ft=ft0+V((-.12*step if i<0 else .051*step,dy*.48-.197*step*(i<0),liftleg*(i<0)+z))
  if c=='S' and idx==0:
   ft+=V((i*.072*air,(.491 if i>0 else .162)*air,.316*air if i>0 else .19*air))
  kn,end=reach(hip,ft,(leg,knee),ank,(i*.44,-1.,.03))
  qr=orient(ank-knee,end-kn,qr@axis(Z,turn*.108))
  out[q+'_knee_JNT']=(kn,qr)
 spine=root+dq@(J['spline03_JNT']-J['root_JNT'])
 R=rest['spline03_JNT'][1]@rot((lean,roll,turn))
 out['spline03_JNT']=(spine,R)
 head=spine+R@(J['head_JNT']-J['spline03_JNT'])
 out['head_JNT']=(head,rest['head_JNT'][1]@rot((gaze+.13*lean,.33*roll,.227*turn)))
 for i,q,name in sidecodes:
  isR=i<0
  arm,el,hnd,cp=[J[q+'_'+k+'_JNT']for k in ('arm','elbow','hand','shoulderpauldron')]
  start=spine+R@(arm-J['spline03_JNT'])
  rh,rotHand=rest['att_'+q+'_hand']
  idle=rest['spline03_JNT'][1].transposed()@(rh-rest['spline03_JNT'][0])-(arm-J['spline03_JNT'])
  off=idle.lerp(bladehand if isR else other,open_)
  pole=R@V((1.,.33,-.312) if c=='S' and idx==1 and not isR else (.58*i,.207,-.96))
  e,w=reach(start,start+R@off,(arm,el),hnd,pole)
  upper=orient(el-arm,e-start,R);fore=orient(hnd-el,w-e,R)
  caprot=R@swing(R.transposed()@upper,.37)
  out[q+'_shoulderpauldron_JNT']=(start+caprot@(cp-arm),caprot)
  out[q+'_elbow_JNT']=(e,fore)
  if isR:
   src=C@raw['att_R_hand'].to_3x3()
   # Parallel transport across the load and return prevents roll snaps at the apex.
   old=rotHand@(src@-Z);d=blade.normalized()
   transport=old.rotation_difference(d).to_matrix()
   dst=Matrix.Rotation(radians(bladeTilt),3,d)@transport@rotHand
  else:
   dst=R@rot((-8+12*air,-7,6))
   if palm!=None:
    source=rot((8,0,-13))@(-Y) if c=='G'else -Y
    dst=point_towards(source,palm,dst,1 if c=='G'else .69)
  out['att_'+q+'_hand']=(w,rotHand@swing(rotHand.transposed()@dst,open_))
 return out,(u*n/24,run,min(1.,brace))
