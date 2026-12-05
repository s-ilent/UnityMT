"""Independent PC MFX annotation prefix audit. Metadata only; no original bytes exported."""
import argparse
import collections
import hashlib
import json
import struct
from pathlib import Path


def audit(data):
    def require(ok, reason):
        if not ok:
            raise ValueError(reason)

    def word(p):
        return struct.unpack_from('<I', data, p)[0]

    def string(p):
        require(strings < p < len(data), 'string offset')
        end = data.find(b'\0', p, min(len(data), p+4097))
        require(end > p, 'string boundary')
        return data[p:end]

    require(data[:4] == b'MFX\0' and word(4) == 0x214035, 'MFX header')
    count, strings = word(12)-1, word(16)
    require(0 < count <= 4095 and 24+4*count <= strings < len(data), 'directory')
    offsets = struct.unpack_from('<'+'I'*count, data, 24) + (strings,)
    require(offsets[0] == 24+4*count, 'directory boundary')
    names, rows = {}, []
    for i, (p, end) in enumerate(zip(offsets, offsets[1:]), 1):
        require(p+24 <= end <= strings and not (p|end)&3, 'record span')
        require(word(p+12)>>16 == i, 'record slot')
        if word(p+8)&255 != 2:
            continue
        name = string(strings+word(p)).decode('utf-8')
        require(name not in names, 'duplicate function')
        names[name] = i
        start, stop = p+84, word(p+36)
        require(stop-start in (0,32,64) and stop <= end, 'annotation prefix')
        n = (stop-start)//32
        for j in range(n):
            at, value = start+28*j, start+28*n+4*j
            d = struct.unpack_from('<7I', data, at)
            require(d[6] == value, 'annotation value pointer')
            label = string(strings+d[0]).decode('utf-8')
            raw = word(value)
            row = dict(owner=i, name=label, descriptor=at, value=value, raw=raw)
            if (d[1]>>19&7, d[2]&15, d[2]>>4&15, d[2]>>8&15, d[2]>>20) == (2,7,1,1,1):
                b = string(strings+raw)
                row.update(string_offset=strings+raw, string_length=len(b), string_sha256=hashlib.sha256(b).hexdigest())
                try:
                    row['utf8'] = True
                    decoded = b.decode('utf-8')
                except UnicodeDecodeError:
                    row['utf8'] = False
                    decoded = b.decode('cp932', errors='replace')
                if label in ('ReferenceFunction', 'DefaultFunction'):
                    row['target'] = decoded
            rows.append(row)
    for row in rows:
        if 'target' in row:
            row['target_slot'] = names.get(row['target'], 0)
    return dict(sha256=hashlib.sha256(data).hexdigest(), functions=len(names), annotations=rows,
                counts=dict(collections.Counter(r['name'] for r in rows)))


def selftest():
    # A single synthetic function, one string annotation with a missing target.
    p, strings = 28, 144
    b = bytearray(strings)+b'\0f\0DefaultFunction\0missing\0'
    def w(at, value):
        struct.pack_into('<I', b, at, value)
    for at,v in ((0,0x58464d),(4,0x214035),(12,2),(16,strings),(24,p),
                 (p,1),(p+8,2),(p+12,1<<16),(p+36,strings),
                 (p+84,3),(p+88,2<<19),(p+92,0x100117),(p+108,p+112),(p+112,19)):
        w(at,v)
    r = audit(b)
    assert r['counts'] == {'DefaultFunction':1} and r['annotations'][0]['target_slot'] == 0
    for at,value in ((p+108,0),(p+36,strings-4),(p+112,0xffffffff)):
        old = struct.unpack_from('<I',b,at)[0]
        w(at,value)
        try:
            audit(b)
        except (ValueError,struct.error):
            pass
        else:
            raise AssertionError('malformed prefix accepted')
        w(at,old)
    print('PASS synthetic annotation and three malformed boundaries')


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--selftest', action='store_true')
    ap.add_argument('--mfx', type=Path)
    ap.add_argument('--out', type=Path)
    args = ap.parse_args()
    if args.selftest:
        selftest()
    else:
        if not args.mfx or not args.out:
            ap.error('--mfx and --out required')
        report = audit(args.mfx.read_bytes())
        with args.out.open('x', encoding='utf-8') as f:
            json.dump(report, f, indent=2)
        print(f"{report['functions']} functions; {len(report['annotations'])} annotations")
