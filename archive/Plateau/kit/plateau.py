"""Build the map from each player's matching local game data, never from cached formula values."""
import argparse, hashlib, os, sys, subprocess, shutil, tempfile, contextlib, io, re
from pathlib import Path
from datetime import datetime
import defense as D
from readwaves import readwaves
kit=Path(__file__).resolve().parent
root=kit.parent
def checksum(f):
    return hashlib.sha256(f.read_bytes()).hexdigest()
def long_path(p):
    # A friend's Steam library and the nested scenario templates may exceed MAX_PATH.
    if os.name!='nt':return p
    value=str(p.absolute())
    if value.startswith('\\\\?\\'):return p
    if value.startswith('\\\\'):return Path('\\\\?\\UNC\\'+value[2:])
    return Path('\\\\?\\'+value)
def tree(directory):
    return {x.relative_to(directory).as_posix(): checksum(x) for x in sorted(directory.rglob('*')) if x.is_file()}
def tag(t):
    records=sorted(k.lower()+' '+v.upper() for k,v in t.items() if k.lower().endswith('.json'))
    value='\n'.join([D.IDENTIFIER.lower(),*records])
    return hashlib.sha256(value.encode('utf8')).hexdigest()[:16].upper()
def locate(game):
    if game: candidates=[Path(game)]
    else:
        candidates=[Path(r'E:\Program Files (x86)\steamapps\common\DawnOfWar4\DawnOfWar4')]
        import winreg
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r'Software\Valve\Steam') as key:
                steam=Path(winreg.QueryValueEx(key,'SteamPath')[0])
            dirs=[steam]
            lib=steam/'steamapps/libraryfolders.vdf'
            if lib.exists():dirs += [Path(s.replace('\\\\','\\')) for s in re.findall(r'"path"\s+"([^"]+)"',lib.read_text(encoding='utf-8-sig'))]
            for d in dirs:candidates.append(d/'steamapps/common/DawnOfWar4/DawnOfWar4')
        except OSError:pass
    for folder in candidates:
        if (folder/'DawnOfWar4.exe').is_file():return folder.resolve()
    raise ValueError('未找到 Steam 游戏。可给 plateau.py 加 --game 参数，指定包含 DawnOfWar4.exe 的文件夹。')
def ensure_closed():
    data=subprocess.check_output([str(Path(os.environ['SystemRoot'])/'System32/tasklist.exe'),'/FI','IMAGENAME eq DawnOfWar4.exe','/NH'],creationflags=subprocess.CREATE_NO_WINDOW)
    if b'dawnofwar4.exe' in data.lower():raise RuntimeError('请完全退出游戏后再运行，防止对局途中更换地图。')
def ownpath(base,child):
    if not child.resolve().is_relative_to(base.resolve()) or child.resolve()==base.resolve() or child.resolve()!=child.absolute():
        raise ValueError('目录位置有误或包含重定向，未改动。')
def drill_files(folder,maps,ext):
    # Only the exact two items produced by the local accelerated test.
    probe=ext/'AshTrace.dll'
    dev=maps/(D.IDENTIFIER+'_Dev')
    if not probe.exists() and not dev.exists():return []
    ownpath(folder,probe)
    ownpath(folder,dev)
    out=[]
    if probe.exists():
        if not probe.is_file() or checksum(probe)!='19e73532e9172a1c06d6d27f8f32b808bd4bd9c521f9c0413ca2d846f0313f4d':
            raise ValueError('检测到其他版本的 AshTrace.dll，未更改。')
        out.append(probe)
    if dev.exists():
        if not dev.is_dir():raise ValueError('同名演练路径有其他内容，未更改。')
        for x in dev.rglob('*'):ownpath(folder,x)
        snap=tree(dev)
        if len(snap)!=5 or tag(snap)!='16FD603B7027C21C':
            raise ValueError('检测到其他演练地图，未更改。')
        out.append(dev)
    return out
