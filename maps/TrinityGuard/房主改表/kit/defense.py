"""Compile a local DoW IV Trinity Guard defence export and an editable 20-wave JSON roster.

Python 3.9+. Requires DoW4CustomMaps. The card interface uses TrinityGuard.dll.
Generates one new child directory under --out and refuses to overwrite existing maps.
"""
from pathlib import Path
from copy import deepcopy
from collections import Counter, defaultdict
import argparse, hashlib, json, sys

BASE = 'Highlands_PrismSite_WaveDefense_01'
TEMPLATE = 'HL_PS_WD_01_BP_Template_01'
IDENTIFIER = 'Highlands_PrismSite_Custom_Trinity'
LANES = {'左路': 481, '中路': 16631, '右路': 16632}
from catalog import LION, KNIGHT, DRAGON, LEADERS, SIZE as UNITS, COST, label
from campaign import CHAPTERS, PROFILES, check_budget
WORDS = ('Zero', 'One', 'Two', 'Three', 'Four', 'Five')
COLORS = ((0.0, 1.0, 1.0), (0.22, 0.45, 1.0), (0.15, 0.87, 0.24), (1.0, 0.8, 0.1))
# The gate mouths and the native octagonal walls are centred on (190, 190).
# One quadrant supplies every playable location. Reflect its two coordinates
# independently so changing a distance never favours a single seat.
ORIGIN = 190
AXES = ((-1,1), (1,1), (-1,-1), (1,-1))
def mirror(slot, dx, dy):
    sx,sy=AXES[slot-1]
    return (ORIGIN+sx*dx, ORIGIN+sy*dy)
HQ = [mirror(i,30,26) for i in range(1,5)]
TURRETS = [mirror(i,44,10) for i in range(1,5)]
REQ = 'bdg_com_requisition_s1'
POWER = 'bdg_com_powernode_open_s1'
NODES = {REQ: ((48,33),(156,20),(156,50)),
         POWER: ((15,46),(128,20),(128,50))}
# Start mobs in three congruent deployment rectangles along the gate axes.
# Names, wave-to-lane IDs and per-wave roster remain compatible with the book.
GATES = {'N': ((190,10),(36,16),(190,38),(190,67),135.0),
         'W': ((10,190),(16,36),(38,190),(67,190),225.0),
         'E': ((370,190),(16,36),(342,190),(313,190),45.0)}
# Clockwise playable envelope. Preserve stock cliff meshes AND collision data.
PERIMETER = ((32,194),(206,20),(206,-20),(32,-194),
             (-32,-194),(-206,-20),(-206,20),(-32,194))
TITLE='誓约高原 · 三原体围城'



def check(test, reason):
    if not test:
        raise ValueError(reason)


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def objects(value):
    if isinstance(value, dict):
        yield value
        for child in value.values():
            yield from objects(child)
    elif isinstance(value, list):
        for child in value:
            yield from objects(child)


def point(x, y):
    return {'X': x, 'Y': y}


def validate(rows):
    waves = defaultdict(list)
    check(isinstance(rows, list), '波次表根节点应为列表')
    for k, row in enumerate(rows, 1):
        label = f'第 {k} 条记录'
        check(isinstance(row, dict), label+'应为 JSON 对象')
        for key, lo, hi in [('wave',1,20), ('count',0,12)]:
            check(type(row.get(key)) is int and lo <= row[key] <= hi, f'{label} {key} 须为 {lo}–{hi} 的整数')
        if row['count'] == 0:
            continue
        for key, hi in [('prep',300), ('delay',60)]:
            check(type(row.get(key)) is int and 0 <= row[key] <= hi, f'{label} {key} 须为 0–{hi} 的整数')
        check(row.get('lane') in LANES, label+'路线不在左路、中路、右路之中')
        check(row.get('unit') in UNITS, label+'兵种未收录')
        check(row.get('size', UNITS[row['unit']]) == UNITS[row['unit']], label+'每队人数由游戏决定')
        waves[row['wave']].append(row)
    for n in range(1,21):
        group=waves[n]
        check(group, f'第 {n} 波没有出兵记录')
        check(len({row['prep'] for row in group}) == 1, f'第 {n} 波的波前准备时间不一致')
        check(any(r['delay']==0 for r in group), f'第 {n} 波须有一批从第 0 秒进场')
        check(25<=group[0]['prep']<=300 or n==1, f'第 {n} 波应给前一轮誓约留足 25 秒')
        check(len({r.get('tier') for r in group})==1 and type(group[0].get('tier')) is int and 0<=group[0]['tier']<=6,f'第 {n} 波强度挡位须一致且为 0–6')
        check(len({(r.get('rank'),r.get('profile')) for r in group if r['unit']!=LION})==1, f'第 {n} 波的护卫等级或军令不统一')
        for r in group:
            check(type(r.get('rank')) is int and 0<=r['rank']<=10, f'第 {n} 波的老兵级别须为 0 至 10')
            check(r.get('profile') in PROFILES, f'第 {n} 波的军令不可识别')
            if r['unit']==LION:
                check(n==20 and r['rank']==10 and r['count']==1 and r['profile']=='原体', '原体仅可出现在第 20 波，固定 10 级')
                check(r.get('name')==LEADERS[r['lane']], '终战三位原体需要固定进攻路线')
            else:
                check(r['profile']!='原体','普通单位不可使用原体军令')
        check(sum(r['count'] for r in group if r['unit']==DRAGON)<=1, f'第 {n} 波只能有一个虚空龙碎片')
        check_budget(n,group)
    bosses=[r['lane'] for r in waves[20] if r['unit']==LION]
    check(Counter(bosses)==Counter(LANES.keys()), '第 20 波每路各需一位原体')
    return waves


