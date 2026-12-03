# UnityMT 0.4.12 — full-client validation (supersedes the 0.4.7 baseline)

Measurement of the current package against the complete installed Dragon's Dogma Online
Season 3 PC client. The 0.4.7 report is preserved as `ValidationReport-0.4.7.md` and its JSON
under the `-0.4.7` suffix. This document reports the new results separately.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.12 |
| Integrated at | `ec3b63b` (0.4.12 unpacked over the working package, batch facade re-applied) |
| Baseline for comparison | 0.4.7 at `21a6e98` (`ValidationReport-0.4.7.md`) |
| Client | `M:\Windows Games\Dragon's Dogma Online`, Season 3 PC |
| Unity | 6000.0.67f1, isolated project `Validation~/Project` |
| Harness | `Validation~/Harness`, net8.0, compiles `Editor/Formats/*.cs` unchanged |
| Corpus audit | 267.6 s, 33,698 archives, 34.81 GB |
| Stage audit | 122.4 s (1,113 stages) |
| Unity batch | 39.8 s for 6 stages |

Geometry parser sources are byte-identical between 0.4.11 and 0.4.12, and the 0.4.12 diff
touches only sound, XFS and ZON dispatch. The corpus numbers below were measured on 0.4.11 and
apply to 0.4.12 unchanged. Unity numbers were produced by the 0.4.12 package.

## 0. Verdict

1. The stage definition reader is substantially fixed. STI acceptance went from 330 to 937,
   recovering 607 definitions, and `st0100` (Lestania) now parses.
2. The draw-mode policy is fixed for the reported case. `st0620` and `st0623` went from 12 of
   122 active renderers to 122 of 122.
3. Mysree Forest, region 05, imports end to end for the first time in this validation: 79 of 79
   architecture renderers, 5,300 tree renderers, 767 grass chunks with 239,100 vertices, six
   collision meshes, 34 lights, stable on forced reimport.
4. The remaining STI failures are one root cause, not 176 causes: the absent filter pair shifts
   every later field. Three symptoms, 176 definitions.
5. The MOD UV rejection is unchanged at 7,893 resources. The new diagnostic shows the offending
   halves are NaN sentinels (`0x7F7F` 5,292, `0xFF71` 1,927), which is a format ambiguity, not
   random corruption.
6. Texture coverage is unchanged. Four format entries and cubemap faces would recover about
   5,100 of 6,120 refused textures.
7. Audio is new and healthy: 190,034 of 190,108 WAVE resources decode as mono MS ADPCM.

## 1. Method

Unchanged from the baseline. Every audited resource is classified before its parser runs:
`ok` when accepted with invariants held, `unsupported` when the variant is outside the
documented scope, `fail` when the resource claims a supported layout and is rejected.

Two harness defects found during this pass are fixed and disclosed:

- `Flush()` was called outside the JSONL writer lock, tearing 6 of 385,127 records in one run.
  Fixed, and the authoritative audit was re-run clean.
- The stage audit measured the STI path for a stage that also has an SJA. The importer prefers
  the SJA, so the audit now does too. `st0100` is measured through its 24 regions.

One run artefact, disclosed rather than hidden: the 0.4.10 corpus audit omitted one archive
(`rom/EM/EM075130.arc`, 60 records) that both the 0.4.7 and 0.4.11 runs contain. No archive
failure was recorded for it. The 0.4.11 and 0.4.12 runs reproduce the 0.4.7 per-archive set
exactly, so the 0.4.11 measurement is used and the cause of the single miss is not claimed.

## 2. Corpus coverage

| Measure | 0.4.7 baseline | 0.4.12 |
|---|---:|---:|
| Archives audited | 33,698 / 33,817 | 33,698 / 33,817 |
| Bytes read | 34,811,125,400 | 34,811,125,400 |
| Payload bytes decompressed | 43,161,012,558 | 48,719,488,290 (audio added) |
| Resources audited | 199,735 | 389,843 |
| Failures attributable to the environment | 119 | 119 |

