# Source representation

An importer's reconstruction must never be the only way to inspect its source. Every
importer therefore attaches a source graph — a serialisable index over the original bytes —
before it projects anything. The graph is independent of the generated prefab, and it is
what remains when projection is refused.

The rule throughout: the graph may say "unknown", but it must not invent structure. Unknown
fields stay opaque, unrecognised record variants stop the walk rather than being
resynchronised speculatively, and every node keeps the exact source range it came from.
Original bytes are stored once per file and read on demand, not duplicated per node.

## Inspector

Expand an imported asset in the Project window and select the **Source data** sub-asset;
spatial resources also offer an **Inspect source node tree** button. Nodes are searchable by
name, kind, value, status or projection. Selecting a node shows its exact source range,
field types, original values, resource path and paginated hex. Raw pages are read from the
imported file and checked against its stored SHA-256; reimport if it has changed.

Node status is explicit:

- `Decoded` — observed fields or framing are understood, not necessarily engine semantics.
- `Container` / `Framed` — hierarchy or object boundaries are known.
- `Partial` — known structure with unresolved data.
- `Opaque` — a known byte range, or an explicitly unknown-length offset, with unknown
  meaning.

A fully unsupported parser header produces a source-only main asset with a warning, never
a substitute prefab.

## Contract

- Source indices and IDs are stable, and source ranges are exact.
- Every known node stays inspectable regardless of projection outcome.
- Missing referenced assets and unsupported semantics do not erase source nodes.
- When strict parsing or known data validation fails, the source asset becomes the main
  asset.
- Adding a decoder means adding source-tree tests; Unity output is validated separately.

## Opaque ARC resources

Opaque extraction filenames retain the exact eight-digit ARC type ID immediately before
`.mtres`. Both the standalone ARC extractor and stage collector use this convention.
The source asset stores the numeric ID, catalogue class/extension candidates and evidence
status independently of payload parsing, together with its original byte snapshot. The
catalogue covers 333 observed PC IDs: 269 existing PC catalogue entries, 61 exact native-ID
candidates and three unidentified observed IDs. An unlisted ID stays unlisted; a catalogue
match does not activate a decoder or imply PC layout compatibility. Other opaque filenames
(such as an unsupported STI fallback) are not assigned a fabricated type ID.

## Models — MOD v210

`SourceDataAsset.modelGraph` retains header words, table offsets, material names, per-group
descriptors, bounded source vertex and index windows, unadjusted index values, recognised
per-group static position and UV arrays, and candidate rigid quantised position and slot
arrays. Both original matrix banks and all bone descriptor words are retained without
requiring a valid hierarchy, finite transforms or a rigid matrix relationship.

The complete original byte snapshot persists, including packed channels, unknown layouts,
group storage, padding and invalid envelopes. Channel expansion is bounded by the original
file size, so an overlapping or malformed descriptor can retain a raw window without
expanding its arrays. Unvalidated skeleton hierarchies fall back to flat bone records.

Survey: 93 unique v210 resources, 93 framed model tables, 559/559 bounded vertex and index
windows, 434 known static groups, 125 rigid-word groups, 9 framed skeletons, 67 bones,
9 distinct bounded layout/stride pairs.

## Materials — MRL v34

`SourceDataAsset.materialGraph` retains texture records, material descriptors, all bounded
command words and candidate constant spans, independently of the strict preview parser.
Texture links are one-based source-node references; unresolved indices stay numeric. Kind-1
offsets into the candidate payload link to shared spans rather than duplicating a constant
block per command.

Material data size at descriptor +8 bounds the payload starting at +52; kind-1 command
values are 16-byte-aligned offsets relative to that start, and candidate spans end at the
next distinct referenced offset or the bounded payload end.

Survey: 78 unique MRL v34, 237 bounded material payloads, 321 texture records, 5,919
commands (kind 0: 4,543; 1: 511; 2: 408; 3: 457), 511/511 kind-1 offsets bounded and
aligned, 511 candidate spans over 28,320 words, 233 payload ends equal to the next start or
end of file, 419 valid and 38 unresolved texture indices.

## Objects and placement — OMPP v69 and LOT v138

`objectGraph` retains the OMPP v69 original ID word and all thirteen observed serialised
path-hash/type pairs, including null references and the unaligned H/E collision slots at
+337 and +353. These are source records, not resolved dependency pointers; the graph does
not require a valid object ID, unlike the strict dependency resolver.

`placementGraph` retains the LOT header words, declared count, authored placement ID
(`index`), physical record ordinal, discriminator, exact byte span, identifier, identity kind byte, numeric object ID and
marker, and nine candidate transform words with a finite decode where available. A
nonfinite transform does not erase a framed record or the records after it. Expansion is
capped at 30,000 records; the complete bytes are retained even when expansion stops.

