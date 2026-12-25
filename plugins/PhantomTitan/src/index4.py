import sys
sys.path.insert(0,r'D:\Ai Work\MorkWorkshop')
from sources import *
for p in root.glob('*.bundle'):
 with p.open("rb") as f:
  b=Bundle(f)
  for cid,off,sz in objects(b):
   if cid!=142:continue
   a=[x.decode() for x in re.findall(rb'[\w./-]*(?:bdg_...?_hq|unit_...?_dreadnought|unit_...?_knightcastellan|intercessor|redemptor|ballistus|unit_sm_|unit_spm_|wpn_adm_knight)[\w./-]*',b.at(off,sz),re.I)]
   for x in a:print(p.name,x)



