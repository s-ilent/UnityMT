"""Read-only PC source audit for the reported Mysree texture/model issues.
Pass --rom the original nativePC/rom directory. No source payloads are written.
--selftest exercises synthetic directory and MRL records, not retail content.
"""
import argparse
import hashlib
import json
import struct
import tempfile
import zlib
from pathlib import Path

TEXTURE = 0x241f5deb
MATERIAL = 0x2749c8a8
OBJECT = 0x52650ba4
MODEL = 0x58a15856
MATERIAL_OBJECTS = (507220, 507200, 507250, 500080, 500110, 500180)
PRIMARY_OBJECTS = (511150, 522121, 522590, 511151, 520090, 522620)
EFFECT_TEXTURES = tuple('effect/tex/cm/t_cm' + x + '_BM' for x in (
    '00_00', '01_00', '01_02', '02_01', '02_02', '04_00', '04_02', '05_00'))
MAX_PAYLOAD = 256 * 1024 * 1024


def directory(path, decode):
    with path.open('rb') as f:
        prefix = f.read(8)
        if not prefix:
            return []
        if len(prefix) != 8 or prefix[:6] != b'ARCC\x07\x00':
            raise ValueError('unsupported ARC header')
        count, = struct.unpack_from('<H', prefix, 6)
        raw = f.read(count * 80)
        if len(raw) != count * 80:
            raise ValueError('truncated ARC directory')
        size = path.stat().st_size
        entries = []
        for i in range(count):
            h = decode(raw[i*80:(i+1)*80])
            stem = h[:64].split(b'\0', 1)[0].decode('ascii').replace('\\', '/')
            typ, compressed, flags, offset = struct.unpack_from('<4I', h, 64)
            if offset < 8 + count*80 or compressed % 8 or offset + compressed > size:
                raise ValueError('invalid ARC entry')
            entries.append((stem, typ, compressed, flags & 0x1fffffff, offset))
        return entries


def payload(path, entry, decode):
    _, _, compressed, expected, offset = entry
    if max(compressed, expected) > MAX_PAYLOAD:
        raise ValueError('payload exceeds audit budget')
    with path.open('rb') as f:
        f.seek(offset)
        block = f.read(compressed)
    if len(block) != compressed:
        raise ValueError('truncated payload')
    stream = zlib.decompressobj()
    data = stream.decompress(decode(block), expected + 1)
    if not stream.eof or len(data) != expected or len(stream.unused_data) > 7:
        raise ValueError('invalid compressed payload')
    return data


def material_rows(data):
    if data[:8] != b'MRL\x00\x22\x00\x00\x00' or len(data) < 28:
        raise ValueError('unsupported MRL header')
    nm, nt, _, to, mo = struct.unpack_from('<5I', data, 8)
    if to + 76*nt > len(data) or mo + 60*nm > len(data):
        raise ValueError('truncated MRL tables')
    textures = []
    for i in range(nt):
        start = to + i*76
        typ, = struct.unpack_from('<I', data, start)
        path = data[start+12:start+76].split(b'\0', 1)[0].decode('ascii').replace('\\', '/') if typ == TEXTURE else None
        textures.append((typ, path))
    rows = []
    for i in range(nm):
        h = struct.unpack_from('<15I', data, mo + 60*i)
        count, offset = h[6] & 4095, h[13]
        if offset + 12*count > len(data):
            raise ValueError('truncated MRL commands')
        slots = []
        for j in range(count):
            tag, value, _ = struct.unpack_from('<3I', data, offset + 12*j)
            if tag & 15 == 3 and tag >> 20 == 0x36d:
                typ, path = textures[value-1] if 1 <= value <= nt else (None, None)
                slots.append({'index': value, 'type': None if typ is None else f'{typ:08x}', 'path': path})
        rows.append({'hash': f'{h[1]:08x}', 'legacyAlbedo': slots})
    return rows


def lookup(rom, stems, decode):
    hits = {stem: [] for stem in stems}
    errors = []
    for arc in sorted(rom.rglob('*.arc')):
        try:
            for entry in directory(arc, decode):
                if entry[1] == TEXTURE and entry[0] in hits:
                    hits[entry[0]].append((arc, entry))
        except (OSError, ValueError, struct.error) as exc:
            errors.append({'archive': arc.relative_to(rom).as_posix(), 'error': str(exc)})
    results = {}
    for stem, entries in sorted(hits.items()):
        copies = []
        for arc, entry in entries:
            row = {'archive': arc.relative_to(rom).as_posix()}
            try:
                data = payload(arc, entry, decode)
                row.update(sha256=hashlib.sha256(data).hexdigest(), textureMagic=data[:4] == b'TEX\0')
            except (OSError, ValueError, zlib.error) as exc:
                row['error'] = str(exc)
            copies.append(row)
        status = ('incomplete-index' if errors else 'absent' if not copies else
                  'unreadable-or-wrong-magic' if any(not r.get('textureMagic') for r in copies) else
                  'verified' if len({r['sha256'] for r in copies}) == 1 else 'conflicting-copies')
        results[stem] = {'status': status, 'copies': copies}
    return results, errors


