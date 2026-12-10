# Effects

Observed structures in EFL, EPV, EAN, particle, weather and SDL scheduler resources, and the source-backed previews built from them. The reference corpus covers 63 resources: 31 EFL, 18 EPV, 4 WEP, 1 WSI and 9 SDL. Evidence combines PC resource samples with PS4 DWARF layouts and evaluator disassembly; runtime layout correspondence is not proof of PC disk compatibility or playback behaviour. Named fields, typed references and preview conversions remain candidates wherever stated below, and unsupported or unexplained bytes remain opaque.

## EFL framing and reference graph

The sampled PC EFL revision is `0x20120306`. Its 48-byte header stores payload size at `+8`, two 16-bit counts at `+16/+18`, and an optional final-region offset at `+44`. Across 31 resources, the first table contains 292 16-byte tagged entry descriptors; there are 1,168 primary references, 256 secondary offsets, 1,013 distinct offset-derived parameter spans and 27 trailing spans.

Each entry descriptor contains four 32-bit words. In each word, the upper 24 bits encode an offset and the low byte or nibbles carry a discriminator. The first count selects entries at the payload start; the second selects consecutive plain 32-bit secondary offsets. Offsets are payload-relative, 16-byte aligned, after the tables and within the payload. Spans end at the next distinct offset, not necessarily at a logical structure boundary; padding, trailing or non-indexed bytes can therefore be included, and references can share spans. Entry count is not a Unity particle-system count.

An `EffectSourceGraph` retains entry indices, discriminators, joint indices, generator/particle/lifetime/movement block links, joint slots, shared parameter spans and trailing spans as role-typed links to canonical source nodes. Sharing uses one-based node IDs rather than cloned parameter data; `targetNode` zero means unresolved. EFL and EAN source records retain exact imported bytes, including unsupported envelopes. Unsupported EFL envelopes remain opaque and do not acquire fabricated entries. Four raw lifetime words are exposed for the 16-byte type-1/2 preview case; this does not establish type-2 semantics. The graph is incremental rather than a complete typed definition of all subclasses; generic schema nodes remain the canonical value store.

An audit over the 31-file EFL manifest records 1,424 references, 1,013 referenced spans, 148 shared spans and no mixed role/type spans. A separate acceptance census records 1,047 EFL and 1,249 EPV envelope rejections. Observed numeric discriminator values are particle `0,1,2,4,5,6,7,8,10,20,23`; generator `1,2`; life `1,7`; movement `0,1,2,3,8`. These references establish no enum names or runtime semantics by themselves.

## Persistent effect record index

In addition to the existing preview-independent EFL entry graph, the source asset
retains raw header and index words even when a bounded descriptor table survives
a rejected strict offset walk. The four unit offset words at +32/+36/+40/+44 and
base FPS/packed unit flags are earlier-source candidates; only exact existing span
starts receive a node link. No new span is inferred from unit offsets. Shared
parameter blocks have indices of all retained fields, schemas, curves, references,
opaque subspans and incoming uses. Cross-role aliases retain all uses but suppress
schema interpretation; no new emitter or clone is created.

Every already framed scalar/vector/packed-color key stream has a persistent
record of its original header, frame words, payload words, encoding and exact
node/offset association. Bitfields remain candidates; values are not evaluated.
Packed color is kept as packed words (no channel conversion). EPV v22 groups,
entry paths and 226-byte parameter windows (including original position bits
and the 8-byte trailing region) persist in the same graph. EAN retains ordered
descriptor words and rectangle node IDs, and the snapshot supplies all six
original words of each rectangle. EFS retains header count candidates and its
unresolved body. EPV and EFS now retain their original byte snapshots too.

The native Season 2 `rEffectList::ResourceInfo::createMoveResources` explicitly
requests `rEffectStrip` for PATH_STRIP. Combined with the existing PC path field,
this gives a separate source class candidate, not a new automatic dependency.

## EFL named schema

The schema correspondence compares PC samples against PS4 debug layouts. The first `rEffectList` definition is DWARF DIE `0x4fd93`; it contains the nested layout descriptions. DWARF DIEs and sizes are:

