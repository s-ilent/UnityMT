"""Compare two corpus audits (baseline vs current).

Usage: python compare_versions.py <baseline audit.jsonl> <current audit.jsonl> [label_a] [label_b]
Per-kind totals plus the status transitions of resources present in both runs.
"""
import collections
import json
import sys


def load(path):
    kinds = collections.Counter()
    status = {}
    with open(path, encoding="utf-8") as handle:
        for line in handle:
            if len(line) < 40:
                continue
            try:
                rec = json.loads(line)
            except json.JSONDecodeError:
                continue
            key = rec["archive"] + "|" + rec["path"] + "|" + rec["kind"]
            kinds[(rec["kind"], rec["status"])] += 1
            status[key] = (rec["status"], rec["class"])
    return kinds, status


def main() -> int:
    a_path, b_path = sys.argv[1], sys.argv[2]
    a_label = sys.argv[3] if len(sys.argv) > 3 else "baseline"
    b_label = sys.argv[4] if len(sys.argv) > 4 else "current"
    a_kinds, a_status = load(a_path)
    b_kinds, b_status = load(b_path)

    names = sorted({k for k, _ in a_kinds} | {k for k, _ in b_kinds})
    print(f"{'kind':8s} {'status':13s} {a_label:>10s} {b_label:>10s} {'delta':>8s}")
    for kind in names:
        for state in ("ok", "unsupported", "fail"):
            before, after = a_kinds.get((kind, state), 0), b_kinds.get((kind, state), 0)
            if before or after:
                print(f"{kind:8s} {state:13s} {before:10d} {after:10d} {after-before:+8d}")

    transitions = collections.Counter()
    changed = []
    for key, (before, cls_a) in a_status.items():
        if key not in b_status:
            continue
        after, cls_b = b_status[key]
        if before != after:
            transitions[(key.split("|")[2], before, after)] += 1
            changed.append((key, before, after, cls_a, cls_b))
    print("\nstatus transitions")
    for (kind, before, after), count in transitions.most_common():
        print(f"  {kind:8s} {before:12s} -> {after:12s} {count}")
    if changed:
        print("\nexamples")
        for key, before, after, cls_a, cls_b in changed[:12]:
            _, path, kind = key.split("|")
            print(f"  {kind:6s} {path:52s} {before}->{after}  ({cls_a} -> {cls_b})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
