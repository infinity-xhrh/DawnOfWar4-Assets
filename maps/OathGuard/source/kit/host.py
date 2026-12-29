"""Validate the host workbook, compile an offline map recipe and create a new shareable package."""
import os, re, sys, datetime, tempfile, json, zipfile, shutil, argparse
from pathlib import Path
import defense, rewards, recipe, verify
from readwaves import readwaves

HERE=Path(__file__).resolve().parent
BOOK=HERE.parent/'四人防守-20波敌袭.xlsx'
LOOT=HERE.parent/'战利品表.csv'
def game_dir(explicit=None):
    locations=[]
    if explicit:locations=[Path(explicit)]
    else:
        import winreg
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER,r'Software\Valve\Steam')as key:
                steam=Path(winreg.QueryValueEx(key,'SteamPath')[0])
            libs=[steam]
            file=steam/'steamapps/libraryfolders.vdf'
            if file.is_file():
                libs.extend(Path(t.replace('\\\\','\\'))for t in re.findall(r'"path"\s+"([^"]+)"',file.read_text('utf-8-sig')))
            locations+=[p/'steamapps/common/DawnOfWar4'for p in libs]
        except OSError:pass
    valid={p.resolve() for x in locations for p in (x,x/'DawnOfWar4') if (p/'DawnOfWar4.exe').is_file()}
    if len(valid)!=1:raise ValueError('找不到唯一游戏路径。给 host.py 加 --game 参数，指定含 DawnOfWar4.exe 的文件夹。')
    return valid.pop()
def compress(kit,target):
    files=sorted(f for f in kit.rglob('*') if f.is_file())
    with zipfile.ZipFile(target,'x',zipfile.ZIP_DEFLATED,compresslevel=6)as z:
        for f in files:
            z.write(f,'OathGuard/'+f.relative_to(kit).as_posix(),compress_type=zipfile.ZIP_STORED if f.suffix=='.zip'else zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(target)as z:assert z.testzip()is None
def compile_kit(source,reference,workbook,loot,destination):
    with tempfile.TemporaryDirectory(prefix='og4_')as stage:
        work=Path(stage)
        kit=work/'OathGuard'
        info=json.loads((HERE/'template.json').read_text(encoding='utf8'))
        with zipfile.ZipFile(reference)as z:
            if set(z.namelist())!=set(info) or len(z.namelist())!=len(info):raise ValueError('请使用原始联机包作为模板。')
            for name,h in info.items():
                if not name.startswith('OathGuard/') or '..'in name or ':'in name or '\\'in name:raise ValueError('模板清单异常。')
                p=work/name
                if not p.resolve().is_relative_to(kit.resolve()):raise ValueError('模板路径异常。')
                raw=z.read(name)
                if recipe.digest(raw)!=h:raise ValueError('联机包内容已被修改，无法作为模板。'+name)
                p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(raw)
        m=json.loads((kit/'data/manifest.json').read_text('utf8'))
        a=defense.validate(readwaves(workbook,HERE/'waves.json'))
        deck=rewards.read_table(loot)
        defense.Map(source,a).run(work/'map',loot)
        folder=work/'map'/recipe.MID
        checks=verify.verify(folder,a,deck)
        code=recipe.publish(source,folder,kit,m)
        now=datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
        destination.mkdir(exist_ok=True,parents=True)
        output=destination/('誓约高原-'+code+'-'+now+'.zip')
        compress(kit,work/'new.zip')
        with output.open('xb')as out,(work/'new.zip').open('rb')as data:shutil.copyfileobj(data,out)
        print('已核对 20 波，共',checks['squads'],'队。')
        print('新联机包',output)
        print('联机码',code)
        return output
def main():
    if not __debug__:raise ValueError('请用普通模式运行 Python，以便核对所有地图项目。')
    p=argparse.ArgumentParser()
    p.add_argument('--game')
    a=p.parse_args()
    source=game_dir(a.game)/'BepInEx/CoopPlateau/7153.120364'
    reference=HERE.parents[1]/'誓约高原-四人联机.zip'
    if not reference.exists():raise ValueError('请把原始联机包「誓约高原-四人联机.zip」放在房主改表文件夹旁。')
    if not (source/'ready.txt').is_file():raise ValueError('请先安装本版地图并完成首次准备。')
    compile_kit(source,reference,BOOK,LOOT,HERE.parent/'新联机包')
    print('原地图和游戏目录均未修改。全员解压新包，退出游戏后运行 01 和 02。')
if __name__=='__main__':
    try:main()
    except Exception as ex:
        print('生成失败。',str(ex)or type(ex).__name__);sys.exit(1)
