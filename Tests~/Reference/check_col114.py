"""Bounded retail COL v114 object-collision framing, metadata-only fixture."""
import argparse
import hashlib
import json
import struct
import zipfile
import zlib
from pathlib import Path
from ddon_inn_probe import decryptor


def inspect(data):
    assert data[:12] == b'COL\0' + struct.pack('<II', 114, 114)
    count, = struct.unpack_from('<I', data, 12)
    assert count in (0, 1)
    assert len(data) == 137 + 19 * count
    node = 16 + 19 * count
    rev, identity, nodes, geom_rev, geoms = struct.unpack_from('<5I', data, node)
    assert (rev, nodes, geom_rev, geoms) == (114, 1, 114, 1)
    assert identity != 0
    attack = len(data) - 12
    assert struct.unpack_from('<3I', data, attack) == (114, identity, 0)
    return dict(identity=f'{identity:08x}', indexCount=count, nodeOffset=node,
                geometryOffset=node+20, suffixOffset=attack-16, attackOffset=attack)


def report(path):
    dec = decryptor()
    rows = []
    mutations = 0
    with zipfile.ZipFile(path) as bundle:
        for name in sorted(bundle.namelist()):
            if not name.endswith('.arc'):
                continue
            arc = bundle.read(name)
            assert arc[:6] == b'ARCC\x07\0'
            entries = []
            for i in range(struct.unpack_from('<H', arc, 6)[0]):
                h = dec(arc[8+80*i:88+80*i])
                stem = h[:64].split(b'\0')[0].decode().replace('\\', '/')
                kind, size, flags, offset = struct.unpack_from('<4I', h, 64)
                if kind not in (0x52650ba4, 0x199c56c0):
                    continue
                assert offset+size <= len(arc)
                data = zlib.decompress(dec(arc[offset:offset+size]))
                assert len(data) == flags & 0x1fffffff
                entries.append((i, stem, kind, data))
            for i, stem, kind, data in entries:
                if kind != 0x199c56c0:
                    continue
                result = inspect(data)
                identity = zlib.crc32(stem.replace('/', '\\').encode()) ^ 0xffffffff
                assert result['identity'] == f'{identity:08x}'
                obj, = [b for _, _, t, b in entries if t == 0x52650ba4]
                assert obj[:8] == b'OMPP' + struct.pack('<I', 69) and len(obj) == 406
                assert struct.unpack_from('<II', obj, 20) == (identity, kind)
                rows.append(dict(archive=name, ordinal=i, path=stem,
                                 sha256=hashlib.sha256(data).hexdigest(), bytes=len(data),
                                 objectId=struct.unpack_from('<I', obj, 8)[0],
                                 hasPrimaryModel=struct.unpack_from('<I', obj, 12)[0] != 0,
                                 hasEffectProvider=struct.unpack_from('<I', obj, 60)[0] != 0,
                                 **result))
                # Every proper truncation and a changed envelope/count/hash are rejected.
                for stop in range(len(data)):
                    try:
                        inspect(data[:stop])
                    except (AssertionError, struct.error):
                        mutations += 1
                    else:
                        raise AssertionError('accepted proper truncation')
                node = result['nodeOffset']
                attack = result['attackOffset']
                for offset in (4, 8, 12, node, node+4, node+8, node+12, node+16, attack, attack+4, attack+8):
                    bad = bytearray(data)
                    bad[offset+3] ^= 0x80
                    try:
                        inspect(bad)
                    except (AssertionError, struct.error):
                        mutations += 1
                    else:
                        raise AssertionError(f'accepted changed header {offset}')
    return dict(resources=rows, negativeCases=mutations)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('bundle', type=Path)
    parser.add_argument('--expected', type=Path)
    args = parser.parse_args()
    result = report(args.bundle)
    if args.expected:
        assert result == json.loads(args.expected.read_text())
    print(json.dumps(result, indent=2))