Shared `candidateLayouts` descriptors expose a read-only view of already framed records:
coordinate fields and selected object prefixes whose widths agree with the earlier DDON
LOT v117 serializer. Field names and interpretations are cross-version candidates, not
validated PC semantics. Each descriptor retains its relative offset, width and interpretation;
values are read on demand from the original snapshot when a record is selected. Noncanonical
boolean bytes and nonfinite float bit patterns remain visible. Enemy and warp prefixes stay
uninterpreted because their observed PC lengths differ. No record framing, identity guard,
projection eligibility or native class identity is inferred from these views.

Survey: 69 OMPP definitions with 183 nonzero typed references. Normal prop and
tree imports retain the direct auxiliary OMPP references before primary-model
projection, using exact authored hash/type and one matching local ARC entry.
The original inn-prop and Mysree-tree samples contain 88 such occurrences:
2 motion lists, 2 motion sound tables, 14 sound requests, 10 swing models,
3/5 rigid-body A/B entries, 5 secondary models, 3 additional resources and
20/24 H/E collision references. These are original resource identities, not
native behaviour. Unknown payloads use canonical opaque `.res_<type>.mtres`
asset names. Missing and duplicate references are diagnosed; no substitute
is selected. This local source-retention policy does not recursively collect
auxiliary dependencies or implement sound, breakage, swing or collision.
The complete stage source collector remains available for cross-archive closure.

`dotnet run --project Tests~/Core -- --object-auxiliary-sources <probe-directory>`
checks the same original census as `Tests~/Reference/check_ompp_references.py`
and exact local acquisition, including missing, duplicate and wrong-type controls.
 A separate five-bundle
LOT survey (293 distinct path/digest pairs) found 184 complete ordinal-only walks versus
282 with sparse authored IDs, and 130 versus 209 layouts meeting independent projection
framing checks (4,436 versus 7,120 placements). These are reference checks, not Unity
import results; see `Tests~/Reference/check_lot_sparse_ids.py`. Adding bounded variable NPC records and two fixed source-only object profiles frames all 293 sampled layouts (7,555 records) to exact EOF. Type 2 retains NPC ID, script string span and coordinate words; the changed 27-byte prefix remains opaque. Types 19/20 retain object IDs and earlier native field candidates. No new projection eligibility or script traversal is inferred. See `Tests~/Reference/check_lot_remaining_records.py`.

## Schedulers — SDL v22

`schedulerGraph` persists the header, original 32-byte track descriptors, name offsets,
object-parent candidates, bounded key/value storage windows, original key words and bounded
value candidates, typed finite float interpretations and candidate typed resource
references. Key words are not interpreted as timestamps. Per-track expansion uses the next
distinct offset as a conservative bound, requires exact fit for multi-key streams, and is
limited to 4,096 keys per track and 100,000 per file. String scans are capped at 4,096
bytes. Parent and count words are not given speculative hierarchy semantics.

Survey: 9 unique SDL resources, 1,534 descriptors and names, 86 object tracks, 1,404
candidate object-parent links, 1,436 bounded single-key value candidates and 27 bounded
resource strings. No multi-key tracks occur in the sampled corpus.

## Effects and procedural graphs

`effectRecordGraph` retains original EFL header/index/secondary words and canonical
block records, indexed original schemas/fields, internal references, paths, opaque
spans, and all already framed keyframe records. Failed offset walks can retain a
bounded raw EFL descriptor table without links. The original `effectGraph` remains
the canonical entry-to-block graph used by existing previews. EPV group/entry
records, EAN descriptors/record links and EFS candidate counts retain their
original snapshots; no new playback behavior follows.

`effect2dGraph` is the source-only E2D candidate envelope and shared-span reader.
`graphPatchGraph` is an explicitly selected PS3/PS4 GPT writer-profile graph with
raw component dump spans and source endpoint links. Both are candidate
representations; no PC ABI equivalence or runtime evaluation is asserted.
See [Effects](Effects.md) for profile limitations.

## Shared record-window access

World fixed and nested tables, character sections, E2D candidate fields and
NAV vertex access share the bounded `SourceRecordWindow` helper. A read must
fit the complete declared section, selected row and field before accessing
the snapshot. Multiplication is guarded by division against available bytes;
zero rows at EOF are legal. Format revisions, schema names, owner IDs and
candidate semantics remain format-specific, and existing serialized field
descriptors are retained. No new on-disk or Unity object layout is inferred
by the shared access layer.

## Additional rendering source metadata

MFX function records retain original annotation descriptors, scalar words,
string byte ranges, named default/reference links and native state CRC
candidates without activation. MRL retains command group and binding
candidates, generated LUT union fields and unresolved animation words.
SPK retains CTAB-corroborated PC stage slices, per-variant resource bindings,
original parameter words and unresolved flags; TEX retains cross-version logical format names
separately from storage. See [Shaders](Shaders.md) for evidence boundaries.
Existing source byte snapshots remain authoritative.

