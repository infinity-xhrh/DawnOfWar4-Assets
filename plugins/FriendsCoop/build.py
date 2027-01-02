"""Offline builds only. Read game references, write exclusively to .build/."""
from pathlib import Path
import argparse, hashlib, json, os, shutil, subprocess, sys

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
OUT=HERE/'.build'
LOCK=json.loads((HERE/'build.json').read_text('utf-8-sig'))
DIST=ROOT/'联机专用/friends'/LOCK['version']
MAP=ROOT/'maps/Chaos30/map/Highlands_PrismSite_Custom_Chaos30'
SDK=Path(shutil.which('dotnet') or 'dotnet').resolve().parent
CSC=SDK/'sdk/9.0.304/Roslyn/bincore/csc.dll'
REF=SDK/'packs/Microsoft.NETCore.App.Ref/6.0.36/ref/net6.0'

def check(value,why):
    if not value:raise ValueError(why)
def read(p):return json.loads(p.read_text('utf-8-sig'))
def digest(p):
    with p.open('rb')as f:
        h=hashlib.sha256()
        while data:=f.read(4<<20):h.update(data)
        return h.hexdigest()
def source(rel):
    p=(ROOT/rel).resolve()
    check(p.is_relative_to(ROOT) and p.is_file(),rel)
    return p
def compile_module(name,paths,bep=None):
    check(name.isidentifier() and len(paths)==len(set(paths))>0,name)
    out=OUT/name
    out.mkdir(parents=True,exist_ok=True)
    check(out.resolve().is_relative_to(OUT.resolve()) and OUT.resolve()==OUT,'unsafe build location')
    dll=out/(name+'.dll')
    check(REF.is_dir() and CSC.is_file(),'Requires .NET SDK 9.0.304 and .NET 6.0.36 reference assemblies')
    files=sorted(REF.glob('*.dll'))
    args=['-nologo','-nostdlib+','-target:'+('library' if bep else 'exe'),'-optimize+',
          '-langversion:latest','-deterministic+','-utf8output','-warn:4',
          '-pathmap:"'+ROOT.as_posix()+'=src"','-out:"'+dll.as_posix()+'"']
    if name in ('RuleReplay','DraftChecks'):args.append('-nullable:enable')
    if name=='VisualChecks':args.append('-nullable:annotations')
    if bep:
        for ref in ['BepInEx.Core','BepInEx.Unity.IL2CPP','0Harmony','Il2CppInterop.Runtime','Il2CppInterop.Common','SemanticVersioning']:
            files.append(bep/'core'/(ref+'.dll'))
        files+=sorted((bep/'interop').glob('*.dll'))
        symbol={'ImperialPaladin':'PALADIN','Trazyn':'SOLEMNACE','Bloodthirster':'BLOODTHIRSTER'}.get(name)
        if symbol:args.append('-define:'+symbol)
        if name=='CoopGateCompat':
            files+=[OUT/n/(n+'.dll') for n in ('MekGunz','KillaKans','Trazyn','UnitFoundry')]
        if name=='ChaosGuard':
            args+=['-nullable:enable']
            for alias,asset in LOCK['resources'].items():
                p=source(asset['file'])
                check(digest(p)==asset['sha256'],alias)
                args.append('-resource:"'+p.as_posix()+'",'+alias)
        elif paths[0].startswith('maps/Chaos30/'):args.append('-unsafe+')
    for f in files:
        check(f.is_file(),f)
        args.append('-reference:"'+f.as_posix()+'"')
    args+=['"'+source(rel).as_posix()+'"' for rel in paths]
    rsp=out/'build.rsp'
    rsp.write_text('\n'.join(args)+'\n',encoding='utf-8-sig')
    subprocess.run(['dotnet','--roll-forward','Major',str(CSC),'@'+str(rsp)],cwd=out,check=True)
    if not bep:
        cfg={'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.0'}}}
        dll.with_suffix('.runtimeconfig.json').write_text(json.dumps(cfg),encoding='utf8')
    print('OK',name,len(paths),'source files',flush=True)
    return dll
def tests():
    for name,files in LOCK['tests'].items():
        exe=compile_module(name,files)
        args={'RuleReplay':[str(MAP/'battleplan.json')],'DraftChecks':['10000']}.get(name,[])
        subprocess.run(['dotnet','--roll-forward','Major',str(exe),*args],check=True,cwd=exe.parent)
def modules(game):
    root=game.resolve()
    m=read(DIST/'manifest.json')
    check(m['version']==LOCK['version'] and m['gameBuild']==LOCK['gameBuild'],'target changed')
    for k,h in m['game'].items():check(digest(root/k)==h,'game mismatch '+k)
    check(len(LOCK['modules'])==18 and 'PhantomTitan' not in LOCK['modules'],'roster')
    bep=root/'BepInEx'
    check((bep/'interop/KingArt.BattleLib.Public.dll').exists(),'Start the game once with the matching loader')
    for name in sorted(LOCK['modules'],key=lambda k:(k=='CoopGateCompat',k)):
        row=LOCK['modules'][name]
        check(m['versions'][name]==row['version'] and m['files'][row['path']]==row['sha256'],'release input '+name)
        compile_module(name,row['sources'],bep)
    print('Built 18 development DLLs in .build. Use the original verified ZIP for private matches.')
def installer():
    framework=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
    dest=OUT/'installer'
    dest.mkdir(exist_ok=True,parents=True)
    src=HERE/'installer'
    check(digest(DIST/'manifest.json')==read(DIST/'release.json')['manifestSha256'],'manifest changed')
    cmd=['dotnet',str(CSC),'-noconfig','-nologo','-nostdlib+','-optimize+','-deterministic+','-debug-','-target:exe',
         '-platform:x64','-codepage:65001','-out:'+str(dest/'Coop.exe')]
    for name in ('mscorlib','System','System.Core','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem'):
        cmd.append('-reference:'+str(framework/(name+'.dll')))
    subprocess.run(cmd+[str(src/'Coop.cs'),str(src/'ReleasePin.cs')],check=True,cwd=dest)
    print('Installer compiled. SHA-256',digest(dest/'Coop.exe'))
def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--test',action='store_true')
    parser.add_argument('--game',type=Path,help='Directory containing DawnOfWar4.exe and BepInEx')
    parser.add_argument('--installer',action='store_true')
    opt=parser.parse_args()
    if not(opt.test or opt.game or opt.installer):parser.error('choose --test, --game DIR or --installer')
    if opt.test:tests()
    if opt.game:modules(opt.game)
    if opt.installer:installer()
if __name__=='__main__':main()
