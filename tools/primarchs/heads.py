"""Anatomy and sculpted hair. MakeHuman CC0 face topology, customised and
painted independently. The supplied reference photos never enter a shader."""
from core import *
from mathutils.bvhtree import BVHTree
from functools import lru_cache
data=work/'mesh'
pale=make('Portrait XIII | Warm fair skin','CF957B',.01,.565,grain=.062)
paler=make('Portrait IX | Angel flesh','DEAE97',.012,.571,grain=.055)
tan=make('Portrait V | Steppe bronze','B67B57',.013,.574,grain=.068)
shade=[make('Portrait '+n+' | Flesh shade',v,.025,.547,grain=.046)for n,v in zip('GSK',['AF6D57','C78671','8F503B'])]
lips=[make('Portrait '+n+' | Lips',v,.01,.515,grain=.036)for n,v in zip('GSK',['A35B53','B97467','8C493A'])]
whites=make('Portrait | Sclera','E9D9C9',.1,.414,grain=0)
blick=make('Portrait | Iris','416A82',.145,.287,coat=.28,grain=0)
umber=make('Portrait | Eyelid shade','4B2624',0,.602,grain=0)
strand=[make('Tress | '+a,h,.16,r,grain=.08)for a,h,r in [
 ('Bronze gold','765029',.522),('Pale blond','C69551',.456),('Light blond','FFE3A0',.38),
 ('Sable','170F13',.49),('Raven','2A2932',.458),('Blue-black gloss','5D606E',.391),
 ('Ash blond','AA8457',.524),('Cool gold','DAC295',.483)]]
leaf1=make('XIII | Laurel','187059',.36,.356,coat=.17)
leaf2=make('XIII | Laurel highlights','489876',.29,.378)
@lru_cache(None)
def raw_head():
 lines=(data/'base.obj').read_text('utf8').splitlines()
 xyz=np.array([list(map(float,s.split()[1:])) for s in lines if s.startswith('v ')])
 fs=np.array([[int(n.split('/')[0])-1 for n in ln.split()[1:]] for ln in lines[lines.index('g body'):lines.index('g helper-tights')]if ln.startswith('f ')])
 return xyz,fs
@lru_cache(None)
def target(n):
 t=np.zeros_like(raw_head()[0]);a=np.loadtxt(data/(n+'.target'),ndmin=2)
 if len(a):t[a[:,0].astype(int)]=a[:,1:]
 return t
