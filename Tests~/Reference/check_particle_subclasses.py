"""DD107: independently verify PS4 fixed-size subclass candidates on original PC EFL.
The envelope and common offsets corroborate bounds, not original runtime semantics.
"""
import struct as s, collections, sys
from pathlib import Path
from check_effect_parameters import resources, audit
# PARTICLE_TYPE DIE 0x134d239c and concrete structure DIEs documented in FormatCoverage.
SIZES={0:416,1:432,2:496,4:96,5:320,6:608,7:288,8:224,10:128,20:448,23:544}
EXPECTED={0:145,1:34,2:51,4:4,5:23,6:2,7:1,8:2,10:3,20:1,23:4}
def fits(b,t):
    size=SIZES.get(t)
    if size is None or len(b)<size:return False
    slots=(56,58,60,62) if t in (7,10) else (56,58,60,62,66,68)
    return all(v==0 or size<=v<len(b) for v in (s.unpack_from('<H',b,o)[0] for o in slots))
def main(root):
    data=resources(Path(root));audit(data);counts=collections.Counter();empty=0;neg=0;aux=0
    for b in data.values():
        n,m=s.unpack_from('<HH',b,16);rows=list(s.iter_unpack('<4I',b[48:48+n*16]));sec=s.unpack_from(f'<{m}I',b,48+16*n)
        offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}));sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
        for t,o in {(r[1]&255,r[1]>>8) for r in rows}:
            block=b[48+o:48+o+sizes[o]];fixed=SIZES[t];assert fits(block,t),(t,len(block));counts[t]+=1
            if t==6 and not block[112] and not block[304]:
                assert not any(block[i] for i in (176,240));empty+=1
            slots=(56,58,60,62) if t in (7,10) else (56,58,60,62,66,68)
            aux+=sum(s.unpack_from('<H',block,i)[0]!=0 for i in slots)
            assert not fits(block[:fixed-1],t);neg+=1
            for offset in (fixed-1,len(block)):
                bad=bytearray(block);s.pack_into('<H',bad,56,offset);assert not fits(bad,t);neg+=1
    assert len(data)==31 and counts==EXPECTED and empty==1,(counts,empty)
    print('PASS subclasses:',dict(sorted(counts.items())),sum(counts.values()),'blocks;',aux,'nonzero common offsets;',empty,'empty primitive path block;',neg,'negative cases')
if __name__=='__main__':main(sys.argv[1])
