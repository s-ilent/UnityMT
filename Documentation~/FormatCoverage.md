# Format coverage

What UnityMT can read from a Dragon's Dogma Online PC installation, what it projects into
Unity, and what it only makes inspectable. Status is stated per format; measured acceptance
rates over the full client are in `Documentation~/Validation.md`.

Three levels are distinguished throughout:

- **Projected** — decoded and turned into editable Unity assets.
- **Inspectable** — decoded into source data or editor metadata, without projection.
- **Unsupported** — recognised or unrecognised payload retained as opaque bytes.

| Format | Signature | Status | Projected output |
|---|---|---|---|
| ARC | PC ARCC v7 | Projected | Extraction to original resource paths |
| MOD | v210 | Projected (static, quantised rigid, opt-in clips) | Mesh groups, materials, prefab, optional skeleton and motion clips |
| MRL | v34 | Projected (preview) | Material library and generated materials |
| TEX | 2D BC1/BC3, some cubemaps | Projected | `Texture2D` with source mip chains |
| STI | v0x109 | Projected (partial) | Stage prefab, collision choice |
| SJA | v19 | Projected (regional) | Region prefab, tree anchors, grass cells |
| SDL | v22 | Projected (partial) | Renderers, static point lights, single-key atmosphere, source tree |
| LOT | v138 | Projected (selected types) | Placement anchors and prop mappings |
| OMPP | v69 | Projected | Object dependency resolution |
| SBC | — | Projected | Collision mesh |
| PLT | v2 | Projected (preview) | Tree anchors, fixed LOD preview |
| WAVE | PC ADPCM | Projected | `AudioClip`s with sampler loop metadata |
| GRS | 0x0fd0 | Inspectable, opt-in preview | Grass tiles with preview shader |
| XFS | v15 | Inspectable | Schema, object frames, value stream |
| ZON | — | Inspectable | Category, first embedded schema, sound index |
| EFL/EPV/EAN/EFS | PC Season 3 | Inspectable, preview | Effect source records, atlas rectangles, single-entry preview |
| E2D | 0x20120306 candidate | Inspectable candidate | 40/40 unique PC payloads match candidate unit/index framing in independent reference; fields unverified |
| GPT | 0x90428 candidate | Inspectable candidate | Explicit PS3/PS4 writer profiles; absent from surveyed PC client |
| WEP/WSI | v3 / v7 | Inspectable | Weather curves and texture reference |
| WTA | v17 | Inspectable (source-only) | Four retail states, 24 phase arrays, 95 commands; no interpolation |
| WTL | v12 | Inspectable (source-only) | Three parameter rows and six cloud model records |
| WTE | Native candidate ID | Inspectable candidate | Guarded environment-source profile |
| SKY/STC/WTF/RTEX | Native candidate IDs | Inspectable candidate | Guarded environment-source profiles; no projection |
| LMT | v67 | Inspectable, opt-in clips | Motion tracks, rigid prop clips |
| COL | v114 bounded single-node PC profile; v110 earlier-source candidate | Inspectable candidate | Nested index/geometry/node windows; other v114 variants opaque |
| RBD | — | Unsupported | Opaque payload retained |
| FMD, MSD, MSL, STS, WAL, LCD, NMP, NCI, NCS, NSP, STA, OMP, OCC, ALI, ELI | Earlier-source profiles | Inspectable candidate | Guarded source-only table windows; WAL v353 rows opaque |
| JEX2, JNT_INFO, JNT_ORDER, MOT_FILTER, MOTPARAM, IKCTRL, CAIP, EDT_*, SWM, DWM | Earlier-source profiles | Inspectable candidate | Guarded source-only table windows; EDT header-only |
| ACH, ACV, ALP, AMR, BLOW_SAVE, CDA, CDARATE, CDL, CDL_PAWN, DAMAGE_SAVE, DAMAGE_SPADJ, DJA, DJA_PAWN, ERO_ADDTIME, SBV, CRS, FNG, FNI, FNL, CSL, SLM, IR_ADJ, IR_ADJ_PL, OSP, WPN_OFS, EQUIP_PRESET, FEDT_JNTPRESET, TCO, HMPRE, HMEQ, HMEPARAM | Earlier-source profiles | Inspectable candidate | Guarded source-only table windows |
| NAV | v33 | Inspectable | Framed geometry and links, no NavMesh |
| GPL | v70 | Inspectable (partial) | Group framing, no composition |
| SBKR/SRQR/STQR/SAR/REVR | — | Inspectable | Editor-only metadata assets |
| MFX/SPKG | — | Inspectable | Shader and compiled-program source data |
| GMD | PC v0x10302 | Inspectable | 40/40 retail span fixtures verified by independent Python and C# |
| Unknown signatures | — | Unsupported | `.res_<type>.mtres` opaque asset |