## Motion — LMT v67

`motionGraph` indexes every framed motion slot independently of a model, rest-pose match,
channel support or clip settings. Empty slots are explicit. Tracks retain the original
encoding, channel, flag and target bytes, weight and reference candidates, payload and
auxiliary offsets, and one-based links into canonical source nodes. Key links retain frame
indices and decoded values where established; compressed bytes and unknown descriptor words
remain accessible in the original snapshot. No keys are fabricated for unknown encodings.

Every framed track preserves its nine raw descriptor words; every motion preserves fifteen.
These are now typed arrays as well as source nodes. Original key spans, derived
frame deltas, constant-reference links, native encoding-name candidates and exact
shared descriptor/track/payload/quantization span owners are retained. Candidate
loop, base-transform, attribute and sequence/keyframe fields annotate the raw
motion descriptor without following unverified offsets.

`characterGraph` stores earlier-source candidate indexed windows for joint,
motion/IK, character palette, swing and deformation data, including variable
joint-order arrays and DWM per-LOD simulation buffers. All original bytes
remain in the snapshot; rows are paged on demand. Failed candidates expose
opaque bytes only. The EDT profile recognizes the header without traversing
its delegated payload. Three palette profiles additionally accept exact revision 35
with unchanged row framing as a retail-metadata-supported candidate. The
first IK resource pair is corroborated by inventory header words and an
independently matched target path/type. The opt-in collector reports only
lookup candidates from bounded IK and model/texture/preset palette fields
when the second word matches the expected numeric ARC type. No candidate
triggers extraction; reversed/mismatched words remain unresolved. No native
simulation is created.
See [Motion](Motion.md) for profile details and limitations.
Survey: 3 LMT resources, 13 slots, 169 tracks, 60 keyed tracks, 48,444 encoded key bytes.

## World relationships and candidate tables

`gplGraph` indexes complete PC v70 group records, including the observed spatial group profile. It preserves all 512 slot words, nine allocation words, exact group and child spans, stage/group/split words, priority/flag candidates, and counted activation shapes, life-area lists and kill shapes. Empty-name type-1 area records retain raw scalar and four-lane vertex words with exact source offsets. Other names, shape tags and unsupported counts remain unframed; only the bounded first child-list candidate can be exposed after a failed extended walk. Unknown condition fields remain opaque. No guessed group boundaries. `completeFramed` distinguishes complete groups from the older zero-shape `simpleFramed` profile.
Empty 2064-byte zero-group files are complete. The existing source collector follows corroborated same-stage global LOT paths. With an explicit validated SJA region, it also follows complete GPL children whose original X/Z cell belongs to that region. Other-region, unassigned-cell and other-stage links are reported separately and not followed; an out-of-grid coordinate counts as unresolved. No activation or unscoped subdivision traversal. A LOT bounded prefix retains its original unresolved
record header and terminal EOF extent candidate. Known object identities in that
prefix can lead to an exact typed OMPP resource independently of projection.
The collector verifies all indexed copies of an exact original path/type before
publishing a dependency, checks LOT identity against the OMPP payload, and uses
one directory index for paths and hashes. Incomplete index, missing/ambiguous
matches, seed failures and decoder issues are explicitly reported; known-edge
closure is not full-stage coverage.

`navigationGraph` indexes the existing validated NAV v33 geometry walk, without copying
the vertex stream: header words, name/count fields, indexed vertex windows including
three extra bytes where present, per-triangle attribute/area/flag/float words, original
corners and complete six-word link records. Link targets are source-node identities;
the consecutive-edge pair comparison is diagnostic only, not a portal/adjacency or
NavMesh rule. The spatial hierarchy tail is still opaque. Rejected NAV walks still
fall back to opaque source bytes.

The SJA source graph includes a 256-entry raw grid-byte histogram, counts of unassigned
and unresolved cells, and per-region grid and neighbour candidate relationships. Missing,
incomplete, duplicate and self targets are retained, not repaired. The OMPP graph
retains five separate offset hypotheses at +120/+152/+168/+176/+184 with raw hash/type
words and expected class/type comparisons. These never enter the strict 13-slot object
dependency resolver.

`zoneHeaderGraph` retains the candidate ZON broad-phase mode, category attributes,
shape tags and mode-dependent group/global grid counts only when the earlier-source
memory description ends exactly at the first supported XFS schema found by the existing
walker. The header view does not establish full ZON payload framing or change schema
selection. Shape payloads, contents associations, extension frames and grids remain
unresolved. No AreaHitShape tags are substituted for ZON tags.

