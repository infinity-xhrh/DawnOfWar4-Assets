"""Run without starting Unity or loading the game assemblies."""
from pathlib import Path
import argparse,os,json,subprocess,tempfile,gzip,sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from build import HERE,GLOBAL,FLAGS,B1,TG
from guard import trinity
def run(args):
    subprocess.run(args,check=True,creationflags=getattr(subprocess,'BELOW_NORMAL_PRIORITY_CLASS',0))
def case(a,dir,name,sources,defines=(),args=()):
    target=dir/(name+'.dll')
    f=[s for s in FLAGS if not s.startswith('-target')]+['-target:exe','-nullable:enable' if name in ('Cards','Combat') else '-nullable:disable']
    f.extend('-define:'+s for s in defines)
    f.extend('-r:"'+s.as_posix()+'"' for s in sorted(a.ref.glob('*.dll')))
    f.extend('"'+s.as_posix()+'"' for s in sources)
    f+=['-out:"'+target.as_posix()+'"','"'+(dir/'Usings.cs').as_posix()+'"']
    rsp=dir/(name+'.rsp');rsp.write_text('\n'.join(f),encoding='utf-8-sig')
    run(['dotnet','--roll-forward','Major',a.compiler,'-noconfig','@'+str(rsp)])
    target.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0',
        'rollForward':'Major','framework':{'name':'Microsoft.NETCore.App','version':'6.0.0'}}}))
    run(['dotnet',target,*args])
def main():
    p=argparse.ArgumentParser()
    for name in ('ref','compiler'):
        p.add_argument('--'+name,type=Path,required=True)
    p.add_argument('--units',type=Path,default=B1.parent/'dist/BepInEx/plugins')
    p.add_argument('--trinity',type=Path,default=TG)
    p.add_argument('--games',type=int,default=7200)
    p.add_argument('group',nargs='*')
    a=p.parse_args()
    test=HERE/'tests'
    with tempfile.TemporaryDirectory() as root:
        d=Path(root)
        (d/'Usings.cs').write_text(GLOBAL)
        if not a.group or 'models' in a.group:
            case(a,d,'Models',[test/'Models.cs',test/'Viewport.cs']+[HERE/'HuaCoop'/n for n in ('Tier.cs','Lobby.cs','SeatViewport.cs','Bladeguard.cs','Reserves.cs')])
        if not a.group or 'knights' in a.group:
            for mod,stem,defs in [('ImperialPaladin','Paladin',['PALADIN']),('Solaria','Solaria',[])]:
                (d/(stem+'.mesh')).write_bytes(gzip.compress(b'broken header'))
                case(a,d,mod,[test/'Knights.cs',HERE/'Knights/KnightStream.cs'],defs,[a.units/mod,d])
        if not a.group or any(x in a.group for x in ('cards','combat')):
            core=[HERE/'TrinityGuard'/'PressureRules.cs']
            for name in ('Drift.cs','DraftCards.cs','DraftLogic.cs','OathLedger.cs','DraftChecks.cs'):
                out=d/name
                out.write_text(trinity(name,(a.trinity/name).read_text(encoding='utf-8-sig')),encoding='utf-8-sig')
                if name!='DraftChecks.cs':core.append(out)
            if not a.group or 'cards' in a.group:case(a,d,'Cards',core+[d/'DraftChecks.cs'],args=[str(a.games)])
            if not a.group or 'combat' in a.group:case(a,d,'Combat',core+[HERE/'TrinityGuard/PressureBattle.cs',test/'Combat.cs'])
if __name__=='__main__':main()