| Structure | DIE | Runtime size | PC sample correspondence |
|---|---:|---:|---|
| `EFL_INDEX` | `0x502ea` | 16 bytes | 292 entry records; joint indices match the secondary table |
| `EFL_GENERATOR` | `0x503df` | 192 bytes | 188 distinct blocks, all exactly 192 bytes |
| `EFL_PARTICLE_COMMON` | `0x50812` | 64 bytes | 270 distinct candidate prefixes; named scalar fields finite |
| `EFL_LIFE_FRAME` | `0x50bce` | 16 bytes | 129 distinct type-1 blocks, all exactly 16 bytes |
| `EFL_MOVE_COMMON` | `0x50c6c` | 16 bytes | 145 distinct candidate prefixes; `ForceRate` finite |
| `EFL_JOINT` | `0x50f35` | 112 bytes | 256 joint blocks matching the index; 246 exact spans, 10 with additional bytes |

`EFL_INDEX` low-byte/nibble layout: word/slot 0 is `JointIndex`; slot 1 is `ParticleType`; slot 2 has `GeneratorType` and `LifeType` in its low nibbles; slot 3 has `MoveType` and `ParticleAlternativeFlag` in its low nibbles. The encoded offsets occupy the upper 24 bits. DWARF bit offsets are measured from the high end of the word. `JointIndex` resolves to the secondary offset table for all 292 entries, and every secondary record begins with the expected low-byte ID. Both quaternions at `+48` and `+80` have unit length within `1e-4` in all 256 records.

Generator fields include `ParticleNum` as a U16 in the low half of `+12` (sample range 1–40) and `RandomNoNum` as the high byte (1 in all sampled blocks). `ParticleScale` at `+64` is an `MtRangeF` `(s,r)` pair. `SetNum`, `LoopNum`, `SetFrame` and `IntervalFrame` are `MtRangeU16` pairs. `Range` at `+96` is three `MtRangeF` pairs; `RangeDirBlendRate` and `RangeScaleXYZ` at `+128` are four more float pairs. The 188 common 192-byte spans expose every original word and finite six- and eight-float groups at `+0x60` and `+0x80`; these float groups remain candidates, not established lifetime, spawn-rate, scale or motion fields. Runtime range randomization, units, loops, flags, relative offset bases, keyframe parameter formats and actual emission counts or seconds are unresolved. Shared blocks stay shared, and integer sentinels are not interpreted as floats based on bit pattern alone.

## Particle subclasses, paths and auxiliary payloads

Polyline subclass reference offsets are derived from the named field schema: place colour +424, head size +426, place size +428, texture scroll +430. Original PS4 DWARF DIE 0x25b3b51b records 16-bit members in 32-bit storage words with MSB-relative bit offsets 16 and 0. In the PC Mysree effect `l_ma005_m00_200` (SHA-256 `82f8919d5db0f4fa53271d858ba9611a1858c7e8ca35241d3ed5c3cca71a263d`), the +424 target contains three 12-byte keys at frames 0, 8 and 17, followed by eight unresolved bytes. The final pair of packed words equals the authored place-colour pair, and the lower three bytes remain constant across the keys. Preserve both words as integers; the earlier head-size float interpretation was erroneous. Other polyline targets remain opaque until sampled. No channel order, interpolation or playback is inferred.


PC EFL path slots are bounded candidates, not subclass semantics. Across 31 resources, type 5 has a 64-byte model path at `+80` in 24 incoming entries. Types 7 and 8 have texture paths at `+160/+224` and `+96/+160`, respectively, in 1 and 3 entries. Types 6 and 20 pass the inherited primitive-path guard in one entry each; another type 6 has empty paths and remains opaque beyond the common prefix. These are entry counts, not unique-block counts. No new subclass name, transform, timing or native playback follows from these path fields.

Two auxiliary layouts have named PS4 DWARF fields:

- `EFL_PARAM_LEVEL_CORRECTION`, DIE `0x50b4c`, 32 bytes: `Type +0`; raw-word `Attenuation +4`; `LevelMin/Max +8/+12`; `Color` float3 at `+16`; `KeyframeRangeParamOffset +28`.
- `EFL_PARAM_CULLING`, DIE `0x50a74`, 48 bytes: packed flags/rotation-axis/order/options at `+0`; rotation float3 at `+4`; near/far start/end at `+16..28`; angle start/end at `+32/+36`; rate at `+40`; occlusion radius at `+44`.

