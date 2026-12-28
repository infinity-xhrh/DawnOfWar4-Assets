"""Export the adapted Phantom, including skin and motion, to a single glTF 2.0 file.
Run from the PhantomTitan directory after bake.py. Requires numpy.
"""
import gzip, io, json, math, struct
from pathlib import Path
import numpy as np

mesh=io.BytesIO(gzip.decompress(Path("payload/Phantom.mesh").read_bytes()))
def read(fmt):
    return struct.unpack('<'+fmt,mesh.read(struct.calcsize('<'+fmt)))
def floats(shape):
    return np.frombuffer(mesh.read(int(np.prod(shape))*4),'<f4').reshape(shape).copy()
assert read('4siii')==(b'PHT1',67,6,3)
bones=[read('32si3f') for i in range(67)]
pos=np.array([b[2:] for b in bones])
clips=[floats((read('i')[0],67,7)) for i in range(6)]
gun=[floats((23,)) for _ in range(2)]
g={'asset':{'version':'2.0','generator':'Phantom Titan 1.2.0 / model study'},'scene':0,
   'scenes':[{'name':'Phantom Titan','nodes':[0,67]}],
   'nodes':[],'meshes':[{'name':'Phantom Titan','primitives':[]}],
   'materials':[],'textures':[],'images':[],'skins':[],'animations':[],
   'accessors':[],'bufferViews':[]}
data=bytearray()
def append(key,value):
    g[key].append(value)
    return len(g[key])-1
def buffer(binary):
    while len(data)%4:data.append(0)
    i=append('bufferViews',dict(buffer=0,byteOffset=len(data),byteLength=len(binary)))
    data.extend(binary)
    return i
def acc(a,kind,dtype='<f4',bounds=False):
    a=np.ascontiguousarray(a,dtype=dtype)
    obj=dict(bufferView=buffer(a.tobytes()),count=len(a),componentType={'<f4':5126,'<u2':5123,'u1':5121}[dtype],type=kind)
    if bounds:
        obj.update(min=a.reshape(len(a),-1).min(0).tolist(),max=a.reshape(len(a),-1).max(0).tolist())
    return append('accessors',obj)

for clip in clips:
    q=clip[:,:,3:]
    q/=np.linalg.norm(q,axis=-1,keepdims=True)
    for i in range(1,len(q)):
        q[i,(q[i]*q[i-1]).sum(-1)<0]*=-1
for j,b in enumerate(bones):
    v=clips[0][0,j]
    node=dict(name=b[0].rstrip(b'\0').decode(),translation=v[:3].tolist(),rotation=v[3:].tolist())
    children=[i for i,row in enumerate(bones) if row[1]==j]
    if children:node['children']=children
    append('nodes',node)
append('nodes',dict(name='Phantom Titan',mesh=0,skin=0))
ibm=np.repeat(np.eye(4)[None,:,:],67,axis=0)
ibm[:,3,:3]=-pos # glTF uses column-major storage
append('skins',dict(name='Walker',joints=list(range(67)),skeleton=0,inverseBindMatrices=acc(ibm,'MAT4')))
labels=['Alaitoc Standard','Wraithcannon L','Wraithcannon R']
tris=triples=0
for i,label in enumerate(labels):
    n,m=read('ii')
    a=floats((n,8))
    ix=np.frombuffer(mesh.read(m*4),'<u4')
    sk=np.frombuffer(mesh.read(n*8),'u1').reshape(n,8)
    assert ix.max()<n<65535 and (sk[:,4:].sum(1)==255).all() and sk[:,:4].max()<67
    assert (np.linalg.norm(a[:,3:6],axis=1)>.99).all()
    a[:,3:6]/=np.linalg.norm(a[:,3:6],axis=1,keepdims=True)
    a[:,7]=1-a[:,7]
    attr=dict(POSITION=acc(a[:,:3],'VEC3',bounds=True),NORMAL=acc(a[:,3:6],'VEC3'),
              TEXCOORD_0=acc(a[:,6:8],'VEC2'),JOINTS_0=acc(sk[:,:4],'VEC4','u1'),WEIGHTS_0=acc(sk[:,4:]/255,'VEC4'))
    g['meshes'][0]['primitives'].append(dict(attributes=attr,indices=acc(ix,'SCALAR','<u2'),material=i))
    tris+=m//3
    triples+=int((sk[:,6]>0).sum())
folder=Path("Checks/Original/base")
g['extensionsUsed']=['KHR_materials_clearcoat']
for i,label in enumerate(labels):
    def ppm(key,path):
        image=append('images',dict(name=label+' / '+key,bufferView=buffer(path.read_bytes()),mimeType='image/png'))
        return dict(index=append('textures',dict(source=image)))
    pbr=dict(metallicFactor=1.,roughnessFactor=1.,baseColorTexture=ppm('Paint',Path(f'preview{i}.png')),
             metallicRoughnessTexture=ppm('Metallic Roughness',folder/f'metalrough{i}.png'))
    mat=dict(name=label,pbrMetallicRoughness=pbr,
             normalTexture=dict(**ppm('Tangent normal',folder/f'normal{i}.png'),scale=.84),
             emissiveTexture=ppm('Glow',folder/f'emission{i}.png'),emissiveFactor=[1.,1.,1.],
             extensions={'KHR_materials_clearcoat':{'clearcoatFactor':.2,'clearcoatRoughnessFactor':.03}})
    append('materials',mat)
assert not mesh.read() and tris==18518 and triples==88
for j,barrel in enumerate((25,48)):
    clip=clips[5][:17].copy()
    axis=gun[j][3:6]
    arm=clip[:,barrel]
    v=arm[:,3:6]
    t=2*np.cross(v,axis)
    arm[:,:3]-=gun[j][6:,None]*(axis+arm[:,6,None]*t+np.cross(v,t))
    clips.append(clip)
for name,clip in zip(['Idle','Walk','Reverse','Stomp A','Stomp B','Aim','Distortion recoil','Pulsar recoil'],clips):
    time=acc(np.arange(len(clip))/30,'SCALAR',bounds=True)
    anim=dict(name=name,samplers=[],channels=[])
    for j in range(67):
        for path,val,kind in [('translation',clip[:,j,:3],'VEC3'),('rotation',clip[:,j,3:],'VEC4')]:
            k=len(anim['samplers'])
            anim['samplers'].append(dict(input=time,output=acc(val,kind),interpolation='LINEAR'))
            anim['channels'].append(dict(sampler=k,target=dict(node=j,path=path)))
    append('animations',anim)
g['buffers']=[dict(byteLength=len(data))]
def pad(s,c):return s+c*((-len(s))%4)
raw=pad(json.dumps(g,ensure_ascii=False,separators=(',',':'),allow_nan=False).encode(),' '.encode())
binpart=pad(bytes(data),b'\0')
out=Path('PhantomTitan-1.2.0.glb')
out.write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(raw)+len(binpart),len(raw),0x4e4f534a)+raw+struct.pack('<II',len(binpart),0x004e4942)+binpart)
print(out,out.stat().st_size,'bytes',tris,'triangles',triples,'triple weights',len(clips),'clips')
