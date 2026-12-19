from collections import Counter
from pathlib import Path
import json,re,sys
import defense as D, cards, rewards, recipe as R
from readwaves import readwaves
def verify(path,rows,deck,default=False):
    assert path.name==R.MID and set(R.OUTPUT)=={p.relative_to(path).as_posix()for p in path.rglob('*') if p.is_file()}
    text='\n'.join((path/n).read_text(encoding='utf8') for n in R.OUTPUT)
    assert not re.search(r'jaghatai|guilliman|sanguinius|atelier|OG3_|_Dev|基里曼|察合台|圣吉列斯|本机演练',text,re.I)
    meta,sce,field,plan,tpl=[D.read(path/n)for n in R.OUTPUT]
    assert meta['title']==D.TITLE and all(n['Identifier']==R.MID for n in (sce,field,plan))
    team=sce['TeamConfigs'][0]['Outcomes'][0]
    assert team['Condition']['ValueA']['VariableSUID']==48966 and team['Condition']['ValueB']['Value']==20
    assert [n['Condition']['ValueB']['Value']for n in team['SubOutcomes']]==list(range(1,21))
    d=plan['Data']
    slots={i['BattleSlotId']:i for i in sce['BattleSlotsConfig']['BattleSlotConfigs']['items'] if i['BattleSlotId']>0}
    assert list(slots)==list(range(1,6))
    assert slots[5]['ChosenTeam']==2 and not slots[5]['IsPlayable'] and all(slots[i]['IsPlayable'] and slots[i]['ChosenTeam']==1 and slots[i]['AvailableTeams']==[1] for i in range(1,5))
    assert slots[5]['HideInScenarioSetUpWindow'] and all(not slots[j]['HideInScenarioSetUpWindow'] for j in range(1,5))
    assert len({s['AllUnitsScriptGroupId'] for s in slots.values()})==5
    assert len({s['AllStructuresScriptGroupId'] for s in slots.values()})==5
    tr={t['Identifier']:t for t in d['Triggers']}
    assert len(tr)==len(d['Triggers'])
    assert tr['WavesDefeated']['Actions'][0]['VariableSUID']==48966
    assert len(d['WaveSequences'])==1
    seq=d['WaveSequences'][0]
    assert seq['BattleSlotID']==5 and len(seq['Waves'])==20 and seq['Enabled'] and seq['ShouldAttackStructures']
    assert (seq['MovementType']['TargetPosition']['Position']==D.point(190,190))
    total=Counter();totals=[];boss=[]
    for index,wave in enumerate(seq['Waves'],1):
        raw=rows[index]
        assert wave['Repetitions']==1 and wave['SpawnDelay']==raw[0]['prep']
        msg=wave['WaveStartMessageConfig']
        assert msg['Enabled'] and not msg['IsLocaKey'] and f'第 {index} / 20 波' in msg['Message']
        actual=Counter()
        for g in wave['WaveGroups']:
            assert g['WaveSpawns']['Overridden']
            delay=g['SpawnDelay']['Value'] if g['SpawnDelay']['Enabled'] else 0
            z=g['SpawnPosition']['Value']['SpawnZoneSUID']
            for s in g['WaveSpawns']['Value']:
                u=s['UnitIdentifier']
                actual[delay,z,u]+=1
                if u==D.LION:
                    assert len(g['WaveSpawns']['Value'])==1
                    boss.append((index,delay,z,g['ScriptGroupData']['ScriptGroupSUID']))
        expected=Counter()
        for a in raw:expected[a['delay'],D.LANES[a['lane']],a['unit']]+=a['count']
        assert actual==expected,(index,actual-expected,expected-actual)
        total.update(actual)
        totals.append((sum(actual.values()),sum(qty*D.UNITS[u]for (_,_,u),qty in actual.items())))
    assert len(boss)==1 and boss[0][0]==20
    for trigger in ('Lion_At_Gate','Lion_Breach'):
        t=tr[trigger]
        assert t['ScriptGroupSUID']==boss[0][3] and t['Enabled']
        assert {x['BattleSlot']for x in t['Actions']if 'SpawnBeacon' in x['$type']}=={1,2,3,4}
    w20=Counter()
    for (_,_,u),qty in actual.items():w20[u]+=qty
    if default:
        assert boss[0][:3]==(20,29,16631)
        assert sorted(w20.values())==[1,2,2,2,3,5,10,10]
        assert [next(q for u,q in w20.items() if k in u)for k in ('repulsorexec','dreadnoughtrdm','bladeguard','terminator')]==[3,5,10,10]
    variables={g['Variable']['Identifier']for g in d['GlobalVariables']}
    assert all(f'OG4_{wave}_{j}'in variables for j in range(5) for wave in range(1,20))
    assert 'OG4_Deck_'+''.join(deck) in variables
    points=set()
    for slot in range(1,5):
        group=slots[slot]['AllUnitsScriptGroupId']
        opening=[a for a in d['InstantActions']if a.get('BattleSlotId')==slot]
        assert len(opening)==12 and sum(1 for a in opening if 'SpawnChosenHero' in a['$type'])==1
        bases=tr[f'BaseSpawn_Player{slot:02}']['Actions']
        assert [a['Position'] for a in bases]==[D.point(*D.mirror(slot,*xy))for xy in [(30,26),(44,10)]]
        for resource,offsets in D.NODES.items():
            positions=[a['Position'] for a in opening if a.get('StructureIdentifier')==resource and a['Enabled']]
            coords={(p['X'],p['Y'])for p in positions}
            assert len(positions)==3 and coords=={D.mirror(slot,*xy) for xy in offsets}
            assert not coords.intersection(points)
            points.update(coords)
        for c in cards.CARDS:
            t=tr[f'OG4_{slot}_{c.key}']
            assert t['Enabled'] and not t['OneShot']
            a=t['Actions']
            assert all(x.get('BattleSlotId',slot)==slot and x.get('ScriptGroupSUID',group)==group for x in a)
            assert [x['BuffIdentifier']for x in a if x.get('IsOn')]==([c.buff]if c.buff else [])
            if c.mode=='W':
                b=tr[f'OG4_{slot}_End{c.key}']['Actions']
                assert len(b)==1 and b[0]['BattleSlotId']==slot and not b[0]['IsOn'] and b[0]['BuffIdentifier']==c.buff
            if c.heal:assert any(x.get('HealthPercent')==c.heal and x['ScriptGroupSUID']==group for x in a)
            for k,v in enumerate([c.req,c.power]):
                assert sum(x.get('Amount',0)for x in a if x.get('Resource')==k)==v
        for k in set(''.join(deck)):
            unit=tr[f'OG4_{slot}_U{k}']['Actions']
            assert len(unit)==1 and unit[0]['BattleSlotId']==slot and unit[0]['UnitIdentifier']=='unit_'+rewards.UNITS[k][1]+'_default'
            assert not re.search('lion|primarch|uniq',unit[0]['UnitIdentifier'])
    assert len(points)==24
    assert len([i for i in D.objects(d)if i.get('UnitIdentifier')==D.LION])==1
    return {'title':meta['title'],'team_1':[1,2,3,4],'wave_owner':5,'nodes':len(points),'waves':totals,'squads':sum(x[0] for x in totals),'models':sum(x[1]for x in totals),'boss':boss,'wave20':dict(w20),'actions':sum(k.startswith('OG4_')for k in tr),'draft_actions':len(cards.CARDS),'deck':deck}
if __name__=='__main__':
    folder,book,loot=map(Path,sys.argv[1:4])
    rows=D.validate(readwaves(book,Path(__file__).with_name('waves.json')))
    result=verify(folder,rows,rewards.read_table(loot),True)
    print(json.dumps(result,ensure_ascii=False))
