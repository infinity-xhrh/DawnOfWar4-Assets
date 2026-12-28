"""Offline integration test for a release. Windows x64 / Python 3.11+.
Never writes to the reference installation and never starts the game.
The test sandbox must not exist. Test copies contain local game files: never distribute it.
"""
import argparse, hashlib, json, os, shutil, subprocess
from pathlib import Path
def need(ok,reason):
    if not ok:raise RuntimeError(reason)
def win_path(p):
    n=str(p.absolute())
    if n.startswith('\\\\?\\'):return p
    return Path('\\\\?\\UNC\\'+n[2:] if n.startswith('\\\\') else '\\\\?\\'+n)
def sha(p):
    with win_path(p).open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
def snap(p):
    return {x.relative_to(p).as_posix():sha(x) for x in p.rglob('*') if x.is_file()}
def case(name,command,rc,status,*options,target=None,app=None):
    argv=[str(app or exe),command,'--json']
    if command!='inspect':argv+=['--game',str(target or game)]
    proc=subprocess.run(argv+list(map(str,options)),capture_output=True,timeout=220)
    try:r=json.loads(proc.stdout.decode('utf-8-sig'))
    except Exception:raise RuntimeError((name,proc.returncode,proc.stdout[:400],proc.stderr[:400]))
    need((proc.returncode,r['exitCode'],r['status'])==(rc,rc,status),(name,proc.returncode,r))
    need(r['ready']==(status=='verified'),(name,'incorrect ready flag'))
    print('PASS',name,proc.returncode,r['status'],flush=True)
    results.append(dict(test=name,status=status,exitCode=rc));return r
def copy(src,dst):
    src,dst=win_path(src),win_path(dst)
    dst.parent.mkdir(parents=True,exist_ok=True)
    need(not dst.exists(),dst)
    shutil.copyfile(src,dst)
def first_run():
    # These are local, previously generated files, not a claim that this test started Unity.
    for folder in ('BepInEx/interop','BepInEx/dumps/CustomMaps/built/HiveCity_Manufactorum_Custom_Labyrinth_8P'):
        for f in (gen/folder).iterdir():
            if f.is_file() and f.suffix in ('.dll','.db','.txt','.json'):copy(f,game/folder/f.name)
    for f in (gen/'BepInEx/unity-libs').glob('*.dll'):copy(f,game/'BepInEx/unity-libs'/f.name)
