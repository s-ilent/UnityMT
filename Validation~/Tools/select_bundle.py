"""Choose a minimal research bundle from an audit run.

Picks the smallest representative of each remaining failure family so a parser
repair can be attempted from a few kilobytes instead of the corpus.

Usage: python select_bundle.py <audit.jsonl> <modsurvey.jsonl> <out selection.json>
"""
import collections
import re
import json
import sys

MAX_MOD_BYTES = 400_000
MAX_TEX_BYTES = 400_000


def main() -> int:
    audit_path, modsurvey_path, out_path = sys.argv[1], sys.argv[2], sys.argv[3]

    sti = []
    mods_fail = {}
    mrl_by_key = {}
    tex_by_format = collections.defaultdict(list)
    cubemaps = collections.defaultdict(list)
    unreadable = []
    xfs_partial = []
    xfs_schema = []
    sar_fail = []
    sti_by_message = collections.defaultdict(list)

    with open(audit_path, encoding="utf-8") as handle:
        for line in handle:
            if len(line) < 40:
                continue
            rec = json.loads(line)
            kind = rec["kind"]
            key = (rec["archive"], rec["path"])
            if kind == "STI":
                if rec["status"] == "ok":
                    sti.append(rec)
                else:
                    # Family key ignores the embedded resource path so one
                    # structural cause yields one representative.
                    sti_by_message[re.sub(r"scr[\\/][^ ]*", "<resource>", rec["message"] or "")].append(rec)
            elif kind == "MOD" and rec["status"] == "fail":
                mods_fail[key] = rec
            elif kind == "MRL" and rec["status"] == "ok":
                mrl_by_key[key] = rec
            elif kind == "TEX" and rec["status"] == "unsupported":
                if rec["class"] == "compression":
                    tex_by_format[rec["metrics"].get("format")].append(rec)
                elif rec["class"] == "cubemap/array":
                    cubemaps[rec["metrics"].get("format")].append(rec)
            elif kind == "ARCHIVE":
                unreadable.append(rec)
            elif kind == "XFS" and rec["status"] == "fail":
                xfs_partial.append(rec)
            elif kind == "XFS" and rec["status"] == "unsupported":
                xfs_schema.append(rec)
            elif kind == "SAR" and rec["status"] != "ok":
                sar_fail.append(rec)

    mods = {}
    with open(modsurvey_path, encoding="utf-8") as handle:
        for line in handle:
            if len(line.strip()) < 10:
                continue
            rec = json.loads(line)
            mods[(rec["archive"], rec["path"])] = rec

    def smallest(records, limit):
        usable = [r for r in records if r["size"] <= limit]
        return sorted(usable, key=lambda r: r["size"])

    items = []
    summary = []

    def add(rec, as_path, why, mod=None):
        item = {"archive": rec["archive"], "path": rec["path"], "type": None, "kind": rec["kind"], "asFile": as_path}
        items.append(item)
        summary.append({"file": as_path, "why": why, "source": rec["path"], "archive": rec["archive"],
                        "size": rec["size"], "kind": rec["kind"], "status": rec["status"],
                        "detail": rec.get("message") or "", "mod": mod})

    # st4697 STI plus the smallest representative of every remaining STI family.
    def sti_name(rec):
        stage = rec["path"].split("/")[1] if "/" in rec["path"] else "sti"
        return f"sti/{stage}/{rec['path'].split('/')[-1]}.sti"

    pick = collections.OrderedDict()
    for rec in sti:
        if "st4697" in rec["path"]:
            pick[rec["path"]] = (rec, "st4697 STI: parses before and after the 0.4.10 fix")
    for message, records in sti_by_message.items():
        best = smallest(records, 5000)
        if best:
            pick[best[0]["path"]] = (best[0], "STI family: " + message[:90])
    for path, (rec, why) in pick.items():
        add(rec, sti_name(rec), why)

    # Five non-effect rejected MODs with distinct declaration and stride. The
    # corpus has both 0x03 and 0x43 declarations, so the set must cover both.
    non_effect = []
    for key, rec in mods_fail.items():
        if rec["path"].startswith("effect/"):
            continue
        m = mods.get(key)
        if not m:
            continue
        non_effect.append((m["strides"] + "|" + m["declarations"], m, rec))
    seen = set()
    chosen = []
    for shape, m, rec in sorted(non_effect, key=lambda t: t[1]["size"]):
        if shape in seen:
            continue
        seen.add(shape)
        chosen.append((m, rec, f"non-effect MOD rejected: stride {m['strides']}, declaration {m['declarations']}"))
        if len(chosen) >= 5:
            break
    if not any("0x43" in m["declarations"] for m, _, _ in chosen):
        for shape, m, rec in sorted(non_effect, key=lambda t: t[1]["size"]):
            if "0x43" in m["declarations"] and shape not in seen:
                chosen[-1] = (m, rec, f"non-effect MOD rejected: stride {m['strides']}, declaration {m['declarations']}")
                break
    for m, rec, why in chosen:
        stem = rec["path"]
        add(rec, f"mod-non-effect/{stem.split('/')[-1]}.mtmod", why, m)
        mrl = mrl_by_key.get((rec["archive"], stem))
        if mrl:
            add(mrl, f"mod-non-effect/{stem.split('/')[-1]}.mrl", "MRL associated with the rejected model")

    # Three effect MODs with the same failure, distinct shapes where possible.
    effect = []
    for key, rec in mods_fail.items():
        if not rec["path"].startswith("effect/"):
            continue
        m = mods.get(key)
        if m:
            effect.append((m, rec))
    seen.clear()
    picked = 0
    effect_picks = []
    for m, rec in sorted(effect, key=lambda t: t[0]["size"]):
        shape = m["strides"] + "|" + m["declarations"]
        if shape in seen:
            continue
        seen.add(shape)
        effect_picks.append((m, rec))
        if len(effect_picks) >= 3:
            break
    if not any("0x43" in m["declarations"] for m, _ in effect_picks):
        for m, rec in sorted(effect, key=lambda t: t[0]["size"]):
            if "0x43" in m["declarations"]:
                effect_picks[-1] = (m, rec)
                break
    for m, rec in effect_picks:
        add(rec, f"mod-effect/{rec['path'].split('/')[-1]}.mtmod",
            f"effect MOD rejected: stride {m['strides']}, declaration {m['declarations']}", m)
        mrl = mrl_by_key.get((rec["archive"], rec["path"]))
        if mrl:
            add(mrl, f"mod-effect/{rec['path'].split('/')[-1]}.mrl", "MRL associated with the rejected effect model")
        picked += 1
    del picked

    # Texture formats and cubemaps. Formats are reported as declared; layout is not
    # inferred here beyond what the payload size shows, and BC2/BC3 is not guessed.
    for fmt in ("0x13", "0x28", "0x2b", "0x0e"):
        best = smallest(tex_by_format.get(fmt, []), MAX_TEX_BYTES)
        if best:
            rec = best[0]
            add(rec, f"tex/format-{fmt[2:]}/{rec['path'].split('/')[-1]}.tex",
                f"TEX declared format {fmt}, rejected by the reader")
    # Two cubemaps. Every cubemap in this client is declared 0x14, so the second
    # pick differs by dimensions rather than compression.
    cube_formats = sorted(cubemaps, key=lambda f: -len(cubemaps[f]))
    taken = 0
    shapes = set()
    for fmt in cube_formats:
        for rec in smallest(cubemaps[fmt], MAX_TEX_BYTES):
            shape = (rec["metrics"].get("width"), rec["metrics"].get("height"), rec["metrics"].get("mips"))
            if shape in shapes:
                continue
            shapes.add(shape)
            add(rec, f"tex/cubemap-{fmt[2:]}-{shape[0]}x{shape[1]}/{rec['path'].split('/')[-1]}.tex",
                f"cubemap: 6 faces, declared format {fmt}, {shape[0]}x{shape[1]}, {shape[2]} mips")
            taken += 1
            if taken >= 2:
                break
        if taken >= 2:
            break

    # 0.4.13 containers. One sample per new family, smallest first.
    # XFS partial decoding has several causes; one small sample per cause, capped.
    import re as _re
    causes = {}
    for rec in sorted(xfs_partial, key=lambda r: r["size"]):
        cause = _re.sub(r"0x[0-9A-Fa-f]+", "<hex>", rec.get("message") or "")
        if cause in causes:
            continue
        causes[cause] = rec
        if len(causes) >= 3:
            break
    for cause, rec in causes.items():
        add(rec, f"xfs/partial/{rec['path'].split('/')[-1]}.xfs", cause[:90])
    for records, folder, why in ((xfs_schema, "xfs/schema", "XFS schema envelope rejected"),
                                 (sar_fail, "sar/version", "SAR rejected")):
        usable = smallest(records, MAX_TEX_BYTES)
        if usable:
            rec = usable[0]
            add(rec, f"{folder}/{rec['path'].split('/')[-1]}.{rec['kind'].lower()}", why)

    with open(out_path, "w", encoding="utf-8") as handle:
        json.dump(items, handle, indent=2)
        handle.write("\n")

    meta_path = out_path.rsplit(".", 1)[0] + "-selection.json"
    with open(meta_path, "w", encoding="utf-8") as handle:
        json.dump({"entries": summary,
                   "unreadableArchives": [{"archive": r["archive"], "message": r["message"]} for r in unreadable]},
                  handle, indent=2)
        handle.write("\n")

    print(f"selected {len(items)} resources -> {out_path}")
    print(f"{len(unreadable)} unread archives recorded")
    for entry in summary:
        print(f"  {entry['kind']:5s} {entry['size']:7d}  {entry['file']:48s} {entry['why'][:70]}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
