"""Independent GPL v70 simple-group framing audit; optional private env bundle."""
import collections, struct, sys, zipfile
from pathlib import Path
from ddon_inn_probe import unpack

def parse(b):
    assert b[:12] == b'gpl\0'+struct.pack('<II',70,512)
    flags=[i for i,x in enumerate(struct.unpack_from('<512I',b,12)) if x>>31]
    declared,*extra=struct.unpack_from('<10I',b,2060)
    assert declared==len(flags)
    total=extra[0]
    if any(extra[1:]): return None
    p=2100; groups=[]
    for slot in flags:
        ident,n=struct.unpack_from('<II',b,p)
        assert ident&511==slot and n<=65536 and p+89+16*n<=len(b)
        rows=[struct.unpack_from('<4I',b,p+8+j*16) for j in range(n)]
        suffix=p+8+16*n
        assert b[suffix+6:suffix+8]==b'\xcd\xcd'
        groups.append((ident,rows));p=suffix+81
    assert p==len(b) and sum(len(rows) for _,rows in groups)==total and total<=100000
    return groups

def main():
    resources={}
    for path in sorted(Path(sys.argv[1]).glob('ddon-*.zip')):
        with zipfile.ZipFile(path) as z:
            for name in z.namelist():
                if name.endswith('.arc'): resources.update(unpack(z.read(name)))
    if len(sys.argv)>2:
        with zipfile.ZipFile(sys.argv[2]) as z:
            for name in z.namelist():
                if name.endswith('.gpl'):
                    key=('scr\\st0322\\etc\\'+Path(name).stem,b'gpl\0')
                    assert resources[key]==z.read(name),name
    totals=collections.Counter(); sample=None
    for (path,magic),b in sorted(resources.items()):
        if magic!=b'gpl\0':continue
        g=parse(b);totals['files']+=1
        if g is None:totals['extended']+=1;continue
        totals['simple']+=1;totals['groups']+=len(g);totals['children']+=sum(len(rows) for _,rows in g)
        stage=int(path.split('\\')[1][2:]);assert all(row[0]==stage for _,rows in g for row in rows)
        if stage==322:
            category=path[-1];sample=b
            for _,rows in g:
                for stageid,group,x,y in rows:
                    lot=f'scr\\st0322\\etc\\st0322_00m00n_{category}{group:02d}'
                    assert x==y==0 and (lot,b'lot\0') in resources,lot
                    totals['inn_lot_matches']+=1
        print(path,len(g),sum(len(rows) for _,rows in g))
    assert totals==dict(files=13,extended=3,simple=10,groups=702,children=1084,inn_lot_matches=11),totals
    for offset,replacement in [(2064,struct.pack('<I',99)),(2100,struct.pack('<I',511)),(2104,struct.pack('<I',0xffffffff)),(2130,b'\0\0')]:
        bad=sample[:offset]+replacement+sample[offset+len(replacement):]
        try:parse(bad)
        except (AssertionError,struct.error):pass
        else:raise AssertionError('accepted malformed sample at '+str(offset))
    for bad in (sample[:-1],sample+b'\0'):
        try:parse(bad)
        except (AssertionError,struct.error):pass
        else:raise AssertionError('accepted incorrect length')
    print('PASS',dict(totals),'6 malformed cases rejected')
if __name__=='__main__':main()
