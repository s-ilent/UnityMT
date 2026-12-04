"""Independent checks of atlas geometry, LMT vector record timing, and EFL common spans."""
import json, struct as s, sys, zipfile, math
from pathlib import Path
from ddon_inn_probe import unpack

def audit(resources):
    result=[]
    for (path,magic),b in sorted(resources.items()):
        if magic==b'EAN\0':
            entries=s.unpack_from('<I',b,12)[0]; rects=0; extents=set()
            for i in range(entries):
                off,n,_,_,_,_,_,size=s.unpack_from('<8I',b,16+32*i)
                for j in range(n):
                    a,z,u,v,U,V=s.unpack_from('<II4f',b,16+off+24*j)
                    x,y=a&65535,a>>16; w,h=z&65535,z>>16
                    assert z==size and w>0 and h>0 and 0<=u<U<=1 and 0<=v<V<=1
                    # Reconstruct independent atlas coordinate extents from width / UV width.
                    W,H=w/(U-u),h/(V-v)
                    assert abs(x-W*u)<0.01 and abs(y-H*v)<0.01
                    assert abs(W-round(W))<0.01 and abs(H-round(H))<0.01
                    extents.add((round(W),round(H)));rects+=1
            assert len(extents)==1
            result.append(dict(path=path,kind='EAN',rectangles=rects,extent=list(extents.pop())))
        elif magic==b'LMT\0':
            tracks=[]
            for i,o in enumerate(s.unpack_from(f'<{s.unpack_from("<H",b,6)[0]}I',b,8)):
                if not o:continue
                t,n,frames=s.unpack_from('<3I',b,o)
                for j in range(n):
                    q=t+36*j; enc=b[q];size,p=s.unpack_from('<II',b,q+8);aux=s.unpack_from('<I',b,q+32)[0]
                    if enc not in (4,5) or not size:continue
                    keys=list(s.iter_unpack('<4H' if enc==4 else '<4B',b[p:p+size])); scale_bias=s.unpack_from('<8f',b,aux)
                    assert all(math.isfinite(x) for x in scale_bias) and min(scale_bias[:3])>=0
                    assert keys[-1][-1]==0 and all(k[-1]>0 for k in keys[:-1])
                    assert sum(k[-1] for k in keys)==frames-1
                    tracks.append(dict(motion=i,track=j,encoding=enc,keys=len(keys),last_frame=frames-1,first=list(keys[0]),last=list(keys[-1])))
            result.append(dict(path=path,kind='LMT',tracks=tracks))
        elif magic==b'EFL\0':
            n,k=s.unpack_from('<HH',b,16);rows=[s.unpack_from('<4I',b,48+i*16) for i in range(n)]
            offsets=set(v>>8 for row in rows for v in row)|set(s.unpack_from(f'<{k}I',b,48+16*n))|{len(b)-48}
            tail=s.unpack_from('<I',b,44)[0]
            if tail:offsets.add(tail)
            ordered=sorted(offsets);sizes=dict(zip(ordered,[b-a for a,b in zip(ordered,ordered[1:])]))
            common=sorted({row[0]>>8 for row in rows})
            for p in common:
                assert sizes[p]==192
                assert all(math.isfinite(x) for x in s.unpack_from('<6f',b,48+p+96)+s.unpack_from('<8f',b,48+p+128))
            result.append(dict(path=path,kind='EFL',common_offsets=[48+x for x in common]))
    return result

if __name__=='__main__':
    resources={}
    for f in sorted(Path(sys.argv[1]).glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for n in z.namelist():
                if n.endswith('.arc'):resources.update(unpack(z.read(n)))
    print(json.dumps(audit(resources),indent=2,sort_keys=True))
