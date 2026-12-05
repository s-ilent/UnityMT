# Motion

Observed skeletal MOD, rigid-model and LMT motion layouts, with candidate interpretations kept separate from established format support. Binary evidence is distinguished from the narrowly permitted rigid preview paths: skinning weights, broad skeletal playback, target binding, interpolation policy and original gameplay motion selection are not established unless stated otherwise. Regional LOT collection is described separately from rendered prop assembly, because eligible placement anchors and assembled objects are different measurements.

## Skeletal MOD v210 layout

Eight skeletal MOD resources contain 65 bone descriptors, 130 matrices, and 119 mesh descriptors. The header at `0x24` points to the skeleton block and the next header offset at `0x28` bounds it; observed block length is `152 * boneCount + 256` bytes.

Each of the `24 * boneCount` bytes of bone records contains an ID byte, a parent storage-slot byte (`255` denotes a root), two unresolved bytes, and five finite floats. Two contiguous banks of 64-byte matrices are indexed by storage slot; both banks are finite and have affine last columns in every sample, but their matrix semantics, coordinate space, scaling, and bind-pose meaning remain unresolved. They are not assumed to be inverse matrices. A 256-byte ID-to-slot map uses `255` for unmapped IDs; IDs need not be in storage order or start at zero, so both map directions and parent chains must be consistent before a hierarchy is presented.

Unsupported v210 models retain the header, material names, mesh descriptors, and bounded index/vertex payloads independently of the static mesh decoder. Skeletal source models and companion MRL/TEX/LMT resources are collected with props. This inspection path does not decode skinning weights; a separate rigid-group candidate preview is described below and does not establish general skeletal or skinned-model support. Static geometry projection remains the responsibility of `Model`.

## Rigid (quantised) model decoding

The independent corpus comprises eight skeletal models, 65 bones, 119 groups, and 23,471 vertices. It establishes a shared row-vector decompression matrix `D`:

```text
global(local) = local * parent
bank1[i] * global(bank0[i]) = D
position = unsignedPosition[0..32767] * D.scale / 32767 + D.translation
```

`D` has uniform positive scale and a translation matching the header minimum at `0x50`. The worst observed product error is `7.62939453125e-6`; decoded extrema differ from header extrema by at most `0.932610` quantization steps. The fourth 16-bit word at vertex offset `+6` fits the storage-slot range for every vertex, including models with nonidentity ID remaps. Its interpretation as one full-weight bone slot remains a candidate, not executable-confirmed.

The 20-byte group with hash `0xA8FAB018` and declarations `3/0x43` has finite half-float UVs at `+16` and accounts for 12,139 vertices. The 12-byte group with hash `0xB0983013` and declaration `0xC3` accounts for 11,332 vertices, but its UV layout is not established. Packed channel semantics and the 12-byte pass purpose remain unresolved.

`RigidModel` checks affine rigid local matrices, parent/ID tables, shared decompression, group/hash/stride combinations, contiguous draw windows, indices, position bounds, and candidate slot range. Source inspection exposes a group-layout summary while retaining the original raw spans. A later multi-root sample, `om513051`, is 44,084 bytes and has bone IDs 1 and 2 both parented to `255`, six groups, and 1,731 vertices. It passes the existing group/window/index/slot/UV/bounds and shared-decompression checks with zero matrix residual and `0.732080` quantization steps maximum bounds error; it has 1,419 textured vertices and 312 other-pass vertices. All eight earlier samples also pass, for an aggregate of nine models, 67 bones, 125 groups, 13,558 textured vertices, and 11,644 other-pass vertices. Multiple roots are permitted; rootless hierarchies, out-of-range parents, cycles, inconsistent root matrices, reverse-map failures, nonrigid transforms, and shared-decompression failures remain rejection conditions.

The candidate decoder's former single-root count was 1,364 of 4,924 skinned MODs; multi-root support raises this to 1,386 of 4,924 (`+22`). One opt-in `om510330` preview was visually correct. The binary audit itself did not measure deformation or full-client additional eligibility; a later `om513051` chest preview reported three skinned renderers on two independent roots with 713 and 706 vertices, correct material rendering, and disjoint 1-unit deformation tests. These samples do not establish general skinned-MOD support or broad eligibility.

