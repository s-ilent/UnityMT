"""Independent source-window audit; no C# execution or game data output."""
import collections, hashlib, struct as s, sys, zipfile, re
from pathlib import Path
from ddon_inn_probe import unpack
from check_sja_variants import parse

def survey(b):
    if b[:4]==b'sja\0':
        n, records, grid=parse(b)
        assert len(records)==n+1
        for start,end,paths in records:
            p=start+sum(len(x)+1 for x in paths[:11]); assert len(b[p:p+16])==16
            assert end==p+20+len(paths[11])+1+85
        return 'SJA', [1,n,len(records),len(grid),len(records)*12,len(records)*16,sum(bool(p) for _,_,paths in records for p in paths)]
    assert b[:8]==b'sti\0\x09\x01\0\0'; p=8; fields=[]
    def read():
        nonlocal p
        e=b.index(0,p);v=b[p:e];assert all(32<=x<127 for x in v);fields.append((p,e+1,v));p=e+1;return v
    read()
    def typed(cls):
        tag=read();assert tag in (b'',cls)
        if tag:read()
    typed(b'rScheduler')
    for _ in range(6):read()
    typed(b'rNavigationMesh');typed(b'rOccluderEx');start_class=read()
    assert all(b[a:e]==v+b'\0' for a,e,v in fields)
    tokens=[m for m in re.finditer(rb'[ -~]+\x00',b[8:]) if m.group().startswith((b'scr\\',b'effect\\',b'sound\\'))]
    return ('STI' if start_class==b'rStartPos' else 'STI partial'),[1,len(fields),sum(bool(v) for _,_,v in fields),len(tokens),len(b)-p]

def main(root):
    samples={}
    def add(name,b):samples[(name.replace('\\','/').split('/')[-1].split('.')[0],hashlib.sha256(b).hexdigest())]=b
    for f in sorted(root.glob('ddon-*.zip')):
        with zipfile.ZipFile(f) as z:
            for path in z.namelist():
                if path.endswith('.arc'):
                    for (name,magic),b in unpack(z.read(path)).items():
                        if magic in (b'sti\0',b'sja\0'):add(name,b)
    with zipfile.ZipFile(root/'unitymt-research-0.4.14.zip') as z:
        for path in z.namelist():
            if path.endswith(('.sti','.sja')):add(path,z.read(path))
    totals={}; failures=collections.Counter()
    for (name,_),b in sorted(samples.items()):
        try:kind,row=survey(b)
        except (AssertionError,ValueError,s.error):failures[b[:3].decode()]+=1;continue
        acc=totals.setdefault(kind,[0]*len(row))
        for i,x in enumerate(row):acc[i]+=x
    assert totals.get('SJA',[0])[0]>=4 and totals.get('STI',[0])[0]>=1
    print('SJA: files, declared, actual, grid cells, path slots, neighbour slots, nonempty paths')
    print('STI: files, framed strings, nonempty strings, scanned path tokens, opaque tail bytes')
    print(totals,'strict survey failures:',dict(failures),'unique resources:',len(samples))
if __name__=='__main__':main(Path(sys.argv[1]))
