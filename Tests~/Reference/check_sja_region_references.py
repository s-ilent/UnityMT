"""Original SJA region 05 metadata, sound and effect identity audit (metadata only)."""
import argparse
import hashlib
import json
import struct
import zipfile
import zlib
from pathlib import Path
from ddon_inn_probe import decryptor


def archive(raw, dec):
    assert raw[:6] == b'ARCC\x07\0'
    entries = []
    for i in range(struct.unpack_from('<H', raw, 6)[0]):
        h = dec(raw[8+80*i:88+80*i])
        path = h[:64].split(b'\0')[0].decode('ascii').replace('\\', '/')
        kind, size, flags, offset = struct.unpack_from('<4I', h, 64)
        assert offset+size <= len(raw)
        entries.append((i, path, kind, size, flags, offset))
    def read(e):
        _, _, _, size, flags, offset = e
        data = zlib.decompress(dec(raw[offset:offset+size]))
        assert len(data) == flags & 0x1fffffff
        return data
    return entries, read


def report(root):
    dec = decryptor()
    with zipfile.ZipFile(root/'ddon-research.zip') as z:
        entries, read = archive(z.read('st0100.arc'), dec)
        entry, = [e for e in entries if e[2] == 0x5d25e20a]
        data = read(entry)
    assert data[:8] == b'sja\0' + struct.pack('<I', 19)
    w, h = struct.unpack_from('<II', data, 24)
    p = 32+w*h
    n, = struct.unpack_from('<I', data, p)
    p += 4
    assert 5 < n <= 128
    records = []
    for region in range(n+1):
        fields = []
        for slot in range(12):
            if slot == 11:
                p += 20
            end = data.index(b'\0', p)
            path = data[p:end].decode('ascii').replace('\\', '/')
            fields.append((p, end+1-p, path))
            p = end+1
        p += 85
        records.append(fields)
    assert p == len(data)
    rows = []
    with zipfile.ZipFile(root/'ddon-mysree-probe.zip') as z:
        for slot, label, kind, magic, suffix in (
            (9, 'Metadata', 0x3efa7724, b'plt\0', '.arc'),
            (10, 'Sound', 0x2243c1dc, b'sar\0', '_sound.arc'),
            (11, 'Effect', 0x12191ba1, b'epv\0', '_nonfreq.arc'),
        ):
            offset, length, path = records[5][slot]
            name = 'nativePC/rom/stage/st0100/st0100_05'+suffix
            targets, read_target = archive(z.read(name), dec)
            target, = [e for e in targets if e[1] == path and e[2] == kind]
            payload = read_target(target)
            assert payload[:4] == magic
            rows.append(dict(slot=slot, name=label, offset=offset, length=length, path=path,
                             type=f'{kind:08x}', targetArchive=name, targetOrdinal=target[0],
                             targetBytes=len(payload), targetSha256=hashlib.sha256(payload).hexdigest()))
    return dict(sourceArchive='st0100.arc', sourceOrdinal=entry[0], sourcePath=entry[1],
                sourceSha256=hashlib.sha256(data).hexdigest(), region=5, references=rows)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('root', type=Path)
    p.add_argument('--expected', type=Path)
    a = p.parse_args()
    rows = report(a.root)
    if a.expected:
        assert rows == json.loads(a.expected.read_text())
    print(json.dumps(rows, indent=2))
