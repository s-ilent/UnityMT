"""Independent earlier-source world table framing comparison; metadata only."""
import argparse
import hashlib
import json
import random
import struct
from pathlib import Path

# Reviewed Season 2 loader widths, not validated PC codecs.
# magic32 requires exact full revision word; magic16 retains the upper dummy.
PROFILES = {
    'fmd': ('magic32', 0x00646d66, 18, 41),
    'msd': ('magic32', 0x0064736d, 0, 25),
    'msl': ('magic32', 0x006c736d, 0, 4),
    'sts': ('plain', 0, 0, 9),
    'wal': ('plain', 0, 352, 29),
    'lcd': ('magic32', 0x0064636c, 16, 33),
    'nmp': ('plain', 0, 0, 12),
    'nci': ('plain', 0, 2, 8),
    'ncs': ('plain', 0, 5, 22),
    'nsp': ('plain', 0, 1, 9),
    'sta': ('plain', 0, 0, 4),
    'omp': ('magic16', 0x004c4254, 56, 351),
    'occ': ('magic16', 0x0043434f, 3411, 65),
    'ali': ('magic16', 0x004c4254, 1, 44),
    'eli': ('plain', 0, 3, 32),
    'ach': ('plain', 0, 3, 4),
    'acv': ('plain', 0, 2, 14),
    'alp': ('plain', 0, 5, 804),
    'amr': ('plain', 0, 4, 9),
    'blow_save': ('plain', 0, 2, 8),
    'cda': ('plain', 0, 1, 8),
    'cdarate': ('plain', 0, 1, 8),
    'cdl': ('plain', 0, 17, 26),
    'cdl_pawn': ('plain', 0, 2, 12),
    'damage_save': ('plain', 0, 2, 16),
    'damage_spadj': ('plain', 0, 2, 4),
    'dja': ('plain', 0, 9, 64),
    'dja_pawn': ('plain', 0, 2, 16),
    'ero_addtime': ('plain', 0, 1, 8),
    'sbv': ('plain', 0, 2, 24),
    'crs': ('plain', 0, 65, 324),
    'fng': ('plain', 0, 1, 13),
    'fni': ('plain', 0, 1, 12),
    'fnl': ('plain', 0, 1, 14),
    'csl': ('plain', 0, 1, 16),
    'slm': ('plain', 0, 2, 12),
    'ir_adj': ('plain', 0, 1, 8),
    'ir_adj_pl': ('plain', 0, 1, 8),
    'osp': ('plain', 0, 23, 30),
    'wpn_ofs': ('plain', 0, 3, 132),
    'equip_preset': ('plain', 0, 7, 4),
    'fedt_jntpreset': ('plain', 0, 256, 40),
    'tco': ('plain', 0, 272, 20),
    'hmpre': ('plain', 0, 7, 19),
    'hmeq': ('plain', 0, 3, 44),
    'hmeparam': ('plain', 0, 10, 92),
}


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def parse(data, profile):
    # Returns only exact candidate ranges, not payloads or inferred runtime values.
    sections = []
    if profile != 'col':
        kind, magic, version, stride = PROFILES[profile]
        if kind == 'plain':
            actual, count = struct.unpack_from('<II', data)
            start = 8
        elif kind == 'magic16':
            signature, actual, _, count = struct.unpack_from('<IHHI', data)
            require(signature == magic, 'signature')
            start = 12
        else:
            signature, actual, count = struct.unpack_from('<III', data)
            require(signature == magic, 'signature')
            start = 12
        # Retail WAL v353 is a separate opaque-row framing profile.
        if profile == 'wal' and actual == 353:
            version, stride = 353, 33
        if profile == 'osp' and actual == 37:
            version = 37  # same framing candidate; no earlier field mapping
        require(actual == version, 'revision')
        require(count <= 1000000 and start + count * stride == len(data), 'count / EOF')
        return [[0, -1, 0, start, start, count, stride]]
    signature, version, _ = struct.unpack_from('<IHH', data)
    require(signature == 0x004c4f43 and version == 110, 'COL header')
    pos, budget = 8, 100000

    def root():
        nonlocal pos, budget
        at = pos
        revision, n = struct.unpack_from('<II', data, pos)
        pos += 8
        require(revision == 110 and n <= budget, 'nested header / budget')
        budget -= n
        return at, n

    def table(layout, owner, header, count, stride):
        nonlocal pos
        require(count * stride <= len(data) - pos, 'nested table')
        sections.append([layout, owner, header, 8 if header >= 0 else 0, pos, count, stride])
        pos += count * stride

    at, n = root()
    table(0, -1, at, n, 7)
    at, nodes = root()
    sections.append([-1, -1, at, 8, pos, nodes, 0])
    for i in range(nodes):
        at, n = root()
        table(1, i, at, n, 73)
        table(2, i, -1, 1, 16)
    at, n = root()
    table(3, -1, at, n, 275)
    require(pos == len(data), 'COL EOF')
    return sections


