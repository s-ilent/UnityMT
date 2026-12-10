# Validation

UnityMT is checked at five independent levels: reference decoders written separately from
the importer, a native harness that runs the same C# parsers the package ships, a
full-client corpus audit, a compile-only check of the Unity-facing Editor code against an
installed Unity editor, and Unity-side acceptance on imported assets. The fixtures that
the first two use contain metadata and digests only — no game payloads are distributed
with the package, so reproducing them requires archives extracted from a retail client.

## Layers

| Layer | Where | What it proves |
|---|---|---|
| Reference decoders | `Tests~/Reference/*.py` | The format reading is independently reproduced from the same bytes |
| Native harness | `Tests~/Core` (.NET 8) | The shipped C# parsers produce the values the reference decoders recorded |
| Corpus audit | `Validation~/Harness` (.NET 8) | Acceptance rates across the installed client, per format and per stage |
| Editor compile | `Validation~/EditorCompileCheck/run_compile_check.py` | The Editor assembly type-checks against the real Unity assemblies, without launching Unity |
| Unity acceptance | `Validation~/Project` + `ValidationBatch` | Assets import, dependencies resolve, settings persist and reimport is stable |

The reference scripts are deliberately separate implementations, not translations of the
C# code. Agreement between them is evidence about the format, not about the Unity side.
Passing reference checks establish decoding; they do not establish rendering, placement or
visual fidelity.

The native harness compiles `Editor/Formats/*.cs` unchanged into a `net8.0` console
project, so the parsers under test are the ones the Editor assembly uses. It deliberately
does not compile the Unity-facing classes; those are checked statically by the editor
compile check and exercised inside Unity by the acceptance layer.

## Editor compile check

`Validation~/EditorCompileCheck/run_compile_check.py` compiles every source under
`Editor/` with the Roslyn compiler and the managed reference assemblies that ship inside
a Unity installation. Unity itself is never launched.

```powershell
python Validation~/EditorCompileCheck/run_compile_check.py --editor "<unity-version-dir>"
```

`--editor` accepts the Unity version directory (`.../Hub/Editor/6000.0.67f1`), its
`Editor` directory, the `Editor/Data` directory, or `Unity.exe`. It is required and has
no default. The check exits non-zero and names the missing file when the path is not a
Unity installation.

| Option | Effect |
|---|---|
| `--out DIR` | Writes `compile.rsp` and `UnityMT.Editor.dll` to `DIR` instead of a temporary directory |
| `--keep` | Keeps the temporary output directory and prints its path |

The assembly is named `UnityMT.Editor` to match `Editor/UnityMT.Editor.asmdef`. It is
build output and is never committed.

It compiles against three references only: the installation's `Managed/UnityEngine.dll`,
`Managed/UnityEditor.dll` and `NetStandard/ref/2.1.0/netstandard.dll`. The per-module
DLLs beside `UnityEngine.dll` are deliberately excluded, because referencing both forms
produces duplicate type definitions. Defines are derived from the version in the install
path and the host platform, so pointing the same command at a 2022.3 install exercises
the other branch of a version guard. Directives that select a Unity version are the only
ones the sources use. The run prints the version define it used. An install whose path
carries no version segment is compiled as the 6000.0 line, so point `--editor` at the
version directory when the install lives somewhere unversioned.

What it establishes: every Unity-facing Editor file, including `SceneBrowser.cs`,
type-checks and resolves member signatures against the real `UnityEngine` and
`UnityEditor` assemblies for that installation. A wrong Unity API name or signature fails
the run with the file and line, so a missing or mistyped API cannot pass. Warnings are
reported and do not fail the run.

What it does not establish:

- Not the editor's compile. Unity compiles the package through its own generated project,
  assemblies and defines, which this check does not reproduce.
- No editor interaction. Creating the window, docking layout, column sorting, callbacks,
  dialogs and undo are untested here.
- No import behaviour. Reading a stage, extracting resources, building prefabs, and any
  measured scene result belong to the Unity acceptance layer, not to this check.
- No rendering, placement or visual fidelity at any level.

### Reusing it against a cached Unity install

The check reads only `Editor/Data/Managed`, `Editor/Data/NetCoreRuntime`,
`Editor/Data/DotNetSdkRoslyn` and `Editor/Data/NetStandard` from the installation, and
calls the bundled `dotnet` and `csc`, so no .NET SDK, NuGet restore or network access is
needed. A CI job can therefore cache a trimmed copy of those four directories keyed by
Unity version, restore it, and pass the restored path to `--editor`. Caching the
installation rather than the DLLs keeps the repository free of Unity binaries, which stay
covered by their own licence and must not be committed.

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