`worldTableGraph` is a source-only candidate representation for 15 fixed-row resource
profiles and a nested COL profile. The original snapshot, row windows, original
field names and candidate kinds/offsets are preserved; the inspector pages rows
without creating one node per field. Shared TBL and version/count-only envelopes
are dispatched by exact ARC type ID and compatible header, never generic TBL sniffing.
A candidate layout is exposed only when counts, revision and exact EOF agree; no
partial row interpretation is promoted on a failed profile. COL preserves nested
index, geometry and node suffix rows, with attack rows opaque. The reconstructed
Season 2 field semantics remain unverified in retail Season 3 PC bytes.
Raw resource-path pairs are not resolved as dependencies. No collision, lighting,
NPC, occlusion or gameplay projection consumes these candidate records.

The original PC COL v114 bounded single-node profile is separately framed from
v110. In the inn-prop bundle, all 13 original `rObjCollision` resources have
zero or one opaque 19-byte index row, one 73-byte geometry row, a 16-byte node
suffix and zero attack rows. The nested node and attack headers carry matching
original identity words, independently verified against the exact ARC path hash
and the authored OMPP collision pair. Keep those original header spans and words.
The geometry/suffix field names remain earlier-source candidates; unsupported
counts, changed headers or unmatched EOF retain opaque source bytes. The OMPP
records for om511150 and om522590 have no primary model or effect provider but
link these original collision resources. No collider is synthesized.
`ObjectParameters.ResolveObjectCollision` exposes the exact original local ARC
entry independently of primary-model availability. It requires the authored
hash/type pair, one local match and COL magic, but does not gate source
retention on the v114 framing profile. Unknown COL revisions remain retainable;
absent, ambiguous and wrong-type dependencies never select a guessed entry.
Normal prop import calls this source acquisition before the primary-model gate,
retains the original COL asset, and reports the number of authored references
retained. This does not create a collider or change the existing H/E SBC mapping.

```powershell
python Tests~/Reference/check_col114.py <ddon-inn-props.zip> --expected Tests~/Reference/col114_expected.json
dotnet run --project Tests~/Core -- --col114-retail <ddon-inn-props.zip> Tests~/Reference/col114_expected.json
```


## Spatial schemas — XFS v15 and ZON

Retail `rCnsIK` evidence supports property code 35 (`TYPE_FLOAT3` native name) at exactly 12 bytes. The production walker accepts that width and retains the three original words as a fixed-width payload. No IK value evaluation is introduced. The earlier serializer profile probe remains a historical baseline comparison. The independent strict fixed-value walker also accepts code 35.

`xfsGraph` indexes the bounded XFS v15 traversal: header words, class descriptors, field
ordinals, exact descriptor words, name-node links, object IDs and type indices, original
tags and sizes, nested object and property links, property count words (including
zero-length arrays), and links to canonical value nodes. Object and property nodes link back
to their schema definitions. Markers and typed resource values are indexed separately; no
marker is assumed to be an object reference.

The inspector offers separate serializer candidates from the original PC CLASSDATA
declaration and DDON PS4 native serializer: tag bit 0 is the instance flag, bits
1–15 the schema index, bits 16–31 the object ID. Under that interpretation
0x0000fffe is a null candidate and zero can name object zero, not necessarily null.
A marker with a unique matching recovered ID and schema index is displayed as a
candidate only; duplicate IDs, missing definitions and mismatched types do not
produce links. A matching definition does not establish PC reference semantics.
The class word is shown as low-15-bit property count, init bit and upper reserved
word; the property packed word as low-15-bit width of its upper half and disable
bit. These are native-declaration views, not changes to the PC framing rules.
All original words, opaque marker status and schema links remain unchanged.
Nonzero reference-only tags remain unsupported by the current PC traversal.
The PS4 pointer-width frame size is not applied to PC data.

Already framed fixed-width value nodes carry their original property code. The inspector
shows signed candidates for types 8, 9 and 10 alongside unchanged unsigned bits, and reads
32-bit words from the retained snapshot for word-sized or larger fixed elements. Float
bitcasts include nonfinite values and all original lanes. For types 19, 45, 47, 48, 49 and 57 these are
candidate views of opaque payloads, not matrix, geometric or curve semantics. U64 values
are read as unsigned 64-bit integers; the snapshot preserves all eight bytes.
Fixed-width handling for types 7, 8, 19, 21, 45, 48 and 49 requires the exact descriptor
width observed in the PC corpus (8, 1, 64, 16, 16, 80 and 48 respectively). These widths
are candidate codecs pending independent retail frame validation. Do not infer arbitrary
widths from descriptor defaults. To validate these candidate rules independently, select
original extracted standalone XFS samples exercising all seven codes, then run:

```powershell
python Tests~/Reference/check_xfs_fixed_candidates.py --root <sample-dir> --out <manifest.json>
dotnet run --project Tests~/Core -- --xfs-retail-fixed <sample-dir> <manifest.json>
```

The reference manifest records source digests and exact object/property spans, not payload
bytes. A successful run requires every candidate code to occur in complete retail streams.
Keep the samples and generated manifest local until reviewed.

