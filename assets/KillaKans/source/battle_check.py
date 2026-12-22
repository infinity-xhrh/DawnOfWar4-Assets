"""Assertions on recorded local skirmishes, independent of the shipping DLL."""
from pathlib import Path
import re
def plugin(path):
 rows=Path(path).read_text(encoding='utf-8-sig',errors='replace').splitlines()
 assert not any('Error' in line and 'Killa Kans' in line for line in rows)
 return '\n'.join(line.split('Killa Kans] ')[-1] for line in rows if 'Killa Kans]' in line)
def health(log,uid):
 return [(float(t),int(n),float(h)) for t,n,h in re.findall(fr'REC ([\d.]+) #{uid} (\d)/\d ([\d.]+)/',log)]
def check():
 first=plugin('trial11.log')
 regen=health(first,'384')
 assert 'Damage 384 applied=320 hp=3580' in first
 assert any(26<t<51 and n==2 and h==3900 for t,n,h in regen)
 assert 'Payment entity=384' not in first
 print('Unpaid recovery verified at full strength: 3580 -> 3900')
 log=plugin('trial12.log')
 assert 'Squad order abi_ork_general_unit_reinforcement_slow' in log
 squad=re.search(r'CHECK two left #(\d+) \(2/4\)',log)[1]
 rows=health(log,squad)
 transitions=[]
 for t,n,h in rows:
  if t<26 or transitions and n==transitions[-1][1]:continue
  transitions.append((t,n))
 assert [v for t,v in transitions]==[2,3,4],transitions
 print('Roster:',transitions)
 charges=re.findall(fr'PAID (\w+) ([\d.]+) Payment entity={squad}\b',log)
 assert [x for x in charges if x[0]=='Requisition']==[('Requisition','35.625')]*2
 assert [x for x in charges if x[0]=='Power']==[('Power','3.75')]*2
 print('Paid reinforcement:',charges)
 def members(label):
  line=next(l for l in log.splitlines() if l.startswith('CHECK '+label+' #'))
  return sorted(re.findall('ork_killakan_[a-z]+',line.split(' GEAR')[0]))
 assert members('armed')==members('final')==['ork_killakan_dakka']*3+['ork_killakan_rokkit']
 assert members('two left')==['ork_killakan_dakka']*2
 print('Recovered lost weapon:',members('final'))
 for case in [first,log]:
  assert not re.search(r'RACK .*floating=[1-9]',case)
  for flag in ('True','False'):
   assert re.search(fr'Duel .*director=True .*swing=1.00 second={flag}',case)
  assert 'Local trial finished' in case
 print('Both attack cycles and rocket visibility passed.')
 facing=plugin('trial13.log')
 assert 'Local trial finished' in facing
 rows=re.findall(r'Duel (\d+/\d+) director=True .*?nearest=(\d+) .*?dot=([-\d.]+) swing=1.00 second=(\w+)',facing)
 actors={actor for actor,_,_,_ in rows}
 assert len(actors)>=2
 for actor in actors:
  assert {clip for unit,_,dot,clip in rows if unit==actor and float(dot)>.9}=={'True','False'}
 print('Both walkers turned toward enemies during both attack clips.')
if __name__=='__main__':check()
