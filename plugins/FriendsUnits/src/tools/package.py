from pathlib import Path
import hashlib, json, shutil, zipfile

here = Path(__file__).resolve().parent
base = here.parents[1]
game = base / 'DawnOfWar4'
bep = game / 'BepInEx'
plugins = bep / 'plugins'
maps = plugins / 'DoW4CustomMaps'
src = base / '_work/coopfix/source'
version = '2.2.0'
dest = base / '_exports' / ('Friends-Units-' + version)
if dest.exists():
    shutil.rmtree(dest)
dest.mkdir(parents=True)


def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def code(files):
    return hashlib.sha256(''.join(f['sha256'] for f in files).encode('ascii')).hexdigest()[:16].upper()


def file(p):
    p = p.resolve()
    if game.resolve() in p.parents:
        rel = p.relative_to(game.resolve()).as_posix()
    else:
        rel = '../' + p.relative_to(base.resolve()).as_posix()
    return dict(path=rel, sha256=digest(p))


def copy(p, q):
    q.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(p, q)
    assert digest(p) == digest(q)


def load(p):
    return json.loads(p.read_text(encoding='utf-8-sig'))


def text(p, s):
    p.write_bytes((s.strip().replace('\r\n', '\n') + '\n').replace('\n', '\r\n').encode('utf-8-sig'))


old = base / '_exports/Friends-Units-2.1.0'

# The five installed unit directories. Only CoopGateCompat.dll and Trazyn.dll
# changed for 2.2.0; the other files must stay byte-identical to 2.1.0.
required = []
files = {
    'UnitFoundry': ['UnitFoundry.dll', 'Morkanaut.mrk', 'Morkanaut.lod'],
    'MekGunz': ['MekGunz.dll', 'Enamel.tex', 'Runts.mesh'],
    'CoopGateCompat': ['CoopGateCompat.dll'],
    'KillaKans': ['KillaKans.dll', 'Kans.mesh', 'steel.bin', 'bust.png', 'portrait.png'],
    'Solemnace': ['Trazyn.dll', 'Solemnace.mesh', 'bust.png', 'portrait.png'],
}
for mod, items in files.items():
    for item in items:
        live = plugins / mod / item
        assert live.exists(), live
        if item.endswith('.dll'):
            if mod == 'CoopGateCompat':
                assert digest(live) == digest(src / 'CoopGateCompat/bin/Release/net6.0/CoopGateCompat.dll')
            if mod == 'Solemnace':
                assert digest(live) == digest(base / 'Trazyn/bin/Release/net6.0/Trazyn.dll')
            if mod == 'KillaKans':
                assert digest(live) == digest(base / 'KillaKans/bin/Release/net6.0/KillaKans.dll')
        if mod in ('UnitFoundry', 'MekGunz') or not item.endswith('.dll'):
            assert digest(live) == digest(old / 'BepInEx/plugins' / mod / item), item
        required.append(file(live))
        copy(live, dest / 'BepInEx/plugins' / mod / item)
assert len(required) == 16

dep = load(base / 'OathGuard/data/manifest.json')
assert dep['build'] == (base / 'version.txt').read_text().splitlines()[0]
required.append(file(base / 'version.txt'))
for rel, h in sorted(dep['runtime'].items()):
    assert digest(game / rel) == h.lower(), rel
    required.append(file(game / rel))

custom = file(maps / 'DoW4CustomMaps.dll')
assert dep['files']['custom'].lower() == custom['sha256']
reference = []


def add_rule_plugin(art, folder, name):
    dll = plugins / folder / (name + '.dll')
    assert dll.exists(), dll
    art.append(file(dll))


map_dirs = sorted(p for p in (maps / 'maps').glob('*_Custom_*'))
labyrinth = bep / 'dumps/CustomMaps/built/HiveCity_Manufactorum_Custom_Labyrinth_8P'
for d in map_dirs + [labyrinth]:
    key = d.name
    scene = load(d / 'scenario.json')
    assert scene['Identifier'] == load(d / 'battlefield.json')['Identifier'] == load(d / 'battleplan.json')['Identifier'] == key
    assert scene['ScenarioType'] == 11
    assert 'unit_nec_chronomancuniq_default' in scene['FactionsAvailableHeroes']['Necron']
    art = [file(p) for p in sorted(d.rglob('*.json'))]
    output = []
    plugin = None
    if 'Labyrinth' in key:
        title = '钢铁迷宫 Labyrinth of Steel 4v4'
        output = art
        art = [file(maps / 'recipes' / (key + '.json'))]
    else:
        title = load(d / 'meta.json')['title']
    if 'Oath20' in key:
        plugin = 'OathGuard'
        add_rule_plugin(art, 'OathGuard', 'OathGuard')
        assert {f['sha256'] for f in art[:-1]} == {h.lower() for h in dep['outputs']}
    if 'Trinity' in key:
        plugin = 'TrinityGuard'
        add_rule_plugin(art, 'TrinityGuard', 'TrinityGuard')
    if 'PrimarchTrial' in key:
        plugin = 'PrimarchAtelier'
        add_rule_plugin(art, 'PrimarchAtelier', 'PrimarchAtelier')
    art.append(custom)
    reference.append(dict(id=key, title=title, files=art, output=output,
                          code=code(art + output), oath='Oath20' in key, plugin=plugin))
assert len(reference) == 11, len(reference)

checks = dict(release=version, code=code(required), required=required, maps=reference)
text(dest / 'checks.json', json.dumps(checks, ensure_ascii=False, indent=2))
copy(here / 'Check.exe', dest / '联机核对.exe')
text(dest / '安装与联机.txt', (here / '安装与联机.txt').read_text(encoding='utf-8-sig').replace('{CODE}', checks['code']))
entries = sorted(p for p in dest.rglob('*') if p.is_file() and p.name != 'SHA256SUMS.txt')
assert len(entries) == 19 and sum(p.suffix == '.dll' for p in entries) == 5, [str(p) for p in entries]
sums = dest / 'SHA256SUMS.txt'
sums.write_text('\n'.join(digest(p) + '  ' + p.relative_to(dest).as_posix() for p in entries) + '\n', encoding='utf-8')
archive = dest.with_suffix(dest.suffix + '.zip')
with zipfile.ZipFile(archive, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for p in entries + [sums]:
        z.write(p, p.relative_to(dest).as_posix())
with zipfile.ZipFile(archive) as z:
    assert len(z.namelist()) == len(set(z.namelist())) == 20 and z.testzip() is None
    for p in entries + [sums]:
        assert hashlib.sha256(z.read(p.relative_to(dest).as_posix())).hexdigest() == digest(p)
print('PASS 16 unit files,', len(required), 'required,', len(reference), 'maps, code', checks['code'])
print(archive, archive.stat().st_size, digest(archive))