XFS field names are bounded NUL-terminated byte ranges. Valid UTF-8 is exposed as text;
other byte sequences remain opaque with a deterministic display label. The original name
offset and NUL-inclusive length are retained on field metadata and the name node. Names
with unknown encoding do not stop object traversal, and display labels do not establish
field identity (class and ordinal links do). No legacy encoding is guessed. Empty,
unterminated, overlapping or out-of-schema name ranges remain invalid. To validate against
retail files with previously rejected names, run:

```powershell
python Tests~/Reference/check_xfs_name_ranges.py --root <sample-dir> --out <manifest.json>
dotnet run --project Tests~/Core -- --xfs-retail-names <sample-dir> <manifest.json>
```

An optional external JSON class candidate catalogue can be selected as a TextAsset in the
XFS source Inspector. It is a read-only view: exact numeric hash matches decorate class
and object labels, participate in tree search, and display their evidence on selection.
No names are persisted into imported source graphs, no lookup affects parsing or projection,
and the selection belongs to the current Inspector session. Unknown IDs remain unnamed.
The JSON schema is `profile` (nonempty string), `entries` (array of objects with `id`,
`registeredName`, `evidence` strings). IDs are eight hexadecimal digits with no prefix;
duplicate IDs are rejected. Import the metadata file into the local project's Assets and
select it explicitly; no catalogue is bundled with the package. A name from another build
is a candidate, not evidence of native layout compatibility.

The graph additionally persists the original type vocabulary and shared cross-version
dynamic-width candidates alongside raw descriptor words, separate candidate serializer
bitfields, marker records with optional unique definition candidates, and custom parameter
counts and exact NUL-inclusive spans for the already framed 0/2 resource subset.
The two-string framing is retained even if either string is not UTF-8; the resource
node stays opaque and does not expose a dependency lookup. Exact parameter spans
are preserved independently. No new custom count is accepted.
Zero parameters is not equivalent to a proven null resource; the explicit null/empty
pair is a separate candidate. Native property attribute names annotate the serialized
low byte only, not full native flags or mode eligibility. None of these views changes
PC traversal, canonical node status or resource loading. Already framed 64-byte
type-57 values additionally preserve both eight-word Hermite banks with an X/Y
candidate view from the native declarations. No sorting, clamping, evaluation or
discard of unused slots is performed. Unsupported custom counts,
nonzero reference tags and other unverified codecs still stop the walk.

The original byte snapshot is attached for XFS and ZON, including unsupported envelopes,
outer prefixes and tails. Only the first embedded XFS stream in ZON is framed.

Survey: 43 streams (33 XFS plus 10 ZON), 345 class descriptors, 1,547 field descriptors,
1,716 objects, 7,698 properties (95 empty), 11,609 array elements including 127 object
markers and 114 nonempty resource values.

SDL source metadata includes candidate native header fields, property type byte,
binding role and original parent/union words. Each retained key has candidate
24-bit frame/8-bit mode. Kinds 7, 10, 12, 14, 15 and 16 can retain additional
fixed-span value candidates (8, 8, 4, 4, 4 and 64 bytes) with exact key and value
windows, preserving the existing single-key subset. Reference/string offsets,
zero/null candidates and unresolved targets remain separate from canonical
source words. No native callback, object creation, interpolation or playback
is added.

## Weather — WEP v3 and WSI v7

`weatherGraph` persists the WEP signature/version header and seven counted curves (including empty index 0) with each original ten-word
key record — time-like values, two packed colour words and seven scalar bit patterns. Framing
and observed time-order validity are separate. Nonfinite floats retain their exact bits and
finite neighbours stay inspectable. Unknown count boundaries stop the walk, retaining prior
curves and an opaque remainder. Expansion is capped at 50,000 keys per resource. WSI retains
original class and path string ranges, the flag byte and eleven scalar words; invalid UTF-8
or an unrecognised class/path does not prevent retention of a bounded payload.

Survey: 5 resources, 28 curves (four empty), 120 keys, 851 scalar words.

## Audio

`audioGraph` preserves SAR v17 headers (signed BGM IDs, flags, original equaliser float
bits), REVR v1 preset IDs and original words, STQR v2 wave and request records, SRQR v3
request records and bank-offset entries, and SBKR v4 program descriptors, variable-length
element paths, element words and bus records. Invalid path offsets, nonfinite scalar words
and duplicate preset IDs do not erase already framed records. SAR tail tokens are scan
candidates, not framed emitter properties; STQR path-pool bytes remain opaque except
referenced strings.

Survey: 48 SBKR (129 programs, 398 elements), 31 SRQR (286 requests, 66 bank references),
2 SAR (29 scanned references), 1 REVR (75 presets), 4 STQR (116 waves, 297 requests).

## Vegetation — PLT and GRS

