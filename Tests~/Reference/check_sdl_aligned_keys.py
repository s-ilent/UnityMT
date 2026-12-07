"""Independent PC SDL v22 aligned-key evidence, metadata only."""
import argparse
import hashlib
import json
import struct
from pathlib import Path


def survey(data):
    magic, version, n = struct.unpack_from('<4sHH', data)
    strings, = struct.unpack_from('<I', data, 20)
    end = 24 + 32*n
    if magic != b'SDL\0' or version != 22 or not end <= strings <= len(data):
        raise ValueError('SDL envelope')
    rows = list(struct.iter_unpack('<8I', data[24:end]))
    offsets = sorted({strings} | {p for row in rows for p in row[6:] if end <= p < strings})
    bounds = dict(zip(offsets, offsets[1:]))
    result = []
    for i, row in enumerate(rows):
        kind, count = row[0] & 255, row[0] >> 16
        k, v = row[6:]
        width = {6: 4, 16: 64}.get(kind)
        if width is None or not 1 < count <= 4096 or k not in bounds or v not in bounds:
            continue
        used = k+4*count
        if bounds[k] != v or not 0 < v-used < 16 or v % 16 or any(data[used:v]):
            continue
        if bounds[v]-v != count*width:
            continue
        result.append(dict(track=i, keyOffset=k, valueOffset=v, keyTailOffset=used,
                           keyTailLength=v-used, count=count, width=width,
                           keySha256=hashlib.sha256(data[k:used]).hexdigest(),
                           valueSha256=hashlib.sha256(data[v:bounds[v]]).hexdigest()))
    return result


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--root', required=True, type=Path)
    ap.add_argument('--out', required=True, type=Path)
    args = ap.parse_args()
    if not args.root.is_dir() or args.out.resolve().is_relative_to(args.root.resolve()):
        ap.error('sample directory and separate output required')
    seen, result = set(), []
    mutations = 0
    for f in sorted(args.root.rglob('*.sdl')):
        data = f.read_bytes()
        digest = hashlib.sha256(data).hexdigest()
        if digest in seen:
            continue
        seen.add(digest)
        tracks = survey(data)
        for t in tracks:
            for p in range(t['keyTailOffset'], t['valueOffset']):
                changed = bytearray(data)
                changed[p] = 1
                assert not any(x['track'] == t['track'] for x in survey(changed))
                mutations += 1
        result.append(dict(file=f.relative_to(args.root).as_posix(), sha256=digest, tracks=tracks))
    with args.out.open('x', encoding='utf-8') as out:
        json.dump(result, out, indent=2)
        out.write('\n')
    print(f'{len(result)} distinct SDLs; {sum(len(r["tracks"]) for r in result)} aligned tracks; '
          f'{sum(t["count"] for r in result for t in r["tracks"])} keys; {mutations} nonzero-tail mutations rejected')
    return 0 if result else 1


if __name__ == '__main__':
    raise SystemExit(main())
