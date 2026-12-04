"""DD72 independent audit: two sampled PC movement keyframe encodings.
Original private archives are inputs; only aggregate results are emitted.
"""
from check_effect_parameters import resources
from pathlib import Path
from collections import Counter
import struct as s, math, sys

def decode(b,p,end,components):
    assert components in (1,3) and end-p>=4
    header,=s.unpack_from('<I',b,p);count=header&255;stride=4+8*components
    assert header&0xffffff00=={1:0x200,3:0x40000000}[components] and count>0
    stop=p+4+count*stride;assert stop<=end
    keys=[s.unpack_from('<I'+'f'*(2*components),b,p+4+i*stride) for i in range(count)]
    assert all(a[0]<z[0] for a,z in zip(keys,keys[1:]))
    assert all(math.isfinite(v) for k in keys for v in k[1:])
    return keys,stop

counts=Counter();frames=Counter();tails=Counter();data=resources(Path(sys.argv[1]));assert len(data)==31
for b in data.values():
    n,m=s.unpack_from('<HH',b,16);rows=list(s.iter_unpack('<4I',b[48:48+n*16]));sec=s.unpack_from(f'<{m}I',b,48+16*n)
    offs=sorted({v>>8 for r in rows for v in r}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}));sizes=dict(zip(offs,[v-u for u,v in zip(offs,offs[1:])]))
    for typ,o in {(r[3]&15,r[3]>>8) for r in rows}:
        if typ not in (1,2):continue
        p=48+o;slot,components=(60,1) if typ==1 else (56,3)
        off=s.unpack_from('<H',b,p+slot)[0]
        if not off:continue
        refs=[s.unpack_from('<H',b,p+i)[0] for i in (6,56,58,60)];assert refs.count(off)==1
        end=p+min([sizes[o]]+[v for v in refs if v>off]);assert off>=80
        keys,stop=decode(b,p+off,end,components)
        counts[components]+=1;frames[components]+=len(keys);tails[components,end-stop]+=1
        assert [k[0] for k in keys]==({1:[0,15,36,50,77],3:[0,5,10]}[components])
        # Truncation, unsupported flags, duplicate frame and non-finite value must fail.
        def reject(blob,limit):
            try:decode(blob,0,limit,components)
            except AssertionError:return
            raise AssertionError('Malformed keyframe stream accepted')
        blob=bytearray(b[p+off:stop]);reject(blob,len(blob)-1)
        invalid=bytearray(blob);invalid[1]|=1;reject(invalid,len(invalid))
        invalid=bytearray(blob);s.pack_into('<I',invalid,4+4+8*components,keys[0][0]);reject(invalid,len(invalid))
        invalid=bytearray(blob);s.pack_into('<I',invalid,8,0x7fc00000);reject(invalid,len(invalid))
assert counts=={1:6,3:3} and frames=={1:30,3:9} and tails=={(1,0):6,(3,8):3},(counts,frames,tails)
print('PASS movement keyframes:',dict(counts),'keys:',dict(frames),'opaque tails:',dict(tails),'36 malformed cases rejected')
