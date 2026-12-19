"""Compile a self-contained, separate practice map from this installation's Lost Plateau.
No changes are made to base files. A fresh destination directory is required.
"""
from pathlib import Path
from copy import deepcopy
import argparse,json,hashlib,collections,math
BASE='Highlands_PrismSite_WaveDefense_01'
IDENT='Highlands_PrismSite_Custom_PrimarchTrial'
TITLE='原体试兵场 · 三位忠嗣'
LION='unit_spm_primarch_lion'
ACTORS=[
 ('G','基里曼',73084,120101),('S','圣吉列斯',73085,120102),('K','察合台可汗',31435,120103)]
SCHEDULE=[
 ('刀锋试炼',45,[(16631,['unit_nec_warrior_gaussflayer_default']*2)]),
 ('侧翼接战',18,[(481,['unit_nec_destroyerskorpekh_blades_default']*2),(16632,['unit_nec_lychguard_hyperphaseswd_default']*2)]),
 ('铠甲试炼',18,[(16631,['unit_nec_tristalker_heatray_default','unit_nec_doomstalker_standard_default']),(16632,['unit_nec_immortal_gaussblaster_default']*2)]),
 ('狮王对练',22,[(16631,[LION,'unit_spm_bladeguard_default','unit_spm_terminator_stormbolter_default'])])]
def verify(ok,why):
 if not ok:raise ValueError(why)
def read(path):return json.loads(path.read_text('utf-8-sig'))
def encode(obj):return json.dumps(obj,ensure_ascii=False,allow_nan=False,separators=(',',':')).encode('utf8')
def walk(o):
 if isinstance(o,list):
  for v in o:yield from walk(v)
 elif isinstance(o,dict):
  yield o
  for v in o.values():yield from walk(v)