## Rigid skeletal preview

`experimentalRigidSkinPreview` is off by default and builds a native skeleton plus single-weight `SkinnedMeshRenderer`s only for 20-byte groups, using inverse rest transforms in decompressed mesh space. It preserves default UV orientation and the existing static path; 12-byte groups remain inspectable but are not projected. The candidate slot value is not proof of weight semantics, and recalculated normals are provisional. This direct-asset preview does not expand strict `Model` acceptance, automatic prop mapping, or LMT playback; no general skinning-weight decoder is established.

## LMT v67 framing

Across three samples, LMT v67 exposes 13 motion slots, 169 track descriptors of 36 bytes each, and 60 encoded key spans totalling 48,444 bytes. Motion header, descriptor, and track offsets plus key spans are validated. Compression, frame-count meaning, auxiliary data, target binding, and native AnimationClip reconstruction remain unresolved. The byte spans and original record bytes remain inspectable.

### Native motion declaration candidates

The earlier PS4 source `nMotion::MOTION_PARAM` names encodings 0 through 17,
including Z-axis, Hermite3 and Smallest3 forms. These names annotate raw PC
encoding bytes; no additional compressed decoder is implied. Its third tag byte
is named `jnt_type`, distinct from the source joint number. The existing PC
descriptor is 36 bytes, whereas the PS4 native layout has pointer-sized fields
and padding. No PS4 native struct is overlaid on PC data.

The 60-byte PC motion descriptor exposes all fifteen words. Mapping the earlier
native declaration onto the PC32 candidate layout suggests a signed loop-frame
word at +12, two four-word base transform banks at +16/+32, attributes (16 bits),
keyframe count (5), sequence count (3), duplicate flags (3) and reserved bits (5)
at +48, then sequence/keyframe offset candidates at +52/+56. This annotation is
not a validated PC event or sequence decoder. The original loader relocates
separate sequence pages (four in its native implementation) and event keyframe
tables, with flags for duplicate track, sequence and keyframe data. Retain these
words; do not follow candidate offsets without PC sample evidence. Exact
descriptor, track, encoded payload and already-framed quantization span aliases
are indexed separately by owner node. An identical span is not proof of
the duplicate-flag semantics.

## Constant and keyed channels

Constant LMT tracks with encoding 1 or 2 and no key data contain four finite floats at descriptor `+0x10`. The samples contain 68 encoding-1 and 41 encoding-2 constant-track candidates; the 41 encoding-2 values have unit magnitude within `2e-8`. These remain vector/quaternion candidates: channel and target bindings are unresolved, and these constants alone do not support AnimationClip projection.

The rigid-motion subset identifies target byte `+3` as the original bone ID, channels 0/1/2 as local rotation/translation/scale, and channels 3/4/5 as identity model-level tracks with target `255`. This is supported by two original PC pairs: `obj/om/om510280/model/om510280` with `obj/om/om510280/motion/om510280`, and `obj/om/om522120/model/om522121` with `obj/om/om522120/motion/om522120`. Slot zero matches every local rest matrix. In `om522121`, bone IDs 1 and 2 are not array slots 0 and 1; the child translation is `(0, 100.5183, -39.38425)` in source units.

The permitted rigid preview subset requires complete per-bone TRS, weight `1`, flag byte zero, identity model-level tracks, unique channels, bounded descriptors, constant encodings 1/2 or previously verified keyed rotation encodings, and matching rest poses. Nonidentity model tracks, keyed vector tracks outside the explicitly supported translation subset below, unknown flags, partial tracks, and mismatched rest poses are not projected. These are conservative preview eligibility constraints, not general LMT rejection rules.

## Quantised vector encodings

