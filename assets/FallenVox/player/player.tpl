<!doctype html>
<html lang="zh-Hans"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; img-src data:; media-src data: blob:; base-uri 'none'; form-action 'none'">
<title>棱镜彼端 · 堕落阿斯塔特通信录音</title>
<style>
*{box-sizing:border-box} :root{color-scheme:dark;--gold:#ecc58e;--fog:#bbafa2;--iv:#f9e9ce;--line:#63483b;--hot:#ff9266;--sub:#ac9380;--char:#151316;--screen:#0e0e10;--ink:#0a090b;--serif:'STZhongsong','Source Han Serif SC','SimSun','Songti SC',serif}
body{margin:0;color:var(--iv);background:radial-gradient(ellipse at 9% 16%,#3615196b,transparent 54%),radial-gradient(ellipse at 78% 100%,#35201537,transparent 59%),#0d0c0f;font:15px/1.55 'Microsoft YaHei UI','Microsoft YaHei',system-ui,sans-serif}
button,input{font:inherit;color:inherit}button{cursor:pointer;background:none;border:none;padding:0;line-height:inherit}button:disabled{opacity:.3;cursor:default}button:focus-visible,input:focus-visible{outline:2px solid #ecaa71;outline-offset:3px}button:hover:not(:disabled){color:#fff2dc}button svg{width:22px;height:22px;fill:currentColor;vertical-align:middle;pointer-events:none}
svg{display:block}.caps{font-family:Georgia,'Times New Roman',serif;letter-spacing:3px;color:#c19c75}.num{font-family:Cambria,Georgia,serif;font-variant-numeric:tabular-nums}
.wrap{width:min(1420px,96vw);margin:auto;padding:0 clamp(5px,1.4vw,22px);display:flex;flex-direction:column;min-height:100svh;justify-content:center}
.top,footer,.row,.controls,.modes,.nav,.eyebrow,.mix,.record,.start,.head{display:flex;align-items:center}
.top{min-height:84px;border-bottom:1px solid #805c40;justify-content:space-between;padding:11px 0;gap:20px;box-shadow:0 3px 0 #160f11}
.mark{width:47px;height:54px;color:var(--gold);margin-right:16px;flex:none}.name{font:600 25px/1.35 var(--serif);letter-spacing:.1em}.caps{font-size:12px;font-weight:400}.top .trackno{font:normal 13px/1.5 Cambria,serif;letter-spacing:.16em;text-align:right;color:var(--gold)}.map{color:#d1b99f;letter-spacing:.1em;font-size:14px;text-align:right}
main{display:grid;grid-template-columns:minmax(0,1.8fr) minmax(315px,.96fr);gap:clamp(16px,2vw,28px);margin:24px 0 18px;height:clamp(544px,calc(100svh - 183px),830px)}
.deck,.listframe{min-height:0;border:1px solid #50392f;box-shadow:inset 0 0 0 3px #100f10,0 16px 45px #0005;background:#141215;position:relative}
.deck{display:flex;flex-direction:column;padding:5px;background:linear-gradient(125deg,#4b3222,#251c1d 28%,#100f10 49%,#35291f)}
.stage{position:relative;flex:1;min-height:0;isolation:isolate;overflow:hidden;background:#0a090b}
.stage video{position:absolute;top:0;left:0;width:70%;height:100%;object-fit:cover;object-position:50% 42%;mask-image:linear-gradient(90deg,#000 64%,transparent 100%);z-index:-2}
.stage:before{content:"";position:absolute;inset:0;z-index:-1;background:linear-gradient(0deg,#0a090c 0%,#0a090cf2 12%,#0a090c73 36%,transparent 64%),linear-gradient(90deg,transparent 15%,#0a090b14 42%,#1c0e145e 72%,#130d10b8)}
.stage:after{content:"";position:absolute;inset:10px;border-top:1px solid #b98a594f;border-left:1px solid #a47b4d22;pointer-events:none}
.record{position:absolute;left:24px;top:22px;gap:9px;font-size:12px;letter-spacing:.17em;color:#ffbb90;background:#1e0d10bb;border:1px solid #854e3bd1;padding:4px 10px}
.gem{display:inline-block;width:7px;height:7px;background:#fb8650;transform:rotate(45deg);box-shadow:0 0 9px #ff87587a}.speaking .gem{background:#ffad72;box-shadow:0 0 12px #ed5935}
.info{width:40%;position:absolute;right:4.5%;top:19%;text-shadow:0 2px 8px #000}.eyebrow{gap:10px;font-size:14px;letter-spacing:.13em;color:#dca874}
.eyebrow:after{content:"";height:1px;flex:1;background:linear-gradient(90deg,#9d683d,transparent)}
h1{font:600 clamp(31px,3.2vw,51px)/1.32 var(--serif);letter-spacing:.055em;margin:.32em 0;color:#f6d6a5}.scene{font-size:clamp(13px,1.07vw,17px);line-height:1.8;color:#cbb6a0;text-wrap:pretty}
.words{position:absolute;bottom:5%;left:5%;right:5%;text-shadow:0 1px 6px #090304,0 2px 4px #000}
#zh{font-size:clamp(19px,1.65vw,26px);color:#ffefd8;line-height:1.65;font-weight:500;text-wrap:pretty}
#en{font:italic clamp(16px,1.28vw,21px)/1.46 Georgia,'Times New Roman',serif;color:#d3b9a0;margin-top:8px;text-wrap:pretty}
.mixer{padding:16px clamp(16px,2.2vw,33px) 19px;background:linear-gradient(180deg,#171417,#121114);border-top:1px solid #61402e}
.mix{justify-content:space-between;gap:8px}.modes{gap:2px;padding:3px;background:#0d0c0d;border:1px solid #392a24}
.modes button{font-size:13px;padding:4px 13px;letter-spacing:.04em;color:#c6af9c;border:1px solid transparent}
.modes button[aria-pressed=true]{color:#ffdaa3;background:#42271f;border-color:#704632}
.save{display:flex;align-items:center;gap:6px;color:#d9be9c;font-size:13px;text-underline-offset:3px;text-decoration:none}.save svg{width:15px;height:15px;stroke:currentColor;fill:none;stroke-width:1.7}
.seek{margin:12px 0 10px;position:relative;display:flex;align-items:center;gap:12px;color:#d6bfa3;font-size:14px}
#scrub{flex:1;position:relative;height:50px}#bar{width:100%;height:100%;display:block}
#position{margin:0;position:absolute;inset:0;width:100%;height:100%;opacity:.001;cursor:pointer}
#scrub:focus-within {outline:1px solid #dea670}
.controls{justify-content:space-between;gap:8px}.start{gap:15px}#toggle{border:1px solid #d8a75e;background:linear-gradient(110deg,#d3a164,#ffdea3);box-shadow:inset 0 0 0 3px #c993604d;color:#190f0a;display:flex;align-items:center;justify-content:center;width:50px;height:50px;border-radius:50%}
#toggle:hover{background:#ffdc9b;box-shadow:0 0 14px #ae603b55}
#toggle svg{width:26px;height:26px}.step{color:#d3ae80;width:32px;display:grid;place-items:center;height:38px}
#cycle{display:flex;align-items:center;gap:8px;color:#c3a989;font-size:13px}
#cycle svg{width:18px;height:18px}#cycle[aria-pressed=true]{color:#fac889}
#cycle[aria-pressed=true]:after{background:#f29665}#cycle:after{content:"";width:6px;height:6px;border-radius:50%;background:#55453e}
#state{font-size:13px;color:#bfa181}
.listframe{display:flex;flex-direction:column;background:linear-gradient(#20191a,#141316 26%,#121113);padding:20px 17px 13px}
.head{justify-content:space-between;margin:0 5px 15px}h2{font:600 21px var(--serif);letter-spacing:2px;margin:0}
#total{color:#bd9d7f;font-size:14px}
.nav{gap:18px;padding-left:4px;border-bottom:1px solid #49342c}
.nav button{font-size:14px;line-height:2.65;color:#b29882;border-bottom:2px solid transparent;white-space:nowrap;margin-bottom:-1px}
.nav button[aria-pressed=true]{color:#ffda9d;border-color:#df9563}
#tracks{overflow-y:auto;flex:1;min-height:0;scrollbar-width:thin;scrollbar-color:#80583d #1a1517;padding:7px 5px 6px 0}
#tracks button{width:100%;position:relative;display:grid;align-items:center;grid-template-columns:47px 1fr 42px;gap:10px;border:1px solid transparent;border-bottom-color:#352729;text-align:left;min-height:51px;padding:9px 10px 9px 5px;color:#d6c2a9}
#tracks button:hover{background:#36221f}
#tracks button[aria-current=true]{background:linear-gradient(100deg,#522420,#2c191a);border-color:#874d35;color:#ffe1af}
#tracks button[aria-current=true]:before{content:"";position:absolute;left:0;top:0;bottom:0;width:3px;background:#fc9661}
#tracks .label{font-size:13px;text-align:center;white-space:nowrap;color:#c29570}
#tracks button[aria-current=true] .label{color:#ffbc86}.tracktxt{font-size:15px;letter-spacing:.05em}
#tracks .num{text-align:right;font-size:14px;color:#b19780}.divider{padding:13px 8px 7px 7px;font-size:12px;letter-spacing:3px;color:#ad805c}
footer{justify-content:space-between;color:#ab9681;padding:4px 0 17px;font-size:12px;gap:12px;flex-wrap:wrap}
footer span:last-child{font-family:Georgia,serif;letter-spacing:2px;color:#c09d75}#error{background:#491d17;color:#ffddb0;font-size:14px;margin-top:6px}
@media (min-width:901px) and (max-height:785px){.top{min-height:63px;padding:7px 0}.mark{height:43px}.name{font-size:21px}.wrap{justify-content:flex-start}main{margin:15px 0 10px;height:max(515px,calc(100svh - 133px))}.info{top:14%}.seek{margin:7px 0}.mixer{padding-top:11px;padding-bottom:12px}.scene{font-size:13px}#scrub{height:37px}#toggle{height:42px;width:42px}}
@media(max-width:1100px){.nav{gap:13px}.listframe{padding:17px 12px 8px}#state{display:none}.info{width:41%}.stage video{object-position:52% 47%}#tracks button{gap:6px}.nav button{font-size:13px}}
@media(max-width:900px){.wrap{width:min(700px,96vw)}main{height:auto;display:block;margin:15px 0}.deck{min-height:554px}.stage{min-height:368px}.listframe{margin-top:13px;height:440px}.top{min-height:65px}.info{top:15%}.name{font-size:22px}.mark{width:35px;height:43px}.map{font-size:12px}.top .trackno{font-size:12px}.nav{gap:24px}.mixer{padding:12px 20px}.seek{margin:8px 0}.controls{gap:10px}#toggle{width:45px;height:45px}}
@media(max-width:540px){.wrap{width:100%;padding:0 11px}.caps,.map,.mark{display:none}.top{min-height:54px;gap:4px;padding:10px 0}.top .trackno{font-size:11px;letter-spacing:.05em}.name{font-size:18px}main{margin-top:12px}.deck{padding:3px;min-height:0}.stage{min-height:397px}.stage video{width:100%;height:63%;object-position:50% 43%;mask-image:linear-gradient(180deg,#000 58%,transparent 100%)}.stage:before{background:linear-gradient(0deg,#100d10 5%,#100d10d9 27%,transparent 55%)}.record{top:15px;left:14px;font-size:10px;letter-spacing:.05em;padding:3px 6px}.info{top:156px;width:auto;left:17px;right:14px}.eyebrow{font-size:11px}.scene{font-size:12px;line-height:1.5}h1{font-size:25px;margin:3px 0}.words{left:17px;right:17px;bottom:auto;top:253px}#zh{font-size:16px;line-height:1.5}#en{font-size:14px;margin-top:6px;line-height:1.4}.mixer{padding:10px 13px 12px}.modes button{font-size:12px;padding:4px 8px}.save{font-size:12px}.save svg{display:none}.seek{margin:7px 0;gap:8px}#scrub{height:37px}.start{gap:8px}.listframe{height:417px}.nav{justify-content:space-around;gap:5px}.head{margin-bottom:9px}.head h2{font-size:19px}footer{font-size:11px;gap:4px}.controls{min-height:46px}#cycle{font-size:12px}}
@media(max-width:370px){.stage{min-height:433px}.words{top:269px}.modes button{padding:4px 6px}.save{font-size:11px}.mix{gap:2px}.start{gap:3px}.top .trackno{font-size:10px}.name{font-size:17px}#cycle svg{display:none}}
</style></head>
<body><svg xmlns="http://www.w3.org/2000/svg" style="position:absolute;width:0;height:0"><defs>
<symbol id="playicon" viewBox="0 0 24 24"><path d="M6 3 21 12 6 21Z"/></symbol>
<symbol id="pauseicon" viewBox="0 0 24 24"><path d="M5 4H10V20H5ZM14 4H19V20H14Z"/></symbol>
<symbol id="nexticon" viewBox="0 0 24 24"><path d="M4 5 15 12 4 19ZM16 5H19V19H16Z"/></symbol>
</defs></svg><div class="wrap">
<header class="top"><div class="row">
<svg class="mark" viewBox="0 0 54 60" aria-hidden="true" stroke="currentColor" stroke-width="1.4" fill="none"><path d="M27 2 31 11 39 7 38 17 50 16 44 27 51 31 43 37 45 47 34 45 27 57 20 45 9 47 11 37 3 31 10 27 4 16 16 17 15 7 23 11Z"/><circle cx="27" cy="30" r="15"/><path d="M27 13 37 30 27 48 17 30Z M7 30H47M27 46V60"/><path d="M27 21 31 30 27 38 23 30Z" fill="#F6A265"/></svg>
<div><div class="name">堕落阿斯塔特</div><div class="caps">FALLEN ASTARTES</div></div></div>
<div><div class="map">誓约高原　·　三原体围城</div><div class="trackno">VOX　/　27　 ·　 5.1.1</div></div></header>
<main><section class="deck" aria-label="播放器">
<div class="stage"><video id="face" muted playsinline loop preload="auto" poster="data:image/png;base64,@@POSTER@@" src="data:video/webm;base64,@@PORTRAIT@@"></video>
<div class="record"><i class="gem"></i>敌方通讯</div>
<div class="info"><div class="eyebrow" id="where"></div><h1 id="title"></h1><div class="scene" id="scene"></div></div>
<div class="words"><div id="zh"></div><div id="en" lang="en"></div></div></div>
<div class="mixer">
<div class="mix"><div class="modes" role="group" aria-label="选择音轨"><button data-m="game" aria-pressed="true">游戏原声</button><button data-m="wide" aria-pressed="false">立体声</button><button data-m="dry" aria-pressed="false">独立人声</button></div>
<a class="save" id="save" download><svg viewBox="0 0 20 20"><path d="M10 2V13 M6 9 10 13 14 9 M3 13V17H17V13"/></svg><span id="downloadtxt">保存 WAV</span></a></div>
<div class="seek"><span class="num" id="played">0:00</span><div id="scrub"><canvas id="bar"></canvas><input type="range" id="position" aria-label="播放位置" min="0" max="1000" step="1" value="0"></div><span class="num" id="time"></span></div>
<div class="controls"><div class="start">
<button class="step" id="prev" aria-label="上一句"><svg style="transform:rotate(180deg)"><use href="#nexticon"/></svg></button>
<button id="toggle" aria-label="播放"><svg><use id="playglyph" href="#playicon"/></svg></button>
<button class="step" id="next" aria-label="下一句"><svg><use href="#nexticon"/></svg></button>
</div><span id="state" aria-live="polite"></span><button id="cycle" aria-pressed="true"><svg viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.8" style="fill:none"><path d="M3 6h13v-3l5 4-5 4V8M3 12h9M3 18h9M16 14l5 3-5 3Z"/></svg>连续播放</button></div>
<div id="error" role="alert" hidden></div>
</div></section>
<aside class="listframe"><div class="head"><h2>通讯记录</h2><span id="total"></span></div>
<nav aria-label="筛选通讯" class="nav"><button data-filter="all" aria-pressed="true">全部</button><button data-filter="focus" aria-pressed="false">重点敌袭</button><button data-filter="final" aria-pressed="false">三原体终战</button></nav>
<div id="tracks" role="group" aria-label="逐波选择"></div></aside></main>
<footer><span>英文合成配音　·　简体中文字幕　·　空格播放，左右键切换</span><span>TRINITY GUARD　/　TG5-2FDC-6E58-4C15</span></footer>
</div><audio id="a" preload="auto"></audio>
<script id="catalog" type="application/json">@@DATA@@</script>
<script>
'use strict';
const $=id=>document.getElementById(id),qa=s=>Array.from(document.querySelectorAll(s));
const items=JSON.parse($('catalog').textContent), a=$('a'), face=$('face'), tracks=$('tracks'),canvas=$('bar'),ctx=canvas.getContext('2d');
const filters={all:items.map(x=>x.n),focus:[5,10,13,15,18,19],final:[20,21,22,23,24,25,26]};
let filter='all',mode='game',n=0,auto=true,af,rev=0;
const fmt=t=>Math.floor(t/60)+':'+String(Math.floor(t%60)).padStart(2,'0');
const rows=()=>filters[filter], here=()=>items[n];
function badge(i){return i===0?'序幕':i<=20?'第 '+i+' 波':['左翼降临','右翼降临','中路降临','左翼陨落','右翼陨落','中路陨落'][i-21]}
function view(){
 $('title').textContent=here().title;$('where').textContent=badge(n);$('scene').textContent=here().scene;
 $('zh').textContent=here().zh;$('en').textContent=here().en;$('time').textContent=fmt(Math.ceil(here().duration));
 $('state').textContent='选稿 '+here().pick+'　·　'+here().duration.toFixed(1)+' 秒';
 $('prev').disabled=rows().indexOf(n)===0;$('next').disabled=rows().at(-1)===n;
 $('total').textContent=rows().length+' 段　'+fmt(Math.round(rows().reduce((a,i)=>a+items[i].duration,0)));
 for(const b of qa('[data-filter]'))b.setAttribute('aria-pressed',b.dataset.filter===filter);
 for(const b of qa('[data-m]'))b.setAttribute('aria-pressed',b.dataset.m===mode);
 for(const b of qa('[data-index]'))b.setAttribute('aria-current',+b.dataset.index===n);
 const b=$('i'+n);
 if(b){
  const r=b.getBoundingClientRect(),x=tracks.getBoundingClientRect();
  if(r.bottom>x.bottom)tracks.scrollTop+=r.bottom-x.bottom+5;
  if(r.top<x.top)tracks.scrollTop-=x.top-r.top+6;
 }
}
function list(){
 tracks.replaceChildren();
 for(const i of rows()){
  const q=items[i];
  const div=(filter==='all'&&({0:'频道侵入',1:'逐波预告',20:'终战与陨落'})[i])||(filter==='final'&&({20:'三路降临',24:'原体陨落'})[i]);
  if(div){const d=document.createElement('div');d.className='divider';d.textContent=div;tracks.append(d)}
  const b=document.createElement('button');b.id='i'+i;b.dataset.index=i;
  for(const [c,t]of [['label',i===0?'序':q.id],['tracktxt',q.title],['num',fmt(Math.ceil(q.duration))]]){
    const v=document.createElement('span');v.className=c;v.textContent=t;b.append(v);
  }
  b.setAttribute('aria-label',badge(i)+' '+q.title);
  b.onclick=()=>load(i,0,true);tracks.append(b)
 }
}
function draw(){
 const p=Math.min(1,(a.currentTime||0)/here().duration);
 $('played').textContent=fmt(a.currentTime||0);$('position').value=Math.round(p*1000);
 const w=canvas.width,h=canvas.height,x=here().wave,bar=w/x.length;
 ctx.clearRect(0,0,w,h);
 for(let i=0;i<x.length;i++){
  const high=Math.max(2,h*.95*x[i]/100);
  ctx.fillStyle=i/x.length<=p?'#F6AE6B':'#82624d';
  ctx.fillRect(i*bar,(h-high)/2,Math.max(1,bar*.73),high)
 }
 ctx.fillStyle='#ffce92';ctx.fillRect(p*(w-2),0,2,h);
}
function resize(){canvas.width=Math.ceil(canvas.clientWidth*devicePixelRatio);canvas.height=Math.ceil(canvas.clientHeight*devicePixelRatio);draw()}
function transport(){
 cancelAnimationFrame(af);
 const playing=!a.paused&&!a.ended;
 $('playglyph').setAttribute('href',playing?'#pauseicon':'#playicon');
 $('toggle').setAttribute('aria-label',playing?'暂停':'播放');document.body.classList.toggle('speaking',playing);
 if(playing){face.muted=true;face.play().catch(()=>{});const update=()=>{draw();if(!a.paused)af=requestAnimationFrame(update)};update()}
 else{face.pause();draw()}
}
function fail(){const e=$('error');e.hidden=false;e.textContent='浏览器暂时无法播放。请保存该句后使用本机播放器试听。'}
async function play(){const v=rev;try{if(a.ended)a.currentTime=0;await a.play()}catch(e){if(v===rev&&e.name!=='AbortError')fail()}}
function reposition(){
 if(face.readyState>=1){const slot=here().slot;
  const off=slot===0?0:slot>=24?135:[26,63,180,8][slot%4];
  face.currentTime=(off/24+(a.currentTime||0))%10;
 }
}
function load(i,start,run){
 const v=++rev;n=i;a.pause();
 $('error').hidden=true;const mime=mode==='game'?'audio/wav':'audio/mpeg',ext=mode==='game'?'.wav':'.mp3';
 const url='data:'+mime+';base64,'+here()[mode];
 a.onloadedmetadata=()=>{if(rev!==v)return;if(start>0)a.currentTime=Math.min(start,here().duration-.02);reposition();draw()};
 a.src=url;
 $('save').href=url;$('save').download=here().id+'-'+here().title+'-'+({game:'游戏原声',wide:'立体声',dry:'独立人声'})[mode]+ext;
 $('downloadtxt').textContent='保存 '+ext.slice(1).toUpperCase();
 view();transport();if(run)play()
}
function step(dir,run=true){const k=rows().indexOf(n)+dir;if(k>=0&&k<rows().length)load(rows()[k],0,run)}
function toggle(){if(a.paused)play();else a.pause()}
$('toggle').onclick=toggle;$('prev').onclick=()=>step(-1);$('next').onclick=()=>step(1);
$('cycle').onclick=()=>{auto=!auto;$('cycle').setAttribute('aria-pressed',String(auto))};
$('position').oninput=e=>{a.currentTime=here().duration*e.target.value/1000;draw();reposition()};
a.onplay=transport;a.onpause=transport;a.onerror=fail;a.onended=()=>{transport();if(auto)step(1)};
face.onloadedmetadata=reposition;
for(const b of qa('[data-m]'))b.onclick=()=>{if(mode===b.dataset.m)return;const run=!a.paused,at=a.ended?0:a.currentTime;mode=b.dataset.m;load(n,at,run)};
for(const b of qa('[data-filter]'))b.onclick=()=>{const run=!a.paused;filter=b.dataset.filter;list();if(!rows().includes(n))load(rows()[0],0,run);else view()};
document.addEventListener('keydown',e=>{if(e.altKey||e.ctrlKey||e.metaKey||e.target.matches('input'))return;
if(e.code==='Space'){if(e.target.matches('button')&&e.target.matches(':focus-visible'))return;e.preventDefault();toggle()}
else if(e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();step(e.key==='ArrowRight'?1:-1,!a.paused)}
});
new ResizeObserver(resize).observe(canvas);
list();load(0,0,false);resize();
</script></body></html>