def head_mesh(code,mat,lip,shadow):
 idx='GSK'.index(code)
 h,polys=raw_head();h=h.copy()
 eastern=[.018,.0,.9][idx];age=[.65,.04,.49][idx]
 for a,u in [('caucasian',1-eastern),('asian',eastern)]:
  for period,v in [('young',1-age),('old',age)]:
   if u*v:h+=target(a+'-male-'+period)*u*v
 for k,w in [('chin-width-incr',(.54,.035,.361)),('chin-bones-incr',(.49,.065,.22)),('chin-prominent-incr',(.29,.04,.24)),('mouth-angles-down',(.36,.115,.479)),('head-square',(.62,-.04,.24)),('eyebrows-angle-down',(.815,.29,.78)),('eyebrows-trans-forward',(.41,.16,.46)),('eyebrows-trans-down',(.158,.081,.22)),('nose-width3-incr',(.1,0,.048)),('l-eye-height2-decr',(.16,.09,.22)),('r-eye-height2-decr',(.16,.09,.22))]:
  h+=target(k)*w[idx]
 l=h[13606:13614].mean(axis=0);r=h[13614:13622].mean(axis=0)
 v=(h-(l+r)/2)*10/l[0]
 q=np.column_stack((v[:,0],-v[:,2]-19.,v[:,1]))
 q[:,0]*=[1.051,.98,1.063][idx];q[:,2]*=[.95,1.002,.985][idx]
 # planes of the forehead, infraorbital region and jaw; retain eyeball sockets
 for j,(x,y,z) in enumerate(q):
  if abs(x)>27 or y>0 or z>32 or z<-43:continue
  a=abs(x)
  def spot(centre,h,w,d):
   return exp(-((a-centre)/w)**2-((z-h)/d)**2)
  q[j,1]+=(-spot(9,5,7,3.1)*[1.59,.82,1.35][idx]+spot(12,-4.1,7,1.62)*.68
      -spot(15,-8.3,5,4)*[1.65,1.16,1.59][idx]+spot(14,-19,6,6)*[1.4,1.03,.84][idx]
      -spot(3,-34,11,4.5)*[1.35,.57,.91][idx])
 # Retain face, jawline, ears, scalp and upper neck.
 select=(q[:,2]>-47.1)&(np.abs(q[:,0])<38)
 part=polys[np.all(select[polys],axis=1)]
 ids,ix=np.unique(part.flatten(),return_inverse=True);pts=q[ids];faces=ix.reshape(part.shape)
 # Seal the open neck edge and smooth the anatomical mesh once.
 bm=bmesh.new();indices=[bm.verts.new(co)for co in pts]
 for face in faces:bm.faces.new([indices[n]for n in face])
 bm.normal_update()
 boundary=[e for e in bm.edges if e.is_boundary and all(t.co.z<-39 for t in e.verts)]
 if boundary:bmesh.ops.holes_fill(bm,edges=boundary,sides=0)
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 me=bpy.data.meshes.new('_portrait');bm.to_mesh(me);bm.free()
 ob=bpy.data.objects.new('_portrait',me);scene.collection.objects.link(ob)
 if not lite:
  mod=ob.modifiers.new('Portrait polish','SUBSURF');mod.levels=1;mod.render_levels=1
  bpy.context.view_layer.update()
  dep=bpy.context.evaluated_depsgraph_get()
  o=ob.evaluated_get(dep);fine=o.to_mesh()
 else:fine=me
 pts=[v.co.copy()for v in fine.vertices];faces=[tuple(f.vertices)for f in fine.polygons]
 if not lite:o.to_mesh_clear()
 bpy.data.objects.remove(ob,do_unlink=True);bpy.data.meshes.remove(me)
 colors=[]
 for face in faces:
  x,y,z=sum((pts[i]for i in face),V())/len(face)
  a=abs(x);c=mat
  if y<-20 and a<8.2 and abs(z+22.4-.028*a*a*(-1))<2.19*(1-(a/10)**2):c=lip
  if y<-14 and 5<a<16 and -4.4<z<-2.55 and idx!=1:c=shadow
  if y<-15 and a<4.8 and -16.5<z<-15.1:c=shadow
  colors.append(c)
 geo(pts,faces,colors)
 bvh=BVHTree.FromPolygons(pts,faces)
 def skin(x,z,pad=.08):
  pt,n,i,d=bvh.ray_cast((x,-96,z),(0,1,0),200)
  return V((x,pt.y-pad if pt else -18,z))
 return skin
def locks(points,widths,palette,guide=Y,marks=3,steps=4,flat=.83):
 # Chiselled and shaded physical locks. Individual accent grooves follow
 # the line of each curl, on both the windward and leeward sides.
 p=list(map(V,points));N=3 if lite else steps
 path=dense(p,N);w=dense(widths,N)
 rows=[];rails=[[]for _ in range(3)]
 u=V(guide)
 for j,c in enumerate(path):
  direction=path[min(len(path)-1,j+1)]-path[max(0,j-1)]
  R=align(direction,u);u=R@X;v=R@Y
  rad=max(.052,w[j])
  sides=7 if lite else 12
  rows.append([c+rad*((1+.082*cos(4*t))*cos(t)*u+flat*(1+.092*cos(4*t))*sin(t)*v)for t in (tau*a/sides for a in range(sides))])
  for a,t in enumerate([pi,1.77*pi,.135*pi]):rails[a].append(c+rad*(1.018*cos(t)*u+flat*sin(t)*v))
 stitch(rows,palette[1],bands=lambda j,k:palette[0]if k in (1,2,3)else palette[1])
 if micro and marks:
  for i,rail in enumerate(rails[:marks]):
   sweep(rail,[max(.028,a*(.108 if i==0 else .066))for a in w],palette[2]if i!=2 else palette[0],5,1)
