"""A live three-dimensional portrait shot, procedural geometry and lighting.
Run with Blender 4.5 from a clean factory file. No game or photo data is read.
One cycle contains 240 animation frames. Parent chains control the armoured
neck, shoulders, hands and finger joints, independent of the two smoke layers.
"""
import bpy,sys,os,math,random,argparse
from math import sin,cos,pi,tau,sqrt,exp,radians as rad
from mathutils import Vector,Quaternion
from pathlib import Path
ap=argparse.ArgumentParser()
ap.add_argument('dst',type=Path);ap.add_argument('--frames',default='38');ap.add_argument('--samples',type=int,default=10)
ap.add_argument('--px',type=int,default=512);ap.add_argument('--save',action='store_true')
ap.add_argument('--cpu',action='store_true');ap.add_argument('--dry',action='store_true')
args=ap.parse_args(sys.argv[sys.argv.index('--')+1:]);args.dst.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
D=bpy.data; S=bpy.context.scene; S.render.engine='CYCLES'; S.render.resolution_percentage=100
S.render.resolution_x=S.render.resolution_y=args.px;S.render.fps=24
S.render.image_settings.file_format='PNG';S.render.image_settings.color_mode='RGB'
S.render.use_file_extension=True;S.render.image_settings.compression=18
S.cycles.samples=args.samples;S.cycles.use_denoising=True;S.cycles.denoiser='OPENIMAGEDENOISE'
S.cycles.use_adaptive_sampling=False;S.cycles.max_bounces=4;S.cycles.transparent_max_bounces=9
S.cycles.diffuse_bounces=1;S.cycles.glossy_bounces=2;S.cycles.sample_clamp_indirect=3
S.render.use_persistent_data=True;S.frame_start=1;S.frame_end=240
S.view_settings.view_transform='AgX';S.view_settings.look='AgX - Medium High Contrast'
S.view_settings.exposure=0.1;S.render.threads_mode='FIXED';S.render.threads=8
if not args.cpu:
    prefs=bpy.context.preferences.addons['cycles'].preferences
    for backend in ['OPTIX','CUDA']:
        try:
            prefs.compute_device_type=backend;prefs.get_devices()
            for dev in prefs.devices:dev.use=(dev.type==backend)
            if any(d.use for d in prefs.devices):
                S.cycles.device='GPU'; print("RENDER",backend,flush=True);break
        except Exception as ex:print(ex)
world=S.world=D.worlds.new('After the last light')
world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.018,.021,.043,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.48
random.seed(904)
def mat(name):
    q=D.materials.new(name);q.use_nodes=True;n=q.node_tree.nodes;n.clear();l=q.node_tree.links.new
    def add(kind,**kwargs):
        a=n.new('ShaderNode'+kind)
        for key,v in kwargs.items():setattr(a,key,v)
        return a
    return q,add,l,add('OutputMaterial')
def color(v):return (*v,1)
def ramp(add,l,feed,stops):
    node=add('ValToRGB');r=node.color_ramp;r.interpolation='EASE'
    a,b=stops[0],stops[-1]
    for t,p in [(r.elements[0],a),(r.elements[1],b)]:t.position=p[0];t.color=color(p[1])
    for f,c in stops[1:-1]:r.elements.new(f).color=color(c)
    l(feed,node.inputs[0]);return node.outputs[0]
def surface(name,m,rough,colors,scale=5,bump=.1,grain=100,cloth=False):
    q,add,l,o=mat(name);p=add('BsdfPrincipled');p.inputs['Metallic'].default_value=m;p.inputs['Roughness'].default_value=rough
    if cloth:
        p.inputs['Sheen Weight'].default_value=.015
        p.inputs['Specular IOR Level'].default_value=.085
    c=add('TexCoord');a=add('TexNoise');a.inputs['Scale'].default_value=scale;a.inputs['Detail'].default_value=6;a.inputs['Roughness'].default_value=.65
    b=add('TexNoise');b.inputs['Scale'].default_value=grain;b.inputs['Detail'].default_value=3
    for t in [a,b]:l(c.outputs['Object'],t.inputs['Vector'])
    l(ramp(add,l,a.outputs[0],colors),p.inputs['Base Color'])
    roughmap=add('Math',operation='MULTIPLY_ADD');l(b.outputs[0],roughmap.inputs[0])
    roughmap.inputs[1].default_value=.34;roughmap.inputs[2].default_value=rough-.17;l(roughmap.outputs[0],p.inputs['Roughness'])
    bm=add('Bump');bm.inputs['Strength'].default_value=bump;bm.inputs['Distance'].default_value=.016
    l(b.outputs[0],bm.inputs['Height']);l(bm.outputs[0],p.inputs['Normal']);l(p.outputs[0],o.inputs[0])
    return q
