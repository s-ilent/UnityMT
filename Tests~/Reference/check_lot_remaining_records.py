"""Independent PC LOT v138 full framing of the five original probe bundles.
Shares archive extraction only; no C# reader or game payloads embedded."""
import argparse, collections, json, math, re, struct as s
from pathlib import Path
from check_lot_sparse_ids import collect, SPEC

def inspect(b):
    assert len(b)>=100 and b[:8]==b'lot\0'+s.pack('<I',138)
    count=s.unpack_from('<I',b,96)[0];o=100;ids=[];types=[];npc_sizes=[]
    fixed={**SPEC,19:(112,59,72),20:(104,51,64)}
    for _ in range(count):
        ident,t=s.unpack_from('<II',b,o)
        assert ident<=0x7fffffff and (not ids or ident>ids[-1])
        if t==2:
            end=b.index(0,o+12,min(len(b),o+268))
            assert re.fullmatch(rb'[A-Za-z0-9_\\/.-]*',b[o+12:end])
            name=end+28-o;size=name+48;tr=name+8
            assert b[o+name:o+name+4]==b'Npc\0'
            npc_sizes.append(size)
        else:
            size,name,tr=fixed[t];r=b[o:o+size]
            if t==3:
                assert r[8:30]==b'cGeneralPointLifeArea\0' and r[70:74]==b'\xff'*4
            else:
                assert re.fullmatch((b'em' if t==1 else b'om')+rb'\d{6}\0',r[name:name+9])
                if t!=1:
                    assert r[name-12]==3 and s.unpack_from('<I',r,name+9)[0]==int(r[name+2:name+8])
        assert o+size<=len(b)
        if t!=3:assert b[o+size-4:o+size]==b'\xff'*4
        assert all(map(math.isfinite,s.unpack_from('<9f',b,o+tr)))
        ids.append(ident);types.append(t);o+=size
    assert o==len(b)
    return types,npc_sizes

def report(root):
    types=collections.Counter();sizes=collections.Counter();examples=[];resources=0
    for path,digest,b in collect(root):
        t,n=inspect(b);resources+=1;types.update(t);sizes.update(n)
        if set(t)&{2,19,20}:
            examples.append(dict(path=path,sha256=digest,bytes=len(b),newRecords=sum(x in (2,19,20) for x in t)))
    return dict(resources=resources,records=sum(types.values()),types={str(k):v for k,v in types.items()},npcSizes={str(k):v for k,v in sizes.items()},examples=sorted(examples,key=lambda x:x['path']))

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('root',type=Path);p.add_argument('--expected',type=Path);a=p.parse_args()
    r=report(a.root)
    if a.expected:assert r==json.loads(a.expected.read_text())
    print(json.dumps(r,indent=2))
