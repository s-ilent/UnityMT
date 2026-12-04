"""Independent corpus survey of source schema/property links, not C# execution."""
import sys, zipfile
from collections import Counter
from pathlib import Path
from check_spatial_sound import schema, u, unpack
from check_xfs_values import parse

def survey(b, x):
    a = schema(b, x)
    base = x + 24
    fields = []
    for i, (_, descriptors) in enumerate(a['types']):
        p = base + u(b, base + i * 4)
        fields.append([(b[p+8+j*24+4], int.from_bytes(b[p+8+j*24+6:p+8+j*24+8], 'little')) for j in range(len(descriptors))])
    c = Counter(types=len(fields), descriptors=sum(map(len, fields)))
    def string(p, end):
        return b.index(0, p, end) + 1
    def obj(p, limit):
        assert p+4 <= limit
        tag = u(b,p); p += 4
        if tag in (0, 0xfffe):
            c['markers'] += 1; return p
        typ = (tag & 65535) >> 1
        assert tag & 1 and typ < len(fields) and p+4 <= limit
        end = p + u(b,p); p += 4
        assert p <= end <= limit
        c['objects'] += 1
        for code, width in fields[typ]:
            assert p+4 <= end
            n = u(b,p); p += 4
            assert n <= end-p
            c['properties'] += 1; c['values'] += n
            if not n: c['empty_properties'] += 1
            for _ in range(n):
                if code in (1,2): p = obj(p,end)
                elif code == 128:
                    assert p < end; flag=b[p]; p += 1; c['resource_values'] += 1
                    if flag == 2:
                        p=string(string(p,end),end); c['nonempty_resources'] += 1
                    else: assert flag == 0
                elif code == 14: p=string(p,end)
                else:
                    assert width == {3:1,4:1,5:2,9:2,6:4,10:4,12:4,15:4,20:16,47:32,57:64}[code]
                    p += width
                assert p <= end
        assert p == end
        return end
    stop = obj(a['value_offset'],len(b))
    ref = parse(b,x)
    assert stop == ref['end'] and c['objects'] == len(ref['frames']) and c['markers'] == len(ref['markers'])
    return c

def main(root):
    rs={}
    for z in sorted(root.glob('ddon-*.zip')):
        if not any(t in z.name for t in ('probe','props','trees','research')): continue
        with zipfile.ZipFile(z) as f:
            for n in f.namelist():
                if n.endswith('.arc'):
                    for (p,k),b in unpack(f.read(n)).items():
                        if k in (b'XFS\0',b'zon\0'): rs[p.replace('\\','/'),k]=b
    totals=Counter()
    for (p,k),b in sorted(rs.items()):
        x=0 if k==b'XFS\0' else b.index(b'XFS\0',16+u(b,12)+12)
        totals.update(survey(b,x))
    assert len(rs)==43 and totals['objects']==1716 and totals['markers']==127
    print('PASS',len(rs),'streams;',dict(totals))
if __name__=='__main__': main(Path(sys.argv[1]))
