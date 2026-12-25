"""Read-only Wraithknight comparison. Python 3.9+, standard library.
Prints metadata to stdout. Never writes to game files. Not a mesh exporter.
"""
import sys
sys.dont_write_bytecode=True
import hashlib, json, struct, argparse, collections, math
from pathlib import Path
if not __debug__:
    raise SystemExit("Use standard Python without -O")
from extract import z, records
import zlib
class SGA:
 def __init__(self, path):
  self.s=z.open(next(n for n in z.namelist() if n.endswith("/DoW3/archives/"+path.name)))
  self.entries={p:(pos,n,m) for pos,n,m,p in records(self.s) if '/wraithknight/' in p}
 def read(self,rec):
  pos,n,m=rec
  self.s.seek(pos)
  b=self.s.read(n)
  if n!=m:b=zlib.decompress(b)
  assert len(b)==m
  return b

SHA=lambda b:hashlib.sha256(b).hexdigest()
def compact(x):
    return json.dumps(x,sort_keys=True,separators=(',',':'),ensure_ascii=False).encode('utf8')
def fingerprint(x):
    return SHA(compact(x))
def unpack(fmt,b,off):
    return struct.unpack_from('<'+fmt,b,off)
def uint(b,off):
    return unpack('I',b,off)[0]
def walk(b,lo,hi,parent=()):
    assert len(parent)<32
    i=lo
    prev=None
    while i<hi:
        typ,tag,ver,n,L=unpack('4s4sIII',b,i)
        k=i+20+L
        end=k+n
        assert end<=hi and typ in (b'FOLD',b'DATA')
        ident=tag.decode('ascii')
        label=b[i+20:k].rstrip(b'\0').decode()
        path=parent+(ident,)
        yield path,typ,i,k,end,ver,label,prev
        if typ==b'FOLD':
            yield from walk(b,k,end,path)
        prev=ident
        i=end
    assert i==hi

def swap_check(b):
    # Reverse the two complete MESH children and the corresponding NODE children.
    root=('MODL','MESH','MGRP')
    spans=[(i,end,path[-1]) for path,typ,i,k,end,ver,lab,pr in walk(b,24,len(b)) if path[:-1]==root]
    assert [x[2] for x in spans]==['MESH','MESH','NODE','NODE']
    assert all(x[1]==y[0] for x,y in zip(spans,spans[1:]))
    def swapped(order):
        alt=b[:spans[0][0]]+b''.join(b[spans[j][0]:spans[j][1]] for j in order)+b[spans[-1][1]:]
        assert len(b)==len(alt)
        return alt
    alt=swapped([1,0,3,2])
    heads=[i for path,typ,i,k,end,ver,lab,pr in walk(alt,24,len(alt)) if path[-2:]==('MRGM','DATA') and pr!='MRFM']
    return dict(original=SHA(b),ranges=[[i,j,kind,SHA(b[i:j])] for i,j,kind in spans],
                mesh_only=SHA(swapped([1,0,2,3])),mesh_and_node=SHA(alt),new_headers=heads)