The 119 are zero-byte placeholder archives. Not corrupt, not a parser fault.

## 3. Format results

| Format | Total | ok | unsupported | fail | Change vs 0.4.7 |
|---|---:|---:|---:|---:|---|
| STI | 1,113 | 937 | 0 | 176 | **+607 ok, -607 fail** |
| SJA | 36 | 4 | 0 | 32 | unchanged |
| MOD | 22,343 | 9,526 | 4,924 | 7,893 | unchanged |
| MRL | 22,437 | 22,320 | 0 | 117 | unchanged |
| TEX | 74,090 | 67,970 | 6,120 | 0 | unchanged |
| SBC | 8,714 | 8,536 | 0 | 178 | unchanged |
| SDL | 6,104 | 6,104 | 0 | 0 | unchanged |
| LOT | 61,659 | 11,501 | 50,158 | 0 | unchanged |
| PLT | 102 | 102 | 0 | 0 | unchanged |
| GRS | 379 | 379 | 0 | 0 | unchanged |
| OMPP | 2,639 | 2,639 | 0 | 0 | unchanged |
| WAVE | 190,108 | 190,034 | 74 | 0 | new in 0.4.9 |

### 3.1 STI — the fix and what remains

0.4.10 accepts a definition whose navigation slot is empty and immediately followed by
`rStartPos`. That recovered 607 definitions, including `st0100`. Verified directly: the same
resource that failed with `STI nav layout` in the baseline now parses.

The 176 remaining failures are one cause. Two typed pairs are optional, and the reader always
consumes a value after a type, so a record that omits a pair desynchronises:

| Symptom | Count | Smallest representative |
|---|---:|---|
| `STI filter layout` | 140 | `scr/st4723/etc/st4723` (554 B) |
| `STI nav type unsupported: <resource path>` | 30 | `scr/st4711/etc/st4711` (507 B) |
| `STI nav type unsupported: rOccluderEx` | 6 | `scr/st4821/etc/st4821` (406 B) |

In the second group the navigation type slot holds a navigation *path*, which is the same
one-field shift one pair later. A reader that treats an absent pair as one empty field rather
than two fields would close all three groups.

### 3.2 MOD — unchanged, now diagnosable

7,893 static models are rejected by a non-finite UV half-float. 0.4.10 now reports group,
vertex, channel, declaration, stride, file offset and the raw word. The raw words are sentinels:

| Raw half | Count | Interpretation |
|---|---:|---|
| `0x7F7F` | 5,292 | quiet NaN |
| `0xFF71` | 1,927 | NaN with sign |
| `0xFF6D`, `0xFF15`, `0xFFAA`, `0xFC00`, `0x7C00`, others | 674 | NaN and Inf patterns |

Declaration `0x03` with stride 24 accounts for 7,819 of the rejections, stride 28 for 74.
133 are non-effect models used by stage renderers, including `scr/fd/model/ma/*`.

The declaration accepts the bytes, so the reader cannot distinguish a sentinel from a real UV.
The repair requires a per-declaration decision, which is why the release does not clamp. A
clamp would convert the sentinel into a coordinate and hide the ambiguity.

### 3.3 TEX, SBC, MRL, LOT, SJA — unchanged

TEX remains 6,120 refused: `0x13` 4,391, cubemap faces 1,108, `0x28` 312, `0x2b` 266, `0x0e` 31,
plus 12 undetermined. All 1,108 cubemaps are declared `0x14`, so the client offers no second
cubemap compression to compare. Block layouts inferred from payload size are recorded in the
bundle notes and are not treated as decoder decisions. In particular `0x2b` is 16 bytes per
block, which fits BC2 or BC3 and does not separate them.

