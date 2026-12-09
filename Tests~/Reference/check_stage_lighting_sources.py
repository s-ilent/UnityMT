"""Independent ownership census of the original primary stage lighting SDLs."""
import argparse
import json
import hashlib
from pathlib import Path
from check_lighting_sources import CLASSES, inspect

# Exact class hashes observed on the original inn and selected-region SDLs.
STAGE_CLASSES = {
    'uHemiSphereLightExt': 'hemisphere',
    'uColorFogExt': 'fog',
    'uDayNightPointLight': 'point',
    'uBlinkPointLight': 'point',
    'uPointShadowExt': 'shadow',
}
SAMPLES = ('st0322_6.sdl', 'st0322_9.sdl', 'st0100_05_19.sdl')


def report(root):
    CLASSES.update(STAGE_CLASSES)
    rows = []
    for name in SAMPLES:
        data = (root/name).read_bytes()
        units = inspect(data)
        assert units
        rows.append(dict(file=name, sha256=hashlib.sha256(data).hexdigest(), units=units))
    return rows


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--root', required=True, type=Path)
    p.add_argument('--expected', type=Path)
    args = p.parse_args()
    rows = report(args.root)
    if args.expected:
        assert rows == json.loads(args.expected.read_text())
    print(json.dumps(rows, indent=2))
