"""Independent synthetic CRC vectors for the established PC OMPP name-hash rule."""
import argparse
import json
import zlib
from pathlib import Path

PATHS = (
    "synthetic/model",
    "Synthetic/model",
    "synthetic\\model",
    "123456789",
    "synthetic/d83dd58d3b274577",
    "synthetic/e5c306fe478f7db2",
)


def name_hash(path):
    return f"{zlib.crc32(path.replace('/', chr(92)).encode('utf-8')) ^ 0xffffffff:08x}"


def fixture():
    rows = [dict(path=path, hash=name_hash(path)) for path in PATHS]
    assert rows[0]["hash"] == rows[2]["hash"] != rows[1]["hash"]
    assert rows[3]["hash"] == "340bc6d9"
    assert rows[4]["path"] != rows[5]["path"] and rows[4]["hash"] == rows[5]["hash"]
    return dict(vectors=rows)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--out", type=Path)
    ap.add_argument("--props", type=Path)
    args = ap.parse_args()
    data = fixture()
    count = 0
    if args.props:
        for row in json.loads(args.props.read_text(encoding="utf-8"))["archives"]:
            if row.get("path"):
                assert name_hash(row["path"]) == row["hash"]
                count += 1
            for c in row.get("collisions", []):
                assert name_hash(c["path"]) == c["hash"]
                count += 1
        assert count > 0
    if args.out:
        with args.out.open("x", encoding="utf-8") as f:
            json.dump(data, f, indent=2)
            f.write("\n")
    print(f"PASS {len(data['vectors'])} independent CRC vectors; {count} prior metadata references")


if __name__ == "__main__":
    main()
