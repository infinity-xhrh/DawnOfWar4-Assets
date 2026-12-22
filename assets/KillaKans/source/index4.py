import sys
sys.path.insert(0,r'D:\Ai Work\MorkWorkshop')
from sources import *
for p in root.glob('*.bundle'):
 with p.open("rb") as f:
  b=Bundle(f)
  for cid,off,sz in objects(b):
   if cid!=142:continue
   a=[x.decode() for x in re.findall(rb'[\w./-]*(?:kastel|kastal|deffdread|deff_dread|killa_?kan|kill_kan|bdg_ork_production3|unit_adm_|upg_ork_|wpn_ork_)[\w./-]*',b.at(off,sz),re.I)]
   for x in a:print(p.name,x)


