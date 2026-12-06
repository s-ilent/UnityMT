"""Independent strict framing probe for extracted retail PC XFS files.

Writes metadata only. Select a representative sample for every candidate code.
No repair, resynchronisation, or semantic inference from field names.
"""
import argparse
import hashlib
import json
import struct
from collections import Counter
from pathlib import Path

CANDIDATES = {7: 8, 8: 1, 19: 64, 21: 16, 45: 16, 48: 80, 49: 48}
FIXED = {3: 1, 4: 1, 5: 2, 6: 4, 9: 2, 10: 4, 12: 4,
         15: 4, 20: 16, 35: 12, 47: 32, 57: 64, **CANDIDATES}


def parse(data):
    def require(ok, why):
        if not ok:
            raise ValueError(why)

    def word(pos, end):
        require(0 <= pos <= end - 4, f"word outside frame at {pos}")
        return struct.unpack_from("<I", data, pos)[0]

    def string(pos, end):
        return data.index(0, pos, end) + 1

    require(len(data) >= 24 and data[:4] == b"XFS\0", "not standalone XFS")
    major, minor, declared, reserved, count, size = struct.unpack_from("<HHIIII", data, 4)
    stop = 24 + size
    require(major == 15 and reserved == 0 and 0 < count <= (size // 4) and stop <= len(data),
            "unsupported schema")
    schema, names = [], []
    previous = 24 + count * 4
    for i in range(count):
        at = 24 + word(24 + 4*i, stop)
        require(previous <= at <= stop - 8, "invalid class offset")
        fields = word(at + 4, stop)
        previous = at + 8 + fields * 24
        require(previous <= stop, "invalid class size")
        descriptors = []
        for j in range(fields):
            off = at + 8 + 24*j
            name, code, flags, width = struct.unpack_from("<IBBH", data, off)
            name += 24
            require(24 <= name < stop, "invalid name offset")
            end = string(name, stop)
            require(end > name + 1, "empty name")
            data[name:end-1].decode("utf-8")
            names.append(name)
            descriptors.append((code, width))
        schema.append(descriptors)
    require(all(n >= previous for n in names), "names overlap schema")

    frames, markers, ids, coverage = [], [], set(), Counter()
    budget = 0

    def obj(pos, limit, depth):
        nonlocal budget
        require(depth < 128, "nesting limit")
        start = pos
        tag = word(pos, limit)
        pos += 4
        if tag in (0, 0xfffe):
            markers.append([start, tag])
            return pos
        index, ident = (tag & 0xffff) >> 1, tag >> 16
        require(tag & 1 and index < len(schema) and ident not in ids, "invalid object tag or ID")
        end = pos + word(pos, limit)
        pos += 4
        require(pos <= end <= limit, "invalid object boundary")
        ids.add(ident)
        record = {"id": ident, "type": index, "offset": start, "length": end-start, "properties": []}
        frames.append(record)
        for code, width in schema[index]:
            begin = pos
            n = word(pos, end)
            pos += 4
            budget += n + 1
            require(n <= end-pos and budget <= 1000000, "value budget")
            if n and code in FIXED:
                require(width == FIXED[code], f"type {code} width mismatch")
                pos += n * FIXED[code]
                if code in CANDIDATES:
                    coverage[code] += n
            elif n:
                for _ in range(n):
                    if code in (1, 2):
                        pos = obj(pos, end, depth+1)
                    elif code == 14:
                        pos = string(pos, end)
                    elif code == 128:
                        require(pos < end, "custom count outside frame")
                        count = data[pos]
                        pos += 1
                        require(count in (0, 2), "unsupported custom count")
                        for _ in range(count):
                            pos = string(pos, end)
                    else:
                        raise ValueError(f"unhandled type {code} at {begin}")
            require(pos <= end, f"type {code} overran object")
            record["properties"].append([begin, pos-begin, n, code, width])
        require(pos == end, f"object {ident} ends at {pos}, expected {end}")
        return end

    require(obj(stop, len(data), 0) == len(data), "unresolved trailing payload")
    require(len(frames) == declared, "declared object count mismatch")
    return {"frames": frames, "markers": markers, "coverage": dict(coverage)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    if not args.root.is_dir():
        parser.error("--root must contain extracted original .xfs files")
    rows, failures, coverage = [], [], Counter()
    for path in sorted(args.root.rglob("*.xfs")):
        data = path.read_bytes()
        name = path.relative_to(args.root).as_posix()
        try:
            result = parse(data)
        except (ValueError, struct.error) as error:
            failures.append({"file": name, "error": str(error)})
            continue
        coverage.update(result["coverage"])
        rows.append({"file": name, "sha256": hashlib.sha256(data).hexdigest(), **result})
    missing = sorted(set(CANDIDATES) - set(coverage))
    args.out.write_text(json.dumps({"samples": rows, "failures": failures,
                                    "missing_codes": missing}, indent=2) + "\n", encoding="utf-8")
    print(f"Complete samples: {len(rows)}; failures: {len(failures)}; missing candidate codes: {missing}")
    return 1 if not rows or failures or missing else 0


if __name__ == "__main__":
    raise SystemExit(main())
