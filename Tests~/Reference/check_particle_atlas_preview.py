"""Independent EAN grid and EFL sequence-range audit; no extracted assets."""
import math, struct as s, sys, zipfile
from collections import Counter
from pathlib import Path
from ddon_inn_probe import unpack


def read_atlas(b):
    assert b[:4] == b'EAN\0'
    version, size, count = s.unpack_from('<III', b, 4)
    assert version == 0x20120224 and size == len(b)-16 and 0 < count <= 4096
    cursor = 32*count
    entries = []
    total = 0
    for i in range(count):
        offset,n,*_,packed = s.unpack_from('<8I',b,16+32*i)
        total += n
        assert offset == cursor and n > 0 and total <= 65536
        w,h = packed & 65535, packed >> 16
        assert w and h
        frames = []
        dims = set()
        for j in range(n):
            origin,wh,u,v,U,V = s.unpack_from('<II4f',b,16+offset+24*j)
            x,y = origin & 65535, origin >> 16
            assert wh == packed and 0 <= u < U <= 1 and 0 <= v < V <= 1
            W,H = w/(U-u),h/(V-v)
            assert W<=65536 and H<=65536 and abs(W-round(W))<.01 and abs(H-round(H))<.01
            assert abs(x-W*u)<.01 and abs(y-H*v)<.01
            W,H=round(W),round(H)
            assert x+w<=W and y+h<=H
            dims.add((W,H));frames.append((x,y))
        assert len(dims)==1
        W,H=dims.pop();cursor+=24*n
        grid = W%w==H%h==0 and W//w<=256 and H//h<=256 and all(x%w==y%h==0 for x,y in frames)
        seq = []
        reverse = []
        if grid:
            cols,rows=W//w,H//h
            seq=[x//w+y//h*cols for x,y in frames]
            reverse=[x//w+(rows-1-y//h)*cols for x,y in frames]
            assert all(0<=a<cols*rows for a in seq+reverse)
            for a,r in zip(seq,reverse):
                assert a%cols==r%cols and a//cols+r//cols==rows-1
        entries.append((n,grid,seq,reverse))
    assert cursor == len(b)-16
    return entries


def contiguous(seq):
    return bool(seq) and seq==list(range(seq[0],seq[0]+len(seq)))


def main(root):
    resources={}
    for f in sorted(Path(root).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for name in z.namelist():
                if name.endswith('.arc'):resources.update(unpack(z.read(name)))
    atlases={p:read_atlas(b) for (p,m),b in resources.items() if m==b'EAN\0'}
    c=Counter()
    for entries in atlases.values():
        for n,grid,seq,rev in entries:
            c['entries']+=1;c['rectangles']+=n;c['grid']+=grid
            c['multi_contiguous']+=n>1 and contiguous(seq)
            c['multi_reverse_contiguous']+=n>1 and contiguous(rev)
    for (p,m),b in resources.items():
        if m!=b'EFL\0':continue
        n,k=s.unpack_from('<HH',b,16);rows=list(s.iter_unpack('<4I',b[48:48+n*16]));sec=s.unpack_from(f'<{k}I',b,48+16*n)
        offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}))
        spans=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
        for typ,off in {(r[1]&255,r[1]>>8) for r in rows}:
            if typ not in (0,1,2,23,6,20) or spans[off]<368:continue
            at=48+off
            tex=b[at+112:at+176].split(b'\0')[0];path=b[at+304:at+368].split(b'\0')[0]
            if not tex.startswith(b'effect\\tex\\') or not path.startswith(b'effect\\tex\\'):continue
            entries=atlases[path.decode()];lo,ran=b[at+82:at+84]
            assert lo+ran<len(entries);c['sequence_refs']+=1;c['fixed_refs']+=ran==0
    # Negative geometry tests use mutations of a single original EAN, preserving no source data.
    raw=next(b for (p,m),b in resources.items() if m==b'EAN\0')
    off=s.unpack_from('<I',raw,16)[0];q=16+off
    variants=[raw[:-1],raw+b'\0']
    for at,val in [(4,0),(12,0),(16,0),(20,0),(44,0),(q+4,0),(q+8,0x7fc00000),(q+16,0),(q,0xffffffff)]:
        v=bytearray(raw);s.pack_into('<I',v,at,val);variants.append(v)
    for v in variants:
        try:read_atlas(v)
        except (AssertionError,s.error,OverflowError):pass
        else:raise AssertionError('malformed EAN accepted')
    print(len(atlases),'EAN resources',dict(c),'malformed rejected',len(variants))
    assert len(atlases)==14 and c['entries']==90 and c['rectangles']==473 and c['grid']==87 and c['sequence_refs']==236 and c['fixed_refs']==230

if __name__=='__main__':main(sys.argv[1])