PS4 ELF disassembly at `0x115792c–0x1157995` and `0x1157996–0x1157a90` (16-bit), and `0x1157aac–0x1157b15` and `0x1157b16–0x1157c10` (8-bit), loads unsigned XYZ, subtracts 8, divides by a constant, multiplies by XYZ scale at `+0`, `+4`, and `+8`, then adds bias at `+16`, `+20`, and `+24`. Constants at `0x1f682c0` and `0x1f682c8` are respectively `65520.0` and `240.0`; the `nMotion::fromLinear16` and `nMotion::fromLinear8` symbols are shifted from apparent function starts. The corrected formulas are:

```text
16-bit: bias + scale * (q - 8) / 65520
 8-bit: bias + scale * (q - 8) / 240
```

The earlier `q/65535` and `q/255` formulas do not match. An interpolation branch linearly blends adjacent decoded values in the PS4 disassembly; PC timing and runtime selection remain unverified.

The PC v67 audit of `st0101_qm` found 11 encoding-4 tracks / 1,419 keys, with maximum first-key absolute discrepancy `0.000801` source units and `0.99653` quantization steps; and 9 encoding-5 tracks / 328 keys, with `0.087609` source units and `0.97799` steps. Thus 18 local translation and 2 model translation tracks were sampled, with no keyed scale. Every first key matches its descriptor reference within one quantization step; original bytes, key timing, and opaque payloads remain retained. The independent vector audit covers 20 tracks / 1,747 keys, two synthetic endpoint cases, and ten negative cases.

`RigidMotion` accepts keyed local translation encodings 4/5 only in non-rest slots and only under the complete rigid TRS/rest/target/weight/identity-model constraints above, with bounded auxiliary data, positive frame deltas, terminal delta zero, exact final frame, finite quantization, and a first-key reference gate of one quantization step plus float tolerance. Translation uses the existing native clip coordinate/scale path. Keyed scale, model-level/root motion, incomplete tracks, automatic playback, and rate changes are not supported by this subset. Synthetic compatible clips test endpoint displacement for both encodings and rejection of a mismatched reference. The vector-bearing stage LMT is not an established compatible rigid prop pair, so it supplies no actual prop-playback or coverage count.

## Packed rotation timing

All 40 remaining nonempty rotation-channel tracks in three available PC LMT v67 resources frame as fixed-width records. Encoding 6 uses 8-byte records with the last byte as frame delta; encodings 7/11/12 use 4 bytes, 14 uses 6 bytes, and 15 uses 5 bytes, each using the high nibble of the final byte as delta. All 5,464 records have positive nonterminal deltas, zero terminal delta, and deltas summing to declared frame count minus one. The source tree exposes each record's exact byte span and accumulated frame index, while retaining original bytes. This is PC sample evidence, not PS4 executable confirmation.

The track counts by encoding 6/7/11/12/14/15 are `11/1/2/4/11/11`; corresponding key counts are `2257/43/60/215/2007/882`. Three malformed variants per track are rejected, for 120 timing rejections. Component packing, signedness, quaternion reconstruction, target binding, and playback remain separate questions from the established record timing. A separate movement-key audit covers 39 keys and 36 rejection cases.

## Rotation component unpacking

PS4 ELF `nMotion` unpack routines `fromQuat64`, `fromQuat32`, `fromQAxisX32`, `fromQAxisY32`, `fromQuat48`, and `fromQuat40` appear around `0x1157f10`, `0x1157cc0`, `0x1158150`, `0x1158350`, `0x1158780`, and `0x11589f0`, respectively; surrounding instructions matter because symbol boundaries appear shifted. Records are little-endian and terminal frame-delta bits are excluded from component extraction.

- Encoding 6 extracts four signed 14-bit components at bit shifts 42/28/14/0 and divides by 4096.
- Encoding 7 extracts four 7-bit components in descending bit order.
- Encodings 11/12 use two 14-bit components at shifts 0/14 to modify X/Y and W, retaining other components from bias.
- Encodings 14/15 use byte-boundary bit permutations, not consecutive little-endian fields.
- For auxiliary-based encodings, `component = bias + scale * (integer - 8) / (2^bits - 16)`; the auxiliary block is four scale floats followed by four bias floats. Constants are corroborated in PS4 `.rodata` at `0x1f68240–0x1f682e0`.

