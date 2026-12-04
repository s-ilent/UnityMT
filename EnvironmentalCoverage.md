# Environmental reconstruction coverage audit

Full-client audit of DDON environment reconstruction in Unity, following the 0.4.35 LOT coverage
improvements. Scope: identify what still blocks faithful reconstruction and rank the fixes by
environmental impact. Gameplay reconstruction is out of scope.

| | |
|---|---|
| Package under audit | `com.silent.unitymt` 0.4.35, integrated at `a70e15f` |
| Local fix included | MOD layout `0x5E7F202C`, commit `ed385ef` |
| Baseline for history | 0.4.7 at `21a6e98` |
| Client | `M:\Windows Games\Dragon's Dogma Online`, Season 3 PC |
| Unity | 6000.0.67f1, isolated project `Validation~/Project` |
| Corpus plan | audit 283.8 s, placements 77.9 s, renders 86.5 s |

## 1. v0.4.36 integration status

**The supplied patch is not present on this machine.** Searched `Downloads`, `Desktop`,
`Documents` and the repository tree for `0.4.36`, `*.patch` and `*.diff`. Only the 0.4.30 and
0.4.35 zips exist. Section 1 of the brief therefore cannot be completed as specified: there is
nothing to apply.

What was done instead, against the validated 0.4.35 checkout:

| Check | Result |
|---|---|
| Editor assembly compiles | 0 errors against the Unity 6 reference set and in Unity itself |
| Package state | 0.4.35 plus the one evidenced layout fix, harness and facade preserved |
| EFL manifest regression | `check_effect_manifest_usage.py`: 1013 blocks, 1424 references, 31 files, 0 mixed-role blocks |
| SJA variant regression | `check_sja_variants.py`: st0103 regions 1, invalid cells 12, tail 117; st4703 regions 44, invalid cells 0, tail 255 |
| EFL parameter regression | `check_effect_parameters.py` needs `ddon-*.zip` probe bundles that are not in the tree, so it was not run |
| Material remaps | remap probe persisted across two forced reimports, library resolved the external material |
| Source UV orientation | unchanged; `flipV: 0` on generated model importers |
| Existing project state | no importer setting left modified; the special-draw diagnostic restores its toggle |

The new particle dependencies were verified in the placement audit rather than by import: 32
effect objects carry EFL/EPV payloads, and the EFL/EPV resources for the largest of them
(`om520170`, 1,686 placements) are present and parse as source trees.

## 2. Unresolved placement classification

Every supported LOT placement was walked and each unresolved one traced through its object
archive: OMPP → model hash → matching MOD → MRL → texture references. Archive path evidence is
used before payload evidence, so an object is never called model-less merely because a lookup
failed.

**117,594 placements** across 15,693 supported layouts. 100,214 resolve to a model with parsed
materials and present textures.

| Primary reason | Placements | Unique objects | Stages |
|---|---:|---:|---:|
| Skeletal model not supported | 7,472 | 87 | 899 |
| Model-less object (archive has no visual payload) | 6,335 | 23 | 818 |
| Environmental effect (EFL/EPV emitter) | 3,296 | 32 | 351 |
| Audio-only object | 173 | 4 | 30 |
| Material parse failure | 91 | 3 | 31 |
| Unsupported MOD variant | 9 | 3 | 7 |
| Missing object definition | 4 | 1 | 2 |

The largest single recovery is already in: the `0x5E7F202C` layout fix moved 5,269 placements from
unresolved to resolved, taking resolution from 94,954 to 100,214.

### Highest-impact unresolved resources

| Object | Placements | Evidence |
|---|---:|---|
| `om513051` | 1,721 | skeletal MOD, 44,084 B, `obj/om/om513050/model/om513051` |
| `om522920` | 3,446 | OMPP only, 406 B, ModelHash 0; archive contains no other payload |
| `om520170` | 1,686 | ModelHash 0; EFL 5,392 B, EPV 295 B, `.mtcol` collision |
| `om513052` | 1,388 | skeletal, same archive family |
| `om513050` | 1,150 | skeletal |

### Representative dependency chains

- **Skeletal.** `om513051` → `rom/om/om513051.arc` → OMPP ModelHash → `obj/om/om513050/model/om513051`
  MOD (44,084 B, bones > 0) plus MRL, TEX, `.mtlmt` motion and sound bank. Everything except the
  skeletal MOD decode is present.
- **Effect.** `om520170` → OMPP at +8 id, +12 model hash 0 → `effect/efl/om/om520170/l_om520170_00`
  (5,392 B), `effect/epv/om/p_om520170` (295 B), `obj/om/om520170/collision/om520170` (137 B,
  `.mtcol`). The visual is the effect, and the collision format is `.mtcol`, not SBC.
