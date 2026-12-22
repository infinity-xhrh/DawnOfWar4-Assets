'use strict'
const fs=require('fs'),path=require('path'),assert=require('assert');
const root=path.resolve(__dirname,'../..');
const pc=path.join(root,'assets/Primarchs/Motion'),assets=path.join(root,'maps/PrimarchTrial/source/assets');
const file=path.join(root,'.build/Primarchs-1.4.0.html');
const html=fs.readFileSync(file,'utf8');
const blocks=[...html.matchAll(/<script(?: [^>]+)?>([\s\S]*?)<\/script>/g)];
assert.equal(blocks.length,2);const text=blocks[1][1];
assert.equal(text.replace(/\r\n/g,'\n'),fs.readFileSync(path.join(__dirname,'gallery.js'),'utf8').replace(/\r\n/g,'\n'));
const lib=require('./gallery.js'),{readModel,animate,cast,periods,bytes,camera,xy}=lib;
const source=JSON.parse(blocks[0][1]);
const loadJSON=f=>JSON.parse(fs.readFileSync(f,'utf8'));
const profiles=loadJSON(path.join(pc,'profiles.json'));
assert.deepStrictEqual(source.skills,loadJSON(path.join(__dirname,'techniques.json')));
assert.deepStrictEqual(Buffer.from(source.still,'base64'),fs.readFileSync(path.resolve(pc,'../Previews/三位原体-并排头像.png')));
assert(!source.shots);
const actors={},out={models:{},shaders:{}};
for(const x of ['skinVert','materialFrag','depthFrag','backgroundVert','backgroundFrag'])out.shaders[x]=lib[x];
for(const k of 'GSK'){
 assert.deepStrictEqual(source[k].profiles,profiles[k]);
 assert.deepStrictEqual(source[k].sockets,loadJSON(path.join(pc,k+'.sockets.json')));
 for(const [key,tag] of [['cards','card'],['banners','panel']]){
  assert.deepStrictEqual(Buffer.from(source[key][k],'base64'),fs.readFileSync(path.join(assets,k+'.'+tag+'.png')));
 }
 let v=bytes(source[k].file),pos=bytes(source[k].pose);
 assert.deepStrictEqual(v,new Uint8Array(fs.readFileSync(path.join(assets,k+'.p4m'))));
 assert.deepStrictEqual(pos,new Uint8Array(fs.readFileSync(path.join(pc,k+'.pose'))));
 let a=actors[k]=readModel(v,pos);assert.equal(a.code,k);
 assert.equal(a.bones.filter(b=>b.native).length,11);
 assert(a.lods.every((l,i)=>l.count%3===0&&l.size>0&&(!i||l.count<a.lods[i-1].count)));
 out.models[k]={n:a.n,m:a.m,levels:a.lods.map(l=>[l.size,l.count/3]),binds:Array.from(a.binds),colors:Array.from(a.colors),parameters:Array.from(a.finish)};
 let dev=0,n=0,max=0;
 for(const [c,end] of periods.entries()){
  animate(a,c,0);let start=Array.from(a.pos);
  for(let i=0;i<=end*4;i++){
   animate(a,c,i/4);
   for(let j=0;j<a.n;j++){
    const len=Math.hypot(...a.q.subarray(4*j,4*j+4));
    assert(Math.abs(len-1)<1e-6);dev=Math.max(dev,Math.abs(len-1));n++;
   }
   const m=Math.max(...a.pos.map((v,h)=>Math.abs(v-start[h])));assert(Number.isFinite(m));max=Math.max(max,m);
   if(i===end*4)assert(m<1e-6)
  }
 }
 console.log(k,'bones',a.n,'checks',n,'max unit error',dev.toFixed(8),'max motion',max.toFixed(2),'triangles',out.models[k].levels.map(f=>f[1]).join('/'));
}
out.frames=[];
for(const role of ['ALL','G','S','K']){
 for(const [mode,value] of [[0,0],[1,9],[2,26],[3,36],[3,104],[3,119]]){
  const cam=camera(role,role==='ALL'?0:-.16,.19,1.7777778,1,0,0),group=cast(role,actors);
  out.frames.push({role,mode,value,cam,figures:group.map(a=>{
   animate(a,mode,value);return {code:a.code,localP:Array.from(a.pos),localQ:Array.from(a.q),placement:Array.from(a.place)};
  })});
  for(const a of group)for(let k=0;k<a.n;k++)assert(xy(a,k,cam,1280,720).every(Number.isFinite));
 }
}

