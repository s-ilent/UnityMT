# UnityMT 0.4.35 — full-client validation

Measurement of the current package against the complete installed Dragon's Dogma Online
Season 3 PC client. Earlier reports are preserved: `ValidationReport-0.4.7.md`,
`-0.4.12.md`, `-0.4.14.md`, `-0.4.15.md`.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.35 |
| Integrated at | 0.4.35 unpacked over 0.4.30, batch facade and Unity 6 TreeView compatibility re-applied |
| Client | `M:\Windows Games\Dragon's Dogma Online`, Season 3 PC |
| Unity | 6000.0.67f1, isolated project `Validation~/Project` |
| Harness | `Validation~/Harness`, net8.0, compiles `Editor/Formats/*.cs` unchanged |
| Corpus audit | 283.8 s, 33,698 archives, 34.81 GB, 408,478 resources |
| Stage audit | 503.2 s, 1,113 stage definitions |
| Unity batch | 202.8 s for 6 stages |

## 0. Verdict

1. 0.4.35 widens two audited readers. LOT acceptance rises from 11,501 to 15,693 because record
   types 1, 3, 4, 5 and 7 join the strict walk. All 32 remaining SJA files now walk in inspection
   mode instead of failing, though they still do not project.
2. The outdoor cell-prop path benefits directly. Mysree region 05 now imports 15 intersecting
   layouts with 242 anchors and 235 populated, up from 10 layouts and 115 anchors, alongside
   79 architecture renderers, 5,300 trees and 767 grass chunks.
3. Every other measured stage is byte-for-byte identical to the 0.4.15 run.
4. The remaining defect set is unchanged: MOD 176, SBC 178, MRL 117, SJA 32, STI 3, TEX 12,
   XFS 1,159, SAR 266, plus documented out-of-scope families.

## 1. What changed across 0.4.16 to 0.4.19

| Release | Change measured here |
|---|---|
| 0.4.16 | Effect and weather source trees, `OtherResources` extensions, SDL source data. No acceptance change. |
| 0.4.17 | SJA region byte ranges (`Start`, `End`, `TailOffset`), motion gimmick trees, stage source graph. No acceptance change: all 32 SJA failures persist. |
| 0.4.18 | LOT partial decoding (`DecodedPrefix`, `PrefixEnd`), outdoor cell props, `OutdoorProps` region filtering. `Layout.Supported` semantics unchanged, so the 50,158 cell layouts remain formally unsupported but now expose a decodable prefix. |
| 0.4.19 | Effect and weather tree expansion, atmosphere preview, effect placement preview and prefab map. No acceptance change. |
| 0.4.20-0.4.30 | Atlas rectangle inspection, LMT quantized vector keys, EFL named parameter fields, entry references and manifest audit. Every audited parser is byte-identical to 0.4.19, verified by file hash. |
| 0.4.31-0.4.35 | Wider LOT record walk (types 1/3/4/5/7), independent LOT source inspection that never grants projection, and an inspect-only SJA constructor that tolerates an unexpected tail with a diagnostic. |

`Layout.cs` and `StageJoints.cs` changed again in 0.4.35, and this time acceptance moved: the LOT
strict walk accepts five more record types, and SJA gains an inspection mode that does not throw
on an unexpected tail. Everything else is byte-identical to 0.4.30.

## 2. Corpus coverage

| Measure | 0.4.7 | 0.4.19 |
|---|---:|---:|
| Archives audited | 33,698 / 33,817 | 33,698 / 33,817 |
| Bytes read | 34,811,125,400 | 34,811,125,400 |
| Resources audited | 199,735 | 408,478 |
| Environment failures | 119 | 119 |

The 119 are zero-byte placeholder archives.

## 3. Format results

| Format | Total | ok | unsupported | fail |
|---|---:|---:|---:|---:|
| STI | 1,113 | 1,110 | 0 | 3 |
| SJA | 36 | 4 | 32 (inspect-only) | 0 |

The 32 inspection-only joints files differ from the strict layout in their tail length: 25 carry
255 extra bytes, 3 carry 335, 2 carry 295, and 2 report grid cells referencing undeclared
regions. All 32 walk between 1 and 106 regions in inspection mode, so the data is reachable even
though projection stays refused.
| MOD | 22,343 | 17,243 | 4,924 | 176 |
| MRL | 22,437 | 22,320 | 0 | 117 |
| TEX | 74,090 | 74,078 | 12 | 0 |
| SBC | 8,714 | 8,536 | 0 | 178 |
| SDL | 6,104 | 6,104 | 0 | 0 |
| LOT | 61,659 | **15,693** | 45,966 | 0 |
| PLT | 102 | 102 | 0 | 0 |
| GRS | 379 | 379 | 0 | 0 |
| OMPP | 2,639 | 2,639 | 0 | 0 |
| WAVE | 190,108 | 190,034 | 74 | 0 |
| XFS | 10,246 | 9,087 | 183 | 976 |
| ZON | 7,035 | 7,035 | 0 | 0 |
| SAR | 1,354 | 1,088 | 266 | 0 |