Outputs are original XYZW before normalization, with no Unity coordinate conversion. The independent PC audit covers 40 tracks and 5,464 keys: all pre-normalization lengths are within `0.001` of unity, and each first key is within `0.055` degrees of the independently stored reference quaternion under a sign-invariant angular metric. Maximum norm residuals by encoding 6/7/11/12/14/15 are `0.000374208`, `0.000112964`, `0.000008200`, `0.000037051`, `0.000877872`, and `0.000282465`.

When a component interpretation is rejected, inspection retains raw spans and timing. Missing, nonfinite, or negative-scale auxiliary values, or any quaternion outside the conservative `0.01` norm tolerance, leave the entire track's component values opaque; this is an Inspector heuristic, not a game-format rejection rule. Unknown encoding 13, a candidate Z-axis form, is not implemented without PC samples. Runtime interpolation, pose binding, and general AnimationClip reconstruction remain unresolved.

## Primitive rigid motion clips

The two paired resources corroborate constant encodings 1/2 and verified keyed rotations for the conservative preview subset. An independent audit covers 11 slots (5 static poses and 6 animated tracks) and 275 packed quaternion keys. In `om510280`, slots 3–6 span 61 frames and approximately 90 degrees of endpoint change; in `om522120`, slots 2–3 span 31 frames and approximately 60 degrees. Six malformed target/flag/weight mutations are rejected.

Native clip subassets are generated only when `experimentalRigidSkinPreview` is enabled and `experimentalMotionResource` is explicitly set to a resource path relative to `/rom/`, without `.mtlmt`; for example, `obj/om/om522120/motion/om522120` paired with model `om522121`. `experimentalMotionFrameRate` defaults to 30 as an adjustable preview convention, not a verified source rate. Time is `frame / FPS`; constant tracks are held through the final frame; component curves are linear; quaternion curves are normalized with hemisphere continuity. Mirrored Z uses `(-x, -y, z, w)` for rotation, and translation mirrors Z and applies existing model scale. Clip names are `motion_NNN`. This path creates no controller, automatic playback, loop, or stage population; preview requires an Animator with a manually assigned controller. Source bytes, material/UV settings, and the source inspector remain unchanged. Prefab overrides, material remaps, and UV/scale settings remain unchanged during assembly.

## Automatic rigid prop assembly and explicit playback

The explicit **Resolve rigid props and native motion clips (experimental)** option is off by default and is separate from existing prop selection. Primary models remain OMPP hash-resolved; skeletal resources remain available even when rigid projection is rejected. When enabled, assembly requires the existing `RigidModel` decoder and MRL material-hash closure, then considers only LMTs from the same object ARC and selects a unique complete compatible `RigidMotion` resource. Filenames are not evidence for selection. Zero or multiple valid paths, or conflicting choices for a shared model within an import, leave automatic selection empty. A manually assigned `experimentalMotionResource` takes precedence over `experimentalAutoMotionResource`; compatibility is a candidate relationship, not proof of original gameplay selection. Missing or ambiguous motion does not block rest-pose projection.

Settings persist on shared model assets, and saved mappings are not removed when the option is turned off. The existing static import entry point is preserved; `ImportObjectsWithRigidPreview` is the explicit opt-in entry point. Only enabling the new option changes rigid import settings; collision logic and placement transforms are unchanged. Skinned renderers count toward rendered anchors, while clip counts are model subassets, not animated placement counts. There is no automatic Animator, loop, or gameplay motion selection.

The independent archive audit covers 2 pairs, 11 clips, and 10 empty, malformed, ambiguous, mixed, and cross-model selection cases. It verifies OMPP primary hashes and same-archive compatible LMTs for `om510280` (7 clips) and `om522121` (4 clips; the motion resource basename differs). Original timing, interpolation, and playback policy remain unresolved.

Nine unique SDL resources contain no explicit motion-selection properties; the two name matches for motion/anim/frame/loop/play are `mQueryFrameLatencyTolerance`. This is insufficient to infer a global SDL/OMPP playback policy. The two known object motion archives contain open/close audio, which does not establish ambient-loop behavior.

