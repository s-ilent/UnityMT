"""Verify the original Mysree STI class/path joins in a supplied PC stage ARC."""
import argparse
import hashlib
import json
import struct
import zlib
from pathlib import Path
from ddon_inn_probe import decryptor


def digest(data):
    return hashlib.sha256(data).hexdigest()


def inspect(archive):
    assert archive[:6] == b'ARCC\x07\0'
    dec = decryptor()
    stem = 'scr/st0100/etc/st0100'
    entries = []
    count, = struct.unpack_from('<H', archive, 6)
    for i in range(count):
        h = dec(archive[8+80*i:88+80*i])
        path = h[:64].split(b'\0')[0].decode().replace('\\', '/')
        kind, size, flags, offset = struct.unpack_from('<4I', h, 64)
        if path != stem:
            continue
        assert offset >= 8+80*count and offset+size <= len(archive)
        data = zlib.decompress(dec(archive[offset:offset+size]))
        assert len(data) == flags & 0x1fffffff
        entries.append((i, kind, data))
    sti, = [(i, data) for i, kind, data in entries if kind == 0x2e11e10e]
    ordinal, data = sti
    assert data[:8] == b'sti\0\x09\x01\0\0'
    refs = []
    for cls, magic in [('rStartPos', b'XFS\0'), ('rLocationData', b'lcd\0')]:
        kind = (zlib.crc32(cls.encode('ascii')) ^ 0xffffffff) & 0x7fffffff
        prefix = cls.encode('ascii')+b'\0'
        token = stem.replace('/', '\\').encode('ascii')+b'\0'
        pair = prefix+token
        start = data.index(pair)
        assert data.count(pair) == 1
        target, = [(i, b) for i, t, b in entries if t == kind]
        i, payload = target
        assert payload[:4] == magic
        refs.append(dict(className=cls, typeId=f'{kind:08x}', pathOffset=start+len(prefix),
                         pathLength=len(token), targetOrdinal=i, targetBytes=len(payload),
                         targetSha256=digest(payload)))
    return dict(archiveSha256=digest(archive), stem=stem, stiOrdinal=ordinal,
                stiSha256=digest(data), references=refs)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('archive', type=Path)
    p.add_argument('--expected', type=Path)
    args = p.parse_args()
    report = inspect(args.archive.read_bytes())
    if args.expected:
        assert report == json.loads(args.expected.read_text())
    print(json.dumps(report, indent=2))
