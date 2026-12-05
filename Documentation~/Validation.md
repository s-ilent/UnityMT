# Validation

UnityMT is checked at four independent levels: reference decoders written separately from
the importer, a native harness that runs the same C# parsers the package ships, a
full-client corpus audit, and Unity-side acceptance on imported assets. The fixtures that
the first two use contain metadata and digests only — no game payloads are distributed
with the package, so reproducing them requires archives extracted from a retail client.

## Layers

| Layer | Where | What it proves |
|---|---|---|
| Reference decoders | `Tests~/Reference/*.py` | The format reading is independently reproduced from the same bytes |
| Native harness | `Tests~/Core` (.NET 8) | The shipped C# parsers produce the values the reference decoders recorded |
| Corpus audit | `Validation~/Harness` (.NET 8) | Acceptance rates across the installed client, per format and per stage |
| Unity acceptance | `Validation~/Project` + `ValidationBatch` | Assets import, dependencies resolve, settings persist and reimport is stable |

The reference scripts are deliberately separate implementations, not translations of the
C# code. Agreement between them is evidence about the format, not about the Unity side.
Passing reference checks establish decoding; they do not establish rendering, placement or
visual fidelity.

The native harness compiles `Editor/Formats/*.cs` unchanged into a `net8.0` console
project, so the parsers under test are the ones the Editor assembly uses. It deliberately
does not compile the Unity-facing classes; those are exercised only inside Unity.

## Reference fixtures

`Tests~/Reference` holds the manifests and the scripts that regenerate them:

```powershell
python Tests~/Reference/check_scene.py <archives>
python Tests~/Reference/check_props.py <archives>
python Tests~/Reference/check_outdoor.py <archives>
python Tests~/Reference/check_materials.py <archives>
python Tests~/Reference/check_motion_gimmick.py <bundle-dir>
python Tests~/Reference/check_effect_parameters.py <bundle-dir>
python Tests~/Reference/check_effect_weather.py <bundle-dir>
python Tests~/Reference/check_environment_preview.py <bundle-dir>
python Tests~/Reference/check_sound_resources.py <archive-dir>
python Tests~/Reference/check_spatial_sound.py <archive-dir>
python Tests~/Reference/check_shader_package.py <mfx>
python Tests~/Reference/check_compiled_shader_package.py <spkg-or-root.arc> [<mfx>]
```

Each script writes the corresponding `*_expected.json`. The harness comparison is a
separate invocation, for example:

```powershell
dotnet run --project Tests~/Core -- Tests~/Reference/expected.json <archive.zip> [<archive.zip> ...]
dotnet run --project Tests~/Core -- --props Tests~/Reference/props_expected.json <archive.zip>
dotnet run --project Tests~/Core -- --outdoor Tests~/Reference/outdoor_expected.json <archive.zip>
dotnet run --project Tests~/Core -- --model Tests~/Reference/model_window_expected.json <mod> <mrl>
dotnet run --project Tests~/Core -- --shader-package <mfx>
```

The harness checks payload digests, geometry counts, material hashes, texture metadata,
track values and source-graph ranges. It also verifies that ARC streaming index reads
agree with the in-memory parser.

## Full-client corpus audit

Latest per-format acceptance. Each row is from the most recent run that covered that
format, which is the last measured value rather than a single baseline: MOD through EPV
come from the current revision, the remaining formats from the last run that audited them.
Corpus totals: 33,698 of 33,817 archives readable (34.81 GB), 408,478 resources audited,
1,113 stage definitions, 119 zero-byte placeholder archives. Stage counts from the earlier
directory inventory (508 stages) and from this definition audit (1,113) have different
scopes and are not equivalent denominators.

| Format | ok | unsupported | fail |
|---|---:|---:|---:|
| MOD | 17,303 | 4,924 | 116 |
| MRL | 22,320 | 0 | 117 |
| TEX | 74,078 | 12 | 0 |
| SBC | 8,536 | 0 | 178 |
| LOT | 15,693 | 45,966 | 0 |
| SJA | 36 | 0 | 0 |
| STI | 1,110 | 0 | 3 |
| OMPP | 2,639 | 0 | 0 |
| EFL | 28,512 | 1,047 | 0 |
| EPV | 1,652 | 1,249 | 0 |
| SDL | 6,104 | 0 | 0 |
| PLT | 102 | 0 | 0 |
| GRS | 379 | 0 | 0 |
| WAVE | 190,034 | 74 | 0 |
| XFS | 9,087 | 183 | 976 |
| ZON | 7,035 | 0 | 0 |
| SAR | 1,088 | 266 | 0 |

SJA acceptance rose from 4 accepted with 32 inspect-only to 36 of 36 once the trailing
region record was decoded; MOD acceptance rose from 17,243 as layout hashes were
classified. EFL and EPV were added to the audit later than the other formats.