Explicit playback is a separate opt-in through `experimentalPlaybackSlot`, default `-1`, which selects the original motion slot rather than a position in the exported clip list; `experimentalPlaybackLoop` defaults false. For an exported slot, import creates a separate playback clip copied from the source clip, a one-state AnimatorController with an explicit default state, and a native Animator on the model root with root motion disabled. Controller, state machine, state, and playback clip are stable named import subassets; there are no external asset writes or runtime scripts. Source clip curves and loop settings are unchanged. A missing/unsupported slot leaves rest pose and emits a diagnostic; an absent/incompatible LMT also leaves rest pose. Explicit LMT selection overrides automatic discovery. This is an explicit preview policy, not decoded game motion selection; an automatically discovered resource can be pinned explicitly when it must remain fixed. Shared model settings affect every instance and persist across reimports. Stage clip metrics exclude the playback copy. Fresh default-off imports have no Animator.

The playback audit cases specify disabled slot `-1`, an invalid slot (disabled audit expected), `om510280` slot 3 (61 frames, approximately 90-degree endpoint), and `om522121` slot 2 (31 frames, approximately 60-degree endpoint), with loop both false and true and two forced reimports. The audit entry point is `UnityMT.RigidPlaybackAudit.Audit(<model-path>, <expected-slot>, <expected-loop>)`. Its checks cover imported asset graph, default state, curve-copy equality, loop isolation, and bone bindings; the wider scene checks include actual Animator playback, unchanged placement/material remaps/explicit overrides/original clips, animated bounds/culling, and turning playback off again. No SDL state selection, source frame rate, original looping/interpolation, gameplay conditions, general keyed translation/scale, or wider skeletal layout is established.

## Regional LOT and SJA region membership

For the observed Lestania convention, selected-region LOT archive collection uses SJA grid row/column names `stNNNN_ZZmXXn.arc` plus the shared `00m00n` layout. All 35 non-global LOT archives in the Mysree probe correspond to region 05. This is collection only, not prop assembly; other stage naming variants remain unverified.

Regional preview is opt-in for Lestania or Mysree and independent of the indoor static-prop toggle; only Lestania is enabled pending additional stage naming and coordinate-convention evidence. Collection combines global `00m00n` and available cell archives for the selected SJA region, ignoring empty optional ARC placeholders. World-space source X/Z are in centimetres and map to cells using `floor((coord - origin) / cellSize)`, followed by grid bounds checks. This filters both shared and selected-cell placements. Whole LOT source assets and per-object remaps are retained; only matching anchors are cloned into the SJA region's generated layout children. Per-region layout-resource settings persist independently. Turning the option off clears that region's layout projection, not source assets or remaps.

The reference sample contains 249 layouts, of which 112 are fully supported; 115 selected placements occur in 10 layouts (109 shared, 6 cell-local) and use 20 distinct IDs. These are eligible placement anchors, not measured rendered objects. Most matching object archives are absent from the research corpus; the browser resolves available models through the existing OMPP/MOD mapping path. The other 137 layouts remain unsupported for projection. A total of 1,242 validated prefix records remain visible in the Inspector, with the unparsed remainder opaque. A partially decoded layout never emits GameObjects. Region membership and rotation still require visual checks; boundary-spanning objects and special layout conditions are unresolved. Source graph additions do not broaden normal projection to unrelated stage layout files.

Strict SJA acceptance covers 36/36 cases, each with one additional region. Region 05 in `st0100` remains at 79/79 renderers, 235/242 props, 5,300 trees, and 767 grass. Region 57 in `st0134` imports 166/166 renderers and 155,990 vertices; the other 57 regions have no render model. Where no render scheduler is declared, architectural preview is refused; empty paths bypass render diagnostic/export archive lookup, unsafe nonempty paths remain rejected, and no dummy scenery or weakened scene-success condition is introduced. A separate SJA audit passed on 4 originals and 12 malformed cases.

## Reproduction

