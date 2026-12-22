"""Install only the two new items of Primarch Atelier. Requires an existing DoW4CustomMaps.
The source Lost Plateau template is read from the local machine. The original game is not bundled.
"""
from pathlib import Path
from datetime import datetime
import os,sys,hashlib,json,shutil,tempfile,subprocess,argparse,string
sys.dont_write_bytecode=True
import trial_map as mapmaker
VERSION='7153.120364'
OLD='833511344d1a831237cc377ddc29ae467157e6ad310c85e6e6ad3e19c700510f'
DLL='PrimarchAtelier.dll'
NAME='PrimarchAtelier'
HERE=Path(__file__).resolve().parent
def insist(b,msg):
 if not b:raise ValueError(msg)
def show(s):
 try:print(s)
 except UnicodeError:print(s.encode('ascii','replace').decode())
def sha(p):
 return hashlib.sha256(p.read_bytes()).hexdigest()
def saved(p):
 return json.loads(p.read_text('utf8'))
def folder(p):
 insist(not p.is_symlink(),'Unsafe link '+str(p))
 if not p.exists():return {}
 insist(p.is_dir()and not p.is_symlink(),'Unexpected directory type '+str(p))
 out={}
 for x in p.rglob('*'):
  insist(not x.is_symlink()and x.resolve().is_relative_to(p.resolve()),'Unsafe link '+str(x))
  if x.is_file():out[x.relative_to(p).as_posix()]=sha(x)
 return out
def locate(given):
 if given:candidates=[given]
 else:
  candidates=[Path(os.environ['DOW4_GAME'])]if os.environ.get('DOW4_GAME')else[]
  for letter in 'ECDFGHIJKLMNOPQRSTUVWXYZ':
   candidates+= [Path(letter+':/')/sub/'steamapps/common/DawnOfWar4'for sub in ('Program Files (x86)','SteamLibrary','Program Files (x86)/Steam','Steam','Games/Steam','')]
 found=set()
 for p in candidates:
  for q in [p,p/'DawnOfWar4']:
   if(q/'DawnOfWar4.exe').is_file()and(q/'BepInEx').is_dir()and(q.parent/'version.txt').is_file():found.add(q.resolve())
 insist(len(found)==1,'Provide the directory containing DawnOfWar4.exe with --game. Found '+str(len(found))+' matching installations.')
 return found.pop()
