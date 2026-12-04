"""Validate PS4 DWARF-derived EFL record correspondence on PC samples.
Only EFL payloads are decompressed; no game assets are written to the package.
"""
import collections, hashlib, json, math, struct as s, sys, zipfile, zlib
from pathlib import Path
from ddon_inn_probe import decryptor

def resources(root):
    result={};dec=decryptor()
    for f in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for name in z.namelist():
                if not name.endswith('.arc'):continue
                b=z.read(name)
                if b[:4]!=b'ARCC':continue
                for i in range(s.unpack_from('<H',b,6)[0]):
                    h=dec(b[8+i*80:88+i*80]);path=h[:64].split(b'\0')[0].decode()
                    if not path.lower().startswith('effect\\efl\\'):continue
                    _,size,flags,off=s.unpack_from('<4I',h,64)
                    payload=zlib.decompress(dec(b[off:off+size]));assert len(payload)==flags&0x1fffffff
                    if payload[:4]==b'EFL\0':result[path]=payload
    return result

def audit(data):
    out=[]
    for path,b in sorted(data.items()):
        assert s.unpack_from('<I',b,4)[0]==0x20120306
        n,m=s.unpack_from('<HH',b,16);rows=list(s.iter_unpack('<4I',b[48:48+n*16]));sec=s.unpack_from(f'<{m}I',b,48+16*n)
        offsets=sorted({v>>8 for row in rows for v in row}|set(sec)|{len(b)-48}|({s.unpack_from('<I',b,44)[0]}-{0}));sizes=dict(zip(offsets,[v-u for u,v in zip(offsets,offsets[1:])]))
        indices=[];generators=[];joints=[];particles=[];life=[];movement=[]
        for i,row in enumerate(rows):
            a,c,d,e=row;idx=a&255;assert idx<m and b[48+sec[idx]]==idx
            indices.append([idx,a>>8,c&255,c>>8,d&15,(d>>4)&15,d>>8,e&15,(e>>4)&15,e>>8])
        for o in sorted({row[0]>>8 for row in rows}):
            p=48+o;assert sizes[o]==192
            word=s.unpack_from('<I',b,p+12)[0];num=word&65535;assert 0<num and word>>24<=8
            fs=[s.unpack_from('<f',b,p+i)[0] for i in (64,68,88,92,*range(96,120,4),*range(128,160,4),164,168,176)]
            assert all(map(math.isfinite,fs));generators.append(dict(offset=p,particle_num=num,random_count=word>>24,particle_scale=fs[:2],set_num=list(s.unpack_from('<2H',b,p+72))))
        for i,o in enumerate(sec):
            p=48+o;assert sizes[o]>=112 and b[p]==i
            q=list(s.unpack_from('<4f',b,p+48));sq=list(s.unpack_from('<4f',b,p+80));assert all(abs(sum(x*x for x in a)-1)<1e-4 for a in (q,sq))
            joints.append(dict(offset=p,index=i,quat=q,subquat=sq))
        for o in sorted({row[1]>>8 for row in rows}):
            p=48+o;assert sizes[o]>=64
            assert all(math.isfinite(s.unpack_from('<f',b,p+i)[0]) for i in (16,28,32,36,40,44,48,52));particles.append(p)
        for o in sorted({row[2]>>8 for row in rows if (row[2]>>4)&15==1}):
            assert sizes[o]==16;life.append(48+o)
        for o in sorted({row[3]>>8 for row in rows}):
            p=48+o;assert sizes[o]>=16 and all(map(math.isfinite,s.unpack_from('<2f',b,p+8)));movement.append(p)
        out.append(dict(path=path,sha256=hashlib.sha256(b).hexdigest(),indices=indices,generators=generators,joints=joints,particles=particles,life=life,movement=movement))
    return out
if __name__=='__main__':
    rows=audit(resources(Path(sys.argv[1])));assert len(rows)==31
    print(json.dumps(rows,indent=2,sort_keys=True))