def laurel(r,z,tilt,golden=False):
 shade0=gold if golden else leaf1;hi=bright if golden else leaf2
 with frame((0,1,z),(tilt,0,0)):
  for s in (-1,1):
   path=[(s*r*sin(t),-1.16*r*cos(t),.75*cos(t)) for t in np.linspace(.035,2.44,27)]
   sweep(path,1.05,darkgold if golden else deepteal,8,1)
   for j in range(12):
    t=.155+j*.185
    a=V((r*s*sin(t),-1.16*r*cos(t),cos(t)*.75))
    q=V((s*cos(t),1.16*sin(t),0));o=V((s*sin(t),-cos(t),0))
    for side in (-1,1):
     dn=Z*(.59*side+.28)
     tip=a+q*9.7+o*2.05+dn*10.15
     mid=(a+tip)/2+o*.6
     bladepath([a,mid,tip],[.62,2.49,.10],1.05,shade0,hi,guide=Z,steps=2)
     if micro:sweep([a+o*.9,mid+o*1.05,tip],[.23,.43,.04],hi,5,2)
  jewel((0,-1.16*r-1.4,0),3.95,ruby if golden else gold)
def hair_G():
 root,mid,shine=strand[0],strand[6],strand[7]
 orb((0,6.5,17.2),(26.5,32.6,25.3),mid,32)
 for i in range(32):
  x=-23+i*1.5+rand(-.63,.63);f=abs(x/25);z=23.1-5*f*f-3.4*exp(-.028*x*x)
  y=-24+13*f*f
  pts=[(x,y+1,z+rand(-1.75,1.0)),(x+.6+rand(-.85,1.22),y+rand(-1.7,.52),z+rand(3.4,6.3)),(x-1.9+rand(-.96,1.7),-15+4*f+rand(-2,2),38.8-11*f*f+rand(-2.,1.7)),(x*.86-4+rand(-1.2,1.2),4.4,44.4-12*f*f+rand(-2.2,2.7)),(x*.79-2,21.8,39.1-11*f*f),(x*.69,33.0,20)]
  # Keep the crown low under the halo. Break the silhouette in clumps.
  wave=sin(.42*x+.64);bend=-2.6+wave*1.66
  pts=[V(t) for t in pts]
  pts[1]+=V((bend*.39,-1.6+.9*wave,-1.27))
  pts[2]+=V((bend,-1.4+wave,-1.68+wave*.84))
  pts[3]+=V((bend*1.72,-4.3+wave*1.8,-1.6+1.01*wave))
  pts[4]+=V((bend*.69,0.,-.91))
  locks(pts,[.12,2.38,2.86,2.83,2.39,.23],(root,mid,shine)if i%9!=1 else (mid,shine,shine),X,2,3,.625)
 for s in (-1,1):
  for j in range(7):
   t=j*.97
   pts=[(s*(18.3+.28*t),-16.4+.86*t,13.2+t),(s*(19.2+.51*t),-11+.86*t,21.8+t),(s*(22.7-.52*t),-2.5+t,27.4+t),(s*(20.1-.62*t),12.1+t,29.8+t),(s*17.,25.6+t,24+t)]
   locks(pts,[.27,2.53,2.47,1.82,.24],(root,shine,shine)if j in(0,2,5)else (root,mid,shine),X,1,3,.64)
 for s in (-1,1):
  for k in range(8):
   y=-12+5.2*k
   locks([(s*23.6,y,4.1+(k<2)*2),(s*25,y-1,11),(s*24,y+.4,20),(s*21,y+3,25)],[1.1,2.97,2.74,.7],(root,mid,shine),X,1,3)
 # Close-cropped nape and combed sideburns behind the wreath.
 for i in range(27):
  a=-1.52+i*.116;v=V((sin(a),cos(a),0))
  def backlock(rx,ry,h):return V((sin(a)*rx,ry*cos(a)+7.8,h))
  pts=[backlock(19,28,26.9),backlock(21.5,31.45,19.4),backlock(24,32.5,9.1),backlock(23.5,31.2,-2+min(1,abs(a))*.95),backlock(22,29,-11.2+abs(a)*8)]
  locks(pts,[1.4,3.06,3.29,2.66,.22],(root,mid,shine),v,2,3)
 laurel(28.4,15.7,-3.4)
