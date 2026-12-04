"""Independent SBC table and TEX offset audit; original data never emitted."""
import collections, hashlib, struct, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack

def sbc(b):
    assert b[:16]==b'SBC\xff\xd8C\xdfw'+bytes(8)
    parts, mats, links, tris, verts=struct.unpack_from('<HHIII',b,16)
    p=84+80*parts; nodes=0
    for _ in range(parts+1):
        assert b[p:p+8]==b'BVHC${\xb1w'
        kind,=struct.unpack_from('<I',b,p+8); n,=struct.unpack_from('<I',b,p+48)
        assert kind in (1,2); p+=64+n*{1:112,2:80}[kind]; nodes+=n
        assert p<=len(b)
    assert p+32*tris+16*verts+32*mats+10*links==len(b)
    return parts,nodes,tris,verts,mats,links

def tex(b):
    x,=struct.unpack_from('<I',b,8); w,h,mips=(x>>6)&8191,x>>19,x&63;faces,fmt=b[12:14]
    assert faces in (1,6) and w and h and mips and mips<=max(w,h).bit_length()
    start=124 if faces==6 else 16;n=mips*faces;offsets=struct.unpack_from('<'+'I'*n,b,start)
    cursor=start+4*n; bc1=fmt in (0x13,0x14,0x19);raw=fmt in (0x28,0x0e)
    if not (bc1 or raw or fmt in (0x18,0x1f,0x2b)):return n,False
    for i,offset in enumerate(offsets):
        assert offset==cursor
        a,c=max(1,w>>(i%mips)),max(1,h>>(i%mips));cursor+=a*c*4 if raw else ((a+3)//4)*((c+3)//4)*(8 if bc1 else 16)
    assert cursor==len(b)
    return n,True

def main(root):
    seen=set(); totals=collections.Counter(); formats=collections.Counter()
    def add(b):
        if b[:4] not in (b'SBC\xff',b'TEX\0'):return
        key=hashlib.sha256(b).digest()
        if key in seen:return
        seen.add(key);kind=b[:3].decode();totals[kind]+=1
        try:
            if kind=='SBC':
                for k,v in zip(('parts','BVHC nodes','triangles','vertices','materials','links'),sbc(b)):totals[k]+=v
            else:
                n,known=tex(b);totals['mip entries']+=n;formats[hex(b[13])]+=1;totals['known TEX size chain']+=known
        except (AssertionError,struct.error):totals[kind+' unresolved framing']+=1
    for path in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(path) as z:
            for name in z.namelist():
                if name.endswith('.arc'):
                    for (_,magic),b in unpack(z.read(name)).items():
                        if magic in (b'SBC\xff',b'TEX\0'):add(b)
    with zipfile.ZipFile(root/'unitymt-research-0.4.14.zip') as z:
        for name in z.namelist():
            if name.lower().endswith(('.sbc','.tex')):add(z.read(name))
    assert totals['SBC']>0 and totals['TEX']>0 and totals['known TEX size chain']>0
    print(dict(totals));print('TEX formats:',dict(formats))
if __name__=='__main__':main(Path(sys.argv[1]))
