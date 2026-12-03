"""Classify STI stage definitions by field layout.

The STI reader consumes a fixed prefix: model, filter type, filter value, six
collision slots, navigation type, navigation value. Stages whose definition does
not match that exact sequence desynchronise and are rejected wholesale. The
question that matters for importer coverage is how many rejected stages still
declare a render model.

Usage: python analyze_sti.py <survey-STI.jsonl> [examples]
"""
import collections
import json
import re
import sys

TOKEN = re.compile(r"^r[A-Za-z]+$")


def stage_id(path):
    parts = path.split("/")
    return parts[1] if len(parts) > 1 else path


def main() -> int:
    path = sys.argv[1] if len(sys.argv) > 1 else "survey-STI.jsonl"
    examples = int(sys.argv[2]) if len(sys.argv) > 2 else 2
    rows = [json.loads(line) for line in open(path, encoding="utf-8")]
    print(f"{len(rows)} STI resources\n")

    shapes = collections.Counter()
    for row in rows:
        fields = row["fields"]
        model = (fields[0] if fields else "").strip()
        ftype = fields[1] if len(fields) > 1 else ""
        nav_type = fields[9] if len(fields) > 9 else ""
        shapes[(bool(model), ftype, nav_type)] += 1

    print(f"{'count':>6}  model  fields[1]            fields[9]")
    for (has_model, ftype, nav_type), count in shapes.most_common(12):
        print(f"{count:6d}  {str(has_model):5s}  {ftype or '(empty)':19s} {nav_type or '(empty)'}")

    model_rows = [r for r in rows if r["fields"] and r["fields"][0].strip()]
    rejected = [r for r in model_rows if not (len(r["fields"]) > 9 and r["fields"][1] == "rScheduler" and r["fields"][9] == "rNavigationMesh")]
    print(f"\nmodel-bearing definitions: {len(model_rows)}")
    print(f"  accepted by current reader: {len(model_rows) - len(rejected)}")
    print(f"  rejected (desynchronised): {len(rejected)}")
    ids = sorted({stage_id(r["path"]) for r in rejected})
    print(f"  affected stages ({len(ids)}): {', '.join(ids[:24])}{' ...' if len(ids) > 24 else ''}")

    for row in rejected[:examples]:
        print(f"\nrejected example: {row['path']} ({row['size']} B)")
        for index, value in enumerate(row["fields"][:13]):
            print(f"   [{index:2d}] {value!r}")

    no_model = [r for r in rows if not (r["fields"] and r["fields"][0].strip())]
    leading = collections.Counter()
    for row in no_model:
        first_token = next((f for f in row["fields"] if TOKEN.match(f)), "(none)")
        leading[first_token] += 1
    print(f"\ndefinitions without a render model: {len(no_model)}")
    for token, count in leading.most_common(8):
        print(f"   first typed token {token:20s} {count}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