def audit(rom, decode):
    rows = []
    stems = set(EFFECT_TEXTURES)
    for oid in sorted(set(MATERIAL_OBJECTS + PRIMARY_OBJECTS)):
        arc = rom / 'om' / f'om{oid:06d}.arc'
        row = {'object': f'om{oid:06d}', 'archive': arc.relative_to(rom).as_posix()}
        rows.append(row)
        try:
            entries = directory(arc, decode)
            op = [e for e in entries if e[:2] == (f'obj/om/ompp/omp{oid:06d}', OBJECT)]
            if len(op) != 1:
                raise ValueError('OMPP identity absent or ambiguous')
            data = payload(arc, op[0], decode)
            if len(data) != 406 or data[:4] != b'OMPP' or struct.unpack_from('<II', data, 4) != (69, oid):
                raise ValueError('OMPP framing or ID mismatch')
            primary, typ = struct.unpack_from('<II', data, 12)
            row['primaryHash'], row['primaryType'] = f'{primary:08x}', f'{typ:08x}'
            row['archiveEntries'] = len(entries)
            row['otherReferences'] = [{'offset': o, 'hash': f'{h:08x}', 'type': f'{t:08x}'}
                                      for o in (20, 28, 36, 60, 68, 112, 128, 136, 144, 160, 337, 353)
                                      for h, t in [struct.unpack_from('<II', data, o)] if h]
            models = [e for e in entries if primary and e[1] == typ == MODEL and
                      zlib.crc32(e[0].replace('/', '\\').encode('ascii')) ^ 0xffffffff == primary]
            row['modelMatches'] = [e[0] for e in models]
            if len(models) != 1:
                continue
            model = payload(arc, models[0], decode)
            if model[:4] != b'MOD\0' or len(model) < 8:
                raise ValueError('MOD signature mismatch')
            row['bones'], = struct.unpack_from('<H', model, 6)
            mr = [e for e in entries if e[:2] == (models[0][0], MATERIAL)]
            if len(mr) != 1:
                row['materialMatches'] = len(mr)
                continue
            row['mrl'] = mr[0][0]
            row['materials'] = material_rows(payload(arc, mr[0], decode))
            local = {e[0] for e in entries if e[1] == TEXTURE}
            for material in row['materials']:
                for slot in material['legacyAlbedo']:
                    if slot['path']:
                        slot['localTypedEntry'] = slot['path'] in local
                        stems.add(slot['path'])
        except (OSError, ValueError, struct.error, zlib.error) as exc:
            row['error'] = str(exc)
    textures, errors = lookup(rom, stems, decode)
    return {'objects': rows, 'textures': textures, 'indexErrors': errors}


def selftest():
    # Plain synthetic blocks exercise directory/payload/identity logic through
    # an injected identity decoder. Retail mode uses the existing Blowfish decoder.
    def arc(path, entries):
        headers, blocks = [], []
        offset = 8 + len(entries)*80
        for stem, typ, data in entries:
            block = zlib.compress(data)
            block += bytes(-len(block) % 8)
            headers.append(stem.encode().ljust(64, b'\0') + struct.pack('<4I', typ, len(block), len(data), offset))
            blocks.append(block)
            offset += len(block)
        path.write_bytes(b'ARCC' + struct.pack('<HH', 7, len(entries)) + b''.join(headers + blocks))
    decode = lambda b: b
    with tempfile.TemporaryDirectory() as temp:
        root = Path(temp)
        a = b'TEX\0synthetic-a'
        b = b'TEX\0synthetic-b'
        arc(root/'a.arc', [('shared', TEXTURE, a), ('conflict', TEXTURE, a), ('wrong-type', MODEL, a), ('wrong-magic', TEXTURE, b'NOPE')])
        arc(root/'b.arc', [('shared', TEXTURE, a), ('conflict', TEXTURE, b), ('Shared', TEXTURE, b)])
        stems = {'shared', 'conflict', 'wrong-type', 'wrong-magic', 'missing', 'Shared'}
        report, errors = lookup(root, stems, decode)
        assert not errors
        assert {k: v['status'] for k, v in report.items()} == {'shared': 'verified', 'Shared': 'verified', 'conflict': 'conflicting-copies', 'wrong-type': 'absent', 'wrong-magic': 'unreadable-or-wrong-magic', 'missing': 'absent'}
        assert len(report['shared']['copies']) == 2
        (root/'bad.arc').write_bytes(b'bad')
        report, errors = lookup(root, stems, decode)
        assert len(errors) == 1 and all(v['status'] == 'incomplete-index' for v in report.values())
    m = bytearray(28 + 76 + 120 + 12)
    struct.pack_into('<4s6I', m, 0, b'MRL\0', 34, 2, 1, 0, 28, 104)
    struct.pack_into('<I', m, 28, TEXTURE)
    m[40:46] = b'shared'
    struct.pack_into('<I', m, 108, 0x3df09cef)
    struct.pack_into('<I', m, 128, 1)
    struct.pack_into('<I', m, 156, 224)
    struct.pack_into('<3I', m, 224, 0x36d00003, 1, 0)
    rows = material_rows(m)
    assert rows == [{'hash': '3df09cef', 'legacyAlbedo': [{'index': 1, 'type': '241f5deb', 'path': 'shared'}]}, {'hash': '00000000', 'legacyAlbedo': []}]
    struct.pack_into('<I', m, 228, 2)
    assert material_rows(m)[0]['legacyAlbedo'] == [{'index': 2, 'type': None, 'path': None}]
    print('PASS: exact path/type, duplicate copies, conflicts, wrong magic, absent paths, incomplete index, MRL albedo present/absent/invalid index')


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--rom', type=Path)
    p.add_argument('--selftest', action='store_true')
    a = p.parse_args()
    if a.selftest:
        selftest()
    else:
        if a.rom is None or not (a.rom/'om').is_dir():
            p.error('--rom must identify the original nativePC/rom directory')
        from ddon_inn_probe import decryptor
        print(json.dumps(audit(a.rom, decryptor()), indent=2))
