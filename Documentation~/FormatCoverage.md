# UnityMT format coverage — 0.4.34

**Goal:** complete environment reconstruction, with original authored placement, resource references and editable Unity-native assets. Visual fidelity to MT Framework is optional; shader/art direction belongs to the artist. No mandatory runtime scripts for the default PC VRChat export. This is not a claim of full-client support. Counts are from the supplied research samples, not a complete corpus. The local Codex v0.4.7 audit is recorded below separately; v0.4.10 has not been corpus-tested.

Stages: **reference** = binary audit against supplied data; **preview** = partial Unity implementation, not necessarily runtime-tested; **pending** = no functional Unity output. White Deer Inn architecture and furnishings have been confirmed in Unity on earlier versions. All additions in 0.4.9 require a local Unity gate.

| Format / signature | Current coverage | Required for completion / exit gate |
|---|---|---|
| ARC | PC ARCC v7; directory and checksum validation | Corpus-wide variants; dependency inventory and duplicate policy |
| SLT / GMD | 561 numeric stage joins; local translated CSV | Direct SLT/GMD reader; unknown/debug stages, area/spot context, variants |
| MOD | v210 static subset; index windows, seven layout hashes, selected packed vertex declarations; skeletal hierarchy, matrices and remap inspection | All static variants; full vertex semantics; skeletal meshes, LOD/pass masks |
| MRL | v34 observed material bindings, raw commands, external remaps | Shader family maps, parameter semantics, all texture slots, stable override tests |
| TEX | 2D BC1/BC3 mip chains; DXT5nm; 0x13, 0x28, 0x2b, 0x0e previews; BC1 cubemaps | Cubemap orientation/colour space and metadata; confirm 0x28 and 0x2b PC mappings; remaining formats/arrays/flags |
| STI | Partial stage reference prefix | Complete dependency graph, transforms, effects/audio/weather, version coverage |
| SJA | v19 grid and region records; region preview; opt-in Lestania static LOT projection | Complete regional assets, transitions, distant terrain, mixed LOTs, independent prefab configurations |
| SDL | v22 tracks, single keys, static models and point lights; explicit directional/ambient/fog preview | Typed object graph, all supported property encodings, animation curves, hierarchy, particles, audio and light controllers |
| LOT | v138 selected static placement records; validated mixed-layout prefixes inspectable | Other record types, conditions, rotation validation, NPC filtering, outdoor cell layouts |
| OMPP | Primary model and two collision hashes | Secondary renderables, skeletal models, effects, sound and state logic |
| SBC | Original partition topology for observed samples | Collision masks/sidedness, original physical material properties |
| NAV | Python reference decoder only | Native graph asset, optional Unity NavMesh output, links and traversal |
| PLT | Tree anchors and fixed LOD mask preview | Original tree transform conventions, automatic LODGroup/culling, foliage wind |
| GRS | v0fd0 packed anchors/cells; opt-in billboard preview | Original template positions, UV/size/yaw semantics, shader attributes, culling, lighting and wind |
| SWM | Tree-associated; role unresolved | Identify from engine loader and validate fields |
| XFS | v15 schema envelopes, 33 standalone and 10 embedded; sound reference index | Type registry, references, schema/version handling; reuse for audio, weather, doors and other objects |
| GPL | Gimmick placement pending | Record structure and stage placement/conditions |
| ZON | Envelope/category and layout count; embedded XFS schema and sound reference index | Shape/transforms, trigger semantics; audio generation and occlusion |
| SCC / SAL / SCPX | Stage connections, adjacency, custom parts; pending | Stage linking, modular assembly, variant selection |
| RIFF WAVE | Mono MS ADPCM decoder + AudioClip importer; loop metadata | Native parity and playback gate; stereo/other codecs, exact loop trimming, streaming |
| SBKR | v4 program/element/bus records; clip-linked asset | Cue-to-wave binding, random variations and gain/pitch |
| SRQR | v3 132-byte request records and bank links; raw playback fields | Playback and trigger rules |
| STQR | v2 stream/request tables and wave path references; no playback | BGM/stream relationships and looping |
| SAR | v17 header and typed reference index; no playback | Authored emitters, areas, source IDs and attenuation |
| REVR | v1 75 preset records, source parameters and output levels | Preset parameters, Unity reverb zones |
| EPV / EFL / EAN / EFS | EFL tagged offsets, shared spans, six named layout candidates and typed source references; EPV partial; playback pending | Effect references, emitter types, curves, textures, particle systems and timing |
| LMT | Constant tracks and encoding 4/5 vector key inspection; explicit candidate rejection diagnostics; no playback | Clips, track types, skeletal and rigid transforms |
| COL / RBD | Additional collision / rigid body pending | Confirm types, collision and physics settings |
| SKY / WSI / WEP / WTL / WTF | Sky/weather debug definitions; no Unity reconstruction | Authored curves, sky, fog, time of day and weather profiles |
| SPK / MFX | Shader bytecode/metadata extracted | Reference for semantics, no requirement to port original shaders |
| OCC | Occlusion pending | Bounds/occluder geometry, optional Unity occlusion baking |
| GMD / MGST / LCD / unknown signatures | Unresolved or metadata | Identify environment-relevant resources; report unsupported variants |

