"""PC EFL bounded auxiliary particle layouts, corroborated by PS4 DWARF.
No game payloads written. Run with private probe archive directory.
"""
from check_effect_parameters import resources
from pathlib import Path
import struct as s, sys, collections, math

SLOTS = (56, 58, 60, 62, 66, 68)

def decode(b,p,size,slot):
    if p<0 or size<368 or size>len(b)-p: return None
    slots={k:s.unpack_from('<H',b,p+k)[0] for k in SLOTS}
    off=slots.pop(slot)
    if not 368<=off<=size-4 or off in slots.values(): return None
    end=min([v for v in slots.values() if v>off]+[size]); at=p+off
    if slot in (60,62):
        length=32 if slot==60 else 48
        if length>end-off: return None
        floats=s.unpack_from('<5f' if slot==60 else '<11f',b,at+(8 if slot==60 else 4))
        if not all(map(math.isfinite,floats)): return None
        if slot==60:
            # Nested range pointer remains opaque; only observed zero form.
            if s.unpack_from('<I',b,at+28)[0]!=0: return None
        return length,end-off-length
    if slot!=66: return None
    h=s.unpack_from('<I',b,at)[0];n=h&255
    length=4+12*n
    if h&0xffffff00!=0x40000200 or not n or length>end-off:return None
    keys=list(s.iter_unpack('<III',b[at+4:at+length]))
    if any(a[0]>=z[0] for a,z in zip(keys,keys[1:])):return None
    return length,end-off-length,keys

if __name__=='__main__':
    counts=collections.Counter();tails=collections.Counter();key_count=0
    for b in resources(Path(sys.argv[1])).values():
        n,m=s.unpack_from('<HH',b,16);rows=list(s.iter_unpack('<4I',b[48:48+n*16]));sec=s.unpack_from(f'<{m}I',b,48+16*n)
        offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}));sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
        for typ,off in {(r[1]&255,r[1]>>8) for r in rows}:
            p=48+off;size=sizes[off]
            if size<368 or typ not in (0,1,2,23,6,20):continue
            if any(not b[p+k:p+k+64].startswith(b'effect\\tex\\') or b'\0' not in b[p+k:p+k+64] for k in (112,304)):continue
            for slot in (60,62,66):
                if not s.unpack_from('<H',b,p+slot)[0]:continue
                result=decode(b,p,size,slot);assert result is not None,(slot,off,size)
                counts[slot]+=1;tails[slot,result[1]]+=1
                if slot==66:key_count+=len(result[2])
    print('PC counts',dict(counts),'tails',dict(tails),'color keys',key_count)
    assert counts=={60:27,62:53,66:1} and key_count==5,(counts,key_count)
    b=bytearray(512)
    for slot,off in [(60,368),(62,400),(66,448)]:s.pack_into('<H',b,slot,off)
    s.pack_into('<I',b,448,0x40000202);s.pack_into('<III',b,452,0,0xff102030,0x80405060);s.pack_into('<III',b,464,1,0,0xffffffff)
    assert all(decode(b,0,len(b),slot) for slot in (60,62,66))
    cases=[(60,60,'H',367),(60,62,'H',368),(60,62,'H',399),(60,376,'f',float('nan')),(60,396,'I',4),(62,66,'H',447),(62,404,'f',float('inf')),(66,448,'I',0x40000002),(66,448,'I',0x400002ff),(66,464,'I',0),(66,68,'H',448)]
    for slot,off,fmt,value in cases:
        bad=bytearray(b);s.pack_into('<'+fmt,bad,off,value);assert decode(bad,0,len(bad),slot) is None,(slot,off)
    print('PASS auxiliary particle payloads;',len(cases),'malformed cases rejected')