def hair_S():
 P=(strand[0],strand[1],strand[2])
 orb((0,9,18),(27,35,27),P[0],32)
 for i in range(44):
  t=tau*((i*.618033)%1);v=V((sin(t),-cos(t),0))
  outside=i<29
  f=1 if outside else rand(.08,.76)
  p=V((v.x*23*f,2+v.y*26*f,(14 if outside else 35)+3*cos(t)))
  if cos(t)<-.12:p.z-=12
  high=rand(78,113)if outside else rand(100,134)
  base=rand(1,3);phase=rand(-1.8,1.8)+t*2.1;wav=rand(3.2,8.1)
  endx=rand(-12,15)
  seq=[p]
  for j in range(1,10):
   u=j/9;h=24+(high-24)*u
   rr=f*(29+4*sin(4*u)-u*8)
   xyz=V((v.x*rr+sin(u*8.3+phase)*wav*u**.49+endx*u**2-10*u+13*u**3,
           v.y*rr+sin(u*7.6+phase)*5.1+7+u*23+u**3*13,
           h-5.6*(1-u)*v.y**2))
   seq.append(xyz)
  seq[1]=mix(p,seq[2],.42)+v*5.
  seq[2]+=v*3.4
  locks(seq,[1.8,4.31,5.18,5.41,5.24,4.44,3.88,2.84,1.45,.091],P,v,2,4)
 for s in (-1,1):
  for k in range(5):
   pts=[(s*(16+k*1.54),-12+5*k,12),(s*(24+1.*k),-7+4*k,17+rand(-5,4)),(s*(30+1.2*k),9+4*k,23+rand(-4,6)),(s*(26+k),19+4*k,42+rand(-6,5)),(s*(37+1.5*k),23+5*k,56+rand(-6,5)),(s*(33+k),24+4*k,75+rand(-5,9)),(s*(33+k+rand(-4,6)),26+5*k,85+rand(-3,9))]
   locks(pts,[.7,4.37,4.36,4.22,3.76,1.98,.045],P,X,2,5)
  for k in range(3):
   pts=[(s*20,-13+k*4,14),(s*25,-9+k*4,2),(s*(26+k*1.3),4+2*k,-8),(s*27,14,3),(s*29,13,27)]
   locks(pts,[.9,2.4,3.3,2.7,.1],P,X,2,4)
 laurel(27.5,14.4,-3.7,True)
 for i in range(-2,3):
  x=i*5.
  bladepath([(x,-30,16+abs(i)*.4),(x*1.22,-29,22),(x*1.54,-24,36-abs(i)*3)],[.92,2.67,.053],1.31,gold,bright)
