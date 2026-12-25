import sys,os,json
from pathlib import Path
base=Path(__file__).resolve().parent/'configs'
base.mkdir(exist_ok=True)
os.chdir(r'D:\Ai Work\MekGunz')
sys.path.insert(0,'.')
from read4 import *
for k in sys.argv[1:]:
 sf=load(k)
 print(k,len(sf.objects),sf._enable_type_tree)
 for o in sf.objects.values():
  if o.type.name!="MonoBehaviour":continue
  n=o.peek_name()
  if not n:continue
  with (base/'ids').open('a') as f:print(o.path_id,n,file=f)
  if not re.search(r'knightcastellan|dreadnoughtrdm|bdg_spm_hq|wpn_spm_repulsorexec|prjctl_spm_dread|bdg_spm_production|unit_spm_invictor',n,re.I):continue
  a=o.read_typetree()
  (base/(n+'.json')).write_text(json.dumps(a,indent=1,ensure_ascii=False),encoding='utf8')
  print(n)