def lit(name,col,level):
    q,add,l,o=mat(name);p=add('Emission');p.inputs[0].default_value=color(col);p.inputs[1].default_value=level
    l(p.outputs[0],o.inputs[0]);return q
gold=surface('Weathered amber bronze',.86,.32,[(.32,(.058,.026,.013)),(.51,(.292,.125,.036)),(.68,(.72,.405,.171))],7,.21,75)
edge=surface('Sharp worn brass',.89,.22,[(.34,(.19,.075,.032)),(.62,(.82,.49,.24))],9,.13,83)
steel=surface('Gunmetal',.88,.33,[(.33,(.018,.021,.026)),(.54,(.128,.111,.097)),(.7,(.39,.33,.27))],7,.23,118)
black=surface('Night-black ceramic',.66,.35,[(.15,(.003,.003,.006)),(.48,(.018,.023,.038)),(.61,(.053,.057,.065)),(.677,(.23,.19,.147))],3.7,.17,75)
cable=surface('Corrugated conduit',.48,.4,[(.3,(.004,.004,.009)),(.7,(.020,.021,.026))],4,.06,77)
cloth=surface('Scourged wine hood',.01,.82,[(.23,(.009,.002,.004)),(.43,(.047,.0035,.007)),(.58,(.114,.012,.013)),(.73,(.273,.04,.023))],3.5,.26,168,True)
tabard=surface('Coarse black shroud',.03,.8,[(.21,(.002,.001,.005)),(.52,(.018,.006,.013)),(.78,(.074,.009,.012))],5,.31,123,True)
abyss=lit('The hidden face',(.0012,.00035,.0015),.8)
red=lit('Infernal lenses',(1,.018,.002),5.5);flare=lit('Sparks',(1,.12,.012),9)
def node(name,dat=None,par=None,loc=(0,0,0),rot=(0,0,0),ma=None):
    o=D.objects.new(name,dat);S.collection.objects.link(o)
    if par is not None:o.parent=par
    o.location=loc;o.rotation_euler=rot
    if ma is not None:dat.materials.append(ma)
    return o
def smooth(o):
    for p in o.data.polygons:p.use_smooth=True
    return o
def geometry(name,verts,faces,ma,par,sm=True,bevel=0):
    d=D.meshes.new(name);d.from_pydata(verts,[],faces);d.update()
    o=node(name,d,par,ma=ma)
    if sm:smooth(o)
    if bevel:
        m=o.modifiers.new('Milled edge','BEVEL');m.width=bevel;m.segments=3
    return o
def grid(name,func,nu,nv,material,parent,closed=True,sm=True):
    stride=nu if closed else nu+1
    v=[func(i/nu,j/nv) for j in range(nv+1)for i in range(stride)]
    f=[(j*stride+i,j*stride+(i+1)%stride,(j+1)*stride+(i+1)%stride,(j+1)*stride+i)for j in range(nv)for i in range(nu)]
    return geometry(name,v,f,material,parent,sm)
