"""Earlier-source character/secondary-motion framing hypotheses, metadata only."""
import argparse
import hashlib
import json
import random
import struct
from pathlib import Path

TABLES = {'jex2': (3, 32), 'jnt_info': (259, 22), 'mot_filter': (2, 12),
          'motparam': (21, 13), 'edt_muscle': (256, 36), 'caip': (15, 32),
          'edt_color_def': (34, 45), 'edt_voice_pal': (34, 22),
          'edt_mod_pal': (34, 28), 'edt_tex_pal': (34, 28), 'edt_pset_pal': (34, 24)}
PROFILES = (*TABLES, 'jnt_order', 'ikctrl', 'swm', 'dwm')


def require(ok, message):
    if not ok:
        raise ValueError(message)


def parse(data, profile):
    pos = 0
    spans = []

    def word():
        nonlocal pos
        v, = struct.unpack_from('<I', data, pos)
        pos += 4
        return v

    def section(count, stride, owner=-1):
        nonlocal pos
        require(count * stride <= len(data) - pos, 'span boundary')
        spans.append([pos, count, stride, owner])
        pos += count * stride

    if profile in TABLES:
        version, stride = TABLES[profile]
        actual = word()
        require(actual == version or (actual == 35 and profile in
                ('edt_mod_pal', 'edt_tex_pal', 'edt_pset_pal')), 'revision')
        section(word(), stride)
    elif profile == 'jnt_order':
        require(word() == 3, 'revision')
        n = word()
        require(n <= 100000 and n <= (len(data)-pos)//4, 'order count')
        for i in range(n):
            section(word(), 1, i)
    elif profile == 'ikctrl':
        require(word() == 2, 'revision')
        section(1, 56)
        section(word(), 4)
    elif profile == 'swm':
        require(word() == 0x4d5753 and word() & 0xffff == 3805, 'header')
        section(word(), 64)
        section(word(), 1)
        section(1, 12)
    elif profile == 'dwm':
        require(word() == 0x4d5744 and word() & 255 == 53, 'header')
        section(1, 31*4)
        lods = word() or 1
        require(lods <= 256, 'LOD count')
        for i in range(lods):
            particles, height, _ = struct.unpack_from('<III', data, pos)
            section(1, 12, i)
            for stride in (8,)*10 + (16,)*2 + (8,)*2:
                section(32*height, stride, i)
            section(word(), 1, i)
            section(particles, 4, i)
            section(particles, 4, i)
        section(1, 4)
        section(word(), 4)
        n = word()
        section(n, 4)
        section(n, 4)
    else:
        raise ValueError('unknown profile')
    require(pos == len(data), 'EOF mismatch')
    return spans


def compare(data, profile):
    try:
        return dict(exact_candidate=True, sections=parse(data, profile))
    except (ValueError, struct.error) as exc:
        return dict(exact_candidate=False, sections=[], reason=str(exc))


def fixture(profile):
    w = lambda *v: struct.pack('<'+'I'*len(v), *v)
    if profile in TABLES:
        revision, stride = TABLES[profile]
        return w(revision, 2) + bytes(2*stride)
    if profile == 'jnt_order':
        return w(3, 2, 3)+b'\xff\x01\x01'+w(0)
    if profile == 'ikctrl':
        return w(2)+bytes(56)+w(2, 1, 2)
    if profile == 'swm':
        return w(0x4d5753, 0x12340000|3805, 1)+bytes(64)+w(3)+b'abc'+bytes(12)
    # Declared zero LOD means one serialized LOD in the earlier loader.
    return (w(0x4d5744, 0x12000035)+bytes(124)+w(0, 2, 1, 0)+bytes(4096)+
            w(3)+b'abc'+w(1, 2, 3, 4, 32, 2, 5, 6, 1, 7, 8))


def selftest():
    cases = [(p, fixture(p)) for p in PROFILES]
    for p in ('edt_mod_pal', 'edt_tex_pal', 'edt_pset_pal'):
        cases.append((p, struct.pack('<I', 35) + fixture(p)[4:]))
    truncations = 0
    for p, data in cases:
        result = compare(data, p)
        assert result['exact_candidate'], (p, result)
        assert not compare(data+b'\0', p)['exact_candidate']
        for n in range(len(data)):
            assert not compare(data[:n], p)['exact_candidate'], (p, n)
            truncations += 1
    assert parse(fixture('dwm'), 'dwm')[2] == [148, 32, 8, 0]
    assert len(parse(fixture('dwm'), 'dwm')) == 23
    rng = random.Random(20261206)
    for _ in range(3000):
        p, data = rng.choice(cases)
        b = bytearray(data)
        b[rng.randrange(len(b))] ^= rng.randrange(1, 256)
        r = compare(b, p)
        assert all(0 <= at <= at+n*s <= len(b) for at,n,s,_ in r['sections'])
    print(f'PASS {len(cases)} candidate profiles; {truncations} truncations; 3000 mutations')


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
    total = exact = 0
    with a.out.open('x', encoding='utf-8') as out:
        for path in sorted(a.root.rglob('*')):
            if not path.is_file():
                continue
            profile = path.suffix.lower().lstrip('.')
            if profile.startswith('mt'):
                profile = profile[2:]
            if profile not in PROFILES:
                continue
            require(path.resolve().is_relative_to(a.root.resolve()), 'sample outside input root')
            data = path.read_bytes()
            r = compare(data, profile)
            out.write(json.dumps(dict(file=path.relative_to(a.root).as_posix(), profile=profile,
                                      sha256=hashlib.sha256(data).hexdigest(), **r))+'\n')
            total += 1
            exact += r['exact_candidate']
        out.write(json.dumps(dict(summary=dict(samples=total, exact_candidates=exact)))+'\n')
    print(f'{exact}/{total} exact framing candidates; not semantic validation')
    return 0 if total else 1


if __name__ == '__main__':
    raise SystemExit(main())
