'use strict';
const periods=[72,32,56,144,84,84,84,72],heads=[0,73,106,163,308,393,478,563];
const tags={G:['XIII  /  ULTRAMARINES','罗伯特·基里曼','帝皇之剑　·　统御之手'],S:['IX  /  BLOOD ANGELS','圣吉列斯','赤红之刃　·　天使双翼'],K:['V  /  WHITE SCARS','察合台可汗','白虎弯刀　·　赤色披风'],ALL:['XIII    ·    IX    ·    V','三位忠嗣','基里曼　／　圣吉列斯　／　察合台可汗']};
const radians=x=>x*Math.PI/180;
const bytes=s=>Uint8Array.from(atob(s),c=>c.charCodeAt(0));
const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(b,x));
const lerp=(x,y,u)=>x*(1-u)+y*u;
function check(test,s){if(!test)throw Error(s)}
function readModel(u,pose){
 const d=new DataView(u.buffer,u.byteOffset,u.length);let p=0;
 const b=()=>d.getUint8(p++),i=()=>{p+=4;return d.getUint32(p-4,true)},f=()=>{p+=4;return d.getFloat32(p-4,true)};
 const word=n=>{const t=u.subarray(p,p+n);p+=n;return String.fromCharCode(...t)};
 check(word(4)==='P4M4','模型版本错误');
 const code=word(1),n=b(),m=b(),l=b();
 check(n<33&&m<=64&&l===3,'模型结构异常');
 const binds=new Float32Array(32*3),bones=[],colors=new Float32Array(64*4),finish=new Float32Array(64*2);
 for(let j=0;j<n;j++){
  const label=word(b()),parent=b(),native=b();
  bones.push({label,parent,native});
  for(let k=0;k<3;k++)binds[j*3+k]=f();p+=16;
 }
 for(let j=0;j<m;j++){
  for(let z=0;z<3;z++)colors[4*j+z]=Math.pow(b()/255,2.2);
  colors[4*j+3]=b()/255;finish[2*j]=b()/255;finish[2*j+1]=b()/88;
 }
 const lods=[];
 for(let j=0;j<l;j++){
  let size=i(),count=i();
  const verts=u.subarray(p,p+size*24);p+=size*24;
  const indices=u.subarray(p,p+count*4);p+=count*4;
  lods.push({size,count,verts,indices});
 }
 check(p===u.length&&pose.length===4+636*n*28,'动作数据不完整');
 const samples=new Float32Array(pose.buffer,pose.byteOffset+4);
 return {n,m,code,binds,bones,colors,finish,lods,samples,q:new Float32Array(32*4),pos:new Float32Array(32*3),place:new Float32Array(4)};
}
function animate(a,clip,time){
 const k=Math.min(periods[clip]-1,Math.floor(time)),j=heads[clip]+k;
 const n=a.n,u=clamp(time-k),r=a.samples;
 const ease=clamp((time/periods[clip]-.89)/.11),seam=ease*ease*(3-2*ease);
 for(let t=0;t<n;t++){
  let x=(j*n+t)*7,y=x+n*7,b=(heads[clip]*n+t)*7;
  const sign=(r[x+3]*r[y+3]+r[x+4]*r[y+4]+r[x+5]*r[y+5]+r[x+6]*r[y+6])<0?-1:1;
  let dot=0;
  for(let h=0;h<3;h++)a.pos[3*t+h]=lerp(lerp(r[x+h],r[y+h],u),r[b+h],seam);
  for(let h=0;h<4;h++){const value=lerp(r[x+3+h],r[y+3+h]*sign,u);a.q[4*t+h]=value;dot+=value*r[b+3+h]}
  let length=0;
  for(let h=0;h<4;h++){
   const v=lerp(a.q[4*t+h],r[b+3+h]*(dot<0?-1:1),seam);
   length+=v*v;a.q[4*t+h]=v;
  }
  let inv=1/Math.sqrt(length);for(let h=0;h<4;h++)a.q[4*t+h]*=inv;
 }
}
const base=`#version 300 es
precision highp float;
precision highp int;
uniform vec3 target;
uniform vec2 az;
uniform vec2 tilt;
uniform vec2 halfView;
vec3 turn(vec3 v,vec2 a){return vec3(v.x*a.x-v.z*a.y,v.y,v.z*a.x+v.x*a.y);}
vec3 cam(vec3 p){
 vec3 v=turn(p-target,az);
 return vec3(v.x,v.y*tilt.x-v.z*tilt.y,v.y*tilt.y+v.z*tilt.x);
}
vec3 uncam(vec3 v){
 return turn(vec3(v.x,v.y*tilt.x+v.z*tilt.y,-v.y*tilt.y+v.z*tilt.x),vec2(az.x,-az.y));
}
const vec3 key=vec3(-.514496,.685994,.514496);
vec3 toSun(vec3 p){
 vec3 v=p-vec3(0,2,0),x=normalize(cross(vec3(0,1,0),key)),y=cross(key,x);
 return vec3(dot(v,x)/8.,dot(v,y)/8.,-dot(v,key)/14.);
}
`;
const skinVert=base+`
layout(location=0) in vec3 vert;
layout(location=1) in vec3 normal;
layout(location=2) in vec2 bones;
layout(location=3) in float w;
layout(location=4) in vec2 pigment;
uniform vec4 localQ[32];
uniform vec3 localP[32];
uniform vec3 rest[32];
uniform vec4 placement;
uniform int depthPass;
out vec3 world;
out vec3 facing;
flat out int paint;
out float ao;
vec3 rotateBy(vec4 q,vec3 v){return v+2.*cross(q.xyz,cross(q.xyz,v)+q.w*v);}
vec3 point(int j){return localP[j]+rotateBy(localQ[j],vert-rest[j]);}
void main(){
 int a=int(bones.x),b=int(bones.y);
 vec3 v=mix(point(a),point(b),w);
 vec3 n=mix(rotateBy(localQ[a],normal),rotateBy(localQ[b],normal),w);
 vec2 turnBy=vec2(cos(placement.w),sin(placement.w));
 world=turn(v*vec3(-1,1,1),turnBy)+placement.xyz;
 facing=turn(n*vec3(-1,1,1),turnBy);
 paint=int(pigment.x);ao=pigment.y/255.;
 vec3 p=cam(world);gl_Position=depthPass==1?vec4(toSun(world),1):vec4(p.xy/halfView,-p.z*.045,1);
}
`;
const shadow=`
uniform highp sampler2D depthTex;
float lightAt(vec3 p,float bias){
 vec3 proj=.5+.5*toSun(p);
 vec2 s=1./vec2(textureSize(depthTex,0));
 float total=0.;
 for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
  total+=step(proj.z-bias,texture(depthTex,proj.xy+vec2(float(i),float(j))*s).r);
 }
 return total/9.;
}
`;
const materialFrag=base+shadow+`
in vec3 world;
in vec3 facing;
flat in int paint;
in float ao;
uniform vec4 colors[64];
uniform vec2 parameters[64];
out vec4 result;
const float pi=3.14159265359;
vec3 highlight(vec3 n,vec3 v,vec3 l,vec3 f0,float rough){
 float nl=max(dot(n,l),.0),nv=max(dot(n,v),.002);
 vec3 h=normalize(v+l);
 float nh=max(dot(n,h),.0),vh=max(dot(v,h),.0);
 float k=(rough+1.)*(rough+1.)*.125,a2=rough*rough*rough*rough;
 float d=nh*nh*(a2-1.)+1.;
 float D=a2/(pi*d*d);
 vec3 fres=f0+(1.-f0)*pow(1.-clamp(vh,0.,1.),5.);
 float G=nv/(nv*(1.-k)+k)*nl/(nl*(1.-k)+k);
 return fres*(G*D/max(4.*nv,.012));
}
vec3 display(vec3 x){
 x=max(vec3(0),x);
 return pow(clamp(x*(2.51*x+.03)/(x*(2.43*x+.59)+.14),0.,1.),vec3(.4545));
}
void main(){
 vec3 n=normalize(facing),v=uncam(vec3(0,0,1));
 vec4 c=colors[paint];float metal=c.a;
 float rough=clamp(parameters[paint].x,.23,.94);
 float glow=parameters[paint].y;
 vec3 diff=c.rgb*(1.-.72*metal);
 vec3 f0=mix(vec3(.041),c.rgb,metal);
 vec3 side=normalize(vec3(.65,.22,.86)),rim=normalize(vec3(.36,.85,-.91));
 float sun=lightAt(world+n*.006,.00033+.0011*(1.-max(0.,dot(n,key))));
 vec3 A=vec3(1.,.864,.684),B=vec3(.559,.73,1.),C=vec3(.88,.968,1.);
 vec3 illum=A*(max(dot(n,key),0.)*1.57*sun)+B*(max(dot(n,side),0.)*.514)+C*(.896*max(dot(n,rim),0.));
 vec3 ambient=mix(vec3(.12,.092,.080),vec3(.356,.398,.54),.5+.5*n.y);
 vec3 velvet=diff*(ambient+illum)*(.24+.76*ao);
 vec3 spec=A*highlight(n,v,key,f0,rough)*sun*2.78;
 spec+=B*highlight(n,v,side,f0,min(.91,rough+.14))*.92;
 spec+=C*highlight(n,v,rim,f0,max(.33,rough)) *2.113;
 vec3 r=reflect(-v,n);
 float strip=.49*pow(max(0.,dot(r,normalize(vec3(-.72,.2,-.68)))),6.)+.409*pow(max(0.,dot(r,normalize(vec3(.12,.71,.49)))),4.);
 vec3 shine=(.21+strip)*f0*mix(vec3(.61,.478,.37),vec3(.81,.924,1.),.5+.5*r.y);
 shine+=.17*vec3(.61,.71,.82)*pow(1.-clamp(dot(v,n),0.,1.),3.);
 result=vec4(display(.779*(velvet+(spec+shine)*(.451+.549*ao))+c.rgb*glow*1.22),1.);
}
`;
const backgroundVert=base+`
out vec2 frag;
void main(){vec2 v=vec2(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.);gl_Position=vec4(v,.999,1.);frag=v;}
`;
const backgroundFrag=base+shadow+`
in vec2 frag;
out vec4 result;
uniform int count;
uniform vec4 roots[3];
float ring(float x,float radius,float width){
 float edge=max(fwidth(x),.0001);return 1.-smoothstep(width-edge,width+edge,abs(x-radius));
}
void main(){
 vec3 v=uncam(vec3(0.,0.,1.));vec3 p=uncam(vec3(frag*halfView,.0))+target;
 p-=v*(p.y/max(.01,v.y));
 float d=length(p.xz);
 vec3 color=vec3(.095,.123,.167)+vec3(.14,.15,.18)*exp(-.024*d*d);
 float brass=ring(d,5.83,.013)+.67*ring(d,5.73,.031)+.35*ring(d,2.487,.014);
 float interval=sin(atan(p.z,p.x)*60.);
 float shadowed=1.;
 for(int j=0;j<3;j++){
  if(j>=count)break;
  vec2 dp=(p.xz-roots[j].xz)*vec2(1.,.782);
  float r=dot(dp,dp);shadowed*=1.-.68*exp(-r*2.25);
 }
 float direct=mix(1.,lightAt(p,.00079),1.-smoothstep(6.,8.,d));
 color+=vec3(.311,.209,.099)*(brass+.41*step(.886,interval)*ring(d,5.586,.049));
 color*=shadowed*(.487+.513*direct);
 float fade=smoothstep(6.1,12.,d);
 color=mix(color,vec3(.064,.085,.116)+.073*exp(-1.26*dot(frag,frag)),fade);
 color*=max(.21,1.-dot(frag,frag)*.214);
 result=vec4(color,1);
}
`;
const depthFrag=`#version 300 es
precision highp float;
void main(){}
`;

