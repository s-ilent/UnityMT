"""Infer the block layout of unsupported TEX formats from payload size.

The reader rejects a TEX before recording its payload, so the entry size is the
only evidence of the stored layout. For each rejected format this compares the
declared resource size with the size implied by a BC1 (8 bytes/block), BC2/BC3
(16 bytes/block) or uncompressed RGBA8 (4 bytes/texel) mip chain.

Usage: python analyze_tex.py <audit-all.jsonl>
"""
import collections
import json
import sys

HEADER = 16  # magic + version + dimensions + faces + format


def mip_sizes(width, height, mips, block_bytes):
    total = 0
    for level in range(mips):
        w = max(1, width >> level)
        h = max(1, height >> level)
        if block_bytes:
            total += ((w + 3) // 4) * ((h + 3) // 4) * block_bytes
        else:
            total += w * h * 4
    return total


def main() -> int:
    path = sys.argv[1]
    buckets = collections.defaultdict(collections.Counter)
    widths = collections.defaultdict(collections.Counter)
    with open(path, encoding="utf-8") as handle:
        for line in handle:
            if '"kind":"TEX"' not in line:
                continue
            rec = json.loads(line)
            if rec["status"] != "unsupported":
                continue
            m = rec["metrics"]
            fmt = m.get("format")
            width, height, mips = m.get("width"), m.get("height"), m.get("mips")
            if not width or not height or not mips:
                continue
            size = rec["size"]
            header = HEADER + 4 * mips
            best = "none"
            for label, block in (("bc1", 8), ("bc2/3", 16), ("rgba8", 0)):
                if header + mip_sizes(width, height, mips, block) == size:
                    best = label
                    break
            buckets[fmt][best] += 1
            widths[fmt][f"{width}x{height}"] += 1

    for fmt, counter in sorted(buckets.items(), key=lambda kv: -sum(kv[1].values())):
        total = sum(counter.values())
        detail = ", ".join(f"{k}={v}" for k, v in counter.most_common())
        common = ", ".join(f"{k} ({v})" for k, v in widths[fmt].most_common(3))
        print(f"{fmt}: {total} resources -> {detail}")
        print(f"    common sizes: {common}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
