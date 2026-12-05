"""Independent GPT writer-profile and E2D source-candidate span checks."""
import argparse
import hashlib
import json
import random
import struct
from pathlib import Path

# Checkpoint 08: exact native class ID and platform-specific dump widths.
# Abstract Base is deliberately absent.
CLASSES = {
    1632550757: (60, 104), 1362405146: (144, 144),
    768196274: (300, 264), 1907578731: (96, 112),
    1579648072: (200, 192), 2067756403: (200, 192),
    171955726: (200, 192), 519784870: (200, 192),
    718548405: (140, 168), 1754168572: (144, 152),
}
PROFILES = ('ps3', 'ps4', 'e2d')


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def gpt(data, profile):
    endian = '>' if profile == 'ps3' else '<'
    magic, version, count, edges = struct.unpack_from(endian+'4I', data)
    require(magic == 0x00545047 and version == 0x90428, 'header')
    require(count <= 100000 and edges <= 100000 and 40*count+16*edges <= len(data)-16, 'counts')
    stop = len(data)-16*edges
    p = 16
    components = []
    for _ in range(count):
        require(p+4 <= stop, 'identity span')
        identity, = struct.unpack_from(endian+'I', data, p)
        require(identity in CLASSES, 'unknown or abstract class')
        width = CLASSES[identity][profile == 'ps4']
        require(p+4+width <= stop, 'component span')
        components.append([p, width, identity])
        p += 4+width
    require(p == stop, 'table boundary')
    connections = [[p+16*i, *struct.unpack_from(endian+'4I', data, p+16*i)] for i in range(edges)]
    return dict(components=components, connections=connections,
                edge_count_agrees=sum(c[2] == 1632550757 for c in components) == edges)


def e2d(data):
    magic, version, size, count = struct.unpack_from('<4I', data)
    require(len(data) >= 32 and magic == 0x00443245 and version == 0x20120306 and size == len(data)-32, 'header')
    end = 448+16*count
    require(count <= 30000 and end <= size, 'descriptor table')
    offsets = set()
    entries = []
    for i in range(count):
        p = 480+16*i
        words = struct.unpack_from('<4I', data, p)
        entries.append([p, *words])
        for word in words:
            off = word >> 8
            if off:
                require(end <= off < size, 'tagged offset')
                offsets.add(off)
    offsets = sorted(offsets)
    spans = [[32+a, b-a] for a, b in zip(offsets, offsets[1:]+[size])]
    return dict(entries=entries, spans=spans)


def compare(data, profile):
    try:
        return dict(exact_candidate=True, **(e2d(data) if profile == 'e2d' else gpt(data, profile)))
    except (ValueError, struct.error) as exc:
        return dict(exact_candidate=False, reason=str(exc))


def fixture(profile):
    if profile == 'e2d':
        # Two descriptors sharing one generator and particle; null other slots.
        words = (480 << 8, 592 << 8, 0, 0, 480 << 8, 592 << 8, 0, 0)
        payload = bytes(448)+struct.pack('<8I', *words)+bytes(112+80)
        return struct.pack('<8I', 0x00443245, 0x20120306, len(payload), 2, 0, 0, 0, 0)+payload
    endian = '>' if profile == 'ps3' else '<'
    # Include every concrete class once, one Edge and one connection.
    data = struct.pack(endian+'4I', 0x00545047, 0x90428, len(CLASSES), 1)
    for identity, widths in CLASSES.items():
        data += struct.pack(endian+'I', identity)+bytes(widths[profile == 'ps4'])
    return data+struct.pack(endian+'4I', 2, 439374411, 4, 4064460207)


def selftest():
    samples = [(p, fixture(p)) for p in PROFILES]
    truncated = 0
    for profile, data in samples:
        result = compare(data, profile)
        assert result['exact_candidate'], result
        if profile == 'e2d':
            assert result['spans'] == [[512, 112], [624, 80]]
            bad = data[:480]+struct.pack('<I', 1 << 8)+data[484:]
            assert not compare(bad, profile)['exact_candidate']
        else:
            assert result['edge_count_agrees'] and len(result['components']) == 10
            assert not compare(data, 'ps3' if profile == 'ps4' else 'ps4')['exact_candidate']
            assert not compare(data[:16]+bytes(4)+data[20:], profile)['exact_candidate']
        assert not compare(data+b'\0', profile)['exact_candidate']
        for i in range(len(data)):
            assert not compare(data[:i], profile)['exact_candidate']
            truncated += 1
    rng = random.Random(20261206)
    for _ in range(3000):
        profile, data = rng.choice(samples)
        b = bytearray(data)
        b[rng.randrange(len(b))] ^= rng.randrange(1, 256)
        r = compare(b, profile)
        if r['exact_candidate']:
            if profile == 'e2d':
                assert all(0 <= p <= p+n <= len(b) for p, n in r['spans'])
            else:
                assert all(0 <= p <= p+4+n <= len(b) for p, n, _ in r['components'])
    print(f'PASS 3 explicit profiles; {truncated} proper truncations; 3000 mutations')


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--selftest', action='store_true')
    ap.add_argument('--profile', choices=PROFILES)
    ap.add_argument('--root', type=Path)
    ap.add_argument('--out', type=Path)
    a = ap.parse_args()
    if a.selftest:
        selftest()
        return 0
    if not a.profile or not a.root or not a.root.is_dir() or not a.out:
        ap.error('explicit --profile, --root and --out required')
    if a.out.resolve().is_relative_to(a.root.resolve()):
        ap.error('output must be outside input root')
    extensions = ('.e2d', '.mte2d') if a.profile == 'e2d' else ('.gpt', '.mtgpt')
    total = exact = 0
    with a.out.open('x', encoding='utf-8') as out:
        for path in sorted(a.root.rglob('*')):
            if not path.is_file() or path.suffix.lower() not in extensions:
                continue
            require(path.resolve().is_relative_to(a.root.resolve()), 'sample outside root')
            data = path.read_bytes()
            r = compare(data, a.profile)
            out.write(json.dumps(dict(file=path.relative_to(a.root).as_posix(), profile=a.profile,
                                      sha256=hashlib.sha256(data).hexdigest(), **r))+'\n')
            total += 1
            exact += r['exact_candidate']
        out.write(json.dumps(dict(summary=dict(samples=total, exact_candidates=exact)))+'\n')
    print(f'{exact}/{total} exact candidate frames; not platform identification or semantic validation')
    return 0 if total else 1


if __name__ == '__main__':
    raise SystemExit(main())
