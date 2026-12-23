from pathlib import Path
import hashlib, json, shutil, zipfile
here=Path(__file__).resolve().parent
base=here.parents[1]
game=base/'DawnOfWar4'
bep=game/'BepInEx'
plugins=bep/'plugins'
maps=plugins/'DoW4CustomMaps'
src=base/'_work/coopfix/source'
dest=base/'_exports/Friends-Units-2.1.0'
dest.mkdir(exist_ok=True)
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def code(files):return hashlib.sha256(''.join(f['sha256'] for f in files).encode('ascii')).hexdigest()[:16].upper()
def file(p):
    rel=p.relative_to(game).as_posix() if game in p.parents else '../'+p.relative_to(base).as_posix()
    return dict(path=rel,sha256=digest(p))
def copy(p,q):
    q.parent.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(p,q)
    assert digest(p)==digest(q)
def load(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def text(p,s):p.write_bytes((s.strip().replace('\r\n','\n')+'\n').replace('\n','\r\n').encode('utf-8-sig'))
required=[]
# Keep both unchanged, previously installed 2.0.3 vehicle modules and assets.
files={
 'UnitFoundry':['UnitFoundry.dll','Morkanaut.mrk','Morkanaut.lod'],
 'MekGunz':['MekGunz.dll','Enamel.tex','Runts.mesh'],
 'CoopGateCompat':['CoopGateCompat.dll'],
 'KillaKans':['KillaKans.dll','Kans.mesh','steel.bin','bust.png','portrait.png'],
 'Solemnace':['Trazyn.dll','Solemnace.mesh','bust.png','portrait.png']}
for mod,items in files.items():
    for item in items:
        live=plugins/mod/item
        source=live
        if mod=='CoopGateCompat':source=src/mod/'bin/Release/net6.0'/item
        if mod=='KillaKans':source=base/mod/'release'/mod/item
        if mod=='Solemnace':source=base/'Trazyn'/('bin/Release/net6.0' if item.endswith('.dll') else '')/item
        if mod in ('UnitFoundry','MekGunz') or not item.endswith('.dll'):
            assert digest(source)==digest(here/'before-20261223-112849/plugins'/mod/item),item
        if mod=='KillaKans' and item.endswith('.dll'):
            assert digest(source)==digest(base/mod/'bin/Release/net6.0'/item)
        if mod=='Solemnace':copy(source,base/'Trazyn/release/Solemnace'/item)
        path=live.relative_to(game).as_posix()
        required.append(dict(path=path,sha256=digest(source)))
        copy(source,dest/path)
assert len(required)==16
dep=load(base/'OathGuard/data/manifest.json')
assert dep['build']==(base/'version.txt').read_text().splitlines()[0]
required.append(file(base/'version.txt'))
for rel,h in sorted(dep['runtime'].items()):
    assert digest(game/rel)==h.lower(),rel
    required.append(file(game/rel))
custom=file(maps/'DoW4CustomMaps.dll')
assert dep['files']['custom'].lower()==custom['sha256']
reference=[]
for d in sorted((maps/'maps').glob('*_Custom_*'))+[bep/'dumps/CustomMaps/built/HiveCity_Manufactorum_Custom_Labyrinth_8P']:
    key=d.name
    assert '"'+key+'"' in (src/'CoopGateCompat/Policy.cs').read_text()
    scene=load(d/'scenario.json')
    assert scene['Identifier']==load(d/'battlefield.json')['Identifier']==load(d/'battleplan.json')['Identifier']==key
    assert scene['ScenarioType']==11
    assert 'unit_nec_chronomancuniq_default' in scene['FactionsAvailableHeroes']['Necron']
    art=[file(p) for p in sorted(d.rglob('*.json'))]
    output=[]
    oath='Oath20' in key
    if 'Labyrinth' in key:
        title='钢铁迷宫 Labyrinth of Steel 4v4'
        output=art
        art=[file(maps/'recipes'/(key+'.json'))]
    else:
        title=load(d/'meta.json')['title']
    if oath:
        assert {f['sha256'] for f in art}=={h.lower() for h in dep['outputs']}
        oathFile=file(plugins/'OathGuard/OathGuard.dll')
        assert dep['files']['plugin'].lower()==oathFile['sha256']
        art.append(oathFile)
    art.append(custom)
    reference.append(dict(id=key,title=title,files=art,output=output,code=code(art+output),oath=oath))
assert len(reference)==9
checks=dict(release='2.1.0',code=code(required),required=required,maps=reference)
text(dest/'checks.json',json.dumps(checks,ensure_ascii=False,indent=2))
copy(here/'Check.exe',dest/'联机核对.exe')
text(dest/'安装与联机.txt',(here/'安装与联机.txt').read_text(encoding='utf-8-sig').replace('{CODE}',checks['code']))
entries=sorted(p for p in dest.rglob('*') if p.is_file() and p.name!='SHA256SUMS.txt')
assert len(entries)==19 and sum(p.suffix=='.dll' for p in entries)==5
sums=dest/'SHA256SUMS.txt'
sums.write_text('\n'.join(digest(p)+'  '+p.relative_to(dest).as_posix() for p in entries)+'\n',encoding='utf-8')
archive=dest.with_suffix('.0.zip')
with zipfile.ZipFile(archive,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    for p in entries+[sums]:z.write(p,p.relative_to(dest).as_posix())
with zipfile.ZipFile(archive) as z:
    assert len(z.namelist())==len(set(z.namelist()))==20 and z.testzip() is None
    for p in entries+[sums]:
        assert hashlib.sha256(z.read(p.relative_to(dest).as_posix())).hexdigest()==digest(p)
print('PASS 16 unit files,',len(required),'required, 9 maps with Necron heroes, code',checks['code'])
print(archive,archive.stat().st_size,digest(archive))
