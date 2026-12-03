"""Build a research bundle selection from the normalised failure families.

Reads validation-failures.json (one entry per root cause with its smallest
representative) and emits the selection format consumed by `UnityMT.Validation pack`.

Usage: python select_from_failures.py <validation-failures.json> <selection.json> [per_kind]
"""
import collections
import json
import os
import sys


def main() -> int:
    failures_path, out_path = sys.argv[1], sys.argv[2]
    per_kind = int(sys.argv[3]) if len(sys.argv) > 3 else 2
    data = json.load(open(failures_path, encoding="utf-8"))

    by_kind = collections.defaultdict(list)
    for family in data["families"]:
        rep = family["representative"]
        if family["count"] < 1 or not rep["path"]:
            continue
        by_kind[family["kind"]].append(family)

    items, meta = [], []
    for kind, families in sorted(by_kind.items()):
        # Cover the largest families first; size only breaks ties.
        families.sort(key=lambda f: (-f["count"], f["representative"]["size"]))
        for family in families[:per_kind]:
            rep = family["representative"]
            name = rep["path"].split("/")[-1]
            as_file = f"{kind.lower()}/{name}.{kind.lower()}"
            items.append({"archive": rep["archive"], "path": rep["path"], "type": None,
                          "kind": kind, "asFile": as_file})
            meta.append({"file": as_file, "kind": kind, "count": family["count"],
                         "verdict": family["verdict"], "why": family["message"][:150],
                         "source": rep["path"], "archive": rep["archive"], "size": rep["size"],
                         "note": family.get("note", "")})

    with open(out_path, "w", encoding="utf-8") as handle:
        json.dump(items, handle, indent=2)
        handle.write("\n")
    meta_path = os.path.splitext(out_path)[0] + "-selection.json"
    with open(meta_path, "w", encoding="utf-8") as handle:
        json.dump({"entries": meta, "unreadableArchives": []}, handle, indent=2)
        handle.write("\n")

    print(f"selected {len(items)} resources across {len(by_kind)} kinds -> {out_path}")
    for entry in meta:
        print(f"  {entry['kind']:7s} {entry['count']:6d}  {entry['file']:44s} {entry['why'][:60]}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