## Container — ARC

PC ARCC v7. Managed Blowfish in ECB mode with DDON little-endian word order, and zlib or
raw Deflate with exact output length and Adler-32 verification. Archive directories are
validated as they are read; the streaming index read is checked against the in-memory
parser by the harness.

The `.arc` importer creates a text index only. Extraction is a separate explicit command
that writes resources at their original paths, refuses to overwrite differing content and
skips identical files.

## Geometry — MOD v210

Static models use 20-, 24- and 28-byte vertex declarations. Positions are three floats,
UVs are candidate half-floats, and decoration 0x03 carries packed normals; declaration 0x43
additionally carries a packed tangent basis. Triangles are list topology.

Group addressing is `ByteOffset + (BaseVertex + SourceFirst + i) * Stride`, with 16-bit
index windows rebased into a flattened array. Group ranges must tile the vertex buffer
without gaps or overlaps.

Vertex layout is selected by the 32-bit mesh layout hash at descriptor +0x14, not by the
declaration byte, because several layouts share a declaration and differ in UV placement:

| Layout hash | Stride | UV offset | Notes |
|---|---:|---:|---|
| `0x207d6037` | 24 | +16 | |
| `0xd8297028` | 24 | +20 | |
| `0x5E7F202C` | 28 | +20 | Recovered from the inn prop corpus |
| `0xA8FAB018` | 20 | +16 | Declaration 0x03/0x43, finite half UVs |
| `0xB0983013` | 12 | — | Declaration 0xC3, no established UV layout |

Unknown layout hashes fail explicitly instead of projecting speculative vertices. Packed
channels are exposed as raw four-component UV channels 2 and 3; they are not vertex colours.
Source normals are used by default when they validate, with calculated normals as fallback;
source tangents are experimental and off by default.

Skeletal models are inspected but not skinned. Quantised rigid models are a separate,
opt-in path: a shared row-vector decompression matrix is validated across the sample corpus
and rebuilt as single-weight `SkinnedMeshRenderer`s. Large static models with 16-bit index
windows are supported.

## Materials — MRL v34

Generated LUT, shader-default texture and procedural command distinctions
are native-derived source candidates, not newly supported projection paths.
MFX annotations and SPK packed parameter views preserve original metadata;
native texture names do not change TEX conversion policy.

Texture records, material descriptors and bounded command words are exposed on an
editor-only `MaterialLibrary`, and generated materials carry the original name hash as
their identity. The low 12 bits of the command count are meaningful; upper flags remain
uninterpreted.

Generated materials are previews, not reconstructions. They bind the primary albedo and
normal slots, keep `_NUKI` albedo as alpha-test cutout, and otherwise use Unity's Standard
shader. The original shaders are not reproduced. Parameter payloads and unparsed data stay
in the source `.mrl`.

External material remaps are keyed by the stable material hash, and original materials
remain as fallbacks for unmapped slots.

## Textures — TEX

2D BC1 and BC3 with raw compressed mip chains retained; no transcoding. Observed formats are
`0x14`, `0x18`, `0x19` and `0x1f`. `0x13` is BC1, `0x0e` is a single-channel float lookup
table (512 finite values in 0–1), and `0x28`/`0x2b` use provisional BGRA32/BC3 mappings
derived from related MT Framework tables. Cubemaps are six-face `0x14` with 108 metadata
bytes after the header and face-major mip offsets.

Colour space is a heuristic: `_BM` and `_NUKI` default to sRGB, everything else to linear.
Observed `_NM` textures are DXT5nm-compatible — red and blue constant 255, alpha and green
carrying the two components — and stay linear with compressed mips untouched.