- **Model-less.** `om522920` → archive holds exactly one entry, `obj/om/ompp/omp522920`, 406 bytes.
  ModelHash 0 at +12. No model, collision, texture, audio or effect payload exists to import.
- **Material.** `om507692` → MOD parses → MRL rejected (`Bad texture index`). `om507451` → MOD
  parses → MRL rejected (`Duplicate material hash`). Both are 91 placements of visible geometry
  that currently render with fallback materials.

### The recovered layout

`obj/om/om501210/model/om501213`, archive `rom/om/om501213.arc`, 23,820 B, MOD v210, 3 groups,
624 vertices, 870 triangles. Group record layout hash is at +0x20 and reads `0x5E7F202C`; stride
28, declaration `0x03`. Candidate UV half-word offsets sampled across 128 words: +16 produced 66
non-finite values, +12 produced 2, +20 and +24 produced none. +20 matches the existing stride-28
layouts, so the fix adds the hash with a stride assertion and UV offset 20.

## 3. Coverage metrics

Historical closure metrics are kept, but they no longer describe capability once mixed layouts are
included. New tiers, measured at placement level:

| Tier | Placements | Share |
|---|---:|---:|
| Structurally decoded | 117,594 | 100% |
| Object defined (OMPP present) | 117,590 | 99.997% |
| Model resolved (MOD parses) | 107,786 | 91.66% |
| Static renderable (MOD + MRL + textures) | 100,214 | 85.22% |
| Animated renderable | 0 | 0% |
| Effect renderable | 0 | 0% |
| Audio resolved | 0 | 0% |
| Unresolved | 17,380 | 14.78% |

Per category: skeletal 6.35%, model-less 5.39%, effect 2.80%, audio 0.15%, material 0.08%,
unsupported MOD 0.01%, missing definition 0.003%, animated 0%.

The old furnishing closure metric fell from 101 stages to 36 in 0.4.35 because it asks whether a
stage is one hundred percent complete, and 6,000 more placements became visible. Absolute
resolution rose by 3,547. The tiers above replace that question with capability questions.

Inspectability is tracked separately from projection: 32 SJA files are structurally inspectable
but not projectable, and 45,966 LOT files expose source records without full record-walk support.
Neither is counted as coverage.

## 4. Visual validation

Renders use a fixed camera derived from prefab bounds, one directional sun, flat ambient, fog off,
no skybox, 1280x720, and three views: two exterior orbits at 45 and 225 degrees, one interior at
eye height. Camera transforms and bounds are written beside each image.

| Stage | Result |
|---|---|
| st4261 | Complete modular rooms: walls, vaulted arches, floors and doorways all render, materials correct. This is what a faithful reconstruction looks like in this pipeline. |
| st0322 White Deer Inn | Structural frame, floors, roof edges and props render with correct wood textures. Wall panels and partitions are absent. |
| st0330 Black Grape Inn | Same pattern as st0322 across a two-storey structure. |
| st0100 region 05 | Terrain island with grass, 5,300 trees and a water plane; region floats in empty space with a ragged boundary and no distant scenery. |
| st0134 | Cannot import. `Stage metadata unavailable: Unexpected SJA tail`. |
| all | Reimport stable, remaps intact, no missing or pink materials on rendered surfaces. |

Diagnostics applied to st0322 to localise the missing walls:

- **Cull off** (cloned materials, `_Cull 0`): pixel-identical to the culled render, so inverted
  winding is not the cause.
- **Flat opaque untextured material** on every renderer: same silhouette, so texture alpha and
  material binding are not the cause.
- **Special draw models enabled**: three additional large panels appear, but untextured. The
  draw-mode-7 model has no usable material bindings and does not form a shell.

Conclusion: the missing wall panels are not in the imported render scheduler. They are content that
the stage composition step should add. Dungeon stages prove the pipeline can render enclosed
architecture, so this is assembly, not rendering.

Camera and image pairs are in `Validation~/Renders-Env-0.4.35`.

## 5. SJA variants

The 32 formerly rejected joints files split by tail length: 25 at 255 bytes, 3 at 335, 2 at 295,
and 2 at 117 that fail a grid check instead.

Hypothesis tested: the tail is not an opaque blob but one additional region record, and the strict
reader's constant 117 is simply the size of an all-empty record.

Evidence, over all 32 samples:

- Parsing each tail with the region schema consumes it exactly, `fits=True` for 32 of 32.
- The 117-byte tails are all-empty regions: eleven empty strings, 20 unused neighbour bytes
  (0xFF) and the 85-byte block.
