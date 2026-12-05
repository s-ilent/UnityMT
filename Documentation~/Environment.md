# Environmental coverage

How much of a stage the importer can turn into renderable geometry, measured at placement
level across the full PC client, and where the remaining gaps are. Gameplay reconstruction
is out of scope: this counts stage scenery, props, collision and vegetation.

The measurement walks every supported stage definition, resolves each placement through
its object archive (OMPP → model hash → MOD → MRL → textures) and classifies the reason
when resolution stops. Archive path evidence is checked before payload evidence, so an
object is never called model-less merely because a lookup failed.

## Placement classification

117,594 placements across 15,693 supported layouts. 100,214 of them resolve to a model
with parsed materials and present textures.

| Primary reason | Placements | Unique objects | Stages |
|---|---:|---:|---:|
| Skeletal model not supported | 7,472 | 87 | 899 |
| Model-less object (archive has no visual payload) | 6,335 | 23 | 818 |
| Environmental effect (EFL/EPV emitter) | 3,296 | 32 | 351 |
| Audio-only object | 173 | 4 | 30 |
| Material parse failure | 91 | 3 | 31 |
| Unsupported MOD variant | 9 | 3 | 7 |
| Missing object definition | 4 | 1 | 2 |

Model-less objects are not a capability gap: those archives contain no visual payload at
all, so they should not be counted as missing scenery.

### Highest-impact unresolved resources

| Object | Placements | Evidence |
|---|---:|---|
| `om522920` | 3,446 | OMPP only, 406 B, ModelHash 0; archive contains no other payload |
| `om513051` | 1,721 | skeletal MOD, 44,084 B, `obj/om/om513050/model/om513051` |
| `om520170` | 1,686 | ModelHash 0; EFL 5,392 B, EPV 295 B, `.mtcol` collision |
| `om513052` | 1,388 | skeletal, same archive family |
| `om513050` | 1,150 | skeletal |

### Representative dependency chains

- **Skeletal.** `om513051` → `rom/om/om513051.arc` → OMPP model hash →
  `obj/om/om513050/model/om513051` MOD (44,084 B, bones > 0) plus MRL, TEX, `.mtlmt`
  motion and sound bank. Everything except the skeletal MOD decode is present.
- **Effect.** `om520170` → OMPP id at +8, model hash 0 at +12 → `effect/efl/om/om520170/l_om520170_00`
  (5,392 B), `effect/epv/om/p_om520170` (295 B), `obj/om/om520170/collision/om520170`
  (137 B, `.mtcol`). The visual is the effect, and its collision is `.mtcol`, not SBC.
- **Model-less.** `om522920` → the archive holds exactly one entry, `obj/om/ompp/omp522920`,
  406 bytes, model hash 0. No model, collision, texture, audio or effect payload exists.
- **Material.** `om507692` → MOD parses, MRL rejected (`Bad texture index`).
  `om507451` → MOD parses, MRL rejected (`Duplicate material hash`). Both are visible
  geometry that currently renders with fallback materials.

## Coverage tiers

Measured at placement level. Historical closure metrics asked whether a stage was one
hundred percent complete, which understates capability once mixed layouts are included;
these tiers ask what each placement can become.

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
unsupported MOD 0.01%, missing definition 0.003%.

Inspectability is tracked separately from projection: SJA files can be structurally
inspectable without being projectable, and tens of thousands of LOT files expose source
records without full record-walk support. Neither counts as coverage.

## Diagnostic renders

Renders use a fixed camera derived from prefab bounds, one directional sun, flat ambient,
fog off, no skybox, 1280×720, and three views: two exterior orbits at 45° and 225°, one
interior at eye height. Camera transforms and bounds are written beside each image.

| Stage | Result |
|---|---|
| st4261 | Complete modular rooms: walls, vaulted arches, floors and doorways render, materials correct |
| st0322 White Deer Inn | Structural frame, floors, roof edges and props render with correct wood textures |
| st0330 Black Grape Inn | Same pattern across a two-storey structure |
| st0100 region 05 | Terrain island with grass, 5,300 trees and a water plane; region floats with a ragged boundary and no distant scenery |
| all | Reimport stable, remaps intact, no missing or pink materials on rendered surfaces |

