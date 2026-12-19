"""Check the shipped table against the HUD and run portable simulation tests.
Needs Roslyn, .NET runtime and .NET 6 reference assemblies. No Steam launch.
No writes to the game directory. Runs in a fresh temporary directory.
"""
import argparse, subprocess, json, tempfile, re, sys
from pathlib import Path
ROOT = Path(__file__).resolve().parent
sys.path.insert(0,str(ROOT/'kit'))
import cards, rewards

def card_check():
    text=(ROOT/'DraftCards.cs').read_text(encoding='utf-8-sig')
    rows=[json.loads('['+args+']') for args in re.findall(r'new Card\((.*)\),',text)]
    expected=[[c.key,c.school,c.mode,c.rank,c.first,c.weight,c.name,c.effect,c.text,c.last] for c in cards.CARDS]
    expected.extend([['U'+k,2,'U',2,1,0,name,'增援 1 队 · 仅限本人','一次征调，跨越漫长的亚空间。',19] for k,(name,stem) in rewards.UNITS.items()])
    if rows!=expected:
        raise ValueError('地图卡表与客户端名称、数值、描述或保存顺序不一致。')
    if len(rows)>=100:raise ValueError('卡表超出此版本的保存范围。')
    print('地图与客户端卡表相符，共',len(rows),'项，含备用援军。',flush=True)

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--compiler',required=True,type=Path)
    parser.add_argument('--ref',required=True,type=Path)
    parser.add_argument('--games',default=7200,type=int)
    options=parser.parse_args()
    if not options.compiler.is_file() or not (options.ref/'mscorlib.dll').is_file():parser.error('请检查 --compiler 和 --ref。')
    if options.games<500:parser.error('抽样局数过少。')
    card_check()
    refs=sorted(options.ref.resolve().glob('*.dll'))
    flags=['-nologo','-nostdlib+','-target:exe','-nullable:enable','-langversion:10','-optimize+','-deterministic+']
    flags+=['-reference:"'+p.as_posix()+'"' for p in refs]
    dotnet=['dotnet','--roll-forward','Major']
    suites={
        'DraftChecks':['Drift','DraftCards','DraftLogic','OathLedger','tests/DraftChecks'],
        'VisualChecks':['Drift','Projection','DraftCards','PlateauArt','DraftLogic','DraftPlugin','DraftHud','OathLedger','tests/OfflineHost','tests/VisualChecks']
    }
    with tempfile.TemporaryDirectory(prefix='ogchecks_') as d:
        out=Path(d)
        for target,files in suites.items():
            args=flags+['"'+(ROOT/(name+'.cs')).as_posix()+'"' for name in files]
            if target=='VisualChecks':
                for name in ('Reliquary.png','Mote.png'):
                    args.append('-resource:"'+(ROOT/'Art'/name).as_posix()+'",Oathguard.'+name)
            dll=out/(target+'.dll')
            args.append('-out:"'+dll.as_posix()+'"')
            rsp=out/(target+'.rsp')
            rsp.write_text('\n'.join(args),encoding='utf-8-sig')
            dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':'6.0.0'}}}),encoding='utf-8')
            subprocess.run(dotnet+[str(options.compiler.resolve()),'@'+str(rsp)],check=True,cwd=d)
            subprocess.run(dotnet+[str(dll),str(options.games) if target=='DraftChecks' else d],check=True,cwd=d)
if __name__=='__main__':main()