LOT is the dominant gap. A cell layout that fails the full record walk can still expose the
placements it decoded before the mismatch, which is what makes partial environmental
projection possible; the harness does not score that prefix as a parse success, so 45,966
remains the formal unsupported count.

Stage dependency audit: 1,110 definitions parsed, 426 with complete architecture closure,
17 complete for both architecture and furnishings, 7,656 render models declared and 7,532
parsed, 114,016 placements declared and 91,529 resolved.

## XFS corpus census

```powershell
dotnet run --project Validation~/Harness -- xfs-census --root <install> --out <report-dir>
```

This read-only scan visits all ARC entries (not just previously accepted XFS resources).
Use `--section` and `--limit` for smoke runs. The summary records the actual scope,
empty/unreadable archives, payload read errors and all ARC type IDs, including those
with no XFS or ZON payloads. The JSONL records each XFS occurrence and the first
supported embedded schema per ZON, with archive-relative path, entry ordinal, type
ID, raw header fields, schema/traversal failures, class hashes, field names, raw
type/flags/width and counts of properties reached, framed or unresolved. A field
not reached is not a successful zero-length array: subtract reached from its class
object count. Element counts include only retained, framed properties. Marker tags
and opaque elements are separate; opaque byte counts exclude markers and outer
envelopes. An object's own framing does not certify its descendants. Stream framing
uses the existing graph's object-count and ID checks, not semantic completeness.
Trailing bytes are reported separately, not attributed to another stream.

This census describes the existing DDON PC traversal, not a new decoder or an
automatic platform classifier. It does not discover embedded streams outside ZON,
additional streams inside ZON, or establish semantic widths from descriptor words.
Counts are per ARC occurrence, not deduplicated content. Reports contain metadata,
not extracted payloads, and belong outside version control. A completed census may
include unsupported schemas and partial streams; nonzero exit indicates unreadable
nonempty archives, payload errors or rejected graph traversal.

## Experimental XFS serializer profiles

```powershell
python Tests~/Reference/check_xfs_serializer_profiles.py --selftest
python Tests~/Reference/check_xfs_serializer_profiles.py --root <extracted-xfs-dir> --out <new-report.jsonl>
```

This independent strict walker compares three hypotheses on the same standalone
PC XFS v15 samples. Baseline uses the existing marker and raw-width rules;
identity treats in-range even tags as reference-only records and the exact
0xfffe tag as a null candidate; descriptor additionally masks the upper width
bit for known fixed-width elements. It does not skip disabled fields, mask
class counts, use PS4 pointer-width labels, or infer new property codecs.
Baseline is a strict comparison model, not identical to the shipped
partial-recovery traversal. All three share the same name and schema guards
and fixed expansion budget.

The JSONL reports sample digests, framing outcomes, first failure locations,
reference-site metadata and candidate matching definitions, masked widths,
object-count agreement and framing gains/losses. Complete framing and identity
consistency are separate: an unresolved reference, type mismatch or declared
count discrepancy cannot count as a consistent gain. The baseline does not
assert identity consistency. Forward and backward candidates are resolved
after the walk; no recursive following of links. Duplicate definitions stop
the experimental walk. No resynchronisation or bytes exported. The last row
is a summary, not a sample. Exit zero means a nonempty comparison report was
written, not that all hypotheses passed. Output must be a new file outside the
input directory.

This tool is a hypothesis test, not retail validation or a replacement for the
native harness. Compare results with the XFS census on the same originals;
inspect changed outcomes before altering production framing. No ZON envelope
or additional platform profile is assumed.

## Resource type coverage report

The `audit` command also emits `resource-coverage-<section>.json`. It groups reached ARC
entries by original numeric type, the actual `Arc.Extension` result, audit kind and verdict.
`dispatch-not-audited` means a recognized extraction extension has no full-corpus audit
verdict; `no-dispatch` means the extraction classifier returned a `.res_<type>` fallback.
Payload read failures are counted separately with no inferred extension. Counts are per
occurrence, not unique content. Declared byte totals include failed reads. The report
does not change parser acceptance, run previously unaudited decoders or certify Unity
imports. Archives that cannot be walked may contain uncounted entries; reconcile
selected/readable archive counts and the total against the full ARC index.

## LOT source record census

```powershell
dotnet run --project Validation~/Harness -- lot-census --root <install> --out <report-dir>
```

