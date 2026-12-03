# UnityMT 0.4.15 — full-client validation

Measurement of the current package against the complete installed Dragon's Dogma Online
Season 3 PC client, with the 0.4.7 baseline and the 0.4.12 mid-point preserved for comparison.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.15 |
| Integrated at | 0.4.15 unpacked over 0.4.14, batch facade and Unity 6 TreeView compatibility re-applied |
| Baselines | `ValidationReport-0.4.7.md`, `ValidationReport-0.4.12.md`, `ValidationReport-0.4.14.md` |
| Client | `M:\Windows Games\Dragon's Dogma Online`, Season 3 PC |
| Unity | 6000.0.67f1, isolated project `Validation~/Project` |
| Harness | `Validation~/Harness`, net8.0, compiles `Editor/Formats/*.cs` unchanged |
| Corpus audit | 218.0 s, 33,698 archives, 34.81 GB, 408,478 resources |
| Stage audit | 168.7 s, 1,113 stage definitions |
| Unity batch | 33.7 s for 6 stages |

## 0. Verdict

1. The three defect families identified in the 0.4.7 baseline are closed for practical purposes.
   STI acceptance went 330 → 1,110 of 1,113. Static MOD acceptance went 9,526 → 17,243 and the
   NaN-UV rejections from 7,893 → 176. Texture acceptance went 67,970 → 74,078 and refusals from
   6,120 → 12.
2. Stage coverage followed: parsed definitions 332 → 1,110, complete architecture closures
   282 → 426, complete furnishing closures 29 → 101.
3. Mysree Forest region 05, White Deer Inn, Black Grape Inn and the draw-mode cases import
   identically to the 0.4.12 run. No regression was introduced by 0.4.13 or 0.4.14 on the six
   measured stages.
4. 0.4.13 shipped an editor compile error on Unity 6. Fixed locally and reported below.
5. What remains is small, specific and mostly outside the declared scope: outdoor cell layouts,
   skeletal models, and four container families.

## 1. What changed, verified by measurement

| Release | Change measured here |
|---|---|
| 0.4.10 | STI empty-navigation variant accepted (607 definitions recovered). Draw mode 7 no longer hides `ScrBaseModel`. MOD diagnostics report the raw UV word. |
| 0.4.11 | Sound dependency assets. No geometry change. |
| 0.4.12 | Spatial sound, XFS schema preview, ZON and SAR importers. No geometry change. |
| 0.4.13 | Source-tree inspection for XFS/ZON/SDL/LOT. No geometry change. Shipped a Unity 6 compile error. |
| 0.4.14 | Layout-hash-driven MOD vertex offsets, optional STI typed pairs with occluder support, TEX formats `0x13`/`0x28`/`0x2b`/`0x0e` and cubemap face chains. |
| 0.4.15 | Source-inspection decoders for EAN/EFL/EFS/epv/wep/WSI/LMT/SWM/COL/RBD plus NAV and OMPP trees. MRL import failures now become unsupported assets instead of aborting the import. |

Parser identity was checked by file hash between every revision used for measurement, so each
number below belongs to the revision that produced it. Between 0.4.14 and 0.4.15 only `Arc.cs`
(extension dispatch) and the new `OtherResources.cs` differ, so every corpus and stage figure
below is unchanged from the 0.4.14 measurement and was re-verified against the same sources.

## 2. Corpus coverage

| Measure | 0.4.7 | 0.4.14 |
|---|---:|---:|
| Archives audited | 33,698 / 33,817 | 33,698 / 33,817 |
| Bytes read | 34,811,125,400 | 34,811,125,400 |
| Payload bytes decompressed | 43,161,012,558 | 48,835,858,961 |
| Resources audited | 199,735 | 408,478 |
| Environment failures | 119 | 119 |

The 119 are zero-byte placeholder archives. Not corruption.

## 3. Format results

