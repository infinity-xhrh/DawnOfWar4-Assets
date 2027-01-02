"""Compile an independent scenario from a locally installed stable Trinity Guard.
No changes are made to Trinity Guard or stock maps. The QA variant only shortens delays.
"""
from pathlib import Path
import json, copy, re, csv, hashlib, sys
from collections import Counter
from waves import waves,units,names,dirs,zones,boss
here=Path(__file__).resolve().parent/'.build'
import os
game=Path(os.environ['DOW4_GAME']).resolve()
plugins=game/'BepInEx/plugins'
old='Highlands_PrismSite_Custom_Trinity'
ident='Highlands_PrismSite_Custom_Chaos30'
title='誓约高原 · 混沌围城'
original=plugins/'DoW4CustomMaps/maps'/old
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def write(p,x):
    p.parent.mkdir(exist_ok=True,parents=True)
    p.write_text(json.dumps(x,ensure_ascii=False,allow_nan=False,separators=(',',':')),encoding='utf8')
def objs(x):
    if isinstance(x,dict):
        yield x
        for y in x.values():yield from objs(y)
    elif isinstance(x,list):
        for y in x:yield from objs(y)
def swap(value,src,dst):
    for o in objs(value):
        for k in ('ScriptGroupSUID','TargetSUID'):
            if o.get(k)==src:o[k]=dst
def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def generate(dest,qa=False):
    assert len(waves)==30 and len(units)==20
    target=dest/ident
    assert target.resolve()!=original.resolve()
    files={p.relative_to(original).as_posix().replace(old,ident):json.loads(p.read_text(encoding='utf-8-sig').replace(old,ident).replace('TG5_','C30_').replace('棱镜军势','混沌军团')) for p in original.rglob('*.json')}
    assert len(files)==5
    b=files['battleplan.json'];s=files['scenario.json'];d=b['Data']
    seq=d['WaveSequences'][0];stock=seq['Waves']
    assert len(stock)==20 and seq['BattleSlotID']==5
    def suid():
        i=d['NextSUID'];d['NextSUID']+=1;return i
    def new(src):
        o=copy.deepcopy(src)
        for k in objs(o):
            if 'SUID' in k:k['SUID']=suid()
        return o
    def expose(o,label):
        i=suid();d['ScriptGroups'].append(dict(SUID=i,Identifier=label,Members=[],IsInternal=False))
        o['ScriptGroupData']=dict(Exposed=True,ScriptGroupSUID=i)
        return i
    assert all(o['Identifier'].startswith(('Defense4_Wave','Trinity_T')) for o in d['ScriptGroups'])
    d['ScriptGroups']=[o for o in d['ScriptGroups'] if o['SUID']==seq['ScriptGroupData']['ScriptGroupSUID']]
    assert len(d['ScriptGroups'])==1
    base_group=copy.deepcopy(stock[0]['WaveGroups'][0])
    base_spawn=base_group['WaveSpawns']['Value'][0]
    base_group['WaveSpawns']['Value']=[]
    template=copy.deepcopy(stock[0]);template['WaveGroups']=[]
    seq['Waves']=[];chiefs={};records=[]
    for v in waves:
        n=v.num
        w=new(template);seq['Waves'].append(w)
        prep=v.prep
        if qa:prep=(32 if n==1 else 3 if qa=="boss" and n<30 else 16)
        w.update(Identifier=f'Chaos {n:02}',SpawnDelay=prep,Repetitions=1,DefeatedTrigger=1)
        expose(w,f'C30_Wave{n:02}')
        counts=[len(l.replace('_','')) for l in v.lanes]
        line='    '.join(f'{k} {q} 队'for k,q in zip(dirs,counts))
        if n==30:line='左路  鼠王        中路  瘟父        右路  斯卡布兰德'
        rank=f'老兵 {v.rank} 级' if v.rank else '新兵'
        msg=w['WaveStartMessageConfig']
        msg.update(Message=f'第 {n} / 30 波   ·   {v.title}    |    {rank}   ·   {names[v.code[0]]}\n'+line,Enabled=True,IsLocaKey=False,Duration=5.)
        if n in (10,11,20,21,29,30):
            rgb=(.79,1.,.56) if n<=10 else (.98,.86,.46) if n<=20 else (1.,.61,.43)
            msg['Color']=dict(R=rgb[0],G=rgb[1],B=rgb[2],A=1.)
        for j,(wait,lane,chief,pack) in enumerate(v.groups(),1):
            g=new(base_group)
            code=('B'+v.code[1]) if chief else v.code
            g['Identifier']=f'C{n:02}_{lane}{"B" if chief else "E"}_{v.rank:02}_{code}_{j:02}'
            gid=expose(g,'Chaos_'+g['Identifier'])
            if chief:
                assert lane not in chiefs and pack==boss[lane] and n==30 and wait==0
                chiefs[lane]=gid
            delay=wait//v.gap if qa and n!=30 else wait
            g['SpawnDelay']=dict(Enabled=delay>0,Value=float(delay))
            g['SpawnPosition']['Value']['SpawnZoneSUID']=zones[lane]
            for k in pack:
                u=units[k];o=new(base_spawn);o.update(UnitIdentifier=u.uid)
                g['WaveSpawns']['Value'].append(o)
                records.append([n,v.title,dirs[lane],delay,u.faction,u.name,u.uid,v.rank,'首领' if chief else '部队',v.code[1],names[v.code[0]],u.count,u.field])
            w['WaveGroups'].append(g)
    t=next(x for x in d['Triggers'] if x['Identifier']=='WavesDefeated')
    assert not t['OneShot'] and t['Actions'][0]['VariableSUID']==48966
    t.update(WaveTriggerToTrackSUID=seq['SUID'],WaveToTrackSUID=seq['Waves'][0]['SUID'])
    outcome=s['TeamConfigs'][0]['Outcomes'][0]
    assert outcome['Name']=='WavesFinished' and outcome['Condition']['ValueA']['VariableSUID']==48966
    outcome['Condition']['ValueB']['Value']=30
    subs=outcome['SubOutcomes'];assert len(subs)==20
    for n in range(21,31):
        sub=new(subs[-1]);sub['Name']=f'Wave{n:02}';sub['Condition']['ValueB']['Value']=n;subs.append(sub)
    for n in range(20,30):
        for i in range(5):
            row=new(d['GlobalVariables'][-1]);row['Variable']['Identifier']=f'C30_{n}_{i}'
            d['GlobalVariables'].append(row)
    for i,suffix in enumerate('WNE'):
        trigger=next(t for t in d['Triggers'] if t['Identifier']=='C30_Arrival_'+suffix)
        swap(trigger,trigger['ScriptGroupSUID'],chiefs[i])
        marker=trigger['Actions'][0]['MarkerData']
        marker.update(ToolTipTitle=dirs[i]+' · '+units[boss[i]].name,
            ToolTipDes=['穿甲火网 · 周期齐射','腐化壁垒 · 受创举盾','猎颅狂潮 · 周期突进'][i]+'。击倒首领可解除该路专属军令。',Duration=38.)
    files['meta.json'].update(title=title+(' · 测试' if qa else ''),description='四人同守三门，空位请填 AI。30 波进攻，29 次誓约。第 11 波纳垢加入鼠潮，第 21 波恐虐加入。终战左路鼠王，中路瘟父，右路斯卡布兰德。')
    for p,data in files.items():write(target/p,data)
    if not qa:
        report=here/'reports';report.mkdir(exist_ok=True)
        with (report/'逐队出兵.csv').open('w',encoding='utf-8-sig',newline='') as f:
            out=csv.writer(f);out.writerow('波次 标题 路线 波内秒 派系 兵种 单位标识 老兵 角色 强度 军令 兵模数 基础总生命'.split());out.writerows(records)
    return target
