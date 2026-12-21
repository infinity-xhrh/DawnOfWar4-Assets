"""Rebuild four gameplay LODs from the same primitives and pivots as the close model."""
from pathlib import Path
import struct, gzip
here=Path(__file__).resolve().parent
base=(here/'ironjaw.py').read_text(encoding='utf-8-sig').split('def output():')[0]
base=base.replace(' vs,fs,ms=data[(part,bev)]',''' vs,fs,ms=data[(part,bev)]
 if mat not in (L,E,F):
  cap=limit * (.48 if part in ('head_JNT','jaw_JNT') else .69 if part in ('L_elbow_JNT',) else 1)
  if part.startswith("rocket_"):cap=min(cap,.20)
  if part=="back_JNT" and max(v[2] for v in verts)>9.23:cap=min(cap,.149)
  if part=="hip_JNT" and min(v[1] for v in verts)<-3.57 and max(v[2] for v in verts)>5.24:cap=min(cap,.266)
  if part=="R_elbow_JNT" and min(v[1] for v in verts)<-2.845 and max(v[2] for v in verts)>3.81:cap=min(cap,.189)
  if part=="head_JNT":cap=min(cap,.182)
  if part=="jaw_JNT":cap=min(cap,.163)
  size=sorted(max(axis)-min(axis) for axis in zip(*verts))
  if size[2] < cap or (size[1]<cap*.44 and size[2]<cap*2.7):return
 pass''')
base=base.replace(" a,b=V(a),V(b);q=", """ n=min(n,segments if r>.27 else small)
 a,b=V(a),V(b);q=""").replace(" count=n if end-start"," n=min(n,segments+2)\n count=n if end-start")
base=base.replace(" vs=[];fs=[];c=8"," vs=[];fs=[];c=4\n if r<limit*.18:return\n collars=False").replace(" wire([V(p)", " d=min(d,steps)\n wire([V(p)")
base=base.replace(" if washer:disk"," if r<limit*.68:return\n if False:disk")
with gzip.open(here/'levels12.lod','wb',compresslevel=4) as outFile:
 outFile.write(struct.pack('<4sii', b'LOD7',4,15))
 for level,(limit,segments,small,steps) in enumerate(((.127,16,9,9),(.273,10,6,6),(.487,7,5,4),(.67,6,4,3)),1):
  scope=dict(__file__=__file__,limit=limit,segments=segments,small=small,steps=steps)
  exec(compile(base,'foundry.py','exec'),scope)
  assert len(scope['roles'])==15
  print('Detail',level, flush=True)
  for k in scope['roles']:
   ob=scope['make'](k,0)
   outFile.write(struct.pack('<24s3f',k.encode(),*scope['engine'](scope['frames'][k])))
   scope['write_mesh'](ob,outFile)
