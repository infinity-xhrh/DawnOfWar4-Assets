"""Build a pinned Windows co-op release. Python 3.11+, .NET Framework 4.8, Roslyn.
Use pinned inputs and seven matching locally compiled candidate DLLs. No Steam writes.
"""
import argparse,base64,concurrent.futures,hashlib,io,json,os,re,struct,subprocess,urllib.request,zipfile,zlib
from pathlib import Path, PurePosixPath

D=Path(__file__).resolve().parent
R=D.parent
lock=json.loads((D/'sources.lock.json').read_text('utf8'))
VERSION=lock['version']
TAG='coop-v'+VERSION
SLUG='DoW4-Coop-v'+VERSION+'-win-x64'
S=R
HUA=R.parents[2]/'plugins'/'HuaCoop'
P='BepInEx/plugins/'
M=P+'DoW4CustomMaps/'
def require(cond,problem):
    if not cond:raise ValueError(str(problem))
def filehash(data):return hashlib.sha256(data).hexdigest()
def digest(path):
    with path.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
def js(x):return (json.dumps(x,indent=2,ensure_ascii=False)+'\n').encode()
def valid(name):
    require(name and name==PurePosixPath(name).as_posix() and not name.startswith('/') and '..' not in name and ':' not in name and '\\' not in name,name)
    return name
def take(name):
    meta=lock['inputs'][name]; f=args.cache/valid(name)
    if f.exists():
        require(f.is_file() and f.stat().st_size==meta['size'] and digest(f)==meta['sha256'],f)
        return
    require(args.fetch,'Missing input. Use --fetch or supply '+str(f))
    require(meta['url'].startswith(('https://raw.githubusercontent.com/','https://github.com/')),meta['url'])
    f.parent.mkdir(exist_ok=True,parents=True)
    with urllib.request.urlopen(meta['url'],timeout=120) as stream:
        b=stream.read(meta['size']+1)
    require(len(b)==meta['size'] and filehash(b)==meta['sha256'],f)
    with f.open('xb') as out:out.write(b)
def read(k):
    require(k in lock['inputs'],k)
    b=(args.cache/k).read_bytes()
    require(filehash(b)==lock['inputs'][k]['sha256'],k)
    return b
def entry(z,key,b,compress=True):
    e=zipfile.ZipInfo(valid(key),(2026,12,28,0,0,0))
    e.create_system=0;e.external_attr=32
    z.writestr(e,b,zipfile.ZIP_DEFLATED if compress else zipfile.ZIP_STORED,6)
def write(name,b):
    f=top/name;f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes(b)
def cmd(mode):
    return ('@echo off\r\nsetlocal\r\n"%~dp0Coop.exe" '+mode+' --interactive\r\nset "RC=%ERRORLEVEL%"\r\npause\r\nexit /b %RC%\r\n').encode('ascii')
def reconstruct(base,data):
    stream=io.BytesIO(zlib.decompress(base64.b64decode(data['commands'],validate=True),-15));b=bytearray()
    while x:=stream.read(4):
        length=struct.unpack('<i',x)[0]
        require(length!=0 and len(b)+abs(length)<=data['size'],'invalid map delta size')
        if length<0:b+=stream.read(-length)
        else:
            start=struct.unpack('<i',stream.read(4))[0]
            require(0<=start<=len(base)-length,'invalid map delta range')
            b+=base[start:start+length]
    require(len(b)==data['size'] and filehash(b)==data['sha256'],data['name'])
    return bytes(b)
def compiler():
    csc=args.csc
    if not csc:
        sdks=subprocess.check_output(['dotnet','--list-sdks'],text=True).strip().splitlines()
        require(sdks,'Provide --csc PATH to Roslyn csc.dll')
        ver,folder=sdks[-1].split(' [',1)
        csc=Path(folder.rstrip(']'))/ver/'Roslyn/bincore/csc.dll'
    require(csc.is_file(),csc)
    return csc
