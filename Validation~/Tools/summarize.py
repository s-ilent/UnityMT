"""Summarise a UnityMT validation failure file.

Usage: python summarize.py <failures.json> [top]
Prints failure families in descending count order with the smallest
representative resource per family (the candidate for reverse engineering).
"""
import json
import sys


def main() -> int:
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    path = sys.argv[1]
    top = int(sys.argv[2]) if len(sys.argv) > 2 else 30
    with open(path, encoding="utf-8") as handle:
        data = json.load(handle)
    families = data["families"]
    print(f"{path}: {len(families)} families, section={data.get('section')}")
    for family in families[:top]:
        rep = family["smallestRepresentative"]
        print(f"\n[{family['count']:7d}] {family['kind']} / {family['class']}")
        print(f"          {family['message'][:180]}")
        print(f"          rep: {rep['path']}  ({rep['size']} B)  in {rep['archive']}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