function cast(role,actors){
 const positions=role==='ALL'?{G:[-3.36,0,.24,-.062],S:[-.035,0,-.57,0],K:[3.23,0,.27,-.034]}:{[role]:[0,0,0,0]};
 return Object.keys(positions).map(k=>{const a=actors[k];a.place.set(positions[k]);return a});
}
function camera(role,yaw,pitch,aspect,zoom,dx,dy){
 const group=role==='ALL',wing=role==='S',g=role==='G';
 const tilt=[Math.cos(pitch),Math.sin(pitch)],az=[Math.cos(yaw),Math.sin(yaw)];
 const height=group?2.422:wing?2.32:g?2.22:2.394;
 const ax=group?.195:wing?.03:role==='K'?.389:-.13;
 const target=[ax+dx*az[0]+dy*tilt[1]*az[1],height+dy*tilt[0],-dx*az[1]-dy*tilt[1]*az[0]];
 const v=group?3.55:wing?3.082:g?2.974:3.18;
 const s=Math.max(v, (group?6.29:wing?3.42:3.235)/Math.max(.01,aspect))/zoom;
 return {target,tilt,az,halfView:[s*aspect,s]};
}
function xy(a,k,c,W,H){
 const p=a.pos,t=a.place,ct=Math.cos(t[3]),st=Math.sin(t[3]);
 const x=-p[k*3]*ct-p[k*3+2]*st+t[0]-c.target[0],y=p[k*3+1]+t[1]-c.target[1],z=p[k*3+2]*ct-p[k*3]*st+t[2]-c.target[2];
 const u=x*c.az[0]-z*c.az[1],v=y*c.tilt[0]-(x*c.az[1]+z*c.az[0])*c.tilt[1];
 return [(u/c.halfView[0]+1)*.5*W,(1-v/c.halfView[1])*.5*H];
}
const ghostFrag=base+`
// Fading second pose rendered from the angel's own skinned silhouette.
in vec3 world;
in vec3 facing;
uniform float afterGlow;
out vec4 result;
void main(){
 vec3 n=normalize(facing),v=uncam(vec3(0,0,1));
 float term=1.-clamp(abs(dot(n,v)),0.,1.);
 float halo=term*term;
 float detail=.35+.65*abs(dot(n,key));
 vec3 core=mix(vec3(.76,.39,.082),vec3(1.,.869,.535),halo);
 float gleam=.66+.34*sin(21.*world.y+afterGlow*7.);
 result=vec4(core,afterGlow*(.046+detail*.064+.47*halo)*gleam);
}
`;
function renderer(gl) {
 function link(v,f){
  const p=gl.createProgram(),loc=new Map();
  for(const [type,src] of [[gl.VERTEX_SHADER,v],[gl.FRAGMENT_SHADER,f]]){
   const t=gl.createShader(type);gl.shaderSource(t,src);gl.compileShader(t);
   check(gl.getShaderParameter(t,gl.COMPILE_STATUS),gl.getShaderInfoLog(t));
   gl.attachShader(p,t);gl.deleteShader(t);
  }
  gl.linkProgram(p);check(gl.getProgramParameter(p,gl.LINK_STATUS),gl.getProgramInfoLog(p));
  return {p,field:n=>{if(!loc.has(n))loc.set(n,gl.getUniformLocation(p,n));return loc.get(n)}};
 }
 const lit=link(skinVert,materialFrag),ghost=link(skinVert,ghostFrag),shade=link(skinVert,depthFrag),floor=link(backgroundVert,backgroundFrag);
 const tex=gl.createTexture(),sun=gl.createFramebuffer(),side=Math.min(1536,gl.getParameter(gl.MAX_TEXTURE_SIZE));
 gl.activeTexture(gl.TEXTURE0);
 gl.bindTexture(gl.TEXTURE_2D,tex);
 gl.texImage2D(gl.TEXTURE_2D,0,gl.DEPTH_COMPONENT24,side,side,0,gl.DEPTH_COMPONENT,gl.UNSIGNED_INT,null);
 for(const f of [gl.TEXTURE_MAG_FILTER,gl.TEXTURE_MIN_FILTER])gl.texParameteri(gl.TEXTURE_2D,f,gl.NEAREST);
 for(const f of [gl.TEXTURE_WRAP_S,gl.TEXTURE_WRAP_T])gl.texParameteri(gl.TEXTURE_2D,f,gl.CLAMP_TO_EDGE);
 gl.bindFramebuffer(gl.FRAMEBUFFER,sun);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.DEPTH_ATTACHMENT,gl.TEXTURE_2D,tex,0);
 gl.drawBuffers([gl.NONE]);gl.readBuffer(gl.NONE);
 check(gl.checkFramebufferStatus(gl.FRAMEBUFFER)===gl.FRAMEBUFFER_COMPLETE,'显卡不支持深度贴图');
 gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.clearDepth(1);gl.frontFace(gl.CW);
 function upload(lod){
  if(lod.vao)return;
  lod.vao=gl.createVertexArray();gl.bindVertexArray(lod.vao);
  gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ARRAY_BUFFER,lod.verts,gl.STATIC_DRAW);
  gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,gl.createBuffer());gl.bufferData(gl.ELEMENT_ARRAY_BUFFER,lod.indices,gl.STATIC_DRAW);
  [[3,gl.FLOAT,false,0],[3,gl.SHORT,true,12],[2,gl.UNSIGNED_BYTE,false,18],[1,gl.UNSIGNED_SHORT,true,20],[2,gl.UNSIGNED_BYTE,false,22]].forEach(([n,t,norm,off],k)=>{
   gl.enableVertexAttribArray(k);gl.vertexAttribPointer(k,n,t,norm,24,off);
  });
  gl.bindVertexArray(null);
 }
 const roots=new Float32Array(3*4);
 function draw(actors,quality,c,mode,T,light){
  const use=prog=>{
   gl.useProgram(prog.p);const u=prog.field;
   gl.uniform2fv(u('az'),c.az);gl.uniform2fv(u('tilt'),c.tilt);gl.uniform3fv(u('target'),c.target);
   gl.uniform2fv(u('halfView'),c.halfView);gl.uniform1i(u('depthTex'),0);return u;
  };
  const people=(pass,list=actors,alpha=1)=>{
   const u=use(pass);gl.uniform1i(u('depthPass'),pass===shade?1:0);
   if(pass===ghost)gl.uniform1f(u("afterGlow"),alpha);
   list.forEach(a=>{
    const level=a.lods[quality];upload(level);gl.bindVertexArray(level.vao);
    gl.uniform3fv(u('rest[0]'),a.binds);gl.uniform3fv(u('localP[0]'),a.pos);gl.uniform4fv(u('localQ[0]'),a.q);
    gl.uniform4fv(u('colors[0]'),a.colors);gl.uniform2fv(u('parameters[0]'),a.finish);
    gl.uniform4fv(u('placement'),a.place);gl.drawElements(gl.TRIANGLES,level.count,gl.UNSIGNED_INT,0);
   });
   gl.bindVertexArray(null);
  };
  gl.bindTexture(gl.TEXTURE_2D,null);
  gl.bindFramebuffer(gl.FRAMEBUFFER,sun);gl.viewport(0,0,side,side);
  gl.clear(gl.DEPTH_BUFFER_BIT);gl.enable(gl.DEPTH_TEST);gl.disable(gl.CULL_FACE);people(shade);
  gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.viewport(0,0,gl.drawingBufferWidth,gl.drawingBufferHeight);
  gl.bindTexture(gl.TEXTURE_2D,tex);gl.clear(gl.DEPTH_BUFFER_BIT);
  gl.disable(gl.DEPTH_TEST);const u=use(floor);
  actors.forEach((a,i)=>roots.set(a.place,i*4));
  gl.uniform4fv(u('roots[0]'),roots);gl.uniform1i(u('count'),actors.length);
  gl.drawArrays(gl.TRIANGLES,0,3);
  gl.enable(gl.DEPTH_TEST);gl.enable(gl.CULL_FACE);people(lit);
  if(light&&mode===6&&T>7&&T<47){
   const source=actors.find(a=>a.code==='S');
   if(source){
    if(!source.shadow)source.shadow={...source,place:new Float32Array(4),q:new Float32Array(32*4),pos:new Float32Array(32*3)};
    const echo=source.shadow;
    animate(echo,6,3);echo.place.set(source.place);
    const location=worldPoint(source,[-.39,0,-.33]);
    for(let i=0;i<3;i++)echo.place[i]=location[i];
    const alpha=clamp((T-7)/12)*clamp((47-T)/15);
    gl.colorMask(false,false,false,false);people(ghost,[echo],alpha);
    gl.colorMask(true,true,true,true);gl.depthFunc(gl.EQUAL);gl.depthMask(false);
    gl.enable(gl.BLEND);gl.blendFunc(gl.SRC_ALPHA,gl.ONE);
    people(ghost,[echo],alpha);
    gl.disable(gl.BLEND);gl.depthMask(true);gl.depthFunc(gl.LESS)
   }
  }
  gl.disable(gl.CULL_FACE);
 }
 return draw;
}
function bonesOverlay(ctx,actors,c,px){
 const w=ctx.canvas.width,h=ctx.canvas.height;

 for(const a of actors){
  const t=a.bones.map((b,i)=>xy(a,i,c,w,h));
  ctx.lineCap='round';
  for(const pass of [0,1]){
   ctx.lineWidth=(pass?1.55:3.5)*px;
   a.bones.forEach(({parent:j,native:n},k)=>{
    if(j>=t.length)return;
    ctx.strokeStyle=pass?(n?'#fdd188':'#a5e7ff'):'#0b111bd4';
    ctx.beginPath();ctx.moveTo(...t[k]);ctx.lineTo(...t[j]);ctx.stroke();
   });
  }
  ctx.strokeStyle='#071522';ctx.lineWidth=1.8*px;
  a.bones.forEach(({native:n},i)=>{
   ctx.fillStyle=n?'#ffe4a9':'#84d9ff';ctx.beginPath();
   ctx.arc(...t[i],(n?4.3:3.5)*px,0,2*Math.PI);ctx.fill();ctx.stroke();
  });
 }
}