Unsupported face counts produce a diagnostic text asset rather than a fake texture.
Cubemap orientation, colour space and the `0x28`/`0x2b` PC mappings need visual
confirmation.

## Stages — STI

The observed `v0x109` layout has a model reference, filter type and value, six collision
slots, an optional navigation slot, an optional occluder, and a start position marker. The
optional records are parsed separately with boundary validation rather than assumed
present.

Stage transforms are treated as identity. Later fields are not structurally decoded, and
the sample with an unresolved 163-byte remainder is not promoted to a supported scene.
A stage whose parser fails can still be previewed if its SJA is valid, with a visible
warning.

## Stages — SJA

v19 carries four coordinate words, a signed region grid, a declared region count and one
record per region with twelve path slots and sixteen neighbour slots. The declared count
excludes a final region record: strict decoding walks `n + 1` records and requires exact
end of file. Empty trailing regions are valid and inspectable.

Region selection drives outdoor previews: the region's render scheduler, metadata and
collision paths come from the region record, and world X/Z in centimetres are mapped to grid
cells by `floor((coord - origin) / cellSize)`.

Unsupported SJA envelopes still produce an inspectable source asset. Grid aliasing and tail
semantics beyond the additional record are not interpreted.

## Schedulers — SDL

v22 chains 32-byte track descriptors with bounded key/value spans. Single-key tracks drive
the current projection: static render models, point lights, filters, and the single-key
fields used by the atmosphere preview. Multi-key tracks are exposed as bounded candidate
key words but are not evaluated; there is no timeline, interpolation or animation playback.

Mode 7 objects are special-draw models. The shared policy activates `ScrBaseModel` in mode 7
and leaves other mode-7 objects opt-in. This is a partial interpretation of the draw bits,
not a complete one, and it is why a second model can appear inactive.

## Placement — LOT

v138 records are framed by exact size, identity kind and marker. Projection accepts the
observed type 6 (193 bytes), type 8 (104), type 40 (100), type 1 (82), type 3 (86),
type 4 (109), type 5 (104) and type 7 (109) records, with identifier offsets and candidate
transforms at the positions recorded for each type. Identity, nonnegative strictly increasing authored placement ID (not array ordinal), sentinel, finite
transform and exact end-of-record checks are mandatory; the walk stops at the first unknown
or malformed record rather than resynchronising.

Type 2 NPC records are inspectable: a bounded NUL-terminated event-script path follows the NPC ID, then a 27-byte opaque prefix and the observed `Npc` coordinate tail. Original sampled lengths are 88, 116 and 117 bytes. Types 19 (112 bytes) and 20 (104 bytes) retain object identities and candidate fields corroborated by the earlier navigation and heal serializers. These three types are source-only; they do not grant projection. A partially decoded layout can expose its prefix for inspection but never emits GameObjects, and never grants projection.

Positions are centimetres converted to metres. Euler interpretation is provisional, and
rotation order still needs visual verification. Props are mapped from OMPP hashes, not from
names.

## Object parameters — OMPP

v69 records are 406 bytes. Resource references are pairs of a little-endian `uint32`:
the complemented CRC32 of the backslash-separated resource path and the exact ARC index
type. Both words are compared against decrypted directory entries, never against a bare
filename.

Thirteen path/type pairs are observed, including the primary model at +12, collision at +20
and +337/+353, motion list at +28, effect provider at +60 and sound request at +68. All 183
nonzero references in the sample corpus resolve uniquely.

## Collision — SBC

Exact original partition topology, face-normal verification, partition-local index rebasing,
per-triangle material index, and attribute TSV/CSV metadata. The collision prefab carries no
renderer. Original masks and sidedness are unverified, and both H and E layers are kept
separate rather than blended.

## Vegetation — PLT and GRS

PLT v2 supplies tree anchors as nine-word points grouped by descriptor. The fixed LOD
preview uses the observed eight-bit high field of the word at offset 4 in the primitive
record: bit 0 near, bit 1 middle, bit 2 far. Models without the requested level fall back to
the nearest available lower bit; 916 of 1,096 sampled trees require that fallback at the
third level. Distances and automatic switching are not implemented.

