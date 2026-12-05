"""Compose validation-summary.json and validation-failures.json from the run outputs.

Usage: python make_reports.py <Results dir> <output dir> [gitCommit]
Inputs:  summary-all.json, failures-all.json, stages.json, stage-unity.json
Outputs: validation-summary.json, validation-failures.json
"""
import collections
import datetime
import json
import os
import subprocess
import sys

# Root-cause verdict per (kind, class). A parser defect means the resource claims a
# layout the reader advertises as supported; an unsupported variant is a documented
# or clearly distinct format the reader never claimed to handle.
VERDICT = {
    ("MOD", "parse"): "parser-defect",
    ("MOD", "skinned"): "unsupported-variant",
    ("MRL", "parse"): "parser-defect",
    ("TEX", "compression"): "unsupported-variant",
    ("TEX", "cubemap/array"): "unsupported-variant",
    ("SBC", "parse"): "parser-defect",
    ("LOT", "record-variant"): "unsupported-variant",
    ("STI", "parse"): "parser-defect",
    ("SJA", "parse"): "parser-defect",
    ("ARCHIVE", "index"): "environment",
    ("WAVE", "codec/channel"): "unsupported-variant",
    ("XFS", "partial"): "unsupported-variant",
    ("XFS", "schema-envelope"): "unsupported-variant",
    ("SAR", "version"): "unsupported-variant",
    ("SJA", "inspect-only"): "unsupported-variant",
}

FAMILY_NOTE = {
    ("LOT", "record-variant"): "Outdoor cell layouts use record types beyond the observed 40/8/6 set; the importer documents indoor-only LOT support.",
    ("MOD", "skinned"): "Skeletal models have no decoder by design. Not a defect.",
    ("TEX", "compression"): "Inferred payload layouts: 0x13=BC1 (4391), 0x28=RGBA8 (312), 0x2b=BC2/BC3 (266), 0x0e=RGBA8 LUT (31).",
    ("TEX", "cubemap/array"): "Faces=6 BC1 cubemaps; the importer refuses cubemaps by design.",
    ("MOD", "parse"): "Declared stride 20/24/28/32 with declaration 0x03/0x43 passes the gate, then a UV half-float decodes to NaN/Inf. The declaration does not uniquely determine the vertex layout.",
    ("STI", "parse"): "Fixed 11-field prefix assumption; records with an absent filter or navigation pair desynchronise. 154 model-bearing definitions rejected, including st0100.",
    ("SJA", "parse"): "Hardcoded 117-byte tail and a fixed region record layout; only 4 of 36 stage joints parse.",
    ("SBC", "parse"): "Exact bounds equality against the header; 175 of 178 are bounds, 3 are face-normal mismatches.",
    ("MRL", "parse"): "107 texture command indices exceed the declared texture count; 10 duplicate material hashes.",
    ("ARCHIVE", "index"): "All 119 are zero-byte placeholder archives shipped in the client, not corruption.",
}


