"""Independent source-window audit, not execution of the C# graph."""
import struct as s, sys, zipfile, re, hashlib
from pathlib import Path
from ddon_inn_probe import unpack

def survey(b):
    if b[:4]==b'plt\0':
        assert s.unpack_from('<I',b,4)[0]==2
        groups=s.unpack_from('<I',b,8)[0]; p=16; points=0; empty=0
        for _ in range(groups):
            oid,n=s.unpack_from('<II',b,p);p+=8
            assert p+36*n<=len(b)
            for row in s.iter_unpack('<9I',b[p:p+36*n]):
                assert s.pack('<9I',*row)==b[p:p+36];p+=36
            points+=n;empty+=n==0
        assert p==len(b)
        return ('PLT',groups,points,empty)
    assert b[:4]==b'GRS\0' and s.unpack_from('<H',b,4)[0]==0xfd0
    assert s.unpack_from('<I',b,8)[0]==1 and s.unpack_from('<I',b,17)[0]==8
    nv=s.unpack_from('<I',b,13)[0];p=25+nv*8;assert p+4<=len(b)
    n=s.unpack_from('<I',b,p)[0];p+=4;assert p+44*n<=len(b)
    covered=0
    for row in s.iter_unpack('<11I',b[p:p+44*n]):
        first,count,indices=row[:3];assert first==covered and count%4==0 and indices*2==count*3
        assert s.pack('<11I',*row)==b[p:p+44];p+=44;covered+=count
    assert covered==nv
    tokens=list(re.finditer(rb'scr\\[A-Za-z0-9_\\]+_BM(?=\x00)',b[p:]))
    return ('GRS',nv,n,len(b)-p,len(tokens))

def main(root):
    resources={}
    for f in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for path in z.namelist():
                if path.endswith('.arc'):
                    for (name,magic),b in unpack(z.read(path)).items():
                        if magic in (b'plt\0',b'GRS\0'):
                            resources[(name,hashlib.sha256(b).hexdigest())]=b
    totals={}
    for (name,_),b in sorted(resources.items()):
        kind,*v=survey(b); row=totals.setdefault(kind,[0]+[0]*len(v));row[0]+=1
        for i,x in enumerate(v,1):row[i]+=x
    assert resources
    print('PLT: resources, groups, points, empty groups; GRS: resources, vertices, cells, tail bytes, texture tokens')
    print(totals)
if __name__=='__main__':main(Path(sys.argv[1]))
