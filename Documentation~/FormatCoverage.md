# UnityMT format coverage — 0.4.15

**Goal:** complete environment reconstruction, with original authored placement, resource references and editable Unity-native assets. Visual fidelity to MT Framework is optional; shader/art direction belongs to the artist. No mandatory runtime scripts for the default PC VRChat export. This is not a claim of full-client support. Counts are from the supplied research samples, not a complete corpus. The local Codex v0.4.7 audit is recorded below separately; v0.4.10 has not been corpus-tested.

Stages: **reference** = binary audit against supplied data; **preview** = partial Unity implementation, not necessarily runtime-tested; **pending** = no functional Unity output. White Deer Inn architecture and furnishings have been confirmed in Unity on earlier versions. All additions in 0.4.9 require a local Unity gate.

| Format / signature | Current coverage | Required for completion / exit gate |
|---|---|---|
| ARC | PC ARCC v7; directory and checksum validation | Corpus-wide variants; dependency inventory and duplicate policy |
| SLT / GMD | 561 numeric stage joins; local translated CSV | Direct SLT/GMD reader; unknown/debug stages, area/spot context, variants |
| MOD | v210 static subset; index windows, seven layout hashes, selected packed vertex declarations | All static variants; full vertex semantics; skeletal meshes, LOD/pass masks |
| MRL | v34 observed material bindings, raw commands, external remaps | Shader family maps, parameter semantics, all texture slots, stable override tests |
| TEX | 2D BC1/BC3 mip chains; DXT5nm; 0x13, 0x28, 0x2b, 0x0e previews; BC1 cubemaps | Cubemap orientation/colour space and metadata; confirm 0x28 and 0x2b PC mappings; remaining formats/arrays/flags |
| STI | Partial stage reference prefix | Complete dependency graph, transforms, effects/audio/weather, version coverage |
| SJA | v19 grid and region records; region preview | Complete regional assets, transitions, distant terrain, spatial LOTs, independent prefab configurations |
| SDL | v22 tracks, single keys, static models and lights | Typed object graph, all supported property encodings, animation curves, hierarchy, particles, audio and light controllers |
| LOT | v138 selected static placement records | Other record types, conditions, rotation validation, NPC filtering, outdoor cell layouts |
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
| EPV / EFL / EAN / EFS | Effects and animation pending | Effect references, emitter types, curves, textures, particle systems and timing |
| LMT | Animation pending | Clips, track types, skeletal and rigid transforms |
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