def hair_K(skin):
 P=(strand[3],strand[4],strand[5])
 for i in range(-5,6):
  x=i*1.42
  locks([(x,-22,24.4+abs(i)*.53+.38*sin(4.61*i)),(x*1.32+.62*sin(2.74*i),-14,36+cos(i)*.56),(x*1.41,0,41),(x*1.35,16,39.5),(x*1.2,31,32),(x,38,12)],[.26,1.89,3.46,3.,2.4,.07],P,Y,1,2)
 band((0,7,46),9,15,darkgold)
 for z in [41,45,49,53]:band((0,7,z),10,2.62,bright if z in (41,53)else seal)
 for j in range(10):
  v=V((cos(tau*j/10),sin(tau*j/10),0))
  orb(v*9.93+V((0,7,47.18)),1.56,gold,8)
  if j%2==0:orb(v*10.9+V((0,7,47.18)),1.01,ruby,8)
 for k in range(22):
  t=tau*k/22;v=V((cos(t),sin(t),0))
  def q(p,r):return V(p)+v*r
  tail=[q((0,7,53),6),q((1,7,66),11),q((10,10,82),12),q((28,15,83),12),q((48,22,65),13),q((77,31,59),11),q((102,36,46),10),q((126,45,25),6),q((147+rand(-21,32),49+rand(-16,15),14+rand(-15,18)),2)]
  for j,p in enumerate(tail):
   p.z+=sin(t+1)*min(j,3)*3.6+sin(t*3.5+j*1.32)*min(j*.88,4.)
  tail=[V(z)for z in tail]
  for j,key in enumerate(tail):
   a=j/(len(tail)-1)
   key.z+=(3.76*sin(k*1.312+5.4*a)-3.33*cos(k*1.532))*(a**2)
   key.y+=3.46*sin(k*2.31+4.74*a)*(a**2)
  locks(tail,[1.7,4.03,5.44,6.18,5.41,4.9,4.26,2.58,.08],P,v,2,3)
 orb((0,-21.8,-34.2),(13.3,6.65,10.4),P[0],22)
 # Pointed moustache, jaw beard and temple whiskers.
 for s in [-1,1]:
  for i in range(5):
   a=i*.62
   locks([skin(s*.6,-17.65-a,.46),skin(s*4.3,-18-a,.8),skin(s*9.1,-20-a,1),skin(s*11.8,-24-a,1.2),skin(s*(12.6-.22*i),-29-a,1.64),V((s*(14.32+.44*i),-26.4,-34.54-i))],[.39,1.46,1.75,1.59,1.47,.086],P,Y,1,3)
  for i in range(12):
   x=7+i*.95
   locks([skin(s*x,-26+.71*i),skin(s*(x-.6),-30+.42*i,.4),V((s*(x-.6),-24+.88*i,-37+i*.44)),V((s*(x-4),-21+i*.92,-47+i*1.23))],[.55,1.8,2.38,.07],P,Y,1,3)
  for i in range(6):
   x=.6+i*1.7
   locks([skin(s*x,-25.8-.24*i+rand(-.55,.64),.02),skin(s*x,-30,.88),skin(s*x,-35,1.9),V((s*x*.88,-24.1,-42)),V((s*x*.54,-19.5,-54.8+rand(-3,2)+i*.77))],[.49,2.1,2.3,2.6,.035],P,Y,1,3)
 # The warm red lightning stripe is conformal to the brow, not a floating card.
 points=[(-6,24),(10,24),(-.8,14),(5.4,14),(-8.4,3),(-4,11),(-9.1,11)]
 # Three strips share the same skin projection. No stacked wires or open slivers.
 for row in [[(-6,10,24),(-8.92,-.8,14)],[(-8.92,5.4,14),(-9.1,1.67,11)],[(-4,1.67,11),(-8.4,-8.28,3)]]:
  (x0,x1,z0),(x2,x3,z1)=row
  nu=7;nv=8;v=[]
  for t in np.linspace(0,1,nv+1):
   for x in np.linspace(mix(x0,x2,t),mix(x1,x3,t),nu+1):
    z=mix(z0,z1,t)
    x=x+.113*sin(1.5*z)+.079*sin(3.9*z)
    v.append(skin(x,z,.43))
  faces=[]
  for j in range(nv):
   for i in range(nu):
    k=j*(nu+1)+i;faces.append((k,k+nu+1,k+nu+2,k+1))
  geo(v,faces,red)
 # A broken stroke parallels the broad lightning tattoo at the left temple.
 for a,b in [((9.5,22.1),(1.32,14.97)),((4.42,12.32),(-6.73,3.96))]:
  q=[skin(*mix(V(a),V(b),t),.43) for t in np.linspace(0.,1.,8)]
  sweep(q,lambda t:.048+.35*sin(pi*t),seal,6,1)