def compare(data, profile):
    try:
        return {'exact_candidate': True, 'sections': parse(data, profile)}
    except (ValueError, struct.error) as exc:
        return {'exact_candidate': False, 'sections': [], 'reason': str(exc)}


def selftest():
    samples = []
    for profile, (kind, magic, version, stride) in PROFILES.items():
        header = (struct.pack('<II', version, 2) if kind == 'plain' else
                  struct.pack('<IHHI', magic, version, 0xabcd, 2) if kind == 'magic16' else
                  struct.pack('<III', magic, version, 2))
        data = header + bytes(2 * stride)
        assert parse(data, profile) == [[0, -1, 0, len(header), len(header), 2, stride]]
        for invalid in (data[:-1], data+b'\0', header[:-4]+b'\xff'*4+data[len(header):]):
            assert not compare(invalid, profile)['exact_candidate']
        samples.append((profile, data))
    root = lambda n: struct.pack('<II', 110, n)
    col = (struct.pack('<IHH', 0x004c4f43, 110, 0xabcd) + root(1) + bytes(7) + root(2) +
           root(1) + bytes(73+16) + root(0) + bytes(16) + root(1) + bytes(275))
    rows = parse(col, 'col')
    assert len(rows) == 7 and rows[2][5:] == [1, 73] and rows[4][5:] == [0, 73]
    assert rows[-1][4] + 275 == len(col)
    assert not compare(col+b'\0', 'col')['exact_candidate']
    samples.append(('col', col))
    wal = struct.pack('<II', 353, 2) + bytes(66)
    assert parse(wal, 'wal') == [[0, -1, 0, 8, 8, 2, 33]]
    assert not compare(struct.pack('<II', 353, 2) + bytes(58), 'wal')['exact_candidate']
    samples.append(('wal', wal))
    osp = struct.pack('<II', 37, 2) + bytes(60)
    assert parse(osp, 'osp') == [[0, -1, 0, 8, 8, 2, 30]]
    samples.append(('osp', osp))
    truncations = 0
    for profile, data in samples:
        for length in range(len(data)):
            assert not compare(data[:length], profile)['exact_candidate']
            truncations += 1
    rng = random.Random(20261206)
    for _ in range(3000):
        profile, data = rng.choice(samples)
        b = bytearray(data)
        b[rng.randrange(len(b))] ^= rng.randrange(1, 256)
        r = compare(b, profile)
        if r['exact_candidate']:
            assert all(0 <= row[4] <= len(b) and row[4]+row[5]*row[6] <= len(b) for row in r['sections'])
    print(f'PASS {len(samples)} synthetic profiles; {truncations} proper truncations; 3000 mutations')


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--selftest', action='store_true')
    ap.add_argument('--root', type=Path)
    ap.add_argument('--out', type=Path)
    a = ap.parse_args()
    if a.selftest:
        selftest()
        return 0
    if not a.root or not a.root.is_dir() or not a.out:
        ap.error('--root and --out required')
    if a.out.resolve().is_relative_to(a.root.resolve()):
        ap.error('output must be outside input root')
    total = matched = 0
    with a.out.open('x', encoding='utf-8') as out:
        for path in sorted(a.root.rglob('*')):
            if not path.is_file():
                continue
            profile = path.suffix.lower().lstrip('.')
            if profile.startswith('mt'):
                profile = profile[2:]
            if profile not in PROFILES and profile != 'col':
                continue
            require(path.resolve().is_relative_to(a.root.resolve()), 'sample outside input root')
            data = path.read_bytes()
            r = compare(data, profile)
            out.write(json.dumps(dict(file=path.relative_to(a.root).as_posix(), profile=profile,
                                      sha256=hashlib.sha256(data).hexdigest(), **r))+'\n')
            total += 1
            matched += r['exact_candidate']
        out.write(json.dumps(dict(summary=dict(samples=total, exact_candidates=matched)))+'\n')
    print(f'{matched}/{total} exact candidates; this is not retail semantic validation')
    return 0 if total else 1


if __name__ == '__main__':
    raise SystemExit(main())
