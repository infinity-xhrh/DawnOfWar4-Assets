"""Verify two generations of backup receipts without starting a game."""
import test_release as t
import json,argparse
from pathlib import Path

def main():
    p=argparse.ArgumentParser()
    for arg in ('stable','candidate','reference','sandbox','library'):
        p.add_argument('--'+arg,type=Path,required=True)
    a=p.parse_args()
    box=a.sandbox.resolve()
    src=t.gen=a.reference.resolve()
    game=t.game=box/'联机升级演练'/'DawnOfWar4'/'DawnOfWar4'
    for item in (src,a.stable.resolve(),a.candidate.resolve()):
        t.need(not box.exists() and not box.is_relative_to(item),'Use a new separate sandbox')
    t.results=[]
    game.mkdir(parents=True)
    for n in ('DawnOfWar4.exe','GameAssembly.dll'):
        t.copy(src/n,game/n)
    t.copy(src.parent/'version.txt',game.parent/'version.txt')
    (game/'unrelated.keep').write_bytes(b'outside loader scope')
    original=t.snap(game)
    def select(folder):
        t.exe=folder/'Coop.exe'
        m=json.loads((folder/'manifest.json').read_bytes())
        return m['expectedCode']
    old=select(a.stable)
    start=t.case('stable-install','install',10,'needs_game_start','--library',a.library)
    t.first_run()
    t.case('stable-verified','verify',0,'verified','--peer',old)
    (game/'BepInEx/config/local-mock.cfg').write_text('previous graphics settings')
    prior=t.snap(game)
    code=select(a.candidate)
    t.need(code!=old,'identical staging code')
    t.need(t.case('upgrade-plan','plan',0,'planned')['requiresReplace'],'candidate must require explicit replace')
    t.case('no-silent-switch','install',11,'replace_confirmation')
    t.need(t.snap(game)==prior,'unexpected switch')
    new=t.case('upgrade','install',10,'needs_game_start','--replace','--library',a.library)
    t.need(start['backupId']!=new['backupId'],'backup reused')
    t.first_run()
    t.case('candidate-verified','verify',0,'verified','--peer',code)
    t.case('old-code-rejected','verify',18,'peer_mismatch','--peer',old)
    select(a.stable)
    t.case('old-tool-cannot-undo-candidate','rollback',19,'backup_mismatch')
    select(a.candidate)
    t.case('candidate-revert','rollback',0,'rolled_back','--backup',new['backupId'])
    t.need(t.snap(game)==prior,'stable files did not round trip')
    select(a.stable)
    t.case('stable-code-restored','verify',0,'verified','--peer',old)
    t.case('stable-revert','rollback',0,'rolled_back','--backup',start['backupId'])
    t.need(t.snap(game)==original,'original state changed')
    (box/'results.json').write_text(json.dumps(dict(stable=old,candidate=code,tests=t.results,
        stableRestored=True,originalRestored=True,gameStarted=False),indent=2)+'\n',encoding='utf8')
    print('PASS',len(t.results),'1.0.0 -> RC1 -> 1.0.0 -> original, identical bytes')
if __name__=='__main__':main()
