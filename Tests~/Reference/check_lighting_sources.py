"""Independent SDL lighting-unit ownership census. Metadata only."""
import argparse
import hashlib
import json
import struct
import zlib
from pathlib import Path

# Exact class IDs from original SDL and earlier native declarations.
CLASSES = {
    'uInfiniteLight': 'directional', 'uHemiSphereLight': 'hemisphere',
    'uAmbientLight': 'ambient', 'uSkySpotLight': 'spot',
    'uSkyInfiniteLight': 'directional', 'uSkyHemiSphereLight': 'hemisphere',
    'uDayNightHemiSphereLight': 'hemisphere', 'uSkyStableShadow': 'shadow',
    'uSkyColorFog': 'fog', 'uPointLight': 'point', 'uPointLightExt': 'point',
}


def class_id(name):
    return (zlib.crc32(name.encode('ascii')) ^ 0xffffffff) & 0x7fffffff


def inspect(data):
    magic, version, count = struct.unpack_from('<4sHH', data)
    strings = struct.unpack_from('<I', data, 20)[0]
    if magic != b'SDL\0' or version != 22 or not 24+32*count <= strings <= len(data):
        raise ValueError('SDL envelope')
    rows = list(struct.iter_unpack('<8I', data[24:24+32*count]))
    known = {class_id(name): (name, role) for name, role in CLASSES.items()}
    units = {}
    for i, row in enumerate(rows):
        if row[0] & 255 == 2 and row[3] in known:
            name, role = known[row[3]]
            units[i] = dict(track=i, className=name, role=role, classId=row[3], properties=[])
    # Independently follow the original parent chain; nested class descriptors
    # are the only intervening owner types accepted. Never traverse another unit.
    for i, row in enumerate(rows):
        if not 5 <= row[0] & 255 <= 16:
            continue
        seen = {i}
        parent = row[1]
        while parent < count and parent not in seen:
            if parent in units:
                units[parent]['properties'].append(i)
                break
            if rows[parent][0] & 255 != 5:
                break
            seen.add(parent)
            parent = rows[parent][1]
    return list(units.values())


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--root', required=True, type=Path)
    ap.add_argument('--out', required=True, type=Path)
    args = ap.parse_args()
    if not args.root.is_dir() or args.out.resolve().is_relative_to(args.root.resolve()):
        ap.error('sample directory and separate output required')
    seen = set()
    result = []
    for file in sorted(args.root.rglob('*.sdl')):
        data = file.read_bytes()
        digest = hashlib.sha256(data).hexdigest()
        if digest in seen:
            continue
        seen.add(digest)
        units = inspect(data)
        if units:
            result.append(dict(file=file.relative_to(args.root).as_posix(), sha256=digest, units=units))
    with args.out.open('x', encoding='utf-8') as out:
        json.dump(result, out, indent=2)
        out.write('\n')
    print(f'PASS {len(result)} distinct lighting SDLs; {sum(len(r["units"]) for r in result)} units; '
          f'{sum(len(u["properties"]) for r in result for u in r["units"])} owned tracks')
    return 0 if result else 1


if __name__ == '__main__':
    raise SystemExit(main())
