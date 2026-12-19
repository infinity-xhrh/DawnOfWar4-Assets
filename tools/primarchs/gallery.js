'use strict';
const periods=[72,32,56,144],heads=[0,73,106,163];
const tags={G:['XIII  /  ULTRAMARINES','罗伯特·基里曼','帝皇之剑　·　统御之手'],S:['IX  /  BLOOD ANGELS','圣吉列斯','赤红泪滴　·　羽翼与长剑'],K:['V  /  WHITE SCARS','察合台可汗','白虎弯刀　·　赤色披风'],ALL:['XIII    ·    IX    ·    V','三位忠嗣','基里曼　／　圣吉列斯　／　察合台可汗']};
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
 check(n<33&&m<=48&&l===3,'模型结构异常');
 const binds=new Float32Array(32*3),bones=[],colors=new Float32Array(48*4),finish=new Float32Array(48*2);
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
 check(p===u.length&&pose.length===4+308*n*28,'动作数据不完整');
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
uniform vec4 colors[48];
uniform vec2 parameters[48];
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
 const lit=link(skinVert,materialFrag),shade=link(skinVert,depthFrag),floor=link(backgroundVert,backgroundFrag);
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
 function draw(actors,quality,c){
  const use=prog=>{
   gl.useProgram(prog.p);const u=prog.field;
   gl.uniform2fv(u('az'),c.az);gl.uniform2fv(u('tilt'),c.tilt);gl.uniform3fv(u('target'),c.target);
   gl.uniform2fv(u('halfView'),c.halfView);gl.uniform1i(u('depthTex'),0);return u;
  };
  const people=pass=>{
   const u=use(pass);gl.uniform1i(u('depthPass'),pass===shade?1:0);
   actors.forEach(a=>{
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
  gl.disable(gl.CULL_FACE);
 }
 return draw;
}
function bonesOverlay(ctx,actors,c,px){
 const w=ctx.canvas.width,h=ctx.canvas.height;
 ctx.clearRect(0,0,w,h);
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

function start(){
 const id=k=>document.getElementById(k);
 const world=id('world'),overlay=id('rig'),ctx=overlay.getContext('2d'),source=JSON.parse(id('content').textContent);
 id('content').remove();
 let alive=true;
 function fail(e){
  alive=false;console.error(e);world.hidden=overlay.hidden=true;
  id('backup').src='data:image/png;base64,'+source.still;id('backup').hidden=false;
  id('error').hidden=false;id('error').textContent='已切换到静态预览。请使用支持 WebGL 2 且已启用硬件加速的浏览器，或打开随附的 GLB。';
  for(const e of document.querySelectorAll('button,input,select'))e.disabled=true;
 }
 try{
 const gl=world.getContext('webgl2',{alpha:false,depth:true,stencil:false,antialias:true,powerPreference:'low-power'});
 check(gl&&ctx,'WebGL2 不可用');
 const draw=renderer(gl),figures={};
 for(const k of 'GSK'){
  const a=readModel(bytes(source[k].file),bytes(source[k].pose));
  check(a.code===k,'编号不匹配');figures[k]=a;delete source[k];
 }
 let role='ALL',clip=3,T=0,rate=1,paused=matchMedia('(prefers-reduced-motion: reduce)').matches,quality=0;
 let yaw=0,pitch=0,zoom=1,dx=0,dy=0,selected=[],showJoints=false,dirty=true,last=0;
 const set=(el,y)=>el.setAttribute('aria-pressed',String(y));
 function active(selector,test){for(const el of document.querySelectorAll(selector))set(el,test(el))}
 const pad=n=>String(n).padStart(3,'0');
 function progress(){
  id('code').value=pad(Math.floor(T))+' / '+pad(periods[clip]);id('time').value=T;
 }
 function metrics(){
  const all=selected.reduce((x,a)=>x+a.lods[quality].count/3,0);
  const joints=selected.reduce((x,a)=>x+a.n,0);
  id('triangles').textContent=all.toLocaleString('zh-CN')+' 三角面';
  id('joints').textContent=joints+' 关节 · '+selected.length*11+' 原版挂点';
  id('note').textContent=showJoints?'金色为狮王挂点　·　蓝色为衍生关节　·　离线动作':'插件模型与蒙皮权重　·　离线动作，游戏内沿用狮王动画';
  dirty=true;
 }
 function reset(){
  yaw=radians(role==='ALL'?0:role==='S'?-7:-12);
  pitch=radians(role==='ALL'?12:10);zoom=1;dx=dy=0;dirty=true;set(id('top'),false);
 }
 function view(k){
  role=k;selected=cast(k,figures);
  active('[data-role]',el=>el.dataset.role===k);
  ['legion','subject','arms'].forEach((key,i)=>id(key).textContent=tags[k][i]);
  reset();metrics();
 }
 function play(value){paused=!value;id('play').textContent=paused?'播放':'暂停';last=0;dirty=true}
 function mode(k){clip=k;active('[data-mode]',el=>+el.dataset.mode===clip);
  T=0;id('time').max=periods[clip];progress();play(true);
 }
 function seek(t){play(false);T=clamp(t,0,periods[clip]);progress()}
 function step(d){const n=periods[clip];seek((Math.round(T)+d+n)%n)}
 function zoomBy(v){zoom=clamp(zoom*v,.52,4.8);dirty=true}
 function frame(ts){
  if(!alive)return;
  try{
   const elapsed=last?Math.min(.067,(ts-last)/1e3):0;
   if(dirty||(!paused&&elapsed>=.015)){
    last=ts;
    const mult=Math.min(devicePixelRatio||1,2.25,2440/Math.max(1,world.clientWidth));
    const width=Math.max(1,Math.round(world.clientWidth*mult)),height=Math.max(1,Math.round(world.clientHeight*mult));
    if(world.width!==width||world.height!==height){
     world.width=overlay.width=width;world.height=overlay.height=height;
    }
    if(!paused)T=(T+elapsed*24*rate)%periods[clip];
    const cam=camera(role,yaw,pitch,width/height,zoom,dx,dy);
    for(const a of selected)animate(a,clip,T);
    draw(selected,quality,cam);
    if(showJoints)bonesOverlay(ctx,selected,cam,mult);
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
  showJoints=!showJoints;set(id('skeleton'),showJoints);overlay.hidden=!showJoints;
  id('skeleton').textContent=showJoints?'隐藏关节':'显示关节';metrics();
 };
 id('detail').onchange=e=>{quality=+e.target.value;metrics()};
 id('time').oninput=e=>seek(+e.target.value);
 id('speed').onchange=e=>{rate=+e.target.value};
 id('home').onclick=reset;
 id('top').onclick=()=>{
  if(pitch>radians(46)){reset();return}
  yaw=radians(-33);pitch=radians(53);dx=0;dy=role==='ALL'?-.735:-.135;zoom=role==='ALL'?.745:.89;
  set(id('top'),true);dirty=true;
 };
 world.onwheel=e=>{e.preventDefault();zoomBy(Math.exp(-clamp(e.deltaY*(e.deltaMode?30:1),-200,200)*.00135))};
 world.ondblclick=reset;world.oncontextmenu=e=>e.preventDefault();
 const touches=new Map();
 world.onpointerdown=e=>{world.setPointerCapture(e.pointerId);touches.set(e.pointerId,[e.clientX,e.clientY])};
 world.onlostpointercapture=world.onpointercancel=world.onpointerup=e=>touches.delete(e.pointerId);
 world.onpointermove=e=>{
  const old=touches.get(e.pointerId);if(!old)return;
  const x=e.clientX,y=e.clientY;
  if(touches.size===2){
   const a=Array.from(touches.entries()).find(([n])=>n!==e.pointerId)[1];
   const dist=v=>Math.max(5,Math.hypot(v[0]-a[0],v[1]-a[1]));zoomBy(dist([x,y])/dist(old));
  }else if(e.shiftKey||e.buttons===2){
   const scale=camera(role,yaw,pitch,world.width/world.height,zoom,dx,dy).halfView[1]*2/Math.max(1,world.clientHeight);
   dx=clamp(dx-(x-old[0])*scale,-6,6);dy=clamp(dy+(y-old[1])*scale,-4,4);
  }else{
   yaw-=(x-old[0])*.008;pitch=clamp(pitch+(y-old[1])*.007,radians(2.5),radians(85));set(id('top'),pitch>radians(46));
  }
  touches.set(e.pointerId,[x,y]);dirty=true;
 };
 window.addEventListener('keydown',e=>{
  if(e.altKey||e.ctrlKey||e.metaKey||['INPUT','SELECT'].includes(e.target.tagName))return;
  if(e.code==='Space')play(paused);
  else if(e.key==='ArrowLeft'||e.key==='ArrowRight')step(e.key==='ArrowLeft'?-1:1);
  else if(/^[0123]$/.test(e.key))view(['ALL','G','S','K'][+e.key]);
  else if(e.key==='Home')reset();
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
else if(typeof module!=='undefined')module.exports={readModel,animate,cast,periods,xy,camera,bytes,skinVert,materialFrag,depthFrag,backgroundVert,backgroundFrag};