def live():
 if sys.platform!='win32':return False
 r=subprocess.run(['tasklist.exe','/FI','IMAGENAME eq DawnOfWar4.exe','/FO','CSV','/NH'],capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
 insist(r.returncode==0,'无法确认游戏进程状态，操作已停止。')
 return b'dawnofwar4.exe'in r.stdout.lower()
def checked(p,under):
 root=under.resolve(strict=True)
 insist(p.resolve().is_relative_to(root)and p.resolve()!=root,'Outside the intended root '+str(p))
 insist(not p.is_symlink()and p.resolve()==p.absolute(),'Unexpected junction or link '+str(p))
 return p
def own_manifest():
 man=saved(HERE/'manifest.json')
 insist(man['map']==mapmaker.IDENT and man['plugin']==NAME and man['build']==VERSION,'Manifest identity')
 insist(set(man['files'])=={'trial_map.py','PrimarchAtelier.dll','install.py'},'Manifest keys')
 for f,v in man['files'].items():insist(sha(HERE/f)==v,'Package integrity failure '+f)
 return man
def protected(root,maps,dirs):
 r={}
 for p in (root/'plugins').rglob('*'):
  if any(p.is_relative_to(d)for d in dirs):continue
  if p.is_file()and (p.is_relative_to(maps)or p.suffix.lower()in ('.dll','.json')):
   r[p.relative_to(root).as_posix()]=sha(p)
 return r
def switch(exe,targets,expected,mode,b,maps,before):
 # Only an exact 1.3.0 or 1.4.0 DLL in an otherwise empty, real directory qualifies.
 plug,scenario=targets
 insist(folder(scenario)==expected[1],'试兵地图与清单不一致，已保留现有文件。')
 mapmaker.validate({k:saved(scenario/k) for k in expected[1]})
 backups=checked(exe/'CoopKit-backups',exe)
 backups.mkdir(exist_ok=True)
 hold=checked(backups/('PrimarchTrial-1.3.0-'+OLD[:8]),backups)
 hold.mkdir(exist_ok=True)
 path=checked(plug/DLL,plug)
 previous=checked(hold/DLL,hold)
 legacy={DLL:OLD}
 insist(folder(hold) in ({},legacy),'旧版备份目录包含其他内容，未覆盖。')
 old,new=(legacy,expected[0]) if mode=='install' else (expected[0],legacy)
 with tempfile.TemporaryDirectory(prefix='pt-update-',dir=str(exe))as temp:
  stage=checked(Path(temp),exe)
  if mode=='install':
   if not previous.exists():
    backup=stage/'verified-1.3.0'
    shutil.copyfile(path,backup)
    insist(sha(backup)==OLD,'待升级文件已改变，升级停止。')
    insist(not previous.exists(),'备份已存在。')
    backup.rename(previous)
   src=HERE/DLL
  else:src=previous
  insist(previous.is_file()and folder(hold)==legacy,'未找到与本版匹配的 1.3.0 备份。')
  candidate=stage/'next'
  rollback=stage/'original'
  shutil.copyfile(src,candidate)
  shutil.copyfile(path,rollback)
  insist(sha(candidate)==new[DLL] and sha(rollback)==old[DLL],'暂存文件未通过校验。')
  insist(folder(plug)==old and folder(scenario)==expected[1] and protected(b,maps,targets)==before,'安装内容已变化，停止替换。')
  os.replace(candidate,path)
  try:
   insist(folder(plug)==new and folder(scenario)==expected[1],'替换后校验失败。')
   insist(protected(b,maps,targets)==before,'其他地图或插件发生变化。')
  except Exception:
   if path.is_file()and sha(path)==new[DLL]:os.replace(rollback,path)
   raise
 show(('已升级至 1.4.0，原版备份保存在 '+str(previous))if mode=='install' else '已还原 1.3.0，试兵地图保持原样。')
def run(exe,mode,playing=None):
 man=own_manifest();b=exe/'BepInEx';plugins=checked(b/'plugins',b)
 maps=checked(plugins/'DoW4CustomMaps/maps',plugins)
 plug=checked(plugins/NAME,plugins)
 scenario=checked(maps/mapmaker.IDENT,maps);targets=(plug,scenario)
 expected=({'PrimarchAtelier.dll':man['files']['PrimarchAtelier.dll']},man['generated'])
 before=protected(b,maps,targets)
 if playing is None:playing=live()
 insist(mode in ('install','check','remove','revert'),'未知操作。')
 if mode!='check':insist(not playing,'请完全退出战争黎明 IV 后再操作。')
 legacy=folder(plug)=={DLL:OLD}
 if legacy and mode=='check':raise ValueError('已安装 1.3.0，请运行 02 升级。')
 if legacy and mode=='revert':
  insist(folder(scenario)==expected[1],'试兵地图与清单不一致。')
  show('已处于 1.3.0。');return
 seen=[]
 for path,wanted in zip(targets,expected):
  state=path.exists()
  if state:insist((path==plug and legacy and mode=='install')or folder(path)==wanted,'A different version or additional files exist. Kept untouched. '+str(path))
  seen.append(state)
 if mode!='remove':
  insist((exe.parent/'version.txt').read_text('utf-8-sig').strip().startswith(VERSION+'.'),'Different game build. No changes made.')
  insist((plugins/'DoW4CustomMaps/DoW4CustomMaps.dll').is_file(),'DoW4 Custom Maps is required.')
  insist((b/'interop/KingArt.BattleLib.Public.dll').is_file(),'BepInEx IL2CPP interop has not been generated.')
 if mode=='revert' or (mode=='install' and legacy):
  insist(all(seen),'旧版组件不完整。请先检查试兵场文件。')
  switch(exe,targets,expected,mode,b,maps,before);return
 if mode=='check':
  insist(all(seen),'The two components are not both installed')
 elif mode=='remove':
  if not any(seen):show('Already removed.');return
  insist(not playing,'Close Dawn of War IV before removing the plug-in.')
  backups=exe/'CoopKit-backups';checked(backups,exe);backups.mkdir(exist_ok=True)
  savedir=checked(backups/('PrimarchTrial-'+datetime.now().strftime('%Y%m%d-%H%M%S-%f')),backups)
  savedir.mkdir(exist_ok=False);moved=[]
  try:
   for exists,path in zip(seen,targets):
    if exists:
     result=checked(savedir/path.name,savedir);path.rename(result);moved.append((path,result))
   insist(before==protected(b,maps,targets),'Unrelated plugin changed during operation')
  except Exception:
   for path,q in reversed(moved):
    if q.exists() and not path.exists():q.rename(path)
   raise
  show('Removed trial only. Recoverable copy '+str(savedir));return
 elif mode=='install' and not all(seen):
  # Always publish to previously absent sibling folders. No in-use or installed files
  # are edited. The preloader discovers both new entries on the next cold boot.
  cache=b/'CoopPlateau'/VERSION
  insist(cache.is_dir() and all((cache/f).is_file()for f in ('scenario.json','battlefield.json','battleplan.json','basetemplate.json')),'Local Lost Plateau cache absent for '+VERSION)
  with tempfile.TemporaryDirectory(prefix='pt-stage-',dir=str(exe))as temp:
   root=checked(Path(temp),exe)
   src_plugin=root/NAME;src_plugin.mkdir()
   shutil.copyfile(HERE/'PrimarchAtelier.dll',src_plugin/'PrimarchAtelier.dll')
   src_map=mapmaker.write(cache,root)
   source=[src_plugin,src_map]
   for src,wanted in zip(source,expected):insist(folder(src)==wanted,'Generated files disagree with the verified local build')
   moved=[]
   try:
    for exists,src,dst in zip(seen,source,targets):
     if exists:continue
     insist(not dst.exists(),'Concurrent installation')
     checked(src,root).rename(dst);moved.append((src,dst))
    for path,wanted in zip(targets,expected):insist(folder(path)==wanted,'Post-install verification failed')
    insist(protected(b,maps,targets)==before,'Unrelated plugin changed during installation')
   except Exception:
    for src,dst in reversed(moved):
     if not src.exists()and dst.exists()and folder(dst)==expected[targets.index(dst)]:dst.rename(src)
    raise
 for path,wanted in zip(targets,expected):
  insist(folder(path)==wanted,'Missing or incorrect files '+str(path));show('Verified '+str(path))
 mapmaker.validate({k:saved(scenario/k)for k in expected[1]})
 insist(protected(b,maps,targets)==before,'Another plug-in was changed externally')
 show('Verified standalone map and DLL. Other tracked files unchanged = '+str(len(before)))
 if playing:show('Dawn of War IV is open. Files are on disk and take effect at the next full restart.')
def main():
 p=argparse.ArgumentParser()
 p.add_argument('mode',choices=('install','remove','check','revert'),default='check',nargs='?')
 p.add_argument('--game',type=Path)
 args=p.parse_args()
 try:run(locate(args.game),args.mode)
 except Exception as ex:show('STOP  '+str(ex));return 1
 return 0
if __name__=='__main__':sys.exit(main())
