"""Independent structural audit of rejected SJA samples; no projection authorization."""
import struct as s, sys, zipfile
from pathlib import Path
with zipfile.ZipFile(Path(sys.argv[1])/'unitymt-research-0.4.14.zip') as z:
    for name, expected in [('st0103',(1,117)),('st4703',(44,255))]:
        b=z.read('sja/'+name+'.sja'); assert b[:4]==b'sja\0' and s.unpack_from('<I',b,4)[0]==19
        w,h=s.unpack_from('<II',b,24); p=32+w*h; grid=s.unpack_from(f'<{w*h}b',b,32); n=s.unpack_from('<I',b,p)[0]; p+=4
        def path():
            global p
            end=b.index(0,p); assert all(32<=x<127 for x in b[p:end]); p=end+1
        for i in range(n):
            for _ in range(11): path()
            links=[v for v in b[p:p+16] if v!=255]; assert len(links)==len(set(links)) and all(v<n and v!=i for v in links)
            p+=20; path(); p+=85; assert p<=len(b)
        invalid=sum(v< -1 or v>=n for v in grid)
        print(name, 'regions',n,'invalid cells',invalid,'tail',len(b)-p)
        assert (n,len(b)-p)==expected and bool(invalid)==(name=='st0103')