| Format | Total | ok | unsupported | fail | 0.4.7 ok |
|---|---:|---:|---:|---:|---:|
| STI | 1,113 | **1,110** | 0 | 3 | 330 |
| SJA | 36 | 4 | 0 | 32 | 4 |
| MOD | 22,343 | **17,243** | 4,924 | 176 | 9,526 |
| MRL | 22,437 | 22,320 | 0 | 117 | 22,320 |
| TEX | 74,090 | **74,078** | 12 | 0 | 67,970 |
| SBC | 8,714 | 8,536 | 0 | 178 | 8,536 |
| SDL | 6,104 | 6,104 | 0 | 0 | 6,104 |
| LOT | 61,659 | 11,501 | 50,158 | 0 | 11,501 |
| PLT | 102 | 102 | 0 | 0 | 102 |
| GRS | 379 | 379 | 0 | 0 | 379 |
| OMPP | 2,639 | 2,639 | 0 | 0 | 2,639 |
| WAVE | 190,108 | 190,034 | 74 | 0 | – |
| XFS | 10,246 | 9,087 | 183 | 976 | – |
| ZON | 7,035 | 7,035 | 0 | 0 | – |
| SAR | 1,354 | 1,088 | 266 | 0 | – |

### 3.1 STI — 3 failures remain

The fixed-prefix reader now treats typed pairs as optional and recognises the occluder pair.
All three remaining failures are one family: `STI expected rStartPos after occluder` on
`scr/st0160/etc/st0160` (182 B). That stage definition simply ends without the `rStartPos`
marker the 0.4.14 reader requires.

### 3.2 MOD — 176 failures remain

| Family | Count | Note |
|---|---:|---|
| Non-finite UV in a known layout | 74 | one effect model, `m_cm07_01` |
| Unknown layout hash `0x5E7F202C` | 48 | `obj/om`, `scr/rm`, `scr/rm133` |
| Other unknown layout hashes | 54 | smaller groups across `obj/om` and `scr` |
| Skeletal (bones > 0) | 4,924 | out of scope by design |

The layout-hash change moved 7,717 models from rejected to accepted. The residual is no longer
an offset bug: it is one layout the table does not list, plus a model whose declared layout still
puts a NaN in the UV channel.

### 3.3 TEX — 12 failures remain

`0x0a` (6, 2 MB Japanese fonts), `0x27` (3), `0x16` (2), `0x25` (1). Cubemaps now import:
1,108 were refused at baseline and are accepted through the face-chain reader.

### 3.4 Containers added in 0.4.12/0.4.13

| Family | Count | Representative |
|---|---:|---|
| XFS partial: unknown property type 8 | 613 | `quest/20055007/q20055007_st0584` |
| XFS partial: non-UTF-8 string values | 97 | - |
| XFS partial: unresolved component semantics | 26 | - |
| XFS partial: other tags | 166 | - |
| XFS schema: non-UTF-8 field names | 183 | `obj/em/em010230/params/em_010230_00` |
| XFS partial: unknown types 19 and 7 | 72 | `scr/lb/lb010/etc/st210` |
| SAR: arithmetic overflow on parse | 266 | `sound/etc/pd001/pd001_m35` (308 B) |

ZON parses completely (7,035 of 7,035). XFS is 88.7% fully decoded; the remainder stops at
property types the decoder does not implement, and reports opaque nodes rather than guessing.
The SAR overflow is a genuine arithmetic defect in a 308-byte record.

### 3.5 Unchanged families

SBC 178 (175 bounds, 3 face normals), MRL 117 (107 texture index, 10 duplicate hash),
SJA 32 (30 tail, 2 cell region), LOT 50,158 outdoor cell layouts, WAVE 74 non-mono/ADPCM.

## 4. Stage dependency audit

| Measure | 0.4.7 | 0.4.14 |
|---|---:|---:|
| Definitions parsed | 332 | **1,110** (1,108 STI, 2 SJA) |
| Definitions unparsed | 781 | **3** |
| Architecture closure complete | 282 | **426** |
| Furnishing closure complete | 29 | **101** |
| Both complete | 12 | 19 |
| Props complete, architecture not | 17 | 82 |
| Render models declared / parsed | 3,212 / 3,147 | 7,656 / 7,532 |
| Placements declared / resolved | 35,025 / 32,650 | 102,983 / 87,982 |
| Placements citing a rejected model | 0 | 462 |

With definitions no longer the bottleneck, the audit now measures the real stage set. The 82
stages with complete furnishings and incomplete architecture are the 124 rejected render models
spread across them, plus stages whose render scheduler is absent from the extracted subset.

## 5. Unity integration validation (0.4.15)

