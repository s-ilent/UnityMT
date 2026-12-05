"""Aggregate the XFS/ZON corpus census.

Usage: python analyze_xfs_census.py <census-dir> <fixture-json> <out-dir>
Reads xfs-census-summary.json and xfs-census.jsonl only; no game payloads.
"""
import collections
import json
import os
import sys


def load_rows(path):
    rows = []
    with open(path, encoding="utf-8") as handle:
        for line in handle:
            line = line.strip()
            if line:
                rows.append(json.loads(line))
    return rows


def main() -> int:
    census_dir, fixture_path, out_dir = sys.argv[1], sys.argv[2], sys.argv[3]
    os.makedirs(out_dir, exist_ok=True)
    summary = json.load(open(os.path.join(census_dir, "xfs-census-summary.json"), encoding="utf-8"))
    rows = load_rows(os.path.join(census_dir, "xfs-census.jsonl"))

    resource_rows = [r for r in rows if "classes" in r]
    schema_rows = [r for r in rows if r.get("status") == "schema-rejected"]
    traversal_rows = [r for r in rows if r.get("status") == "traversal-rejected"]

    # --- versions and flags -------------------------------------------------
    versions = collections.Counter((r.get("kind"), r.get("major"), r.get("flags")) for r in resource_rows)
    header_words = collections.Counter(r.get("headerWord12") for r in resource_rows)

    # --- arc types ----------------------------------------------------------
    arc_types = sorted(summary["types"], key=lambda t: -t["entries"])

    # --- classes and fields -------------------------------------------------
    class_objects = collections.Counter()
    class_resources = collections.Counter()
    class_fields = collections.defaultdict(dict)
    class_unresolved = collections.Counter()
    code_stats = collections.defaultdict(lambda: collections.Counter())
    code_names = collections.defaultdict(collections.Counter)
    field_by_name = collections.defaultdict(collections.Counter)
    for r in rows:
        if "classes" not in r:
            continue
        for cls in r["classes"]:
            digest = cls["hash"]
            class_objects[digest] += cls["objects"]
            class_resources[digest] += 1
            class_unresolved[digest] += sum(f["unresolved"] for f in cls["fields"])
            for f in cls["fields"]:
                class_fields[digest][f["name"]] = f["code"]
                code_names[f["code"]][f["name"]] += 1
                field_by_name[f["name"]][f["code"]] += 1
                s = code_stats[f["code"]]
                s["descriptors"] += 1
                s["reached"] += f["reached"]
                s["framed"] += f["framed"]
                s["unresolved"] += f["unresolved"]
                s["elements"] += f["elements"]
                s["opaqueElements"] += f["opaqueElements"]
                s["markers"] += f["markers"]
                s["widths_" + str(f["width"])] += 1
                s["flags_" + str(f["flags"])] += 1

    # --- declared vs recovered ---------------------------------------------
    declared = sum(r.get("declaredObjects", 0) for r in resource_rows)
    recovered = sum(r.get("recoveredObjects", 0) for r in resource_rows)
    own_framed = sum(r.get("ownFramedObjects", 0) for r in resource_rows)

    # --- opaque -------------------------------------------------------------
    opaque_bytes = sum(r.get("opaqueBytes", 0) for r in resource_rows)
    opaque_bytes_sum = sum(r.get("opaqueBytesSum", r.get("opaqueBytes", 0)) for r in resource_rows)
    stream_bytes = sum(r.get("streamBytes", 0) for r in resource_rows)
    opaque_overlap_rows = sum(
        1 for r in resource_rows
        if r.get("opaqueBytesSum", r.get("opaqueBytes")) != r.get("opaqueBytes"))

    # --- markers and trailing ----------------------------------------------
    marker_tags = collections.Counter()
    for r in resource_rows:
        for tag, count in r.get("markerTags", {}).items():
            marker_tags[tag] += count
    trailing = collections.Counter(r.get("trailingBytes", 0) for r in resource_rows)

    # --- stops / first unresolved families ---------------------------------
    stops = collections.Counter()
    stop_fields = collections.Counter()
    for r in resource_rows:
        for reason, count in r.get("stops", {}).items():
            stops[reason] += count
            if reason.startswith("Unresolved from "):
                name = reason[len("Unresolved from "):].split(":")[0]
                stop_fields[name] += count

    # Impact: map a stop field name to the code observed in that resource.
    stop_codes = collections.Counter()
    for r in resource_rows:
        names = {}
        for cls in r["classes"]:
            for f in cls["fields"]:
                names.setdefault(f["name"], f["code"])
        for reason, count in r.get("stops", {}).items():
            if not reason.startswith("Unresolved from "):
                continue
            name = reason[len("Unresolved from "):].split(":")[0]
            stop_codes[names.get(name, -1)] += count

    # --- failures -----------------------------------------------------------
    def family(message):
        if not message:
            return "(none)"
        head = message.split(" at ")[0]
        head = head.split(":")[0]
        return head[:120]

    schema_families = collections.Counter(family(r.get("error")) for r in schema_rows)
    traversal_families = collections.Counter(family(r.get("error")) for r in traversal_rows)
    payload_families = collections.Counter(
        family(r.get("error")) for r in rows if r.get("kind") == "payload-error")
    archive_families = collections.Counter(
        family(r.get("error")) for r in rows if r.get("kind") == "archive-error")

    # --- fixture cross-check ------------------------------------------------
    fixture = json.load(open(fixture_path, encoding="utf-8"))
    by_path = collections.defaultdict(list)
    for r in resource_rows:
        by_path[(r.get("kind"), r.get("path"))].append(r)
    fixture_rows = []
    for group, entries in fixture.items():
        kind = "XFS" if group.upper() == "XFS" else "ZON"
        for path, expected in entries.items():
            matches = by_path.get((kind, path), [])
            row = matches[0] if matches else None
            frame_count = len(expected.get("frames", []))
            marker_expected = len(expected.get("markers", []))
            fixture_rows.append({
                "kind": kind, "path": path,
                "censusPresent": row is not None,
                "fixtureFrames": frame_count,
                "fixtureMarkers": marker_expected,
                "censusRecoveredObjects": row.get("recoveredObjects") if row else None,
                "censusMarkers": sum(row.get("markerTags", {}).values()) if row else None,
                "censusStatus": row.get("status") if row else None,
            })

    # --- invariants ---------------------------------------------------------
    invariants = [
        ("selected = readable + empty + failures",
         summary["selectedArchives"] == summary["readableArchives"] + summary["emptyArchives"] + summary["archiveFailures"],
         [summary["selectedArchives"], summary["readableArchives"], summary["emptyArchives"], summary["archiveFailures"]]),
        ("xfs+zon = framed + partial + schema + traversal",
         summary["xfs"] + summary["zon"] == summary["framed"] + summary["partial"] + summary["schemaRejected"] + summary["traversalRejected"],
         [summary["xfs"] + summary["zon"], summary["framed"], summary["partial"], summary["schemaRejected"], summary["traversalRejected"]]),
        ("per-type entries = total entries",
         sum(t["entries"] for t in summary["types"]) == summary["entries"],
         [sum(t["entries"] for t in summary["types"]), summary["entries"]]),
        ("per-type read failures = total read failures",
         sum(t["readFailures"] for t in summary["types"]) == summary["readFailures"],
         [sum(t["readFailures"] for t in summary["types"]), summary["readFailures"]]),
        ("opaque bytes <= stream bytes",
         opaque_bytes <= stream_bytes,
         [opaque_bytes, stream_bytes]),
    ]
    # Reached properties must not exceed the objects of the class that declares them.
    worst = None
    for r in rows:
        if "classes" not in r:
            continue
        for cls in r["classes"]:
            for f in cls["fields"]:
                if f["reached"] > cls["objects"]:
                    worst = (r.get("path"), cls["hash"], f["name"], f["reached"], cls["objects"])
                    break
            if worst:
                break
        if worst:
            break
    invariants.append(("per-field reached <= class objects", worst is None, list(worst) if worst else []))

    document = {
        "summary": {k: summary[k] for k in (
            "section", "limit", "enumeratedArchives", "selectedArchives", "readableArchives",
            "emptyArchives", "archiveFailures", "entries", "readFailures", "xfs", "zon",
            "schemaRejected", "traversalRejected", "framed", "partial")},
        "versions": [{"kind": k, "major": m, "flags": f, "count": c}
                     for (k, m, f), c in versions.most_common()],
        "headerWord12": [{"value": v, "count": c} for v, c in header_words.most_common(20)],
        "arcTypes": arc_types[:40],
        "classes": [{"hash": h, "objects": class_objects[h], "resources": class_resources[h],
                     "unresolved": class_unresolved[h],
                     "fields": [{"name": n, "code": c} for n, c in class_fields[h].items()]}
                    for h in sorted(class_objects, key=lambda x: -class_objects[x])[:200]],
        "propertyCodes": [{"code": int(code), "stats": dict(stats), "names": [n for n, _ in code_names[code].most_common(8)]}
                          for code, stats in sorted(code_stats.items())],
        "declaredVsRecovered": {"declared": declared, "recovered": recovered, "ownFramed": own_framed},
        "opaque": {"bytes": opaque_bytes, "sum": opaque_bytes_sum, "streamBytes": stream_bytes,
                   "overlapRows": opaque_overlap_rows},
        "markerTags": [{"tag": t, "count": c} for t, c in marker_tags.most_common(30)],
        "trailingBytes": [{"bytes": b, "count": c} for b, c in trailing.most_common(20)],
        "stops": [{"reason": r, "count": c} for r, c in stops.most_common(30)],
        "stopFields": [{"field": f, "count": c} for f, c in stop_fields.most_common(30)],
        "stopCodes": [{"code": code, "count": c} for code, c in stop_codes.most_common(20)],
        "failures": {
            "schema": [{"family": f, "count": c} for f, c in schema_families.most_common(20)],
            "traversal": [{"family": f, "count": c} for f, c in traversal_families.most_common(20)],
            "payload": [{"family": f, "count": c} for f, c in payload_families.most_common(20)],
            "archive": [{"family": f, "count": c} for f, c in archive_families.most_common(20)],
        },
        "fixtureComparison": fixture_rows,
        "invariants": [{"name": n, "passed": p, "values": v} for n, p, v in invariants],
    }
    json.dump(document, open(os.path.join(out_dir, "aggregates.json"), "w", encoding="utf-8"), indent=2)

    # --- markdown tables ----------------------------------------------------
    def table(header, rows_):
        lines = ["| " + " | ".join(header) + " |", "|" + "|".join("---" for _ in header) + "|"]
        for row in rows_:
            lines.append("| " + " | ".join(str(x) for x in row) + " |")
        return "\n".join(lines)

    md = []
    s = document["summary"]
    md.append("# XFS/ZON corpus census\n")
    md.append("| Metric | Value |\n|---|---:|")
    for key in ("enumeratedArchives", "selectedArchives", "readableArchives", "emptyArchives",
                "archiveFailures", "entries", "readFailures", "xfs", "zon", "framed", "partial",
                "schemaRejected", "traversalRejected"):
        md.append(f"| {key} | {s[key]:,} |")
    md.append("\n## Invariants\n")
    md.append(table(["Invariant", "Result", "Values"], [(i["name"], "pass" if i["passed"] else "FAIL", i["values"]) for i in document["invariants"]]))
    md.append("\n## Versions and header flags\n")
    md.append(table(["Kind", "Major", "Flags", "Resources"], [(v["kind"], v["major"], v["flags"], v["count"]) for v in document["versions"][:20]]))
    md.append("\n## ARC resource types\n")
    md.append(table(["ARC type", "Entries", "XFS", "ZON", "Read failures"], [(t["arcType"], t["entries"], t["xfs"], t["zon"], t["readFailures"]) for t in document["arcTypes"][:25]]))
    md.append("\n## Classes by object count\n")
    md.append(table(["Class hash", "Objects", "Resources", "Unresolved"], [(c["hash"], c["objects"], c["resources"], c["unresolved"]) for c in document["classes"][:25]]))
    md.append("\n## Property codes by reach\n")
    md.append(table(["Code", "Descriptors", "Reached", "Framed", "Unresolved", "Elements", "Opaque elements"],
                    [(p["code"], p["stats"].get("descriptors", 0), p["stats"].get("reached", 0), p["stats"].get("framed", 0),
                      p["stats"].get("unresolved", 0), p["stats"].get("elements", 0), p["stats"].get("opaqueElements", 0))
                     for p in sorted(document["propertyCodes"], key=lambda x: -x["stats"].get("unresolved", 0))[:25]]))
    md.append("\n## Unresolved stops by field\n")
    md.append(table(["Field", "Stops"], [(f["field"], f["count"]) for f in document["stopFields"][:25]]))
    md.append("\n## Stops mapped to property code\n")
    md.append(table(["Code", "Stops"], [(c["code"], c["count"]) for c in document["stopCodes"][:20]]))
    md.append("\n## Failure families\n")
    for group in ("schema", "traversal", "payload", "archive"):
        md.append(f"\n### {group}\n")
        md.append(table(["Family", "Count"], [(f["family"], f["count"]) for f in document["failures"][group][:12]]))
    md.append("\n## Marker tags\n")
    md.append(table(["Tag", "Count"], [(m["tag"], m["count"]) for m in document["markerTags"][:20]]))
    md.append("\n## Trailing bytes\n")
    md.append(table(["Bytes", "Resources"], [(t["bytes"], t["count"]) for t in document["trailingBytes"][:15]]))
    open(os.path.join(out_dir, "tables.md"), "w", encoding="utf-8").write("\n".join(md))
    print(f"rows={len(rows)} resources={len(resource_rows)} aggregates written")
    return 0


if __name__ == "__main__":
    sys.exit(main())
