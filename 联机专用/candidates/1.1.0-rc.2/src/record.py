"""Prepare a version record from a finished release and validate the outer and inner ZIP."""
import argparse,zipfile,json,re,shutil
from pathlib import Path,PurePosixPath
from urllib.parse import quote
import build
def must(test,msg):
    if not test:raise RuntimeError(str(msg))
def check_archive(f,top,manifest):
    good=set()
    with zipfile.ZipFile(f) as z:
        paths=[k for k in z.namelist()]
        must(len(set(k.lower() for k in paths))==len(paths),'duplicate entry')
        expect={p.relative_to(top.parent).as_posix() for p in top.rglob('*') if p.is_file()}
        must(set(paths)==expect,'ZIP names')
        for k in paths:
            build.valid(k)
            content=z.read(k)
            must(build.filehash(content)==build.digest(top.parent/k),k)
            good.add(k)
        sums=z.read(top.name+'/CONTENTS.sha256').decode().splitlines()
        must(len(sums)==len(good)-1,'internal checksum count')
        for line in sums:
            h,n=line.split('  ',1)
            must(build.digest(top/build.valid(n))==h,n)
    with zipfile.ZipFile(top/'data/payload.zip') as z:
        inventory={k:build.filehash(z.read(k)) for k in z.namelist()}
        recipe=json.loads((top/'data/map-recipes.json').read_bytes())
        basis=b''.join(z.read('BepInEx/plugins/DoW4CustomMaps/'+name) for name in recipe['base'])
        for delta in recipe['maps']:
            inventory[delta['name']]=build.filehash(build.reconstruct(basis,delta))
        must(inventory==manifest['files'],'final inventory mismatch')
        for k in inventory:
            build.valid(k)
            must(k.split('/')[0] in ('BepInEx','dotnet','winhttp.dll','doorstop_config.ini','.doorstop_version'),k)
            must(not re.search(r'(?i)(DawnOfWar4.exe|GameAssembly.dll|global-metadata|userdata|/interop/|/dumps/|/cache/|\.pdb$|\.log$|\.bak$|\.bundle$|/DefenseRead.dll)',k),k)
            if k.lower().endswith('.cfg'):must(k in ('BepInEx/config/BepInEx.cfg','BepInEx/config/narfman0.dow4.custommaps.cfg'),k)
        must(z.read('BepInEx/config/narfman0.dow4.custommaps.cfg')==b'[General]\r\nLocalizeHook = true\r\nDiagnostics = true\r\n','unexpected map settings')
        must(len(inventory)==338,'file count')
    print('Archive, internal inventory and map recipes verified',len(good),len(inventory))
def record(folder,distribution,locked):
    top=folder/build.SLUG
    f=folder/(build.SLUG+'.zip')
    man=json.loads((top/'manifest.json').read_bytes())
    must(man['version']==build.VERSION and man['tag']==build.TAG,'different release')
    check_archive(f,top,man)
    repo=build.lock['repository'];host='https://github.com/'+repo
    release_url=host+'/releases/download/'+build.TAG+'/'
    raw='https://raw.githubusercontent.com/'+repo+'/'+build.TAG+'/'+quote('联机专用/candidates/'+build.VERSION+'/')
    shasum=build.digest(f)
    obj={'schema':1,'project':repo,'channel':'candidate','prerelease':True,'baseVersion':'1.0.0','sourceCommit':man['source'],'version':build.VERSION,'tag':build.TAG,'released':'2026-12-29','target':'private-skirmish','platform':'windows-x64','game':{'store':'Steam','appid':2272360,'build':man['gameBuild'],'exe':'DawnOfWar4.exe','runtime':'.NET Framework 4.8','bepinex':man['loader']},'archive':{'name':f.name,'url':release_url+f.name,'bytes':f.stat().st_size,'sha256':shasum,'root':build.SLUG},'installer':{'path':'Coop.exe','sha256':build.digest(top/'Coop.exe'),'format':'UTF-8 JSON','commands':['inspect','plan','install','verify','rollback'],'options':{'path':'--game','nonInteractive':'--json','upgradeRequiresExplicitBackupConsent':'--replace','offlineUnity':'--library','compare':'--peer','restoreId':'--backup'}},'manifest':{'path':'manifest.json','url':raw+'manifest.json','sha256':build.digest(top/'manifest.json')},'instructions':{'human':raw+quote('安装指南.md'),'agent':raw+'AI-INSTALL.md'},'unity':{k:v for k,v in man['unity'].items() if k!='files'},'scope':{'units':10,'unitRelease':man['unitPack'],'maps':len(man['maps']),'dlls':len(man['versions']),'pluginFiles':man['pluginFiles'],'excluded':['FourFront','PlateauDraft','PrimarchAtelier 1.4 previews','old unit bundles','game binaries','local preferences','generated interop']},'expectedCode':man['expectedCode'],'codeAlgorithm':'B1 / SHA-256, 64 hexadecimal digits','verifiedWhen':{'command':'verify','exitCode':0,'status':'verified','ready':True,'mapsPassed':len(man['maps']),'code':man['expectedCode']},'waitingForSteamStart':{'exitCode':10,'status':'needs_game_start','ready':False},'exitCodes':{'0':'command succeeded, check status','2':'argument error','10':'launch with Steam once, exit, verify again','11':'confirmation required or cancelled','12':'game running','13':'game not uniquely located','14':'unsupported game','15':'incomplete/corrupt package','16':'Unity library missing or invalid','17':'file mismatch or verification timeout','18':'peer code mismatch','19':'path, loader, disk or backup conflict','20':'operation failed, inspect recovery status'},'verificationLimits':{'multiplayerTested':False,'lobbyJoinCode':False,'checkDoesNotGuaranteeSync':True}}
    sha=(shasum+'  '+f.name+'\n').encode()
    current=build.S
    def immutable(p,data):
        if p.exists():must(p.read_bytes()==data,'Published files are immutable: '+str(p))
        elif locked:raise ValueError('Missing '+str(p))
        else:p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data)
    immutable(current/'manifest.json',(top/'manifest.json').read_bytes())
    immutable(current/'release.json',build.js(obj))
    immutable(current/'SHA256SUMS.txt',sha)
    if not locked:(build.R.parents[1]/'CANDIDATE.json').write_bytes(build.js(obj))
    if distribution is not None:
        distribution.mkdir(exist_ok=True,parents=True)
        for src in [f,current/'release.json',current/'SHA256SUMS.txt']:
            target=distribution/src.name
            must(not target.exists() or build.digest(src)==build.digest(target),target)
            if not target.exists():shutil.copyfile(src,target)
    print('Version',build.VERSION,'SHA-256',shasum,'Code',man['expectedCode'])
if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--build',required=True,type=Path)
    p.add_argument('--distribution',type=Path)
    p.add_argument('--verify-only',action='store_true')
    args=p.parse_args()
    record(args.build,args.distribution,args.verify_only)
