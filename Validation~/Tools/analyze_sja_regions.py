"""Test the SJA trailing-region hypothesis.

The strict reader expects exactly 117 bytes after the last declared region, which is
the size of an all-empty region record. This script parses the tail with the same
region schema and reports whether it consumes the whole tail.

Usage: python analyze_sja_regions.py <samples dir>
"""
import collections
import glob
import os
import sys

from analyze_sja_tail import Cursor, tail_offset


def read_region(data, offset):
    c = Cursor(data)
    c.p = offset
    region = {}
    region["model"] = c.string()
    region["coll"] = [c.string() for _ in range(6)]
    region["light"] = c.string()
    region["nav"] = c.string()
    region["meta"] = c.string()
    region["sound"] = c.string()
    neighbours = list(data[c.p:c.p + 20])
    c.p += 20
    region["effect"] = c.string()
    c.p += 85
    region["end"] = c.p
    region["neighbours"] = [i for i, b in enumerate(neighbours) if b != 255]
    return region


def main() -> int:
    directory = sys.argv[1] if len(sys.argv) > 1 else "sja-samples"
    files = sorted(glob.glob(os.path.join(directory, "**", "*.sja"), recursive=True))
    summary = collections.Counter()
    for path in files:
        data = open(path, "rb").read()
        off, version, width, height, regions = tail_offset(data)
        tail = len(data) - off
        try:
            region = read_region(data, off)
        except Exception as exc:  # noqa: BLE001
            print(f"{os.path.basename(path)}: tail parse failed: {exc}")
            continue
        consumed = region["end"] - off
        fits = consumed == tail
        grid = data[32:32 + width * height]
        refs_extra = any(b == regions for b in grid) if grid else False
        summary[(tail, consumed, fits, refs_extra)] += 1
        if tail != 117 or refs_extra:
            print(f"{os.path.basename(path):34s} tail={tail:3d} consumed={consumed:3d} fits={fits} "
                  f"declared_regions={regions} gridmax={max(grid) if grid else -1} refs_extra={refs_extra}")
            print(f"    model={region['model']!r}")
            print(f"    coll[0]={region['coll'][0]!r} coll[1]={region['coll'][1]!r}")
            print(f"    light={region['light']!r} meta={region['meta']!r}")
            print(f"    neighbours={region['neighbours']}")

    print("\ntail / consumed / whole-tail / grid-references-extra / files")
    for key, count in sorted(summary.items()):
        print(f"  tail={key[0]:3d} consumed={key[1]:3d} fits={key[2]} refs_extra={key[3]}  {count}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
