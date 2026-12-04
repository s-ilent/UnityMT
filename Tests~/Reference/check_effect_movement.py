"""Verify DD71's PS4 lifetime/movement candidates against the original PC corpus.
Outputs aggregate counts only; no generated game data in the package.
"""
from check_effect_parameters import resources
from pathlib import Path
from collections import Counter
import struct as s, math, sys

counts=Counter(); spans=Counter(); refs=Counter(); data=resources(Path(sys.argv[1])); assert len(data)==31
for b in data.values():
    n,m=s.unpack_from('<HH',b,16)
    rows=list(s.iter_unpack('<4I',b[48:48+n*16])); sec=s.unpack_from(f'<{m}I',b,48+16*n)
    offs=sorted({v>>8 for r in rows for v in r}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}))
    sizes=dict(zip(offs,[v-u for u,v in zip(offs,offs[1:])]))
    for typ,o in {((r[2]>>4)&15,r[2]>>8) for r in rows}:
        if typ!=7: continue
        p=48+o; assert sizes[o]==48
        x=s.unpack_from('<3f',b,p); loop=s.unpack_from('<I',b,p+12)[0]; y=s.unpack_from('<4f',b,p+16)
        assert 0<=x[0]<=x[1]<=x[2]<=1 and loop==1 and all(map(math.isfinite,y))
        counts['life',typ]+=1
    for typ,o in {(r[3]&15,r[3]>>8) for r in rows}:
        if typ not in (1,2,3,8):continue
        p=48+o; fixed={1:80,2:80,3:208,8:192}[typ]; assert sizes[o]>=fixed
        assert all(map(math.isfinite,s.unpack_from('<10f',b,p+16)))
        for slot in (6,56,58,60):
            off=s.unpack_from('<H',b,p+slot)[0]
            if off:
                assert fixed<=off<sizes[o]; refs[typ,slot]+=1
        if typ==3:
            raw=b[p+128:p+192]; path=raw.split(b'\0')[0]
            assert b'\0' in raw and path.startswith(b'effect\\efs\\') and all(32<=v<127 for v in path)
        spans[typ,sizes[o]]+=1; counts['move',typ]+=1
assert counts=={('life',7):25,('move',1):59,('move',2):47,('move',3):8,('move',8):2},counts
assert sum(refs.values())==12,refs
print('PASS lifetime / movement:',dict(counts),'span sizes:',dict(spans),'internal offsets:',dict(refs))