| Stage | Active/total renderers | Vertices | Props populated | Trees | Grass | Collision verts | Lights | Reimport |
|---|---|---|---|---|---|---|---|---|
| st0100 region 05 | 79/79 | 79,164 | n/a | 5,300 | 767 chunks, 239,100 verts | 29,749 | 34 | stable |
| st0322 White Deer Inn | 105/107 | 54,148 | 95/100 | – | – | 13,956 | 14 | stable |
| st0620 | 122/122 | 82,901 | 13/17 | – | – | 9,611 | 0 | stable |
| st0623 | 122/122 | 82,901 | 0/1 | – | – | 9,611 | 0 | stable |
| st0330 Black Grape Inn | 98/100 | 88,971 | 86/96 | – | – | 17,540 | 0 | stable |
| st4261 | 400/400 | 281,927 | 474/484 | – | – | 19,160 | 47 | stable |

Identical to the 0.4.12 and 0.4.14 runs on every metric. Zero non-finite vertices, normals or UVs. Material
remaps survived two forced reimports. The two inactive renderers at `st0322` and `st0330` are the
draw-mode-7 secondary models, by design.

## 6. Remaining work, prioritised

| Priority | Defect | Scope | Representative |
|---|---|---|---|
| P1 | MOD unknown layout hash `0x5E7F202C` | 48 models, 462 placements | `scr/rm/rm133/model/rm133_50_md22` |
| P2 | MOD NaN UV inside a known layout | 74 models, one effect model dominant | `effect/mod/cm/m_cm07_01/m_cm07_01_01` |
| P3 | STI `rStartPos` terminator required | 3 definitions | `scr/st0160/etc/st0160` (182 B) |
| P4 | SAR arithmetic overflow | 266 records | `sound/etc/pd001/pd001_m35` (308 B) |
| P5 | XFS unknown property types | 687 resources | `quest/20055007/q20055007_st0584` |
| P6 | SBC exact bounds equality | 175 meshes | `scr/sfd/sfd002/collision/sfd002_03_eg063` |
| P7 | MRL texture index and duplicate hash | 117 libraries | `obj/om/om524032/model/om524032` |
| P8 | SJA tail and cell region | 32 joints | `scr/st0103/etc/st0103` |
| P9 | TEX `0x0a`, `0x27`, `0x16`, `0x25` | 12 textures | `etc/browser/fontjpn00_NOMIP` |
| — | LOT outdoor cell layouts, skeletal MOD | 50,158 / 4,924 | declared out of scope |

## 7. Research bundle

`Validation~/Research-0.4.14/unitymt-research-0.4.14.zip` (782 KB, 16 resources). Selected by
`Validation~/Tools/select_from_failures.py` from the normalised failure families, largest family
first, one or two samples per kind, packed with SHA-256, source archive, path, type and parser
verdict.

Contents: LOT cell layout, skeletal MOD, the two MOD families, both MRL families, both SBC
families, both SJA families, the STI family, TEX `0x0a` and `0x27`, the WAVE stereo family, and
two XFS families. The 119 unread archives are all zero-byte placeholders and are listed by class
in `validation-failures.json`.

## 8. 0.4.13 compile defect, fixed here

0.4.13's `SourceDataInspector` calls `TreeView.ExpandItem(int)`. Unity 6 changed that method to
`ExpandItem(int,bool,bool)` on a different assembly, and the local `NodeTree` base type does not
bind the UI Elements extension. The package therefore failed to compile in Unity 6.0.67f1 and the
whole editor assembly was unavailable.

Fix: `Editor/Tools/TreeViewCompat.cs` resolves the method at run time and
`SourceDataInspector` calls it. Committed separately as `df7ff32`, with a headless import as
verification. No inspector behaviour changed. 0.4.14 reverted that file, so
`Validation~/Tools/integrate_package.py` now re-applies both this patch and the batch facade
whenever a new upstream zip is integrated.

## 9. Repository hygiene

No game payloads were ever committed. The audit JSONL, per-run summaries, stage tables, bundle
selection files and build outputs were removed from version control and are ignored. JSON
reports remain in the working tree as deliverables but are not tracked, because they enumerate
resource paths. Tracked content is the package, the harness sources and the Markdown report.

## 10. Limits

- No rendered image was inspected. Orientation, grass appearance, billboard facing and tree LOD
  remain visually unconfirmed.
- Stage category labels are not asserted beyond the inn name table. Dungeon and town labels are
  not inferred.
- The stage graph measures definitions parsed from the main archive and does not assemble cell
  LOTs, so outdoor placement counts are not comparable with indoor ones.
- One 0.4.10 corpus run omitted a single archive with no error recorded; the 0.4.11, 0.4.12,
  0.4.13 and 0.4.14 runs reproduce the 0.4.7 per-archive set exactly.