def point(x,y):return {'X':float(x),'Y':float(y)}
def ty(name):return 'KingArt.BattleLib.BattlePlan.'+name+', KingArt.BattleLib.Public'
def make(src):
 c,b,f=[read(src/(nm+'.json'))for nm in ('scenario','battleplan','battlefield')]
 for t in (c,b,f):
  verify(t['Identifier']==BASE,'Expected the unmodified Lost Plateau')
  t['Identifier']=IDENT
 d=b['Data'];seq=d['WaveSequences'][0]
 c.update(ScenarioType=11,ShowInMenu=2,ShowOrder=113)
 slots=c['BattleSlotsConfig']['BattleSlotConfigs']['items']
 verify([s['BattleSlotId'] for s in slots]==[-1,0,1,2],'Unexpected playable slots')
 ally,foe=slots[-2:]
 camera=point(198,200)
 ally.update(ChosenFaction=1,DefaultFaction=1,AvailableFactions=2,CameraStartPosition=camera,CameraStartRotation=0)
 foe.update(ChosenFaction=3,DefaultFaction=3,AvailableFactions=8,IsPlayable=False)
 f['CameraStartPosition']=c['CameraStartPosition']=camera
 for slot in (ally,foe):
  if not any(row['Identifier']==LION for row in slot['ProductionWhitelist']):
   slot['ProductionWhitelist'].append(dict(Identifier=LION,Status=0))
 # Keep stock buildings, deployment and collision volumes. In a locked SM slot the original
 # builder tag has no valid target (confirmed on 7153). The action had no script dependants.
 # The other three placed squads use the stock ground-validated positions.
 acts=d['InstantActions'];original={a['SUID']:a for a in acts}
 command=next(a for a in acts if 'SpawnChosenHero' in a['$type'])
 command['SpawnPosition']['Position']=point(190,228)
 command['Position']=point(190,228)
 verify(d['NextSUID']<120100 and not any(120100<=q.get('SUID',-1)<=120103 for q in walk([c,b])),'Reserved group ID already in use')
 d['NextSUID']=120104
 def uid():
  i=d['NextSUID'];d['NextSUID']+=1;return i
 def clone(t):
  result=deepcopy(t)
  for q in walk(result):
   if q.get('SUID',-1)>=0:q['SUID']=uid()
  return result
 def group(sid,marker):
  d['ScriptGroups'].append(dict(SUID=sid,Identifier=marker,Members=[],IsInternal=False))
 def expose(t,tag):
  sid=uid();group(sid,'PT_'+tag)
  t['ScriptGroupData']=dict(Exposed=True,ScriptGroupSUID=sid)
 unbound=original.get(29290,{})
 verify('SpawnUnitByTag' in unbound.get('$type','') and 'Set_StarterBuilderUnit' in str(unbound.get('Tags')) and unbound['BattleSlotId']==1,'Unexpected opening tag')
 omit={29290,*(a[2] for a in ACTORS)}
 d['InstantActions']=[q for q in acts if q['SUID'] not in omit]
 native=[]
 for code,label,old,sid in ACTORS:
  group(sid,'PT_Trial_'+code)
  x=clone(original[old])
  for prop in ('Tags','DesiredRating'):x.pop(prop)
  x['$type']=ty('SpawnUnitScriptingActionConfig')
  pos=dict(x['SpawnPosition']['Position'])
  x.update(Position=pos,BattleSlotId=1,UnitIdentifier=LION,Direction=0.,Unaware=False,EnterCover=False,
           ScriptGroupSUIDs=[sid],UnlockForAI=False,VeterancyLevel=0,Invulnerable=False,DealNoDamage=False)
  native.append(x)
 # Spawn as a single ordered engine action sequence. All clients receive the same simulation inputs.
 d['Triggers'].append({'$type':ty('TimedScriptingTriggerConfig'),'SUID':uid(),'Tag':4,'Identifier':'PT_Trial_Deploy',
  'Enabled':True,'OneShot':True,'Actions':native,'ElseActions':[],'DelayInSeconds':1.,'IntervalInSeconds':0.})
 # The three approach lanes have stock pathing and the stock alerts. Remove any very long walk-in.
 fronts={'Necron_West':((82,190),(14,26),(104,190)),'Necron_North':((190,91),(26,14),(190,113)),'Necron_East':((298,190),(14,26),(276,190))}
 for zone in d['Spawnzones']:
  enter,rect,edge=fronts[zone['Identifier']]
  zone.update(Position=point(*enter),Bounds=point(*rect))
  marker=next(q for q in d['Triggers']if q['Identifier']=='Enemies_'+zone['Identifier'][7])
  marker.update(Position=point(*edge),Range=23.)
  marker['Actions'][0]['MarkerData']['Position']['Position']=point(*edge)
 model=seq['Waves'][0];seed=model['WaveGroups'][0];seq['Waves']=[];seq['WaveSpawns']=[]
 seq['MovementType']['TargetPosition']['Position']=point(198,200)
 expose(seq,'Trial_Sequence')
 for n,(label,delay,batches) in enumerate(SCHEDULE,1):
  wave=clone(model);wave.update(Identifier='Trial wave %02d'%n,SpawnDelay=delay,Repetitions=1,DefeatedTrigger=1,WaveGroups=[])
  expose(wave,'Wave_%02d'%n)
  wave['WaveStartMessageConfig'].update(Message=f'第 {n} / {len(SCHEDULE)} 轮    {label}',IsLocaKey=False,BattleSlotIds=[1])
  for i,(lane,units) in enumerate(batches):
   gr=clone(seed);gr.update(Identifier=f'PT_{n}_Lane_{i+1}',SpawnDelay={'Enabled':False,'Value':0.})
   expose(gr,gr['Identifier'])
   gr['SpawnPosition']['Value']['SpawnZoneSUID']=lane
   gr['WaveSpawns']=dict(Overridden=True,Value=[{'$type':ty('IdentifierWaveSpawnScriptingConfig'),'SUID':uid(),
      'UnitIdentifier':s,'OverrideStyle':{'Enabled':False,'Value':0}}for s in units])
   wave['WaveGroups'].append(gr)
  seq['Waves'].append(wave)
 target=c['TeamConfigs'][0]['Outcomes'][0]
 verify(target['Name']=='WavesFinished' and target['Condition']['ValueA']['VariableSUID']==48966,'Victory config changed')
 target['Condition']['ValueB']['Value']=len(SCHEDULE)
 target['SubOutcomes']=target['SubOutcomes'][:len(SCHEDULE)]
 counter=next(t for t in d['Triggers'] if t['Identifier']=='WavesDefeated')
 counter.update(WaveTriggerToTrackSUID=seq['SUID'],WaveToTrackSUID=seq['Waves'][0]['SUID'])
 meta={'source':BASE,'title':TITLE,'description':'单人试兵。开场指挥基里曼、圣吉列斯和察合台可汗，45 秒整队，四轮实战。末轮对阵原版狮王。三人沿用狮王的技能与数值。'}
 result={'meta.json':meta,'battleplan.json':b,'scenario.json':c,'battlefield.json':f}
 # Isolate the base template name too. Stock map references resolve against the original battlefield.
 tpl=read(src/'basetemplate.json')
 link=d['BattleSlotBaseTemplates'][0]
 verify(tpl['Identifier']==link['TemplateIdentifier'] and tpl['BattlefieldIdentifier']==BASE,'Wrong HQ template')
 tpl['Identifier']=link['TemplateIdentifier']='HL_PS_PT_3H_BP_01'
 tpl['BattlefieldIdentifier']=IDENT
 result['config/ScriptingTemplates/BaseTemplates/'+tpl['Identifier']+'.json']=tpl
 validate(result)
 return result