def load(path):
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def main() -> int:
    results = sys.argv[1]
    outdir = sys.argv[2]
    commit = sys.argv[3] if len(sys.argv) > 3 else ""
    summary = load(os.path.join(results, "summary-all.json"))
    failures = load(os.path.join(results, "failures-all.json"))
    stages = load(os.path.join(results, "stages.json"))
    unity = load(os.path.join(results, "stage-unity.json"))
    if summary is None or failures is None:
        print("summary-all.json / failures-all.json missing; run the corpus audit first")
        return 2

    families = []
    # Family identity must not depend on a path embedded in the message: one structural
    # cause is one family, with the smallest representative kept per family.
    import re as _re
    merged = {}
    for family in failures["families"]:
        message = family["message"]
        normalised = _re.sub(r"scr[\\/][^ ]*", "<resource>", message)
        # MOD diagnostics embed the first offending vertex and its raw word; keep the
        # stable part (channel, declaration, stride) so a family is a format shape.
        normalised = _re.sub(r"group \d+, vertex \d+, declaration (0x[0-9A-Fa-f]{2}), stride (\d+), file offset 0x[0-9A-Fa-f]+, raw 0x[0-9A-Fa-f]{4}",
                             r"declaration \1, stride \2, sentinel word", normalised)
        key = (family["kind"], family["class"], normalised)
        if key in merged:
            kept = merged[key]
            kept["count"] += family["count"]
            rep, other = family["smallestRepresentative"], kept["smallestRepresentative"]
            if 0 < rep["size"] < other["size"]:
                kept["smallestRepresentative"] = rep
        else:
            merged[key] = dict(family)
    failures = {"families": list(merged.values())}
    pkg_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "package.json")
    pkg = load(pkg_path) or {}
    for family in failures["families"]:
        key = (family["kind"], family["class"])
        verdict = VERDICT.get(key, "unclassified")
        rep = family["smallestRepresentative"]
        families.append({
            "kind": family["kind"],
            "class": family["class"],
            "verdict": verdict,
            "count": family["count"],
            "message": family["message"],
            "representative": {"archive": rep["archive"], "path": rep["path"], "size": rep["size"]},
            "note": FAMILY_NOTE.get(key, ""),
        })
    families.sort(key=lambda f: -f["count"])

    totals = collections.Counter()
    for family in families:
        totals[family["verdict"]] += family["count"]

    stage_summary = None
    if stages:
        rows = stages["stages"]
        arch_ok = [r for r in rows if r["architectureOk"]]
        props_ok = [r for r in rows if r["propsOk"]]
        with_def = [r for r in rows if r["definition"] != "none"]
        stage_summary = {
            "stageDefinitions": len(rows),
            "parsedDefinitions": len(with_def),
            "stiDefinitions": sum(1 for r in rows if r["definition"] == "STI"),
            "sjaDefinitions": sum(1 for r in rows if r["definition"] == "SJA"),
            "architectureClosureOk": len(arch_ok),
            "furnishingClosureOk": len(props_ok),
            "propsOkArchitectureNot": [r["id"] for r in rows if r["propsOk"] and not r["architectureOk"]][:40],
            "renderModelsDeclared": sum(r["renderModels"] for r in rows),
            "renderModelsParsed": sum(r["renderOk"] for r in rows),
            "placementsDeclared": sum(r["placements"] for r in rows),
            "placementsResolved": sum(r["placementsOk"] for r in rows),
            "treePoints": sum(r["treePoints"] for r in rows),
            "grassResources": sum(r["grassResources"] for r in rows),
        }

    unity_summary = None
    if unity:
        stage_rows = []
        for row in unity["stages"]:
            ins = row.get("inspection")
            stage_rows.append({
                "id": row["id"],
                "outdoor": row["outdoor"],
                "path": row["path"],
                "seconds": row["seconds"],
                "error": row["error"],
                "render": None if not ins else {
                    "renderers": ins["render"]["renderers"],
                    "populated": ins["render"]["populated"],
                    "meshes": ins["render"]["meshes"],
                    "vertices": ins["render"]["vertices"],
                    "triangles": ins["render"]["triangles"],
                    "nonFiniteVertices": ins["render"]["nonFiniteVertices"],
                    "nonFiniteNormals": ins["render"]["nonFiniteNormals"],
                    "nonFiniteUv": ins["render"]["nonFiniteUv"],
                    "materials": len(ins["render"]["materials"]),
                },
                "layouts": len(ins["layouts"]) if ins else 0,
                "placements": sum(l["anchors"] for l in ins["layouts"]) if ins else 0,
                "placementsPopulated": sum(l["anchorsWithMesh"] for l in ins["layouts"]) if ins else 0,
                "collisionMeshColliders": ins["collision"]["meshColliders"] if ins else 0,
                "lights": ins["lights"]["count"] if ins else 0,
                "reimport": row["reimport"],
            })
        unity_summary = {
            "unityVersion": unity["unityVersion"],
            "project": "Validation~/Project (isolated; user project not opened)",
            "outdoorRegion": unity["outdoorRegion"],
            "stages": stage_rows,
            "remapTest": unity.get("remapTest"),
        }

    client_root = os.environ.get("DDON_ROOT")
    if not client_root:
        raise SystemExit("DDON_ROOT must be set to the Dragon's Dogma Online install directory")

    document = {
        "schema": "unitymt-validation-summary/1",
        "generatedAt": datetime.datetime.now().astimezone().isoformat(timespec="seconds"),
        "package": {"name": pkg.get("name"), "version": pkg.get("version"), "auditCommit": commit, "auditedParsers": os.environ.get("AUDITED_PARSERS")},
        "client": {"root": client_root, "season": "3 (PC)"},
        "environment": {"unity": "6000.0.67f1", "dotnetSdk": "10.0.404", "harnessTarget": "net8.0"},
        "corpus": {
            "archivesEnumerated": summary["archivesEnumerated"],
            "archivesAudited": summary["archivesRead"],
            "archivesSkipped": summary["archivesEnumerated"] - summary["archivesRead"],
            "skippedReason": "119 zero-byte placeholder archives",
            "bytesRead": summary["bytesRead"],
            "payloadBytesAudited": summary["payloadBytesAudited"],
            "auditedResources": sum(v["total"] for v in summary["formats"].values()),
            "entriesOutsideAuditedFormats": summary["entriesOutsideAuditedFormats"],
            "elapsedSeconds": summary["elapsedSeconds"],
        },
        "formats": summary["formats"],
        "failureTotals": dict(totals),
        "stages": stage_summary,
        "unity": unity_summary,
        "artifacts": {
            "report": "ValidationReport.md",
            "failures": "validation-failures.json",
            "harness": "Validation~/Harness (links Editor/Formats/*.cs unchanged)",
            "rawAudit": "Validation~/Results/audit-all.jsonl",
        },
    }

    with open(os.path.join(outdir, "validation-summary.json"), "w", encoding="utf-8") as handle:
        json.dump(document, handle, indent=2, ensure_ascii=False)
        handle.write("\n")

    failure_document = {
        "schema": "unitymt-validation-failures/1",
        "generatedAt": document["generatedAt"],
        "packageVersion": "0.4.7",
        "families": families,
        "minimalRepresentativePaths": [
            {
                "kind": family["kind"],
                "verdict": family["verdict"],
                "count": family["count"],
                "archive": family["representative"]["archive"],
                "path": family["representative"]["path"],
                "size": family["representative"]["size"],
            }
            for family in families if family["verdict"] != "unsupported-variant" or family["count"] > 1000
        ],
        "unityStageFailures": [] if not unity else [
            {"id": row["id"], "error": row["error"]} for row in unity["stages"] if row["error"]
        ],
    }
    with open(os.path.join(outdir, "validation-failures.json"), "w", encoding="utf-8") as handle:
        json.dump(failure_document, handle, indent=2, ensure_ascii=False)
        handle.write("\n")

    print("wrote validation-summary.json and validation-failures.json")
    print("verdict totals:", dict(totals))
    return 0


if __name__ == "__main__":
    sys.exit(main())