Guarded primitive-layout samples contain 27 exact 32-byte correction spans, all with nested offsets zero, and 53 culling spans: 52 exact 48-byte spans and one 96-byte span with an unexplained 48-byte residual. Named float fields are finite. Shared offsets, too-short spans, unsupported nested correction offsets and nonfinite fields stay opaque; residual tails are retained. The auxiliary audit covers 81 payloads and rejects 11 malformed cases. No pattern-number stream occurs in the guarded sample set, and no particle playback, culling or material-conversion policy is inferred.

### Inline polyline parameters

The original PC type-1 polyline blocks contain native line-mode-dependent parameters after the 432-byte subclass prefix. Four mode-2 (fixed end) blocks have a bounded 16-byte release-distance structure. Thirty mode-4 (length) blocks contain an 80-byte rotation/length parameter structure; 25 have no nested offsets and five have a 256-byte total pre-target window. In the latter, the rotation U32 at particle +508 points to +512 and the length U16 at particle +482 points to +640. The next enclosing target or end is +688. These offsets are relative to the entire particle block, not the line structure.

The five animated blocks contain 20 vector rotation keys (header `0x40000004`, 28-byte stride, 12 residual bytes per stream) and 15 scalar length keys (header `0x40000203`, 12-byte stride, eight residual bytes per stream). All sampled frames begin at zero and increase; the independent audit checks 40 malformed/aliased nested-offset cases. Unknown line modes, overlapping offsets, ambiguous prefix boundaries and unknown stream encodings remain opaque. Raw fields, bounded references and keys are indexed in the typed source graph without playback, interpolation, units or cloth simulation assumptions.

## Movement, lifetime and keyframe streams

PS4 DWARF places the `nEffect` `MOVE_TYPE` enumerators at `0x2579fbc0` and `LIFE_TYPE` at `0x25728e7e`. A separate shorter `MOVE_TYPE` enum is at `0x25764546`; type 3 there is `CUSTOM`, not `PATH_STRIP`. The independently audited PC EFL `0x20120306` correspondences are:

| Kind/type | DIE | Fixed bytes | Distinct PC blocks | Observed spans |
|---|---:|---:|---:|---|
| Life 7 `CURVEFRAME_ALPHA` | `0x25c362b5` | 48 | 25 | 48 |
| Move 1 `ADD` | `0x257a05e8` | 80 | 59 | 80/128/144 |
| Move 2 `MUL` | `0x257a0623` | 80 | 47 | 80/176 |
| Move 3 `PATH_STRIP` | `0x2579ff3a` | 208 | 8 | 208 |
| Move 8 `SPIN` | `0x257a065e` | 192 | 2 | 192 |

`SimpleCurve`, DIE `0x25c37e26`, has `mX[3]` at `+0`, `mLoopFlag` at `+12`, and `mY[4]` at `+16`. `LifeRateFrame` and `VanishFrame` are `MtRangeU16` at `+32/+36`; final words are named fields with opaque semantics. All 25 samples have nondecreasing X in `[0,1]`, finite Y and loop word 1. Interpolation, wrapping, implicit endpoints and frame-duration semantics are not established. The type-8 lifetime enum is named but not decoded; it has no samples.

Move base DIE `0x257a0095` has three `MtRangeF` rotation pairs at `+16`, `Speed +40`, `Gravity +48`, and keyframe-offset halves at `+56/+58/+60`. `ADD`/`MUL` add `Acceleration` or `SpeedCoef +64` and `AlwaysCorrectReleaseFrame +72`. `SPIN` inherits `MUL` and adds circle rotation/radius/angle ranges, coefficients and flags. `PATH_STRIP` inherits path common DIE `0x2579ffde`; fields include release parameters `+64`, path scales `+80`, `Distance +112`, strip flags `+120`, path `+128`, `ReachCurve +192` and `ReachFrame +200`. All eight PC `PATH_STRIP` blocks contain effect/EFS paths. `ReachCurve` is `MtEaseCurve` p1/p2, DIE `0x2578e0de`. Resource class and interpolation remain unconfirmed. All 116/116 finite shared-base candidates pass the observed guard. Twelve nonzero offsets (3 collision, 3 rotation, 6 fall-speed) point after the fixed structure but within the same offset-bounded span; only the byte is established, not target type, length or runtime meaning. Remaining tails are retained, and conflicting discriminator references suppress subclass interpretation.

