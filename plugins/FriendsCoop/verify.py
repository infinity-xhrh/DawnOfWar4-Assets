"""Read-only kit verification. No network, installation or game startup."""
from pathlib import Path
import argparse, hashlib, io, json, zipfile
from build import LOCK, DIST, MAP, ROOT, check, source, digest, read
sha=lambda d:hashlib.sha256(d).hexdigest()
def verify(archive=None):
    m=read(DIST/'manifest.json')
    rel=read(DIST/'release.json')
    proof=read(DIST/'validation.json')
    checks=read(DIST/'tools/checks.json')
    check(rel['version']==LOCK['version']==m['version']==checks['version'],'kit versions')
    check(rel['manifestSha256']==digest(DIST/'manifest.json') and rel['checksSha256']==digest(DIST/'tools/checks.json'),'manifest hashes')
    check(rel['expectedCode']==proof['observedCode']==m['expectedCode'] and proof['exitCode']==0 and proof['ready'],'local evidence')
    check(len(m['versions'])==25 and len(LOCK['modules'])==18,'assembly counts')
    check(len(m['maps'])==len({x['id'] for x in m['maps']})==12 and m['maps'][-1]['id']==MAP.name,'maps')
    check([mp['id']for mp in checks['maps']]==[mp['id']for mp in m['maps']],'map order')
    check(not any('phantomtitan' in p.lower() for p in m['files']),'old Titan')
    prefix='BepInEx/plugins/'
    check(sum(k.startswith(prefix) for k in m['files'])==231,'plugin files')
    check(sum(k.startswith(prefix+'WraithKnight/') for k in m['files'])==20,'Luoyu assets')
    check(m['versions']['WraithKnight']=='0.5.1' and m['versions']['UnitFoundry']=='2.1.1','roster')
    modules={x['guid']:x for x in checks['modules']}
    check(len(modules)==len(checks['modules'])==27,'plugin GUIDs')
    for x in modules.values():
        check(m['files'][prefix+x['folder']+'/'+x['assembly']+'.dll']==x['sha256'].lower(),x['guid'])
        for dep in x['dependencies']:
            check(dep['id'] in modules and (not dep['minimum'] or modules[dep['id']]['version']==dep['minimum']),dep)
    for unit,row in LOCK['modules'].items():
        check(row['version']==m['versions'][unit] and row['sha256']==m['files'][row['path']],unit)
        check(len(set(row['sources']))==len(row['sources']) and all(source(s).suffix=='.cs' for s in row['sources']),unit)
    for data in LOCK['resources'].values():check(digest(source(data['file']))==data['sha256'],data)
    for names in LOCK['tests'].values():
        for p in names:source(p)
    files={p.relative_to(MAP).as_posix():digest(p)for p in MAP.rglob('*.json')}
    mp=prefix+'DoW4CustomMaps/maps/'+MAP.name+'/'
    check(len(files)==5 and {mp+k:h for k,h in files.items()}=={k:h for k,h in m['files'].items() if k.startswith(mp)},'Chaos30 exported map')
    seq,=read(MAP/'battleplan.json')['Data']['WaveSequences']
    check(seq['BattleSlotID']==5 and len(seq['Waves'])==30 and seq['Waves'][0]['SpawnDelay']==120,'C30 wave timeline')
    squads=[s for w in seq['Waves'] for g in w['WaveGroups'] for s in g['WaveSpawns']['Value']]
    check(len(squads)==632,'C30 squad count')
    check({'local.neutral.greatuncleanone','local.neutral.plaguemarines'}<=modules.keys() and
          not {'local.orks.greatuncleanone','local.orks.plaguemarines','local.spm.phantomtitan'}.intersection(modules),'enemy ownership')
    print('OK 18 projects, 25 DLLs, 27 plugin IDs, 12 maps, 30 waves, 632 squads')
    if archive:
        a=rel['archive']
        check(archive.stat().st_size==a['bytes'] and digest(archive)==a['sha256'],'wrong archive')
        root=a['root']+'/'
        with zipfile.ZipFile(archive)as z:
            table=(DIST/'CONTENTS.sha256').read_bytes()
            check(z.read(root+'CONTENTS.sha256')==table,'file list mismatch')
            hashes={k:h for h,k in (line.split('  ',1)for line in table.decode('utf-8-sig').splitlines())}
            check(len(z.namelist())==len(hashes)+1,'unexpected item')
            for k,h in hashes.items():check(sha(z.read(root+k))==h,k)
            check(hashes['Coop.exe']==rel['installer']['sha256'] and hashes['manifest.json']==rel['manifestSha256'],'installer pin')
            with zipfile.ZipFile(io.BytesIO(z.read(root+'data/payload.zip')))as payload:
                items=payload.namelist()
                check(len(items)==len(set(items))==len(m['files'])-10,'map recipe count')
                for k in items:
                    check(sha(payload.read(k))==m['files'][k],k)
                    check(not any(x in k.lower()for x in ('/localbalanceprobe/','streambench','/interop/','/dumps/','/dow4mapeditor/','phantomtitan/')),k)
            print('OK',archive.name,a['sha256'])
if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--archive',type=Path)
    verify(p.parse_args().archive)
