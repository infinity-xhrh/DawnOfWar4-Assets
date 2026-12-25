"""Measure loss when discarding third influences on unmodified source RGM. No mesh export."""
from motion import *
import rgm,json
s,faces=next((s,f) for s in rgm.read_rgm("src3/wraithknight_standard_common.rgm")[1] for group,f in s.parts if group.startswith("geo_"))
pal=s.meta['palette']
ids=np.array([i for i in np.unique(faces) if len(s.vertex(i)[3])==3])
assert len(ids)==88
v=np.array([s.vertex(i)[0] for i in ids])
infs=[sorted(s.vertex(i)[3],key=lambda a:-a[1]) for i in ids]
idx=np.array([[j for j,w in lst] for lst in infs])
w=np.array([[w for j,w in lst] for lst in infs],float)
assert (w.sum(1)==255).all()
trans=np.array([[np.array(pal[j]['matrix_a']).reshape(4,3).T for j in row] for row in idx])
local=np.einsum('vbij,vbi->vbj',trans[:,:,:,:3],v[:,None,:]-trans[:,:,:,3])
out={'vertex_count':len(ids),'vertex_4632':[[pal[j]['name'],int(ww)] for j,ww in infs[list(ids).index(4632)]],'clips':{}}
for i in [28,12,11,30,29,9,42,43]:
 key,names,_,poses=parse(i)
 bones=np.array([[names.index(pal[j]['name']) for j in row] for row in idx])
 mat=poses[:,bones]
 pp=np.einsum('fvbij,vbj->fvbi',mat[:,:,:,:3,:3],local)+mat[:,:,:,:3,3]
 full=(pp*w[None,:,:,None]).sum(2)/255.
 low=(pp[:,:,:2]*w[None,:,:2,None]).sum(2)/w[:,:2].sum(1)[None,:,None]
 dist=np.linalg.norm(full-low,axis=2)
 t,j=np.unravel_index(dist.argmax(),dist.shape)
 out['clips'][key]={'frames':int(len(poses)),'peak':float(dist.max()),'rms':float(np.sqrt((dist**2).mean())),'vertex':int(ids[j]),'frame0':int(t)}
Path('reply/weights.json').write_text(json.dumps(out,indent=2),'utf8')
print(out)