The PS4 `KEYFRAME_INDEX` bitfield is DIE `0x53b1e`, a 4-byte little-endian word: count bits `0–7`; `FixAngleFlag` bit 8; `SingleParamFlag` bit 9; reserved bits `10–23`; `RefType` bits `24–26`; `InpType` bits `27–29`; `LoopFlag` bit 30; `InitOnlyFlag` bit 31. A second `KEYFRAME_INDEX` DIE, `0x257a5263`, is identified in the PC movement-key decoding notes; no equivalence between the DIEs is asserted.

PC movement samples have six ADD fall-speed streams at offset slot `+60`, header `0x00000205`, five 12-byte records and 64 bytes total; and three MUL rotation streams at `+56`, header `0x40000003`, three 28-byte records and 88 bytes total, including eight opaque bytes each. These are distinct referenced blocks per resource, not unique content hashes. Scalar frames are `0,15,36,50,77`; vector frames are `0,5,10`. All 39 keys are finite and strictly increasing; the movement-key audit covers 9 streams and rejects 36 malformed mutations. Three collision references remain opaque.

PS4 ELF evaluator evidence (symbol-table addresses do not exactly align with prologues): scalar evaluator `0x1150d60` reads header `+4`, count low byte, loop bit 30 and 12-byte records; `0x1150db2–0x1150dc5` evaluates float `+4` plus coefficient × float `+8`. Vector3 evaluator `0x1154d70` reads header `+4` and 28-byte records; `0x1154e44–0x1154e7c` evaluates three base/range pairs at `+4/+8`, `+12/+16`, `+20/+24`. Integer frame comparison appears in the PS4 keyframe-tag routine from `0x114fc20` onward. This corroborates executable behavior on PS4 and layout correspondence on PC, not PC runtime behavior. Coefficient origin, units, interpolation dispatch and coordinate conversion remain unresolved. Source decoding is limited to observed type/slot combinations and exact header flag patterns (count may vary); next referenced offsets bound streams. Aliases are not decoded; unsupported or truncated streams and residual bytes remain raw/opaque.

Primitive-layout blocks passing the texture-path guard contain 13 intensity streams at block-relative U16 slot `+56` and 10 scale streams at `+58`, or 23 streams and 69 scalar keys. Each has a 4-byte `KEYFRAME_INDEX`, three 12-byte frame/base/range records and 12 trailing opaque bytes. Header flag words excluding count are `0x40000000`, `0x40000200`, `0x48000000` and `0x48000200`. Bounds use the enclosing span and next known offset among `+56/+58/+60/+62/+66/+68`. Shared targets, unknown flags, truncated records, nonfinite values and nonincreasing frames remain opaque. The scalar-stream audit rejects 7 malformed cases. Intensity can exceed 1 and is not alpha; packed colour channel order, pattern, correction, culling, interpolation enum meanings and units are unresolved.

The colour slot at `+66` contains one 64-byte stream: header `0x40000205`, five 12-byte frame/two-packed-word keys with strictly increasing frame indices. PS4 `nEffect::calcKeyframeColorLinear` near `0x11511f0`, instructions `0x1151212..0x11512ef`, corroborates the 12-byte stride and separate packed bytes in the two words; channel order and exact interpolation behavior are not established.

### Affected area shared texture references

The original object effects for om507110, om507382 and om507383 retain 22 typed
64-byte TEX slots and 22 separately typed EAN slots across three EFLs. The TEX
slots name nine distinct `effect/tex/cm/` stems; none of the TEX payloads are
present in the supplied inn-prop archive bundle. Each EAN counterpart has one
exact local type/path match. This is evidence of archive-external acquisition
requirements, not evidence that the full installed client lacks those textures.
The source-reference regression checks every original offset, type, path and
length, and requires grouping to suppress only redundant path scans. The same
stem with another ARC type is never a substitute. No playback or rendering
claim follows from these source tests.

```powershell
python Tests~/Reference/check_area_effect_references.py <ddon-inn-props.zip> --expected Tests~/Reference/area_effect_references_expected.json
dotnet run --project Tests~/Core -- --area-effect-references <ddon-inn-props.zip> Tests~/Reference/area_effect_references_expected.json
```

## EAN atlases

Fourteen sampled EAN resources contain 90 entries and 473 packed rectangles. Each 24-byte rectangle has two packed unsigned-16 pairs (origin XY and size WH), followed by four float32 UV coordinates. The second packed word matches entry descriptor `+28` in every sampled record. Independently reconstructed atlas extents from packed width/UV width and height/UV height yield one integer extent per resource; origin/extent products agree within `0.01` source unit. Packed-coordinate units are unresolved (some descriptor sizes differ by a factor of two), and are not established as texture resolution. Stored record order is known; frame rate, loop rule and playback order semantics are not.

