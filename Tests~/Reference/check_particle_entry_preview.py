"""Independent framing audit for the private om520170 sample; no asset extraction."""
import struct as s, zipfile, sys, hashlib

def inspect(b):
    assert b[:4]==b'EFL\0' and s.unpack_from('<II',b,4)==(0x20120306,len(b)-48)
    n,m=s.unpack_from('<HH',b,16);assert n>0 and 48+16*n+4*m<=len(b)
    rows=list(s.iter_unpack('<4I',b[48:48+16*n]));j=s.unpack_from(f'<{m}I',b,48+16*n)
    offsets=sorted({v>>8 for r in rows for v in r}|set(j));assert all(16*n+4*m<=v<len(b)-48 and v%16==0 for v in offsets)
    assert tuple(sorted(set(j)))==j
    sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:]+[len(b)-48])]))
    out=[]
    for a,c,d,e in rows:
        g,p,l=[48+(v>>8) for v in (a,c,d)];typ=c&255;life=d>>4&15
        assert a&255<m and sizes[a>>8]==192 and sizes[d>>8]==16 and life in (1,2)
        assert typ in (0,1,5) and sizes[c>>8]>=(144 if typ==5 else 368)
        slot=80 if typ==5 else 112;raw=b[p+slot:p+slot+64];assert b'\0' in raw
        path=raw.split(b'\0')[0];assert path.startswith(b'effect\\mod\\' if typ==5 else b'effect\\tex\\')
        limit=s.unpack_from('<H',b,g+12)[0];count,spread,loop,loopspread=s.unpack_from('<4H',b,g+72);assert 0<count<=limit<=10000
        appear,_,keep,_,vanish,_=s.unpack_from('<6H',b,l);flags=s.unpack_from('<I',b,l+12)[0]
        out.append((typ,life,limit,count,loop,appear,keep,vanish,flags,path.decode()))
    return out

if __name__=='__main__':
    with zipfile.ZipFile(sys.argv[1]) as z:
        b=z.read('effect/l_om520170_00.mtefl');omp=z.read('effect/omp520170.omp')
    assert omp[:4]==b'OMPP' and s.unpack_from('<II',omp,12)==(0,0) and s.unpack_from('<I',omp,64)[0]==0x12191ba1
    rows=inspect(b);assert len(rows)==9 and [r[0] for r in rows]==[0,1,1,1,0,5,5,0,0]
    assert sum(bool(r[8]&1) for r in rows)==5 and len({r[-1] for r in rows})==2
    for off in (4,8,48):
        bad=bytearray(b);bad[off:off+4]=b'\xff'*4
        try:inspect(bad)
        except (AssertionError,s.error):continue
        raise AssertionError('Malformed input accepted')
    print('PASS om520170 model-less OMPP, 9 EFL entries (7 texture, 2 model), 5 hold flags, 3 malformed cases; SHA256',hashlib.sha256(b).hexdigest())