For each retained marker, `markerCandidates` records the raw tag, offset,
containing property code, candidate ID/type and possible matching definition
offset. The candidate uses the cross-version serializer declaration; it neither
changes the opaque marker node nor accepts new tags. A duplicate object ID is
ambiguous even if one definition has the matching type. Field metadata includes
`serializerWidthCandidate` and `serializerDisableCandidate` separately from the
existing raw width. Use these diagnostics to select PC samples for independent
reference/descriptor testing; they are not validated semantic counts.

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

The independent strict walker compares seven cumulative hypotheses on identical
standalone PC XFS v15 samples:

| Profile | Additional hypothesis |
|---|---|
| baseline | Existing opaque markers and raw fixed widths |
| identity | In-range even tags are reference-only; zero may be ID zero |
| descriptor | Mask descriptor width's high bit |
| extended-fixed | 35 additional fixed-width codes corroborated by earlier PC and DDON PS4 dynamic readers |
| dynamic-special | Oscillator 62 (48 bytes), variable 63 (8 bytes), both with PC descriptor width 4; CSTRING 32 |
| custom-list | Counted NUL-terminated parameter strings for type 128 beyond the existing 0/2 subset |
| property-writer | Type 23/30 owner tag, target type byte and NUL-terminated name, including tail on null-owner candidate |

The last profile models the observed PS4 writer framing, not the asymmetric
native reader. No binary target element index is invented. Candidate owner
and descriptor lookups retain missing and ambiguous outcomes. Reference-only
class tags are not followed recursively. All profiles use PC 32-bit labels;
none skips disabled properties, changes class-count masks or accepts unknown
widths. Baseline is an independent strict comparison, not the production
reader's partial recovery. These are experimental hypotheses, not imported
codecs.

The JSONL contains digests, first failure offsets, framing/declared-count
agreement, class identity consistency, candidate spans, reference sites and
custom parameter ranges. Identity consistency is a class-tag consistency
check, not proof of property reference resolution or native assignment.
Gain/loss counts compare adjacent cumulative hypotheses; inspect individual
samples before attributing a gain to one feature. Partial walks retain
metadata but cannot count as complete. No original bytes exported. The last
row is a summary. A successful nonempty report does not mean every profile
passed. Output must be a new file outside the input directory. Unsupported
ZON envelopes and other platform layouts are not searched speculatively.

To accept a new production codec, reproduce exact spans on original PC inputs
and add an independently generated metadata fixture plus C# parity assertions.
Use the corpus census to select representatives of each newly observed type
and keep the reports private.

## World source graph and candidate profile checks

```powershell
dotnet run --project Tests~/Core -- --world-source-graph
dotnet run --project Tests~/Core -- --stage-definition-source-graph
dotnet run --project Tests~/Core -- --placement-source-graph
dotnet run --project Tests~/Core -- --scheduler-source-graph
python Tests~/Reference/check_world_table_profiles.py --selftest
python Tests~/Reference/check_world_table_profiles.py --root <extracted-candidates> --out <new-report.jsonl>
dotnet run --project Tests~/Core -- --world-retail-candidates <extracted-candidates> <new-report.jsonl>
```

The independent Python comparison checks 15 fixed-row candidate profiles and
COL nested candidate boundaries. It writes a digest, exact candidate verdict
and section spans per original file, never original bytes. The C# comparator
checks the same digests, outcomes and spans. A successful comparison only
establishes agreement on the framing hypothesis; semantic field validation,
resource path encoding and PC platform compatibility require independent
sample evidence. The report accepts original extensions or UnityMT's
`mt`-prefixed extraction extensions. Output is a new file outside the input
root. No accepted candidate is counted as a supported audited format solely
because it has an extraction extension. The existing extended audit also
compares typed GPL group and NAV triangle/link counts to their source nodes.

## Effects and procedural source profiles

```powershell
dotnet run --project Tests~/Core -- --effect-graph-source
python Tests~/Reference/check_effect_graph_profiles.py --selftest
python Tests~/Reference/check_effect_graph_profiles.py --profile e2d --root <samples> --out <new-report.jsonl>
dotnet run --project Tests~/Core -- --effect-graph-retail <samples> <new-report.jsonl>
```

