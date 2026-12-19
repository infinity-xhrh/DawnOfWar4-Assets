// Offline UI art for a four-seat defence mod. Original procedural linework.
// Run with Node + @napi-rs/canvas. No game textures or fonts in the package.
import {createCanvas,GlobalFonts} from '@napi-rs/canvas';
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const here=path.dirname(fileURLToPath(import.meta.url));
const out=path.resolve(here,'../..');
const dest=path.join(out,'kit/source/Art');fs.mkdirSync(dest,{recursive:true});
const atlas=createCanvas(2160,2048);
let c=atlas.getContext('2d');c.scale(2,2);c.lineJoin="round";c.lineCap="round";
const TAU=Math.PI*2;
let seed=4956918;
function rand(){seed=(1664525*seed+1013904223)>>>0;return seed/4294967296;}
function stops(g,colors){colors.forEach((item,i)=>Array.isArray(item)?g.addColorStop(...item):g.addColorStop(i/(colors.length-1),item));return g;}
const fade=(x,y,w,h,...colors)=>stops(c.createLinearGradient(x,y,x+w,y+h),colors);
const rad=(x,y,r,...colors)=>stops(c.createRadialGradient(x,y,0,x,y,r),colors);
function path2(points,closed=true){c.beginPath();points.forEach(([x,y],i)=>i?c.lineTo(x,y):c.moveTo(x,y));if(closed)c.closePath();}
function poly(points,fill,line,sw=1){path2(points);if(fill){c.fillStyle=fill;c.fill();}if(line){c.strokeStyle=line;c.lineWidth=sw;c.stroke();}}
function line(pts,stroke,w=1){path2(pts,false);c.strokeStyle=stroke;c.lineWidth=w;c.stroke();}
function circle(x,y,r,fill,stroke,w=1){c.beginPath();c.arc(x,y,r,0,TAU);if(fill){c.fillStyle=fill;c.fill();}if(stroke){c.lineWidth=w;c.strokeStyle=stroke;c.stroke();}}
const rect=(x,y,w,h,f)=>{c.fillStyle=f;c.fillRect(x,y,w,h);};
const shape=(x,y,w,h,a)=>[[x+a,y],[x+w-a,y],[x+w,y+a],[x+w,y+h-a],[x+w-a,y+h],[x+a,y+h],[x,y+h-a],[x,y+a]];
function tile(x,y,w,h,a,fill,line,sw=1){poly(shape(x,y,w,h,a),fill,line,sw);}
function at(x,y,fn){c.save();c.translate(x,y);fn();c.restore();}
const steel=(y,h)=>fade(0,y,0,h,'#afb3b4','#454952','#20232b','#53545a','#121419','#4b4d52','#161820');
const gold=(y,h)=>fade(0,y,0,h,'#fff0bb','#dcb879','#9a6a3c','#d5b27b','#744722','#d2ac65');
function rivet(x,y,r=3,brass=false){
 circle(x,y+1,r+1.25,'#020306','#7a746c',.48);
 circle(x,y,r,rad(x-r*.36,y-r*.6,r*1.6,brass?'#fff4b9':'#e5e1d8',brass?'#a77c4d':'#70737a','#171314','#030409'));
 line([[x-r*.65,y+r*.36],[x+r*.65,y-r*.38]],'#171614ae',.7);
}
function bevel(x,y,w,h,a,band,fill,outline,kind=0) {
 const p=shape(x,y,w,h,a),q=shape(x+band,y+band,w-2*band,h-2*band,Math.max(1,a-band*.52));
 const col=kind?['#b79363','#7e5e3e','#584028','#322721','#37231a','#4a3924','#8e6c46','#be9a60']:['#777b80','#4d5358','#303340','#14161c','#0d0f11','#262932','#535760','#898b8b'];
 for(let i=0;i<8;i++){let j=(i+1)%8;poly([p[i],p[j],q[j],q[i]],col[i]);}
 poly(q,fill,'#010205',1.4);
 poly(p,null,outline||'#1d2023',.9);
 line([p[7],p[0],p[1]],kind?'#edd29a':'#bec1bc',.75);
 line([q[3],q[4],q[5],q[6]],kind?'#a7865e':'#8c8e8b',.72);
 if(band>=3){
  for(let i=0;i<8;i++){
   const j=(i+1)%8,lo=col[i],hi=i<2||i>5?'#c4c6be75':'#9e9f9e26';
   const interp=(k,d)=>[p[k][0]*(1-d)+q[k][0]*d,p[k][1]*(1-d)+q[k][1]*d];
   const a=interp(i,.07),b=interp(j,.07),m=interp(i,.70),n=interp(j,.70);
   const shine=fade(a[0],a[1],b[0]-a[0],b[1]-a[1],'#10142375','#4b4d5900',hi,'#03050e70','#fcf4ce50','#121215a0',hi,'#090b1370');
   poly([a,b,n,m],shine);
   line([m,n],'#07071186',.54);line([interp(i,.81),interp(j,.81)],'#b3b6ba58',.41);
   line([p[i],q[i]],'#0d0e12a0',.78);
  }
 }
}
function bracket(x,y,flip,down,sz=1) {
 at(x,y,()=>{c.scale(flip*sz,down*sz);
  poly([[0,55],[0,13],[13,0],[65,0],[55,7],[27,7],[8,26],[8,46]],steel(0,17),'#050507',1.3);
  poly([[3,20],[3,14],[14,3],[38,3],[24,8],[9,22],[4,35]],fade(7,8,16,17,'#97989b','#171c29','#51545c','#202029'),'#070a11',.9);
  line([[.9,51],[.9,14],[14,.9],[55,.9]],'#9c9c9f',.72);
  line([[10,40],[10,26],[26,10],[46,10]],'#94754b',.82);
  line([[12,32],[12,27],[27,12],[36,12]],'#524736',.9);
  for(let i=0;i<4;i++)line([[29+i*5,3.2],[27+i*5,5.65]],'#18171a',1.4);
  rivet(10,11,2.75);rivet(4.6,37.1,1.7);
 });
}
function scratch(x,y,w,h,count,alpha=.2){
 c.save();path2(shape(x,y,w,h,Math.min(12,h*.1)));c.clip();
 for(let i=0;i<count;i++){
  let u=x+rand()*w,v=y+rand()*h,a=rand(),dx=rand()*rand()*26+1,dy=rand()*6-3;
  if(a<.18){dx*=.27;dy*=-4;}
  let bright=rand()>.46;c.globalAlpha=alpha*rand();
  line([[u,v],[u+dx,v+dy]],bright?'#d5c8ad':'#000005',.15+rand()*.55);
 }
 c.restore();
}
function cog(x,y,r,teeth,fill,stroke='#21160f'){
 at(x,y,()=>{let m=[];for(let j=0;j<teeth;j++)for(let [p,q] of [[-.50,.82],[-.25,.82],[-.23,1],[.23,1],[.25,.82],[.5,.82]]){
    let a=(p+j)*TAU/teeth;m.push([Math.cos(a)*q*r,Math.sin(a)*q*r]);
 }poly(m,fill,stroke,1.2);});
}
function cross(x,y,r,col){at(x,y,()=>poly([[0,-r],[r*.24,-r*.25],[r,0],[r*.24,r*.25],[0,r],[-r*.24,r*.25],[-r,0],[-r*.24,-r*.25]],col,'#352213',.7));}
function skull(x,y,s){
 at(x,y,()=>{c.scale(s,s);
 const bone=fade(-9,-14,16,24,'#ecd5a7','#aa8d62','#5e462c','#ad8d61');
 poly([[-10,-3],[-9,-9],[-5,-12],[3,-13],[8,-10],[10,-4],[9,1],[7,4],[7,8],[5,8],[4,12],[-4,12],[-5,8],[-7,8],[-7,4],[-9,1]],bone,'#211914',1);
 for(let k of [-1,1]){c.save();c.scale(k,1);poly([[1.6,0],[8,-2],[7,3],[3,4],[1,2]],'#14110f','#65503b',.52);line([[1,-1.5],[7,-3.7]],'#f3ddb5',.84);line([[5,6],[8,4]],'#f5dbac',.75);c.restore();}
 poly([[0,3],[-1.8,7],[0,6],[1.8,7]],'#2b2119');for(let i=-3;i<=3;i+=2)line([[i,9],[i,11.6]],'#302313',.75);
 line([[-6,-7],[-2,-10],[2,-10.6]],'#f4dfb68a',.75);
 });
}
function wing(x,y,side,len=1) {
 at(x,y,()=>{c.scale(side*len,1);
 for(let j=0;j<4;j++){
  let v=-12+j*6.2,d=95-j*15;
  poly([[6,v+5],[16,v],[d,v-3],[d-9,v+1],[d-18,v+3.2],[18,v+6],[12,v+10]],fade(0,v-3,0,11,'#e4c896','#9f7f54','#34271c','#896541'),'#100f0d',1);
  line([[20,v+1],[d-12,v-1.5]],'#e3c393',.6);
  for(let k=0;k<4;k++)line([[24+k*9,v+1],[21+k*9,v+4]],'#392817',.55);
 }
 });
}
// A capped conduit, turned at different gauges along the two rails.
function rail(x,y,len) {
 at(x,y,()=>{
   tile(0,-4.5,len,9,3,fade(0,-4,0,8,'#050608','#868990','#252b33','#0e1016','#5d5c5e','#050508'),'#07090c',1);
   line([[1,-2.5],[len-2,-2.5]],'#92959b',.62);
   for(let q=9;q<len-4;q+=59) {
     for(let i=-2;i<=2;i++){
       rect(q+i*1.6,-4,1.6,8,fade(0,-4,0,8,'#161411','#ccb27a','#4d3824','#19130e','#ab8852','#08080b'));
       line([[q+i*1.6,-4],[q+i*1.6,4]],'#0d0b0ca1',.6);
     }
   }
 });
}
function conduit(side,n=1){
 c.save();c.scale(side,1);
 const q=[];
 for(let i=0;i<=72;i++){
  let v=i/72;
  q.push([15+v*106,(n===1?5:11)-(n===1?19:11)*Math.sin(v*2*Math.PI)*(1-v)+5*v]);
 }
 line(q,'#030508',8);line(q,'#37383c',6.5);line(q,'#12161c',4.8);
 for(let j=1;j<q.length;j+=2){
    let [x,y]=q[j],[px,py]=q[j-1];
    at(x,y,()=>{c.rotate(Math.atan2(y-py,x-px));
     rect(-1.2,-3.25,2.4,6.5,fade(0,-3.25,0,6.5,'#090b11','#92989b','#30343a','#10121a','#626468'));
    });
 }
 c.restore();
}
function escutcheon(){
 at(195,44,()=>{
  for(let d of [-1,1]){
   conduit(d,1);conduit(d,2);
   c.save();c.scale(d,1);
   poly([[67,15],[116,5],[138,12],[186,13],[149,18],[123,22],[83,21]],steel(6,18),'#050609',1.5);
   line([[91,14],[115,8],[133,13],[169,14]],'#b5b8bb',.8);
   for(let a of [14,16,18])line([[114,a],[132,a]],'#111620',.9);
   rivet(107,15,3.25,true);
   poly([[12,-9],[44,-11],[51,-6],[55,13],[38,21],[16,19]],fade(14,-13,16,38,'#82848a','#161920','#45484b','#0c0f13'),'#07080a',1.8);
   tile(33,-6,13,21,3,'#0d1014','#938d7b',1);for(let j=0;j<5;j++)rect(35,-3+j*3,9,1.4,'#43464d');
   c.restore();
  }
  cog(0,-1,36.5,14,'#323339','#050608');
  cog(0,-2.6,35.6,14,fade(-33,-32,65,63,'#e6e4d7','#494b52','#171c25','#aca9a5','#232328'));
  cog(0,-2,33.4,14,rad(-10,-23,54,'#bf3f29','#731d1b','#300b11','#621416'));
  circle(0,-2,26,'#161921','#e0c58b',1);
  circle(0,-2,23.5,rad(-8,-16,42,'#424950','#141820','#06080d'),'#030407');
  at(0,-2,()=>{
   skull(0,0,1.62);
   for(let d of [-1,1]){
    let x=d*7;
    circle(x,2.2,7,rad(x,2.2,7,'#3ceeffc9','#26bcdd66','#00bdff00'));
    circle(x,2.2,2.25,'#88fcff','#245257',.5);
    circle(x,1.8,.89,'#fff');
    for(let p of [0,1,2])rivet(d*(21-p*2),-11.5+p*11,1.55,true);
   }
  });
  poly([[-8,25],[-4,34],[0,37],[4,34],[8,25]],gold(25,11),'#0c0a09');
  scratch(-31,-36,62,67,145,.19);
 });
}
function panel(w,h) {
 bevel(1,1,w-2,h-2,25,4,'#0b0c10','#010206');
 bevel(6,6,w-12,h-12,20,10,fade(0,14,0,h,'#191c22','#08090b','#111216','#080a0f'),'#07080c');
 tile(11,11,w-22,h-22,16,null,steel(0,h),1.8);
 tile(18,18,w-36,h-36,12,null,'#4b4642',.8);
 for(let side of [0,1])for(let end of [0,1]){
  c.save();c.translate(side?w:0,end?h:0);c.scale(side?-1:1,end?-1:1);
  poly([[1,58],[1,24],[23,1],[102,1],[86,8],[43,9],[31,14],[12,31],[8,51]],steel(0,33),'#06070b',1);
  line([[3,39],[3,25],[25,3],[93,3]],'#b6aca0',.85);
  line([[15,35],[33,17],[68,17]],'#bc965c',1.6);
  for(let p of [[14,16],[33,6],[6,34],[79,5]])rivet(...p,2.2,true);
  poly([[21,34],[35,21],[54,21],[32,28],[21,45]],gold(21,21),'#201914',.8);
  c.restore();
 }
 for(let v of [0,1]){let x=v?w-9:9;for(let j of [73,h*.36,h*.64,h-74])rivet(x,j,2.65);for(let k of [122,260])for(let q=0;q<4;q++)line([[x-3,k+q*4],[x+3,k-2+q*4]],'#161820',1.3);}
 for(let y of [9,h-9])rail(68,y,w-136);
 for(let d of [1,-1])at(d===1?9:w-9,67,()=>{c.rotate(Math.PI/2);rail(0,0,h-134);});
 for(let i of [73,345]) {
  for(let [off,co] of [[-2,'#020304'],[0,'#71583a'],[1.25,'#080708']])rect(26,i+off,w-52,1,co);
  for(let x of [59,365,w-365,w-59])cross(x,i,5,'#b19869');
 }
 const band=fade(36,0,w-72,0,'#141519','#30181a','#561719','#311218','#12151a');tile(32,22,w-64,44,10,band,'#4c3426');
 for(let i of [-1,1]){
  const x=w/2+i*111;wing(x,45,i,1.47);
  at(x,45,()=>{circle(0,0,15,steel(-15,30),'#080808',1);circle(0,0,12,rad(-5,-9,27,'#7d3638','#4c0a0b','#190b10'),'#be9e64',1.3);cross(0,0,10,'#e9cf96');rivet(0,0,2.3,true);});
 }
 for(let x=0;x<2;x++){let off=x?823:88;for(let k=0;k<8;k++)line([[off+12*k,19],[off+5+12*k,15]],'#754229',1.2);}
 for(let k of [0,1])for(let j of [0,1])bracket(k?w-9:9,j?h-9:9,k?-1:1,j?-1:1,.79);
 for(let x of [163,353,727,917]){
  for(let y of [12,h-12]){
   at(x,y,()=>{if(y>50)c.scale(1,-1);
    poly([[-44,-10],[44,-10],[35,-2],[14,1],[8,7],[-8,7],[-14,1],[-35,-2]],steel(-10,16),'#090a0c',1);
    tile(-31,-8,62,5,2,'#15181d','#686970',.6);
    for(let j=0;j<11;j++)line([[-26+j*5,-7],[-28+j*5,-4]],'#55555b',1);
    rivet(0,-3,3.2,true);
   });
  }
 }
 scratch(0,0,w,h,7600,.094);
}
panel(1080,426);
function icon(i) {
  const dark='#21150e',metal=gold(-20,41),bright='#f3dca7';
  if(i===0){
   poly([[0,-19],[18,-12],[16,5],[10,13],[0,21],[-10,13],[-16,5],[-18,-12]],metal,dark,1.4);
   poly([[0,-15],[14,-10],[12,4],[8,11],[0,17],[-8,11],[-12,4],[-14,-10]],'#162b37',dark,1.1);
   line([[0,-13],[0,14]],bright,1.3);poly([[-9,-6],[-7,-6],[-7,-3],[-3,-3],[-3,-6],[3,-6],[3,-3],[7,-3],[7,-6],[9,-6],[8,6],[3,6],[2,2],[-2,2],[-3,6],[-8,6]],metal,dark,.7);
  }else if(i===1){
   for(let k of [-1,1]){
    c.save();c.rotate(k*.76);
    poly([[0,-26],[-3.4,-15],[-3.2,8],[3.2,8],[3.4,-15]],metal,dark,1.1);
    line([[0,-21],[0,7]],bright,1.4);
    tile(-2,9,4,13,.8,'#a5794b',dark);
    poly([[-9,6],[-9,10],[-6,9],[6,9],[9,10],[9,6],[4,7],[-4,7]],bright,dark,.95);
    circle(0,22,2.8,'#d2aa6a',dark);c.restore();
   }
   circle(0,0,7,'#83282b','#e5cd8f',1);cross(0,0,6,'#f0d694');
  }else{
   cog(0,0,20.5,12,metal);circle(0,0,13,'#291a13',bright,1.5);
   c.rotate(.54);poly([[-6,-6],[-7,-13],[-3,-17],[-3,-10],[3,-10],[3,-17],[7,-13],[6,-6],[3,-3],[3,15],[-3,15],[-3,-3]],metal,'#34210d',1);circle(0,11,1.5,'#211714');
  }
}
function card(i) {
 const color=['#507884','#a33a34','#936d39'][i],dim=['#14242d','#32191b','#30281a'][i];
 const w=332,h=262;
 bevel(1,1,w-2,h-2,13,4,'#121317','#020408');
 bevel(6,6,w-12,h-12,9,2,fade(0,6,0,253,dim,'#14151a','#0e0f13','#191a1f','#0f1114'),'#735839',1);
 tile(9,9,w-18,h-18,7,null,'#211e1a',1);
 c.save();path2(shape(9,9,w-18,h-18,7));c.clip();
 rect(7,7,w-14,138,rad(166,-23,170,color+'b0',dim+'30','#00000000'));
 for(let k=0;k<96;k++){const a=TAU*k/96;line([[166+Math.cos(a)*32,22+Math.sin(a)*32],[166+Math.cos(a)*145,22+Math.sin(a)*145]],'#edd6a10b',.8);}
 for(let x=0;x<2;x++){c.save();c.translate(x?w:0,0);c.scale(x?-1:1,1);for(let j=0;j<7;j++)line([[13+j*4,91-j*3],[13+j*4,67-j*3],[44+j*2,48],[120,48]],'#bda37325',.75);c.restore();}
 rect(12,122,w-24,48,fade(0,100,0,60,'#03050860','#08090c99'));
 rect(10,214,w-20,36,'#000206a9');
 for(let y of [116,175,214])rect(12,y,w-24,1,fade(12,y,w-24,0,'#c3a06300','#997548','#d9b882','#765a38','#beac7900'));
 cross(166,116,4.4,'#d5b880');cross(166,175,3.6,'#c3a06c');
 for(let x of [12,320])for(let y of [15,247])rivet(x,y,2.9,true);
 c.restore();
 at(166,36,()=>{wing(0,3,1,.55);wing(0,3,-1,.55);
  poly([[-26,-30],[-23,30],[0,43],[23,30],[26,-30]],fade(-25,0,50,0,'#0b0b0f',color,dim,color,'#221412'),'#171316',1.7);
  line([[-23,-27],[-20,28],[0,40],[20,28],[23,-27]],'#c7a872',1);
  circle(0,3,26,steel(-25,60),'#100d0d');circle(0,3,23.7,rad(-6,-9,36,color,dim,'#080a0d'),'#bfa16b',1.45);
  at(0,3,()=>icon(i));
  bevel(-31,-34,62,8,3,1.5,steel(-32,4),'#0f0c0c');
  rivet(-23,-30,1.9,true);rivet(23,-30,1.9,true);
 });
 for(let k of [0,1])for(let j of [0,1])bracket(k?w-2:2,j?h-2:2,k?-1:1,j?-1:1,.55);
 for(let s of [-1,1])at(166+s*163,132,()=>{c.scale(-s,1);
  poly([[0,-48],[5,-40],[6,-20],[11,-15],[11,15],[6,20],[5,40],[0,48]],steel(-40,83),'#08080d',1);
  line([[1,-36],[2,-15],[6,-12],[6,12],[2,15],[1,36]],'#888078',.62);
  rivet(4,0,2.5,true);
 });
 scratch(2,4,328,254,2110,.14);
}
for(let n=0;n<3;n++)at(336*n,432,()=>card(n));
function button(i){
 let red=i>=3,hover=i===1||i===4;
 const core=fade(0,3,0,37,...(red?hover?['#c1553c','#ab261a','#651413','#9a2918']:['#7c3026','#651813','#350b0e','#631d19']:hover?['#746145','#53412d','#211911','#473122']:['#25272c','#1a1b20','#0c0d11','#1e2027']));
 bevel(1,1,208,38,7,3.5,core,hover?'#ffe2a3':'#110f10',hover?1:0);
 tile(6,6,198,28,3,null,red?'#cb9262':'#635d53',.7);
 for(let x of [12,198])rivet(x,20,2.2,true);
 scratch(6,4,198,32,270,.17);
 if(i===2)rect(1,1,208,38,'#080b0fa1');
}
for(let n=0;n<5;n++)at(213*n,704,()=>button(n));
at(678,754,escutcheon);
// Pictograms grouped by effect rather than by rarity. Brass, blued steel
// and a single enamel inlay ensure the contours survive at 75% UI scale.
function glyph(n){
 const ink='#1b100c',lit='#ffe6b7',br=gold(-19,39);
 circle(0,0,23,rad(-5,-9,29,'#494441','#1b1b21','#070b12'),'#c09b63',1.3);
 circle(0,0,20.9,null,'#05080b',1.3);
 const P=p=>poly(p,br,ink,1.1);
 function round(x,y,r){circle(x,y,r,br,ink,1.25);}
 function bolt(){P([[-2,-17],[11,-17],[3,-4],[12,-4],[-7,18],[-3,4],[-12,4]]);line([[0,-15],[-9,2],[-1,2]],lit,1.25);}
 function plus(x,y,s){at(x,y,()=>{c.scale(s,s);poly([[-5,-14],[5,-14],[5,-5],[14,-5],[14,5],[5,5],[5,14],[-5,14],[-5,5],[-14,5],[-14,-5],[-5,-5]],br,ink,1);});}
 switch(n) {
 case 0: P([[0,16],[-16,-3],[-14,-11],[-7,-15],[0,-10],[7,-15],[14,-11],[16,-3]]);line([[-15,-1],[-6,-1],[-3,-6],[1,6],[4,-1],[15,-1]],'#762218',2.6);break;
 case 1: for(let i=2;i>=0;i--){let y=i*8-14;P([[-14,y],[0,y+4],[14,y],[13,y+9],[0,y+14],[-13,y+9]]);line([[-12,y+2],[0,y+6],[12,y+2]],lit,.9);}break;
 case 2: c.scale(.87,.87);icon(0);break;
 case 3: for(let j=0;j<12;j++){c.rotate(TAU/12);P([[0,-20],[-2,-12],[2,-12]]);}circle(0,0,11.7,'#6b3426',lit,1.1);skull(0,0,.7);break;
 case 4: c.rotate(.59);P([[0,-20],[-7,-5],[-4,-5],[-4,15],[4,15],[4,-5],[7,-5]]);for(let d of [-1,1])line([[d*7,-3],[d*11,-6],[d*11,10],[d*7,12]],lit,2.1);line([[0,-14],[0,9]],lit,1);break;
 case 5: c.scale(.85,.85);icon(1);break;
 case 6: c.rotate(.38);for(let j=-1;j<=1;j++)at(9*j,Math.abs(j)*4,()=>{P([[-3,11],[-3,-9],[0,-17],[3,-9],[3,11]]);rect(-3.7,12,7.4,2,lit);line([[-1,-9],[-1,8]],lit,1.2);});break;
 case 7: round(0,0,17);circle(0,0,14,'#671e20',ink,1);plus(0,0,.83);break;
 case 8: tile(-16,-11,32,23,2,br,ink);rect(-13,-8,26,17,'#3d241b');for(let i of [-1,1])line([[i*12,-8],[-i*12,8]],lit,2.2);rect(-2,-10,4,20,br);break;
 case 9: bolt();break;
 case 10:cog(0,0,18.5,12,br);circle(0,0,12,'#1a1b22',lit,.86);skull(0,0,.82);break;
 case 11:P([[0,-18],[10,-11],[15,-1],[14,10],[0,17],[-14,10],[-15,-1],[-10,-11]]);poly([[-12,-3],[-2,0],[0,11],[2,0],[12,-3],[9,5],[0,14],[-9,5]],'#251c19');rect(-1.5,-16,3,13,lit);break;
 case 12:tile(-17,-9,34,20,3,br,ink);for(let y of [1,7])tile(-14,y-1,28,4,1,'#2e2117');tile(-10,-14,20,10,3,br,ink);rect(-2,-16,4,13,lit);break;
 case 13:for(let d of [-1,1])at(0,d*9,()=>{c.scale(d,d);P([[-16,-2],[-10,7],[-3,11],[0,7],[1,11],[11,8],[16,0],[7,2],[0,-4],[-7,2]]);});circle(0,0,6,'#a53325',lit,.8);cross(0,0,5,lit);break;
 case 14:c.scale(.86,.86);icon(2);break;
 case 15: for(let d of [-1,1]) at(d*5,0,()=>{c.scale(d,1);P([[0,-10],[12,-14],[11,10],[0,15]]);for(let j=0;j<3;j++)line([[2,-6+j*5],[9,-8+j*5]],ink,1);});rect(-2,-10,4,26,lit);break;
 }
 scratch(-18,-17,36,34,67,.155);
}
for(let i=0;i<16;i++)at(i*62+28,969,()=>glyph(i));
at(0,754,()=>{
 bevel(1,1,658,88,15,5,fade(0,0,0,90,'#241f20','#0a0b10','#191a20'),'#000',1);
 tile(9,9,642,72,10,null,'#665440',.8);
 for(let x of [33,627]){cog(x,45,19,13,steel(20,45));circle(x,45,14,'#68191c','#ba9560');skull(x,45,.87);}
 scratch(5,5,650,80,860,.08);
});
at(0,855,()=>{
 bevel(1,1,696,68,15,4,fade(0,1,0,64,'#381529','#160f1d','#0d0c12'),'#090710');
 tile(8,8,682,53,9,null,'#806a45',1);
 for(let x of [41,657]){
  cog(x,35,27,15,steel(8,51));
  circle(x,35,21,rad(x-3,28,31,'#a63f46','#4b1115','#160c0e'),'#d2b584',1);
  skull(x,34,1.3);
 }
});
function grain(target){
 const cc=target.getContext('2d'),im=cc.getImageData(0,0,target.width,target.height),a=im.data;
 const W=target.width,H=target.height;
 const field=Float32Array.from({length:512*512},()=>2*rand()-1);
 function noise(x,y){
  let i=(x|0)&511,j=(y|0)&511,m=(i+1)&511,n=(j+1)&511;
  let u=x%1,v=y%1;u=u*u*(3-2*u);v=v*v*(3-2*v);
  return (field[i+j*512]*(1-u)+field[m+j*512]*u)*(1-v)+(field[i+n*512]*(1-u)+field[m+n*512]*u)*v;
 }
 const value=Float32Array.from({length:W*H},(_,q)=>a[q*4+1]*.66+a[q*4]*.34);
 for(let y=1;y<H-1;y++)for(let x=1;x<W-1;x++){
  let q=x+W*y,k=q*4;if(!a[k+3])continue;
  const g=value[q],t=Math.min(1,g/95),w=Math.min(1,g/48),needle=rand()-.5;
  const bevel=(value[q+1]+value[q+W]-value[q-1]-value[q-W])*.28;
  const ridges=Math.abs(value[q+1]-value[q-1])+Math.abs(value[q+W]-value[q-W]);
  const smear=noise(x/36,y/11),metal=noise(x/1.65,y/1.89),etch=noise((x+y*.72)/7,y/4);
  const weather=(.34*noise(x/96,y/41)+.24*smear+.25*noise(x/12,y/12)+.17*metal+.14*needle);
  let light=(weather+.07*noise(x/35,y/1.3))*w*(16+70*t)+(metal+needle)*(2+13*t);
  const chip=weather+etch*.24+metal*.2;
  if(chip<-.52)light-=Math.min(83,(-.45-chip)*174)*w;
  if(chip>.57)light+=(chip-.48)*(48+152*t)*(ridges>60?2.1:1);
  const aged=weather>-.45&&weather<-.2&&etch>.16;
  for(let j=0;j<3;j++)a[k+j]=a[k+j]*.91+bevel+light+(aged?(j===0?12:j===1?4:-7)*w:0)+(j===2?2.7*t:-t);
 }
 cc.putImageData(im,0,0);
}
c.setTransform(1,0,0,1,0,0);
grain(atlas);
fs.writeFileSync(path.join(dest,'Reliquary.png'),atlas.toBuffer('image/png'));