Of the 473 rectangles, 87 entries align to a uniform tile grid for their individual rectangle dimensions, not necessarily one common grid per resource. Seventeen multi-frame entries have contiguous increasing row-major indices in source row order; seven have reversed rows. Three single-frame entries do not align to their rectangle-sized grid. Across 31 EFLs, all 236 distinct-block `AnimPath` references satisfy `SeqNoMin + SeqNoRange <` the referenced EAN entry count: 230 have zero range and 6 nonzero range. This bounds sequence references; it does not establish the evaluator, RNG or playback speed. Non-grid rectangles and noncontiguous sequences remain inspectable but are not automatically converted. EAN records retain packed origin/extent and all four raw UV words (finite float values where possible), including records that fail native-grid eligibility.

A bounded preview can derive native grid-tile candidates and check contiguous tile order for a selected row orientation. Pairing with a material is manual; its main texture dimensions must match inferred extent and use identity tiling/offset. Preview Texture Sheet Animation uses a constant normalized tile midpoint for a single frame or a linear normalized range for a contiguous sequence over the preview lifetime. Row reversal is explicit. Source-hash checks detect stale bytes but do not prove asset identity. Original animation speed, frame selection, looping and Unity texture-orientation mapping remain unresolved; texture importer UV settings are not altered. The atlas-preview audit covers 14 EANs, 90 entries, 473 rectangles, 87 grid entries, 17 contiguous multi-frame entries (7 reversed), and 236 sequence references; 11 malformed variants are rejected.

LMT motion framing is covered in [Motion](Motion.md): 3 samples, 13 motion slots, 169 track descriptors and 60 encoded key spans totalling 48,444 bytes, of which 20 tracks use the quantised vector encodings across 1,747 keys with strictly positive nonterminal frame deltas.

## EPV providers and render-source closure

EPV v22 has a count at `+8`, followed by counted groups, including empty groups. In 18 samples, 58 groups contain 34 entries. Each observed record has a leading word, null-terminated EFL path, 226 unresolved parameter bytes, and an 8-byte remainder at the end of each sample stream. Other variants may differ. The leading word and payload are not assigned speculative meanings; entry names are ordinal, not emitter types. Paths are typed `rEffectList` references. Thirteen entries occur in the Mysree provider and three in the White Deer Inn provider.

All 34 entries have finite XYZ candidates at `+0x20` relative to the 226-byte parameter payload after the EFL path terminator. In `p_ma005_00`, all 13 triples map to region 05 using the original `st0100` SJA grid; the sampled inn and object-provider vectors are zero. This supports a source-centimetre position candidate, not parent binding, coordinate space, rotation, scale, trigger behavior or final particle origin. Later float-like fields are not established as positions; nonfinite candidates remain opaque. Across 31 EFLs, 264 conservatively scanned path candidates lie in bounded parameter spans and are associated with their owning source blocks, but none is a confirmed typed pointer.

ARC indices corroborate EPV type `0x12191ba1` and EFL type `0x6d5ae854`. Across seven archive inputs there are 69 unique OMPP definitions, 15 nonzero effect-provider references at `+60`, and 16 provider-entry references resolving to 13 unique EFL paths in their respective object archives. All 16 EFL envelopes pass the strict reference walk. In the broader probe set, 18 EPVs contain 34 entries and every EFL path is present. Repeated provider entries count individually; source files are retained once. Sampled objects with EPV references also have nonzero primary model hashes; an effect-only object branch is not verified on an original sample. Resolution uses the original OMPP hash/type pair, one matching EPV ARC entry with correct magic, structurally decoded `rEffectList` nodes and exact normalized EFL path/type/signature matches. It does not infer from path scans or cross-archive fallback; unresolved and ambiguous references remain reported. The provider audit counts 15 provider references, 16 matched entries, 13 unique object lists and 64 negative path/type/ambiguity cases; the broader set has 18 providers and 34 entries. The OMPP reference audit covers 183 references and 10 selection cases. Synthetic resolver coverage comprises 60 assertions for model-less definitions, duplicate providers, missing lists and duplicate list entries. A broader census has 2,639 OMPP records, 690 effect-provider references and 157 motion-list references; one stage probe retains 18/18 effect references from 17 providers as source-only. Original keyed translation playback and visible particle coverage are not established.

