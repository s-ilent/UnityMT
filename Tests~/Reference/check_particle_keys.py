"""Audit scalar intensity/scale candidates against private PC EFL archives."""
from check_effect_parameters import resources
from pathlib import Path
import struct as s, sys, collections, math

def decode(b,p,size,slot):
    slots={k:s.unpack_from('<H',b,p+k)[0] for k in (56,58,60,62,66,68)}
    x=slots.pop(slot)
    if not 368<=x<=size-4 or x in slots.values(): return None
    limit=min([v for v in slots.values() if v>x]+[size])
    if limit-x<4:return None
    h=s.unpack_from('<I',b,p+x)[0]; n=h&255
    if h&0xffffff00 not in (0x40000000,0x40000200,0x48000000,0x48000200) or not n or 4+12*n>limit-x:return None
    keys=list(s.iter_unpack('<Iff',b[p+x+4:p+x+4+12*n]))
    if any(not math.isfinite(v) for k in keys for v in k[1:]) or any(a[0]>=z[0] for a,z in zip(keys,keys[1:])):return None
    return keys

counts=collections.Counter(); total=0
for b in resources(Path(sys.argv[1])).values():
    n,m=s.unpack_from('<HH',b,16); rows=list(s.iter_unpack('<4I',b[48:48+n*16])); sec=s.unpack_from(f'<{m}I',b,48+16*n)
    offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0})); sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
    for typ,off in {(r[1]&255,r[1]>>8) for r in rows}:
        p=48+off; size=sizes[off]
        if size<368 or typ not in (0,1,2,23,6,20):continue
        if any(not b[p+k:p+k+64].startswith(b'effect\\tex\\') or b'\0' not in b[p+k:p+k+64] for k in (112,304)):continue
        for slot in (56,58):
            if not s.unpack_from('<H',b,p+slot)[0]:continue
            keys=decode(b,p,size,slot); assert keys is not None
            counts[slot]+=1;total+=len(keys)
assert counts=={56:13,58:10} and total==69,(counts,total)
b=bytearray(416);s.pack_into('<H',b,56,368);s.pack_into('<I',b,368,0x48000203)
for i in range(3):s.pack_into('<Iff',b,372+12*i,i,1.,0.)
assert decode(b,0,len(b),56)
for offset,fmt,value in [(56,'H',367),(58,'H',368),(60,'H',380),(368,'I',0x80000003),(368,'I',0x480002ff),(384,'I',0),(376,'f',float('nan'))]:
    bad=bytearray(b);s.pack_into('<'+fmt,bad,offset,value);assert decode(bad,0,len(bad),56) is None
print('PASS particle scalar keys:',dict(counts),total,'keys; 7 malformed cases')
