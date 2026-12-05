"""Metadata-only name-range audit for original standalone DDON PC XFS."""
import argparse
import hashlib
import json
import struct
from pathlib import Path


def digest(data):
    return hashlib.sha256(data).hexdigest()


def parse(data):
    def require(ok, why):
        if not ok:
            raise ValueError(why)

    require(len(data) >= 24 and data[:4] == b"XFS\0", "not standalone XFS")
    major, minor, declared, reserved, count, size = struct.unpack_from("<HHIIII", data, 4)
    end = 24 + size
    require(major == 15 and reserved == 0 and 0 < count <= size // 4 and end <= len(data),
            "unsupported schema")
    previous = 24 + count * 4
    classes, names = [], []
    for offset, in struct.iter_unpack("<I", data[24:previous]):
        at = 24 + offset
        require(previous <= at <= end - 8, "invalid class offset")
        class_hash, fields = struct.unpack_from("<II", data, at)
        previous = at + 8 + 24 * fields
        require(previous <= end, "invalid class size")
        row = {"hash": class_hash, "fields": []}
        for pos in range(at + 8, previous, 24):
            name = 24 + struct.unpack_from("<I", data, pos)[0]
            require(24 <= name < end, "invalid name offset")
            nul = data.index(0, name, end)
            require(nul > name, "empty name")
            names.append(name)
            span = data[name:nul+1]
            try:
                value = span[:-1].decode("utf-8", errors="strict")
            except UnicodeDecodeError:
                value = None
            row["fields"].append({"offset": name, "length": len(span),
                                  "utf8": value is not None, "text": value,
                                  "sha256": digest(span)})
        classes.append(row)
    require(all(n >= previous for n in names), "name overlaps schema table")
    return {"data_offset": end, "classes": classes}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    if not args.root.is_dir():
        parser.error("--root must contain extracted retail .xfs files")
    samples, failures = [], []
    unknown = 0
    for path in sorted(args.root.rglob("*.xfs")):
        data = path.read_bytes()
        name = path.relative_to(args.root).as_posix()
        try:
            row = parse(data)
        except (ValueError, struct.error) as error:
            failures.append({"file": name, "error": str(error)})
            continue
        unknown += sum(not f["utf8"] for c in row["classes"] for f in c["fields"])
        samples.append({"file": name, "sha256": digest(data), **row})
    args.out.write_text(json.dumps({"samples": samples, "failures": failures,
                                    "unidentified_names": unknown}, indent=2) + "\n", encoding="utf-8")
    print(f"Schemas: {len(samples)}; failures: {len(failures)}; unidentified names: {unknown}")
    return 1 if not samples or failures or not unknown else 0


if __name__ == "__main__":
    raise SystemExit(main())
