"""Second-pass facts: failure distribution per format and section.

Usage: python analyze_facts2.py <audit-all.jsonl>
"""
import collections
import json
import sys


def main() -> int:
    path = sys.argv[1]
    mod_fail = collections.Counter()
    mrl_msgs = collections.Counter()
    archive_msgs = collections.Counter()
    archive_files = collections.Counter()
    sti_fail_sections = collections.Counter()
    lot_variants = collections.Counter()

    with open(path, encoding="utf-8") as handle:
        for line in handle:
            if len(line) < 40:
                continue
            rec = json.loads(line)
            kind, status = rec["kind"], rec["status"]
            parts = rec["path"].split("/")
            section = "/".join(parts[:2]) if len(parts) > 1 else parts[0]
            if kind == "MOD" and status == "fail":
                mod_fail[section] += 1
            elif kind == "MRL" and status != "ok":
                mrl_msgs[(rec["message"] or "")[:60]] += 1
            elif kind == "ARCHIVE":
                archive_msgs[(rec["message"] or "")[:60]] += 1
                archive_files["/".join(rec["archive"].split("/")[:3])] += 1
            elif kind == "STI" and status != "ok":
                sti_fail_sections[section] += 1
            elif kind == "LOT" and status != "ok":
                lot_variants[rec["size"]] += 1

    print("MOD failures by section")
    for section, count in mod_fail.most_common(14):
        print(f"  {count:6d} {section}")

    print("\nMRL failure messages")
    for message, count in mrl_msgs.most_common(10):
        print(f"  {count:5d} {message}")

    print("\narchive index failures by message")
    for message, count in archive_msgs.most_common(5):
        print(f"  {count:5d} {message}")
    print("archive index failures by location")
    for where, count in archive_files.most_common(10):
        print(f"  {count:5d} {where}")

    print("\nSTI failures by section")
    for section, count in sti_fail_sections.most_common(6):
        print(f"  {count:5d} {section}")

    print("\nunsupported LOT record sizes (top)")
    for size, count in lot_variants.most_common(8):
        print(f"  {count:6d} size={size}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