Across 31 EFL files, primitive `AnimPath +304` is corroborated as EAN (`0x4e397417`, magic `EAN`); PS4 `rEffectAnim` is DIE `0x51d3e`. Of 501 unique-block typed-slot occurrences, all 236 EAN references (14 distinct paths) and 23 MOD references (7 distinct paths) match exactly one correct-type/magic entry in their own archive. All 23 model occurrences have a same-stem MRL (`0x2749c8a8`), a companion candidate rather than an independently authored EFL slot. All 242 texture-slot occurrences (15 paths) lack a matching TEX in the sampled archives. Three texture slots share a stem with EAN; EAN is not a substitute for TEX. TEX type is `0x241f5deb`; texture payloads are absent from this corpus. Render-source resolution follows only bounded typed EFL paths, reports missing/ambiguous references and retains model/EAN and same-stem MRL source bytes; it does not traverse MRL textures, select animation, or infer transforms or particle rendering. The render-source audit covers 501 slots, 259 matches, 23 material companions and 1,503 negative cases.

## WEP and WSI weather

WEP v3 has an 8-byte signature/version header and seven sequential counted curves per file. Original PC samples have an empty curve at index 0, not an extra header word. The remaining six curves retain their original indices 1–6; nonempty curve 0 is structurally supported. Across four samples there are 120 keys. Each 40-byte record has a monotonically increasing time-like integer at `+0`, packed colour-like words at `+4` and `+24`, four floats at `+8` and three at `+28`. All times are below 86,400,000 and correspond to plausible time-of-day milliseconds; all 840 float components are finite. Common clear/fog/rain resources have identical times across their six populated curves within each file. Packed colour channel order, the seven scalar meanings, curve categories and interpolation are unresolved; these fields are not converted to Unity rendering parameters.

WSI v7 has a header at `+0..11`, a null-terminated `rTexture` class and path, one opaque byte and 11 floats. The sampled typed dependency is `scr/sky/hoshi2_BM`; semantic field order is unresolved. This does not decode SKY/WTF/WTL families; none of those signatures occurs in the sample bundles.

## SDL scheduler and static atmosphere

SDL v22 samples retain all tracks. Across nine resources there are 1,534 tracks and 1,436 paired key/value streams with bounded spans. Distinct key/value offsets define spans that can include padding; they do not declare key-record widths. Nine target-light links resolve to valid object tracks; eight wind words are null; nine 64-byte payloads contain 16 finite floats (`mHorizontalReduction` and `ToneCurveRGB`); eight command words are `clear`. Multiple keyframes did not occur in these nine samples, so animated-value evaluation is not established. Model, grass and the observed environment cubemap resource types map to Inspector resource classes; other type hashes remain visible. The parser preserves the existing static renderer projection; no sky/weather projection or animated effect playback is established, and EFS and multi-key SDL semantics remain unresolved.

Static atmosphere reads original single-key fields from `InfiniteLight`, `DayNightInfiniteLight`, `HemiSphereLightExt` and `ColorFogExt`. The preview maps directional records to editable lights; direction sign is negated by default, intensity multiplier is `0.15`, and shadows are off. Hemisphere upper/lower values become trilight sky/ground colours with their arithmetic mean at the equator. Fog uses linear distance and source RGB, converting centimetres to metres. These are approximations, not recovered original lighting or fog equations. The atmosphere-preview corpus has 5 records across 3 SDLs. Applying atmosphere replaces selected active-scene settings after confirmation and is not Undo-enabled or auto-saved; import does not change global settings.

The White Deer Inn SDL sample contains a directional, hemisphere and fog record; source fog distances are 10–100 m. Fog activation/blending and its density equation are unresolved. The outdoor common `fd000_f00` contains a day/night directional controller; only static source colour and direction are used. Original lighting/particle equations, triggers and complete transforms remain unresolved.

## Particle preview constraints

