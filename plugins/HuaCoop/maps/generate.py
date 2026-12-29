"""Derive RC1's two map edits and a peer-readable wave sheet from 1.0.0."""
from pathlib import Path
from collections import Counter, defaultdict
import argparse,base64,csv,hashlib,json,re,struct,zlib,io

CODE=Path(__file__).resolve().parents[1]
ID='Highlands_PrismSite_Custom_Trinity'
TITLE='誓约高原 · 三原体围城 · 突变'
ALLY={'K':('特战小子',1),'T':('坦爆小子',6),'M':('疯狂机甲',1),'P':('帝国骑士·圣骑士型',1),'S':('帝国骑士·索拉利亚',1)}
def require(x,msg):
    if not x:raise ValueError(msg)
def sha(b):return hashlib.sha256(b).hexdigest()
def packed(obj):return json.dumps(obj,ensure_ascii=False,separators=(',',':')).encode()
def read(b):return json.loads(b.decode('utf-8-sig'))
def extract(base,meta):
    data=io.BytesIO(zlib.decompress(base64.b64decode(meta['commands'],validate=True),-15));out=bytearray()
    while length:=data.read(4):
        n=struct.unpack('<i',length)[0]
        require(n and len(out)+abs(n)<=meta['size'],'bad size')
        if n<0:out.extend(data.read(-n))
        else:
            off=struct.unpack('<i',data.read(4))[0]
            require(0<=off<=len(base)-n,'offset')
            out.extend(base[off:off+n])
    require(len(out)==meta['size'] and sha(out)==meta['sha256'],meta['name'])
    return bytes(out)
def delta(b,base):
    idx={}
    for i in range(len(base)-11):
        group=idx.setdefault(base[i:i+12],[])
        if len(group)<12:group.append(i)
    encoded=bytearray();i=start=0
    while i<len(b):
        best,pos=0,0
        for where in idx.get(b[i:i+12],()) if i+12<=len(b) else ():
            if best and b[i+best-1:i+best]!=base[where+best-1:where+best]:continue
            length=12
            while length<min(len(b)-i,len(base)-where) and base[where+length]==b[i+length]:length+=1
            if length>best:best,pos=length,where
            if best>700:break
        if best<12:i+=1;continue
        if i>start:encoded+=struct.pack('<i',start-i)+b[start:i]
        encoded+=struct.pack('<ii',best,pos)
        i+=best;start=i
    if len(b)>start:encoded+=struct.pack('<i',start-len(b))+b[start:]
    return base64.b64encode(zlib.compress(encoded,9,wbits=-15)).decode()
def rules():
    s=(CODE/'HuaCoop/Reserves.cs').read_text(encoding='utf8')
    types=dict(re.findall(r'\b([KTMPS])="(unit_\w+)"',s))
    orders=[(int(w),int(uid),unit,key)for w,uid,unit,key in re.findall(r'new\((\d+),(\d+),"(unit_\w+)",([KTMPS])\)',s)]
    table={uid:(w,unit,key)for w,uid,unit,key in orders}
    require(len(orders)==len(table)==19 and set(types)==set(ALLY),'reserve rules')
    return types,table