For GPT, explicitly use `--profile ps3` or `--profile ps4`; run only as a framing
hypothesis, not as platform detection. The Python reference emits original
sample digests and candidate component, connection, index and span metadata,
not original dumps. The C# comparator verifies the same ranges and words.
The existing EFL parameter-manifest checks also compare typed records against
the source tree and original bytes. A matching report is not semantic or
runtime validation. The default GPT importer remains unspecified. E2D and GPT
are not added to the supported-format success census merely because candidates
match; use targeted archive type inventory and original examples first.

## Character and secondary-motion source checks

```powershell
dotnet run --project Tests~/Core -- --character-source
python Tests~/Reference/check_character_profiles.py --selftest
python Tests~/Reference/check_character_profiles.py --root <extracted-samples> --out <new-report.jsonl>
dotnet run --project Tests~/Core -- --character-retail <extracted-samples> <new-report.jsonl>
```

The reference walks fifteen candidate profiles and emits original sample digests,
framing verdicts and section windows. The C# comparator checks these same spans
without exporting original bytes. EDT header recognition is deliberately excluded
from exact-profile counts. A framing match does not establish PC compatibility
or semantic interpretation. Existing motion/gimmick original-fixture checks
also verify all newly persisted descriptor words against the original bytes.
No new candidate is counted as supported in the corpus audit solely because it
has an importer.

## Rendering source metadata checks

```powershell
python Tests~/Reference/check_render_annotations.py --selftest
python Tests~/Reference/check_render_annotations.py --mfx <original.mfx> --out <new-report.json>
dotnet run --project Tests~/Core -- --render-annotations <original.mfx> <new-report.json>
```

The independent annotation prefix audit emits the original MFX digest,
descriptor and value spans, string digests and named function targets, not
original string bytes. The core comparison checks those identities and ranges.
Run the existing shader-package, compiled-shader-package, material-source
and geometry-source checks as well. The original annotation count assertions
come from checkpoint 24, not newly executed retail validation. The generated
LUT and packed parameter tests cover synthetic bitfield/union behavior;
actual PC generated LUT, procedural binding and animation resources remain
required. No new renderer or shader execution is involved.

## PC compiled shader binding acceptance

Run the existing independent compiled-shader-metadata audit and C# compiled
shader package check with the paired original PC SPKG and MFX. The audit
also compares declared VS/PS slices against original CTAB register tuples and
MFX kinds/names/member starts. Expected 9,752 stage matches and 110,000
bindings come from independent original-file evidence, not synthetic fixtures.
The revised C# implementation must be rerun before claiming acceptance.

## Opaque ARC identity checks

```powershell
dotnet run --project Tests~/Core -- --arc-resource-identities Tests~/Reference/arc_resource_identities_expected.json
python Tests~/Reference/check_arc_resource_identities.py <correlation.csv> <new-manifest.json>
```

The manifest is metadata only, generated from the correlated PC inventory and native-ID
catalogue. The core check compares every exact ID/name/extension/status and verifies
opaque extraction suffix parsing, malformed names, typed extension stability and unknown
IDs. Unity acceptance must additionally exercise both existing extraction routes and
confirm that opaque source snapshots survive reimport. No file renaming or migration is
performed by the importer.

## Retail source corrections

Run the existing XFS, geometry and model source graph checks. WEP track correction is handled separately in the effects work. Re-run the XFS census on the same PC client, especially the 13 previously partial occurrences; code 35 is now accepted at exactly 12 bytes. The remaining `rQuestList` count disagreement is not relaxed. Re-run original TEX and MOD evidence comparisons from checkpoints 27–28. No projected shader or mesh behavior should change.

## Combined source acceptance

Run the synthetic commands from the core project together against the same
checkout before importing original resources. Run the independent reference
probes against original samples, then their corresponding C# comparators.
Do not treat a prior branch pass as acceptance of a combined checkout.
The retail acquisition establishes the earlier branch framing results; the
combined changes require recompilation and rerunning the suite.

For WAL v353 the independent probe retains the original count/EOF check with
33-byte rows. The earlier v352 profile remains 29 bytes. Run the world probe
and comparator on both original v353 payloads as well as the existing world
fixtures. No COL v114 field layout has been promoted.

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
NAV, WSI, SPK and GMD. These verdicts measure specific source gates, not native conversion
or semantic completeness. Existing format verdicts are unchanged. EAN requires the
exact entry/record walk; GPL requires the validated simple group table, including
zero groups. LMT checks bounded slot/track tables and source graph construction,
with candidate-key counts separate. NAV checks geometry and links, with unresolved
hierarchy bytes separate. WEP/WSI require the weather graph's complete flag. Audio
runs both the source graph/tree and the stricter importer metadata reader; a strict
rejection is reported separately as unsupported, not automatically diagnosed as a
new format variant or a bug. STQR may pass strict metadata while the source graph
retains the path pool. SPK requires the extraction ID gate, framed programs and
metadata; CTAB reflection coverage is counted separately. GMD requires the exact ARC type and PC v0x10302
message framing; counts of opaque strings, empty messages, resolved name offsets
and candidate message links are reported separately. A parser rejection at the
candidate revision is not proof of a corrupt retail file, since other layouts can
share the revision. Unknown revisions remain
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

