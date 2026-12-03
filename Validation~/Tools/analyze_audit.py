"""Group corpus audit records by kind, status, path section and message.

Usage: python analyze_audit.py <audit-all.jsonl> [kind]
Streams the JSONL so it works on the full-client pass (hundreds of MB).
"""
import collections
import json
import sys


def section(path):
    parts = path.split("/")
    if len(parts) >= 2 and parts[0] in ("scr", "obj", "effect", "event", "ui", "sound"):
        return "/".join(parts[:2])
    return parts[0] if parts else "(root)"


def main() -> int:
    path = sys.argv[1]
    only = sys.argv[2] if len(sys.argv) > 2 else None
    by_status = collections.Counter()
    by_kind_status = collections.Counter()
    by_section = collections.Counter()
    messages = collections.Counter()
    unsupported = collections.Counter()
    metrics = collections.defaultdict(collections.Counter)

    with open(path, encoding="utf-8") as handle:
        for line in handle:
            if len(line) < 10:
                continue
            try:
                rec = json.loads(line)
            except json.JSONDecodeError:
                continue
            kind = rec["kind"]
            if only and kind != only:
                continue
            status = rec["status"]
            by_kind_status[(kind, status)] += 1
            by_status[status] += 1
            where = section(rec["path"])
            if status != "ok":
                by_section[(kind, where)] += 1
                messages[(kind, status, rec["class"], (rec["message"] or "")[:70])] += 1
                if status == "unsupported":
                    unsupported[(kind, rec["class"])] += 1
            for key in ("strides", "declarations", "format", "kinds", "types", "slotCount", "sname"):
                value = rec["metrics"].get(key)
                if value is not None:
                    metrics[(kind, key)][str(value)] += 1

    print("records by (kind,status)")
    for (kind, status), count in sorted(by_kind_status.items()):
        print(f"  {kind:7s} {status:12s} {count}")

    print("\nfailures grouped by path section")
    for (kind, where), count in by_section.most_common(20):
        print(f"  {kind:7s} {where:24s} {count}")

    print("\nnon-ok messages")
    for (kind, status, cls, message), count in messages.most_common(18):
        print(f"  {count:6d}  {kind:7s} {status:12s} {cls:16s} {message}")

    print("\nunsupported classes")
    for (kind, cls), count in unsupported.most_common(12):
        print(f"  {kind:7s} {cls:18s} {count}")

    if only:
        for (kind, key), counter in sorted(metrics.items()):
            print(f"\n{kind} {key} histogram")
            for value, count in counter.most_common(10):
                print(f"  {count:7d}  {value[:110]}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