console.log('Gallery OK. Shadow, stage and character programs collected. '+out.frames.length+' 3D scenes.');

function limits(a,level){
 const gl=a.lods[level];
 if(!gl.data){const raw=gl.verts.buffer.slice(gl.verts.byteOffset,gl.verts.byteOffset+gl.verts.byteLength);
 gl.data={b:new Uint8Array(raw),f:new Float32Array(raw),word:new Uint16Array(raw)}}
 const {b,f,word}=gl.data,n=a.n,place=a.place;
 const mat=new Float64Array(n*12),q=a.q,p=a.pos,r=a.binds;
 const ct=Math.cos(place[3]),st=Math.sin(place[3]);
 for(let j=0;j<n;j++){
  let [x,y,z,w]=q.subarray(4*j,4*j+4);
  let m=[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w),
         2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w),
         2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)];
  for(let t=0;t<3;t++){
   let u=j*12+t*4;
   for(let i=0;i<3;i++)mat[u+i]=m[t*3+i];
   mat[u+3]=p[3*j+t]-m[t*3]*r[3*j]-m[t*3+1]*r[3*j+1]-m[t*3+2]*r[3*j+2];
  }
 }
 const out=new Float32Array(3*gl.size);
 for(let k=0;k<gl.size;k++){
  let x=f[6*k],y=f[6*k+1],z=f[6*k+2],u=b[24*k+18]*12,v=b[24*k+19]*12,mix=word[12*k+10]/65535;
  for(let j=0;j<3;j++){
   let l=x*mat[u]+y*mat[u+1]+z*mat[u+2]+mat[u+3],r=x*mat[v]+y*mat[v+1]+z*mat[v+2]+mat[v+3];
   out[3*k+j]=l+(r-l)*mix;u+=4;v+=4;
  }
  let X=-out[3*k],Z=out[3*k+2];
  out[3*k]=X*ct-Z*st+place[0];out[3*k+1]+=place[1];out[3*k+2]=Z*ct+X*st+place[2];
 }
 return out;
}
function bound(verts,c,d){
 const [ax,az]=c.az,[hx,hz]=c.tilt,[tx,ty,tz]=c.target,[w,h]=c.halfView;
 for(let k=0;k<verts.length;k+=3){
  const x=verts[k]-tx,y=verts[k+1]-ty,z=verts[k+2]-tz;
  let a=(x*ax-z*az)/w,b=(y*hx-(z*ax+x*az)*hz)/h;
  d[0]=Math.min(d[0],a);d[1]=Math.max(d[1],a);d[2]=Math.min(d[2],b);d[3]=Math.max(d[3],b);
 }
}
if(process.argv.includes('full'))for(const role of ['ALL','G','S','K']){
 const group=cast(role,actors),d=[1,-1,1,-1],dt=[1,-1,1,-1];
 const cam=camera(role,role==='ALL'?0:role==='S'?-7*Math.PI/180:-12*Math.PI/180,Math.PI*(role==='ALL'?12:10)/180,16/9,1,0,0);
 const top=camera(role,-33*Math.PI/180,53*Math.PI/180,16/9,role==='ALL'?.745:.89,0,role==='ALL'?-.735:-.135);
 for(let c=0;c<4;c++)for(let t=0;t<=periods[c];t++)for(const a of group) {
  animate(a,c,t);let v=limits(a,0);bound(v,cam,d);bound(v,top,dt);
 }
 console.log(role,'Projected silhouette full timeline',d.map(x=>x.toFixed(3)).join(' '),'tactical',dt.map(x=>x.toFixed(3)).join(' '));
}
