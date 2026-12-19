"""Compile a local DoW IV Oath Guard defence export and an editable 20-wave JSON roster.

Python 3.9+. Requires DoW4CustomMaps. The card interface uses OathGuard.dll.
Generates one new child directory under --out and refuses to overwrite existing maps.
"""
from pathlib import Path
from copy import deepcopy
from collections import Counter, defaultdict
import argparse, hashlib, json, sys

BASE = 'Highlands_PrismSite_WaveDefense_01'
TEMPLATE = 'HL_PS_WD_01_BP_Template_01'
IDENTIFIER = 'Highlands_PrismSite_Custom_Oath20'
LANES = {'左路': 481, '中路': 16631, '右路': 16632}
LION = 'unit_spm_primarch_lion'
UNITS = {
    'unit_nec_warrior_gaussflayer_default': 10,
    'unit_nec_immortal_gaussblaster_default': 5,
    'unit_nec_destroyerskorpekh_blades_default': 3,
    'unit_nec_deathmark_disintegrator_default': 5,
    'unit_nec_lychguard_hyperphaseswd_default': 5,
    'unit_nec_wraith_claws_default': 3,
    'unit_nec_spyder_claws_default': 1,
    'unit_nec_tristalker_heatray_default': 1,
    'unit_nec_doomstalker_standard_default': 1,
    'unit_nec_monolith_gaussfluxarcs_default': 1,
    'unit_adm_ironstrider_cognisauto_default': 1,
    'unit_spm_bladeguard_default': 3,
    'unit_ork_flashgitz_snazzgun_default': 5,
    'unit_spm_dreadnoughtrdm_onsgatling_default': 1,
    'unit_spm_terminator_stormbolter_default': 5,
    'unit_spm_repulsorexec_plasmainci_default': 1,
    LION: 1,
}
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
TITLE='誓约高原 · 四人守城 · 20 波'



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
        check(sum(r['count'] for r in group) <= 40, f'第 {n} 波超过 40 队')
        check(sum(r['count']*UNITS[r['unit']] for r in group) <= 180, f'第 {n} 波超过 180 个模型')
        check(any(r['delay'] == 0 for r in group), f'第 {n} 波应至少有一组延迟为 0 秒')
    lion=[row for group in waves.values() for row in group if row['unit']==LION]
    check(len(lion)==1 and lion[0]['count']==1 and lion[0]['wave']==20,
          '请在第 20 波保留一位莱昂·艾尔庄森，其他波次不可重复放置。')
    return waves


class Map:
    def __init__(self, base, waves, test=False):
        self.test = test
        self.id = IDENTIFIER + ('_Dev' if test else '')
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
        # This named campaign unit is loaded from the player's own base game.
        if not any(x['Identifier']==LION for x in roster):
            roster.append({'Identifier':LION,'Status':0})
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
        for n in range(1,21):
            rows=self.waves[n]
            # Compile to engine-native objects. All clients consume the same
            # deterministic configuration on the simulation clock.
            wave=self.new(waves[0])
            wave.update(Identifier=f'Wave {n:02}', SpawnDelay=(5 if self.test else rows[0]['prep']),
                        DefeatedTrigger=1, Repetitions=1, WaveGroups=[])
            self.expose(wave,f'Defense4_Wave{n:02}')
            msg=wave['WaveStartMessageConfig']
            msg.update(Message=f'誓约高原   第 {n} / 20 波',IsLocaKey=False,BattleSlotIds=[-1,0,1,2,3,4,5])
            by_entry=defaultdict(list)
            for r in rows:
                by_entry[(r['delay'],LANES[r['lane']],r['unit']==LION)].extend([r['unit']]*r['count'])
            if self.test and n<20:
                by_entry={(0,(481,16631,16632)[(n-1)%3],False):['unit_nec_warrior_gaussflayer_default']}
            for index,((offset,zone,is_lion),units) in enumerate(sorted(by_entry.items()),1):
                gr=self.new(group_base)
                gr['Identifier']=f'W{n:02}_G{index:02}'
                self.expose(gr,'Defense4_'+gr['Identifier'])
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
        if self.test: title='本机演练 · 誓约校验'
        meta={'source':BASE,'title':title,
              'description':'A 至 D 四人同队，每人 3 军备点、3 电力点。守住前 19 波，每波各自三选一。第 20 波迎战狮王莱昂·艾尔庄森。'}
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
    parser.add_argument('--test',action='store_true',help='local test only, short delay and one squad per wave before the final assault')
    args=parser.parse_args()
    Map(args.base,validate(read(args.waves)),args.test).run(args.out)


if __name__=='__main__':
    sys.stdout.reconfigure(encoding='utf8')
    main()
