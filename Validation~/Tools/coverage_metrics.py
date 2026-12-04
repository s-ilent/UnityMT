"""Compute the tiered environmental coverage metrics from the placement audit.

Usage: python coverage_metrics.py <placements.jsonl> <placement-summary.json> <out coverage.json>
Keeps the historical closure numbers separate from the new tiers.
"""
import collections
import json
import sys


def main() -> int:
    placements_path, summary_path, out_path = sys.argv[1], sys.argv[2], sys.argv[3]
    rows = [json.loads(line) for line in open(placements_path, encoding="utf-8")]
    summary = json.load(open(summary_path, encoding="utf-8"))

    reasons = collections.Counter(r["reason"] for r in rows)
    total = len(rows)
    resolved = reasons.get("resolved", 0)

    def pct(n):
        return round(100.0 * n / total, 2) if total else 0.0

    tiers = {
        "placementsDecoded": total,
        "objectDefined": total - reasons.get("missing-object-definition", 0),
        "modelResolved": total - sum(count for reason, count in reasons.items()
                                     if reason in ("missing-object-definition", "model-less-object",
                                                   "environmental-effect", "audio-only", "animated-object")),
        "staticRenderable": resolved,
        "animatedRenderable": 0,
        "effectRenderable": 0,
        "audioResolved": 0,
    }
    tiers["unresolved"] = total - resolved

    categories = {
        "staticEnvironment": resolved,
        "skeletalModelPending": reasons.get("skeletal-model", 0),
        "modelLessObject": reasons.get("model-less-object", 0),
        "environmentalEffect": reasons.get("environmental-effect", 0),
        "audioOnly": reasons.get("audio-only", 0),
        "materialParseFailure": reasons.get("material-parse-failure", 0),
        "unsupportedModVariant": reasons.get("unsupported-mod-variant", 0),
        "missingObjectDefinition": reasons.get("missing-object-definition", 0),
        "animatedObject": reasons.get("animated-object", 0),
    }

    per_stage = collections.defaultdict(lambda: collections.Counter())
    for row in rows:
        per_stage[row["stage"]][row["reason"]] += 1
    worst = sorted(per_stage.items(), key=lambda kv: -kv[1].get("skeletal-model", 0)
                   - kv[1].get("model-less-object", 0) - kv[1].get("unsupported-mod-variant", 0))[:25]

    document = {
        "placements": total,
        "percentages": {key: pct(value) for key, value in categories.items()},
        "tiers": tiers,
        "categories": categories,
        "reasonsFromAudit": summary["reasons"],
        "worstStages": [{"stage": stage, "counts": dict(counter)} for stage, counter in worst],
        "notes": [
            "staticRenderable counts MOD parsed, MRL parsed and every texture reference present.",
            "skeletalModelPending and modelLessObject are not visual losses: no importer change can "
            "recover scenery from a parameter record with no visual payload.",
            "animatedRenderable is zero because no animated environment path is implemented.",
        ],
    }
    json.dump(document, open(out_path, "w", encoding="utf-8"), indent=2)
    print(json.dumps({"placements": total, "percentages": document["percentages"]}, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
