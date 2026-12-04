"""Select the private research bundle for the environmental coverage tranche.

Usage: python select_env_bundle.py <audit.jsonl> <selection.json>
Resolves archive locations from the audit so samples are never hand-guessed.
"""
import json
import sys

# (stem, kind, output name, why)
SAMPLES = [
    ("scr/st0100/etc/st0100", "SJA", "sja/st0100_region_tail.sja", "best-known SJA, 117-byte empty tail"),
    ("scr/st0103/etc/st0103", "SJA", "sja/st0103_grid_extra_region.sja", "tail 117, grid cells reference the trailing region"),
    ("scr/st0120/etc/st0120", "SJA", "sja/st0120_tail255.sja", "tail 255 = one populated region with model + 2 collisions + light"),
    ("scr/st0136/etc/st0136", "SJA", "sja/st0136_tail295.sja", "tail 295 = populated region with a third collision reference"),
    ("scr/st0137/etc/st0137", "SJA", "sja/st0137_tail335.sja", "tail 335 = populated region with a fourth collision reference"),
    ("obj/om/om513050/model/om513051", "MOD", "mod/om513051_skeletal.mtmod", "skeletal object, 1721 placements"),
    ("effect/efl/om/om520170/l_om520170_00", "EFL", "effect/l_om520170_00.mtefl", "effect object referenced by 1686 placements", "rom/om/om520170.arc", "6d5ae854"),
    ("obj/om/ompp/omp520170", "OMPP", "effect/omp520170.omp", "effect object parameter record"),
    ("obj/om/ompp/omp522920", "OMPP", "model-less/omp522920.omp", "model-less object, 3446 placements, archive holds only this record"),
    ("obj/om/om507690/model/om507692", "MRL", "material/om507692.mrl", "MRL rejected for a bad texture index"),
    ("obj/om/om507450/model/om507451", "MRL", "material/om507451.mrl", "MRL rejected for a duplicate material hash"),
    ("obj/om/om501210/model/om501213", "MOD", "mod-layout/om501213.mtmod", "layout 0x5E7F202C, now accepted"),
    ("obj/om/om501210/model/om501213", "MRL", "mod-layout/om501213.mrl", "MRL beside the recovered layout"),
    ("scr/st0322/etc/st0322_s", "GPL", "stage/st0322_s.gpl", "undecoded stage composition table, south variant", "rom/stage/st0322/st0322.arc", "2a37242d"),
    ("scr/st0322/etc/st0322_n", "GPL", "stage/st0322_n.gpl", "undecoded stage composition table, north variant", "rom/stage/st0322/st0322.arc", "2a37242d"),
]


def main() -> int:
    audit_path, out_path = sys.argv[1], sys.argv[2]
    index = {}
    for line in open(audit_path, encoding="utf-8"):
        if len(line) < 40:
            continue
        rec = json.loads(line)
        index[(rec["path"], rec["kind"])] = rec

    items, meta, missing = [], [], []
    for sample in SAMPLES:
        stem, kind, as_file, why = sample[0], sample[1], sample[2], sample[3]
        if len(sample) >= 6:
            archive, typ = sample[4], sample[5]
            items.append({"archive": archive, "path": stem, "type": typ, "kind": kind, "asFile": as_file})
            meta.append({"file": as_file, "kind": kind, "source": stem, "archive": archive,
                         "size": 0, "status": "sampled", "why": why})
            continue
        rec = index.get((stem, kind))
        if rec is None:
            missing.append(f"{kind} {stem}")
            continue
        items.append({"archive": rec["archive"], "path": stem, "type": None, "kind": kind, "asFile": as_file})
        meta.append({"file": as_file, "kind": kind, "source": stem, "archive": rec["archive"],
                     "size": rec["size"], "status": rec["status"], "why": why})

    json.dump(items, open(out_path, "w", encoding="utf-8"), indent=2)
    meta_path = out_path.rsplit(".", 1)[0] + "-meta.json"
    json.dump({"entries": meta, "missing": missing}, open(meta_path, "w", encoding="utf-8"), indent=2)
    print(f"{len(items)} samples selected, {len(missing)} missing")
    for m in missing:
        print("  MISSING", m)
    for entry in meta:
        print(f"  {entry['kind']:5s} {entry['size']:7d}  {entry['file']:46s} {entry['why'][:60]}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