Use `--section` and `--limit` for smoke runs. The command reads the ARC index and
visits every entry of original type `0x15302ef4`; actual LOT magic is checked
separately. It is not a signature scan of other ARC types. It measures the shipped
source graph's complete record framing separately from the strict placement
projection gate. The JSONL includes metadata and digests, raw header counter words,
recovered record types and widths, nonfinite transform counts, first unresolved
record index/type, stop reason and opaque tail length. A last-declared-record
EOF-bounded length is a candidate only, not proof of framing. No resynchronisation
or new record layouts are used. Compare archive/entry accounting with the full
index and verify stop families against original samples before adding codecs.
Keep generated reports outside the package repository.

## Nested archive closure

```powershell
dotnet run --project Validation~/Harness -- archive-closure-selftest
dotnet run --project Validation~/Harness -- archive-closure --root <install> --out <report-dir> --mode typed
dotnet run --project Validation~/Harness -- archive-closure --root <install> --out <report-dir> --mode all
```

The default `all` mode checks every reached payload at offset zero for archive magic;
`typed` examines only rArchive (0x73850d05) at root level and all entries within any
opened nested archive. Neither searches embedded byte patterns. Only the existing
ARCC v7 decoder is used; ARC and ARCS signatures, other revisions, rejected directories,
read failures and budget exclusions remain unresolved. The output contains no payloads.
`archive-closure.jsonl` records container occurrences, nested leaves and failures using
the root-relative archive and ordinal chain, not a constructed extraction path.
`archive-closure-summary.json` counts by original ARC type and containing archive depth
(root depth 0), tracks duplicate container occurrences separately from signature digests,
and checks accounting. No deduplication suppresses traversal. `selectedScopeClosed`
is scoped to selected roots, exact recognized signatures and supported reader;
typed mode can never establish closure. It is not proof against other unknown packaging
formats. Fixed budgets bound individual root/payload allocations, estimated live buffers,
cumulative per-root work and entry count, and nesting depth; exclusions are visible and
not accepted. The command does not change extraction or Unity import behavior. Reports
belong outside the package repository; compare typed and all scans on the same scope.

## Extended decoder audit

The ordinary `audit` command includes EAN, SBKR, SRQR, GPL, STQR, LMT, WEP, REVR,
NAV, WSI and SPK. These verdicts measure specific source gates, not native conversion
or semantic completeness. Existing format verdicts are unchanged. EAN requires the
exact entry/record walk; GPL requires the validated simple group table, including
zero groups. LMT checks bounded slot/track tables and source graph construction,
with candidate-key counts separate. NAV checks geometry and links, with unresolved
hierarchy bytes separate. WEP/WSI require the weather graph's complete flag. Audio
runs both the source graph/tree and the stricter importer metadata reader; a strict
rejection is reported separately as unsupported, not automatically diagnosed as a
new format variant or a bug. STQR may pass strict metadata while the source graph
retains the path pool. SPK requires the extraction ID gate, framed programs and
metadata; CTAB reflection coverage is counted separately. Unknown revisions remain
unsupported. Opaque node counts and union of opaque source spans are diagnostic
only: a parent opaque span may include interpreted children.

```powershell
dotnet run --project Validation~/Harness -- extended-audit-selftest
dotnet run --project Validation~/Harness -- audit --root <install> --out <report-dir> --limit 100 --dop 1
dotnet run --project Validation~/Harness -- audit --root <install> --out <full-report-dir> --dop 2
```

Reconcile the per-kind verdicts with the resource-coverage type/signature/dispatch
report. Compare source counts against the existing independent reference fixtures
before claiming retail validation. The signature census includes only top-level
archive payloads, not loose files or nested archives. Synthetic selftest covers
dispatch and selected guard paths; it is not retail evidence.

## Unity integration

Measured in an isolated project that references the package by path, so no user project is
opened:

| Stage | Active/total renderers | Vertices | Layout anchors | Populated | Trees | Grass | Collision verts | Lights | Reimport |
|---|---|---|---:|---:|---:|---:|---:|---:|---|
| st0100 region 05 | 79/79 | 79,164 | 15 layouts, 242 | 235 | 5,300 | 767 | 29,749 | 34 | stable |
| st0322 White Deer Inn | 105/107 | 54,148 | 8 layouts, 100 | 95 | – | – | 13,956 | 14 | stable |
| st0620 | 122/122 | 82,901 | 3 layouts, 17 | 13 | – | – | 9,611 | 0 | stable |
| st0623 | 122/122 | 82,901 | 2 layouts, 4 | 1 | – | – | 9,611 | 0 | stable |
| st0330 Black Grape Inn | 98/100 | 88,971 | 8 layouts, 96 | 86 | – | – | 17,540 | 0 | stable |
| st4261 | 400/400 | 281,927 | 19 layouts, 491 | 474 | – | – | 19,160 | 47 | stable |

Material remaps survived two forced reimports. The inactive renderer counts at st0322 and
st0330 are the special draw-mode models, which remain inactive by default.

## Unity acceptance