// One tiny neutral mote. Vertex colour, fading, position, stretch and drift
// come entirely from the runtime. There is no baked ring or actor silhouette.
const moteTex=createCanvas(64,64);
const mc=moteTex.getContext('2d'),motePixels=mc.createImageData(64,64);
for(let y=0;y<64;y++)for(let x=0;x<64;x++){
  const u=(x-31.5)/32,v=(y-29.5)/32;
  const d=u*u+v*v, k=4*(y*64+x);
  const tail= v>0 ? Math.exp(-Math.abs(u)*13-v*4.5) : 0;
  const a=(.44*Math.exp(-4.9*d)+.67*Math.exp(-38*d)+.12*tail)*Math.max(0,1-d);
  motePixels.data[k]=motePixels.data[k+1]=motePixels.data[k+2]=255;
  motePixels.data[k+3]=Math.round(255*Math.min(1,a));
}
mc.putImageData(motePixels,0,0);
fs.writeFileSync(path.join(dest,'Mote.png'),moteTex.toBuffer('image/png'));
const preview=createCanvas(1320,676);c=preview.getContext('2d');
rect(0,0,1320,676,rad(660,260,700,'#2b292b','#14141a','#0b0b0e'));
GlobalFonts.registerFromPath('C:/Windows/Fonts/msyh.ttc','BodyCN');
GlobalFonts.registerFromPath('C:/Windows/Fonts/STZHONGS.TTF','TitleCN');
function text(x,y,t,size,color='#ddc995',header=false,align='center'){
 c.font=size+'px '+(header?'TitleCN':'BodyCN');c.textAlign=align;c.textBaseline='middle';
 c.fillStyle='#000000';c.fillText(t,x+1.4,y+1.8);c.fillStyle=color;c.fillText(t,x,y);
}
const stamp=(sx,sy,w,h,x,y,W=w,H=h)=>c.drawImage(atlas,sx*2,sy*2,w*2,h*2,x,y,W,H);
at(120,142,()=>{
 stamp(0,0,1080,426,0,0);
 stamp(678,754,390,90,345,-56);
 text(540,44,'战 地 圣 物',27,'#f3d99c',true);
 text(52,45,'第  7  波已守住     /     P1',17,'#e6d8b9',false,'left');
 text(863,45,'剩余  15  秒',17,'#ecc68e');
 stamp(0,704,210,40,934,25,108,39);text(988,45,'收起',16);
 const deck=[['壁垒','1 / 4','珍稀','虚空盾余辉','最终承伤 −10%','本局常驻','主盾已熄，余辉犹护胸甲。','再选 3 次    每次清波恢复 3% 生命'],['歼灭','4 / 8','精工','弹幕敕令','伤害 +30%','至下次清波','以弹雨封死三道城门。','再选 4 次    伤害 +30%'],['铸造','1 / 4','援军','剑卫老兵','增援 1 队 · 仅限本人','限量征调','一次征调，跨越漫长的亚空间。','再选 3 次    每次清波军备 +60 · 电力 +15']];
 deck.forEach(([path,level,kind,title,num,time,story,promise],i)=>at(30+i*344,79,()=>{
  stamp(336*i,432,332,262,0,0);
  stamp(62*[2,5,11][i],941,56,56,138,11);
  let color=['#9ac6d5','#ea9a85','#e8c380'][i];
  text(74,31,path+'  '+level,15,color);text(264,31,kind,15,['#ceb3e7','#ddd4c0','#ebc178'][i]);
  text(166,96,title,25,'#f2dfb9',true);
  text(166,136,num,18,'#f2cb7b');text(166,161,time,14,'#c3b9a9');
  text(166,195,story,15,'#cbbda6',true);
  text(166,232,promise,promise.length>21?13:14,color);
 }));
 text(48,368,'常驻圣物   2 / 3       ·       全局上限 5',16,'#ead4a2',false,'left');
 text(48,390,'点击卡面领取，超时自动选择增益，不会派兵。',14,'#b9b1a5',false,'left');
 stamp(0,704,210,40,651,355,165,40);text(733,375,'查看誓约',17);
 stamp(639,704,210,40,828,355,215,40);text(935,375,'重新抽取    × 1',17);
 rect(29,403,1022,3,'#403830');rect(29,403,688,3,'#d7af67');
});
text(660,52,'失 落 高 原      /      狮 王 降 临',21,'#b69762',true);
text(660,624,'选牌界面  ·  美术预览     /     示例牌面',15,'#a99b8a');
fs.writeFileSync(path.join(out,'选牌界面-美术预览.png'),preview.toBuffer('image/png'));
console.log('Atlas:',fs.statSync(path.join(dest,'Reliquary.png')).size,'bytes');