Diagnostic lighting, not the game's. These renders test geometry, placement and texture
binding, not final appearance.

### Inn wall geometry

The inn's render scheduler names two models with 105 and 2 groups; the main model has
54,084 vertices and 38,628 triangles. Group 91 (`SCR001_AlbedoNormal__3`, albedo
`rm000_stone01_BM`) alone contains 514 triangles. Within 35 cm of the four facade planes,
near-axis-aligned triangles intersecting the 0.8–4.5 m height band have projected area
sums of 41.72, 35.29, 62.36 and 37.89 m²; these include overlaps and whole intersecting
triangles, not unique wall coverage. Cross sections at 2.4 m of the main model and the
detailed `e00` collision follow the same perimeter.

Renders that showed missing panels were therefore a projection or assembly symptom
rather than absent source geometry: groups 16, 40 and 91 were subsequently confirmed to
render in the full scene with correct materials, and GPL is not the source of a missing
wall. Unexplained missing interior panels elsewhere remain possible.

## SJA trailing region

The strict reader originally rejected 32 joints files on a tail check. The tails split by
length: 25 at 255 bytes, 3 at 335, 2 at 295, and 2 at 117 that fail a grid check instead.

The tail is not an opaque blob; it is one additional region record, and the constant 117
is the size of an all-empty record. Evidence over all 32 samples:

- Parsing each tail with the region schema consumes it exactly in 32 of 32 cases.
- The 117-byte tails are all-empty regions: eleven empty strings, 20 unused neighbour
  bytes (`0xFF`) and the 85-byte block.
- The 255/295/335-byte tails are populated regions. `st0120` carries model
  `scr\sfd\sfd001\sdl\sfd001_m00`, collisions `..._00_hg999` and `..._00_eg999`, and
  light `..._sfd001_l00`.
- The 40-byte steps are individual collision paths, not fixed records: 295 adds
  `..._01_hg888`, 335 adds a second. Each path is 40 characters.
- The two grid-check failures reference region index equal to the declared count, which is
  exactly the trailing record. `st0103` declares one region, twelve cells reference index
  1, and the tail is the empty region 1. The grid is right and the declared count is one
  short.

Strict decoding now walks `n + 1` region records and requires exact end of file, so
populated trailing regions project. Empty final records remain inspectable and selectable.

## Remaining gaps, by environmental impact

| Rank | Capability | Placements affected | Notes |
|---:|---|---:|---|
| 1 | Stage room composition (GPL v70) | Unquantified, large | Inns and other interiors; GPL group structure is decoded, but no walls, rooms or visibility semantics are projected |
| 2 | Skeletal MOD importer | 7,472 | 87 objects, mostly characters and animated props; not scenery-first |
| 3 | EFL/EPV projection | 3,296 | The effect pipeline exists as inspection and single-entry preview; no runtime placement or simulation |
| 4 | Material repair for three objects | 91 | `Bad texture index`, `Duplicate material hash` |
| 5 | `.mtcol` collision import | Part of effect objects | 137-byte payloads are recognised but not decoded |
| 6 | Animated environment motion | 0 currently classified | Skeletal objects carry `.mtlmt`; no non-skeletal animated props were found in the audit |

## Reproduction

```powershell
dotnet build Validation~/Harness/Validation.csproj -c Release
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out <out>
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe placements --root "<install>" --out <out> --from <out>/audit-all.jsonl
python Validation~/Tools/coverage_metrics.py <out>/placements.jsonl <out>/placement-summary.json <out>/coverage.json
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Unity "<Unity.exe>" -Install "<install>" -Stages st0100,st0322,st0330,st4261 -Region 5 -Grass -OutdoorProps -Render
```

`placements` in the harness is the dependency-tracing verb (`Validation~/Harness/PlacementAudit.cs`).
`-Render`, `-DoubleSided`, `-Flat` and `-IncludeSpecial` are the render diagnostics in
`ValidationBatch`. The audit needs the retail client; no game content is distributed with
the package.