`vegetationGraph` retains PLT group descriptors and nine-word point arrays as indexed
windows, and for GRS the 8-byte vertex array, all eleven original words per cell, and the
unresolved template tail with scan-derived texture tokens. Typed accessors read the retained
snapshot directly, and the Inspector pages the arrays rather than allocating a node per
vertex. Invalid transforms or cell coverage do not erase framed records; truncated arrays
retain their bounded prefix. Expansion is capped at 100,000 descriptors.

Survey: 1 PLT (19 groups, 5 empty, 1,096 points); 8 GRS (239,100 vertices, 1,509 cells,
55,632 opaque tail bytes, 16 texture token occurrences).

## Stage definitions — STI and SJA

`stageDefinitionGraph` retains STI's framed reference prefix, including class markers and
empty strings, and separately tagged scan-derived path tokens. The unresolved tail and
unsupported revisions remain in the byte snapshot. One observed sample (`st0160`) has eleven
empty prefix strings, no `rStartPos` marker and a 163-byte unresolved remainder; it is not
promoted to a supported scene.

SJA retains the four coordinate words, the signed grid as an indexed byte window, the
declared count, each bounded region including the additional trailing region, all twelve
path slots, sixteen neighbour slots (including 255), the unknown word and the 85-byte tail
window. Framing is independent of finite coordinates and valid grid or neighbour
assignments. String expansion is bounded to 4,096 bytes; STI scans retain at most 10,000
candidates.

Survey: 4 SJA with 93 declared and 97 actual regions, 14,250 grid cells, 1,164 path slots
(334 nonempty) and 1,552 neighbour slots; 3 STI framed prefixes plus the partial `st0160`,
47 framed strings and 38 scanned path occurrences.

The selected Mysree region 05 SJA metadata, sound and effect slots have original
ARC joins to PLT (`0x3efa7724`), SAR (`0x2243c1dc`) and EPV (`0x12191ba1`)
respectively. The matching slot/path families retain a class/type candidate and
the original string span in the persistent graph; no class string is fabricated.
Unknown naming profiles remain untyped. The selected-region collector consumes
the same class classifier and exact source ranges, with no automatic traversal
of other regions. The reference fixture records the three original target
ordinals, sizes and SHA-256 digests.

```powershell
python Tests~/Reference/check_sja_region_references.py <probe-directory> --expected Tests~/Reference/sja_region_references_expected.json
dotnet run --project Tests~/Core -- --sja-region-references-retail <probe-directory> Tests~/Reference/sja_region_references_expected.json
```


## Collision and textures — SBC and TEX

`CollisionSourceGraph` persists SBC header words, part and BVHC descriptor and node
windows, and triangle, vertex, material and link arrays. Arrays are indexed views over the
imported snapshot; the inspector pages records and shows original local indices, normals,
material indices and attribute words without requiring valid projection. Unknown BVHC
framing stops expansion.

`TextureSourceGraph` persists all bounded face and mip offset words, original header and
cube metadata words, known-format expected lengths, and candidate payload spans between
consecutive offsets. Unknown formats retain offsets and bytes without an invented pixel
decoder. A complete size chain is a framing statement, not a guarantee of GPU format or
face orientation.

Survey: 53 SBC resources, 163 parts, 35,643 BVHC nodes, 75,780 triangles, 45,545 vertices,
113 material records and 71,213 links, all exactly framed; 232 TEX resources with 2,150
face/mip offsets and 230 exact known-format size chains, one each of `0x0A` and `0x27`
remaining unsupported for pixel projection.

## Shader-bound graphs

An explicitly assigned MFX source asset links shader package records to material records,
model attributes and material selections. Those bindings are described in
`Documentation~/Shaders.md`; they are optional metadata, not conversion configuration, and
never replace the raw MRL or MOD bytes.

## Budgets

Every graph that expands a variable-length structure has an explicit cap so that a malformed
file cannot exhaust memory: 30,000 LOT records, 4,096 SDL keys per track and 100,000 per
file, 100,000 vegetation descriptors, 50,000 weather keys, 4,096 bytes per scanned string,
10,000 scanned STI candidates, 100,000 records for fixed audio tables. Reaching a cap stops
expansion; the original bytes remain.

## Reproduction

```powershell
python Tests~/Reference/check_model_source_graph.py <archive-dir>
python Tests~/Reference/check_material_source_graph.py <archive-dir>
python Tests~/Reference/check_lot_source_records.py <archive-dir>
python Tests~/Reference/check_ompp_references.py <archive-dir>
python Tests~/Reference/check_scheduler_source_graph.py <archive-dir>
python Tests~/Reference/check_motion_gimmick.py <archive-dir>
python Tests~/Reference/check_xfs_source_graph.py <archive-dir>
python Tests~/Reference/check_weather_source_graph.py <archive-dir>
python Tests~/Reference/check_vegetation_source_graph.py <archive-dir>
python Tests~/Reference/check_stage_definition_source_graph.py <archive-dir>
python Tests~/Reference/check_geometry_source_graph.py <archive-dir>
python Tests~/Reference/check_sound_resources.py <archive-dir>
python Tests~/Reference/check_spatial_sound.py <archive-dir>
```

