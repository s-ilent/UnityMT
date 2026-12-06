"""Independent framing checks for earlier-source environment candidates.

No game assets are embedded. --root reads local extracted resources and emits
metadata only. A matching frame does not establish retail field semantics.
"""
import argparse
import hashlib
import json
import struct
from pathlib import Path


CLASSES = ('rSky', 'rSky', 'rScheduler', 'rModel', 'rTexture', 'rStarCatalog')
PROFILES = ('sky', 'stc', 'wtf', 'wte', 'wsi', 'rtex')


def parse(data, profile):
    def word(at):
        return struct.unpack_from('<I', data, at)[0]

    def need(ok):
        if not ok:
            raise ValueError('invalid frame')

    def string(at, limit):
        end = data.find(b'\0', at, min(len(data), at + limit))
        need(end >= at and all(32 <= x < 127 for x in data[at:end]))
        return data[at:end].decode('ascii'), end + 1

    refs = []

    def path(at, cls, pair):
        if pair:
            actual, at = string(at, 64)
            if not actual:
                refs.append(None)
                return at
            need(actual == cls)
        value, end = string(at, 64 if pair else 4096)
        refs.append([cls, value, at, end - at])
        return end

    rows = None
    if profile == 'sky':
        need(data[:4] == b'SKY ' and word(4) == 6)
        p = path(116, 'rTexture', False)
        p = path(p + 120, 'rTexture', False)
    elif profile == 'wsi':
        need(data[:4] == b'WSI_' and word(4) == 7)
        p = 8
        for cls in CLASSES:
            p = path(p, cls, True)
        p += 44
    elif profile == 'wte':
        need(word(0) == 1 and word(4) <= min(10000, (len(data) - 8) // 5))
        p = 8
        for _ in range(word(4)):
            word(p)
            p = path(p + 4, 'rWeatherEffectParam', True)
    elif profile in ('stc', 'wtf'):
        if profile == 'stc':
            need(data[:4] == b'STAR' and word(4) == 0)
            start, stride = 12, 16
        else:
            need(word(0) == 3)
            start, stride = 8, 28
        count = word(start - 4)
        need(count <= 100000)
        p = start + count * stride
        rows = [start, count, stride]
    elif profile == 'rtex':
        need(len(data) == 16 and data[:4] == b'RTX\0' and word(4) & 65535 == 158 and word(12) & (1 << 30))
        p = 16
    else:
        raise ValueError('unknown profile')
    need(p == len(data))
    return {'references': refs, 'rows': rows}


def compare(data, profile):
    try:
        return {'exact_candidate': True, **parse(data, profile)}
    except (ValueError, struct.error):
        return {'exact_candidate': False}


def selftest():
    u = lambda *v: struct.pack('<' + 'I' * len(v), *v)
    s = lambda value: value.encode('ascii') + b'\0'
    samples = {
        'sky': b'SKY ' + u(6) + bytes(108) + s('scr/sky/sun') + bytes(120) + s('scr/sky/moon'),
        'stc': b'STAR' + u(0, 2) + bytes(32),
        'wtf': u(3, 3) + bytes(84),
        'wte': u(1, 2, 3) + s('rWeatherEffectParam') + s('effect/wep/one') + u(4) + s(''),
        'wsi': b'WSI_' + u(7) + s('rSky') + s('scr/sky/shared') + s('rSky') + s('scr/sky/shared') + s('rScheduler') + s('scr/sky/model') + s('') + s('rTexture') + s('scr/sky/star') + s('rStarCatalog') + s('scr/sky/ddstar') + bytes(44),
        'rtex': b'RTX\0' + u(0x6000009e, 0x01000801, 0x40000101),
    }
    cuts = 0
    for profile, data in samples.items():
        assert compare(data, profile)['exact_candidate']
        for i in range(len(data)):
            assert not compare(data[:i], profile)['exact_candidate']
            cuts += 1
        assert not compare(data + b'\0', profile)['exact_candidate']
    wsi = parse(samples['wsi'], 'wsi')['references']
    assert wsi[0][:2] == wsi[1][:2] and wsi[0][2] != wsi[1][2] and wsi[3] is None
    assert parse(samples['sky'], 'sky')['references'][0][2] == 116
    assert parse(samples['stc'], 'stc')['rows'] == [12, 2, 16]
    assert parse(samples['wtf'], 'wtf')['rows'] == [8, 3, 28]
    assert not compare(samples['wtf'][:4] + u(0xffffffff) + samples['wtf'][8:], 'wtf')['exact_candidate']
    assert not compare(samples['rtex'][:12] + u(0), 'rtex')['exact_candidate']
    print(f'PASS {len(samples)} profiles; {cuts} proper truncations; six trailing-byte cases; reference and count guards')


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--selftest', action='store_true')
    ap.add_argument('--root', type=Path)
    ap.add_argument('--out', type=Path)
    args = ap.parse_args()
    if args.selftest:
        selftest()
        return 0
    if not args.root or not args.root.is_dir() or not args.out:
        ap.error('--root and --out required')
    if args.out.resolve().is_relative_to(args.root.resolve()):
        ap.error('output must be outside input root')
    total = exact = 0
    with args.out.open('x', encoding='utf-8') as out:
        for file in sorted(args.root.rglob('*')):
            profile = file.suffix.lower().lstrip('.').removeprefix('mt')
            if not file.is_file() or profile not in PROFILES:
                continue
            if not file.resolve().is_relative_to(args.root.resolve()):
                raise ValueError('sample outside root')
            data = file.read_bytes()
            result = compare(data, profile)
            total += 1
            exact += result['exact_candidate']
            out.write(json.dumps(dict(file=file.relative_to(args.root).as_posix(), profile=profile, sha256=hashlib.sha256(data).hexdigest(), **result)) + '\n')
        out.write(json.dumps({'summary': {'samples': total, 'exact': exact}}) + '\n')
    print(f'{exact}/{total} exact candidates, not semantic validation')
    return 0 if total else 1


if __name__ == '__main__':
    raise SystemExit(main())