The checks below describe what a correct import looks like. They are not run by the
reference fixtures; they require a Unity Editor.

**Package and extraction**

- Package installs from `package.json`; the Editor assembly compiles with no errors.
- Extracting the inn ARC yields 2 MOD, 2 MRL, 41 TEX (one cubemap diagnostic) and 1 SDL.
  Repeating the extraction writes no new files and changes no existing asset or `.meta`.
- Files already present with different bytes are refused, not overwritten.

**Inn import**

- The primary model prefab has 105 group children and 38,628 triangles, with all 24
  material hashes assigned. The secondary model has 2 groups and 32 triangles and stays
  inactive by default.
- Both collision meshes are present and can be selected independently in the STI
  inspector; selecting a missing layer does not substitute another.
- 14 static point lights appear under the generated lighting subtree.
- Scene Browser reports `Props: 95/100 rendered placements; 95 mapped; 8/8 layouts attached.`

**Materials and settings**

- An external `.mat` remapped through the MRL importer survives MOD reimport and is not
  modified by it.
- New model imports preserve source UV orientation. The generated Standard material binds
  `_NM` to `_BumpMap` with `_NORMALMAP` enabled and keeps normal maps linear.
- `_NUKI` albedo materials use sRGB with alpha-test cutout.
- Importer settings changed from a tool persist through reimport and editor restart.

**Scene assembly**

- No missing scripts on generated prefabs, and no runtime components required.
- No importer modifies global render settings; the atmosphere preview changes them only
  when explicitly applied and confirmed.
- Adding a prefab to the scene is undoable and does not save the scene.
- Importing the same stage twice produces no duplicate source assets and preserves
  independent material overrides.

**Outdoor**

- `st0100` region 05 imports terrain, 5,300 tree anchors and 767 grass chunks. The importer
  reports `Props: 235/242 rendered placements; 235 mapped; 15/15 layouts attached.`
- Tree LOD previews use the source group masks; 916 of 1,096 trees fall back to a nearer
  level at the third level.

## Experimental source-driven material preview

`dotnet run --project Tests~/Core -- --material-source-graph` also checks the pure preview
policy: authored alpha reference, opaque, unsupported comparison/pass, source-record identity,
exact named bindings, missing bindings, invalid indices and conflicting names/duplicates.
Synthetic direct-return checks also cover member identity, branch rejection, original word
agreement, alias and selection guards. A bound PC MFX is required for the emission candidate;
measure eligible retail materials before claiming coverage. Compare the original selected
function and member values, emission keyword and RGB on the generated Standard material.
For Unity acceptance, import representative MRLs with the option off/on, bind MFX where
available, compare material properties and projection statuses for solid and masked materials,
check authored cutoffs 128/255 and 120/255, verify custom shaders and remaps are unchanged,
and run the existing remap survival check. Transparent and overlap states are not claimed
as reconstructed. Visual validation must include alpha boundaries and normal map appearance.

## Model projection diagnostic

`ValidationBatch --projection-audit 1` runs `ModelProjectionAudit` for static MOD meshes.
It checks source positions, index winding, selected UV0 policy and legacy UV1, and reports
named primary-UV versus legacy discrepancies (unavailable legacy values are not counted
as matches), available MFX attribute views, finite normal
and tangent values, and correspondence for vertices eligible for the legacy source normal
or tangent override. Recalculated channels are not considered source parity. Unreadable
meshes and absent/ambiguous named views are reported separately. Matching a CPU-reader
interpretation is not proof of PC GPU input conversion or visual fidelity.

Run the synthetic UV policy guard checks with `dotnet run --project Tests~/Core -- --model-source-graph`.
They exercise legacy and selected channel reads, nonfinite rejection, out-of-stride
selection, invalid indices and unknown layouts; they do not establish retail GPU semantics.

With the optional named extra channels enabled, the projection audit checks COLOR,
TEXCOORD5 and TEXCOORD6 against the selected bounded CPU-reader candidates (including
absence when unsupported). It also reports candidate position/normal XYZ differences
from the legacy arrays and candidate normal/tangent vector lengths, not GPU parity.
Test in Unity with the setting off/on, a missing MFX binding, finite and nonfinite extended
UVs, and Flip V; verify legacy channels and mesh identities remain stable. Actual color and
occlusion eligibility depends on the exact observed descriptor name/shape; no coverage
count is asserted until the original corpus is run.

## Limits

- Rendered images are diagnostic: fixed camera from prefab bounds, one sun, flat ambient,
  no skybox. They test assembly, not appearance.
- Outdoor cell props are validated for `st0100` region 05 only, the region the preview
  targets.
- The harness does not score LOT prefix coverage or source-tree completeness as parse
  successes.
- Reference agreement establishes decoding, not rendering. Visual correctness is a
  separate acceptance step.