The C# counterparts are the `--*-source-graph` commands in `Tests~/Core`.

## Localisation — GMD

PC v0x10302 uses 20-byte indices and 256 32-bit buckets if indices exist. The source tree retains the header, package name, original index/hash words, all bucket words, bounded key-name pool and ordered messages, including empty strings. Original bytes are attached. Name offsets resolve only to exact name starts; message and link indices are explicit candidates, not executed hash chains. Invalid UTF-8 remains opaque and does not invalidate framing. Language ID is retained without assuming text language. Other profiles and malformed boundaries fall back to opaque source. No runtime translation, lookup across files or writing is implemented.

Validate with `dotnet run --project Tests~/Core -- --gmd-source`, then generate an independent span manifest from local original samples using `python Tests~/Reference/check_gmd_spans.py --root <sample-dir> --out <manifest.json> <relative-files...>` and compare with `dotnet run --project Tests~/Core -- --gmd-spans <sample-dir> <manifest.json>`. No original strings or payloads in the manifest.

### Stage closure acceptance (read-only CLI)

The validation harness runs the same collector and region seed selection as Unity. No Unity install or scene projection is required. The report separates resource identities, digest and size, framed LOT records, fully framed GPL groups, extended first-group candidates, incomplete index, unresolved edges and decoder failures.

```sh
dotnet run --project Validation~/Harness -- stage-source-closure-selftest
dotnet run --project Validation~/Harness -- stage-source-closure --root <install> --stage st0322 --out <new-output-dir>
dotnet run --project Validation~/Harness -- stage-source-closure --root <install> --stage st0100 --region 5 --out <new-output-dir>
dotnet run --project Validation~/Harness -- placement-evidence --root <install> --section rom/stage --out <new-output-dir> --samples-per-bucket 3
```

The placement evidence pass reports every reached LOT/GPL occurrence and selects digest-distinct examples of unresolved LOT stop types/terminal lengths and extended GPL counter masks/group-count classes. Add `--payloads` only for a private local acquisition; it exports bounded original sample payloads under digest filenames (512 samples / 32 MiB maximum). Never commit original game bytes. Output paths must be new and outside the install. The directory scope is top-level PC ARC; nested archives are not included. The synthetic encrypted fixture generator is optional and uses Python cryptography only to regenerate the test data, not to run Unity or the C# harness.

### Environment dependency follow-up

Framed PLT tree group IDs now generate typed OMPP candidates even when a later
point array is truncated; empty groups do not trigger dependencies. The exact
OMPP header identity is checked for both LOT and PLT. Bounded GRS texture tokens
remain scan-derived typed candidates; unframed template bytes are not decoded.
Known original class names map to explicit retail ARC type IDs, including render
target textures and weather resources, not just filename extensions.

Dependency copy verification reopens one ARC directory and reads only the exact
matching encrypted payload blocks. It preserves all duplicate entries and checks
case, numeric type, compressed/decompressed limits, zlib framing and Adler-32.
Seed reading is unchanged. Complete GPL nonzero split links use the original PC-corroborated Z-before-X filename convention. The collector promotes only selected-cell links within the explicit SJA scope to required typed identities, verifying all indexed copies before publication; without scope they remain lookup-only. Unframed first-group prefixes retain both orientation candidates and cannot grant traversal. The closure summary separates global and selected resolved counts, excluded cells, out-of-grid links and candidate-only path reports. The original Mysree fixture has 107 region cells, 35 cells with GPL references, all 84 referenced nonzero LOT paths present, 654 global links (198 present), 1422 other-region links and one unassigned-cell link; the absent 456 global enemy layouts are a probe-bundle limitation. See `Tests~/Reference/check_region_gpl_closure.py`. The original global layouts and their dependencies are not spatially pruned.

### Redundant path evidence and typed ambiguity

Collection suppresses a path-only token scan only when an independently typed
field describes the same original path at the same starting byte and covers the
scan's entire byte range, with exactly one numeric type. Both source observations
remain in the source tree and detailed reference list. A different source offset
is not redundant merely because its path text matches. STI token scans can carry
an exact original class identity when a recognised adjacent NUL-terminated class
string precedes the path; these are candidates, not a decoded tail schema.
Remaining multi-type matches list their numeric type and dispatched path, without
choosing a target. No additional sector archives are seeded by these rules.

Original Mysree `st0100.arc` STI ordinal 18 contains the same stem at offsets
48 (`rStartPos`) and 411 (`rLocationData`). The latter joins exact ARC type
`0x68bfa317`, ordinal 17, `lcd` payload, independently corroborated by the
class hash. Keep both distinct typed edges; the existing `.mtlcd` candidate
profile does not establish the location table's runtime semantics. Reproduce
with `python Tests~/Reference/check_stage_location_reference.py <st0100.arc> --expected Tests~/Reference/stage_location_reference_expected.json`
and `dotnet run --project Tests~/Core -- --stage-location-reference-retail <st0100.arc> Tests~/Reference/stage_location_reference_expected.json`.


