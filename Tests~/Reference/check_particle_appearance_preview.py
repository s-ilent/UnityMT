"""Audit source-derived one-pass size envelope; no original playback semantics assumed."""
import math, struct as s, sys
from pathlib import Path
from check_effect_parameters import resources

def normalized(keys, coefficient, initial):
    if not math.isfinite(coefficient) or not 0 <= coefficient <= 1 or not math.isfinite(initial) or not 0 < initial <= 10000 or len(keys)<2 or keys[0][0]!=0 or keys[-1][0]<=0:return None
    first=keys[0][1]+coefficient*keys[0][2]
    if not math.isfinite(first) or first<=0:return None
    times=[s.unpack('<f',s.pack('<f',k[0]/keys[-1][0]))[0] for k in keys]
    factors=[(k[1]+coefficient*k[2])/first for k in keys]
    if any(a>=b for a,b in zip(times,times[1:])) or any(not math.isfinite(v) or not 0<=v<=10000 or initial*v>10000 for v in factors):return None
    return times,factors

if __name__=='__main__':
    count=keys_count=0;eligible=set();randomized=0
    for path,b in resources(Path(sys.argv[1])).items():
        n,m=s.unpack_from('<HH',b,16);rows=list(s.iter_unpack('<4I',b[48:48+n*16]));sec=s.unpack_from(f'<{m}I',b,48+16*n)
        offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}));sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
        for typ,off in {(r[1]&255,r[1]>>8) for r in rows}:
            p=48+off;size=sizes[off]
            if size<368 or typ not in (0,1,2,23,6,20):continue
            if any(not b[p+k:p+k+64].startswith(b'effect\\tex\\') or b'\0' not in b[p+k:p+k+64] for k in (112,304)):continue
            x=s.unpack_from('<H',b,p+58)[0]
            if not x:continue
            others=[s.unpack_from('<H',b,p+k)[0] for k in (56,60,62,66,68)]
            assert 368<=x<=size-4 and x not in others
            end=min([v for v in others if v>x]+[size]);h=s.unpack_from('<I',b,p+x)[0];num=h&255
            assert h&0xffffff00 in (0x40000000,0x40000200,0x48000000,0x48000200) and 4+12*num<=end-x
            keys=list(s.iter_unpack('<Iff',b[p+x+4:p+x+4+12*num]));count+=1;keys_count+=num;randomized+=any(k[2]!=0 for k in keys)
            for c in (0,.5,1):
                t,v=normalized(keys,c,1);assert t[0]==0 and t[-1]==1 and v[0]==1
            for a,c,d,e in rows:
                if c&255!=typ or c>>8!=off:continue
                g=48+(a>>8);limit=s.unpack_from('<H',b,g+12)[0];burst=s.unpack_from('<H',b,g+72)[0];base,spread=s.unpack_from('<2f',b,p+40)
                if typ in (0,1) and a&255<m and sizes[a>>8]==192 and sizes[d>>8]==16 and d>>4&15 in (1,2) and 0<burst<=limit<=10000 and base>0 and spread>=0:eligible.add((path,off))
    assert (count,keys_count,randomized)==(10,30,1)
    valid=[(0,2.,1.),(5,4.,2.),(10,2.,1.)];assert normalized(valid,.5,2)==([0,.5,1],[1,2,1])
    invalid=[([(1,1,0),(2,2,0)],0,1), ([(0,0,0),(1,1,0)],0,1), ([(0,1,0),(1,-1,0)],0,1), ([(0,1,0),(0,2,0)],0,1), (valid,float('nan'),1), (valid,1.1,1), (valid,0,6000), ([(0,1,0),(1,float('inf'),0)],0,1), ([(0,1,0),(4294967294,1,0),(4294967295,1,0)],0,1)]
    for args in invalid:assert normalized(*args) is None,args
    print(f'PASS {count} source scale streams, {keys_count} keys; {randomized} nonzero range; {len(eligible)} distinct blocks satisfy preview entry guards; 30 coefficient cases and {len(invalid)} rejection cases')