```text
python Tests~/Reference/check_motion_gimmick.py <research-bundle-dir>
dotnet run --project Tests~/Core -- --skeleton-region Tests~/Reference/skeleton_region_expected.json <research-bundle-dir>
python Tests~/Reference/check_rigid_model.py <research-dir>
dotnet run --project Tests~/Core -- --rigid-model Tests~/Reference/skeleton_region_expected.json <research-dir>
python Tests~/Reference/check_rigid_model.py <archive-dir> <env-bundle.zip>
dotnet run --project Tests~/Core -- --rigid-forest <env-bundle.zip>
python Tests~/Reference/check_packed_rotation.py <archive-dir>
python Tests~/Reference/check_rotation_values.py <archive-dir>
dotnet run --project Tests~/Core -- --atlas-motion Tests~/Reference/atlas_motion_expected.json <archive-dir>
python Tests~/Reference/check_rigid_motion.py <archive-dir>
PYTHONDONTWRITEBYTECODE=1 python Tests~/Reference/check_auto_rigid_props.py <archive-dir>
dotnet run --project Tests~/Core -- --rigid-motion <archive-dir>
python Tests~/Reference/check_vector_values.py <archive-dir>
dotnet run --project Tests~/Core -- --vector-diagnostics
```
## Character and secondary-motion source candidates

The reconstructed Season 2 loaders provide the following bounded candidate
profiles. Headerless tables require exact resource identity on ARC extraction;
rows require complete count and EOF agreement. Field descriptors are serialized
in wire order, not native C++ allocation sizes. The candidate graph stores
indexed original byte windows with field layouts and preserves noncanonical
booleans, raw resource-path IDs and unknown words.

| Resource | Revision | Candidate row bytes / structure |
|---|---:|---|
| JEX2 | 3 | 32; reference joint, axes, rates, additive rotation and limits |
| JNT_INFO | 259 | 22; joint number, attributes, radius, offset and ID |
| JNT_ORDER | 3 | Counted byte arrays; approximate reconstructed loader |
| MOT_FILTER | 2 | 12; three float words |
| MOTPARAM | 21 | 13; interpolation, continuation byte, two IK flags |
| IKCTRL | 2 | 56-byte resource/limb header, counted 4-byte rows |
| EDT_MUSCLE | 256 | 36; three source vectors |
| CAIP | 15 | 32; caught-action identifiers and offsets |
| EDT_COLOR_DEF | 34 | 45; base palette, use byte, four float and four UI words (approximate loader) |
| EDT_VOICE_PAL | 34 | 22; palette, UID, flags, name index |
| EDT_MOD_PAL / EDT_TEX_PAL | 34 | 28; palette, UID, resource ID, random word |
| EDT_PSET_PAL | 34 | 24; palette, UID, preset ID |

IKCTRL retains five 64-bit resource-path IDs (four limb constraints and full-body
IK), four selectors and original dummy rows. IDs are not decoded to paths.
The character edit palette base is three serialized u32 words. EDT itself is
recognized only at magic EDT, revision 23; its delegated edit payload remains opaque.

SWM revision 3805 reads a primitive-quantization native dump, a counted vertex
buffer and a 12-byte settings suffix. The 64-byte PS4 ABI stride is a candidate
derived from aligned vector fields, not a verified PC width. Preserve the
original padding lanes, packed flags, mode, frequency and four flag bytes.
The existing SWM importer keeps its asset identity and retains unsupported
revisions as opaque.

DWM revision low byte 53 has 31 sequential simulation words and a declared LOD
count (zero means one in the earlier loader). Each LOD has a 12-byte header,
fourteen texture buffers with fixed width 32 and declared height, a counted
soft-body vertex buffer and two particle-index arrays. Twelve texture buffers
use 8 bytes per texel and two use 16; total 4096 bytes per unit of height.
These are original simulation data, not colour textures or ordinary skinning
weights. The tail contains vertex stride, counted vertex base indices and two
per-primitive arrays. No GPU textures, collision behavior, constraint solving,
cloth simulation or wind projection is created. The full revision word is
retained. EOF, count and span guards apply before any candidate row is exposed.

Retail confirmation is required for all new framing and field interpretations.
The LMT metadata annotations and source-only candidate graphs do not broaden
the existing rigid preview eligibility.