def tune(plan,kit,out):
    # The static plan always contains valid vanilla fallbacks. The private
    # battle prefix swaps 19 *existing* SUIDs after the five mods register.
    types,orders=rules()
    original=read((kit/'waves.json').read_bytes())
    names={r['unit']:(r['name'],r['size']) for r in original}
    waves=plan['Data']['WaveSequences'][0]['Waves']
    require(plan['Identifier']==ID and len(waves)==20 and waves[0]['SpawnDelay']==120,'wrong base map')
    sheet=[];roll=[];swaps=Counter();leaders=0
    for no,w in enumerate(waves,1):
        count=prev=models=0
        data=Counter();originalOrder=Counter();boss=0
        for group in w['WaveGroups']:
            label=group['Identifier']
            m=re.fullmatch(r'T(\d\d)_([012])([EB])_(\d\d)_([A-Z])([0-6])_(\d\d)',label)
            require(m and int(m[1])==no,label)
            lane=int(m[2]);oldrank=int(m[4]);oldtier=int(m[6]);isLeader=m[3]=='B'
            rank=10 if isLeader else min(10,oldrank+(0 if no<4 else 2 if no==20 else 1))
            tier=min(6,oldtier+(0 if no<4 else 2 if no==20 else 1))
            group['Identifier']=label[:7]+f'{rank:02}'+label[9:11]+str(tier)+label[12:]
            for z in group['WaveSpawns']['Value']:
                uid=z['SUID'];unit=z['UnitIdentifier'];now=unit
                name,size=names[unit]
                ia=size;before=name
                if isLeader:
                    require(unit=='unit_spm_primarch_lion' and no==20 and rank==10,'leader')
                    leaders+=1;boss+=1;name=before=['基里曼','莱昂·艾尔庄森','圣吉列斯'][lane]
                else:regular=rank
                if uid in orders:
                    wave,old,key=orders.pop(uid)
                    require(wave==no and unit==old and not isLeader,'reserved spawn changed')
                    name,ia=ALLY[key];now=types[key];swaps[key]+=1
                prev+=size;models+=ia;count+=1
                data[(lane,group['SpawnDelay']['Value'],name,now,before,ia,rank,tier)]+=1
                originalOrder[unit]+=1
        msg=w['WaveStartMessageConfig']['Message']
        title=msg.split('·',1)[1].split('|')[0].strip()
        if no==20:require(boss==3,'three leaders')
        titleLine=re.sub(r'老兵 \d+ 级',f'老兵 {regular} 级',msg.splitlines()[0])
        mcount=0 if no==1 else 1 if no<8 else 2 if no<16 else 3
        w['WaveStartMessageConfig']['Message']=titleLine+'\n'+msg.splitlines()[1]+(f'    ·    突变 ×{mcount}' if mcount else '')
        src=Counter()
        for row in original:
            if row['wave']==no:src[row['unit']]+=row['count']
        require(src==originalOrder,('waves.json drift',no))
        roll.append([no,title,w['SpawnDelay'],count,prev,models,oldrank,regular,oldtier,tier,mcount])
        for (lane,delay,name,unit,prior,size,level,g),num in data.items():
            sheet.append([no,title,w['SpawnDelay'],'左中右'[lane]+'路',int(delay),name,num,size*num,
                          '原生无等级' if unit=='unit_nec_voiddragon_standard_default' else level,g,mcount,prior if name!=prior else '',unit])
    require(not orders and leaders==3 and len(swaps)==5,'missing replacements')
    require(sum(x[3] for x in roll)==sum(x['count'] for x in original),'extra squads')
    def write(fn,header,data):
        with (out/fn).open('w',newline='',encoding='utf-8-sig')as f:
            w=csv.writer(f);w.writerow(header);w.writerows(data)
    write('守城二十波.csv',['波次','主题','准备秒','路线','组内延迟秒','同版私人房兵种','队数','兵模数','目标等级','军令档位','突变数','原位替换掉','单位标识'],sheet)
    write('强度变化.csv',['波次','主题','准备秒','队数不变','原版围城兵模数','候选版兵模数','原护卫目标等级','新护卫目标等级','原军令档位','新军令档位','突变数'],roll)
    print('20 waves, squads',sum(x[3] for x in roll),'models',sum(x[4] for x in roll),'->',sum(x[5] for x in roll),'peak',max(x[5] for x in roll),'leaders',leaders,dict(swaps))
def build(stable,cache,kit,out):
    out.mkdir(parents=True,exist_ok=True)
    doc=read(stable.read_bytes())
    base=b''.join((cache/'maps'/k).read_bytes() for k in doc['base'])
    require(sha(base)==doc['baseSha256'],'invalid 1.0.0 base')
    changed=0
    for row in doc['maps']:
        b=extract(base,row)
        n=row['name'].split('/')[-1]
        if '/'+ID+'/' not in row['name'] or n not in ('battleplan.json','meta.json'):continue
        obj=read(b)
        if n=='battleplan.json':tune(obj,kit,out)
        else:
            obj.update(title=TITLE,description='四人二十波。准备 120 秒，第二波起出现突变。选取塔防、步兵或机械化誓约。私人房含五种联军单位，终战三路迎击十级原体。')
        target=packed(obj)
        row.update(size=len(target),sha256=sha(target),commands=delta(target,base))
        require(extract(base,row)==target,n)
        changed+=1
    require(changed==2 and len(doc['maps'])==10,'map count')
    (out/'map-recipes.json').write_bytes((json.dumps(doc,indent=2,ensure_ascii=False)+'\n').encode())
if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--stable',type=Path,default=CODE.parents[1]/'联机专用/src/map-recipes.json')
    p.add_argument('--cache',type=Path,required=True)
    p.add_argument('--kit',type=Path,default=CODE.parents[1]/'maps/TrinityGuard/房主改表/kit')
    p.add_argument('--out',type=Path,required=True)
    args=p.parse_args();build(args.stable,args.cache,args.kit,args.out)
