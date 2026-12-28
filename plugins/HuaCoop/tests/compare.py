"""Compare logic using reproducible local fixtures, never real player data."""
import json,sys,tempfile,subprocess
from pathlib import Path
exe=Path(sys.argv[1]).resolve()
head='HUA1\t1.1.0-rc.2\t7153.120364\tHighlands_Scrapyard_Custom_FactoryMid_6P\t421\n'
a='C\t6\t000000A1\tEntitySystem=00000011\tResourceSystem=00000061\n'
b='C\t7\t000000A2\tEntitySystem=00000012\tResourceSystem=00000062\n'
event='A\t7\t27\n'
tail='F\t72\t179\n'
with tempfile.TemporaryDirectory() as tmp:
    def test(status,*bodies):
        paths=[]
        for i,body in enumerate(bodies):
            f=Path(tmp)/f'第 {i+1} 端.tsv';f.write_bytes(body.encode());paths.append(f)
        r=subprocess.run([exe,'--json',*paths],stdout=subprocess.PIPE,stderr=subprocess.PIPE,timeout=10)
        v=json.loads(r.stdout.decode('utf-8-sig'))
        assert v['status']==status and r.returncode==v['exitCode'],(status,r.returncode,v)
        print('PASS',status,len(bodies))
        return v
    v=test('samples_match',head+a+b+tail,head+a+b,head+a+b,head+a+b)
    assert v['allPeersOverlap']==2 and v['peers'][0]['peakOver100ms']==179
    diff=head+a+b.replace('00000012','00000019').replace('000000A2','000000FF')+event
    v=test('diverged',head+a+b,head+a,head+a+b,diff)
    assert v['systems']==['EntitySystem'] and v['firstObservedDifference']==7 and v['lastFullAgreementBeforeDifference']==6
    assert v['gameReportedTick']==7
    test('diverged',head+a,head+a.replace('000000A1','FFFFFFFF'))
    test('game_reported',head+event,head+a+b+event)
    test('insufficient',head+a,head+b)
    test('different_match',head+a,head.replace('421','422')+a)
    test('different_match',head+a,head.replace('1.1.0-rc.2','1.0.0')+a)
    test('invalid_trace',head+a,head+a+a)
    test('invalid_trace',head+a,'no data')
    test('invalid_trace',head+a,head+'C\t6\t00000XX1\n')
    test('setup_difference',head+'S\t1-1-1.2-2-2\t11111111\n'+a,head+'S\t1-1-1.2-2-2\t11111000\n'+a)
    test('setup_difference',head+'S\t1-1-1.2-2-2\t11111111\n'+a,head+'S\t1-1-1.2-3-2\t11111111\n'+a)
    test('usage',head+a)