GRS `0x0fd0` supplies one cell per anchor with an 8-byte vertex array and eleven words per
cell. The optional preview builds one quad per anchor with a source texture and the package
shader; it is unlit, approximate, and disabled by default. Packed corner bytes are
consistent with 0/17/34/51 and byte 4 varies per quad, but template dimensions, corner
expansion and shading are unresolved.

## Navigation — NAV

v33 geometry and links have a shipped source-tree decoder and independent reference evidence: 2 samples, 5,968 vertices,
8,681 triangles and 22,614 links. 156 links do not satisfy the shared-edge assumption, so
ordinary adjacency must not be assumed and no NavMesh is generated.

## Gimmicks — GPL

v70 group framing is established for all 13 original probe files: 1,365 groups, 2,209 child entries, 492 life areas and 1,195 empty-name type-1 extruded area records. The 81-byte simple suffix is the zero-shape case of counted activation, life and kill lists. Original shape words, vertices, height/bottom and concavity fields are preserved; remaining condition fields are opaque. All 293 available LOT paths join exactly once, including 84 nonzero subdivisions in Z-before-X filename order. Other shape profiles remain unresolved. No activation simulation or scene projection is implemented.

## Retail source evidence

The opaque ARC importer exposes a 333-ID metadata catalogue reconciled by exact IDs:
269 existing PC catalogue entries, 61 cross-version native candidates and three
unidentified observed IDs. These are identities only, not additional decoded formats.

A full Season 3 PC acquisition indexed 33,698 readable archives (119 empty
placeholders), 557,649 resource occurrences, 139,100 unique payloads and 333
ARC type IDs. Two scanners agreed. The original acquisition report found
40/40 GMD and 187/229 world-table span matches against the C# and Python
readers, and 40/40 E2D frames in the independent Python probe. These are
framing results, not field semantics or Unity acceptance. The bounded single-node
COL v114 PC profile frames 13/13 original inn-prop collision resources; other
v114 variants remain unresolved. The earlier v110 layout is not used for PC index
or nested header framing. WAL v353 has
two observed files matching 8 + 33*count; the new reader exposes opaque
33-byte rows, not an extrapolated v352 layout. The revised WAL parser still
requires original-fixture comparison. GPT and OMP were absent in the surveyed
PC client. WTL and WTE are present under exact native candidate IDs despite
the earlier catalogue missing them.

## World source candidate profiles

Exact type IDs and compatible headers recognize these earlier Season 2 source
profiles; only exact count/EOF matches expose typed candidate row windows.

| Profile | Revision | Candidate row bytes |
|---|---:|---:|
| FMD | 18 | 41 |
| MSD / MSL | 0 / 0 | 25 / 4 |
| STS | 0 | 9 |
| WAL | 352 / 353 | 29 / 33 (v353 opaque) |
| LCD | 16 | 33 |
| NMP / NCI / NCS / NSP / STA | 0 / 2 / 5 / 1 / 0 | 12 / 8 / 22 / 9 / 4 |
| OMP | 56 | 351 |
| OCC | 3411 | 65 |
| ALI / ELI | 1 / 3 | 44 / 32 |

COL candidate v110 has nested 7-byte index, 73-byte geometry and 16-byte
node suffix records, plus 275-byte opaque attack row candidates. A size match
is not proof of field semantics, resource-path encoding, runtime ownership or
PC compatibility. The original v114 single-node profile has a zero/one 19-byte
opaque index, 12-byte identity-bearing node and attack headers, one 73-byte
geometry and 16-byte suffix, and zero attack rows. Earlier field names in the
size-matched geometry and suffix are candidates only. No new scene conversion
is implemented. FMD/MSD/MSL/LCD
require the full 32-bit revision word to match; this is a conservative candidate
header assumption, not proof of a native field width.

## Additional fixed source tables

The same bounded table graph exposes earlier-source field candidates for
achievement, area rank, combat adjustment, furniture, enemy configuration,
equipment presets, facial joints, weapon offsets and cursor offsets. Exact
ARC identity, full revision, count and EOF are required for these extensions.
Inventory size/count agreement corroborates row widths, not the revision or
field semantics of individual retail files. OSP v37 is an opaque 30-byte row
candidate, separate from the earlier v23 field mapping.