SBC 178 (175 bounds, 3 face normals), MRL 117 (107 texture index, 10 duplicate hash),
LOT 50,158 outdoor cell layouts, SJA 32 rejected tails: all identical to the baseline.

### 3.4 WAVE — new

190,034 resources decode, 74 are refused as non-mono or non-ADPCM. No failures inside the
supported subset.

## 4. Stage dependency audit

| Measure | 0.4.7 baseline | 0.4.12 |
|---|---:|---:|
| Stage definitions | 1,113 | 1,113 |
| Definitions parsed | 332 (328 STI, 4 SJA) | **937** (935 STI, 2 SJA) |
| Definitions still rejected | 781 | **176** |
| Architecture closure complete | 282 | 282 |
| Furnishing closure complete | 29 | 97 |
| Both complete | 12 | 12 |
| Props complete, architecture not | 17 | 85 |
| Architecture complete, props not | 270 | 270 |
| Render models declared / parsed | 3,212 / 3,147 | 3,388 / 3,305 |
| Placements declared / resolved | 35,025 / 32,650 | 67,747 / 59,985 |

The 607 recovered definitions are concentrated in stages that previously could not be opened at
all. Furnishing closure nearly quadrupled because layouts are discovered per stage and 607 more
stages now reach that code. Architecture closure did not move because it requires every declared
render model to parse, and the 83 rejected render models are spread across these stages.

**st0100 (Lestania, 24 regions).** The stage now resolves completely at source level: 88 model
references across all regions of which 79 parse, 59 of 59 collision references parse, 15,854 tree
anchors resolve to 361 tree models, and 5 distinct grass resources parse. The 9 rejected models
are `scr/fd/model/ma/*` and `ja*`, which belong to regions other than 05. Region 05's own
scheduler `scr/fd/sdl/ma005_m00` declares 7 models and 8 grass references across 361 tracks and 16
objects; all 7 models imported, confirmed by zero `Unity model unavailable` lines and 79 active
mesh groups in the prefab.

**Stages with complete furnishing and incomplete architecture (85).** Each is one or two rejected
render models in an otherwise working stage. They are the visible remainder of P2, and the bundle
carries representatives so the family can be reproduced without the corpus.

**Stages with no parsed definition (176).** All of them are the STI filter-pair family described
in 3.1. No stage is unparsed for another reason.

## 5. Unity integration validation (0.4.12)

| Stage | Active/total renderers | Meshes | Vertices | Triangles | Props populated | Trees | Grass | Collision verts | Lights | Reimport |
|---|---|---|---|---|---|---|---|---|---|---|
| st0100 region 05 | 79/79 | 79 | 79,164 | 62,050 | n/a (outdoor) | 5,300 | 767 chunks, 239,100 verts | 29,749 (6 meshes) | 34 | stable |
| st0322 White Deer Inn | 105/107 | 107 | 54,148 | 38,660 | 95/100 | 0 | 0 | 13,956 | 14 | stable |
| st0620 | 122/122 | 122 | 82,901 | 56,659 | 13/17 | 0 | 0 | 9,611 | 0 | stable |
| st0623 | 122/122 | 122 | 82,901 | 56,659 | 0/1 | 0 | 0 | 9,611 | 0 | stable |
| st0330 Black Grape Inn | 98/100 | 100 | 88,971 | 68,150 | 86/96 | 0 | 0 | 17,540 | 0 | stable |
| st4261 | 400/400 | 400 | 281,927 | 250,145 | 474/484 | 0 | 0 | 19,160 | 47 | stable |

What is established by measurement:

- **Mysree works.** 79 architecture renderers active with zero non-finite vertices, normals or
  UVs. Grass is 767 chunk meshes at exactly four vertices per anchor, which matches 59,775
  quads. Trees are 5,300 renderers over 1,096 placements. Six collision meshes at 29,749
  vertices. 34 lights. Forced reimport reproduced 79 renderers and 79,164 vertices exactly.