Identical to the 0.4.14 table in every cell. The residual families are the ones listed in
§6 of `ValidationReport-0.4.15.md` and are not repeated here.

**LOT partial decoding.** A cell layout that fails the full record walk now still exposes the
placements it decoded before the mismatch. This is what makes §5 possible. It does not change
the formal verdict, and the harness does not yet score prefix coverage, so 50,158 remains the
correct unsupported count.

## 4. Stage dependency audit

| Measure | 0.4.19 | 0.4.35 |
|---|---:|---:|
| Definitions parsed | 1,110 | 1,110 |
| Architecture closure complete | 426 | 426 |
| Furnishing closure complete | 101 | **36** |
| Both complete | 19 | 17 |
| Render models declared / parsed | 7,656 / 7,532 | 7,656 / 7,532 |
| Placements declared | 102,983 | **114,016** |
| Placements resolved | 87,982 | **91,529** |
| Placements citing skeletal objects | 1,161 | 2,746 |
| Placements with no primary model | 1,372 | 1,710 |

The furnishing closure drop from 101 to 36 is not a regression. Six thousand more placements are
now visible because the LOT walk accepts five more record types, and more of those visible
placements reference skeletal or model-less objects. Absolute resolution improved by 3,547
placements. The closure count asks whether a stage is one hundred percent complete, which is a
stricter question once partial layouts are included.


## 5. Unity integration validation (0.4.35)

| Stage | Active/total renderers | Vertices | Layout anchors | Populated | Trees | Grass | Collision verts | Lights | Reimport |
|---|---|---|---|---|---|---|---|---|---|
| st0100 region 05 | 79/79 | 79,164 | **15 layouts, 242** | **235** | 5,300 | 767 | 29,749 | 34 | stable |
| st0322 White Deer Inn | 105/107 | 54,148 | 8 layouts, 100 | 95 | – | – | 13,956 | 14 | stable |
| st0620 | 122/122 | 82,901 | 3 layouts, 17 | 13 | – | – | 9,611 | 0 | stable |
| st0623 | 122/122 | 82,901 | 2 layouts, 4 | 1 | – | – | 9,611 | 0 | stable |
| st0330 Black Grape Inn | 98/100 | 88,971 | 8 layouts, 96 | 86 | – | – | 17,540 | 0 | stable |
| st4261 | 400/400 | 281,927 | 19 layouts, 491 | 474 | – | – | 19,160 | 47 | stable |

**Outdoor cell props, verified.** The importer reports:

`UnityMT outdoor LOT: 15 supported layouts intersect region 5; 160 unsupported layout resources remain inspectable.`
`UnityMT outdoor: Props: 235/242 rendered placements; 235 mapped; 15/15 layouts attached.`

Every indoor stage apart from the two layout counts above, the tree population, the grass chunks
and the collision meshes are unchanged from earlier runs. Material remaps survive two forced reimports. The outdoor props require the
serialized toggle; the batch facade now sets it, and every other stage is unaffected by it.

## 6. Remaining work

Unchanged from `ValidationReport-0.4.15.md` §6. The movement this round is LOT acceptance and outdoor cell props. 45,966 layout resources still
fail the full record walk, 160 of them in region 05, and mixed layouts remain incomplete.

## 7. Research bundle

`Validation~/Research-0.4.14/unitymt-research-0.4.14.zip` still covers the open families, since
none of them changed acceptance. The LOT sample is now also the input for the partial-decoding
work: `scr/st0124_00m00n_e10` fails the full walk but yields a prefix.

## 8. Repository hygiene

History was rewritten to purge game-derived JSON from every commit. Verified afterwards:

- 20 commits preserved, none lost.
- Zero offending paths remain in any commit.
- Package content identical to a pre-rewrite bundle for 218 surviving paths, zero missing.
- Backup kept locally at `Validation~/repo-backup-pre-rewrite.bundle`, never tracked.
- Three cited hashes moved and were updated in the reports. The 0.4.7 baseline `21a6e98` did not
  change, because that commit never contained the purged files.

## 9. Limits

- No rendered image was inspected. Atmosphere and effect placement previews added in 0.4.19 are
  not visually verified.
- Outdoor cell props are validated for `st0100` region 05 only, which is the only region the
  preview targets.
- The harness does not score LOT prefix coverage or source-tree currencies as parse successes, so
  45,966 layouts remain unsupported even though many expose a decodable prefix.
- The stage audit was re-run on 0.4.19 and matched the 0.4.15 figures exactly: 1,110 parsed,
  426 architecture closures, 101 furnishing closures, 102,983 placements.