def build_diagnostics():
    framework=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
    dest=top/'tools/Compare.exe'
    command=['dotnet',str(compiler()),'-noconfig','-nologo','-nostdlib+','-codepage:65001','-debug-','-optimize+','-deterministic+','-target:exe','-platform:x64','-out:'+str(dest)]
    for name in ('mscorlib','System','System.Core','System.Web.Extensions'):
        command.append('-reference:'+str(framework/(name+'.dll')))
    subprocess.run(command+[str(HUA/'tools/Compare.cs')],check=True)
    write('tools/Compare.exe.config',(D/'Coop.exe.config').read_bytes())
def overlay(payload):
    versions=lock['compiled']
    require(set(versions)=={'ImperialPaladin','Solaria','Kommandos','MadDread','Tankbustas','HuaCoop','TrinityGuard'},'Unexpected overlay')
    target=set()
    for name,meta in sorted(versions.items()):
        src=args.compiled/(name+'.dll')
        require(src.stat().st_size==meta['size'] and digest(src)==meta['sha256'],'Unpinned build '+name)
        path=P+name+'/'+name+'.dll'
        require((path in payload)==(name!='HuaCoop'),path)
        payload[path]=src.read_bytes()
        target.add(path)
    return target
def compile_helper(manifest):
    framework=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319'
    csc=compiler()
    identity=args.out/'ReleasePin.cs'
    identity.write_text('internal static class ReleasePin { public const string Version="'+VERSION+'", Hash="'+filehash(manifest)+'"; }\n',encoding='utf8')
    command=['dotnet',str(csc),'-noconfig','-nologo','-nostdlib+','-optimize+','-deterministic+','-debug-','-target:exe','-platform:x64','-codepage:65001','-out:'+str(top/'Coop.exe')]
    for name in ('mscorlib','System','System.Core','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem'):
        command.append('-reference:'+str(framework/(name+'.dll')))
    command.extend([str(D/'Coop.cs'),str(identity)])
    subprocess.run(command,check=True)
