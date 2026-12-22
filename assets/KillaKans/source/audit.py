"""Check shipping files and verify that no automatic trial is in the release."""
import zipfile,gzip,struct
from pathlib import Path
import numpy as np
from rigdata import read_rig,read_weights
base=Path(__file__).parent
with zipfile.ZipFile(base/'KillaKans-1.1.0.zip') as z:
 assert len(z.namelist())==5
 for p in z.namelist():
  item=Path(p)
  assert item.parent==Path("KillaKans")
  assert z.read(p)==(base/'release'/item).read_bytes()
 dll=z.read('KillaKans/KillaKans.dll')
 for s in ['test.once','Trial error','Clicked rocket','Trial finished','SpawnStructure','StartSinglePlayerGameAsync']:
  assert s.encode('utf-16le') not in dll and s.encode() not in dll
 with gzip.open(z.open('KillaKans/Kans.mesh')) as f:
  bind,tracks=read_rig(f)
  for n in range(11):
   k,x,y,z,v,l=struct.unpack('<12s3fii',f.read(32))
   k=k.rstrip(b'\0').decode()
   data=np.frombuffer(f.read(v*32),'<f').reshape(-1,8)
   t=np.frombuffer(f.read(l*4),'<i').reshape(-1,3)
   read_weights(f,v)
   if k=='Salvo':
    assert len(t)==312 and len(data)==282
    print('Loaded rocket heads',len(t)//104)
   if k=='Rokkit':assert len(t)==784
   tri=data[t,:3]
   normal=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
   score=(normal*data[t,3:6].mean(1)).sum(1)
   assert (score>0).mean()>.88,(k,(score>0).mean())
print('Release binary, archive, geometry and normals checked')