- The 255/295/335-byte tails are populated regions. `st0120` carries model
  `scr\sfd\sfd001\sdl\sfd001_m00`, collisions `..._00_hg999` and `..._00_eg999`, and light
  `..._sfd001_l00`.
- The 40-byte steps are individual collision paths, not fixed records: 295 adds one collision
  (`..._01_hg888`), 335 adds a second. Each path is 40 characters, which is where the 40-byte
  increment came from.
- The two grid-check failures reference region index equal to the declared count, which is exactly
  the trailing record. `st0103` has one declared region, twelve cells reference index 1, and the
  tail is the empty region 1. The alias is therefore not an alias at all: the grid is right and the
  declared count is one short.

Conclusion: the SJA format ends with one additional region whose strings are normally empty. The
strict reader rejects populated ones, and its grid check rejects references to them. Both are
consistent with a count that excludes the trailing record.

Consequence: 30 stages with populated trailing regions cannot be imported at all. `st0134` and
`st4709` are the clearest cases, each 697 unresolved placements. `SceneBrowser.LoadStage` still
constructs the strict `StageJoints`, so the inspect-only constructor added in 0.4.35 is used by the
source inspector but never by the projection path.

## 6. Ranked missing capabilities by environmental impact

| Rank | Capability | Placements affected | Effort | Notes |
|---|---:|---:|---|---|
| 1 | Project the trailing SJA region (allow one extra region; grid count fix) | 30 stages, 17,380 unresolved in them partly | Small | Evidence complete. Needs an explicit projection decision, not a guess. |
| 2 | Stage room composition via GPL v70 | Unquantified, large: inns missing wall panels and rooms | Medium | Three GPL tables per inn stage, undecoded. Likely the largest visual gain for interiors. |
| 3 | Skeletal MOD importer | 7,472 | Large | 87 objects, mostly characters and animated props. Not scenery-first. |
| 4 | EFL/EPV projection | 3,296 | Medium | Effect pipeline exists as inspection and preview; no runtime placement. |
| 5 | Material repair for 3 objects | 91 | Small | `Bad texture index`, `Duplicate material hash`. |
| 6 | `.mtcol` collision import | Part of effect objects | Small | 137-byte COL payloads currently uninspected by the importer. |
| 7 | Animated environment (LMT) | 0 currently classified | Medium | Skeletal objects carry `.mtlmt`; no non-skeletal animated props were found. |

Model-less objects are not a capability gap: 6,335 placements across 23 objects have no visual
payload anywhere in their archives. They should not be counted as missing scenery.

## 7. Deliverables

| Artefact | Location |
|---|---|
| Placement classification, per placement | `Validation~/Results-0.4.35b/placements.jsonl` |
| Placement summary by reason, object, stage | `Validation~/Results-0.4.35b/placement-summary.json` |
| Tiered coverage metrics | `Validation~/Results-0.4.35b/coverage.json` |
| Research bundle, 15 samples, 52 KB | `Validation~/Research-Env-0.4.35/env-research-0.4.35.zip` |
| Screenshots and camera metadata | `Validation~/Renders-Env-0.4.35` |
| Audit summary and failures | `Validation~/Results-0.4.35b/summary-all.json`, `failures-all.json` |

Diagnostic tools added: `placements` verb (`Validation~/Harness/PlacementAudit.cs`) for per-placement
dependency tracing, `coverage_metrics.py`, `analyze_sja_tail.py`, `analyze_sja_regions.py`,
`select_env_bundle.py`, and render diagnostics `-Render`, `-DoubleSided`, `-Flat`,
`-IncludeSpecial` in `ValidationBatch`.

Reproduce:

```powershell
dotnet build Validation~/Harness/Validation.csproj -c Release
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out Validation~/Results-0.4.35b
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe placements --root "<install>" --out Validation~/Results-0.4.35b --from Validation~/Results-0.4.35b/audit-all.jsonl
python Validation~/Tools/coverage_metrics.py Validation~/Results-0.4.35b/placements.jsonl Validation~/Results-0.4.35b/placement-summary.json Validation~/Results-0.4.35b/coverage.json
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0100,st0322,st0330,st4261 -Region 5 -Grass -OutdoorProps -Render
```

## 8. Limits

- 0.4.36 is not integrated because the patch is absent. Every number here is 0.4.35 plus
  `ed385ef`.
- Renders are diagnostic lighting, not the game's. They test geometry, placement and texture
  binding, not final look.
- GPL is identified as an undecoded dependency with a first-pass shape only: `gpl` v70, u32 array,
  entries with bit 31 set. No field semantics are claimed.
- The trailing-region interpretation is supported by complete-tail parsing of 32 files and the grid
  reference case. It is not yet corroborated against the executable.
- Effect objects were verified as present and parseable, not projected.
