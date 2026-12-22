import sys,os
os.chdir(r'D:\Ai Work\MekGunz')
sys.path.insert(0,'.')
from read4 import *
sf=load('3074b60')
names={}
for i,o in sf.objects.items():
 if o.type.name=='GameObject':
  name=o.peek_name()
  if name and ('rokkit' in name or 'bigshoota' in name) and 'deffdread' in name:
   names[i]=name
for i,n in names.items():
 if n not in ['ork_deffdread_bigshoota','ork_deffdread_rokkit']:continue
 print(n)
 for c in sf.objects[i].read().m_Component:
  o=sf.objects[c.component.m_PathID]
  if o.type.name!='MonoBehaviour':continue
  keys=re.findall(rb'[\x20-\x7e]{6,}',o.get_raw_data())
  print([k.decode() for k in keys if b'rokkit' in k.lower()][:10])
 def node(idx):
  tr=sf.objects[idx].read();g=sf.objects[tr.m_GameObject.m_PathID].read()
  comps=[sf.objects[x.component.m_PathID] for x in g.m_Component]
  if 'rokkit' in g.m_Name or 'rocket' in g.m_Name:
   print(' ',g.m_Name,[o.type.name for o in comps],len(tr.m_Children))
  for c in tr.m_Children: node(c.m_PathID)
 node(sf.objects[i].read().m_Component[0].component.m_PathID)