def ell(name,par,loc,size,ma,rot=(0,0,0),n=30):
    def p(u,v):
        b=(v-.5)*pi;a=u*tau
        return (size[0]*cos(a)*cos(b),size[1]*sin(a)*cos(b),size[2]*sin(b))
    o=grid(name,p,n,max(7,n//2),ma,par);o.location=loc;o.rotation_euler=rot;return o
def block(name,par,loc,size,ma,c=.018,rot=(0,0,0)):
    x,y,z=(q*.5 for q in size)
    pts=[(x*i,y*j,z*k)for k in (-1,1)for j in (-1,1)for i in(-1,1)]
    f=[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)]
    o=geometry(name,pts,f,ma,par,False,c);o.location=loc;o.rotation_euler=rot;return o
def wire(name,par,pts,r,ma,closed=False,detail=2):
    data=D.curves.new(name,'CURVE');data.dimensions='3D';data.resolution_u=2;data.bevel_depth=r;data.bevel_resolution=detail;data.use_fill_caps=True
    s=data.splines.new('POLY');s.points.add(len(pts)-1)
    for p,(x,y,z,*extra)in zip(s.points,pts):
        p.co=(x,y,z,1)
        if extra:p.radius=extra[0]
    s.use_cyclic_u=closed
    return node(name,data,par,ma=ma)
def circle(par,mid,rad,thick,ma,tilt=(0,0,0),n=32):
    pts=[(rad[0]*cos(i*tau/n),rad[1]*sin(i*tau/n),0)for i in range(n)]
    o=wire('Ring',par,pts,thick,ma,True);o.location=mid;o.rotation_euler=tilt;return o
def key(o,t,loc=None,rot=None,scale=None):
    for attr,v in [('location',loc),('rotation_euler',rot),('scale',scale)]:
        if v is not None:setattr(o,attr,v);o.keyframe_insert(data_path=attr,frame=t)
def vec(m,n,t):return tuple(a+(b-a)*t for a,b in zip(m,n))
root=node('FALLEN | chest and collar');head=node('Neck | hood pivot',par=root,loc=(0,0,3.08))
for i in range(0,241,4):
    t=i*tau/240
    breath=sin(2*t-1.5)*.049-.014*sin(4*t)
    key(root,i+1,(.04*sin(t),.078*cos(t),breath),(.022*cos(2*t),-.027*sin(t),-.092*cos(t-.7)+.04))
# Tilting toward negative Y around X shows the abyss where a face should be.
for k,a,b,c,z in [(0,17,-2,-12,-.05),(16,10,-4,-5,-.02),(37,-2,1,3,.045),(58,-4,2,6,.032),(81,5,0,1,0),(107,-4,-6,-12,.035),(135,0,-5,-6,.03),(158,6,2,7,-.02),(182,-4,4,14,.052),(207,2,3,4,.026),(226,11,0,-8,-.01),(240,17,-2,-12,-.05)]:
    key(head,k+1,(0,-.045+z,3.08+z),tuple(map(rad,(a,b,c))))
# A sculpted cowl. Front rings surround a completely dark recess. Each fold
# continues behind the skull, and worn edging follows the arch in 3 dimensions.
def cowl(a,t,base=0):
    q=cos(a);w=sin(a)
    s=max(0,t-.5)*2
    puff=sin(max(0,min(1,t*1.6))*pi*.8)
    span=(.698+.226*puff+base)*sqrt(max(.0001,1-s*s))
    f=(.019*sin(a*13+1.7*t)+.026*sin(7*a+t*4)+.018*cos(a*18-.73*t)+.011*sin(29*a+2*t)+.009*sin(36*a-t))
    f*=1.07-.74*max(0,q)
    f+=.062*sin(3*a-t*2)**4
    x=span*w*(1+f*1.6-.16*q)
    z=(.585+(.97+.112*puff+base)*q*sqrt(max(0,1-s*s))-.25*abs(w)**1.36+.066*exp(-abs(a)*6.6)*(1-.7*t)+f*.72)
    y=-.83+.17*w*w-.15*q+1.65*t+.09*sin(5*a+.7*t)*w+.95*f-.154*exp(-abs(a)*6)*(1-t)
    if q<0:y-=.18*abs(q)
    return x,y,z
o=grid('Hood | broad cloth folds',lambda u,v:cowl((u-.5)*tau,v),172,45,cloth,head)
sol=o.modifiers.new('Wool thickness','SOLIDIFY');sol.thickness=.029
for gap,th,material in [(0,.025,tabard),(3e-2,.011,steel),(.044,.008,edge),(.074,.014,tabard),(.097,.005,gold)]:
    wire('Hem | cord',head,[cowl((i/260-.5)*tau,gap,.007)for i in range(260)],th,material,True)
for i in range(69):
    a=-2.2+i*4.4/69
    wire('Hem | stitch',head,[cowl(a+j*.014,.045+j*.017,.009)for j in(0,1)],.005,gold)
grid('Interior | unlit',lambda u,v:vec(cowl((u-.5)*tau,0),(0,-.31,.51),v),172,12,abyss,head)
for side in(-1,1):
    e=node('Narrowed ember',par=head,loc=(.25*side,-.879,.638),rot=(0,-side*.132,side*.05))
    ell('Hot iron',e,(0,0,0),(.106,.022,.012),red)
    ell('Watchfire',e,(0,-.02,0),(.041,.007,.011),flare)
    for t,height in [(0,.01),(14,.13),(28,.8),(48,1.05),(77,.65),(106,.97),(145,.7),(167,.6),(183,1.15),(202,.92),(227,.2),(240,.01)]:
        key(e,t+1,scale=(.76+.24*height,1,height))
# Interior armour and gorget, rivets and embossed channels
ell('Interior | throat',head,(0,-.594,.234),(.51,.177,.52),abyss,n=42)
def veil_rim(a,t):
    # Smoothly rolling folds at the crown merging into crumpled side panels
    x,y,z=cowl(a,.002)
    m=t*(1.09+.08*sin(a*13.5))
    r=sin(t*pi)
    f=.014*sin(a*11+7*t)+.025*cos(14*a+3*t)+.012*cos(a*24-4*t)+.037*abs(sin(a*3))
    return (x*(.905+.31*m)+sin(a)*f*r, y-.057*sin(t*pi*.96)+t*.042-.032+f*r, z+.135*(m-.45)*cos(a)+.022*r*sin(11*a))
grid('Hood | layered arch',lambda u,v:veil_rim((u-.5)*tau,v),174,19,cloth,head)
for h,ma,rad0 in [(.035,tabard,.022),(.19,gold,.009),(.237,edge,.003),(.74,tabard,.014),(.805,gold,.005)]:
    wire('Twin threads',head,[veil_rim((i/212-.5)*tau,h)for i in range(212)],rad0,ma,True)
for side in(-1,1):
    def mantle(u,v):
        a=side*(.74+v*1.36+.045*sin(14*u+v)-.075*u)
        x,y,z=veil_rim(a,.48)
        return x*(1+.41*u)+side*v*u*.16,y+.144*u-.086*sin(2.16*pi*u+v*7)*u+.035*cos(v*22)*u,z-.63*u+.046*sin(10*u+v)
    grid('Sheaf of cloth',mantle,42,58,cloth,head,False)
    wire('Frayed inner seam',head,[mantle(.15,i/48)for i in range(49)],.015,tabard)

ell('Breastplate | inner shell',root,(0,.05,1.72),(1.72,1.05,1.60),black,n=80)
ell('Cowl | load bearing mantle',root,(0,.36,2.75),(1.18,.77,.82),tabard,n=64)
def collar(a,z=.0,r=.0):
    rr=1.13+.13*z+r
    return (rr*sin(a),-.90*rr*cos(a),2.34+.61*z+.39*(1-cos(a))-.095*exp(-abs(a)*8))
grid('Gorget',lambda u,v:collar((u-.5)*tau,v),114,15,black,root)
for z,b,m in [(1,.064,gold),(.975,.022,edge),(.853,.014,steel),(.266,.013,steel),(.115,.019,edge),(.054,.04,gold)]:
    wire('Gorget | piping',root,[collar((i/144-.5)*tau,z,.015) for i in range(144)],b,m,True)
for i in range(-10,11):
    a=i*.151
    ell('Bronze pin',root,collar(a,.727,.033),(.03,.026,.03),gold,n=12)
for side in(-1,1):
    for angle in [.36,.74,1.12,1.5]:
        wire('Plate | grooved',root,[collar(angle*side,h,.012)for h in(.13,.35,.72,.89)],.014,cable)
        wire('Plate | ridge',root,[collar((angle+.03)*side,h,.016)for h in(.13,.35,.72,.89)],.012,steel)
    # Embossed chest vanes, conduit sockets, twin chains
    for j in range(5):
        x=side*(.27+j*.16);hi=2.23+j*.055
        pts=[(x-.12*side,-1.02+.1*j*.12,hi-.12),(x+.03*side,-.999+.02*j,hi),(x+.57*side,-.89+.11*j,hi+.28),(x+.25*side,-.963+.025*j,hi-.21),(x+.04*side,-1.05+.12*j*.13,hi-.34)]
        geometry('Torn metal plates',pts,[(0,1,2,3,4)],steel,root,False)
        wire('Gilt spur',root,[pts[k]for k in (0,1,2)],.021,gold)
    def hose(t):
        return Vector((side*(.57+.69*sin(pi*t*.82)), -1.06-.185*sin(t*pi)+.24*t, 2.68-1.27*t+.07*sin(2*pi*t)))
    wire('Feed line',root,[hose(j/31) for j in range(32)],.118,cable)
    for i in range(35):
        a=i/34;o=circle(root,hose(a),(.125,.125),.022,cable if i%4 else steel,n=20)
        o.rotation_mode='QUATERNION';o.rotation_quaternion=(hose(a+.01)-hose(a-.01)).to_track_quat('Z','Y')
    for i in range(9):
        t=i/8
        o=circle(root,(side*(.83-.61*t),-1.18-.24*t,2.60-.76*t-.054*sin(t*3)),(.06,.103),.022,gold if i in [0,8] else steel,(1.55,-.67,(i%2)*1.18),18)
    ell('Clasp',root,(.82*side,-1.155,2.631),(.115,.072,.115),gold)
    circle(root,(.82*side,-1.221,2.631),(.09,.09),.018,edge,(pi/2,0,0))
def diamond(w,h,x,y,z):return [(x-w,y,z),(x,y,z+h),(x+w,y,z),(x,y,z-h)]
wire('Gorget | broken vow',root,diamond(.235,.326,0,-1.175,2.591),.044,edge,True)
geometry('Oxidised seal',diamond(.238,.327,0,-1.172,2.59)+[(0,-1.237,2.588)],[(k,4,(k+1)%4)for k in range(4)],gold,root,False)
wire('Black facet',root,diamond(.122,.19,0,-1.247,2.593),.016,cable,True)
ell('Dark enamel',root,(0,-1.261,2.59),(.076,.036,.121),black,n=16)
# Large domed pauldrons on separate shoulder joints
for side in(-1,1):
    shoulder=node('Shoulder swivel',par=root,loc=(side*1.91,.024,2.29))
    for k in range(0,241,6):
        t=tau*k/240
        key(shoulder,k+1,(side*1.86,.01+side*.08*sin(t),2.285+.042*sin(2*t-1.27)+.073*max(0,sin(t-.23))*max(0,side)),(.018*cos(t),side*(.148+.049*cos(2*t-1.2)),side*.105))
    ell('Pauldron | iron',shoulder,(0,0,0),(1.125,1.146,1.114),black,n=82)
    def shoulder_ring(x,delta=0):
        return (x*side,0,0),sqrt(1-(x/1.125)**2)+delta
    for x,r,m in [(-.646,.039,steel),(-.594,.04,gold),(-.54,.056,gold),(-.48,.069,gold),(-.414,.062,gold),(-.36,.034,edge),(-.292,.014,steel),(.477,.012,steel)]:
        mid,q=shoulder_ring(x,.02)
        circle(shoulder,mid,(q*1.113,q*1.146),r,m,(0,pi/2,0),84)
    for k in range(12):
        th=(k-4)*.352
        ell('Hammered stud',shoulder,(-.484*side,-1.124*cos(th),1.081*sin(th)),(.061,.061,.061),edge,n=16)
    for k in range(40):
        x=random.uniform(-.27,.65);angle=random.uniform(-.28,1.36);a=random.uniform(-.97,.4)
        pts=[]
        for j in range(4):
            x1=x+.019*j;th=angle+j*.028*a+.003*random.random();f=sqrt(1-(x1/1.125)**2)
            pts.append((side*x1,-1.147*f*cos(th),1.117*f*sin(th),sin(.04+j/3*3.03)))
        wire('Battered edge',shoulder,pts,random.uniform(.002,.011),steel,detail=1)
    # Small folded cloth between cowl and pauldron
    def drape(u,v):
        x=side*(.675+.325*u+.476*v+.09*sin(v*pi))
        y=-.19-.22*u-.068*cos(u*pi*6+v*2.3)-.19*sin(v*pi)
        return (x,y,3.30-.435*u-1.17*v+.06*sin(u*8+v)+.09*sin(17*u+v*4))
    grid('Mantle',drape,84,26,cloth,root,False)
    wire('Mantle | edge',root,[drape(.01,i/32)for i in range(33)],.011,gold)
# The nearer hand moves towards the observer. Each of its three joints is
# rotated around the local knuckle, opposed thumb has a separate saddle joint.
hand=node('Arm | left gauntlet',par=root)
ell('Hand | seal',hand,(0,0,.17),(.313,.19,.345),cable)
block('Hand | backplate',hand,(0,.07,.18),(.55,.22,.47),black,.083)
for i in range(4):
    block('Palm | joint',hand,(-.206+.137*i,-.132,.162),(.12,.115,.29),steel,.04,(-.11,.05,0))
    block('Palm | fillet',hand,(-.206+.137*i,-.194,.183),(.04,.012,.22),cable,.004,(-.11,.05,0))
for k in range(3):
    block('Cuff',hand,(0,0,-.144-.138*k),(.67+.04*k,.468+.035*k,.215),black,.075)
    circle(hand,(0,0,-.125-.138*k),(.335+.02*k,.235+.018*k),.023,gold)
block('Forearm',hand,(0,.04,-.77),(.725,.52,1.04),black,.12)
for i,length in enumerate((.518,.55,.508,.418,.402)):
    thumb=i==4
    palm=node('Finger root',par=hand,loc=((-1.5+i)*.15,-.026,.377-(.046 if i==3 else 0))if not thumb else(-.274,-.045,.074),
              rot=(.05,(-1.5+i)*.182,0)if not thumb else(.27,-.76,-.37))
    for j,w in enumerate((.412,.343,.245)):
        length0=length*w
        p=node('Knuckle | %s'%i,par=palm,loc=(0,0,0 if j==0 else prev))
        width=(.144+.03*thumb)*(1-j*.067)
        ell('Knuckle | hinge',p,(0,0,0),(.476*width,.47*width,.47*width),cable,n=16)
        for s in(-1,1):ell('Knuckle | pivot',p,(s*width*.488,0,0),(.012,.032,.032),gold,n=13)
        block('Finger | overlapping plate',p,(0,0,.51*length0),(width*.926,width*.985,length0*.908),steel if j==1 else black,.035)
        block('Finger | lip',p,(0,-.003,.84*length0),(width*.98,width*1.045,.039),gold,.012)
        block('Finger | pad',p,(0,-width*.52,.45*length0),(width*.69,.02,length0*.49),cable,.009)
        if j==2:ell('Fingertip',p,(0,-.01,length0*.88),(.406*width,.48*width,.055),black,n=18)
        for t,amount in [(0,.44),(50,.46),(78,.084),(99,.066),(119,.27),(133,.92),(145,.9),(169,.36),(240,.44)]:
            a=amount*(1.06 if j==0 else 1.55 if j==1 else 1.22)*(.78 if thumb else 1)
            key(p,t+1,rot=(.047+a+(i*.039 if j==0 else .085),0,0))
        palm=p;prev=length0
for t,x,y,z,roll,side,twist in [
 (0,1.52,-.78,-.57,0,14,1),(46,1.65,-1.07,.05,-12,-8,-42),
 (73,1.31,-1.49,1.42,8,15,-31),(93,1.13,-1.74,1.98,-6,12,-28),
 (109,1.13,-1.84,2.03,-2,7,-29),(136,1.05,-1.71,2.06,6,1,-31),
 (147,1.038,-1.61,1.93,8,-4,-21),(172,1.43,-1.22,.53,4,20,-38),
 (199,1.65,-.75,-.32,0,10,-12),(240,1.52,-.78,-.57,0,14,1)]:
    key(hand,t+1,(x,y,z),tuple(map(rad,(roll,side,twist))),(.91,.91,.91))
def target(o,aim):o.rotation_euler=(Vector(aim)-o.location).to_track_quat('-Z','Y').to_euler()
cam=node('Camera | eye of the viewer',D.cameras.new('Transmission lens'),loc=(0,-9.5,2.72))
cam.data.lens=70.5;cam.data.sensor_width=36;cam.data.dof.use_dof=False;target(cam,(0,0,3.00));S.camera=cam
def lamp(name,loc,col,power,size,targetpt):
    data=D.lights.new(name,'AREA');data.energy=power;data.color=col;data.shape='DISK';data.size=size
    o=node(name,data,loc=loc);target(o,targetpt);return data
lamp('Chapel | cold high window',(-3,-3.2,6.6),(.70,.806,1),193,3.16,(0,-.2,2.9))
lamp('Chapel | last light',(3,-4,1.7),(1,.457,.222),101,2.4,(.17,-.6,2.93))
lamp('Chapel | white ash',(-1.32,1.72,5.9),(1,.687,.478),495,1.82,(0,-.2,3.32))
lamp('Chapel | frigid rim',(2.86,.5,5.32),(.517,.697,1),325,1.46,(0,0,2.75))
lamp('Cinder | blood reflection',(-3.6,-.76,2.2),(1,.049,.017),250,1.91,(0,0,2.44))
pulse=lamp('Cinder | intermittent',(1.05,-1.42,5.61),(1,.085,.028),169,1.39,(0,-.7,3.33))
for t in range(0,241,5):
    pulse.energy=64+38*cos(t*pi/40)+24*sin(t*pi/15);pulse.keyframe_insert(data_path='energy',frame=t+1)
# The sheets below evaluate independent time-varying density fields. Each layer
# drifts past the camera at its own angle. No facial photograph or texture.
def fmath(add,l,op,a,b):
    k=add('Math',operation=op)
    for j,obj in enumerate((a,b)):
        if isinstance(obj,(int,float)):k.inputs[j].default_value=obj
        else:l(obj,k.inputs[j])
    return k.outputs[0]
def veil(name,rank,y,width,center,rot=0):
    bg=rank==0
    q,add,l,o=mat(name);p=add('Emission');p.inputs[1].default_value=1
    tex=add('TexCoord');pos=tex.outputs['Object'];mp=add('Mapping');l(pos,mp.inputs[0]);mp.inputs['Scale'].default_value=(.91,1,.91 if bg else 1.74)
    noise=add('TexNoise',noise_dimensions='4D');l(mp.outputs[0],noise.inputs[0]);noise.inputs['Scale'].default_value=1.21 if bg else 1.61
    noise.inputs['Detail'].default_value=7;noise.inputs['Roughness'].default_value=.614;noise.inputs['Distortion'].default_value=.95
    for i in range(0,241,10):
        t=i*tau/240
        mp.inputs[1].default_value=(.81*sin(t+2*rank)+8.3*rank,1.25*cos(t),.61*cos(t+1.4*rank))
        mp.inputs[1].keyframe_insert(data_path='default_value',frame=i+1)
        noise.inputs['W'].default_value=rank*2+.62*sin(t-.65*rank)
        noise.inputs['W'].keyframe_insert(data_path='default_value',frame=i+1)
    if bg:
        vec=add('VectorMath',operation='DISTANCE');l(pos,vec.inputs[0]);vec.inputs[1].default_value=(0,0,.94)
        dis=vec.outputs['Value']
        v=fmath(add,l,'MULTIPLY',dis,.093)
        n=fmath(add,l,'SUBTRACT',noise.outputs[0],v)
        cols=[(.05,(.001,.001,.002)),(.244,(.008,.003,.009)),(.393,(.068,.014,.024)),(.47,(.242,.071,.063)),(.579,(.58,.368,.32)),(.71,(.74,.727,.90))]
        l(ramp(add,l,n,cols),p.inputs[0]);l(p.outputs[0],o.inputs[0])
    else:
        sep=add('SeparateXYZ');l(pos,sep.inputs[0])
        xx=fmath(add,l,'ABSOLUTE',sep.outputs[0],0)
        downward=fmath(add,l,'MULTIPLY',sep.outputs[2],-.135)
        outward=fmath(add,l,'MULTIPLY',xx,.137)
        high=fmath(add,l,'ADD',noise.outputs[0],downward)
        r=fmath(add,l,'ADD',high,outward)
        col=ramp(add,l,noise.outputs[0],[(.36,(.062,.019,.018)),(.49,(.009,.005,.012)),(.62,(.002,.001,.004)),(.79,(.001,.001,.001))])
        l(col,p.inputs[0])
        val=ramp(add,l,r,[(.577,(0,0,0)),(.719,(.285,.285,.285)),(.831,(.972,.972,.972))])
        mix=add('MixShader');tr=add('BsdfTransparent')
        l(val,mix.inputs[0]);l(tr.outputs[0],mix.inputs[1]);l(p.outputs[0],mix.inputs[2]);l(mix.outputs[0],o.inputs[0])
    plane=geometry(name,[(-width,0,-width),(width,0,-width),(width,0,width),(-width,0,width)],[(0,1,2,3)],q,None)
    plane.location=(0,y,center);plane.rotation_euler[1]=rot
    for f in ('shadow','glossy','diffuse','transmission','volume_scatter'):setattr(plane,'visible_'+f,False)
veil('Shattered light',0,2.67,6,3.12)
veil('Drifting shadow | veil 1',1,-2.53,4,2.65,-.31)
veil('Drifting shadow | veil 2',2,-3.07,4,2.39,.42)
# Irregular veils curling up off the shoulders. A sinuous 3D surface
# travels with the flow while a turbulent field frays its edge.
def smoke(side,upper=False):
    q,add,l,o=mat("Ink | curl")
    tex=add('TexCoord');mp=add('Mapping');l(tex.outputs['Object'],mp.inputs[0]);mp.inputs['Scale'].default_value=(2.,.9,3.5)
    noise=add('TexNoise',noise_dimensions='4D');l(mp.outputs[0],noise.inputs[0]);noise.inputs['Scale'].default_value=1.04
    noise.inputs['Roughness'].default_value=.574;noise.inputs['Detail'].default_value=5.6;noise.inputs['Distortion'].default_value=1.47
    for k in range(0,241,10):
        t=tau*k/240+side+upper*1.6
        mp.inputs[1].default_value=(side*.92*cos(t),2*side+1.21*cos(t),sin(t))
        mp.inputs[1].keyframe_insert(data_path='default_value',frame=k+1)
        noise.inputs['W'].default_value=.94*cos(t-1);noise.inputs['W'].keyframe_insert(data_path='default_value',frame=k+1)
    gate=add('SeparateXYZ');l(tex.outputs['Generated'],gate.inputs[0])
    end=ramp(add,l,gate.outputs[2],[(0,(0,0,0)),(.34,(.93,.93,.93)),(.64,(1,1,1)),(1,(0,0,0))])
    sidefade=ramp(add,l,gate.outputs[0],[(0,(0,0,0)),(.31,(.94,.94,.94)),(.76,(.92,.92,.92)),(1,(0,0,0))])
    a=ramp(add,l,noise.outputs[0],[(.39,(0,0,0)),(.51,(.21,.21,.21)),(.593,(.93,.93,.93))])
    v=fmath(add,l,'MULTIPLY',fmath(add,l,'MULTIPLY',end,sidefade),a)
    m=add('MixShader');p=add('Emission');p.inputs[0].default_value=(.0012,.0006,.0022,1)
    l(v,m.inputs[0]);l(add('BsdfTransparent').outputs[0],m.inputs[1]);l(p.outputs[0],m.inputs[2]);l(m.outputs[0],o.inputs[0])
    def point(u,v):
        a=u*2-1;b=v*2-1
        return (1.41*a,.16*cos(6*u+2*v),b*.57+.21*sin(4.73*u+v)+.064*sin(v*5+u*9))
    h=grid('Mantle | rolling ash',point,40,24,q,None,False)
    for f in ('shadow','glossy','diffuse','transmission','volume_scatter'):setattr(h,'visible_'+f,False)
    for i in range(0,241,8):
        t=tau*i/240+.9*side+upper*1.85
        k=1.104+sin(t)*.36
        if upper:
            key(h,i+1,(side*(k+.096),-2.41+.15*sin(t),3.71+.25*sin(t*2)),(.025,side*(1.22+.52*cos(t)),0))
        else:key(h,i+1,(side*k,-2.37+.15*sin(t),2.774+.43*sin(t*2)),(.014,side*(.62+.54*cos(t)),0))
for s in [-1,1]:
    smoke(s);smoke(s,True)
# Drifting embers, each following a small closed trajectory
for k in range(53):
    x=random.uniform(-2.6,2.6);z=random.uniform(1.10,5.23);y=random.uniform(-3.44,1.93)
    if abs(x)<.84 and z>2.7 and y<0:continue
    a=random.uniform(.002,.009);ph=random.uniform(0,6)
    o=ell('Ash',None,(x,y,z),(a,.008,a*1.69),flare if k%3==0 else red,n=6)
    for t in range(0,241,15):
        u=t*tau/240+ph;v=max(.001,.77+.36*sin(4*u))*(.99-.96*sin(u))
        key(o,t+1,(x+.30*sin(2*u),y-.32*cos(u),z+.63*cos(u)),(0,.3*sin(u*2),0),(v,v,v))
# Soft halation on hot edges
S.use_nodes=True
nt=S.node_tree;nt.nodes.clear();rl=nt.nodes.new('CompositorNodeRLayers');g=nt.nodes.new('CompositorNodeGlare')
g.glare_type='FOG_GLOW';g.quality='HIGH'
if g.inputs.get('Threshold'):g.inputs['Threshold'].default_value=1.25
if g.inputs.get('Strength'):g.inputs['Strength'].default_value=.55
if g.inputs.get('Size'):g.inputs['Size'].default_value=.29
nt.links.new(rl.outputs[0],g.inputs[0]);co=nt.nodes.new('CompositorNodeComposite');nt.links.new(g.outputs[0],co.inputs[0])
rl.location=(-460,130);g.location=(-180,130);co.location=(140,130)
S.frame_set(43);S.render.filepath='//renders/'
if args.save:
    bpy.ops.wm.save_as_mainfile(filepath=str(args.dst/'Fallen.blend'),compress=True)
if args.dry:sys.exit(0)
if ':'in args.frames:
    fr=[int(k)for k in args.frames.split(':')]
    frames=range(fr[0],fr[1]+1,*fr[2:])
else:frames=map(int,args.frames.split(','))
for f in frames:
    dst=args.dst/f'f{f:03}.png'
    if dst.exists() and dst.stat().st_size>4096:continue
    S.frame_set(f);S.render.filepath=str(dst);bpy.ops.render.render(write_still=True)
    print('CAPTURE',f,flush=True)