def verify(target,qa=False):
    b=read(target/'battleplan.json');s=read(target/'scenario.json');d=b['Data'];seq=d['WaveSequences'][0]
    origin=read(original/'battleplan.json')['Data']
    assert [x['SUID']for x in d['Spawnzones']]==zones
    for name in ('Spawnzones','InstantActions','ResourceConfig','BattleSlotScriptGroups','PointsOfInterest','Obstacles','BattleSlotBaseTemplates','BattleSlotBaseBlueprints'):
        assert origin[name]==d[name],name
    for p in ('battlefield.json','config/ScriptingTemplates/BaseTemplates/'+old+'_BP_Template_01.json'):
        assert json.loads((original/p).read_text(encoding='utf-8-sig').replace(old,ident))==read(target/p.replace(old,ident))
    slots=s['BattleSlotsConfig']['BattleSlotConfigs']['items']
    assert len([x for x in slots if x['BattleSlotId'] in range(1,5) and x['IsPlayable'] and x['Active'] and x['ChosenTeam']==1])==4
    assert any(x['BattleSlotId']==5 and x['Active'] and not x['IsPlayable'] and x['ChosenTeam']==2 and x['HideInScenarioSetUpWindow'] for x in slots)
    assert len(seq['Waves'])==30 and seq['BattleSlotID']==5 and seq['MovementType']==origin['WaveSequences'][0]['MovementType']
    labels={g['Variable']['Identifier'] for g in d['GlobalVariables']}
    assert labels.issuperset(f'C30_{n}_{i}'for n in range(1,30)for i in range(5))
    assert 'C30_Deck_BMFDTG' in labels
    outcome=s['TeamConfigs'][0]['Outcomes'][0]
    assert outcome['Condition']['ValueB']['Value']==30 and [x['Condition']['ValueB']['Value'] for x in outcome['SubOutcomes']]==list(range(1,31))
    newids=[o['SUID']for o in objs([b,s])if 'SUID'in o and o['SUID']>=origin['NextSUID']]
    assert len(newids)==len(set(newids)) and max(newids)==d['NextSUID']-1
    gids={o['SUID']for o in d['ScriptGroups']};seen=set()
    uid={v.uid:k for k,v in units.items()};first={};results=[]
    for v,w in zip(waves,seq['Waves']):
        n=v.num;lanes=[[],[],[]];factions=Counter();bursts=Counter();bodies=Counter();health=0
        assert w['SpawnDelay']==((32 if n==1 else 3 if qa=="boss" and n<30 else 16) if qa else v.prep)
        for g in w['WaveGroups']:
            label=g['Identifier'];assert re.fullmatch(r'C\d\d_[012][BE]_\d\d_[A-Z][0-6]_\d\d',label)
            assert int(label[1:3])==n and int(label[7:9])==v.rank and int(label[11])==int(v.code[1])
            i=int(label[4]);gid=g['ScriptGroupData']['ScriptGroupSUID'];assert gid in gids and gid not in seen;seen.add(gid)
            assert zones[i]==g['SpawnPosition']['Value']['SpawnZoneSUID']
            sec=int(g['SpawnDelay']['Value'])
            for o in g['WaveSpawns']['Value']:
                k=uid[o['UnitIdentifier']];u=units[k];lanes[i].append(k);first.setdefault(k,n)
                factions[u.faction]+=1;bursts[sec]+=1;bodies[sec]+=u.count;health+=u.field
                assert (k in boss)==(label[5]=='B')
                if k in boss:
                    assert n==30 and k==boss[i] and sec==0
                    t=next(t for t in d['Triggers']if t['Identifier']=='C30_Arrival_'+'WNE'[i])
                    assert t['ScriptGroupSUID']==gid==t['Actions'][0]['MarkerData']['TargetData']['TargetSUID']
                    assert all(o[k]==gid for o in objs(t) for k in ('TargetSUID','ScriptGroupSUID')if o.get(k,0)>0)
        assert set(factions)==set('鼠' if n<=10 else '鼠疫' if n<=20 else '鼠疫血')
        assert all(lanes) and all(Counter(a)==Counter(b.replace('_',''))for a,b in zip(lanes,v.lanes))
        if n==30:
            for i,row in enumerate(lanes):
                assert row.count(boss[i])==1 and {units[k].faction for k in row}=={'鼠疫血'[i]} and len(row)>=10
        assert max(bursts.values())<=8 and sum(bodies.values())<=(105 if n==30 else 88)
        if not qa:assert max(sum(bursts[q] for q in range(t,t+4)) for t in list(bursts))<=12
        results.append([n,v.title,w['SpawnDelay'],v.rank,names[v.code[0]],int(v.code[1]),*[factions[k] for k in '鼠疫血'],*map(len,lanes),sum(bursts.values()),sum(bodies.values()),health,max(bursts.values()),max(bodies.values()),max(bursts),v.intel])
    assert first["v"]==12 and first["u"]==18 and len(first)==20 and all(first[k]==30 for k in boss)
    assert all(x[14]<y[14] for x,y in zip(results[19:],results[20:]))
    assert s['FactionsAvailableHeroes']==read(original/'scenario.json')['FactionsAvailableHeroes']
    assert 'unit_spm_primarch_lion' not in str(seq)
    assert not any(word in str([s,b]) for word in ('TG5_','堕落阿斯塔特','基里曼','圣吉列斯','三原体',' / 20 波'))
    if not qa:
        with (here/'reports/波次总表.csv').open('w',encoding='utf-8-sig',newline='') as f:
            out=csv.writer(f);out.writerow('波次 标题 准备秒数 老兵级别 军令 强度 鼠人 纳垢 恐虐 左路 中路 右路 总队数 总兵模 基础总生命 单秒最多队数 单秒最多兵模 尾批秒数 预警'.split());out.writerows(results)
    print('PASS 30 waves; 29 drafts; 4 slots; 3 lanes; 20 unit types;',sum(q[12]for q in results),'squads; last wave',results[-1])
    return results
if __name__=='__main__':
    qa='--qa' in sys.argv
    verify(generate(here/('qa' if qa else 'dist')/'BepInEx/plugins/DoW4CustomMaps/maps',qa),qa)
