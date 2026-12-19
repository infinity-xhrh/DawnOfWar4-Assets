"""Compile to a fresh output directory. Requires Roslyn, .NET 6 reference
assemblies, .NET runtime and the matching local BepInEx-generated interop."""
from pathlib import Path
import argparse, hashlib, subprocess, tempfile
def main():
    p=argparse.ArgumentParser()
    for name in ('compiler','ref','bep','out'):
        p.add_argument('--'+name,required=True,type=Path)
    p.add_argument("--rehearsal",action="store_true")
    a=p.parse_args()
    here=Path(__file__).resolve().parent
    if not a.compiler.is_file():p.error('Specify the Roslyn csc.dll path.')
    out=a.out.resolve()
    if out.is_relative_to(a.bep.resolve()) or out==here.parent:p.error('Use a separate build output directory.')
    out.mkdir(parents=True,exist_ok=True)
    options=dict(src=here.as_posix(),bep=a.bep.resolve().as_posix(),
                 ref=a.ref.resolve().as_posix(),out=out.as_posix())
    command=(here/'OathGuard.rsp.in').read_text(encoding='utf8').format(**options)
    if a.rehearsal:command+='\n-define:OATH_TEST\n'
    with tempfile.TemporaryDirectory() as td:
        rsp=Path(td)/'local.rsp'
        rsp.write_text(command,encoding='utf-8-sig')
        subprocess.run(['dotnet','--roll-forward','Major',str(a.compiler),'@'+str(rsp)],check=True)
    result=out/'OathGuard.dll'
    print(result.name,hashlib.sha256(result.read_bytes()).hexdigest())
if __name__=='__main__':main()
