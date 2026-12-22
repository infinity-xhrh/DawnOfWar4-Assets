"""只读核对安装与本次日志。可直接在游戏运行时检查，仅读取本机文件。"""
from pathlib import Path
import sys,re,subprocess,contextlib,io,argparse
sys.dont_write_bytecode=True
import install as I
ROLES={'G':'基里曼','S':'圣吉列斯','K':'察合台可汗'}
def summarize(log):
 events=[];loaded=ready=entered=ended=partial=allbound=False
 problems=[];info={k:set()for k in ROLES}
 for line in log:
  if 'PT1 ' not in line and 'Primarch Atelier' not in line:continue
  if 'Loading [Primarch Atelier' in line:
   loaded=True
   if '1.4.0' not in line:loaded=False
  if 'PT1 ready.' in line and loaded:
   ready=loaded=True
   ended=entered=partial=allbound=False
   info={k:set()for k in ROLES};problems=[]
  if 'PT1 trial entered.' in line:
   entered=True;ended=partial=allbound=False;info={k:set()for k in ROLES};problems=[]
  if 'PT1 detached.' in line:ended=True
  if 'PT1 partial deployment' in line:partial=True
  if 'PT1 bound all 3 slot-1 actors.' in line:allbound=True
  if any(x in line for x in ('Warning','Error','Exception','Dormant.','PT1 disabled')):
   problems.append(line.rstrip().split('] ',1)[-1][:240]);problems=problems[-5:]
  if not entered or ended:continue
  match=re.search(r'\bPT1 ([GSK]) (.+)',line)
  if not match:continue
  code,s=match.groups()
  if 'mounts 11/11' in s:info[code].add('mounted')
  if s.startswith('visible.'):info[code].add('ready')
  if 'free offhand' in s:info[code].add('free')
  if 'blade light' in s:info[code].add('light')
  if 'linked original shield' in s:info[code].add('legacy')
  if 'rendered with live joint motion' in s:info[code].add('motion')
 return dict(loaded=loaded,ready=ready,entered=entered,ended=ended,actors=info,problems=problems,partial=partial,allbound=allbound)
def explain(r):
 if not r['ready']:
  if r['loaded']:yield 'BepInEx 发现插件，但尚未记录 PT1 ready。请核对版本、配置开关和下面的警告。'
  else:yield '当前日志还没有加载三原体插件的记录。若游戏在安装前已打开，请正常退出后重开。'
 elif not r['entered']:
  yield '插件已就绪，本次日志没有进入试兵场的记录。进入单人「原体试兵场 · 三位忠嗣」后可以再次检查。'
 else:
  yield '已读取最近一场试兵记录。'+('该场次已结束。'if r['ended']else'日志中尚未记录离场。')
  for k,name in ROLES.items():
   got=r['actors'][k]
   labels=[z for key,z in [('mounted','原版挂点 11/11'),('free','无盾动作已启用'),('light','刃光挂点已绑定'),('legacy','旧版带盾挂点'),('ready','显示已启用'),('motion','渲染器可见并有动作')]if key in got]
   yield f'{k}  {name}　'+('　'.join(labels)if labels else '尚未读取到绑定记录')
  ok=r['allbound']and all({'mounted','ready','motion','free'}<=v for v in r['actors'].values())
  if ok:yield '三人均有挂点、显示、运动记录。日志无法判断穿模、贴图颜色或每个攻击动作的效果。'
  else:yield '尚缺三人同场可见并有动作的完整记录。将镜头移到出生区域，让三人走几步，再执行一次检查。'
 if r['problems']:
  yield '日志中的相关警告，最多列出最近 5 条'
  yield from r['problems']
def main():
 p=argparse.ArgumentParser();p.add_argument('--game',type=Path);p.add_argument('--log',type=Path);args=p.parse_args()
 try:
  e=I.locate(args.game)
  with contextlib.redirect_stdout(io.StringIO()):I.run(e,'check')
 except Exception as err:
  print('安装核对未通过　'+str(err));return 1
 print('安装核对通过　独立地图 5 个文件和插件 DLL 均与发行清单一致。')
 path=args.log or e/'BepInEx'/'LogOutput.log'
 if not path.is_file():print('没有找到 BepInEx 日志。');return 0
 with path.open('rt',encoding='utf-8-sig',errors='replace')as f:report=summarize(f)
 for s in explain(report):print(s)
 return 0
if __name__=='__main__':sys.exit(main())
