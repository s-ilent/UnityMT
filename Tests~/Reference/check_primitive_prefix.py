"""Check DWARF primitive path correspondence against local PC archives; no assets shipped."""
from check_effect_parameters import resources
from pathlib import Path
import struct as s, sys, collections, math
counts=collections.Counter()
for b in resources(Path(sys.argv[1])).values():
    n,m=s.unpack_from('<HH',b,16)
    rows=list(s.iter_unpack('<4I',b[48:48+n*16]))
    sec=s.unpack_from(f'<{m}I',b,48+16*n)
    offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}))
    sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
    for row in rows:
        typ=row[1]&255; off=row[1]>>8; p=48+off
        if typ not in (0,1,2,23): continue
        assert sizes[off]>=368
        for k in (112,304):
            path=b[p+k:p+k+64]; assert b'\0' in path and path.startswith(b'effect\\tex\\')
            assert all(32<=v<127 for v in path.split(b'\0')[0])
        assert all(math.isfinite(x) for x in s.unpack_from('<2f',b,p+88)+s.unpack_from('<2f',b,p+96)+s.unpack_from('<f',b,p+108))
        counts[typ]+=1
assert counts=={0:161,1:36,2:53,23:4},counts
print('PASS primitive prefix:',dict(counts),sum(counts.values()),'entries')