def read_group(raw,version,folder):
    p=0
    def pull(n):
        nonlocal p
        assert 0<=n<=len(raw)-p
        p+=n
        return raw[p-n:p]
    def number():return int.from_bytes(pull(4),'little')
    def string():return pull(number()).rstrip(b'\0').decode()
    def tris(n):
        assert n%3==0 and n>0
        return list(struct.iter_unpack('<HHH',pull(n*2)))
    groups=[]
    if version==8:
        assert pull(1)==b'\0'
        parts=number()
        assert 1<=parts<=16
        for _ in range(parts):
            fs=tris(number())
            pull(13)
            groups.append((string(),fs))
    else:assert version==5
    nfields=number()
    assert 1<=nfields<=16
    decl=list(struct.iter_unpack('<III',pull(12*nfields)))
    attrs={}
    width=0
    for sem,middle,kind in decl:
        assert middle==4 and sem not in attrs
        assert (sem==0 and kind==4) or (1<=sem<=5 and kind==2) or (8<=sem<=10 and kind==3)
        attrs[sem]=width
        width+={4:12,2:4,3:8}[kind]
    nv,stride=number(),number()
    assert stride==width and set(attrs)>={0,1,2,3,8}
    vb=pull(nv*stride)
    if version==5:
        first,n,primitive,n2=struct.unpack('<4I',pull(16))
        assert first==0 and primitive==3 and n==n2
        groups.append((folder,tris(n)))
    else:assert number()==3
    material=string()
    names=[]; mats={}
    nb=number()
    assert 0<nb<=256
    for _ in range(nb):
        pair=pull(96)
        bone=string()
        assert bone not in mats
        names.append(bone);mats[bone]=SHA(pair)
    for group,faces in groups:
        used=sorted(set(i for tri in faces for i in tri))
        assert used and max(used)<nv
        corners={}; influence=collections.Counter(); active=set()
        triple=collections.Counter(); min_weights=[]
        for i in used:
            v=vb[i*stride:(i+1)*stride]
            def a(k,n):return v[attrs[k]:attrs[k]+n]
            ids=a(1,4);w=a(2,4)
            assert sum(w)==255
            skin=sorted((names[ids[j]],w[k]) for j,k in enumerate((2,1,0,3)) if w[k])
            influence[len(skin)]+=1
            if len(skin)==3:
                triple[' + '.join(n for n,w in skin)]+=1
                min_weights.append(min(w for n,w in skin))
            active.update(x[0] for x in skin)
            # Encoded positions, all float UVs, 3 stored normal bytes (no pad), positive weights by bone name.
            c=a(0,12)+b''.join(a(x,8) for x in (8,9,10) if x in attrs)+a(3,3)+compact(skin)
            corners[i]=hashlib.sha256(c).digest()
        # Preserve winding and multiplicity, ignore vertex IDs and triangle listing order.
        oriented=[]
        for i,j,k in faces:
            a1,b1,c1=corners[i],corners[j],corners[k]
            oriented.append(min(a1+b1+c1,b1+c1+a1,c1+a1+b1))
        yield group,dict(used=len(used),stream_vertices=nv,triangles=len(faces),stride=stride,
             uv_layers=sum(k in attrs for k in [8,9,10]),bones=len(active),influences={str(n):v for n,v in sorted(influence.items())},
             triple_groups=dict(triple),smallest_of_three_range=[min(min_weights),max(min_weights)] if min_weights else [],
             oriented_sha256=SHA(b''.join(sorted(oriented))),material=material,
             bone_matrix_sha256=fingerprint({name:mats[name] for name in sorted(active)}),
             raw_stream_sha256=SHA(raw),uninterpreted_tail_bytes=len(raw)-p)

def mesh(b):
    assert b[:24]==b'Relic Chunky\r\n\x1a\x00'+struct.pack('<2I',4,1)
    root=('MODL','MESH','MGRP','MESH')
    folders={};groups={}
    for path,typ,i,k,end,ver,lab,pr in walk(b,24,len(b)):
        if typ==b'FOLD':folders[path]=lab
        if path[:-2]!=root or path[-1]!='DATA' or path[-2] not in ('MRGM','TRIM') or pr=='MRFM':continue
        assert (path[-2],ver) in [('MRGM',8),('TRIM',5)]
        for n,r in read_group(b[k:end],ver,folders[path[:-1]]):
            assert n not in groups
            groups[n]=dict(header=i,version=ver,**r)
    assert groups
    return groups

def rhka(b):
    assert b[:8]==bytes.fromhex('57e0e05710c0c010') and b[16:18]==b'\x08\x01' and uint(b,20)==3
    sections={}
    for i in (64,128,192):
        name=b[i:i+16].split(b'\0')[0].decode()
        sections[name]=unpack('7I',b,i+20)
    cl=sections['__classnames__'][0]
    off,local,glob,virt,exp,imp,end=sections['__data__']
    assert off+end<=len(b) and 0<=local<=glob<=virt<=exp<=imp<=end
    d=b[off:off+end]
    def rows(a,z,n):
        for p in range(a,z-n*4+1,n*4):
            row=unpack(str(n)+'I',d,p)
            if row[0]==0xffffffff:break
            yield row
    L=dict(rows(local,glob,2))
    G={s:t for s,idx,t in rows(glob,virt,3) if idx==2}
    V={s:b[cl+t:b.index(0,cl+t)].decode() for s,idx,t in rows(virt,exp,3) if idx==0}
    def name(k):
        p=L[k]
        return d[p:d.index(0,p,local)].decode('utf8')
    def u(k):return uint(d,k)
    def block(p,n):
        assert 0<=p<=p+n<=local
        return d[p:p+n]
    root,=[s for s in V if V[s]=='HavokAnimSet']
    clips={};order=[]
    for i in range(u(root+32)):
        rec=L[root+24]+24*i
        key=name(rec)
        assert key not in clips
        order.append(key)
        bind=G[rec+8];sk=G[rec+16];anim=G[bind+24]
        assert (V[bind],V[sk],V[anim])==('hkaAnimationBinding','hkaSkeleton','hkaQuantizedAnimation')
        count=u(sk+32)
        assert 0<count<=4096 and u(sk+48)==u(sk+64)==count
        names=[name(L[sk+40]+16*i) for i in range(count)]
        parents=unpack(str(count)+'h',d,L[sk+24])
        assert all(-1<=p<count for p in parents)
        poses=[SHA(block(L[sk+56]+48*j,48)) for j in range(count)]
        n=u(bind+40)
        trackmap=unpack(str(n)+'h',d,L[bind+32]) if n else []
        blob=block(L[anim+56],u(anim+64))
        hsize,numb,nfloat,frames=unpack('4H',blob,0)
        stride=unpack('H',blob,28)[0]
        stop=hsize+frames*stride
        assert stop<=len(blob)
        clips[key]=dict(duration=unpack('f',d,anim+20)[0],frames=frames,tracks=u(anim+24),
            skeleton_bones=count,quant_bones=numb,quant_floats=nfloat,
            hierarchy=fingerprint([names,parents]),ref_pose=fingerprint(poses),
            binding_map=fingerprint(trackmap),binding_byte_80=d[bind+80],
            quant_bytes=len(blob),quant_blob=SHA(blob),quant_header=SHA(blob[:hsize]),
            frame_region=SHA(blob[hsize:stop]),trailing=SHA(blob[stop:]),
            has_reference_frame=anim+32 in G)
    return dict(file_sha256=SHA(b),bytes=len(b),order=order,clips=clips,
        sections={n:SHA(b[s[0]:s[0]+s[-1]]) for n,s in sections.items()})

