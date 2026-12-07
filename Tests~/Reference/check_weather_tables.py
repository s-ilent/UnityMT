"""Reference walk for retail WTA v17 and WTL v12; outputs metadata only."""
import argparse
import hashlib
import json
import struct
import zlib
from pathlib import Path


def walk(data, profile):
    def require(ok):
        if not ok:
            raise ValueError('invalid weather frame')

    def u(at):
        return struct.unpack_from('<I', data, at)[0]

    def text(at, limit):
        end = data.find(b'\0', at, min(len(data), at + limit))
        require(end >= at and all(32 <= c < 127 for c in data[at:end]))
        return data[at:end].decode('ascii'), end + 1

    def ref(at, cls):
        actual, end = text(at, 64)
        if actual:
            require(actual == cls)
            path, nxt = text(end, 64)
            refs.append([cls, path, end, nxt-end])
            return nxt
        refs.append(None)
        return end

    budget = 10000

    def count(at, minimum):
        nonlocal budget
        n = u(at)
        require(n <= budget and n * minimum <= len(data)-at-4)
        budget -= n
        return n

    records, refs, hashes = [], [], []
    require(u(0) == {'wta': 17, 'wtl': 12}[profile])
    p = 8
    n = count(4, 38 if profile == 'wta' else 126)
    for _ in range(n):
        row = p
        if profile == 'wtl':
            p = ref(p+120, 'rWeatherFogInfo')
            p = ref(p, 'rSoundRequest')
            clouds = count(p, 29)
            p += 4
            for _ in range(clouds):
                start = p
                p = ref(p, 'rModel') + 28
                require(p <= len(data))
                records.append(['cloud', start, p-start, 0, 0])
            records.append(['weather parameters', row, p-row, clouds, 0])
        else:
            attrs = count(p+10, 4)
            p += 14 + attrs*4
            commands = 0
            for _ in range(6):
                phase = p
                m = count(p, 76)
                p += 4
                commands += m
                for _ in range(m):
                    start, typ = p, u(p)
                    p += 76
                    path, path_start, path_len = None, -1, 0
                    if typ == 0x47673c9a:
                        path_start = p
                        path, p = text(p, 4096)
                        path_len = p-path_start
                    if typ in (0x47673c9a, 0x0e38a9d3, 0x5f5ceeaa):
                        h, t = u(p), u(p+4)
                        expected = 0x12191ba1 if typ == 0x5f5ceeaa else 0x1bcc4966
                        matches = t == expected and h != 0 and (path is None or (zlib.crc32(path.replace('/', '\\').encode('ascii')) ^ 0xffffffff) == h)
                        hashes.append([p, h, t, path, path_start, path_len, matches])
                        p += 28 if typ == 0x0e38a9d3 else 16
                    elif typ == 0x04fc5d16:
                        p += 4
                    elif typ != 0x55392104:
                        raise ValueError('unknown command DTI')
                    require(p <= len(data))
                    records.append(['weather command', start, p-start, 0, typ])
                records.append(['weather phase', phase, p-phase, m, 0])
            records.append(['weather state', row, p-row, commands, 0])
    require(p == len(data))
    return dict(records=records, references=refs, hashes=hashes, rows=None)


def compare(data, profile):
    try:
        return dict(exact_candidate=True, **walk(data, profile))
    except (ValueError, struct.error):
        return dict(exact_candidate=False)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--root', type=Path, required=True)
    ap.add_argument('--out', type=Path, required=True)
    args = ap.parse_args()
    if args.out.resolve().is_relative_to(args.root.resolve()):
        ap.error('output must be outside sample root')
    total = exact = cuts = 0
    with args.out.open('x', encoding='utf-8') as out:
        for file in sorted(args.root.rglob('*')):
            profile = file.suffix.lower().lstrip('.').removeprefix('mt')
            if not file.is_file() or profile not in ('wta', 'wtl'):
                continue
            require = file.resolve().is_relative_to(args.root.resolve())
            if not require:
                raise ValueError('sample outside root')
            data = file.read_bytes()
            result = compare(data, profile)
            total += 1
            exact += result['exact_candidate']
            if result['exact_candidate']:
                for cut in range(len(data)):
                    assert not compare(data[:cut], profile)['exact_candidate']
                    cuts += 1
                assert not compare(data+b'\0', profile)['exact_candidate']
            out.write(json.dumps(dict(file=file.relative_to(args.root).as_posix(), profile=profile, sha256=hashlib.sha256(data).hexdigest(), **result))+'\n')
        out.write(json.dumps(dict(summary=dict(samples=total, exact=exact)))+'\n')
    print(f'{exact}/{total} exact frames; {cuts} proper truncations rejected')
    return 0 if total else 1


if __name__ == '__main__':
    raise SystemExit(main())