def set_projection(folder,b,level):
    cfg=b/'config/local.dow4.plateau.draft.cfg'
    ownpath(folder,cfg)
    source=cfg.read_text(encoding='utf-8-sig') if cfg.exists() else ''
    lines=source.splitlines()
    heads=[i for i,s in enumerate(lines) if s.strip()=='[LocalDisplay]']
    if len(heads)>1:raise ValueError('显示设置中存在多个 LocalDisplay 段，请检查配置。')
    if not heads:
        lines+=['','[LocalDisplay]']
        heads=[len(lines)-1]
    lo=heads[0]+1
    hi=next((i for i in range(lo,len(lines)) if lines[i].lstrip().startswith('[')),len(lines))
    matches=[i for i in range(lo,hi) if re.match(r'^\s*Projection\s*=',lines[i])]
    if len(matches)>1:raise ValueError('显示设置中存在重复的 Projection 值，请检查配置。')
    value='Projection = '+str(level)
    if matches:lines[matches[0]]=value
    else:lines.insert(hi,value)
    cfg.parent.mkdir(exist_ok=True,parents=True)
    with tempfile.TemporaryDirectory(dir=cfg.parent,prefix='plateau-display-') as td:
        save=Path(td)/cfg.name
        save.write_text('\n'.join(lines)+'\n',encoding='utf-8')
        os.replace(save,cfg)
    print('下次启动生效。本机敌军投影已设为「'+['关闭','仅装甲染色','染色和流动粒子'][level]+'」。')
