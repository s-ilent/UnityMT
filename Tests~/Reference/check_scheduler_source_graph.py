"""Independent SDL v22 framing audit, no original resources exported."""
import collections, hashlib, struct, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack

def audit(b):
    assert b[:4]==b'SDL\0'
    version,n=struct.unpack_from('<HH',b,4); strings=struct.unpack_from('<I',b,20)[0]
    end=24+32*n
    assert version==22 and end<=strings<=len(b)
    rows=list(struct.iter_unpack('<8I',b[24:end])); offsets=sorted({strings}|{o for r in rows for o in r[6:8] if end<=o<strings})
    spans=dict(zip(offsets,[z-a for a,z in zip(offsets,offsets[1:])]))
    c=collections.Counter(resources=1,tracks=n); budget=100000
    for f,parent,name,h,x,y,k,v in rows:
        kind=f&255; count=f>>16; c[f'kind {kind}']+=1
        if name<len(b)-strings and b.find(b'\0',strings+name)>=0:c['bounded names']+=1
        if kind!=2 and parent<n and rows[parent][0]&255==2:c['object parent links']+=1
        ks,vs=spans.get(k,0),spans.get(v,0)
        width={6:4,8:12,9:4,11:1,13:4}.get(kind,0)
        if count==1 and ((kind in (12,15) and vs==4) or (kind==16 and vs==64)):width=vs
        fit=(ks>=4 and vs>=width) if count==1 else count>1 and ks==4*count and vs==width*count
        if not width or not fit or count>4096 or count>budget or k==v:continue
        budget-=count;c['candidate tracks']+=1;c['candidate keys']+=count
        if count>1:c['multi-key tracks']+=1;c['multi-key keys']+=count
        if kind==13:
            for i in range(count):
                r=struct.unpack_from('<I',b,v+4*i)[0]
                if r<len(b)-strings-4 and b.find(b'\0',strings+r+4)>=0:c['bounded resource strings']+=1
    return c

if __name__=='__main__':
    resources={}
    for f in sorted(Path(sys.argv[1]).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for p in z.namelist():
                if p.lower().endswith('.arc'):
                    for (_,magic),b in unpack(z.read(p)).items():
                        if magic==b'SDL\0':resources[hashlib.sha256(b).digest()]=b
    for f in sys.argv[2:]:
        with zipfile.ZipFile(f) as z:
            for p in z.namelist():
                if p.lower().endswith(('.sdl','.mtsdl')):
                    b=z.read(p);resources[hashlib.sha256(b).digest()]=b
    total=collections.Counter()
    for b in resources.values():total.update(audit(b))
    assert total['resources'] and total['candidate keys'] and total['bounded resource strings']
    print('PASS independent SDL source framing:',dict(total))
