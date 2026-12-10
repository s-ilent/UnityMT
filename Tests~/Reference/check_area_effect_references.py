"""Original affected object EFL texture/atlas references, metadata-only fixture."""
import argparse
import hashlib
import json
import struct
import zipfile
import zlib
from pathlib import Path
from ddon_inn_probe import decryptor

TEX, EAN = 0x241f5deb, 0x4e397417
OBJECTS = (507110, 507382, 507383)


def inspect(data):
    assert data[:8] == b'EFL\0' + struct.pack('<I', 0x20120306)
    assert struct.unpack_from('<I', data, 8)[0] == len(data)-48
    n, m = struct.unpack_from('<HH', data, 16)
    descriptors = list(struct.iter_unpack('<4I', data[48:48+16*n]))
    offsets = {word >> 8 for row in descriptors for word in row}
    offsets.update(struct.unpack_from(f'<{m}I', data, 48+16*n))
    tail, = struct.unpack_from('<I', data, 44)
    if tail:
        offsets.add(tail)
    assert all(16*n+4*m <= o < len(data)-48 and o % 16 == 0 for o in offsets)
    ordered = sorted(offsets | {len(data)-48})
    bounds = dict(zip(ordered, ordered[1:]))
    refs = []
    # These three original effects contain the previously established primitive
    # TEX/EAN slots. Check unique original particle ownership and slot boundaries.
    for word in sorted({row[1] for row in descriptors}):
        o, kind = word >> 8, word & 255
        if kind not in (0, 1, 2):
            continue
        assert all(row[1] == word for row in descriptors if row[1] >> 8 == o)
        assert not any(row[j] >> 8 == o for row in descriptors for j in (0, 2, 3))
        assert bounds[o]-o >= 368
        p = 48+o
        def path(at):
            raw = data[at:at+64]
            assert len(raw) == 64 and b'\0' in raw
            value = raw.split(b'\0', 1)[0].decode('ascii')
            return value.replace('\\', '/')
        texture, atlas = path(p+112), path(p+304)
        assert texture.startswith('effect/tex/cm/') and texture == atlas+'_BM'
        assert not path(p+176) and not path(p+240)
        refs.extend([[p+112, 'TEX', texture], [p+304, 'EAN', atlas]])
    return sorted(refs)


def report(bundle):
    dec = decryptor()
    rows = []
    with zipfile.ZipFile(bundle) as z:
        for object_id in OBJECTS:
            name = f'om{object_id}.arc'
            raw = z.read(name)
            assert raw[:6] == b'ARCC\x07\0'
            entries = []
            for i in range(struct.unpack_from('<H', raw, 6)[0]):
                h = dec(raw[8+80*i:88+80*i])
                path = h[:64].split(b'\0')[0].decode().replace('\\', '/')
                kind, size, flags, off = struct.unpack_from('<4I', h, 64)
                assert off+size <= len(raw)
                entries.append((i, path, kind, size, flags, off))
            def read(entry):
                _, _, _, size, flags, off = entry
                data = zlib.decompress(dec(raw[off:off+size]))
                assert len(data) == flags & 0x1fffffff
                return data
            e, = [e for e in entries if e[2] == 0x6d5ae854]
            data = read(e)
            refs = inspect(data)
            for _, kind, path in refs:
                hits = [a for a in entries if a[1] == path and a[2] == (TEX if kind == 'TEX' else EAN)]
                if kind == 'TEX':
                    assert not hits
                else:
                    target, = hits
                    assert read(target)[:4] == b'EAN\0'
            rows.append(dict(archive=name, ordinal=e[0], path=e[1],
                             sha256=hashlib.sha256(data).hexdigest(), references=refs))
    assert sum(len(r['references']) for r in rows) == 44
    assert len({p for r in rows for _, k, p in r['references'] if k == 'TEX'}) == 9
    return rows


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('bundle', type=Path)
    p.add_argument('--expected', type=Path)
    a = p.parse_args()
    rows = report(a.bundle)
    if a.expected:
        assert rows == json.loads(a.expected.read_text())
    print(json.dumps(rows, separators=(',', ':')))