## Targeted ARC type census

Use the exact ARC type IDs when acquiring samples for an unrecognised resource
family. The census reads archive indices across the selected section, opens
only archives with matching entries, and decompresses only matching entries.
It does not recurse into nested archives or scan loose files. An archive with
matching entries is still read into memory by the existing ARC reader.

```powershell
dotnet run --project Validation~/Harness -- type-census-selftest
dotnet run --project Validation~/Harness -- type-census --root <install> --out <report-dir> --types 133917ba 7d8f00bd
```

The command accepts eight-digit hexadecimal IDs, optionally prefixed with
`0x`. The per-occurrence JSONL reports relative archive/path, ordinal, type,
payload size, SHA-256, the first two little-endian header words (when present),
and the existing dispatch and audit recognition. Raw header words are not a
format or version interpretation. The summary retains zero-count requested
IDs, archive/index errors, payload errors and budget exclusions separately.
Use `--limit` for a bounded archive scan and `--max-bytes` to set the per-entry
compressed/decompressed byte cap (default 64 MiB each; not an archive memory
cap). Duplicate occurrences are not deduplicated. No payload is exported.
A successful scan of a limited section is not evidence of full-client absence.
Reports belong outside the repository. Synthetic selftest covers argument and
header metadata handling; a retail scan is necessary for format evidence.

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

The batch import uses the same active architectural scenery requirement as the Scene
Browser. The PowerShell wrapper refuses to start while the validation project is open in a
Unity process, and replaces the previous `stage-unity.json` before launching Unity, so an
earlier run cannot satisfy the completion check. A report written by the run is the
authority: it must carry the completion fields, match the requested stage identities and
report a successful batch exit status, and a failing stage is named with its own error. The
launcher's exit code is used only when the run wrote no report, because `Unity.exe` re-execs
itself and the launched process is not necessarily the one that did the work. Preserve
earlier reports outside the results directory before rerunning. This gate establishes
successful import execution, not visual fidelity or traversability.

Stage dependency recovery uses exact original typed identities for render SDL, MOD, MRL, direct SBC, requested light SDL, and supported PLT/GRS paths. For a missing local dependency, compare original source copies and the extracted payload; a mismatched case or type, conflicting copies, or incomplete index must not be accepted. Check that active scenery still gates the result and missing optional native resources remain diagnostic rather than guessed. Test with an already extracted project as well as a clean project; a stale file must not establish source closure. The existing outdoor fixture gate checks numeric resource types for every named architecture, collision, tree, grass, texture and scheduler sample. Verify that an unsupported PLT preserves source and does not abort scenery assembly. Check actual final stage lighting, each enabled original grass binding by identity (including missing or empty roots), and tree anchors, not just imported source assets.

Object-model recovery uses the original primary hash and type. The existing
`--hashed-resource-references` regression exercises the shared local/external identity
policy, including wrong type, duplicate copies, distinct-path hash collisions
and incomplete indices. The retail prop regression now uses the same typed
identity check. For a stage containing a missing local MOD or sibling MRL,
compare the recovered source paths and payload digests to the original
archives; ambiguous or invalid identities must not yield a substituted mesh.
For trees, compare saved mappings and actual PLT anchors, including an
existing custom mapping. Valid static geometry must survive MRL rejection;
a malformed object archive must not suppress other valid objects.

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

- Verify the actual SJA collision references in `st0100` region 05 with the existing
  `--outdoor` source gate, passing the original `nativePC/rom` directory as its optional
  fourth argument if the probe ZIP lacks the stage SJA. The original payload gate still
  runs without it and explicitly reports when the SJA check was skipped. The six retail
  SBC records in the reference manifest total
  7,230 vertices / 13,031 triangles for H and 22,519 / 38,629 for E. Import each family
  separately and None, with default prop collision settings, and inspect the active mesh
  collider identities and topology in `stage-unity.json`. All six original collision
  roots remain present; only the selected family should be active. A complete matched
  filename profile is a provisional H/E projection policy, not proof of gameplay masks
  or traversability. Inspect ground-level seams and raycast coverage before accepting it.
  The Scene Browser labels complete chunk selections explicitly and reports the actual
  active stage-collision topology, separately from prop collision. Reimport stability
  compares scenery, prop (including skinned anchors), vegetation, active colliders and
  lights, and a failed or changed reimport makes the batch unsuccessful. The report
  retains the second inspection on failure. Diagnostic rendering excludes inactive roots.
