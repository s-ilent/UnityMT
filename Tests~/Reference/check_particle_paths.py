"""Check discriminator-specific dependency slots in original PC EFL resources."""
from check_effect_parameters import resources
from pathlib import Path
import struct as s, sys, collections
counts=collections.Counter()
for b in resources(Path(sys.argv[1])).values():
    n,m=s.unpack_from('<HH',b,16)
    rows=list(s.iter_unpack('<4I',b[48:48+n*16]))
    sec=s.unpack_from(f'<{m}I',b,48+16*n)
    offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}))
    sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
    for row in rows:
        typ=row[1]&255; off=row[1]>>8; p=48+off
        if typ not in (5,6,7,8,20): continue
        slots={5:[80],6:[112,304],7:[160,224],8:[96,160],20:[112,304]}[typ]
        valid=[]
        for k in slots:
            assert sizes[off]>=k+64
            raw=b[p+k:p+k+64]; path=raw.split(b'\0')[0]
            valid.append(b'\0' in raw and path.startswith(b'effect\\mod\\' if typ==5 else b'effect\\tex\\') and all(32<=v<127 for v in path))
        counts[typ,all(valid)]+=1
assert counts=={(5,True):24,(6,True):1,(6,False):1,(7,True):1,(8,True):3,(20,True):1},counts
print('PASS particle dependency slots:',dict(counts))
