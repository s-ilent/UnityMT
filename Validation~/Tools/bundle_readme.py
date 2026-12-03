"""Compose the research bundle README from the packed manifest and selection.

Usage: python bundle_readme.py <bundle dir>
"""
import collections
import json
import os
import sys

FAMILY_NOTES = {
    "STI": """### STI definition families

The reader consumes a fixed eleven-string prefix: model, filter type, filter value,
six collision slots, navigation type, navigation value. Two variants still
desynchronise:

1. **Absent filter pair (140 resources, `STI filter layout`).** The record carries
   one empty field where the reader expects the filter type and its value, so every
   later field shifts by one.
2. **Absent filter pair reaching the navigation slot (30 resources, `STI nav type
   unsupported: <path>`).** Same shift, one field further on: the navigation type
   slot holds the navigation *path*.
3. **`rOccluderEx` in the navigation slot (6 resources).** A nav pair is present but
   the following typed pair is an occluder, so the slot count differs again.

`st4697` is the reference that parses both before and after the 0.4.10 navigation
fix, so it shows what a solved variant looks like beside the unsolved ones.""",
    "MOD": """### Rejected MOD families

Both groups are rejected by a non-finite UV half-float. The 0.4.10 diagnostic
reports the raw 16-bit word, and the corpus shows what it is:

| Raw word | Count | Meaning |
|---|---:|---|
| `0x7F7F` | 5,292 | half quiet NaN, no sign |
| `0xFF71` | 1,927 | half NaN, sign set |
| `0xFF6D` | 382 | half NaN, sign set |
| `0xFF15`, `0xFFAA`, `0xFC00`, `0x7C00`, others | 292 | NaN, -Inf, +Inf patterns |

These are sentinel values, not random corruption: the authoring tool wrote a
non-number into a channel that the decoder reads as UV. The declaration that
accepts them (`0x03`, mostly stride 24) does not uniquely determine the layout,
which is why the reader cannot tell them apart from real UVs. Any repair has to
decide what a NaN UV means per declaration. Clamping would silently turn the
sentinel into a usable coordinate and hide the ambiguity.""",
    "TEX": """### Rejected texture formats

Formats are reported as declared in the resource header. Block layouts below come
from matching the declared size against a full mip chain, and are recorded as an
observation, not as a decoder decision. In particular the bundle does not claim
that `0x2b` is BC2 rather than BC3: both are 16 bytes per block and the payload
size cannot separate them.

| Declared | Resources | Size evidence |
|---|---:|---|
| `0x13` | 4,391 | matches BC1, 8 bytes per block |
| `0x28` | 312 | matches uncompressed RGBA8 |
| `0x2b` | 266 | matches a 16-byte block format, BC2 or BC3 |
| `0x0e` | 31 | matches RGBA8 at 128x4 |
| cubemap `0x14`, 6 faces | 1,108 | every cubemap in the client uses this one format |""",
}


def main() -> int:
    bundle = sys.argv[1] if len(sys.argv) > 1 else "bundle"
    manifest = json.load(open(os.path.join(bundle, "PACK-MANIFEST.json"), encoding="utf-8"))
    selection = json.load(open(os.path.join(os.path.dirname(bundle), "selection-selection.json"), encoding="utf-8"))
    unread = selection["unreadableArchives"]
    reasons = {entry["file"]: entry for entry in selection["entries"]}

    total = sum(entry["bytes"] for entry in manifest)
    lines = [
        "# UnityMT research bundle — remaining parser failure families",
        "",
        "Selected from the full Season 3 PC client by `Validation~/Tools/select_bundle.py` and",
        "packed by `UnityMT.Validation pack`. Selection is reproducible from the audit records,",
        "not hand-picked. Every payload is unmodified game data, included here only to reproduce",
        "and reverse engineer the parser failures. Do not redistribute.",
        "",
        f"- Resources: {len(manifest)}",
        f"- Total size: {total} bytes",
        "- Package measured: com.silent.unitymt 0.4.11 geometry parsers (0.4.12 changes only",
        "  sound, XFS and ZON dispatch, verified by source diff)",
        "- Audit: `Validation~/Results-0.4.11-clean/audit-all.jsonl`",
        "",
        "## Contents",
        "",
        "| File | Bytes | Kind | Source resource | Why |",
        "|---|---|---|---|---|",
    ]
    for entry in manifest:
        why = reasons.get(entry["file"], {}).get("why", "")
        lines.append(f"| `{entry['file']}` | {entry['bytes']} | {entry['kind']} | `{entry['path']}` | {why} |")

    # Notes are generated from the selection so they cannot describe a superseded
    # release. Each row carries the parser verdict that put it in the bundle.
    by_kind = collections.defaultdict(list)
    for entry in selection["entries"]:
        by_kind[entry["kind"]].append(entry)
    lines.append("")
    lines.append("## Why these resources")
    lines.append("")
    for kind, entries in sorted(by_kind.items()):
        lines.append(f"**{kind}** — {len(entries)} sample(s) covering {sum(e['count'] for e in entries)} failures")
        for entry in entries:
            lines.append(f"- `{entry['file']}`: {entry['why']} (family size {entry['count']})")
        lines.append("")

    zero = collections.Counter(entry["message"] for entry in unread)
    lines += [
        "",
        "## The 119 unread archives",
        "",
        "All 119 are zero-byte files shipped in the client. They are not corrupt and not a parser",
        "failure: the directory-table reader reports `Truncated/out-of-range data` because there is",
        "no header to read. Classification: `zero-length placeholder archive`.",
        "",
        f"Error messages observed: " + ", ".join(f"`{m}` x {n}" for m, n in zero.most_common()),
        "",
        "<details><summary>Full list</summary>",
        "",
        "| Archive | Size | Error |",
        "|---|---:|---|",
    ]
    for entry in unread:
        lines.append(f"| `{entry['archive']}` | 0 | {entry['message']} |")
    lines += ["", "</details>", ""]

    path = os.path.join(bundle, "README.md")
    with open(path, "w", encoding="utf-8") as handle:
        handle.write("\n".join(lines))
    print(f"wrote {path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