def main():
    p=argparse.ArgumentParser()
    p.add_argument('--game');p.add_argument('--book',type=Path,default=root/'四人防守-20波敌袭.xlsx')
    verb=p.add_mutually_exclusive_group()
    for action in ('--check','--prepare','--render-on','--render-off'):
        verb.add_argument(action,action='store_true')
    verb.add_argument('--projection',type=int,choices=(0,1,2))
    a=p.parse_args()
    folder=long_path(locate(a.game))
    if not (folder.parent/'version.txt').read_text(encoding='utf-8-sig').startswith('7153.120364.'):
        raise ValueError('仅支持补丁 2 的 7153.120364 版本。')
    b=folder/'BepInEx'
    src=b/'CoopPlateau/7153.120364'
    ownpath(folder,src)
    plugin=b/'plugins/DoW4CustomMaps'
    file=plugin/'DoW4CustomMaps.dll'
    if not file.is_file() or checksum(file)!='5264c89b34da476b58433a9a8ff7ed2d7478342346e725718a7223ba966d94aa':
        raise ValueError('需要与房主相同的 DoW4 Custom Maps 0.2.0，请先装朋友的四图包。')
    if not a.check:ensure_closed()
    ext=b/'plugins/CoopKit'
    ownpath(folder,ext)
    if a.projection is not None:
        set_projection(folder,b,a.projection)
        return
    if a.render_on or a.render_off:
        flag=b/'config/coop-vanilla.flag'
        ownpath(folder,flag)
        if flag.exists() and flag.stat().st_size:raise ValueError('发现已有非空开关文件，请检查 coop-vanilla.flag')
        if a.render_off:
            flag.touch()
            print('已暂停全部优化。下次启动时恢复游戏自身画质。')
            return
        ext.mkdir(exist_ok=True,parents=True)
        for name in ['CoopRender.dll','CoopVfx.dll']:
            dst=ext/name
            ownpath(folder,dst)
            if dst.exists() and checksum(dst)!=checksum(kit/name):
                raise ValueError('检测到其他版本，未覆盖 '+name)
        for name in ['CoopRender.dll','CoopVfx.dll']:
            if not (ext/name).exists():shutil.copyfile(kit/name,ext/name)
        cfg=b/'config/local.dow4.rtsscale.cfg'
        ownpath(folder,cfg)
        if not cfg.exists():cfg.write_text('[Render]\nEnabled = true\nPercent = 60\n',encoding='utf-8')
        flag.unlink(missing_ok=True)
        print('已启用本地渲染优化。首次安装默认 60%，已有设置保留。')
        return
    if a.prepare and (src/'ready.txt').is_file():
        print('本机已准备好。要生成或更新地图，请运行「应用波次」。')
        return
    if not (src/'ready.txt').is_file():
        if not a.prepare:raise ValueError('首次使用请先运行「首次准备」，进一次游戏主菜单并退出。')
        ext.mkdir(parents=True,exist_ok=True)
        dll=ext/'DefenseRead.dll'
        ownpath(folder,dll)
        if dll.exists() and checksum(dll)!=checksum(kit/dll.name):raise ValueError('已有其他版本的同名辅助文件。')
        shutil.copyfile(kit/dll.name,dll)
        print('准备就绪。请从 Steam 启动到主菜单，完全退出游戏后再运行「应用波次」。')
        return
    waves=readwaves(a.book,kit/'waves.json')
    maps=plugin/'maps'
    dst=maps/D.IDENTIFIER
    ownpath(folder,dst)
    reward_file=kit/'PlateauDraft.dll'
    target=ext/reward_file.name
    ownpath(folder,target)
    if not reward_file.is_file():raise ValueError('缺少 PlateauDraft.dll，请重新解压完整联机包。')
    fingerprint=checksum(reward_file)
    copies=list((b/'plugins').rglob('PlateauDraft.dll'))
    if any(x.resolve()!=target.resolve() for x in copies):
        raise ValueError('其他目录也有 PlateauDraft.dll。请只保留 CoopKit 中的一份。')
    history=folder/'CoopKit-backups'
    ownpath(folder,history)
    drill=drill_files(folder,maps,ext)
    with tempfile.TemporaryDirectory(prefix='defense-',dir=long_path(Path(tempfile.gettempdir())) if a.check else b) as tmp:
        temp=Path(tmp)
        with contextlib.redirect_stdout(io.StringIO()):
            D.Map(src,D.validate(waves)).run(temp,root/'战利品表.csv')
        built=temp/D.IDENTIFIER
        result=tree(built)
        if len(result)!=5:raise RuntimeError('地图文件数有误。')
        code=tag(result)
        print('20 波，%d 批，%d 队，估算 %d 个单位。'%(len(waves),sum(x['count'] for x in waves),sum(x['size']*x['count'] for x in waves)))
        print('地图版本码  '+code)
        print('选牌插件码  '+fingerprint[:16].upper())
        same=dst.exists() and tree(dst)==result
        matched=target.is_file() and checksum(target)==fingerprint
        if a.check:
            if drill:raise ValueError('发现本机演练副本，退出游戏后运行「应用波次」即可备份并切换到正常对局。')
            if not same:raise ValueError('此表生成的地图与游戏中现有版本不同。')
            if not matched:raise ValueError('选牌插件缺失或版本不同。完全退出游戏后请运行「应用波次」。')
            print('校验通过，五个地图文件与两张表一致，选牌插件与本包一致。')
            return
        if not same or not matched or drill:
            ensure_closed()
            maps.mkdir(exist_ok=True)
            ext.mkdir(parents=True,exist_ok=True)
            if dst.exists() and D.read(dst/'scenario.json')['Identifier']!=D.IDENTIFIER:
                raise ValueError('同名目录不属于本图，未覆盖。')
            if target.exists() and not target.is_file():raise ValueError('选牌插件位置有同名目录，未改动。')
            stage=temp/target.name
            if not matched:
                shutil.copyfile(reward_file,stage)
                if checksum(stage)!=fingerprint:raise RuntimeError('临时插件校验失败，未安装。')
            backup=history/datetime.now().strftime('%Y%m%d-%H%M%S-%f')
            oldmap,olddll=backup/dst.name,backup/target.name
            if (dst.exists() and not same) or (target.exists() and not matched) or drill:
                backup.mkdir(parents=True)
            retired=[]
            try:
                for item in drill:
                    item.rename(backup/item.name)
                    retired.append(item)
                if not same:
                    if dst.exists():dst.rename(oldmap)
                    built.rename(dst)
                if not matched:
                    if target.exists():target.rename(olddll)
                    stage.rename(target)
                if tree(dst)!=result or checksum(target)!=fingerprint:raise RuntimeError('安装后校验失败。')
            except BaseException:
                if not matched and target.exists() and not stage.exists():target.rename(stage)
                if olddll.exists() and not target.exists():olddll.rename(target)
                if not same and dst.exists() and not built.exists():dst.rename(built)
                if oldmap.exists() and not dst.exists():oldmap.rename(dst)
                for item in reversed(retired):
                    if not item.exists():(backup/item.name).rename(item)
                raise
            if backup.exists():print('已备份旧文件到 '+str(backup.relative_to(folder)))
        aux=ext/'DefenseRead.dll'
        ownpath(folder,aux)
        if aux.exists() and checksum(aux)==checksum(kit/aux.name):aux.unlink()
        print('地图和选牌插件已就绪。开房前请四人核对地图版本码与选牌插件码。')
if __name__=='__main__':
    try: main()
    except Exception as e:
        print('操作未完成。'+str(e))
        sys.exit(1)