| Profile | Earlier revision | Candidate row bytes |
|---|---:|---:|
| ACH | 3 | 4 |
| ACV | 2 | 14 |
| ALP | 5 | 804 |
| AMR | 4 | 9 |
| BLOW_SAVE | 2 | 8 |
| CDA | 1 | 8 |
| CDARATE | 1 | 8 |
| CDL | 17 | 26 |
| CDL_PAWN | 2 | 12 |
| DAMAGE_SAVE | 2 | 16 |
| DAMAGE_SPADJ | 2 | 4 |
| DJA | 9 | 64 |
| DJA_PAWN | 2 | 16 |
| ERO_ADDTIME | 1 | 8 |
| SBV | 2 | 24 |
| CRS | 65 | 324 |
| FNG | 1 | 13 |
| FNI | 1 | 12 |
| FNL | 1 | 14 |
| CSL | 1 | 16 |
| SLM | 2 | 12 |
| IR_ADJ | 1 | 8 |
| IR_ADJ_PL | 1 | 8 |
| OSP | 23 / 37 (opaque) | 30 |
| WPN_OFS | 3 | 132 |
| EQUIP_PRESET | 7 | 4 |
| FEDT_JNTPRESET | 256 | 40 |
| TCO | 272 | 20 |
| HMPRE | 7 | 19 |
| HMEQ | 3 | 44 |
| HMEPARAM | 10 | 92 |

No gameplay, equipment or animation simulation is implemented by these readers.

## Effect, weather, motion and shader formats

These have dedicated research documents: `Documentation~/Effects.md`,
`Documentation~/Motion.md`, `Documentation~/Sound.md` and `Documentation~/Shaders.md`.

## Character and secondary-motion formats

JEX2, JNT_INFO, JNT_ORDER, MOT_FILTER, MOTPARAM, IKCTRL, EDT_MUSCLE, CAIP,
EDT_COLOR_DEF, EDT_VOICE_PAL, EDT_MOD_PAL, EDT_TEX_PAL, EDT_PSET_PAL, SWM
and DWM have guarded earlier-source candidate profiles. EDT is header-only.
These are inspectable candidates, not verified retail PC format support.
Retail inventory sizes corroborate unchanged candidate row widths for
EDT_MOD_PAL, EDT_TEX_PAL and EDT_PSET_PAL at apparent revision 35; exact
revision-word and count/EOF guards apply. Full retail byte parity remains pending.
See [Motion](Motion.md) for revisions, row widths and limitations.

## Reproduce the corpus audit

```powershell
dotnet build Validation~/Harness/Validation.csproj -c Release
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out <out>
```

The audit requires the retail client. Its measured results are in
`Documentation~/Validation.md`.


## Retail weather-state and parameter tables

WTA v17 (ARC type `7e7111a3`) and WTL v12 (`735d81fa`) have guarded
source-only profiles. The original retail WTA from weather.arc frames four
states, 24 phase arrays, and 95 commands at exact EOF. Each command preserves
its DTI, begin/end frames, eight enable and eight disable stage words, and
subclass-specific original fields. PC v17 ordinary sound commands include a
terminated resource path before the hash/type pair; random sound and EPV
commands retain the fixed pair. Unknown DTI stops framing; no resynchronisation.
The original WTL from title.arc frames three parameter rows and six cloud
model records, retaining fog, sound and model references. Named fields follow
the earlier serializer evidence; no runtime interpolation or shader mapping
is inferred from the frame match. Other WTL samples require local comparison.

Reference acceptance from private extracted samples:

```powershell
python Tests~/Reference/check_weather_tables.py --root "<private-sample-directory>" --out "<new-manifest.jsonl>"
dotnet run --project Tests~/Core -- --weather-source-graph
dotnet run --project Tests~/Core -- --environment-retail-candidates "<private-sample-directory>" "<new-manifest.jsonl>"
```

The independent walk reports original record spans, reference slots and hash
pairs without embedding payloads. On the two original samples, 2/2 frames and
12,163 truncation cases were checked; all 87 resource pairs matched their
expected numeric type, and all 54 explicit sound paths matched the stored
CRC. C# parity and Unity import remain separate acceptance steps.