// Keep the full, swept silhouette of this clip in the frame. The support
// points were taken across all three LODs, not from an individual pose.
function stageCamera(list,clip,yaw,pitch,aspect,zoom,dx,dy){
 const group=list.length>1,ca=Math.cos(yaw),sa=Math.sin(yaw),ct=Math.cos(pitch),st=Math.sin(pitch);
 const camYaw=group?0:yaw,ax=Math.cos(camYaw),az=Math.sin(camYaw);
 let left=1e4,right=-1e4,bottom=1e4,top=-1e4;
 const rows=list.map(a=>{
  let min=1e4,max=-1e4;
  const pts=a.profiles[clip];
  // Include floor warnings, ejected projectiles and brake dust in the wide shots.
  function include(x,y,z){
    const u=x*ca-z*sa,v=y*ct-(x*sa+z*ca)*st;
    min=Math.min(min,u);max=Math.max(max,u);bottom=Math.min(bottom,v);top=Math.max(top,v)
  }
  if(clip===4&&a.code==='S')for(let i=0;i<24;i++){
    const t=i*Math.PI/12;include(2.36*Math.cos(t),.06,.82+2.36*Math.sin(t));
  }
  if(clip===4&&a.code==='G')include(0,2.5,3.56);
  if(clip===5&&a.code==='S'){include(0,2.41,6.76);include(0,.06,4.23)}
  if(clip===5&&a.code==='G')for(let x of [-2.24,0,2.24])include(x,.04,x===0?3:1.86);
  if(clip===6)include(0,.06,3.76);
  for(let i=0;i<pts.length;i+=3){
   const x=pts[i]*ca-pts[i+2]*sa,y=pts[i+1]*ct-(pts[i]*sa+pts[i+2]*ca)*st;
   min=Math.min(min,x);max=Math.max(max,x);bottom=Math.min(bottom,y);top=Math.max(top,y)
  }
  return [a,min,max];
 });
 if(group){
  const gap=clip===4?.35:.30;
  let w=rows.reduce((v,[a,p,q])=>v+(q-p)+gap,-gap);
  let origin=-w*.5;
  for(const [a,p,q] of rows){
   a.place.set([origin-p,0,0,yaw]);origin+=q-p+gap;
  }
  left=-w*.5;right=w*.5;
 }else{
  rows[0][0].place.fill(0);left=rows[0][1];right=rows[0][2]
 }
 const padding=.12;
 const s=Math.max(((top-bottom)*.5+padding)/.85,((right-left)*.5+padding)/(Math.max(aspect,.01)*.922))/zoom;
 const x=(left+right)*.5+dx,y=(top+bottom)*.5+dy+.032*s;
 return {az:[ax,az],tilt:[ct,st],target:[x*ax-y*st*az,y*ct,-x*az-y*st*ax],halfView:[s*aspect,s]};
}
function plus(a,b){return [a[0]+b[0],a[1]+b[1],a[2]+b[2]]}
function blend3(a,b,t){return [lerp(a[0],b[0],t),lerp(a[1],b[1],t),lerp(a[2],b[2],t)]}
function spin(q,v){
 const [x,y,z,w]=q,[a,b,c]=v,r=2*(y*c-z*b),s=2*(z*a-x*c),t=2*(x*b-y*a);
 return [a+w*r+y*t-z*s,b+w*s+z*r-x*t,c+w*t+x*s-y*r];
}
function worldPoint(a,p){
 const [x,y,z,u]=a.place,i=Math.cos(u),j=Math.sin(u);
 return [x-p[0]*i-p[2]*j,y+p[1],z+p[2]*i-p[0]*j];
}
function screen(c,w,h,p){
 const x=p[0]-c.target[0],y=p[1]-c.target[1],z=p[2]-c.target[2];
 const u=x*c.az[0]-z*c.az[1],v=y*c.tilt[0]-(x*c.az[1]+z*c.az[0])*c.tilt[1];
 return [(u/c.halfView[0]+1)*.5*w,(1-v/c.halfView[1])*.5*h];
}
function joint(a,label,offset=[0,0,0]){
 const k=a.index[label];
 return plus(a.pos.subarray(k*3,k*3+3),spin(a.q.subarray(k*4,k*4+4),offset));
}
function oldJoint(a,clip,T,label,offset=[0,0,0]){
 const k=a.index[label],b=a.samples;
 function at(t){
  const f=Math.max(0,Math.min(periods[clip],t)),i=((heads[clip]+f)*a.n+k)*7;
  return plus(b.subarray(i,i+3),spin(b.subarray(i+3,i+7),offset));
 }
 const t=Math.floor(T);
 return blend3(at(t),at(t+1),T-t)
}
function energy(ctx,actors,cam,clip,t,dpr){
 if(clip<4||clip>6)return;
 const w=ctx.canvas.width,h=ctx.canvas.height;
 const unit=h/(cam.halfView[1]*2),px=Math.max(.6,Math.min(1.55*dpr,unit*.0105));
 const gold='#ffd692',cream='#ffefd2',red='#fe684e',white='#f7ffff',azure='#7ccafb',ice='#afefff',amber='#ff8b39';
 const at=(x,l,r)=>clamp((x-l)/(r-l)),ramp=(x,s,m,n,e)=>at(x,s,m)*(1-at(x,n,e));
 const rnd=i=>{const v=Math.sin(i*375.217+31.5354)*20485.884;return v-Math.floor(v)};
 const PI=Math.PI;
 ctx.save();ctx.lineCap='round';ctx.lineJoin='round';ctx.globalCompositeOperation='lighter';
 for(const a of actors){
  const project=p=>screen(cam,w,h,worldPoint(a,p));
  const R='att_R_hand',L='att_L_hand',tip=a.sockets.edge,toe=a.sockets.heel;
  const wrist=joint(a,L),edge=joint(a,R,tip);
  function stroke(points,col,size=1,alpha=1,glow=0,fill=false){
   if(alpha<=.001||points.length<2)return;
   ctx.globalAlpha=clamp(alpha);ctx.shadowColor=col;ctx.shadowBlur=glow*px;ctx.strokeStyle=ctx.fillStyle=col;ctx.lineWidth=Math.max(.35,px*size);
   ctx.beginPath();for(let i=0;i<points.length;i++){
    const [x,y]=project(points[i]);if(i===0)ctx.moveTo(x,y);else ctx.lineTo(x,y)
   }
   if(fill){ctx.closePath();ctx.fill()}else ctx.stroke();
  }
  function flare(p,size,col,alpha){
   if(alpha<=.001)return;
   const [x,y]=project(p),r=Math.max(1,size*unit),g=ctx.createRadialGradient(x,y,.01,x,y,r);
   g.addColorStop(0,white);g.addColorStop(.159,col);g.addColorStop(.54,col+'39');g.addColorStop(1,col+'00');
   ctx.shadowBlur=0;ctx.fillStyle=g;ctx.globalAlpha=clamp(alpha);ctx.fillRect(x-r,y-r,2*r,2*r)
  }
  function burst(p,v,col,n,start,life,span){
   for(let j=1;j<=n;j++){
    const age=(t-start-rnd(j)*life*.18)/(life*(.47+.64*rnd(j+32)));
    if(age<=0||age>=1)continue;
    const vel=[v[0]+(rnd(j+1)-.5)*span,v[1]+rnd(j+6)*span,v[2]+(rnd(j+13)-.5)*span];
    const pos=u=>plus(p,[vel[0]*u,vel[1]*u-u*u*1.15,vel[2]*u]);
    stroke([pos(Math.max(0,age-.06)),pos(age)],col,1.2+.7*rnd(j+84),1-age,1.1);
   }
  }
  function circle(center,r,col,strength,from=0,to=PI*2,line=1.6){
   const pts=[];
   for(let i=0;i<=48;i++){const a=lerp(from,to,i/48);pts.push(plus(center,[r*Math.sin(a),0,r*Math.cos(a)]))}
   stroke(pts,col,line,strength,2.8)
  }
  function echo(col,f0,f1,len){
   const v=ramp(t,f0-1,f0+2,f1-2,f1+len);
   if(!v)return;
   const now=Math.min(t,f1),n=Math.min(now-f0,len);
   if(n<=0)return;
   let hi=oldJoint(a,clip,now,R,tip),lo=oldJoint(a,clip,now,R,toe);
   for(let j=1;j<=12;j++){
    const time=now-j/12*n,ht=oldJoint(a,clip,time,R,tip),lt=oldJoint(a,clip,time,R,toe);
    const alpha=(1-j/13)*v;
    stroke([hi,ht,blend3(lt,ht,.41),blend3(lo,hi,.41)],col,.8,.178*alpha,0,true);
    stroke([hi,ht],col,2.35,alpha,4.8);
    stroke([blend3(lo,hi,.902),blend3(lt,ht,.902)],cream,1,.414*alpha,1.3);
    hi=ht;lo=lt;
   }
  }
  const key=a.code+clip;
  if(key==='G4'){
   [27,36,45].forEach((f,j)=>{
    const age=t-f;
    if(age<0||age>10)return;
    const start=oldJoint(a,clip,f,L,a.sockets['muzzle'+(j%2)]);
    const dest=plus(start,[-.11,.013,2.2]);
    const k=at(age,0,6);
    flare(joint(a,L,a.sockets['muzzle'+(j%2)]),.32-.12*k,j===2?amber:gold,1-at(age,.3,4));
    stroke([blend3(start,dest,Math.max(k-.48,0)),blend3(start,dest,k)],gold,2.4,1-at(age,2,7),4);
    burst(start,[0,.18,.61],amber,8,f,9,.57);
    if(age>4){flare(dest,.31,amber,ramp(t,f+4,f+5,f+6,f+10));burst(dest,[0,.11,-.26],amber,9,f+4,8,.52)}
   })
  }else if(key==='G5'){
   const fade=ramp(t,10,23,48,68);
   const base=[0,.04,.29];
   circle(base,2.72,amber,fade*.76,-.96,.96,1.8);
   if(t<37)for(const k of [-1,1])stroke([base,plus(base,[k*2.23,0,1.56])],amber,1,fade*.4);
   echo(amber,25,51,10);
   for(let j=28;j<52;j+=2){
    let p=oldJoint(a,clip,j,R,tip),q=ramp(t,j,j+2,j+4,j+15);
    if(q){flare(p,.306,amber,.46*q);burst(p,[0,.71,0],amber,5,j,16,.7)}
   }
  }else if(key==='G6'){
   const a1=ramp(t,10,22,53,71),a2=ramp(t,27,42,56,74),u=at(t,23,44);
   circle([0,.047,0],1.12,azure,a1,0,2*PI,1.8);
   circle([0,.05,0],1.23,gold,.57*a1);
   const aim=[0,.086,2.47];
   for(let j=0;j<4;j++){
    let a=t*.012+j*PI/2;
    circle(aim,1.19-.525*u,gold,a2,a,a+1.19,2.4);
    circle(aim,1.34-.525*u,azure,a2*.73,a+.11,a+.83,1.6)
   }
   for(let i of [-1,1])stroke([[i*.51,.068,.94],[i*.51,.068,1.35],[0,.068,1.70]],azure,1.7,a2,2.5);
   flare(wrist,.246,azure,a2*.77);flare(edge,.42,gold,a1*.9);
  }else if(key==='S4'){
   const ground=[0,.065,.82],warn=ramp(t,4,14,45,49),crash=ramp(t,46,49,51,65);
   circle(ground,1.21,red,.72*warn,0,2*PI,1.6);
   circle(ground,2.28-1.07*at(t,9,46),gold,warn,0,2*PI,1.45);
   const drop=[];
   for(let i=0;i<=60;i++){let v=i*PI/30;drop.push(plus(ground,[Math.sin(v)*(.42-.22*Math.cos(v)),0,.78*Math.cos(v)]))}
   stroke(drop,red,2.6,warn,3);
   echo(gold,31,49,6);
   const radius=.05+2.4*Math.pow(at(t,46,64),.58);
   circle(ground,radius,cream,crash,0,PI*2,3.6);
   circle(ground,radius*.85,red,.9*crash);
   burst(ground,[0,.51,.1],gold,32,47,21,3.47);flare(ground,1.31,gold,ramp(t,46,48,49,54));
   for(const label of ['L_bladelets','R_bladelets']){
    for(let j=0;j<6;j++){
     const v=t-(23+4*j);if(v<=0||v>26)continue;
     let x=oldJoint(a,clip,23+j*4,label);
     const phase=j*1.822+v*.159+(label[0]==='R'?1.64:0);
     const vx=.21*Math.cos(phase)+.039*Math.sin(phase),vy=.152*Math.sin(phase)+.05;
     const n=label[0]==='R'?1:-1;
     const p=plus(x,[Math.sin(v*.147+j)*.375+.058*n*v,-.018*v-.00241*v*v,-.044*v]);
     const blade=(along,across)=>plus(p,[vx*along+vy*across,vy*along-vx*across,.081*along+.085*Math.cos(phase)*across]);
     const alpha=Math.sin(PI*v/26);
     const base=blade(-.62,0),tip=blade(.71,.044);
     const knots=[base,blade(-.35,-.138),blade(-.13,-.205),blade(.076,-.21),blade(.49,-.063),tip,blade(.251,.168),blade(-.032,.204),blade(-.13,.14),blade(-.208,.168),blade(-.35,.095)];
     stroke(knots,j%2?red:cream,1,alpha*.605,0,true);
     stroke([blade(-.84,-.011),blade(.09,-.042),tip],j%2?amber:gold,.55,alpha*.8,.3);
     for(let r=0;r<3;r++)stroke([blade(-.47+r*.21,-.023),blade(-.26+r*.21,.156)],cream,.35,alpha*.28,0)
    }
   }
  }else if(key==='S5'){
   const f=ramp(t,9,25,49,57),u=at(t,42,54);
   const release=oldJoint(a,clip,42,L);
   const point=t<42?wrist:plus(release,[0,-.12*u,u*3.7]);
   const slope=.73*(1-at(t,29,42));
   let from=plus(point,[.19*slope,-.022-1.12*slope,-1.3*at(t,9,30)]),to=plus(point,[-.288*slope,.034+1.35*slope,1.91*at(t,9,30)]);
   stroke([from,to],red,5,.68*f,6);stroke([from,to],white,2.4,f,1.1);
   stroke([plus(to,[-.14,-.05,-.33]),to,plus(to,[.14,-.05,-.33]),plus(to,[0,.014,-.203])],gold,1,f,3,true);
   for(let side of [-1,1])stroke([[side*.27,.05,.65],[side*.27,.05,4.21]],red,1.6,f*.9);
   flare(wrist,.52,gold,ramp(t,12,25,42,49));burst(wrist,[0,.49,.57],cream,14,39,12,.67)
  }else if(key==='S6'){
   const f=ramp(t,9,21,30,45);
   circle([0,.041,.57],2.12,red,f,-1.08,.81);echo(gold,32,52,7);
   burst(edge,[0,.63,0],gold,14,45,13,1.28);
  }else if(key==='K4'||key==='K5'){
   const light=key==='K5';echo(light?azure:ice,21,40,6);echo(light?white:azure,42,58,7);
   if(light)for(const k of [-1,1]){
    const f=ramp(t,k<0?13:34,k<0?23:43,k<0?32:56,k<0?41:66);
    if(!f)continue;
    const end=[k*1.31,.051,1.855],line=[];
    for(let i=0;i<=13;i++)line.push(plus(blend3([-.56*k,.052,.1],end,i/13),[.203*(rnd(i+Math.floor(t/2))-.5),0,0]));
    stroke(line,azure,2,f,5);flare(edge,.38,ice,f*.84)
   }
  }else if(key==='K6'){
   const f=ramp(t,12,30,53,67);
   for(const s of [-1,1])stroke([[s*.28,.07,.14],[s*.25,.07,2.8],[s*.61,.07,2.7],[0,.07,3.51]],ice,1.4,f*.73,1.5);
   echo(white,21,40,6);
   for(const side of [-1,1]){
    const strip=[];for(let i=0;i<=16;i++){const x=i/16;strip.push(plus(edge,[side*.49*x*x,.11*Math.sin(x*4+t*.2),-2.47*x]))}
    stroke(strip,ice,1.6,f*.69,4)
   }
   burst([0,.08,.68],[0,.62,-1.18],gold,18,32,18,1.53)
  }
 }
 ctx.restore()
}
function start(){
 const id=k=>document.getElementById(k);
 const world=id('world'),overlay=id('rig'),ctx=overlay.getContext('2d'),source=JSON.parse(id('content').textContent);
 id('content').remove();
 const set=(el,y)=>el.setAttribute('aria-pressed',String(y));
 function active(selector,test){for(const el of document.querySelectorAll(selector))set(el,test(el))}
 const banner=id('banner');
 const pad=n=>String(n).padStart(3,'0');
 const htmlImage=(s,mime='png')=>'data:image/'+mime+';base64,'+s;
 let role='ALL',clip=7,T=0,rate=1,paused=matchMedia('(prefers-reduced-motion: reduce)').matches,quality=0;
 let yaw=0,pitch=0,zoom=1,dx=0,dy=0,selected=[],showJoints=false,fx=true,dirty=true,last=0,auto=false,alive=true,atFrame=-1;

 const figures={};
 for(const el of document.querySelectorAll('[data-role] img'))el.src=htmlImage(source.cards[el.parentNode.dataset.role]);
 const names={G:'基里曼',S:'圣吉列斯',K:'可汗'};
 const guards={
  G:'左拳向前，指节对敌。左肘先弯再伸，右手仍能出剑，拳下垂链随后回摆。',
  S:'左手向外侧后方收回，右手斜举赤红之刃。身体转开，让剑锋接触来袭方向。',
  K:'左手把刀鞘压至胯侧，右手以弯刀低接。转身时鞘尾跟随躯干侧倾，避开披风下摆。'
 };
 const normal={
  G:'右手让出空间，左肩前送，以动力拳作一次短促直击。',S:'反握长剑，剑尖从腕下向前短刺，身体顺势退回。',K:'侧身压低重心，以腰胯带动弯刀横切，再把刀带回身侧。'
 };
 const info={
  0:['待机','原地呼吸','静止时观察肩颈、手掌与腿部的重心。',[0,18,36,54],{G:'月桂冠、金色铁光环、统御之手与蓝甲纹章。',S:'翼根支撑高位折翼，外羽垂在背后，空手向下。',K:'弯刀分量在右手，红色战袍和发髻分别跟随躯干与头部。'}],
  1:['行进','地面步态','原地步态循环。实机位移由游戏寻路。',[0,8,16,24],{G:'双肩交替发力，拳套下方的链条跟随反摆。',S:'行进时双翼收在身后。翼根先动，外侧飞羽稍后跟上，翼尖让开脚跟。',K:'留意战袍上段和下摆的时间差，转身时看鞘尾。'}],
  2:['普攻草案','不同的起手','动作设计稿，未替换游戏的普通攻击。',[13,26,31,47],normal],
  3:['连贯演示','从行进到出手','行进、站稳、攻击、收势，连成一段六秒的展示。',[39,83,104,115,139],normal],
  7:['无盾迎击','三种接招方式','版本 1.4.0 已在试兵场启用无盾迎击。',[0,15,24,31,49,64],guards]
 };
 function writePanel(){
  const all=role==='ALL',pattern=clip>=4&&clip<=6;
  const target=id('prose'),seq=id('beats'),tab=id('dossier');
  let where='',topic='',headline='',tips='',keyframes=[],mark=0;
  target.replaceChildren();seq.replaceChildren();
  function para(title,body,muted=false){
   const row=document.createElement('p');if(muted)row.className='muted';
   if(title){const b=document.createElement('strong');b.textContent=title;row.append(b)}
   row.append(document.createTextNode(body));target.append(row)
  }
  if(pattern){
   const index=clip-4,code='ABC'[index];
   where='技能草案　/　'+code;
   if(all){
    topic='同场比较';headline=['点射、俯冲与双斩','横斩、贯穿与变向','统御、预见与突刺'][index];
    for(const c of 'GSK'){
     const d=source.skills[c][index];
     para(names[c]+' · '+d.name,d.anim)
    }
    keyframes=[22,36,43,48,57];mark=43;tips='选中单个原体，查看技能数值、特效和应对方法。'
   }else{
    const d=source.skills[role][index];topic=d.type;headline=d.name;
    keyframes=d.beats;mark=d.mark;
    para('普攻',d.primary);para('动作',d.anim);para('特效',d.fx);para('试算',d.rule);para('应对',d.answer);
    tips=(d.pick?'优先推荐。':'')+'倍率以一次未减免普攻为基准。数值与特效仅供选案。'
   }
  }else{
   const data=info[clip];headline=clip===7&&!all?({G:'动力拳迎击',S:'高位斜剑拨挡',K:'低位弯刀接招'})[role]:data[1];
   where=clip===7?'试兵场 1.4.0　/　动作示范':'离线动作　/　'+data[0];
   topic=clip===7?'无盾迎击':(periods[clip]/24).toFixed(2)+' 秒';
   para('',data[2],clip!==7);
   for(const k of (all?'GSK':role))para(names[k],data[4][k]);
   keyframes=data[3];mark=clip===7?31:keyframes[Math.floor(keyframes.length/2)];
   tips=clip===7?'此处用自编姿态演示迎击。游戏中依来袭动作实时调整双臂。':'点击帧号暂停检查。游戏内沿用原版战斗控制器，附加关节实时求解。'
   if(clip===7&&!all)para('实机判定','根据前臂前伸、胸部朝向与主手剑位调整姿态。不会改变技能和命中时序。',true)
  }
  id('type').textContent=topic;id('where').textContent=where;id('motion').textContent=headline;
  id('stageTitle').textContent=pattern?'技能草案　/　'+('ABC'[clip-4])+'　·　'+headline:(clip===7?'无盾迎击　/　动作示范':info[clip][0]+'　/　离线动作');
  id('focusMark').textContent=tips;
  const hint=document.createElement('span');hint.textContent='关键帧';seq.append(hint);
  for(const i of keyframes){const b=document.createElement('button');b.textContent=pad(i);b.dataset.frame=String(i);b.title='暂停在第 '+i+' 帧';b.onclick=()=>seek(i);if(i===mark)b.style.borderColor='#b58d57';seq.appendChild(b)}
  atFrame=-1;tab.scrollTop=0;
  id('fx').disabled=!pattern;
  id('fx').title=pattern?'开关方案演示特效':'选择 A、B 或 C 方案后可开关特效';
  id('fx').textContent=pattern?(fx?'隐藏特效':'显示特效'):'技能特效';set(id('fx'),fx&&pattern)
 }
 function play(value){paused=!value;id('play').textContent=paused?'播放':'暂停';last=0;dirty=true}
 function fail(e){
  alive=false;console.error(e);world.hidden=overlay.hidden=true;
  id('backup').src=htmlImage(source.still);id('backup').hidden=false;
  id('error').hidden=false;id('error').textContent='三维预览需要 WebGL 2。请在桌面浏览器启用硬件加速。';
  for(const e of document.querySelectorAll('main button,main input,main select'))e.disabled=true;
 }
 try{
 const gl=world.getContext('webgl2',{alpha:false,depth:true,stencil:false,antialias:true,powerPreference:'low-power'});
 check(gl&&ctx,'WebGL2 不可用');
 const draw=renderer(gl);
 for(const k of 'GSK'){
  const a=readModel(bytes(source[k].file),bytes(source[k].pose));
  a.sockets=source[k].sockets;a.profiles=source[k].profiles;a.index={};
  a.bones.forEach((b,i)=>a.index[b.label]=i);
  check(a.code===k,'编号不匹配');figures[k]=a;delete source[k];
 }
 function progress(){
  const n=Math.floor(T);
  if(n!==atFrame){
   atFrame=n;id('code').textContent=pad(n)+' / '+pad(periods[clip]);
   active('[data-frame]',el=>+el.dataset.frame===n);
  }
  id('time').value=T;
 }
 function metrics(){
  const all=selected.reduce((x,a)=>x+a.lods[quality].count/3,0);
  const joints=selected.reduce((x,a)=>x+a.n,0);
  id('triangles').textContent=all.toLocaleString('zh-CN')+' 三角面';
  id('joints').textContent=joints+' 关节 · '+selected.length*11+' 原版挂点';
  id('note').textContent=showJoints?'金色为狮王原生挂点　·　蓝色为衍生关节':clip===7?'离线动作示范　·　实机按姿态调整双臂，保留原版判定':clip>=4?'战斗方案预览　·　技能与演示特效均未写入游戏':'自制离线动作　·　游戏使用实时关节解算';
  dirty=true;
 }
 function autoOrbit(value){auto=value;id('orbit').textContent=auto?'停转':'环看';set(id('orbit'),value);last=0;dirty=true}
 function preset(k){
  autoOrbit(false);
  yaw=radians(({home:role==='ALL'?0:role==='S'?-7:-15,side:87,rear:180,top:-33})[k]);
  pitch=radians(k==='top'?53:role==='ALL'?12:10);zoom=1;dx=dy=0;dirty=true;
  for(const i of ['home','side','rear','top'])set(id(i),i===k)
 }
 function reset(){preset('home')}
 function view(k){
  role=k;selected=cast(k,figures);
  active('[data-role]',el=>el.dataset.role===k);
  ['legion','subject','arms'].forEach((key,i)=>id(key).textContent=tags[k][i]);
  id('art').classList.toggle('all',k==='ALL');
  banner.src=htmlImage(k==='ALL'?source.still:source.banners[k]);
  banner.alt=tags[k][1]+' · 兵牌画像';
  writePanel();reset();metrics();progress();
 }
 function mode(k){clip=k;active('[data-mode]',el=>+el.dataset.mode===clip);
  T=0;id('time').max=periods[clip];zoom=1;dx=dy=0;writePanel();metrics();progress();play(!matchMedia('(prefers-reduced-motion: reduce)').matches)
 }
 function seek(t){play(false);T=clamp(t,0,periods[clip]);progress()}
 function step(d){const n=periods[clip];let v=Math.round(T)+d;seek(v<0?n-1:v>n?1:v)}
 function zoomBy(v){zoom=clamp(zoom*v,.52,4.8);dirty=true}
 function currentCam(){return stageCamera(selected,clip,yaw,pitch,world.width/world.height,zoom,dx,dy)}
 function frame(ts){
  if(!alive)return;
  try{
   const elapsed=last?Math.min(.067,(ts-last)/1e3):0;
   if((dirty||((!paused||auto)&&elapsed>=.015))){
    last=ts;
    const mult=Math.min(devicePixelRatio||1,2.25,2440/Math.max(1,world.clientWidth));
    const width=Math.max(1,Math.round(world.clientWidth*mult)),height=Math.max(1,Math.round(world.clientHeight*mult));
    if(world.width!==width||world.height!==height){
     world.width=overlay.width=width;world.height=overlay.height=height;
    }
    if(!paused)T=(T+elapsed*24*rate)%periods[clip];
    if(auto)yaw+=.33*elapsed;
    const cam=currentCam();
    for(const a of selected)animate(a,clip,T);
    draw(selected,quality,cam,clip,T,fx);
    const liveFx=fx&&clip>=4&&clip<=6;
    overlay.hidden=!showJoints&&!liveFx;
    if(!overlay.hidden){
     ctx.clearRect(0,0,width,height);
     if(liveFx)energy(ctx,selected,cam,clip,T,mult);
     if(showJoints)bonesOverlay(ctx,selected,cam,mult)
    }
    if(dirty)check(gl.getError()===gl.NO_ERROR,'绘制异常');
    progress();dirty=false;
   }
   requestAnimationFrame(frame);
  }catch(e){fail(e)}
 }
 for(const el of document.querySelectorAll('[data-role]'))el.onclick=()=>view(el.dataset.role);
 for(const el of document.querySelectorAll('[data-mode]'))el.onclick=()=>mode(+el.dataset.mode);
 id('prev').onclick=()=>step(-1);id('next').onclick=()=>step(1);
 id('play').onclick=()=>play(paused);
 id('skeleton').onclick=()=>{
  showJoints=!showJoints;set(id('skeleton'),showJoints);
  id('skeleton').textContent=showJoints?'隐藏关节':'显示关节';metrics();
 };
 id('fx').onclick=()=>{fx=!fx;set(id('fx'),fx);id('fx').textContent=fx?'隐藏特效':'显示特效';dirty=true};
 id('detail').onchange=e=>{quality=+e.target.value;metrics()};
 id('time').oninput=e=>seek(+e.target.value);
 id('speed').onchange=e=>{rate=+e.target.value};
 for(const i of ['home','side','rear','top'])id(i).onclick=()=>preset(i);
 function custom(){for(const i of ['home','side','rear','top'])set(id(i),false)}
 id('orbit').onclick=()=>{custom();autoOrbit(!auto)};
 world.onwheel=e=>{e.preventDefault();zoomBy(Math.exp(-clamp(e.deltaY*(e.deltaMode?30:1),-200,200)*.00135))};
 world.ondblclick=reset;world.oncontextmenu=e=>e.preventDefault();
 const touches=new Map();
 world.onpointerdown=e=>{autoOrbit(false);world.setPointerCapture(e.pointerId);touches.set(e.pointerId,[e.clientX,e.clientY])};
 world.onlostpointercapture=world.onpointercancel=world.onpointerup=e=>touches.delete(e.pointerId);
 world.onpointermove=e=>{
  const old=touches.get(e.pointerId);if(!old)return;
  const x=e.clientX,y=e.clientY;
  if(touches.size===2){
   const a=Array.from(touches.entries()).find(([n])=>n!==e.pointerId)[1];
   const dist=v=>Math.max(5,Math.hypot(v[0]-a[0],v[1]-a[1]));zoomBy(dist([x,y])/dist(old));
  }else if(e.shiftKey||e.buttons===2){
   const scale=currentCam().halfView[1]*2/Math.max(1,world.clientHeight);
   dx=clamp(dx-(x-old[0])*scale,-6,6);dy=clamp(dy+(y-old[1])*scale,-4,4);
  }else{
   yaw-=(x-old[0])*.008;pitch=clamp(pitch+(y-old[1])*.007,radians(2.5),radians(85));custom()
  }
  touches.set(e.pointerId,[x,y]);dirty=true;
 };
 window.addEventListener('keydown',e=>{
  if(e.altKey||e.ctrlKey||e.metaKey||['INPUT','SELECT'].includes(e.target.tagName))return;
  if(e.code==='Space')play(paused);
  else if(e.key==='ArrowLeft'||e.key==='ArrowRight')step(e.key==='ArrowLeft'?-1:1);
  else if(/^[0123]$/.test(e.key))view(['ALL','G','S','K'][+e.key]);
  else if(e.key==='Home')reset();
  else if(/^[abcABC]$/.test(e.key))mode('abc'.indexOf(e.key.toLowerCase())+4);
  else return;
  e.preventDefault();
 });
 new ResizeObserver(()=>{dirty=true}).observe(id('stage'));
 document.onvisibilitychange=()=>{last=0;dirty=true};
 world.addEventListener('webglcontextlost',e=>{e.preventDefault();fail(Error('显卡上下文已释放'))});
 world.addEventListener('webglcontextrestored',()=>location.reload());
 overlay.hidden=true;view(role);play(!paused);requestAnimationFrame(frame);
 }catch(e){fail(e)}
}
if(typeof document!=='undefined')start();
else if(typeof module!=='undefined')module.exports={readModel,animate,cast,periods,xy,camera,bytes,skinVert,materialFrag,depthFrag,backgroundVert,backgroundFrag,stageCamera,energy,joint,screen,worldPoint};
