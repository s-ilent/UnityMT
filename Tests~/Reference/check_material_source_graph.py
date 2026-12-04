"""Independent MRL framing and constant-offset survey. No original data is exported.
Usage: python check_material_source_graph.py probe-directory env-research.zip
"""
import collections, hashlib, struct as s, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack

def audit(b):
    assert b[:4]==b'MRL\0' and len(b)>=28
    version,nm,nt,_,to,mo=s.unpack_from('<6I',b,4)
    assert version==34 and to+76*nt<=len(b) and mo+60*nm<=len(b)
    rows=[s.unpack_from('<15I',b,mo+60*i) for i in range(nm)]
    counts=collections.Counter(resources=1,materials=nm,textures=nt)
    for r in rows:
        count=r[6]&4095; o=r[13]; size=r[2]; end=o+size
        assert o+12*count<=end<=len(b)
        next_start=min([x[13] for x in rows if x[13]>o]+[len(b)])
        assert end<=next_start
        counts['bounded material payloads']+=1
        if end==next_start: counts['payload ends at next start or EOF']+=1
        else: counts['payload followed by opaque bytes']+=1
        offsets=set()
        for j in range(count):
            tag,val,third=s.unpack_from('<3I',b,o+12*j)
            kind=tag&15
            counts['commands']+=1;counts[f'kind {kind}']+=1
            if kind==1:
                assert 12*count<=val<size and val%16==0
                offsets.add(val);counts['bounded constant references']+=1
            elif kind==3:
                if 1<=val<=nt: counts['valid texture indices']+=1
                else: counts['unresolved texture indices']+=1
        starts=sorted(offsets)
        for a,z in zip(starts,starts[1:]+[size]):
            assert (z-a)%4==0
            counts['candidate spans']+=1;counts['candidate words']+=(z-a)//4
    return counts

if __name__=='__main__':
    root=Path(sys.argv[1]); resources={}
    for f in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for p in z.namelist():
                if p.endswith('.arc'):
                    for (_,magic),b in unpack(z.read(p)).items():
                        if magic==b'MRL\0': resources[hashlib.sha256(b).digest()]=b
    for f in [root/'unitymt-research-0.4.14.zip',Path(sys.argv[2])]:
        with zipfile.ZipFile(f) as z:
            for p in z.namelist():
                if p.lower().endswith('.mrl'):
                    b=z.read(p);resources[hashlib.sha256(b).digest()]=b
    total=collections.Counter()
    for b in resources.values(): total.update(audit(b))
    assert total['resources']>0 and total['bounded constant references']>0
    print('PASS independent MRL framing:',dict(total))