def main():
    need(not sandbox.exists() and not sandbox.is_relative_to(ref) and not sandbox.is_relative_to(a.package.resolve()),'Choose a new sandbox outside the game and release')
    need((ref/'DawnOfWar4.exe').is_file() and (ref.parent/'version.txt').is_file(),'Use inner game directory')
    need(exe.is_file() and a.library.is_file(),'Package or library missing')
    game.mkdir(exist_ok=False,parents=True)
    for n in ['DawnOfWar4.exe','GameAssembly.dll']:copy(ref/n,game/n)
    copy(ref.parent/'version.txt',game.parent/'version.txt')
    version=game.parent/'version.txt'; original=version.read_bytes()
    (game/'untouched.keep').write_text('sandbox sentinel',encoding='utf-8')
    blank=snap(game)
    case('inspect','inspect',0,'package_valid')
    case('locate-exe','plan',0,'planned',target=game/'DawnOfWar4.exe')
    case('locate-parent','plan',0,'planned',target=game.parent)
    case('no-other-install-fallback','plan',13,'game_not_unique',target=sandbox/'does-not-exist')
    case('invalid-peer','verify',2,'usage','--peer','wrong')
    version.write_bytes(original+b'changed')
    case('unsupported-build','install',14,'wrong_game')
    version.write_bytes(original)
    case('bad-unity-zip','install',16,'library_invalid','--library',version)
    bad=sandbox/'bad-package';copy(exe,bad/exe.name)
    (bad/'manifest.json').write_text('{}',encoding='utf8')
    case('no-config','inspect',15,'package_invalid',app=bad/exe.name)
    copy(exe.parent/'Coop.exe.config',bad/'Coop.exe.config')
    case('bad-manifest','inspect',15,'package_invalid',app=bad/exe.name)
    need(snap(game)==blank,'Unexpected writes before installation')
    args=['--library',a.library] if not a.online else []
    done=case('fresh-install','install',10,'needs_game_start',*args)
    need(done.get('installed') and not done['requiresReplace'],'Invalid installation outcome')
    inventory=json.loads((exe.parent/'manifest.json').read_text('utf-8-sig'))
    for k,h in inventory['files'].items():need(sha(game/k)==h,k)
    code=inventory['expectedCode'];need(len(code)==64 and len(inventory['maps'])==11,'Wrong profile')
    case('before-first-start','verify',10,'needs_game_start')
    case('repeat-does-not-reset','install',10,'needs_game_start')
    first_run()
    ready=case('first-run-fixture','verify',0,'verified','--peer',code.lower())
    need(ready['code']==code and ready['mapsPassed']==11 and ready.get('peerMatch') is True,'Invalid reference result')
    case('wrong-peer','verify',18,'peer_mismatch','--peer','0'*64)
    case('already-installed','install',0,'verified')
    need(inventory['channel']=='candidate' and len(inventory['versions'])==19,'candidate inventory')
    # Test a missing/modified assembly from each of the changed families.
    for unit in ('HuaCoop','TrinityGuard','ImperialPaladin','Solaria','Kommandos','Tankbustas','MadDread'):
        dll=game/'BepInEx/plugins'/unit/(unit+'.dll')
        oldbin=dll.read_bytes()
        dll.write_bytes(oldbin[:-1]+bytes([oldbin[-1]^1]))
        case('modified-'+unit,'verify',17,'profile_mismatch')
        dll.write_bytes(oldbin)
    logs=game/'BepInEx/dumps/HuaCoop'
    logs.mkdir(parents=True,exist_ok=True)
    (logs/'Hua-mock.tsv').write_text('local diagnostic fixture',encoding='utf8')
    case('diagnostic-not-in-code','verify',0,'verified','--peer',code)

    case('stale-rollback','rollback',19,'backup_mismatch','--backup','not-current')
    check=game/'BepInEx/plugins/F2SelectAll/F2SelectAll.dll'
    saved=check.read_bytes();check.write_bytes(saved+b'x')
    case('modified-f2','verify',17,'profile_mismatch')
    check.write_bytes(saved)
    mp=game/'BepInEx/plugins/DoW4CustomMaps/maps/Highlands_PrismSite_Custom_Trinity/meta.json'
    hidden=sandbox/'missing-map';mp.rename(hidden)
    case('missing-map','verify',17,'profile_mismatch')
    hidden.rename(mp)
    rogue=game/'BepInEx/plugins/old.dll';rogue.write_bytes(b'not a plugin')
    case('extra-plugin','verify',17,'profile_mismatch')
    rogue.rename(sandbox/'inactive.bin')
    maps=game/'BepInEx/config/narfman0.dow4.custommaps.cfg'
    raw=maps.read_bytes()
    need(raw==b'[General]\r\nLocalizeHook = true\r\nDiagnostics = true\r\n','unexpected installed map defaults')
    maps.write_bytes(b'## BepInEx config\r\n[General]\r\n# Default value: true\r\nLocalizeHook = true\r\n\r\n# Default value: false\r\nDiagnostics = true\r\n')
    case('map-config-after-boot','verify',0,'verified')
    for tag,body in [('no-dumps',raw.replace(b'Diagnostics = true',b'Diagnostics = false')),
                     ('no-localization',raw.replace(b'LocalizeHook = true',b'LocalizeHook = false')),
                     ('duplicate',raw+b'Diagnostics = true\r\n'),
                     ('section',raw.replace(b'[General]',b'[Other]')),
                     ('missing-key',raw.replace(b'Diagnostics = true',b'# Diagnostics = true'))]:
        maps.write_bytes(body)
        case('map-config-'+tag,'verify',17,'profile_mismatch')
    maps.rename(sandbox/'maps.cfg.bak')
    case('map-config-absent','verify',17,'profile_mismatch')
    maps.write_bytes(raw)
    cfg=game/'BepInEx/config/BepInEx.cfg';saved=cfg.read_bytes()
    cfg.write_bytes(saved.replace(b'https://unity.bepinex.dev/libraries/{VERSION}.zip',b''))
    case('missing-unity-source','verify',17,'profile_mismatch')
    cfg.write_bytes(saved)
    case('rollback-clean','rollback',0,'rolled_back','--backup',done['backupId'])
    need(snap(game)==blank,'Rollback did not restore the clean game')
    case('no-duplicate-rollback','rollback',19,'no_backup')
    for k in ['BepInEx/plugins/old/old.dll','BepInEx/config/player.cfg','BepInEx/core/BepInEx.Unity.IL2CPP.dll','dotnet/old.txt','winhttp.dll','doorstop_config.ini','.doorstop_version']:
        d=game/k;d.parent.mkdir(exist_ok=True,parents=True);d.write_bytes(('test fixture '+k).encode())
    old=snap(game)
    need(case('plan-replace','plan',0,'planned')['requiresReplace'],'Existing loader was not identified')
    case('reject-no-confirmation','install',11,'replace_confirmation')
    need(snap(game)==old,'Unexpected write without --replace')
    next_install=case('replace','install',10,'needs_game_start','--library',a.library,'--replace')
    need(not (game/'BepInEx/plugins/old').exists(),'Previous plug-ins leaked into the new install')
    case('rollback-existing','rollback',0,'rolled_back','--backup',next_install['backupId'])
    need(snap(game)==old,'Restoration changed a previous file')
    need(version.read_bytes()==original and (game/'untouched.keep').is_file(),'Original files changed')
    print('PASS',len(results),'cases and byte-for-byte rollback',flush=True)
    (sandbox/'results.json').write_text(json.dumps({'version':inventory['version'],'code':code,'tests':results,'existingRestored':True,'cleanRestored':True,'actualGameLaunch':False,'firstRun':'local fixture'},ensure_ascii=False,indent=2)+'\n',encoding='utf8')
if __name__=='__main__':
    cli=argparse.ArgumentParser()
    for key in ['package','reference','sandbox','library']:cli.add_argument('--'+key,type=Path,required=True)
    cli.add_argument('--generated',type=Path)
    cli.add_argument('--online',action='store_true')
    a=cli.parse_args();ref=a.reference.resolve();exe=a.package.resolve()/'Coop.exe';gen=(a.generated or ref).resolve()
    sandbox=a.sandbox.resolve();game=sandbox/'中文 Steam Library'/'DawnOfWar4'/'DawnOfWar4'
    results=[]
    main()
