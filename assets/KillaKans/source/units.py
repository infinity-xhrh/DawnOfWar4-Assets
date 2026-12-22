from pathlib import Path
import json
for p in Path('data').glob('unit*.json'):
 if p.stem not in ['unit_ork_deffkopta_rokkit_default','unit_ork_deffdread_bigshoota_default','unit_adm_kastelan_incencomb_default','unit_ork_choppaboy_choppa_default']:continue
 d=json.loads(p.read_text('utf8'))
 print(p.stem,d['SimulationData']['Repairable'])
 r=d['references']['RefIds']
 print(' '.join(t['type']['class'] for t in r if t['type']['class'] not in ['SlotUpgradeOptionData','UpgradeSlotData'])[:550])
 for t in r:
  c=t['type']['class']
  if c in ['AbilityLinkData','ExecuteAbilityOrder']:print(c,str(t['data'])[:330])