def portrait(code,pos,angle,sc,field=False):
 idx='GSK'.index(code);flesh=[pale,paler,tan][idx];lip=lips[idx];shadow=shade[idx]
 with piece('Head · portrait',pos,angle,sc,rate=.54):
  skin=head_mesh(code,flesh,lip,shadow)
  for s in (-1,1):
   x=[10.17,9.83,10.25][idx]*s
   orb((x,-19,-.065),(5.22,5.24,5.23),whites,24)
   q=.33 if code=='K' else -.2
   orb((x+q,-23.92,-.09),(2.0,.52,2.11),blick if code!='K'else leather,19)
   orb((x+q,-24.34,-.04),(1.065,.264,1.174),ink,16)
   orb((x+q-.47,-24.74,.45),.428,pearl,n=10)
   # A dark curved upper lid and painted lower ridge, fitted to each face.
   lid=[skin(s*a,z,.20)for a,z in [(5.35,-.42),(7.5,.66),(10.21,1.24),(13.63,1.27),(15.47,.79),(16.3,.21)]]
   sweep(lid,[.065,.315,.43,.402,.284,.045],umber,7,2)
   sweep([skin(s*a,z,.12)for a,z in [(5.43,-.66),(9.6,-1.68),(13.1,-1.47),(16.1,-.01)]],[.03,.269,.215,.04],shadow,7,2)
   if code!='S':
    sweep([skin(s*a,z,.15) for a,z in [(15.75,-1.03),(18.94,-1.7),(21.03,-3.64)]],[.11,.392,.03],shadow,6,2)
   brow=[(3.13,2.45),(5.65,3.19),(10.06,4.32),(14.28,5.56),(18.17,4.82),(19.0,4.12)]
   if code=='S':brow=[(a,b+.72)for a,b in brow]
   lift=[.26,.81,.73,.52,.29,.02]
   points=[skin(s*a,b,k)for (a,b),k in zip(brow,lift)]
   sweep(points,[.43,1.43,1.52,1.19,.57,.03],strand[3]if code=='K'else (darkgold if code=='S'else leather),9,3)
   for i in range(9 if micro else 0):
    p=(i+.5)/11
    w=cat(points,p)
    sweep([w+V((0,-.56,-.38)),w+V((s*.84,-1,.57)),w+V((s*1.47,-.84,1.54))],[.26,.38,.04],strand[4]if code=='K'else strand[6],5,2)
   for values,color,width in [([(1.65,5.14),(2.44,8.85),(4.6,11.5)],shadow,.27), ([(4.78,-14.7),(7.21,-16.58),(9.75,-20.9),(10.81,-24.86)],shadow,.51), ([(6.2,-3.53),(10,-4.27),(14,-3.94),(17.2,-2.68)],shadow,.31)]:
    if code=='S':width*=.34
    u=[skin(s*a,b,.04)for a,b in values]
    sweep(u,lambda t:.035+width*sin(pi*t),color,5,3)
   sweep([skin(s*a,z)for a,z in [(1.7,-16),(2.79,-15.49),(4.26,-15.08)]],[.1,.59,.205],umber,6,3)
   # Set a broken crescent below each eye. Dark inner lid, light lower
   # cheek plane and temple folds help the face stay legible at card size.
   if code!='S':
    for k in (0,1):
     u=[skin(s*a,b-1.84*k,.118)for a,b in [(11.5,-2.83),(15.6,-2.48),(18.32,-3.22),(20.4,-4.76)]]
     sweep(u,[.025,.291,.218,.026],shadow,5,3)
   if code=='G' and s==1:
    for start,end in [((8.6,11.64),(13.78,2.84)),((14.01,-1.34),(18.7,-7.1))]:
     u=[skin(*mix(V(start),V(end),t),.23)for t in np.linspace(0,1,9)]
     sweep(u,lambda t:.07+.468*sin(pi*t),shadow,6,1)
  mouth=[skin(x,-21.52-(x/8.2)**2*(.41 if code=='S'else 1.04),.25)for x in np.linspace(-8.5,8.5,23)]
  sweep(mouth,lambda t:.062+.6*sin(pi*t),umber,8,1)
  if code!='S'and micro:
   for i,z in enumerate([11.74,15.66]):
    a=[skin(x,z+sin(x*.45+i)*.32+.017*x*x,.046)for x in range(-11,12)]
    sweep(a,lambda t:.025+.239*sin(pi*t),shadow,5,1)
  if code=='K':hair_K(skin)
 with piece('Head · hair and crown',pos,angle,sc,rate=.258):
  if code=='S':
   if field:
    from fieldangel import tresses
    tresses()
   else:hair_S()
  elif code=='G':hair_G()
