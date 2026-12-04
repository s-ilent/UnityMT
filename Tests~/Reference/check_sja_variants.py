"""Audit exact v19 extra-region framing on original PC research samples."""
import math, struct as s, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack

def parse(b):
    assert b[:8] == b'sja\0\x13\0\0\0'
    x,z,dx,dz,w,h=s.unpack_from('<4f2I',b,8)
    assert all(map(math.isfinite,(x,z,dx,dz))) and w>0 and h>0 and dx>0 and dz>0
    p=32+w*h; grid=s.unpack_from(f'<{w*h}b',b,32); n=s.unpack_from('<I',b,p)[0];p+=4
    assert 0<n<=128
    records=[]
    def path():
        nonlocal p
        end=b.index(0,p);raw=b[p:end];assert all(32<=v<127 for v in raw);p=end+1;return raw
    for i in range(n+1):
        start=p;paths=[path() for _ in range(11)]
        assert p+20<=len(b);links=[v for v in b[p:p+16] if v!=255];p+=20
        assert len(links)==len(set(links)) and all(v<n+1 and v!=i for v in links)
        paths.append(path());assert p+85<=len(b);p+=85
        records.append((start,p,paths))
    assert p==len(b) and all(-1<=v<n+1 for v in grid)
    return n,records,grid

def main(root):
    samples={}
    with zipfile.ZipFile(root/'unitymt-research-0.4.14.zip') as z:
        for name in ('st0103','st4703'):samples[name]=z.read('sja/'+name+'.sja')
    for file in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(file) as z:
            for member in z.namelist():
                if not member.endswith('.arc'):continue
                for (path,kind),b in unpack(z.read(member)).items():
                    if kind==b'sja\0':samples[path.replace('\\','/').split('/')[-1]]=b
    expected={'st0100':(24,117,0,0),'st0101':(24,117,0,0),'st0103':(1,117,12,0),'st4703':(44,255,0,4)}
    assert expected.keys()<=samples.keys()
    rejected=0
    for name,b in sorted(samples.items()):
        n,records,grid=parse(b);start,end,paths=records[-1];result=(n,end-start,grid.count(n),sum(bool(x) for x in paths))
        if name in expected:assert result==expected[name]
        invalid=bytearray(b);invalid[32]=128
        for malformed in (b[:-1],b+b'\0',invalid):
            try:parse(malformed)
            except (AssertionError,ValueError,s.error):rejected+=1
            else:raise AssertionError('Accepted malformed SJA '+name)
        print(name,'declared, extra bytes, extra cell refs, nonempty paths:',result)
    print(f'PASS {len(samples)} original samples; {rejected} malformed cases rejected')

if __name__=='__main__':main(Path(sys.argv[1]))