def build():
    require(re.fullmatch(r'\d+\.\d+\.\d+-rc\.[1-9]\d*',VERSION) and lock['channel']=='candidate',VERSION)
    require(len(lock['inputs'])==104,'Unexpected source count')
    with concurrent.futures.ThreadPoolExecutor(5) as ex:list(ex.map(take,lock['inputs']))
    top.mkdir(parents=True,exist_ok=False)
    payload={}
    b1=json.loads(read('b1/checks.json').decode('utf-8-sig'))
    require(b1['version']=='2026.12.28-B1' and len(b1['maps'])==11,'Unexpected B1 profile')
    for k in lock['inputs']:
        if k.startswith('b1/'+P):payload[k[3:]]=read(k)
        elif k.startswith('maps/'):payload[M+k[5:]]=read(k)
        elif k.startswith('perf/'):payload[P+'CoopKit/'+k[5:]]=read(k)
        elif k.startswith('f2/'):payload[P+'F2SelectAll/'+k[3:]]=read(k)
    with zipfile.ZipFile(io.BytesIO(read('published/TrinityGuard-5.1.1-Coop.zip'))) as tr:
        prefix='TrinityGuard/data/'
        payload[P+'TrinityGuard/TrinityGuard.dll']=tr.read(prefix+'TrinityGuard.dll')
        for k in tr.namelist():
            if k.startswith('TrinityGuard/licenses/') and not k.endswith('/'):write(valid(k[len('TrinityGuard/'):]),tr.read(k))
        with zipfile.ZipFile(io.BytesIO(tr.read(prefix+'runtime.zip'))) as z:
            for path in z.namelist():
                if path.endswith('/'):continue
                require(path.startswith(('BepInEx/core/','dotnet/')) or path in ('winhttp.dll','doorstop_config.ini','.doorstop_version','changelog.txt'),path)
                if path!='changelog.txt':payload[path]=z.read(path)
        payload['BepInEx/core/LibCpp2IL.dll']=tr.read(prefix+'LibCpp2IL.dll')
    with zipfile.ZipFile(io.BytesIO(read('published/OathGuard-4.0.4-Coop.zip'))) as z:payload[P+'OathGuard/OathGuard.dll']=z.read('OathGuard/data/OathGuard.dll')
    with zipfile.ZipFile(io.BytesIO(read('published/PrimarchAtelier-1.3.0.zip'))) as z:payload[P+'PrimarchAtelier/PrimarchAtelier.dll']=z.read('PrimarchTrial/PrimarchAtelier.dll')
    # CustomMaps 0.2.0 only writes the four verification inputs when Diagnostics is on.
    payload['BepInEx/config/narfman0.dow4.custommaps.cfg']=b'[General]\r\nLocalizeHook = true\r\nDiagnostics = true\r\n'
    payload['BepInEx/config/BepInEx.cfg']=b'[Logging]\r\nUnityLogListening = false\r\n\r\n[Logging.Console]\r\nEnabled = false\r\n\r\n[IL2CPP]\r\nUnityBaseLibrariesSource = https://unity.bepinex.dev/libraries/{VERSION}.zip\r\nScanMethodRefs = false\r\nPreloadIL2CPPInteropAssemblies = false\r\nUpdateInteropAssemblies = true\r\n'
    recipe=(D/'map-recipes.json').read_bytes()
    require(filehash(recipe)==lock['mapRecipesSha256'],'Map recipes changed')
    recipes=json.loads(recipe)
    base=b''.join(payload[M+k] for k in recipes['base'])
    require(filehash(base)==recipes['baseSha256'],'Oath20 preset changed')
    outfiles={item['name']:reconstruct(base,item) for item in recipes['maps']}
    require(not set(outfiles)&set(payload) and len(outfiles)==10,'Map layout conflict')
    changed=overlay(payload)
    complete={**payload,**outfiles}
    trinity='Highlands_PrismSite_Custom_Trinity'
    changed.update(M+'maps/'+trinity+'/'+n for n in ('meta.json','battleplan.json'))
    b1['version']='2026.12.28-B1+hua.rc2'
    for m in b1['modules']:
        if m['assembly'] in lock['compiled']:
            meta=lock['compiled'][m['assembly']]
            m.update(version=meta['version'],sha256=meta['sha256'].upper())
    for m in b1['maps']:
        if m['id']==trinity:m['title']='誓约高原 · 三原体围城 · 突变'
    for file in b1['required']+[f for m in b1['maps'] for f in m['files']]:
        n=file['path'].replace(chr(92),'/')
        if n in changed:file['sha256']=filehash(complete[n])
    require(len({n.lower() for n in complete})==len(complete),'Case collision')
    plugins={n:b for n,b in complete.items() if n.startswith(P)}
    require(len(plugins)==109 and sum(n.endswith('.dll') for n in plugins)==19,'Unexpected plugin inventory')
    require(not any(x in n for n in plugins for x in ('Defense4P20W','PlateauDraft','FourFront','OathSetup','.pdb','probe')), 'Archive content in runtime')
    values={}
    game={}
    maps=[]
    for f in b1['required']+[f for m in b1['maps'] for f in m['files']]:
        path=f['path'].replace('\\','/')
        value=f.get('identity') or f['sha256'].upper()
        if path in complete:require(filehash(complete[path]).upper()==value,path)
        elif path in ('DawnOfWar4.exe','GameAssembly.dll','../version.txt'):game[path]=value.lower()
        else:require(path.startswith(('BepInEx/interop/','BepInEx/dumps/CustomMaps/built/')),path)
        values[path.lower()]=value
    require(len(game)==3,'Game hashes missing')
    for n,b in plugins.items():
        if PurePosixPath(n).suffix.lower() in {'.dll','.mesh','.tex','.png','.lod','.mrk','.bin','.json','.bundle','.assetbundle','.cfg','.rgm','.rhka'}:
            values[n.lower()]=filehash(b).upper()
    code=filehash('\n'.join(k+'='+values[k] for k in sorted(values)).encode('utf8')).upper()
    for m in b1['maps']:maps.append({'id':m['id'],'title':m['title'],'generated':'recipes/' in m['source'].replace('\\','/')})
    write('Coop.exe.config',(D/'Coop.exe.config').read_bytes())
    write('tools/B1Check.exe.config',(D/'Coop.exe.config').read_bytes())
    write('data/map-recipes.json',recipe)
    write('tools/checks.json',js(b1))
    write('tools/B1Check.exe',read('b1/联机核对.exe'))
    write('单位数值.md','> 下文仅记载原十单位 B1 变更。本候选包另含剑卫扩编与五种围城联军，详见《平衡与突变.md》。\n\n'.encode()+read('b1/数值对照.md'))
    for n in ('守城二十波.csv','强度变化.csv','平衡与突变.md'):write(n,(R/n).read_bytes())
    build_diagnostics()
    with zipfile.ZipFile(top/'data/payload.zip','x') as z:
        for k,b in sorted(payload.items()):entry(z,k,b)
    files={n:filehash(b) for n,b in sorted(complete.items())}
    extra={'CoopRender':'1.0.1','CoopVfx':'1.0.0','DoW4CustomMaps':'0.2.0','F2SelectAll':'1.0.0','PrimarchAtelier':'1.3.0','OathGuard':'4.0.4','TrinityGuard':'5.2.1','HuaCoop':'1.1.1'}
    versions={**{m['assembly']:m['version'] for m in b1['modules']},**extra}
    require(sorted(versions)==sorted(PurePosixPath(n).stem for n in plugins if n.endswith('.dll')),'Versions missing')
    package={k:digest(top/k) for k in ('Coop.exe.config','tools/B1Check.exe.config','data/payload.zip','data/map-recipes.json','tools/checks.json','tools/B1Check.exe','tools/Compare.exe','tools/Compare.exe.config')}
    require(len(values)==191 and len(files)==338,'Unexpected candidate profile')
    desc={'schema':1,'channel':'candidate','version':VERSION,'tag':TAG,'gameBuild':lock['game'],'platform':'Windows-x64','loader':'6.0.0-be.793+dbc82f0','unitPack':b1['version'],'source':lock['source'],'game':game,'unity':lock['unity'],'expectedCode':code,'codeEntries':len(values),'pluginFiles':len(plugins),'versions':dict(sorted(versions.items())),'maps':maps,'package':package,'files':files}
    print('Profile',len(plugins),len(versions),len(maps),'files',len(files),'B1',len(values),code,flush=True)
    manifest=js(desc)
    write('manifest.json',manifest)
    if args.payload_only:return
    compile_helper(manifest)
    write('04 同局失步对照.cmd',b'@echo off\r\nsetlocal\r\n"%~dp0tools\\Compare.exe" %*\r\nset "RC=%ERRORLEVEL%"\r\npause\r\nexit /b %RC%\r\n')
    for name,mode in [('01 安装或更新.cmd','install'),('02 联机核对.cmd','verify'),('03 回退到安装前.cmd','rollback')]:write(name,cmd(mode))
    for file,outfile in [('安装指南.md','00 请先阅读.txt'),('AI-INSTALL.md','AI-INSTALL.md')]:
        txt=(R/file).read_text('utf8')
        require(code in txt,'Wrong reference code in '+file)
        write(outfile,('\ufeff'+txt.replace('\n','\r\n')).encode('utf-8'))
    write('联机核对码.txt',(code+'\r\n').encode())
    entries={f.relative_to(top).as_posix():digest(f) for f in sorted(top.rglob('*')) if f.is_file()}
    write('CONTENTS.sha256',''.join(h+'  '+n+'\n' for n,h in sorted(entries.items())).encode())
    release=args.out/(SLUG+'.zip')
    with zipfile.ZipFile(release,'x') as z:
        for f in sorted(top.rglob('*')):
            if not f.is_file():continue
            n=f.relative_to(top).as_posix()
            entry(z,SLUG+'/'+n,f.read_bytes(),not n.endswith('.zip'))
    print('Archive',release.name,release.stat().st_size,digest(release))
if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--compiled',type=Path,required=True)
    parser.add_argument('--cache',type=Path,required=True)
    parser.add_argument('--out',type=Path,required=True)
    parser.add_argument('--csc',type=Path)
    parser.add_argument('--fetch',action='store_true')
    parser.add_argument('--payload-only',action='store_true')
    args=parser.parse_args()
    top=args.out/SLUG
    build()