class Map:
    def __init__(self, base, waves, test=False):
        self.test = test
        self.id = 'Highlands_PrismSite_Custom_EclipseQA' if test else IDENTIFIER
        self.tpl = self.id + '_BP_Template_01'
        self.waves = waves
        self.c, self.b, self.f = tuple(read(base/(name+'.json')) for name in ('scenario','battleplan','battlefield'))
        self.d = self.b['Data']
        for obj in self.c, self.b, self.f:
            check(obj['Identifier'] == BASE, '需使用原版失落高原数据')
            obj['Identifier'] = self.id
        self.c.update(ScenarioType=11, ShowInMenu=2, ShowOrder=106)
        self.slots = self.c['BattleSlotsConfig']['BattleSlotConfigs']['items']
        check([x['BattleSlotId'] for x in self.slots] == [-1,0,1,2], '原图席位格式已变化')
        check({x['SUID'] for x in self.d['Spawnzones']} == set(LANES.values()), '原图出兵区已变化')
        check(len(self.d['WaveSequences']) == 1, '波次脚本数量不匹配')
        roster=self.slots[-1]['ProductionWhitelist']
        # Resolve both units against the installed game. No bundle is bundled or modified.
        for unit in (LION,KNIGHT):
            if not any(x['Identifier']==unit for x in roster):
                roster.append({'Identifier':unit,'Status':0})
        check(set(UNITS) <= {it['Identifier'] for it in roster}, '存在原版未收录的单位')
        self.seq = self.d['WaveSequences'][0]
        self.d['NextSUID'] = max(self.d['NextSUID'], max(o.get('SUID',-1) for o in objects([self.c,self.b])) + 1)
        self.template = None
        for path in [base/'basetemplate.json', base/(TEMPLATE+'.json'), base.parent/'templates'/(TEMPLATE+'.json')]:
            if path.is_file():
                self.template=read(path)
                break
        check(self.template is not None and self.template.get('Identifier')==TEMPLATE,
              '需要原版基地模板 '+TEMPLATE+'.json')

    def suid(self):
        sid=self.d['NextSUID']
        self.d['NextSUID']+=1
        return sid

    def new(self, obj):
        result=deepcopy(obj)
        for key in objects(result):
            if 'SUID' in key and key['SUID'] >= 0:
                key['SUID']=self.suid()
        return result

    def players(self):
        enemy=self.slots.pop()
        # Reuse the original enemy's script-group IDs so all three alert triggers
        # continue to refer to the enemy. Keep playable seats contiguous.
        enemy.update(BattleSlotId=5, Description='棱镜军势 · 敌方军团', DisplayName='PlayerFiveBattleSlot', AssignedPlayerId=5,
                     ChosenFaction=3, DefaultFaction=3, AvailableFactions=8,
                     IsPlayable=False, HideInScenarioSetUpWindow=True, CameraStartPosition=point(190,10))
        for obj in objects(self.d):
            for key in ('BattleSlotId','BattleSlotID'):
                if obj.get(key)==2:
                    obj[key]=5
        for group in self.d['BattleSlotScriptGroups']:
            group['Identifier']=group['Identifier'].replace('PlayerTwoBattleSlot','PlayerFiveBattleSlot')
        ally=self.slots[-1]
        for i,(x,y) in enumerate(HQ,1):
            slot=ally if i==1 else deepcopy(ally)
            r,g,b=COLORS[i-1]
            slot.update(BattleSlotId=i, AssignedPlayerId=i, Description=f'守军 {"ABCD"[i-1]} · 联合防御', DisplayName='Player'+WORDS[i]+'BattleSlot',
                        CameraStartPosition=point(*mirror(i,30,21)), Color={'R':r,'G':g,'B':b,'A':1.0},
                        AvailableTeams=[1],ChosenTeam=1,DefaultTeam=1, IsPlayable=True)
            if i>1:
                for kind in ('Units','Structures'):
                    uid=self.suid()
                    slot['All'+kind+'ScriptGroupId']=uid
                    self.d['BattleSlotScriptGroups'].append({
                        'SUID':uid, 'Identifier':slot['DisplayName']+' All '+kind,
                        'Members':[], 'IsInternal':True})
                self.slots.append(slot)
        self.slots.append(enemy)

    def field(self):
        self.f['PlayableArea']=[point(ORIGIN+dx,ORIGIN+dy) for dx,dy in PERIMETER]
        self.c['CameraStartPosition']=point(ORIGIN,ORIGIN)
        self.f['CameraStartPosition']=point(ORIGIN,ORIGIN)
        for zone in self.d['Spawnzones']:
            gate={'Necron_West':'W','Necron_North':'N','Necron_East':'E'}[zone['Identifier']]
            position,bounds,detect,arrow,rotation=GATES[gate]
            zone.update(Position=point(*position),Bounds=point(*bounds))
            warning=next(x for x in self.d['Triggers'] if x['Identifier']=='Enemies_'+gate)
            warning.update(Position=point(*detect),Range=26.0)
            marker=warning['Actions'][0]['MarkerData']
            marker['Position']['Position']=point(*arrow)
            marker['Rotation']=rotation

    def opening(self):
        actions=self.d['InstantActions']
        start=[a for a in actions if 'StartWaveSequence' in a['$type']]
        check(len(start)==1 and start[0]['WaveSequenceSUID']==self.seq['SUID'], '原图触发器不匹配')
        core=[a for a in actions if 'SpawnChosenHero' in a['$type'] or 'SpawnUnitByTag' in a['$type'] or 'SpawnStructureByTag' in a['$type']]
        check(len(core)==6, '原图初始部队不匹配')
        nodes={k:next(a for a in actions if a['SUID']==uid) for k,uid in ((REQ,80),(POWER,81089))}
        check(all(a['StructureIdentifier']==k and a['Enabled'] for k,a in nodes.items()),'原版资源点模板不符')
        crates={a['CrateType']:a for a in actions if 'CrateType' in a}
        check(set(crates)=={1,2},'原版补给箱不匹配')
        # Discard the old, uneven neutral field and the 2/2/1/1 crate allocation.
        equipment=[]
        def put(source,owner,offset,angle=0.0):
            a=self.new(source)
            pos=point(*mirror(owner,*offset))
            a.update(BattleSlotId=owner,Position=dict(pos),Direction=angle)
            a['SpawnPosition']['Position']=pos
            equipment.append(a)
        for owner,(sx,sy) in enumerate(AXES,1):
            # Each defender starts with a protected pair and a four-node wing.
            for kind,offsets in NODES.items():
                for offset in offsets:
                    put(nodes[kind],owner,offset,-sx*1.57079637)
            for kind,offset in ((1,(76,11)), (2,(102,11))):
                put(crates[kind],owner,offset)
            # Keep the central cross and both shoulders of the gates free.
            places=((11,25),(30,26),(26,9),(34,46),(11,10),(9,8))
            for a,offset in zip(core,places):
                if any('Set_StarterUnits2,' in tag['ClassRef'] for tag in a.get('Tags',[])):
                    continue
                put(a,owner,offset,0.0 if sy>0 else 3.14159265)
        check(self.seq['Enabled'], '波次自动启动未启用')
        self.d['InstantActions']=equipment

    def expose(self, node, label):
        group=self.suid()
        self.d['ScriptGroups'].append({'SUID':group, 'Identifier':label,'Members':[], 'IsInternal':False})
        node['ScriptGroupData']={'Exposed':True,'ScriptGroupSUID':group}

    def sequence(self):
        waves=self.seq['Waves']
        group_base=waves[0]['WaveGroups'][0]
        self.expose(self.seq,'Defense4_WaveSequence')
        newwaves=[]
        original=read(Path(__file__).with_name('waves.json'))
        def signature(records):
            return sorted((r['unit'],r['count'],r['lane'],r['delay']) for r in records if r['count'])
        for n in range(1,21):
            rows=self.waves[n]
            # Compile to engine-native objects. All clients consume the same
            # deterministic configuration on the simulation clock.
            wave=self.new(waves[0])
            changed=signature(rows)!=signature(r for r in original if r['wave']==n)
            wave.update(Identifier=f'Wave {n:02}'+('_Alt' if changed else ''), SpawnDelay=(5 if self.test else rows[0]['prep']),
                        DefeatedTrigger=1, Repetitions=1, WaveGroups=[])
            self.expose(wave,f'Defense4_Wave{n:02}')
            msg=wave['WaveStartMessageConfig']
            heading='战局生变' if changed else CHAPTERS[n-1][0]
            msg.update(Message=f'第 {n} / 20 波   ·   {heading}',IsLocaKey=False,BattleSlotIds=[-1,0,1,2,3,4,5])
            by_entry=defaultdict(list)
            for r in rows:
                by_entry[(r['delay'],LANES[r['lane']],r['unit']==LION,r['rank'],r['profile'])].extend([r['unit']]*r['count'])
            for index,((offset,zone,leader,rank,profile),units) in enumerate(sorted(by_entry.items()),1):
                gr=self.new(group_base)
                role='B' if leader else 'E'
                lane=[481,16631,16632].index(zone)
                code=PROFILES[profile][0]
                gr['Identifier']=f'T{n:02}_{lane}{role}_{rank:02}_{code}{rows[0]["tier"]}_{index:02}'
                self.expose(gr,'Trinity_'+gr['Identifier'])
                gr['SpawnPosition']['Value']['SpawnZoneSUID']=zone
                gr['SpawnDelay']={'Enabled':offset>0,'Value':float(offset)}
                gr['WaveSpawns']={'Overridden':True,'Value':[
                    {'$type':'KingArt.BattleLib.BattlePlan.IdentifierWaveSpawnScriptingConfig, KingArt.BattleLib.Public',
                     'SUID':self.suid(),'UnitIdentifier':unit,'OverrideStyle':{'Enabled':False,'Value':0}}
                    for unit in units]}
                wave['WaveGroups'].append(gr)
            newwaves.append(wave)
        self.seq['Waves']=newwaves
        self.seq['WaveSpawns']=[]
        self.seq['MovementType']['TargetPosition']['Position']=point(ORIGIN,ORIGIN)
        # Update both the main comparison and all hidden per-wave objectives.
        target=self.c['TeamConfigs'][0]['Outcomes'][0]
        check(target['Name']=='WavesFinished' and target['Condition']['ValueA']['VariableSUID']==48966, '原版胜利目标不匹配')
        target['Condition']['ValueB']['Value']=20
        subs=target['SubOutcomes']
        check(len(subs)==10,'原图波次目标已变化')
        for n in range(11,21):
            sub=self.new(subs[0])
            sub['Name']=f'Wave{n:02}'
            sub['Condition']['ValueB']['Value']=n
            subs.append(sub)
        trigger=next(t for t in self.d['Triggers'] if t['Identifier']=='WavesDefeated')
        check(trigger['TriggerType']==1 and not trigger['OneShot'] and trigger['Actions'][0]['VariableSUID']==48966,
              '原版计数触发器已变化')
        trigger.update(WaveTriggerToTrackSUID=self.seq['SUID'], WaveToTrackSUID=newwaves[0]['SUID'])


    def bases(self):
        layouts=self.d['BattleSlotBaseTemplates']
        check(len(layouts)==1 and layouts[0]['TemplateIdentifier']==TEMPLATE, '原图基地模板编号变化')
        if self.template is not None:
            t=self.template
            t.update(Identifier=self.tpl,BattlefieldIdentifier=self.id)
            plots=t['Plots']
            start=next(p for p in plots if p['Identifier']=='plot_hqs' and p['StartingStructures'])
            left,right=plots[1:3]
            plots[:]=[start]
            for i,(source,x,y) in enumerate([(side,*pos) for side,pos in zip((left,right,left,right),TURRETS)],1):
                pl=deepcopy(source)
                pl.update(Id=i,Position=point(x,y))
                for row in pl['StructureLegalResults']:
                    q=row['Position']
                    row['Position']=point(x+q['X']-source['Position']['X'],y+q['Y']-source['Position']['Y'])
                for ss in pl['StartingStructures']:
                    ss['BattleSlotId']=i
                plots.append(pl)
            for i,(x,y) in enumerate(HQ,1):
                pl=deepcopy(start)
                old=start['Position']
                for rel in pl['StructureLegalResults']:
                    p=rel['Position']
                    sign=1 if i<=2 else -1
                    rel['Position']=point(x+sign*(p['X']-old['X']),y+sign*(p['Y']-old['Y']))
                    if sign<0:
                        rel['Rotation']=(180+rel['Rotation'])%360
                for spawn in pl['StartingStructures']:
                    spawn['BattleSlotId']=i
                pl['Position']=point(x,y)
                if i>2:
                    pl['Rotation']=(180+pl['Rotation'])%360
                    pl['Direction']={k:-v for k,v in pl['Direction'].items()}
                if i==1:
                    plots[plots.index(start)]=pl
                else:
                    pl['Id']=max(x['Id'] for x in plots)+1
                    plots.append(pl)
        # Keep the plot reference for placement validation. Binding the original
        # single-player template leaves the three allied AI without an HQ.
        # Reserve the three layout IDs for reproducibility and create the
        # four HQ/turret pairs using one-shot native triggers at time zero.
        for _ in range(3):
            self.suid()
        self.d['BattleSlotBaseTemplates']=[]
        moves=[a for a in self.d['InstantActions'] if 'SpawnStructureByTag' in a['$type']]
        self.d['InstantActions']=[a for a in self.d['InstantActions'] if a not in moves]
        for a in moves:
            i=a['BattleSlotId']
            a['Tags'][0]['ClassRef']=a['Tags'][0]['ClassRef'].replace('Set_HQ_Starter,','Set_StarterHQ,')
            turret=self.new(a)
            turret['Tags'][0]['ClassRef']=turret['Tags'][0]['ClassRef'].replace('Set_StarterHQ,','Set_StarterFortification,')
            turret['SpawnPosition']['Position']=point(*TURRETS[i-1])
            turret['Position']=dict(turret['SpawnPosition']['Position'])
            turret['Direction']=-1.57079637 if i%2 else 1.57079637
            tr={'$type':'KingArt.BattleLib.BattlePlan.TimedScriptingTriggerConfig, KingArt.BattleLib.Public',
                'SUID':self.suid(),'Tag':4,'Identifier':f'BaseSpawn_Player{i:02}',
                'Enabled':True,'OneShot':True,'Actions':[a,turret],'ElseActions':[],
                'DelayInSeconds':0.0,'IntervalInSeconds':0.0}
            self.d['Triggers'].append(tr)

    def run(self,out,loot_path=None):
        self.field()
        self.players()
        self.opening()
        self.sequence()
        self.bases()
        import rewards
        rewards.install(self,rewards.read_table(loot_path) if loot_path else rewards.DECK)
        title=TITLE
        if self.test: title='本机演练 · 暗影军令'
        meta={'source':BASE,'title':title,
              'description':'堕落阿斯塔特侵入了通讯频道。四人同队，每人 3 军备、3 电力。抵抗骑士、格克机甲与虚空龙。19 次随机誓约，终战三路斩首。'}
        all_files={'meta.json':meta, 'battleplan.json':self.b, 'scenario.json':self.c, 'battlefield.json':self.f}
        if self.template is not None:
            all_files['config/ScriptingTemplates/BaseTemplates/'+self.tpl+'.json']=self.template
        else:
            print('Using original base template',TEMPLATE)
        dest=out/self.id
        encoded={name:json.dumps(value,ensure_ascii=False,allow_nan=False,separators=(',',':')).encode('utf8') for name,value in all_files.items()}
        dest.mkdir(exist_ok=False,parents=True)
        for name,bts in encoded.items():
            path=dest/name
            path.parent.mkdir(exist_ok=True,parents=True)
            path.write_bytes(bts)
        print(dest)
        print('Battleplan SHA-256', hashlib.sha256(encoded['battleplan.json']).hexdigest())


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    for field in ('base','waves','out'):
        parser.add_argument('--'+field,type=Path,required=True)
    parser.add_argument('--test',action='store_true',help='local development layout with reduced preparation time')
    args=parser.parse_args()
    Map(args.base,validate(read(args.waves)),args.test).run(args.out)


if __name__=='__main__':
    sys.stdout.reconfigure(encoding='utf8')
    main()