def validate(files):
 d=files['battleplan.json']['Data'];c=files['scenario.json'];slots=c['BattleSlotsConfig']['BattleSlotConfigs']['items']
 for f in ('scenario.json','battlefield.json','battleplan.json'):verify(files[f]['Identifier']==IDENT,'Cross-map override')
 verify('PD3_' not in str(files) and '_Custom_Defense' not in str(files),'Defense content not allowed')
 wave=d['WaveSequences'][0];verify(wave['Enabled'] and wave['BattleSlotID']==2,'AI slot')
 verify([x['BattleSlotId']for x in slots if x['IsPlayable']and x['BattleSlotId']>0]==[1],'Wrong player count')
 verify(not any('Set_StarterBuilderUnit' in str(a.get('Tags'))for a in walk(d)),'Unresolved SM opening tag')
 deployed=[a for a in walk(d)if a.get('$type')==ty('SpawnUnitScriptingActionConfig') and a['UnitIdentifier']==LION]
 verify(len(deployed)==3,'Deployment count')
 groups={k['SUID']:k['Identifier'] for k in d['ScriptGroups']}
 for a,(code,_,_,sid)in zip(deployed,ACTORS):
  verify(a['ScriptGroupSUIDs']==[sid] and groups[sid]=='PT_Trial_'+code and a['BattleSlotId']==1,'Unit identity')
  verify(a['Enabled'] and a['HealthPercent']==100 and a['Position']==a['SpawnPosition']['Position'],'Spawn validity')
  for other in deployed:
   if other!=a:verify(math.dist(a['Position'].values(),other['Position'].values())>10,'Spawn clearance')
 ids=collections.Counter(q['SUID']for q in walk(d)if q.get('SUID',-1)>0)
 verify(max(ids)<d['NextSUID'] and not [k for k,n in ids.items()if n>1],'Duplicate script IDs')
 verify(len(wave['Waves'])==len(SCHEDULE)==c['TeamConfigs'][0]['Outcomes'][0]['Condition']['ValueB']['Value'],'Win rule')
 valid={k['Identifier']for k in slots[-1]['ProductionWhitelist']}
 for index,w in enumerate(wave['Waves']):
  units=[q['UnitIdentifier']for gr in w['WaveGroups']for q in gr['WaveSpawns']['Value']]
  verify(set(units)<=valid,'Enemy whitelist '+str(set(units)-valid))
  verify(units.count(LION)==int(index==len(SCHEDULE)-1),'Control Lion')
def write(src,root):
 result=make(src)
 place=root/IDENT;place.mkdir(parents=True,exist_ok=False)
 for name,body in result.items():
  p=place/name;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(encode(body))
 print(TITLE,place,hashlib.sha256((place/'battleplan.json').read_bytes()).hexdigest())
 return place
if __name__=='__main__':
 p=argparse.ArgumentParser();p.add_argument('source',type=Path);p.add_argument('destination',type=Path);a=p.parse_args()
 write(a.source,a.destination)
