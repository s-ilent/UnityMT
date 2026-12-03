"""Emit the facts quoted in ValidationReport.md from the audit outputs.

Usage: python report_facts.py <Results dir>
Writes facts.txt next to the reports and prints the same content.
"""
import collections
import json
import os
import sys


def main() -> int:
    results = sys.argv[1] if len(sys.argv) > 1 else "Results"
    summary = json.load(open(os.path.join(results, "summary-all.json"), encoding="utf-8"))
    failures = json.load(open(os.path.join(results, "failures-all.json"), encoding="utf-8"))
    out = []

    def line(text=""):
        out.append(text)

    line("== corpus ==")
    for key in ("archivesEnumerated", "archivesRead", "bytesRead", "payloadBytesAudited",
                "entriesOutsideAuditedFormats", "elapsedSeconds"):
        line(f"{key}: {summary[key]}")
    audited = sum(v["total"] for v in summary["formats"].values())
    line(f"auditedResources: {audited}")
    line()
    line("== formats ==")
    line(f"{'kind':7s} {'total':>7s} {'ok':>7s} {'unsup':>7s} {'fail':>6s}")
    for kind, value in sorted(summary["formats"].items()):
        line(f"{kind:7s} {value['total']:7d} {value['ok']:7d} {value['unsupported']:7d} {value['fail']:6d}")
    line()
    line("== failure families by class ==")
    by_class = collections.Counter()
    for family in failures["families"]:
        by_class[(family["kind"], family["class"])] += family["count"]
    for (kind, cls), count in by_class.most_common():
        line(f"{count:7d}  {kind:8s} {cls}")
    line()
    line("== failure messages ==")
    by_message = collections.Counter()
    for family in failures["families"]:
        by_message[(family["kind"], family["message"][:70])] += family["count"]
    for (kind, message), count in by_message.most_common(24):
        line(f"{count:7d}  {kind:8s} {message}")
    line()
    line("== smallest representatives for small families ==")
    for family in failures["families"]:
        if family["count"] <= 2:
            continue
        rep = family["smallestRepresentative"]
        line(f"{family['count']:7d} {family['kind']:8s} {family['message'][:56]:56s} {rep['archive']} :: {rep['path']} ({rep['size']} B)")

    text = "\n".join(out) + "\n"
    with open(os.path.join(results, "facts.txt"), "w", encoding="utf-8") as handle:
        handle.write(text)
    print(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
