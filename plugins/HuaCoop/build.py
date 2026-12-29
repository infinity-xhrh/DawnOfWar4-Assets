"""Build only the candidate assemblies in an isolated, non-game directory."""
from pathlib import Path
import argparse, hashlib, json, subprocess, os, re
from patches import VERSIONS,transform

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
B1 = ROOT/'plugins/Units-Balance-20261228/src'
TG = ROOT/'maps/TrinityGuard/source'
FLAGS = ['-nologo','-nostdlib+','-target:library','-langversion:latest','-optimize+',
         '-deterministic+','-parallel-','-utf8output','-debug-','-warn:4']
GLOBAL = '\n'.join('global using System'+s+';' for s in (
    '', '.Collections.Generic', '.IO', '.Linq', '.Net.Http', '.Threading', '.Threading.Tasks'))
def digest(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def sources(a,mod):
    tg=mod=='TrinityGuard'
    base=a.trinity if tg else a.units/mod
    include={} if mod=='HuaCoop' else {p.name:p for p in base.glob('*.cs')}
    if tg:
        include.pop('DraftChecks.cs',None)
        include.update({'Figures/'+p.name:p for p in (base/'Figures').glob('*.cs')})
    for p in (HERE/mod).rglob('*.cs'):
        include[p.relative_to(HERE/mod).as_posix()]=p
    if mod in ('Solaria','ImperialPaladin'):
        for key in ('Garage.cs','Motion.cs','Fleet.cs'):del include[key]
        include.update({'Shared/'+p.name:p for p in (HERE/'Knights').glob('*.cs')})
    if not include: raise FileNotFoundError(mod)
    return sorted(include.items())
def build(a,mod):
    temp=a.out/'generated'/mod
    temp.mkdir(parents=True,exist_ok=True)
    f=FLAGS.copy()
    if mod=='TrinityGuard':
        f+=['-define:OATH_CLIENT','-nullable:enable']
        for line in (a.trinity/'TrinityGuard.rsp.in').read_text(encoding='utf8').splitlines():
            if line.startswith('-resource:'):
                f.append(line.format(src=a.trinity.as_posix()))
    else:
        f+=['-nullable:disable']
    if mod=='ImperialPaladin':f+=['-define:PALADIN']
    versions=VERSIONS
    text=GLOBAL if mod!='TrinityGuard' else ''
    lines=sources(a,mod)
    for i,(name,src) in enumerate(lines):
        s=src.read_text(encoding='utf-8-sig')
        value=transform(mod,name,s)
        if value!=s:
            dst=temp/name
            dst.parent.mkdir(parents=True,exist_ok=True)
            dst.write_bytes(value.encode())
            lines[i]=(name,dst)
    hasvers=any('AssemblyVersion(' in p.read_text(encoding='utf-8-sig') for _,p in lines)
    if not hasvers:
        text+='\n[assembly:System.Reflection.AssemblyVersion("'+versions[mod]+'.0")]\n'
    build_id='2' if mod in ('TrinityGuard','HuaCoop') else '1'
    text+='\n[assembly:System.Reflection.AssemblyInformationalVersion("'+versions[mod]+'+coop.1.1.0.rc.'+build_id+'")]\n'
    meta=temp/'Release.cs'
    meta.write_bytes(text.encode())
    refs=sorted(a.ref.glob('*.dll'))+[a.core/name for name in
          ('0Harmony.dll','BepInEx.Core.dll','BepInEx.Unity.IL2CPP.dll','Il2CppInterop.Runtime.dll')]+sorted(a.interop.glob('*.dll'))
    f.extend('-reference:"'+r.as_posix()+'"' for r in refs)
    f.append('"'+meta.as_posix()+'"')
    f.extend('"'+p.as_posix()+'"' for k,p in lines)
    dll=a.out/(mod+'.dll')
    f.append('-out:"'+dll.as_posix()+'"')
    rsp=temp/'build.rsp'
    rsp.write_text('\n'.join(f),encoding='utf-8-sig')
    args=['dotnet','--roll-forward','Major',str(a.compiler),'-noconfig','@'+str(rsp)]
    subprocess.run(args,check=True,creationflags=getattr(subprocess,'BELOW_NORMAL_PRIORITY_CLASS',0))
    print('built',dll.name,versions[mod],digest(dll),flush=True)

def main():
    p=argparse.ArgumentParser()
    for name in ('ref','compiler','core','interop','out'):
        p.add_argument('--'+name,type=Path,required=True)
    p.add_argument('--units',type=Path,default=B1)
    p.add_argument('--trinity',type=Path,default=TG)
    p.add_argument('mods',nargs='*',default=list(VERSIONS))
    a=p.parse_args()
    for k,v in vars(a).items():
        if isinstance(v,Path):setattr(a,k,v.resolve())
    if a.out.is_relative_to(a.core.parent) or a.out.is_relative_to(a.interop) or (a.out/'DawnOfWar4.exe').exists():
        p.error('Choose an empty output folder outside the game.')
    for m in a.mods:
        if m not in VERSIONS:p.error(m)
        build(a,m)
if __name__=='__main__':main()