- For validated static MODs with rejected MRLs, retain native geometry with the MOD
  importer’s existing fallback materials. The historical placement survey identifies
  `om507692` (bad texture index) and `om507451` (duplicate material hash) as concrete
  MRL rejection cases. On a stage containing either, verify the exact MOD and original
  MRL source asset, rendered placement anchor, fallback only on unresolved material
  hashes, and retained explicit mappings. An invalid MOD remains source-only. Do not
  count a primary model hash of zero as failed model decoding; inspect the other
  authored references and archive contents. Rigid-model eligibility is unchanged.
- To check cross-archive MRL texture collection, use a clean project for st0100 region 05
  with regional props enabled. Inspect the original texture table and renderer slots for
  `om507220`, `om507200`, `om507250`, `om500080`, `om500110` and `om500180`,
  including `material_3df09cef` in `om507220.mrl`. Compare missing TEX paths, imported
  texture artifacts and material bindings before and after the extraction change. A material
  with no authored albedo binding is not an extraction failure. Check the exact active
  Standard slot diagnostics for absent source, native artifact or library binding.
  The effect lists of `om507110`, `om507382` and `om507383` reference shared
  `effect/tex/cm` textures; verify their exact source identities and copied payloads
  without requiring effect playback. Check that inn imports,
  existing overrides and repeat imports are unaffected. Conflicting copies, absent paths,
  and an incomplete index must not publish a guessed texture.
  Run `python Tests~/Reference/check_area_texture_dependencies.py --rom <nativePC/rom>`
  for a read-only original-path and payload-digest comparison of the reported objects
  and shared textures. `--selftest` uses synthetic records, not original game data.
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
- Outdoor cell props are validated for `st0100` region 05 only. The experimental option
  is available for other SJA regions, but their archive placement conventions and native
  results need separate retail acceptance. The existing source grid determines which cell
  archives are selected; global/selected-cell GPL identity inventory is reported separately
  from projected geometry. Verify that the Mysree baseline does not regress, then choose
  another populated SJA stage and compare its exact archive/placement identities to the
  scoped source collector before claiming coverage. Missing fully framed scoped GPL targets
  must resolve only through byte-identical exact typed copies; partial candidates and
  other-region links must not be followed. A collected LOT is not necessarily projectable.
  `dotnet run --project Validation~/Harness -- stage-source-closure-selftest` exercises
  the same regional inventory and archive selection used by the browser, using synthetic
  grid/group records, including global sentinel and exclusion of other/unassigned cells.
- The harness does not score LOT prefix coverage or source-tree completeness as parse
  successes.
- Reference agreement establishes decoding, not rendering. Visual correctness is a
  separate acceptance step.

## Targeted original resource comparisons

The type census can optionally acquire a private local sample set directly from
ARC directory entries. Map each exact selected numeric type to the intended
reference profile; this is a filename label, not a claim that its payload
frames. Rejected variants must be retained, not filtered out by dispatch.

```powershell
dotnet run --project Validation~/Harness -- type-census --root "<install>" --out "<new-private-directory>" --types 5ea7a3e9 3e356f93 2fc59f45 418ee289 7808ea10 14a7b5c9 --sample-profiles 5ea7a3e9:sky 3e356f93:stc 2fc59f45:wtf 418ee289:wte 7808ea10:rtex 14a7b5c9:wsi
python Tests~/Reference/check_environment_profiles.py --root "<new-private-directory>/samples" --out "<new-manifest.jsonl>"
dotnet run --project Tests~/Core -- --environment-retail-candidates "<new-private-directory>/samples" "<new-manifest.jsonl>"
```

Sample export is opt-in, requires a new directory outside the client, and is
bounded to 4,096 type/digest identities and 128 MiB of sample data. The census
reports every selected occurrence and its sample path (or null if excluded).
Type and digest are retained separately even when bytes match across types.
A zero-match scan is not acceptance. Keep sample bytes private and outside
the repository; commit only metadata and comparison results. Review per-type
coverage and exclusions, not just parity among the files that were exported.