Adjacent recognised STI class/path candidates retain the separate class string offset and length, the candidate ARC type word, and the original path span in the persistent stage definition graph. Resource collection consumes those same fields rather than rescanning the class token. Unknown classes remain untyped; this does not establish the framing of the remaining STI tail or its runtime semantics.

### Authored lighting and shadow units in SDL

The scheduler source graph includes a lighting-unit index into its canonical
tracks. Class identity uses the original kind-2 descriptor hash, not the
authored unit name. The initial catalogue covers nine class IDs observed in
original retail SDLs plus two earlier-native point-light identities. Nested
kind-5 bindings retain their original ownership; cycles, unknown owners and
out-of-range parents are not attached to a recognised light. Each unit keeps
its original track and the indices of all owned property tracks, including
unresolved values. This is an index, not a second decoder or a Unity light
projection. Original key words, class references, colour lanes, masks, resource
paths and timing remain canonical in the scheduler graph.

Independent reference fixture: `Tests~/Reference/lighting_sources_expected.json`.
Extract `effect/sdl/li/s_li_cm` from `st0124_nonfreq.arc` as
`st0124_nonfreq_1.sdl` (the st0322 copy has identical bytes), and
`scr/sky/st_model_sdl` from `title.arc` as `title_8.sdl`.
Use a private directory containing these two extracted original resources:

```powershell
python Tests~/Reference/check_lighting_sources.py --root "<samples>" --out "<new-manifest.json>"
dotnet run --project Tests~/Core -- --lighting-source-retail "<samples>" Tests~/Reference/lighting_sources_expected.json
dotnet run --project Tests~/Core -- --scheduler-source-graph
```

The independent descriptor walk found 10 light/shadow/fog units and 96 owned
tracks in these two distinct SDLs. This establishes original class-hash and
parent relationships, not light attenuation, units, active runtime state,
shadow scheduling or visual equivalence.

Primary stage lighting uses a separate original fixture. In White Deer Inn,
`st0322.arc` entries 6 and 9 contain 3 and 15 recognised lighting/fog/shadow
units (18 and 249 owned tracks). In Mysree Forest, `st0100_05.arc` entry 19
contains 42 recognised units and 729 owned tracks. The five additional
class identities are corroborated by the original kind-2 hash and their
independently calculated class-name hashes: `uHemiSphereLightExt`,
`uColorFogExt`, `uDayNightPointLight`, `uBlinkPointLight`, `uPointShadowExt`.
Postprocessing filter classes remain general tracks; class identity is not
an assertion of native units or runtime light projection.

Extract these three exact entries as `st0322_6.sdl`, `st0322_9.sdl`,
`st0100_05_19.sdl`. Verify independently with:

```powershell
python Tests~/Reference/check_stage_lighting_sources.py --root "<samples>" --expected Tests~/Reference/stage_lighting_sources_expected.json
dotnet run --project Tests~/Core -- --lighting-source-retail "<samples>" Tests~/Reference/stage_lighting_sources_expected.json
```


### Retail aligned SDL timelines

Original title SDL v22 files have multi-key kind-6 and kind-16 streams in which
the 4-byte frame words end before an adjacent 16-byte-aligned value array.
The source graph admits a narrow candidate only for these two observed kinds:
1–15 zero bytes between the key words and the next (value) offset, exact
declared value array size, bounded key count. No search or assumption about
nonzero gaps. Existing exact-span and static candidate policies remain.
Every accepted track separately indexes any remaining key/value storage bytes.
The strict source tree consumes the same graph's multi-key candidates;
the preview projection still uses the original strict reader.

The independent reference walk over five distinct original SDLs found six
aligned tracks, 24 keys, and 52 zero-suffix bytes; changing any suffix byte
rejected that candidate. Four five-key tracks hold 64-byte colour-curve
payloads (RGB and individual channels), and two two-key tracks hold the
original WeatherTime Full integer words. These are source values only, not
time-of-day interpolation or tone mapping semantics.

Use the metadata-only fixture `Tests~/Reference/sdl_aligned_keys_expected.json`
and extract the five original resources by ARC ordinal (st0124_nonfreq.arc
0/1, title.arc 0/4/8), naming them `<archive_stem>_<ordinal>.sdl`.

```powershell
python Tests~/Reference/check_sdl_aligned_keys.py --root "<samples>" --out "<new-manifest.json>"
dotnet run --project Tests~/Core -- --scheduler-aligned-retail "<samples>" Tests~/Reference/sdl_aligned_keys_expected.json
dotnet run --project Tests~/Core -- --scheduler-timeline
```