A model-less original EFL sample has SHA-256 `8e19471b67d09025050885e26998ba6120897ec717925d6f7a838e5f562a7d36`. Its nine entries are types 0 (4), 1 (3) and 5 (2), with four joint records. Seven entries reference `effect/tex/cm/t_cm00_00_BM`; two reference `effect/mod/cm/m_cm09_01/m_cm09_01_03`. Five entries have bit 0 set in the final word of the 16-byte lifetime record (hold candidate); four do not. Type-2 lifetime rows share type-1 16-byte framing in this sample, but their field semantics remain candidates. This sample establishes neither PC runtime equivalence nor subclass enum resolution. Its primary model hash and type are both zero; the EPV type is `0x12191ba1`. The entry-preview audit covers 9 rows and 5 hold flags; 3 malformed envelopes are rejected.

The corresponding source-backed preview reuses strict EFL framing and requires bounded generator/lifetime spans and typed path fields. It authors an editable native one-shot particle system for one selected row, with explicit material and (for type 5) mesh; texture entries use a billboard. Preview lifetime is expressed in seconds, size in Unity units, and initial burst count uses the candidate `SetNum` base, bounded by the `ParticleNum` candidate and a safety cap of 10,000. The object is at the origin and is an editable scene object, not an imported-asset modification or automatic placement. It infers no source transform, blend state, randomization, timing units, hold, movement, colour, original subclass renderer behavior or looping. It is an authoring bridge, not a whole-EFL simulator. In the sampled archive headers, only animation-path resource `effect/tex/cm/t_cm00_00` occurs (`0x4e397417`); neither the exact BM texture path nor the mesh path occurs. The EAN animation resource is not the missing TEX.

In that nine-entry sample, all `SetFrame` bases are 1, distance timing fields are zero and lifetime type is 1. Five entries carry hold bit 0 and are excluded from nominal timing. Unheld entries 5–8 have phase-base sums 30, 30, 16 and 16 frames; interval base is 10 and interval ranges are 10, 10, 0 and 0. These are source words, not a measured playback schedule. The nominal preview formula is `SetFrame/FPS` and `(Appear+Keep+Vanish)/FPS`; it is guarded to lifetime type 1, an all-zero lifetime flag word, zero distance fields, positive total and finite FPS in `[1,240]`. Default 30 FPS is an authoring choice, not an established original rate. Ranges, repeated emission, hold/release, phase fade, runtime corrections and original scheduling are not reproduced.

A separate schedule note reports zero `SetFrame` and lifetime phase ranges across all nine entries, conflicting with the preceding report of `SetFrame` base 1 for all nine; both source statements are retained without a reconciliation. In that second report, entries 5–8 have interval base 10, ranges 10, 10, 0, 0 and `LoopNum` base zero. Entries 0–4 have `LoopNum` base one and hold set. These words do not establish zero-loop sentinel semantics. PS4 inclusive frame-range evidence supports nominal minimum/maximum delay and lifetime for the guarded finite subset; maximum lifetime sums phase maxima and is a bound, not evidence of independent random sampling. Explicit preview bursts allow 1–100 repetitions, an interval and a 3,600-second total-duration cap; default is one burst. Native emission is a finite burst array with a nonlooping main module. Source loop counts, random intervals, hold and phase fade are not projected; overlapping bursts can be clipped by the source particle cap. The nominal-timing audit has 4 eligible timings, 5 held exclusions and 9 negative guards.

Ten distinct guarded scale streams contain 30 keys. All start at frame zero and have positive values at coefficients 0, 0.5 and 1; nine have zero range and one nonzero range. Nine distinct blocks also pass entry-preview guards; this is not a count of projected effects. The appearance audit has 30 coefficient evaluations and rejects 9 synthetic cases. `TryNormalizedSize` evaluates `base + coefficient * range`, divides by the first evaluated value and normalizes key frames to `[0,1]`. Preview eligibility requires finite positive initial size/first scale, first frame zero, at least two strictly increasing normalized times, finite nonnegative factors and bounded final Unity sizes; float-time collapse is rejected. The optional size-over-lifetime preview uses per-segment linear tangents; coefficient is chosen in `[0,1]` and defaults to zero. Original loop flags, interpolation, RNG, scale-add, generator scaling, timing/units and runtime correction are not inferred. Thirteen intensity streams remain inspection-only because values can exceed 1; packed colour order remains unresolved.

## Reproduction

The following commands use `<archive-dir>` for the supplied archive or probe directory. Expected-manifest arguments are package-relative test fixtures.

### Python

