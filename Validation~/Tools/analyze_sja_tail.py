"""Analyse the SJA tail payloads that strict projection rejects.

Mirrors StageJoints.cs (0.4.35) to find the tail offset, then tests the hypothesis
that the tail is a small header followed by fixed-size records.

Usage: python analyze_sja_tail.py <sja-samples dir>
"""
import collections
import glob
import os
import struct
import sys


class Cursor:
    def __init__(self, data):
        self.d = data
        self.p = 0

    def i32(self):
        v = struct.unpack_from("<i", self.d, self.p)[0]
        self.p += 4
        return v

    def string(self):
        start = self.p
        while self.d[self.p] != 0:
            self.p += 1
        s = self.d[start:self.p].decode("utf-8", "replace")
        self.p += 1
        return s


def tail_offset(data):
    """Walk one SJA exactly as the strict reader does and return the offset."""
    c = Cursor(data)
    c.p = 4
    version = struct.unpack_from("<I", data, 4)[0]
    c.p = 24
    width = c.i32()
    height = c.i32()
    c.p = 32 + width * height
    regions = c.i32()
    for _ in range(regions):
        c.string()                      # model
        for _ in range(6):
            c.string()                  # collisions
        c.string()                      # light
        c.string()                      # navigation
        c.string()                      # metadata
        c.string()                      # sound
        c.p += 20                       # neighbour links
        c.string()                      # effect
        c.p += 85
    return c.p, version, width, height, regions


def main() -> int:
    directory = sys.argv[1] if len(sys.argv) > 1 else "sja-samples"
    files = sorted(glob.glob(os.path.join(directory, "**", "*.sja"), recursive=True))
    print(f"{len(files)} samples")
    by_tail = collections.defaultdict(list)
    for path in files:
        data = open(path, "rb").read()
        try:
            off, version, w, h, regions = tail_offset(data)
        except Exception as exc:  # noqa: BLE001
            print(f"  parse failed {os.path.basename(path)}: {exc}")
            continue
        tail = data[off:]
        by_tail[len(tail)].append((os.path.basename(path), off, tail, w, h, regions))

    for length in sorted(by_tail):
        group = by_tail[length]
        print(f"\ntail length {length}: {len(group)} files, remainder mod 40 = {length % 40}")
        name, off, tail, w, h, regions = group[0]
        print(f"  example {name}: offset {off}, grid {w}x{h}, regions {regions}")
        print("  first 32 bytes:", tail[:32].hex(" "))
        words = [struct.unpack_from("<I", tail, i)[0] for i in range(0, min(len(tail), 64) - 3, 4)]
        print("  u32 words:", " ".join(f"{x:08x}" for x in words))
        if length >= 20:
            # Try a count in the leading bytes against a 40-byte record body.
            for header in (4, 8, 12, 16, 20):
                body = length - header
                if body > 0 and body % 40 == 0:
                    count = body // 40
                    print(f"  hypothesis: {header}-byte header + {count} records of 40 bytes")
                    for cand in range(0, min(header, 24) - 3, 4):
                        value = struct.unpack_from("<I", tail, cand)[0]
                        if value == count:
                            print(f"    count field at +0x{cand:x} == {count}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
