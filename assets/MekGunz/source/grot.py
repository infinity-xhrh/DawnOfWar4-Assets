from read4 import *
sf=load("45270")
for o in sf.objects.values():
 if o.type.name=="Texture2D" and re.match('ork_gretchin_LOD0_(BaseColorMap|MaskMap|NormalMap)',o.peek_name()):
  m=o.read();print(m.m_Name,m.m_Width,m.m_Height);m.image.save("src/"+m.m_Name+".png")
sf=load("0962c")
m=sf.objects[2021505250994790404].read()
h=MeshHandler(m);h.process()
v=np.array(h.m_Vertices)[:,:3]
ix=np.array(h.m_BoneIndices)
w=np.array(h.m_BoneWeights)
ids=ix[np.arange(len(ix)),w.argmax(1)]
for j in sorted(set(ids)):
 q=v[ids==j]
 print(j,len(q),q.mean(0).round(2))
np.savez("src/crew",v=v,no=np.array(h.m_Normals)[:,:3],tri=h.get_triangles()[0],uv=np.array(h.m_UV0)[:,:2],bone=ids)

