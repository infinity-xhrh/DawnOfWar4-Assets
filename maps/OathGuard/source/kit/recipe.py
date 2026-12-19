"""Encode local game configuration as a short recipe of byte ranges and changes.
Only the recipe travels. Reconstruct it against each player's local layout.
The loader does not execute scripts embedded in the recipe or interpret paths.
"""
import hashlib, struct, re, json
from pathlib import Path
from collections import defaultdict, deque

MID='Highlands_PrismSite_Custom_Oath20'
BASE=('scenario.json','battlefield.json','battleplan.json','basetemplate.json')
OUTPUT=('meta.json','scenario.json','battlefield.json','battleplan.json','config/ScriptingTemplates/BaseTemplates/'+MID+'_BP_Template_01.json')
def digest(raw):
    return hashlib.sha256(raw).hexdigest()
def file_hash(p):
    return digest(p.read_bytes())
def compact(raw):
    return re.sub(rb'("(?:\\.|[^"\\])*")|[ \r\n\t]+',rb'\1',raw.removeprefix(b'\xef\xbb\xbf'))
def layout(source):
    return b''.join(compact((source/n).read_bytes())for n in BASE)
def encode(source,folder):
    """Source ranges can only refer to the immutable compact layout."""
    base=layout(source)
    L=12
    buckets=defaultdict(lambda:deque(maxlen=14))
    for i in range(0,len(base)-L+1):buckets[base[i:i+L]].append(i)
    data=bytearray(b'OG4D\x01')
    def integer(v):data.extend(struct.pack('<i',v))
    hashes=[]
    for name in OUTPUT:
        out=(folder/name).read_bytes()
        hashes.append(digest(out))
        integer(len(out))
        i=anchor=0
        while i+L<=len(out):
            longest=0;offset=None
            for start in reversed(buckets.get(out[i:i+L],())):
                k=L
                while k+1024<=len(out)-i and base[start+k:start+k+1024]==out[i+k:i+k+1024]:k+=1024
                while k+32<=len(out)-i and base[start+k:start+k+32]==out[i+k:i+k+32]:k+=32
                while i+k<len(out) and start+k<len(base) and out[i+k]==base[start+k]:k+=1
                if k>longest:longest=k;offset=start
            if offset is None:i+=1;continue
            if anchor<i:
                integer(anchor-i);data.extend(out[anchor:i])
            integer(longest);integer(offset)
            i+=longest;anchor=i
        if anchor<len(out):
            integer(anchor-len(out));data.extend(out[anchor:])
    return data,hashes,digest(base)
def version(man):
    joined='|'.join([man['build'],man['base'],man['files']['custom'],man['files']['plugin'],*man['outputs']])
    key=digest(joined.encode())[:12].upper()
    return 'OG4-'+key[:4]+'-'+key[4:8]+'-'+key[8:12]
def publish(source,folder,kit,man):
    binary,hashes,base=encode(source,folder)
    if man.get('base') and base!=man['base']:raise ValueError('本机底图版本发生变化。')
    man.update(outputs=hashes,base=base)
    man['files']['delta']=digest(binary)
    man['code']=version(man)
    m=json.dumps(man,ensure_ascii=False,indent=2,sort_keys=True).encode('utf8')
    ps=kit/'data'/'Setup.ps1'
    txt=ps.read_text('utf-8-sig')
    txt,n=re.subn(r"(?m)^\$expected = '[A-Z0-9a-z]+'$",lambda x:"$expected = '"+digest(m)+"'",txt)
    if n!=1:raise ValueError('安装脚本版本有误')
    (kit/'data'/'layout.ogd').write_bytes(binary)
    (kit/'data'/'manifest.json').write_bytes(m)
    (kit/'联机版本.txt').write_text('誓约高原 · 四人守城 · 20 波\n'+man['code']+'\n全员运行 02 联机核对。请确认四人结果均通过，且联机码相同。\n','utf-8-sig')
    ps.write_text(txt,encoding='utf-8-sig')
    print(man['code'],len(binary),'bytes')
    return man['code']