- **The draw-mode fix holds.** `st0620` and `st0623` previously exposed 12 active renderers of
  122 because `ScrBaseModel` carried mode 7. Both now report 122 of 122, and the previously
  hidden subtree is the 110-group `rm002_02_md00`.
- **The inns are unchanged.** `st0322` keeps its two intentional inactive renderers (the
  draw-mode-7 secondary model `rm000_00_md01`), 95 of 100 anchors populated, 14 lights.
- **Material remaps survive** two forced reimports and the library resolves the external asset.
  The probe restored the importer and deleted its own material.
- **Prop parity holds** between source resolution and Unity population: 95/100, 86/96,
  474/484, 13/17.

Not established: no rendered image was inspected, so grass orientation, billboard facing and
tree LOD selection remain visually unconfirmed. Tree LOD preview was left at the default all
groups setting.

## 6. Remaining defects, prioritised

| Priority | Defect | Scope | Representative | Bundle file |
|---|---|---|---|---|
| P1 | STI absent filter pair shifts every later field | 176 definitions | `scr/st4723/etc/st4723` (554 B) | `sti/st4723/st4723.sti` |
| P2 | MOD UV decode rejects NaN sentinel channels | 7,893 models, 65 render models across 39 stages | `scr/rm/rm107/model/rm107_00_w02` | `mod-non-effect/*` |
| P3 | TEX format table and cubemap faces | 6,120 textures | `obj/np/np410015/model/np410015_CMM` (76 B) | `tex/*` |
| P4 | SJA tail and region layout hardcoded | 32 stage joints | `scr/st0103/etc/st0103` (4,535 B) | not included |
| P5 | SBC exact bounds equality | 175 collision meshes | `scr/sfd/sfd002/collision/sfd002_03_eg063` (638 B) | not included |
| P6 | MRL texture index and duplicate hash | 117 libraries | see `audit-all.jsonl` | not included |
| P7 | LOT outdoor cell layouts | 50,158 resources, documented scope | n/a | not included |

## 7. Research bundle

`Validation~/Research-0.4.12/unitymt-research-0.4.12.zip` (115 KB, 26 resources plus manifest and
README). Reproducible from `Validation~/Tools/select_bundle.py` against the clean audit, packed
by `UnityMT.Validation pack`, which records SHA-256, source archive, path, type and parser verdict
for every file.

Contents: four STI definitions covering the reference and all three remaining symptoms; five
rejected non-effect MODs spanning strides 20, 24, 28, 32 and declarations `0x03` and `0x43`, each
with its MRL where one exists; three rejected effect MODs including a `0x43` case; texture
samples for `0x13`, `0x28`, `0x2b` and `0x0e`; two cubemaps of different dimensions (16x16 and
32x32, both `0x14`); and the classification of all 119 unread archives.

## 8. Reproduction

```powershell
dotnet build Validation~/Harness/Validation.csproj -c Release
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit  --root "<install>" --section all --out Validation~/Results-0.4.12
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe stages --root "<install>" --out Validation~/Results-0.4.12
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0100,st0322,st0620,st0623,st0330,st4261 -Region 5 -Grass
python Validation~/Tools/select_bundle.py Validation~/Results-0.4.11-clean/audit-all.jsonl Validation~/Results-0.4.11-clean/modsurvey-fail.jsonl Validation~/Research-0.4.12/selection.json
```

## 9. Limits

- Stage category labels are not asserted. Only the 11 inns in the browser name table carry
  human names here. Dungeon and town labels are not inferred from stage IDs.
- The stage graph measures definitions parsed from the main archive. It does not assemble cell
  LOTs, so outdoor placement counts are not comparable with indoor ones.
- Tree LOD preview modes, grass shader appearance and wind are not exercised.
- The 0.4.10 corpus run's single missing archive is disclosed and unexplained. The 0.4.11 and
  0.4.12 runs are the authoritative measurements.
