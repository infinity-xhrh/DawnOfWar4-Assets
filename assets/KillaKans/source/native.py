import sys,os,json
from pathlib import Path
base=Path(__file__).resolve().parent/'data'
os.chdir(r'D:\Ai Work\MekGunz')
sys.path.insert(0,'.')
from read4 import *
lookup={s[1].lower():s[0] for s in (l.split() for l in open('all.txt')) if len(s)==2}
for k in sys.argv[1:]:
 sf=load(k)
 print(k,len(sf.objects),[(i+1,lookup.get(e.path.split('/')[-1].lower(),e.path)) for i,e in enumerate(sf.externals)][:16])
 for o in sf.objects.values():
  if o.type.name!='MonoBehaviour':continue
  n=o.peek_name()
  if not n:continue
  if not re.search(r'^unit_ork_(choppaboy_choppa_default|deffkopta_rokkit_default)|reinfor|^vehicle_.*(kastel|deffkopta|deffdread)|general_.*(regen|heal|repair)',n,re.I):continue
  a=o.read_typetree()
  (base/(n+'.json')).write_text(json.dumps(a,indent=1,ensure_ascii=False),encoding='utf8')
  print(n,o.path_id)