def measure(root):
    unit='art/armies/eldar/troops/wraithknight/'
    parts=['armour/wraithknight_standard_common']+['weapons_ranged/wraithcannon_standard_common_'+x for x in ('left','right')]
    result={};groups={}
    for pack in ('ArtHigh','ArtLow'):
        a=SGA(root/(pack+'.sga'))
        table={}; groups[pack]={}
        for p in parts:
            fn=p.split('/')[-1]+'.rgm'
            b=a.read(a.entries[unit+p+'/'+fn])
            data=mesh(b)
            table[fn]=dict(sha256=SHA(b),size=len(b))
            if pack=='ArtHigh' and p.startswith('armour/'):
                result['body_order']=swap_check(b)
            for k,v in data.items():
                assert k not in groups[pack]
                groups[pack][k]=v
        result[pack]=dict(members=table,groups=groups[pack])
    hi,lo=groups['ArtHigh'],groups['ArtLow']
    assert set(hi)==set(lo) and len(hi)==6
    result['comparison']={k:{f:hi[k][f]==lo[k][f] for f in ['used','triangles','oriented_sha256','bone_matrix_sha256','material','triple_groups','smallest_of_three_range']} for k in sorted(hi)}
    a=SGA(root/'ArtEldar.sga')
    result['rhka']=rhka(a.read(a.entries[unit+'archetypes/wraithknight_2range/wraithknight_2range.rhka']))
    return result

def compare(base,cur):
    prior=base['body_order']
    new=cur['body_order']['original']
    print('ArtHigh body:',new)
    print('Exact original:',new==prior['original'],'Exact MESH+NODE reorder:',new==prior['mesh_and_node'])
    for k in ('ArtHigh','ArtLow'):
        print(k,'changed member(s):',[p for p in cur[k]['members'] if base[k]['members'].get(p)!=cur[k]['members'][p]])
        for group,values in cur[k]['groups'].items():
            other=base[k]['groups'].get(group,{})
            changes=[tag for tag in values if values[tag]!=other.get(tag)]
            print(k,group,', '.join(changes) or 'MATCH')
    print('This machine, High vs Low:',{n:[k for k,v in r.items() if not v] for n,r in cur['comparison'].items()})
    a=base['rhka'];b=cur['rhka']
    print('RHKA:',b['file_sha256'])
    print('Same clip order:',a['order']==b['order'])
    print('Changed RHKA sections:',[k for k in b['sections'] if b['sections'][k]!=a['sections'].get(k)])
    matched=0
    for name in sorted(set(a['clips'])|set(b['clips'])):
        if name not in a['clips'] or name not in b['clips']:
            print('Unpaired:',name)
            continue
        diff=[k for k,v in b['clips'][name].items() if a['clips'][name].get(k)!=v]
        if diff:print(name,', '.join(diff))
        else:matched+=1
    print('Clips matching the selected fields:',matched,'/',len(a['clips']),'reference entries')
if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('archives',type=Path)
    ap.add_argument('--json',action='store_true')
    args=ap.parse_args()
    cur=measure(args.archives)
    if args.json: print(json.dumps(cur,indent=2,sort_keys=True,ensure_ascii=False))
    else:compare(json.loads(Path(__file__).with_name('baseline.json').read_text('utf-8-sig')),cur)