## Milestones and gates

1. Catalogue: all named stages available, unknown stages explicitly labelled; reliable search and distinct internal IDs.
2. Geometry/placement: every stage's render hierarchy and required prop models resolved, with reasons for unsupported resources; original collision and all relevant static vertex attributes preserved.
3. Vegetation: outdoor cells and distant scenery, tree LODs, grass template geometry and shader-ready data; measured VR performance.
4. Typed XFS/SDL: general resource graph, typed references, animation and scheduler property handling. No per-stage hacks for known format variants.
5. Sound: samples -> banks -> sound requests -> emitter transforms -> zones/reverb. Validate at least one inn and an outdoor region; preserve loop regions, attenuation and playback semantics. Do not place all samples as guessed emitters.
6. Effects: EPV/EFL/EAN/EFS dependency graph, particle primitives, curves and original textures; validate fire, waterfall, dust, smoke and ambient effects.
7. Environment: weather, sky, light curves, cubemaps, author-editable materials; optional scene transition and interactions.
8. Completion gate: corpus-wide parser/dependency matrix, explicit unsupported features, actual Unity batch import/reimport tests, visual comparisons, VRC performance and preservation of artist assets.

Maintain both this register and machine-readable corpus results; counts must distinguish *parsed*, *resolved*, *assembled*, and *locally verified*. A parsed header or an empty prefab is not full coverage.

## Local corpus audit (Codex, v0.4.7 baseline 21a6e98)

Reported by the local validation agent; raw JSON reports and harness are not included in this package. 33,698/33,817 archives (34.81 GB), 199,735 resources; 1,113 stage definitions, 15 Unity batch stages. No rendered images inspected.

| Finding | Baseline observation | v0.4.10 action / gate |
|---|---|---|
| STI | 154 model-bearing definitions rejected; SJA path blocked, including st0100 | Exact empty-navigation variant fixed using supplied st0100; SJA selection no longer depends on STI success. Other STI schemas remain unsupported; report warnings. Rerun full stage audit. |
| SDL | Mode 7 hid 110 of 122 groups in st0620/st0623 | Shared provisional policy retains ScrBaseModel in mode 7, leaves previous special-object behaviour elsewhere. Verify both stages and White Deer Inn. |
| MOD | 7,893 non-finite half failures, 133 non-effect, 65 models across 39 stages | Improved diagnostics (group, vertex, declaration, stride, channel, raw word and offset). No change to UV decoding or validation; need representative payloads. |
| TEX | 0x13 4,391; 0x28, 0x2b, 0x0e; 1,108 cubemaps | Pending payload/layout/format validation; do not infer BC2 vs BC3 by byte count alone. |
| ARC | 119 not read | Pending failure classification. |
| Unity | Ten named inns, reimport and remap survival; props matched source resolution in 12/13 stages | Preserve harness, rerun against current revision. Outdoor, visual, grass/audio gates remain outstanding. |

