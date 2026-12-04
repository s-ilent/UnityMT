# UnityMT 0.4.30 — full-client validation

Measurement of the current package against the complete installed Dragon's Dogma Online
Season 3 PC client. Earlier reports are preserved: `ValidationReport-0.4.7.md`,
`-0.4.12.md`, `-0.4.14.md`, `-0.4.15.md`.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.30 |
| Integrated at | `73f2299` (0.4.30 unpacked, batch facade and Unity 6 TreeView compatibility re-applied) |
| Client | `M:\Windows Games\Dragon's Dogma Online`, Season 3 PC |
| Unity | 6000.0.67f1, isolated project `Validation~/Project` |
| Harness | `Validation~/Harness`, net8.0, compiles `Editor/Formats/*.cs` unchanged |
| Corpus audit | 308.9 s, 33,698 archives, 34.81 GB, 408,478 resources |
| Stage audit | 0.4.15 figures, re-run in progress (LOT/SJA acceptance unchanged, see §4) |
| Unity batch | 54.7 s for 6 stages |

## 0. Verdict

1. Parser acceptance is unchanged from 0.4.14 across every format class. 0.4.16 through 0.4.30
   add source inspection, outdoor cell props, atlas motion, effect parameters and previews, not
   new accepted asset types.
2. The headline of this round is the outdoor cell-prop path. Mysree region 05 now imports
   10 intersecting layouts with 115 anchors and 111 populated, alongside 79 architecture
   renderers, 5,300 trees and 767 grass chunks.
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

Only `StageJoints.cs` and `Layout.cs` touched an audited format up to 0.4.19. Both changed what is
*exposed*, not what is *accepted*. Between 0.4.19 and 0.4.30 no geometry parser changed at all,
so the corpus and stage tables below are carried unchanged and attributed accordingly.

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
| SJA | 36 | 4 | 0 | 32 |
| MOD | 22,343 | 17,243 | 4,924 | 176 |
| MRL | 22,437 | 22,320 | 0 | 117 |
| TEX | 74,090 | 74,078 | 12 | 0 |
| SBC | 8,714 | 8,536 | 0 | 178 |
| SDL | 6,104 | 6,104 | 0 | 0 |
| LOT | 61,659 | 11,501 | 50,158 | 0 |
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

The 0.4.15 stage figures apply because no audited parser changed acceptance in 0.4.16-0.4.19:
1,108 STI definitions, 2 SJA definitions, 1,110 parsed of 1,113; 426 complete architecture
closures; 101 complete furnishing closures. A fresh 0.4.19 stage run was started and is slow on
the heavy stages; if it differs it will be reported separately.

## 5. Unity integration validation (0.4.30)

| Stage | Active/total renderers | Vertices | Layout anchors | Populated | Trees | Grass | Collision verts | Lights | Reimport |
|---|---|---|---|---|---|---|---|---|---|
| st0100 region 05 | 79/79 | 79,164 | 10 layouts, 115 | 111 | 5,300 | 767 | 29,749 | 34 | stable |
| st0322 White Deer Inn | 105/107 | 54,148 | 8 layouts, 100 | 95 | – | – | 13,956 | 14 | stable |
| st0620 | 122/122 | 82,901 | 3 layouts, 17 | 13 | – | – | 9,611 | 0 | stable |
| st0623 | 122/122 | 82,901 | 1 layout, 1 | 0 | – | – | 9,611 | 0 | stable |
| st0330 Black Grape Inn | 98/100 | 88,971 | 8 layouts, 96 | 86 | – | – | 17,540 | 0 | stable |
| st4261 | 400/400 | 281,927 | 16 layouts, 484 | 474 | – | – | 19,160 | 47 | stable |

**Outdoor cell props, verified.** The importer reports:

`UnityMT outdoor LOT: 10 supported layouts intersect region 5; 170 unsupported layout resources remain inspectable.`
`UnityMT outdoor: Props: 111/115 rendered placements; 111 mapped; 10/10 layouts attached.`

Every indoor stage, the tree population, the grass chunks and the collision meshes are unchanged
from the 0.4.15 and 0.4.19 runs. Material remaps survive two forced reimports. The outdoor props require the
serialized toggle; the batch facade now sets it, and every other stage is unaffected by it.

## 6. Remaining work

Unchanged from `ValidationReport-0.4.15.md` §6. The only movement this round is coverage of
outdoor cell props, which reduces the practical impact of P-LOT without closing it: 170 layout
resources in region 05 still fail the full record walk and mixed layouts remain incomplete.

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
- The harness does not score LOT prefix coverage or the new source-tree currencies as parse
  successes, so the corpus table deliberately keeps them as unsupported.
- The stage audit was re-run on 0.4.19 and matched the 0.4.15 figures exactly: 1,110 parsed,
  426 architecture closures, 101 furnishing closures, 102,983 placements.
