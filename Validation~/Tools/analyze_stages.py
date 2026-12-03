"""Select stage validation targets and list the props-ok/architecture-fail set.

Usage: python analyze_stages.py <stages.json> [examples]
"""
import json
import sys


def main() -> int:
    path = sys.argv[1]
    rows = json.load(open(path, encoding="utf-8"))["stages"]

    symptom = [r for r in rows if r["propsOk"] and not r["architectureOk"]]
    print(f"props resolve, architecture does not: {len(symptom)}")
    for r in symptom:
        print(f"  {r['id']} definition={r['definition']:4s} render={r['render']} parsed={r['renderParsed']} "
              f"models={r['renderModels']}/{r['renderOk']} placements={r['placementsOk']}/{r['placements']} "
              f"lots={r['lotsSupported']}/{r['lotsFound']}")

    plausible = [r for r in rows if r["architectureOk"]]
    plausible.sort(key=lambda r: r["placements"])
    print(f"\narchitecture-ok stages: {len(plausible)}")
    print("smallest by placements:")
    for r in plausible[:6]:
        print(f"  {r['id']} placements={r['placements']} lots={r['lotsSupported']} models={r['renderOk']}/{r['renderModels']} collisions={r['collisionsParsed']} trees={r['treePoints']}")
    print("largest by placements:")
    for r in plausible[-8:]:
        print(f"  {r['id']} placements={r['placements']} lots={r['lotsSupported']} models={r['renderOk']}/{r['renderModels']} collisions={r['collisionsParsed']} trees={r['treePoints']}")

    missing = [r for r in rows if r["renderMissing"]]
    print(f"\nstages with missing/rejected render models: {len(missing)} (total {sum(r['renderMissing'] for r in missing)})")
    for r in missing[:6]:
        print(f"  {r['id']} missing={r['renderMissing']} of {r['renderModels']}")
    notes = [n for r in missing for n in r["notes"] if "render model" in n]
    for note in notes[:8]:
        print("   " + note)
    return 0


if __name__ == "__main__":
    sys.exit(main())
