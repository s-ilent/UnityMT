"""DD108: bounded subclass references and the sampled inline lens-flare array.
PS4 DWARF sizes: EFL_PARAM_TEX_SCROLL 64, EFL_PARAM_LENS_FLARE 32,
Packed colour keys have 12-byte records. Channel order and playback unresolved.
"""
import collections, math, struct as s, sys
from pathlib import Path
from check_particle_subclasses import SIZES, resources, audit
# Byte offsets, little-endian widths. Polyline DIE 0x25b3b51b has
# MSB-relative bit offsets 16,0,16,0 for the named pairs.
S={0:[(408,4,'Angle'),(412,4,'Shade')],1:[(424,2,'PlaceColor'),(426,2,'HeadSize'),(428,2,'PlaceSize'),(430,2,'Scroll')],2:[(424,4,'Scroll'),(428,4,'Rot'),(432,4,'Width'),(436,4,'Height'),(444,4,'ModelScale')],4:[(86,2,'PlaceColor')],5:[(304,2,'Rot'),(306,2,'ModelScale'),(308,2,'Scroll'),(310,2,'SubScroll'),(312,2,'PatAnim')],6:[(576,4,'Scroll'),(580,4,'PlaceColor'),(584,4,'Rot'),(588,4,'ModelScale'),(592,2,'UpperRadius'),(594,2,'LowerRadius'),(596,2,'UpperHeight'),(598,2,'LowerHeight')],7:[(68,2,'Rot')],8:[],10:[(70,2,'Color'),(126,2,'Rot')],20:[(432,4,'Shade'),(436,4,'Angle'),(440,4,'Width'),(444,4,'Height')]};S[23]=S[2]
def blocks(data):
    for path,b in data.items():
        n,m=s.unpack_from('<HH',b,16);rows=list(s.iter_unpack('<4I',b[48:48+n*16]));sec=s.unpack_from(f'<{m}I',b,48+16*n)
        offs=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}));sizes=dict(zip(offs,[v-u for u,v in zip(offs,offs[1:])]))
        for t,o in sorted({(r[1]&255,r[1]>>8) for r in rows}):yield path,t,b[48+o:48+o+sizes[o]]
def windows(b,t):
    fixed=SIZES[t]
    if len(b)<fixed:return None
    common=[(i,2,'common') for i in ((56,58,60,62) if t in (7,10) else (56,58,60,62,66,68))]
    refs=[(int.from_bytes(b[o:o+w],'little'),name) for o,w,name in S[t]+common]
    if any(v and not fixed<=v<len(b) for v,_ in refs):return None
    counts=collections.Counter(v for v,_ in refs if v);ends=sorted(set(counts)|{len(b)})
    return [(name,v,next(e for e in ends if e>v)-v,counts[v]) for v,name in refs if v and name!='common'],ends[0]
def main(root):
    data=resources(Path(root));audit(data);counts=collections.Counter();negative=0
    for path,t,b in blocks(data):
        w=windows(b,t);assert w is not None;refs,first=w;counts['blocks']+=1
        for name,o,n,aliases in refs:
            assert aliases==1;counts['refs']+=1
            if t==1 and name=='PlaceColor':
                assert n==48 and s.unpack_from('<I',b,o)[0]==0x40000203
                keys=list(s.iter_unpack('<3I',b[o+4:o+40]));assert [k[0] for k in keys]==[0,8,17]
                assert all(a==c for _,a,c in keys)
                authored=s.unpack_from('<2I',b,376)
                assert keys[-1][1:]==authored
                assert len({a&0xffffff for _,a,_ in keys})==1 and len({a>>24 for _,a,_ in keys})==3
                counts['keys']+=len(keys)
            elif t==5 and name=='Scroll':
                assert n==64 and all(math.isfinite(v) for v in s.unpack_from('<12f',b,o)) and s.unpack_from('<4I',b,o+48)==(0,0,0,0);counts['scroll']+=1
            else:raise AssertionError((path,t,name,o,n))
        if t==7:
            count=b[64];assert count==57 and first-288==32*count
            for i in range(count):assert all(math.isfinite(v) for v in s.unpack_from('<4f',b,288+i*32+16))
            counts['lens']+=count
        # Invalid nonzero subclass targets must not bound or decode a stream.
        for slot,width,_ in S[t]:
            for bad in (SIZES[t]-1,len(b)):
                m=bytearray(b);m[slot:slot+width]=bad.to_bytes(width,'little');assert windows(m,t) is None;negative+=1
    assert counts==dict(blocks=270,refs=2,keys=3,scroll=1,lens=57),counts
    print('PASS subclass targets:',dict(counts),';',negative,'invalid offset mutations rejected')
if __name__=='__main__':main(sys.argv[1])