- `python Tests~/Reference/check_effect_weather.py <archive-dir>`
- `python Tests~/Reference/check_effect_parameters.py <archive-dir>`
- `python Tests~/Reference/check_effect_manifest_usage.py`
- `python Tests~/Reference/check_effect_movement.py <archive-dir>`
- `python Tests~/Reference/check_movement_keys.py <archive-dir>`
- `python Tests~/Reference/check_particle_paths.py <archive-dir>`
- `python Tests~/Reference/check_primitive_prefix.py <archive-dir>`
- `python -B Tests~/Reference/check_particle_keys.py <archive-dir>`
- `python -B Tests~/Reference/check_particle_auxiliary.py <archive-dir>`
- `python -B Tests~/Reference/check_object_effect_dependencies.py <archive-dir>`
- `python -B Tests~/Reference/check_particle_entry_preview.py <archive-dir>`
- `python -B Tests~/Reference/check_particle_nominal_timing.py <archive-dir>`
- `python -B Tests~/Reference/check_effect_render_sources.py <archive-dir>`
- `python -B Tests~/Reference/check_particle_atlas_preview.py <archive-dir>`
- `python -B Tests~/Reference/check_particle_appearance_preview.py <archive-dir>`
- `python Tests~/Reference/check_atlas_motion.py <archive-dir>`
- `python Tests~/Reference/check_environment_preview.py <archive-dir>`

### C#

- `dotnet run --project Tests~/Core -- --effect-weather Tests~/Reference/effect_weather_expected.json <archive-dir>`
- `dotnet run --project Tests~/Core -- --effect-parameters Tests~/Reference/effect_parameters_expected.json <archive-dir>`
- `dotnet run --project Tests~/Core -- --object-effects <archive-dir>`
- `dotnet run --project Tests~/Core -- --particle-entry-preview <archive-dir>`
- `dotnet run --project Tests~/Core -- --effect-render-sources <archive-dir>`
- `dotnet run --project Tests~/Core -- --atlas-motion Tests~/Reference/atlas_motion_expected.json <archive-dir>`
- `dotnet run --project Tests~/Core -- --environment-preview Tests~/Reference/environment_preview_expected.json <archive-dir>`

## E2D and GPT source candidates

E2D is a separate 2D effect family, identified by exact ARC type 0x276de8b7 and
E2D magic. The reconstructed Season 2 source gives a 32-byte header, revision
0x20120306, a 448-byte E2D_UNIT and 16-byte E2D_INDEX records. Each tagged word
has an 8-bit type and a payload-relative 24-bit offset. Unit words and all six
64-byte path slots are retained, including non-UTF8, nonterminated and empty
values. Zero offsets are absence candidates, not invented records. Nonzero
offsets must be inside the parameter area after the candidate index table.
Distinct sorted offsets define shared spans, not exact subclass boundaries.
Invalid offsets retain descriptors but suppress all block interpretation.
Eight generator/particle-common/lifetime/movement field layouts are exposed
only for unambiguous role/type and sufficient span length. Native path classes
are candidate metadata, not resource-loading instructions. No PC original
sample has validated this profile.

GPT is the original graph-patch resource, not a shader graph or an SDL track.
ARC extraction recognizes exact 0x6143e1bd and little/big-endian GPT magic.
The importer defaults to Unspecified; an explicit PS3 MTF02 or DDON PS4 MTF09
writer profile is required to traverse component dumps. Both use version
0x90428, but byte order and native sizes differ. Ten concrete class IDs, the
abstract Base declaration and 23 original port identities come from checkpoint
08; directions, PS4 native member offsets and categories from checkpoint 21.
All component bytes, raw list IDs, categories, 16-byte connection records,
unknown/duplicate IDs, unbound edges, direction errors and repeated port use
are retained. Iterative topology diagnostics report cycle-or-downstream
residue, not exact strongly connected components. An unknown or abstract
class stops traversal at its ID. No pointers, vtables, native callbacks,
resource loading, arithmetic, oscillator evaluation or render effects are
executed. PS4 Variable and Oscillator expose original tag/value and scalar
state words without interpreting callback bytes. PS3 uses its own offsets,
and the surveyed PC installation contains no GPT resources. A same-version little-endian file is not proof
of PS4 ABI.

The earlier EPV reconstructed loader is v20, reads eight fixed 64-byte EFL
paths and one E2D path, and has a variable-string derived writer; it does
not establish PC v22 parameter offsets. Do not replace the observed PC
framing by that source layout.