Note that stage counts from the earlier 508-stage directory inventory and this 1,113-definition audit have different scopes and must not be treated as equivalent denominators. Recompute catalogue coverage against the current local client inventory.

### DD36 source inspection

XFS first value stream framing now independently validated on 43 samples (1,716 object frames, 127 markers). XFS, ZON, SDL and LOT expose an editor-only source tree with explicit opaque ranges; other formats remain to be migrated. See [SourceRepresentation.md](SourceRepresentation.md). This is structural coverage, not complete semantic or runtime coverage.

## 0.4.14 follow-up to Codex corpus audit

The 26-resource 0.4.12 research bundle contains eight MOD/MRL pairs, four STI and six TEX samples. Independent Python checks: all 18 targeted parser fixtures pass (33 MOD groups, 3,996 vertices, 5,669 triangles, 62 texture face/mip payloads). The full corpus and C#/Unity gates remain pending. All 119 unread archives were zero-byte placeholders according to Codex.

- MOD: select UV offset using the 32-bit mesh layout hash at descriptor +0x14, not the declaration byte. In particular 0x207d6037 (stride 24) stores UV at +16; 0xd8297028 (stride 24) stores UV at +20. No invalid-half clamping. Unknown hashes now fail explicitly rather than projecting speculative vertices. Packed channel semantics remain incomplete; UV1 on 32-byte effect layout remains provisional.
- STI: parse optional filter, six collisions, optional navigation, optional occluder, then verify rStartPos. Four supplied variants pass; complete stage structure still pending.
- TEX: 0x13 BC1, 0x0e RFloat (512 finite values from 0 to 1 in the LUT), provisional BGRA32/BC3 mappings for 0x28/0x2b based on related MT Framework format tables (https://github.com/RandomTBush/RTB-QuickBMS-Scripts/blob/master/Textures/CapcomMTFrameworkSwitch_TEX.bms). Six-face 0x14 cubemaps have 108 metadata bytes after the header and face-major mip offsets. Preview uses source face order and Unity's default cubemap colour space; orientation and colour must be tested locally. No compressed payload transcoding.
- MOD, STI and TEX expose Source data subassets. Unsupported files preserve an opaque source node; supported model groups, stage prefix and texture faces/mips are inspectable.

## 0.4.15 — Non-audio source inspection

13 resource extensions route to the metadata importer (11 newly recognised ARC extensions plus existing NAV/GPL). NAV v33: 2 samples, 5,968 vertices, 8,681 triangles and 22,614 links framed; 156 links fail the prior shared-edge assumption. No Unity NavMesh projection. EAN: 14 samples, 90 entry descriptors and 473 records framed (32 and 24 bytes respectively); record semantics unresolved. EFL/EFS: 32 files with verified header/payload length; 299 effect/sky path candidates across EPV/EFL/EFS/WSI, 296 have matching stems in the research corpus, not necessarily exact typed dependencies. OMPP 69: known ID/hash fields and opaque remainder. GPL, LMT, SWM, COL, RBD, WEP, WSI expose signatures/raw ranges only (WSI also candidate texture paths). MRL adds source tree for material records and commands. No effect, weather, animation or physics projection added. Legacy raw resources require explicit ARC re-extraction; browser collection and arbitrary unknown resource inspection remain pending.

Next horizontal gates: complete scheduler/XFS typed reference registry and stage graph; effect primitives and animation channels; weather and lighting; collision/physics, nav hierarchy, gameplay placement; model skeletons and LMT. Keep all source nodes independently of projection.

## 0.4.16 — Effects, weather, scheduler source structure

Reference corpus: 63 resources (31 EFL, 18 EPV, 4 WEP, 1 WSI, 9 SDL). EFL v0x20120306: 292 tagged entry descriptors, 1,168 primary references, 256 secondary offsets, 1,013 distinct offset-derived parameter spans across files, 27 trailing spans. EPV v22: 58 groups, 34 effect-list references, all record boundaries validated for observed EFL-backed variant; unknown parameter payloads retained. WEP v3: six counted curves per file, 120 keys total; 40-byte records contain time-like millisecond values, two packed colour words, seven finite scalar values. WSI v7: typed texture reference and 11 floats; semantic order unresolved. SDL v22: 1,534 tracks, 1,436 paired key/value streams with bounded spans; 9 verified target-light links, 8 observed empty wind references, 9 16-float payloads, 8 command words. Existing static projection unchanged. No animated effects, sky or weather projection; EAN, EFS and multikey SDL semantics remain outstanding. Importer versions advanced for source-tree changes; Inspector can select typed dependencies that have already been imported, but no automatic extraction or new dependency tracking was added.

Regression: `python Tests~/Reference/check_effect_weather.py <research-bundle-dir>` and `dotnet run --project Tests~/Core -- --effect-weather Tests~/Reference/effect_weather_expected.json <research-bundle-dir>`. Python reference passed on 63 fixtures; C#/Unity execution pending.

## 0.4.17 — Source graph collection and motion/gimmick inspection

Optional scene-browser collection traverses recognised typed references and explicitly labelled candidates from seeded stage archives, decoded STI / selected SJA region, SDL, MRL, XFS/ZON, EPV/EFL/EFS/WSI, SAR, SRQR and SBKR. The collector lazily indexes local ARC directory tables when a stem is missing, avoids revisiting resources, reports unresolved references and decoder failures, and aborts on conflicting collected payloads or explicit resource/memory limits before extracting. Unknown signatures retain original bytes under `*.res_<type>.mtres` (new opaque source Inspector). This naming is currently specific to the source-graph collector; existing raw files are not migrated. Source-only collection is independent of the scenery validation gate. No claim of a complete graph: unparsed fields, object-ID and hash-only links, outdoor cell LOT projection and unverified archive naming variants, streamed music and other unknown reference types remain outstanding. The opt-in pass may index the entire client, consume up to 1 GiB of retained payloads, and import large numbers of resources; transient archive buffers and Unity artifacts are additional. The report records collected resource edges, not Unity artifact success; existing extracted files are protected by the normal no-overwrite policy.

LMT v67: 3 samples, 13 motion slots, 169 36-byte track descriptors, 60 encoded key spans (48,444 bytes summed). Motion header/descriptor/track offsets and key spans validated; compression, frame count meaning, auxiliary data, target binding and AnimationClip reconstruction remain pending. GPL v70: 13 samples, 6,656 index/flag slots, 1,365 high-bit flags with matching declared counts. Gimmick records after the table remain opaque. No scene projection changes. Python `check_motion_gimmick.py` passes; C# `--motion-gimmick` regression added but not executed here. Graph collector requires local Unity testing; no full corpus graph audit was run.

SJA: source Inspector now exposes all cells, regions, reference fields and neighbour slots for supported v19 files, irrespective of selected projection region. Unsupported SJA envelopes now preserve an opaque source representation. No SJA parser acceptance changes.

For the observed Lestania convention, selected-region LOT archive collection uses SJA grid row/column (`stNNNN_ZZmXXn.arc`) plus the shared `00m00n` layout. All 35 non-global LOT archives in the Mysree probe correspond to region 05. This is collection only, not prop assembly; other stage naming variants remain unverified.

### 0.4.18 update
Eight skeletal MOD fixtures expose 65 bones and 130 matrices; skinning and matrix interpretation remain pending. LMT exposes 109 constant track candidates. Lestania region filtering selects 115 supported source placements in the Mysree sample; actual object models and Unity projection require local validation. See `SkeletonRegion.md`.

### 0.4.19 preview update
EPV has per-entry position candidates, checked against the Mysree grid (13/13), and explicit prefab remapping/anchor authoring. EFL candidates are associated with containing parameter blocks (264/264). SDL has explicit static atmosphere authoring; original lighting/particle equations, triggers and complete transforms remain pending. See EnvironmentPreview.md.

### 0.4.20 update
EAN: 473 normalized atlas rectangles decoded and packed origins/sizes exposed (14 files); optional Inspector crop preview, manual texture binding, coordinate unit/orientation/timing unresolved. LMT: 20 tracks using encodings 4/5 expose 1,747 quantized vector keys, accumulated frame deltas and provisional scale/bias values. Other encodings and native AnimationClips pending. EFL: 188 distinct common 192-byte spans exposed at word/float-candidate level, no particle behavior projection. See [AtlasMotion.md](AtlasMotion.md). Python audit passed on 48 files; C# and Unity execution pending.

### 0.4.21 — DD55
EFL named schema overlays recovered from PS4 debug information and compared against PC samples: 292 entry descriptors, 188 generator blocks, 256 joints, 270 candidate particle prefixes, 129 candidate frame-life blocks, 145 candidate movement prefixes. Joint index and unit quaternion checks pass across 31 EFL resources. Original data and unknown tails preserved; no automatic simulation. See [EffectParameters.md](EffectParameters.md). Python audit passed; C# and Unity testing pending.

### 0.4.22 — DD56: EFL reverse references
Each unique parameter span now exposes incoming entry/slot numeric type references and joint table indices. Retained DD55 manifest audit (not original binary revalidation): 31 files, 1,424 references, 1,013 referenced spans, 148 shared spans, no mixed role/type spans. Particle tags observed: 0,1,2,4,5,6,7,8,10,20,23; generator 1,2; life 1,7; movement 0,1,2,3,8. No enum names or new runtime semantics inferred. Existing schema overlays and projections unchanged. `python Tests~/Reference/check_effect_manifest_usage.py` runs without game assets; C# regression extended but not executed (SDK absent). Original research archives and DWARF still required for subclass decoding. Importer revision 8 triggers reimport of affected metadata assets.

## DD57 — v0.4.23

Encoding 4/5 candidate expansion now checks the node budget before adding nodes and reports rejected interpretations on the existing opaque payload. No change to accepted key values, frame timing or projection. Synthetic C# checks cover valid and malformed records without game assets (`--vector-diagnostics`). Native execution pending; original binaries and debug symbols unavailable.

## DD58 — v0.4.24
Skeletal MOD source inspection now reports both storage-order matrix product residuals against identity, in double precision. This is a numerical diagnostic, not a bind-pose or coordinate-convention inference. Static mesh projection and UV settings unchanged. Synthetic C# checks (`--matrix-relationship`) cover inverse and noninverse translation pairs; native execution pending. Original sample matrices are not retained in the reference manifest, so no corpus residual measurements are claimed. MOD importer revision 12 triggers reimport.

## DD59 — v0.4.25
SDL multi-key tracks now expose bounded fixed-width candidate key words and values for kinds 6/8/9/11/13 only when both inferred spans fit exactly. Raw offsets, unknown payloads and existing static projection are preserved; no timestamp, interpolation or multi-key resource semantics inferred. Expansion capped at 4,096 keys per track and 100,000 per file. Synthetic C# cases (`--scheduler-timeline`) added; execution pending. SDL importer revision 7. Original corpus and debug symbols unavailable.

## DD60 — v0.4.26
WEP source trees now expose per-curve first/last inferred millisecond keys and exact schedule equality across the six curves. Empty and unequal schedules are supported without assuming shared timing. Retained manifest audit: four resources, 120 keys, 60 matching unordered curve pairs (all pairs within each file). This is metadata evidence, not fresh binary verification; no channel identities, interpolation, wrap rules or rendering projection inferred. `python Tests~/Reference/check_weather_schedules.py` passes; existing EFL manifest audit passes. C# corpus checks extended, execution pending. Metadata importer revision 10 triggers reimport. Original corpus, DWARF and SDK remain unavailable.

## DD61 — v0.4.27
XFS/ZON object frames now expose original tag and declared size words as child nodes; marker nodes retain numeric values, and the stream summary reports unique IDs, sequential traversal IDs and marker count. The retained manifest audit (`python Tests~/Reference/check_xfs_frame_manifest.py`) verifies 43 streams, 1,716 sequential frame IDs, nested frame boundaries and 127 markers (all 0xfffe). Sequential IDs are observational only, not a parser requirement; marker semantics remain unknown. Existing frame parity checks extended to header words and marker values. XFS and ZON importer revisions 3. No projection changes. Original binaries, DWARF and C# SDK unavailable; native checks pending. EFL and WEP retained manifest audits pass.

## DD62 — v0.4.28
SDL source-tree repair: remove duplicated unreachable multi-key branch nested inside the single-key kind-16 handler; explicitly retain nonfinite 64-byte curve payloads as opaque. Existing multi-key candidate path and projection unchanged. Two synthetic single-key curve cases added to `--scheduler-timeline` (finite and nonfinite); C# execution pending. SDL importer revision 8. No new format semantics inferred.

## DD63 — v0.4.29
EFL incoming references now carry numeric discriminator, relative target offset and the actual four-byte source word location instead of a zero-length node at the target. Generator discriminator originates in slot 2, not slot 0; joint table references have no discriminator. Existing labels and shared spans retained. Corpus parity assertions compare all reference tuples, including duplicates. Metadata importer revision 11. No new subclass or playback semantics. C# execution pending.

## DD64 — v0.4.30
EFL incoming references now separately expose the actual offset-bearing word, including generator slot 0 versus discriminator slot 2. Corpus assertions verify word location and extracted target. No new subclass semantics or projection. Metadata importer revision 12. C# execution pending; retained manifest audits only.

## DD65 / 0.4.31 — recovered corpus, primitive particle inheritance

Codex reports 0.4.30 integrated at 73f2299, Unity 6000.0.67f1, 408,478 resources audited and six stable stage reimports. This is externally supplied validation, not a local Unity run. Acceptance counts unchanged from 0.4.14. Preserve the local Validation~/ harness and compatibility fixes when applying this patch.

PS4 DWARF DIEs 0x51553 (DRAW_COMMON, 80 bytes), 0x51495 (PAT_COMMON, 96), 0x5141c (PRIM_COMMON, 368), 0x5136b (CUSTOM, 512) establish inheritance and member offsets. PC archive audit confirms 254 entry references of types 0/1/2/23 have bounded texture paths at +112 and +304 and finite pattern/primitive float fields. New Inspector overlay exposes draw and pattern flags, packed colour, pattern timing and Fresnel fields, texture slots and AnimPath. Offset values are not resolved as curves; exact subclass enum mapping and AnimPath class remain unknown. PC executable correspondence not yet established. Other particle types remain unchanged. No projection changes.

Run `python Tests~/Reference/check_primitive_prefix.py <research-directory>` with original ddon-*.zip archives. Fresh EFL parameter, skeleton/region and effect/weather reference outputs matched retained JSON exactly. C# and Unity not run locally.

SJA investigation: st0103 has grid values 0,1,255 with one region; st4703 has 44 region records and 255 trailing bytes after the existing record walk (rather than 117). Do not relax these checks without understanding mapping/tail semantics. LOT type 1 sample st0124_00m00n_e10 is 82 bytes after header, contains em010100; not a static prop. No LOT/SJA acceptance changes.

## DD66 / 0.4.32 — rejected SJA structural recovery

The strict v19 parser and projection gate remain unchanged in acceptance. A separate inspection-only constructor permits out-of-range grid references and nonstandard tail lengths, while retaining all record/path/neighbour bounds and validation. The importer uses this only after strict failure, attaches a source-only main asset, and returns before any scene projection. Unwalkable records still fall back to opaque source. Invalid grid cells and tail bytes are not interpreted as valid regions or transitions.

Independent binary audit of the external 0.4.14 research ZIP: st0103 has 1 complete region record, 12 invalid grid cells, 117 tail bytes; st4703 has 44 complete records, zero invalid cells, 255 tail bytes. Both remain strict failures. Added a Python reference audit and C# regression assertions for strict rejection, recovered region counts and diagnostic nodes. Existing skeleton/region manifest matched byte-for-byte; DD65 primitive audit passed 254 entries. C# and Unity execution unavailable here. No full-client acceptance improvement claimed. Next: resolve tail layout and grid alias semantics from executable evidence before enabling projection.

### DD67 / 0.4.33 — LOT source-only record walk

Baseline: 0.4.32 archive (4927b17). Latest supplied full-client validation remains 0.4.30; no newer Unity run available. Independent inspection walk recognizes candidate type 1 (82 bytes, em identifier at +29, transform +42), type 3 (86 bytes, exact cGeneralPointLifeArea identifier at +8, transform +34, sentinel +70), type 4 (109 bytes, om identifier +56, transform +69). Types 6/8/40 retain their previous structural checks. No scanning for names or resynchronization; stop on first unrecognized or malformed record. Unknown fields remain in original bytes. Type 1 and 3 semantics are not established by executable analysis; transforms are candidates. Type 4 is not yet authorized for projection. Strict Supported/Placements/DecodedPrefix logic unchanged.

Reproduce: `python Tests~/Reference/check_lot_source_records.py <directory containing ddon-stage-probe.zip, ddon-mysree-probe.zip, unitymt-research-0.4.14.zip>`: 261 resources, 147 walks reach EOF, type counts 1:1, 3:104, 4:24, 6:111, 8:1, 40:5367. EOF is structural coverage only, not header-count or scene acceptance. Existing primitive prefix audit 254 entries and SJA variants audit both pass. C# and Unity execution unavailable. Next: variable-length type 2, type 5/7 and mixed layout counts, executable verification before projection. No game assets added.

## DD68 — LOT type 5 and 7 source framing (0.4.34)

PC sample audit: type 5 shares the observed type 8 framing (104 bytes, identifier +51, transform +64); type 7 shares type 4 framing (109 bytes, identifier +56, transform +69). Existing identifier, numeric ID, sentinel and finite component checks remain mandatory. Across the same 261 resources, complete structural walks increase from 147 to 152; walked records increase from 5608 to 5809 (3 type 5, 15 type 7). Type 2 exhibits 88/116-byte NPC records, but remains unresolved. No executable-level semantic confirmation or new projection eligibility. Fix LOT projection status attribution to locate the record node by byte offset rather than assuming one node per placement. Importer revision 7. Reproduce: `python Tests~/Reference/check_lot_source_records.py <sample-directory>`. C# and Unity not run.

### DD69 / 0.4.35 — environmental LOT projection

Types 4, 5 and 7 now enter the existing strict placement decoder (109/104/109 bytes, identifier offsets 56/51/56, transform offsets 69/64/69). Header count offsets 0x30/0x40/0x34 respectively are corroborated by complete PC resources. All previous identity, index, sentinel, exact EOF and other header count checks remain. New variants additionally reject nonfinite transforms. The existing placement conversion and OMPP mapping pipeline is reused; no NPC or gameplay records are projected. Rotation order and visual identity still require Unity validation.

Run `python Tests~/Reference/check_lot_projection.py /path/to/research-archives`. Independent finite-transform reference walk of 261 resources: 120 -> 130 eligible layouts, 4237 -> 4436 placements, including 77 newly eligible variant records. This is not a C# execution or full-client acceptance measurement. No new original assets are distributed. LOT importer revision 8. C# and Unity validation pending; Codex should rerun region selection, mapping and remap persistence.
