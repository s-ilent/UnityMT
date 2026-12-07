# MT Framework Shader Formats

This document establishes byte-level framing and bounded semantic views for the original PC MFX shader package and its compiled SPK/DX9 package, with PS4 debug-ELF code and DWARF as cross-build evidence. It also records cross-version Windows PDB symbol evidence used to correct the shader-key trace. The measurements cover 2,904 MFX records, 1,815 function bodies, the indexed compiled program variants, and sampled original MRL/MOD resources; they do not establish a complete runtime shader-generation pipeline or rendering parity.

## Package and container framing

### Original PC MFX

The original `DDOShaderPackage.mfx` has SHA-256 `0a93cc47ca84fa686b734da6c1c0ee82d4b5787d1a716aa127c0f290a178d5ef`, size 1,315,517 bytes, and revision word `0x00214035`. Header `+12` is a count including slot zero; 2,904 actual record offsets begin at `+24`. Header `+16` points to the string table. Record `+0` is a string-table-relative name offset, so suffix sharing is valid. The upper half of record `+12` matches its one-based slot. The full handle is `(Bin.NameHash(name) & 0xfffff) << 12 | slot`; record `+8` low byte follows the MRL kind map `{0:2, 1:0, 2:3, 3:1}`.

Across the sampled corpus, all 5,919 original MRL command objects (64 distinct handles) and all 4,543 selections (59 distinct handles) match MFX identities exactly. `$Globals` is the PC name for the PS4 `CBLocal` handle. Exact package identity, kind, slot, record offsets, and bounded payloads are retained independently; a name or handle correspondence does not establish function selection semantics, sampler settings, or a constant-buffer member layout by itself.

### PS4 loader evidence and PC/PS4 framing boundary

The supplied PS4 debug ELF has SHA-256 `4236f598acc8f15893181455ed195e39dfa4dbfda4eeda8b56fcbd82312c63c0`. In the ELF, symbol-table addresses are VAs, not file offsets; in the examined sections file offsets equal VA + `0x4000`. File-backed instruction VAs in the shader-key region are `0xa0` below corresponding symbol labels.

- `rShader2::load(MtStream&)` at VA `0x11dff10` compares magic `0x0058464d` at `0x11dff70`, version `0x4035` at `0x11dff80`, and `0x21` at `0x11dff90`; it relocates pointers against the file base. PC section entries are 32-bit absolute offsets, unlike the PS4 runtime's 64-bit pointers.
- `rShader2::mapStatement(void*)` at `0x11dfc10` masks the low four bits at `0x11dfc44` for dispatch and recursively relocates child pointers, block arrays, and for-loop arrays. Its evidence is distinct from the PC's four-byte statement header and 32-bit child offsets.
- `rShaderPackage::load(MtStream&)` at `0x136af00` reads a 40-byte header, checks SPK magic at `0x136af44` and version `0x24` at `0x136af6d`. This is a separate compiled-resource path from the MFX syntax tree.
- `SHADER_CODE` DIE `0xe2694a` names the compiled bit, register count, code size, CRC, and code pointer.

The shader-key/request/creation symbols are `sShader2::createShaderKey` at `0x127e3c0`, `calcShaderID` at `0x127e170`, `requestShader` at `0x127d6b0`, `createShader` at `0x127c7a0`, `createVertexShader` at `0x1280dd0`, and `createPixelShader` at `0x1280e30`. These names establish key, request, and creation infrastructure, not runtime compilation.

## Function and statement framing

All 1,815 MFX type-2 function records have an eight-word directory at `+24`, including five absolute, aligned section offsets. The first 28-byte descriptor starts at `+56`; the additional descriptor table begins at `+84`, `+116`, or `+148`. The count candidate is bits `8..15` of word `+24`; the fuller descriptor count reads all 12 bits. All 8,931 additional named 28-byte descriptors fit before the next section offset. Directory offsets `+44`, `+48`, and `+52` are not assumed mutually ordered; sorted distinct offsets bound opaque program-like sections. The full record and intervening bytes remain retained. Descriptors expose names and exact words, not parameter direction/type semantics or GPU instructions.

For each function record:

| Location | Framing |
|---|---|
| `+24`, word 0 | Argument count bits `0..7`; local count bits `8..19`; immediate word count bits `20..31` |
| `+28`, word 1 | Object count bits `0..9`; dependency count bits `10..18`; remaining flags retained |
| `+36` through `+52` | Five absolute 32-bit offsets, in order: locals, immediates, statement root, objects, dependencies |
| locals | 28-byte base descriptors, with possible extra data before the immediate table; arguments are a subset of locals |
| immediates | Exactly four bytes per word |
| objects and dependencies | 16-bit record indices in separate tables; each table is independently 4-byte aligned |

Every object and dependency index in the supplied package resolves to a valid record, and all statement roots are blocks. The root shader syntax tree is separate from the compiled `rShaderPackage` resource path.

Statement type is the low nibble, using DWARF `STATEMENT_TYPE` DIE `0x26d941b8`:

| Value | Statement |
|---:|---|
| 1 | block |
| 2 | declaration |
| 3 | expression |
| 4 | if |
| 5 | while |
| 6 | for |
| 7 | do |
| 8 | switch |
| 9 | case |
| 10 | break |
| 11 | return |
| 12 | continue |
| 13 | discard |

PC statement nodes have a four-byte header followed by 32-bit offsets, not the PS4 padded 64-bit pointer representation. Block count is `header >> 16`; expression token count is `header >> 4`. A `for` carries two pointers, initializer count in bits `16..23`, and iterator count in bits `24..31`. A null child offset is absent. The bounded corpus traversal rejects cycles, aliases, gaps, and overlaps.

The complete function-body audit accounts for `488,884/488,884` bytes across 1,815 bodies and 22,704 statements: 2,476 blocks, 5,196 declarations, 12,550 expressions, 599 ifs, 2 whiles, 69 fors, 5 switches, 39 cases, 41 breaks, 1,714 returns, and 13 discards. No `do` or `continue` statement was observed. The package contains 8,931 local descriptors (3,735 arguments), 9,195 immediate words, 6,027 object indices, and 2,391 dependency indices. AST framing also records 20,889 nonzero statement edges; 24,047 local-variable tokens, 6,273 package-variable tokens, and 5,453 structure-member tokens have bounded local/package indices. The structural audit rejected 15,691 malformed input mutations.

All 70 type-7 technique records have a 28-byte header, a 40-byte pass array with the low 16 bits of `+24` as its count, and an optional 32-byte extra-descriptor array with the high 16 bits as its count. There are 248 named passes, each with a parent slot matching its containing record. Of 519 nonzero handles in the first six words, every one resolves by exact full type-2 handle. All six slots are retained; no universal stage assignment is inferred. `TSystem/Copy` links `VS_System` and `PS_SystemCopy`. Seven material techniques also have a named `Segmentation` descriptor with a local value pointer and value word 1. The function/technique audit records 10,746 named descriptors including first descriptors, 519 exact links, and rejects 10,890 function and 357 technique boundary/identity mutations. Malformed function or technique structure leaves record identity and raw bytes intact rather than publishing partial expansion.

### Original function annotations

The PC function prefix before local descriptors has 0, 1 or 2 annotation
records: 28-byte named descriptors followed by contiguous four-byte values.
Annotation boundaries and string-table offsets are checked independently of
the existing function body. The retained graph exposes original value words,
bounded raw string bytes and optional UTF-8/CP932 candidate text. CP932 is
optional platform support; bytes remain authoritative. Case is preserved.
A rejected annotation prefix does not erase the function or its AST.

The independent checkpoint 24 audit of the original PC package found 189
annotations, including 2 ReferenceFunction, 18 DefaultFunction and 177
strings; 157 strings are not UTF-8. Named function targets resolve within the
same MFX only. ReferenceFunction names the original function; the annotated
owner is the candidate replacement. DefaultFunction is separate. Unresolved
names remain unresolved. Native function-state CRC candidate:
`((originalHandle ^ selectedHandle) & 0xfffff000) | (selectedHandle & 0xfff)`.
Self-selection retains the selected slot with zero high hash bits. No
annotation is automatically applied, no queued replacements are executed.

## Expression tokens and operands

The expression token low nibble uses `SEQUENCE_TYPE` DIE `0x26d93cc4`:

| Value | Token |
|---:|---|
| 1 | `SQT_VARIABLE` |
| 2 | `SQT_OPERATOR` |
| 3 | `SQT_SUBSCRIPT` |
| 4 | `SQT_IMMEDIATE` |
| 5 | `SQT_FUNCTION` |
| 6 | `SQT_MFUNCTION` |
| 7 | `SQT_INTRINSIC` |
| 8 | `SQT_CAST` |
| 9 | `SQT_STRUCTCAST` |
| 10 | `SQT_CONSTRUCT` |
| 11 | `SQT_MEMBER` |
| 12 | `SQT_SYSTEM` |
| 13 | `SQT_DEFAULTARG` |
| 14 | `SQT_IMMEDIATECONSTRUCT` |

Packed fields corroborated by DWARF are: `SQ_VARIABLE` DIE `0x26d9534d`, cbuffer bits `4..19`, variable bits `20..31`; `SQ_OPERATOR` DIE `0x26d9538a`, `argument_num` bits `4..15`, `optype` bits `16..31`; and `SQ_MEMBER` DIE `0x26d95459`, member bits `4..15`, structure bits `16..31`. Operator enum DIE is `0x26d94052`. The PS4 bitfield offsets are MSB-relative in DWARF and are converted to PC low-bit shifts. All 11 observed token kinds expose named original fields; the unobserved `SQT_SYSTEM`, `SQT_DEFAULTARG`, and `SQT_IMMEDIATECONSTRUCT` retain packed words. Uncorroborated immediate-union shapes and raw method/intrinsic codes are not assigned guessed meanings. Subscript component indices and dimensions remain independent fields, not evaluated values; cast reserved bits remain present.

Additional DWARF evidence for observed families: `SQ_SUBSCRIPT` DIE `0x26d953c7`; `SQ_IMMEDIATE` `0x26d95496` (nested union); `SQ_FUNCTION` `0x26d94f9b`; `SQ_MFUNCTION` `0x26d955a6`; `SQ_INTRINSIC` `0x26d955e3`; `SQ_CAST` `0x26d95620`; `SQ_STRUCTCAST` `0x26d95690`; and `SQ_CONSTRUCT` `0x26d95790`. Class and data enums retain original `CT_*` and `DT_*` names. `argument_num` is the raw encoded field, not a generic operand arity; ordinary arithmetic operators encode zero.

The audit observes 77,759 expression tokens across 1,815 functions: 7,720 subscripts, 9,180 immediates, 2,294 direct function calls, 1,585 member calls, 2,960 intrinsic calls, 92 casts, 206 structure casts, and 2,153 constructors. All 2,294 direct calls and 206 structure casts resolve to exact type-2 and type-8 slots. The 9,180 immediate tokens reference all 9,195 per-function immediate-table words exactly once within their functions, including `easeIn`'s 16-word float matrix at index 3 (token `0x00344144`). Corroborated float/int scalar, vector, and matrix windows are bounded; original words remain authoritative. The AST token-link count is 47,453, including links to the first immediate word of each span or to the target package record. The audit rejected 2,954 additional immediate/call/cast mutations.

A candidate postfix operand forest is derived separately from the authoritative packed token stream. The 30 observed operator codes comprise six unary codes, 23 binary codes (including distinct `OP_QUESTION` and `OP_COLON`), and `OP_STRUCT` with explicit nonzero `argument_num`. Variables and immediates are leaves; subscript, cast, structure cast, and member tokens consume one operand; direct calls, intrinsics, and constructors consume their encoded argument counts; member calls additionally consume one receiver candidate. All 164 `OP_QUESTION` tokens are consumed by `OP_COLON` at input zero; both original nodes remain and no execution order or lowered ternary is inferred. `PS_WaterMask` and `PS_DDMaterialWaterDepth` each contain a four-root return expression with four immediate tokens and no explicit aggregate constructor; the roots remain ordered without asserted aggregate semantics.

`operandTokenIndices` stores one-based token indices in stack order; per-token `firstOperand`/`operandCount` gives slices, while each expression retains ordered `expressionRoots` and `operandStatus`. Unknown arity, underflow, an unpaired conditional, or an empty expression discards only that expression's derived edges and sets `operandCount=-1`; the raw AST remains. Independent counts: 12,550 expressions, 77,759 tokens, 65,203 operand edges, and 12,556 roots (12,548 single-root and two four-root expressions), with 164 conditional pairs. 37,650 malformed operand streams were rejected.

PS4 DWARF recovers `FUNCTION_TYPE` DIE `0x26d93d86` (110 entries) and `STATEMENT_ATTRIBUTE_TYPE` DIE `0x26d94216` (18 entries). All 2,960 intrinsic calls (41 observed codes) and 1,585 member calls (7 observed codes) map to original `FT_*` identities, with unknown codes unnamed. Cross-build examples are `max4`/`FT_MAX`, `FSystemCopy`/`FT_SAMPLE`, `FDistanceFogExp`/`FT_EXP`, `FWindSinCosCurve`/`FT_SINCOS`, and `GS_GSDOFFilter`/`FT_APPEND`/`FT_RESTART_STRIP`. These names do not establish call execution semantics. Statement-attribute names are retained alongside original bits.

`FTransparencyAlpha` uses `MATERIAL_CONTEXT` (record 132) and `CBMaterial` (record 526). Its four return words are `00000001`, `008400fb`, `001020e1`, `002a0002`; the inferred postfix candidate is local 0 member 15 (transparency), `CBMaterial` member 1 (`fTransparency`), then multiply (operator 42), equivalent in notation to `context.transparency * fTransparency`. `FAlbedoMap` object links are `MATERIAL_CONTEXT`, `tAlbedoMap`, `SSAlbedoMap`, `FUVAlbedoMap`, `$Globals`; its dependency links are `tAlbedoMap` and `FUVAlbedoMap`. This is a syntax/operand view, not a complete expression/dataflow model, type system, evaluator, or HLSL generator.

## Structure declarations and input layouts

PS4 DWARF `STRUCT` DIE `0x26d93253` and `VARIABLE` DIE `0x26d90593` corroborate the PC 32-byte type-8 structure header and 28-byte member descriptors. All 247 type-8 records are imported as bounded declarations: 1,485 members, 13 nested-structure slots, 1,364 semantic names, and 1,618 annotation descriptors with original scalar words. Retained fields include descriptor words, class/size/attribute, scalar/vector/matrix type and element counts, semantic names, nested slots, and annotations. String annotations resolve against the package string table. The 794 `Format`, 794 `Offset`, 27 `Start`, and 3 `Instance` annotations carry original vertex-format and input-layout metadata, including `F16`, `F32`, `S8N`, `U8N`, `S16N`, `SCMP3N`, `COLOR4N`, and `U8NL`; case variants remain exact. The 5,453 `SQT_MEMBER` references resolve to canonical member nodes in all sampled functions. Unavailable or invalid members retain the enclosing record reference. Nested structures link to original records. The structure audit rejected 730 malformed mutations. Unsupported member initializers or annotation shapes leave the structure opaque unless the tail is covered exactly without gaps or overlap. No attribute conversion, layout matching, or weight normalization follows from the annotations alone.

MFX record type `0x89` has a 32-byte fixed input-layout header followed by `count` eight-byte element descriptors. `+24/+26` are count/stride (`u16`). Each descriptor retains its original string-table-relative semantic and packed word. Candidate byte offset is `(word >> 22) & 511`; bit 31 is retained independently (three observed instance attributes); low 22 bits retain format/other fields and low six bits are an index candidate. The 118 input layouts and 791 descriptors frame exactly, with bounded candidate starting offsets. The packed fields do not establish DXGI types or weight normalization.

A name normalization that removes underscores and ignores case, together with equal member counts, ordered `Offset` values, and `Instance` flags, correlates 109/118 input layouts and 762/791 descriptors. Nine layouts remain unbound (seven have no normalized name; two lack annotations). Original `Format`, member name, semantic, class/type/dimensions, `Start`, and source descriptor/value offsets are retained, and each input element links to its original structure member. `IASkinTB8wt` declares `S16N` at `+6` (`Start 0`), `U8N` at `+12` (`Start 1`), and `F16` at `+28` (`Start 5`); residual weight arithmetic is unresolved. `IASkinTBN2wt` declares joint format `F16`. The correspondence audit found 109 matches and 762 descriptors, and rejected 654 correspondence mutations.

All 559 sampled MOD groups across 93 unique resources match full MFX handle and stride, covering nine distinct layouts. `IASkinTB1wt` names Joint at `+6`, Normal at `+8`, Occlusion at `+11`, Tangent at `+12`, and `UV_Primary` at `+16`; `IASkinBridge1wt` names Joint at `+6`. These corroborate the rigid decoder, not general multi-weight semantics. `IANonSkinBCA` has `UV_Primary` at `+16` and `UV_Extend` at `+20` in 12 sampled groups; the existing legacy conversion selects `+20`. This discrepancy is recorded without treating it as a resolved UV choice. Other layouts include additional UVs, vertex colours, and weights. The original input-layout audit rejects 354 malformed mutations.

`ModelSourceGroup.pcAttributeViews` indexes named descriptor-based windows into retained MOD snapshots with component width/count, source descriptor offset, and candidate encoding. Exact MFX handle/stride matching is mandatory. Known positions and UVs expose finite float candidates; quantized positions, packed normals, colours, joint, and weight fields expose original integer words/bytes. Aliases remain distinct names sharing original bytes. Unknown formats and alternate streams retain raw payload/descriptors. No weight normalization or bone-palette interpretation follows.

An ELF read of `nDraw::InputLayout::read(float*, INPUT_ELEMENT const&, void const*)` at VA `0x115d190` gives bit extractions `(22,9)` for byte offset, `(6,5)` for format, `(11,7)` for stored count, and `(18,4)` for destination start. Code 14 scales count/start by four; codes 11/12 scale output count/start by three. `getFormatSize` is at `0x1c1cdb0`, `getElementCount` at `0x1c1cd70`, the read jump table at `0x115d7bc`, and reciprocal/curve constants at `0x1f6848c` (file offsets in these sections are VA + `0x4000`). Codes 6/12 occur in CPU dispatch but not in this PC descriptor corpus; code 12's original name is not established.

The storage audit bounds 791/791 descriptors and finds 762/762 linked annotations agreeing; it records 16 nonzero destination starts and rejects 2,373 invalid shape mutations. Generic strided views use exact format/count fields rather than semantic whitelists. Original storage words remain authoritative. Optional CPU-reader-style interpretations cover signed/unsigned integers, normalized formats, IEEE F16/F32, biased 10-bit packed triples, unsigned triples, nonlinear `U8NL`, and `COLOR4N`; they are not bit-exact CPU execution (notably for F16 subnormals/exceptional values) or graphics-API vertex-fetch equivalence. Signed normalized values use reciprocals `1/127` or `1/32767` without clamping; code 11 uses `(q-511)/511`; `U8NL` uses `x/(1.001-x)` for `x=q/255`. Alternate stream descriptors are retained but not projected into a MOD group's interleaved window; unknown or oversized storage keeps the raw descriptor and declines a numeric view.

Measured MOD views: 93 resources, 559 groups, 4,545 views, 2,467,065 attribute instances, 5,531,863 stored elements, and 5,694,957 decoded component positions. An earlier named-view count is 4,545: 1,988 aliases by byte/shape and 2,557 distinct per-group byte/shape views over 289,192 vertices and 2,467,065 attribute instances. 528 nonfinite float attribute instances are 264 `IANonSkinBCA` extended-UV values counted twice as `TexCoord` and `UV_Extend` aliases; primary UV values are finite. Original MFX descriptions for `IASkinTBN2wt`, `IASkinTBC4wt`, and `IASkinTB8wt` fit candidate split weight/joint windows, but corresponding multi-weight MOD payloads are absent from these probes. Weight widths remain candidates, not a runtime skinning decoder.

### Skinning declarations and expression arithmetic

The original PC AST audit follows exact indexed joint/weight operands, matrix lookup targets, ordered sums, assignment/accumulation, and return expressions in all 12 weighted `FSkinning`/`FSkinningPF` variants. One-weight functions return the selected joint matrix. Ordinary 2/4/8-weight functions (including non-PF branch variants) and non-branch PF functions reconstruct the last weight as one minus the ordered sum of the other weights. `FSkinningPF4WeightBranch` and `FSkinningPF8WeightBranch` instead reconstruct weight zero. These expressions contain no clamp or renormalization; branch guards remain syntax, not executed-path evidence. Every return descriptor is a float matrix with 4 columns and 3 rows. The shader input arithmetic does not establish which MOD layout is associated with a function or whether packed joint/weight values are decoded as assumed. `unpackU8U8` has floor/divide/subtract arithmetic for two-byte unpacking, but its use for MOD joints is not established.

Function return/local descriptors expose the same original `VARIABLE` class and type union as structure members. Across 10,746 descriptors (1,815 returns; 8,931 locals including 3,735 arguments), there are 8,722 numeric declarations: 2,758 scalar, 5,862 vector, and 102 matrix; plus 2,009 structure references and 15 unresolved object unions. All structure slots resolve to type-8 records. Direct-call argument count equals target declaration in 2,262 cases and is one fewer in 32; this does not establish arity enforcement or default-argument inference. Invalid declared structure slots leave the AST intact.

The token/declaration audit verifies 34,939 original references: 24,047 locals, 3,145 constant-buffer members, 5,453 structure members, and 2,294 direct-call returns. Of these, 34,691 have bounded numeric or structure declarations: 7,654 scalar, 18,092 vector, 1,008 matrix, and 7,937 structure; 248 local object declarations retain provenance without a decoded type. Package variables include 1,571 texture, 1,552 sampler, and five comparison-sampler tokens, each with index zero. No type is inferred for these package-variable tokens or for arithmetic/intrinsic outputs. An independent resolver rejects 8,598 out-of-range member-index mutations.

`VS_MaterialNull` copies position, weights, and joints from `MATERIAL_INPUT` to `WORLD_COORDINATE_INPUT`; `FWorldCoordinate` calls `FWorldMatrix`, which copies weights/joints into `SKINNING_INPUT` before calling `FSkinning`. Each of these three input structures declares both arrays as `float[8]`. This path already assumes converted attributes; the conversion from concrete IA inputs is not shown. `FJointMatrix` and `FJointMatrixPF` construct UV from `index * CBSkinning.fMatrixMapScale + fMatrixMapOffset.x` and `fMatrixMapOffset.y` (component interpretation inferred from swizzle codes). Original `FT_SAMPLE_LEVEL` calls use `SSPoint`, level zero, and offsets `(0,0)`, `(1,0)`, `(2,0)` on `tMatrixMap`/`tMatrixPFMap`, assigning three float4 matrix rows. The three `*FromCBuf` functions index `fJointMatrix`, `fJointMatrixPF`, or `fJointMatrixEx` directly. Their declared arrays are 32, 32, and 85 `float3x4` matrices, respectively. This does not establish a MOD-to-function variant association, generated input adapter, bone-palette mapping, or runtime shader evaluation.

## Constant buffers and storage

All 202 type-0 PC MFX records share a 40-byte header, 28-byte member descriptors, and trailing default-word array. The package has 838 named descriptors and 6,948 default words. Offsets are strictly increasing and bounded by the next descriptor or buffer end. Shape candidates require type low nibble 1, 3, or 4; columns and rows 1–4; array count at least 1; and product within the member window. These candidates cover 816 descriptors and 5,175 words. The other 22 descriptors include aggregate lighting/shadow/outline types and retain 1,244 bounded words without an element shape. Another 529 words lie outside candidate member extents. All descriptor words and default bytes remain retained; numeric codes 3 and 4 are not interpreted as floats.

Examples: `CBJointMatrix` declares a candidate `32 × 3 × 4` array (384 words), `CBJointMatrixEx` `85 × 3 × 4` (1,020 words), `CBFog` has 19 members, and `CBLocalWind` has five. `CBDynamicLighting` has eight opaque 48-word member windows. These declarations do not establish CPU-side bone-palette mapping or original vertex-weight arithmetic.

For `$Globals` and `CBMaterial`, record `+24` holds word count and member count as two `u16` values; `+32/+36` point to the 28-byte member-descriptor table and trailing default words. Member `+16` bits `8..23` select the starting word. Member `+8` contains candidate shape fields: columns bits `4..7`, rows bits `8..11`, and array count bits `20+`. `$Globals` has 36 members, 88 words, and 82 member words; `CBMaterial` has 7 members, 32 words, and 32 member words. The original PC MRL corpus has 232 spans of each buffer matching the corresponding size: 352 bytes for `$Globals` and 128 bytes for `CBMaterial`. Across them, 9,976 member instances expose 26,448 bounded words. `fTransparency` is `CBMaterial` word 3; previously named local members agree with the PC descriptors. The constant-buffer boundary audit rejected 606 malformed mutations.

The 5,453 structure-member tokens resolve to canonical member nodes. Constant-buffer tokens link directly to their canonical descriptor when indices are valid. Original member names and descriptor locations are established; candidate shapes are not execution semantics. Types outside the float-family shape candidates retain raw words without float reinterpretation.

### MRL handles and member-offset evidence

Across 5,919 commands in 78 unique original PC MRL resources, each command's third word is a shader-object-handle candidate whose low 12 bits equal the tag's upper 12-bit slot. Of 64 distinct full handles, 40 match named PS4 `DW_TAG_variable`/`DW_AT_const_value` declarations exactly, covering 5,118 commands (kind 0: 3,790/4,543; kind 1: 501/511; kind 2: 408/408; kind 3: 419/457). Exact examples: `0x6c80120e` `CBMaterial`, `0x7b2c216e` `CBLocal`, `0xcd06f36d` `tAlbedoMap`, `0x22660370` `tNormalMap`, `0xcaa79220` `SSAlbedoMap`. The handle audit rejects 10,236 negative kind/slot mutations; a source-graph audit covers 78 resources, 237 materials, and 511 bounded constant references. The 24 unmatched identities cover 801 commands and remain raw; no slot-only name is assigned. Candidate constant spans retain all associated named buffer handles from their commands, including aliases. Names identify shader objects, not selected function variants, sampler settings, or member layouts.

PS4 actual `.text` VAs, rather than inconsistent symbol labels, establish the following accessors. At `0x116ac1d` and `0x116ace8`, scalar accessors fetch `CBLocal` (`0x7b2c216e`) and use BEXTR control `0xa0c` to select handle bits `12..21` as a float-word index. At `0x116ac6d`, the vector setter additionally uses BEXTR `0x20a` plus one to determine component count. Offsets below are relative to `CBLocal`; call-site immediates are actual addresses.

| Original name | Handle | DWARF DIE | Call-site immediate address | Byte offset | Float count |
|---|---|---|---|---:|---:|
| `fAlbedoColor` | `0x5b801801` | `0x1dfdebd` | `0x8754f` | 4 | 3 |
| `fDetailNormalPower` | `0x5b808001` | `0x1dfdf16` | `0x8f6bf` | 32 | 1 |
| `fSpecularColor` | `0x5b828801` | `0x1dfde99` | `0x87482` | 160 | 3 |
| `fShininess` | `0x5b82b001` | `0x1dfdf28` | `0x8f6d9` | 172 | 1 |
| `fEmissionColor` | `0x5b82c801` | `0x1dfddfa` | `0x87526` | 176 | 3 |

Base-colour accessors at `0x1166949` and `0x1166aab` explicitly fetch `CBMaterial` (`0x6c80120e`) and write/read its first four floats. They are represented as `BaseColor (accessor)` rather than equated to `fDiffuseColor` or `fTransparency` without membership evidence. Both buffers have bounded PC spans of 352 and 128 bytes, 232 occurrences each. Retain component bits and finite interpretations with absolute and relative offsets, handle, and DIE provenance; member schemas require exact named buffer handles, exact observed span size, and no conflicting alias, including unnamed handles. Remaining words stay retained. PS4 accessor evidence and PC span framing are distinct; PC executable text scan did not find the full exact member immediates. Cross-build member values are candidates, not direct PC runtime proof; water and other member names remain unresolved as to buffer membership.

The member audit measures 1,392 candidates, 3,480 finite components, 928 negative size cases, and 464 negative aliases; it checks five exact member DIEs, five actual call sites, and five accessor instruction sequences. The subsequent colour-member view contains 2,088 member views (696 added), 5,800 finite components including overlapping RGB views (5,104 unique source words), 928 wrong-size and 464 conflicting-alias checks, eight named DWARF member declarations, and six explicit accessor call sites with original read/write instruction sequences. An exact immediate scan of the supplied PC executable finds none of the eight member handles; direct PC verification is not established.

The PS4 material colour update at actual `.text` VA `0x88120–0x883e2` fetches `CBMaterial` through `0x1166990` with handle `0x6c80120e`, reads RGB at offsets 0 and 16, tags those values with named member handles, then writes updated values through BEXTR-derived word offsets and component counts. It obtains the albedo-blend vector through pointer accessor `0x116ad30`, which fetches `CBLocal` and indexes words with BEXTR `0xa0c`.

| Buffer | Member | Handle | DWARF DIE | Byte offset | Width |
|---|---|---|---|---:|---:|
| `CBMaterial` | `fDiffuseColor` | `0x83800801` | `0x1dfde87` | 0 | 3 |
| `CBMaterial` | `fReflectiveColor` | `0x83804801` | `0x1dfddd6` | 16 | 3 |
| `CBLocal` | `fAlbedoBlendColor` | `0x5b804c01` | `0x1dfdeab` | 16 | 4 |

The blend accessor at `0x88301` calls `0x116ad30`; width derives from handle bits `10..11`, and the later vector setter supports that width. The observed read copies RGB and synthesizes a fourth component of 1 in that routine; use of the fourth source component is not established. `fDiffuseColor` intentionally overlaps RGB of the four-float `BaseColor (accessor)` view. The fourth base-colour component remains unnamed; do not infer `fTransparency` or alpha semantics. Exact buffer handle, span length, and alias guards are required. PC membership remains a cross-build candidate, not shader reflection.

MRL kind-0 commands carry object handle at `+8` and a distinct selection handle at `+4`. Persist selection slot (low 12 bits), upper 20 bits, exact equality with object handle, optional name, and DWARF declaration offset; require object slot/tag agreement and do not interpret other command kinds. The 78-resource PC corpus has 4,543 kind-0 commands, 66 distinct object/selection pairs, and 59 distinct selection handles: 3,097 equal and 1,446 different. Equality does not prove default/no-op semantics. Shared selection `0x912725a5` occurs with five object handles; `0xc4ef15a6` with four; both names and behaviors are unknown.

The alternate pair `FDiffuse` (`0xfdb6f599`) → `FDiffuseConstant` (`0xfe58e59a`) occurs once. Exact PS4 variable DIE `0xd496f61` verifies the latter name/value. Only that exact pair receives the alternate name; 3,026 equal-handle commands inherit previously verified object names. There are 3,027 named selections and 1,516 unresolved. Upper 20 bits equal the low 20 bits of complemented CRC32(name) for 39/40 previously named objects plus `FDiffuseConstant`; `CBLocal` is an exception. This pattern corroborates names but is not a unique or universal name-resolution algorithm. The selection audit checks 4,543 selections and 9,086 negative kind/slot guards; it verifies 40 existing PS4 object declarations and one alternate declaration.

### Material binding candidates and generated LUT metadata

MRL command tags retain the original group bits 4–19, the native command kind
name (FUNCTION, CBUFFER, SAMPLER, TEXTURE, PROCEDURAL), destination slot and
duplicate destination diagnostics. Exact package identity (MRL header +16,
MFX header +8) gates cross-package bindings; mismatch clears prior bound
names, member views, closure and state CRC candidates. Native function CRC
candidates are available only for resolved original and selected handles.

Texture binding zero is a distinct native shader-default candidate; nonzero
indices retain original table links or unresolved status. DTI-zero texture
rows expose a 64-byte LUT_INFO candidate in the existing union window, not
a resource filename. The earlier reconstructed native declaration supplies
mode, format, width, height, min/max, two parameter words and two arrays
of eight u16 Hermite key words. The native PS4 generator evidence identifies
format 14 and six modes; positive even width 2N yields N samples followed by
N consecutive differences. FFFF key values and nonfinite scalar words remain
raw. No LUT texture is generated; no PC DTI-zero sample has validated the
layout. Strict material projection refuses these generated-table candidates
rather than attempting external texture paths. Existing default-texture index
rejection in the strict projection remains unchanged.

Original material descriptor +48 and +56 words are retained as animation
size and offset candidates from the native declaration. No animation pointer
is followed. PS4 native animation types, key widths, procedural curves and
four-slot update policy do not establish a PC disk envelope.

## Render-state records and backend translations

The original MFX contains 138 blend records (type 4), 40 depth/stencil records (type 5), 21 rasterizer records (type 6), and 57 sampler records (56 type 3, one type 10): 256 records total. All packed payload words and source offsets are retained. Blend and rasterizer payloads are 16 bytes, depth/stencil 8 bytes, and sampler payloads 32, 64, or 96 bytes. Optional sampler extensions total 120 words and remain opaque. The independent state audit covers all 256 state records.

Cross-build name-correlated blend candidates: word 0 bit 0 alpha-to-coverage, bit 1 blend enable, bits `9..15`/`17..23` source/destination factor codes, bits `25..31` operation code. Words 2 and 3 hold eight byte-sized colour-write-mask candidates, each 0–15. Names `BSAdd`, `BSBlendAlpha`, `BSBlendInvAlpha`, `BSBlendRevSub`, `BSAddRGB`, and per-channel write variants corroborate the comparisons. Depth word 0 bits 0 and 1 are candidate depth-enable/write bits; `DSZWrite` also sets bit 0, so it is not an independent test-disable flag. Rasterizer word 1 contains a signed depth-bias candidate; `RSMeshBias1–12` have increasingly negative values. No D3D/Unity enum mapping, blend equation, or sampler-extension semantics follow from these candidates. Unsupported payload sizes remain opaque; invalid masks retain raw words and omit mask interpretation.

PS4 descriptor DIEs: `BLEND_DESC` `0x26d916ae`, `DEPTHSTENCIL_DESC` `0x26d91a90`, `RASTERIZER_DESC` `0x26d918bd`, and `SAMPLER_DESC` `0xe26154`. Enum DIEs identify blend factors `0x2483206c`, blend operations `0x248320db`, comparisons `0x20194`, culling `0x12bc830c`, and fill `0x24d41c15`. They establish member names and packed bit ranges. Across PC records, 3,320 named fields and 18,993 unassigned bits remain in original words. Blend enable is eight bits, with three records valued 3; the older one-bit candidate remains represented for compatibility. Alpha blend factors/operations are separate. PC write masks begin at `+8`, not PS4 `+7`. The common first sampler word is named, but the PC tail differs from the 56-byte PS4 descriptor and remains opaque. Stencil operation/filter/address numeric codes remain unnamed without corroboration. These cross-build views are not verified PC API translations or runtime precedence.

PS4 backend enum evidence: `DepthStencilState` reads the stencil translation table at VA `0x1c1cd50` (RIP-relative instruction `0x115b8d3`); original codes 0–7 map to Gnm 0, 1, 4, 5, 6, 7, 8, 9. `SamplerState` reads address translation table `0x1c1df10` (instruction `0x134985a`); original codes 0–4 map to Gnm 0, 1, 2, 6, 3; other values remain unlabelled. Gnm `StencilOp`, `WrapMode`, and `FilterMode` enum DIEs are `0x1c251`, `0x72f911`, and `0x72f94b`. These are backend enum identities, not MT enum names or PC API codes.

Sampler constructor dispatch at `0x134960c` uses an 18-entry jump table at `0x13499ec`; five filter cases observed in the PC package are checked individually. Word-2 masks are filter-specific masks, not complete register values:

| Original code | Filter candidate | Word-2 mask | Comparison flag | PC count |
|---:|---|---:|---|---:|
| 0 | point | `0x05000000` | false | 12 |
| 6 | linear mip-point | `0x05500000` | false | 11 |
| 7 | linear | `0x0a500000` | false | 28 |
| 8 | anisotropic | `0x0af00000` | false | 5 |
| 15 | comparison | `0x05500000` | true | 1 |

Code 15 takes the mip-point branch at `0x134973b`, not the same mip branch as code 7. The PC corpus has 171 address fields (0:63, 2:101, 3:7) and 240 stencil-op fields (0:218, 2:14, 6:8); all 468 observed fields have separate backend views. Other filter codes remain untranslated. `SAMPLER_DESC` DIE `0xe26154` places `lod_bias` at `+4`; all 57 PC float words match, including `SSEnvMapLODBias1–5` and `SSShadowVarianceMIP0` (`-16`). Total named state fields: 3,377. PC sampler min/max and border-colour offsets remain unverified; PS4 padding is not transposed.

MRL material header words 3/4/5 at byte offsets `+12/+16/+20` resolve by exact full handle and expected type to PC MFX blend/depth-stencil/rasterizer records: `BSSolid` 224, `BSBlendAlpha` 13, `DSZTestWrite` 235, `DSZTest` 2, `RSMesh` 214, `RSMeshCN` 23. Original words remain intact; no Unity render-state mapping is inferred. These header state references remain distinct from per-pass state words below; no inheritance or precedence is assumed.

## Texture declarations

All 196 PC MFX `OT_TEXTURE` records have a 44-byte fixed prefix, followed by a contiguous 28-byte `VARIABLE` annotation array and original value words (16,592 bytes total). Packed type at `+24` has observed low-byte codes 1/2/3/6 matching PS4 `TEXTURE_TYPE` DIE `0x1f2d2`: `TT_1D`, `TT_2D`, `TT_3D`, `TT_CUBE`, with counts 16/159/2/19. Preserve the entire packed word, four original default words at `+28`, and every annotation descriptor/value.

There are 186 annotations: 168 `NullValue` float4 values (exactly matching each record's fixed default words), 15 `SasUiDescription`, 2 `SasUIDescription`, and 1 `SasResourceAddress`. The 18 strings round-trip byte-exact through CP932 in the independent parser: 17 Japanese descriptions and one ASCII path. `tEnvMap` names `system\\texture\\DefaultCube_CM.dds`; it is an original authoring path, not an automatically resolved Unity texture. Unknown or malformed annotation shapes remain opaque without erasing the package record. The texture declaration audit covers 196 records and 186 annotations, rejecting 700 malformed cases. Every one of the 2,904 original record identities has a structured payload view, but opaque state tails, aggregate types, and function semantics remain incomplete.

Six independently audited AST functions establish texture/display arithmetic: `encodeSRGB` applies `sqrt(rgb)`; `decodeSRGB` squares `rgb`; both leave alpha unchanged. `FDevelopDecode_RGBI` and `FDevelopDecode_RGBY` return source RGB with alpha 1 and are developer-display functions, not inverse HDR encoding. `FDevelopDecode_RGBN` maps RGB from signed to display range via `(rgb+1)*0.5`, alpha 1. `FOutputEncodeRGBI` uses scale `max(1/max(max(r,g),max(b,1)),0.01)`, multiplies RGB by that scale, and returns the scale as alpha. These expression findings do not establish which original TEX format or material invokes a function.

## Compiled shader package and variants

An archive-index survey of 122 supplied PC ARCC v7 probe archives and 1,637 index entries found one shader-class match and no unsupported archives; it was not a full-client scan. The matching entry is `ddon-research.zip/root.arc`, `sc\\DX9\\root`, decompressed size 7,257,348, magic `SPK\\0`, and `u16` version `0x24`. PS4 `rShaderPackage::load` checks the same magic/version at `0x136af44`/`0x136af6d`. SPK `+4` and MFX `+8` share package identity `0x4363cdf4`; this is not a whole-file CRC proof or proof of per-variant linkage. Archive extraction requires exact magic, class, and minimum envelope size; unmatched identities retain generic extension.

The compiled DX9 package has 1,502 vertex-shader and 1,397 pixel-shader programs. Its 40-byte header is followed by opaque metadata prefix `40..460312` and indexed original SM3 program windows. Header `+12/+14` contains the stage counts; `+28` is code length 6,797,036 and `+32` code start 460,312, accounting for the entire file tail. D3D9 version tokens are `0xfffe0300` and `0xffff0300`; comment tokens and `END` delimit all 2,899 programs. The programs contain 305,652 instruction tokens and 2,899 CTAB comments. Persistent program records retain absolute token offsets, lengths, and CTAB spans. Incomplete/unknown programs leave the raw code tail intact.

The PC metadata uses 32-bit relative directory offsets based at byte 36, not the PS4 runtime's 64-bit pointer layout. The first seven directory words occupy `+36..+63`, overlapping the original 40-byte header read. Exact original section table:

| Absolute byte range (hex, end exclusive) | Framing |
|---|---|
| `0x24..0x40` | Seven relative directory words |
| `0x40..0x4040` | 4,096 bucket heads |
| `0x4040..0x2edf0` | 4,876 variant rows, 36 bytes each |
| `0x2edf0..0x46898` | 24,234 raw packed parameter words |
| `0x46898..0x51b04` | 11,419 MFX resource slot indices |
| `0x51b04..0x52224` | 76 input combinations, 24 bytes each |
| `0x52224..0x5688c` | 1,502 vertex code directory rows, 12 bytes each |
| `0x5688c..0x5aa08` | 1,397 pixel code directory rows, 12 bytes each |
| `0x5aa08..0x70618` | 5,569 key rows, 16 bytes each |

PS4 `rShaderPackage::getShader` at `0x136a890`/`0x136a900` masks the low 12 key bits for bucket selection, follows 16-byte key rows via `+8` indices, and resolves `+12` to a variant. The PS4 loader relocates bucket zero unconditionally (`0x136b0b6..0x136b0c2`); other zero bucket heads remain absent (`0x136b0e0..0x136b107`). PC metadata corroborates the lookup structure but has the relative-offset framing above.

Original key row zero is `(0,0,1745,0)`, not a valid shader key. Its next link must be followed for bucket zero. All 5,568 nonzero keys are reachable exactly once from their low-12-bit bucket; maximum chain length is 9. All 4,876 variants are referenced, forming 4,487 distinct VS/PS pairs. Variant words `+16/+20` are zero-based VS/PS directory indices; `+24` is input-combination index; `+28/+32` are resource-table index/count. In both code directories, the third word matches every original code-relative program start and the second word is zero throughout this package; the first word remains uninterpreted. Variant `+4` is a candidate packed-parameter start (1,068 distinct indices), bounded by the next distinct start; it is not established as a count or ownership boundary. Other packed flags and input-combination words remain unchanged. `TryResolveKey` accepts known original keys only; no MRL-to-key computation or runtime variant-selection rule is established.

With an explicitly referenced SPKG whose MFX identity matches, metadata resolves 11,419 resource indices: 6,332 constant-buffer, 2,906 texture, and 2,181 sampler. It also resolves 112 nonzero input-layout hashes across 76 combinations by unique high-20-bit name matches. Original input slots, hashes, and bytes remain retained without association. This is not a complete AST-to-compiled-function mapping. Wrong package identity clears names. Inspector links connect keys to variants and variants to program/input records while retaining resource/parameter windows. The compiled metadata audit rejects 29,260 variant/key invalid cases and 8,697 relative-pointer-bound cases; compiled-program framing rejects 5,798 invalid stage/END cases.

### PC DX9 stage parameter bindings

For the independently corroborated package identity 0x4363cdf4, words +8
and +12 describe VS and PS slices respectively. Low 8 bits are total,
bits 8–11 sampler/texture pairs, bits 12–19 ordinary constants, bits 20–27
unknown (zero in the observed package), bits 28–31 generated constants.
The PS slice begins after the VS total; both must fit the next-distinct-start
window. Twenty-one original variants use strict prefixes, so the window
itself is never treated as the declared count.

Sampler/texture pairs use low 12 bits for the observed GPU register,
bits 12–21 for the sampler list index and 22–31 for the texture list index.
Ordinary constants use bit 0 unknown, bits 1–7 resource-list index,
bits 8–15 source float4 register, bits 16–23 destination register,
bits 24–31 register count. Generated constants share that decomposition
but the source byte is a special code (observed 3), not a buffer offset.
List indices resolve through each variant's own resource list.

Stage slices are promoted only when bounds, counts and original CTAB
register tuples agree one-to-one. If an explicitly referenced MFX matches
the package identity, resource kind, exact name, member start word or
packed-register name are checked separately. Missing or mismatched MFX
does not discard original CTAB data. The generated constant name
`__TextureName__invsize` identifies the source texture, not its actual
runtime component values. All raw words, unknown bits and rejected windows
remain inspectable. The original 64-bit keys remain authoritative.

Independent original-file evidence (checkpoint 26): 9,752 stages, 110,000
bindings (19,869 pairs, 88,988 ordinary constants, 1,143 generated),
24,234 covered words, 44,902 direct named member occurrences, eight odd
ordinary words, 21 short windows. The PS4 6/10/16-bit parameter model is
not the PC wire layout. No GPU upload or runtime shader selection inferred.

The TEX graph also exposes eight cross-version native format names and
storage-family candidates (including R32_FLOAT, BCX_GRAYSCALE, BCX_NM2 and
BCX_YCCA_SRGB). A native name with SRGB suffix is not a PC texture color-space
decision. Physical block storage alone does not establish logical channel decoding. Checkpoint 27 independently inspected 117 original specialized PC entries (89 unique payloads): 0x19 uses BC1-like grayscale and 0x1f uses BC3/DXT5nm with varying alpha/green and white red/blue in the sampled top mips. Original DX9 normal-map samples use X=2*(A-127/255), Y=2*(G-127/255); Z reconstruction guards vary by program. Specular consumers use green or RGB, not universally red. The source graph annotates this evidence for the observed PC revision 0x209d, 2D and exact mip framing. PS4 BC4/BC5 mappings do not change PC storage. No green inversion, universal Z floor or conversion is applied.
The PS4 native initialized texture CRC is bits 12–19 of runtime flags; decode
mode is bits 12–17 and encode mode bits 20–23. These helpers require explicit
runtime flags, not an inferred PC TEX header field. No texture import or
color-space policy is changed.

## CTAB reflection

All 2,899 CTAB comments have typed reflection of original compiler/target, 33,588 constant descriptors, 20,281 distinct per-table type descriptors, and 4,652 nested-member descriptors. Five empty constant tables have zero table pointer. Type records are canonicalized by original offset within each comment and represented with flat indices rather than recursive serialized objects. Retained fields include original register set/index/count, class/type/rows/columns/elements/member count, names, and offsets. All original default-value pointers are zero; nonzero pointers on other inputs are only bounded and retained, not interpreted. Malformed metadata leaves program framing intact; malformed CTAB leaves its original comment opaque without discarding its program.

An independent package/header/constant-info audit measures 33,588 constant declarations, 337 distinct names, 20 type shapes, register set 2 with 28,199 entries and register set 3 with 5,389 entries. The compiler string is `Microsoft (R) HLSL Shader Compiler 9.29.952.3111` in all 2,899 programs. CTAB semantic types, nested types, defaults, and linkage to MFX are not established by those header fields. The records do not establish opcodes' runtime effects or generated output.

## Material/pass closure and draw-state boundary

Checkpoint 28 joins 474 original MOD primitives to exact MRL material hashes and MFX layout handles. Primitive +8 bits 3–7 are retained as the original weight code: 356 non-skin primitives use code 0 and 118 one-weight primitives use code 1. Higher codes remain native dispatch candidates; they are not converted to a weight count. No automatic compiled variant selection follows from matching resource closure.

For material shader closure, the 78 original PC MRL resources contain 237 material descriptors. The selection graph retains every kind-0 selection, including self-selections, three header state references, and a candidate closure rooted at each unambiguous selected function. It traverses original MFX AST object-slot arrays and applies one material replacement lookup to each referenced function; it does not recursively chase replacement aliases or treat self-selection as a no-op. This follows PS4 `sShader2::addOutputObjectsCRC` at `0x127e680` (original object array and conditional replacement-pointer load at `0x127e702–0x127e736`). It is not a complete runtime shader-generation algorithm or an exact stage/pass root. Cycles terminate by visited slot; conflicting, duplicate, or invalid selection targets remain unresolved. A reachable object without an MRL command need not be missing; globals and engine-managed objects are possible. Dependency tables and call sites remain separate.

The independent closure counts are 4,543 selections (3,097 self), 13,320 reachable record instances (6,561 function, 6,759 nonfunction), 17,459 object-reference edges, 740 changed targets, and 1,367 reachable nonfunction records with direct material commands. Examples: `FAlbedoMap` → `FUVAlbedoMap` replaced by `FUVPrimary` (209); `FDiffuse` → `FAmbient` replaced by `FAmbientSH` (225); `FBumpNormalMap` → `FUVNormalMap` replaced by `FUVPrimary` (116). There are 711 state-reference resolutions and 15,051 negative hash/type/tag/duplicate guards. These counts describe the candidate closure; they do not establish runtime evaluation.

The persistent function-reference summary joins original object-table offsets, dependency-table offsets, and one-based direct AST call-token indices by slot. It contains 6,027 object links, 2,391 declared dependencies (826 texture dependencies), and 2,294 direct call sites in 1,839 distinct pairs; all direct calls are object-table-backed. 278 pairs are absent from declared dependencies, each with target record header bit `0x40000` set; no semantic label is assigned. Four function dependencies are not direct calls and point to hull-shader records. Original arrays remain separate; no substitution evaluation is established. `sShader2::addOutputObjectsCRC` at `0x127e680` traverses function objects through an original object-index table and conditionally selects replacement object pointers; `calcShaderVersion` at `0x127e770` calls it. These routines do not establish a complete material-graph evaluation algorithm. `createInputLayout` at `0x12808c0` handles runtime input descriptors, but a complete generated shader input adapter was not recovered. `convertToHLSL` appears in a local data-symbol name; no callable generator body was located.

The historical [MT Framework 2.0 technical interview](https://game.watch.impress.co.jp/docs/series/3dcg/283112.html) describes source-based shader generation, dependency analysis, function substitution/overrides, and platform-specific optimization in its Meta Shader section. It supports the conceptual distinction between material-level selection and function-level AST views, not reconstruction of an editor UI or proof of exact DDON generation semantics.

### Material classes and declared techniques

MRL descriptor `+0` is the DTI material class ID: PS4 `rMaterial::loadEnd` reads it at `0x11d40f6` and calls `MtDTI::from(unsigned int)` at `0x11d40f9`. The `MtDTI` constructor at `0xd61660` computes raw CRC32 of the class name with initial `0xffffffff`, no final XOR, and masks to 31 bits at `0xd616b6–0xd616cd`. Six sampled PC class IDs match fully qualified PS4 DTI class names. Five `MyDTI::newInstance()` bodies assign the technique handle at material `+0x14`; `MaterialNull` passes its handle to the base constructor, which stores it at `0x11652f0`. The original PC MFX has all six exact handles with matching names and type 7.

| Class (`nDraw::`) | MRL class ID | Constructor technique | PS4 immediate address | PC materials |
|---|---|---|---|---:|
| `DDMrlStdEstScr` | `7a116358` | `TDDMaterialStdEstScr` (`67026b52`) | `5b6c86` | 200 |
| `DDMrlStdEstScrVtxAlpBld` | `17ebebb4` | `TDDMaterialStdScrVtxAlpBld` (`f5c0bb53`) | `5b6da6` | 11 |
| `DDMrlStdEstVfx` | `6178bce8` | `TDDMaterialStdEstVfx` (`faf96b57`) | `5b6ec6` | 9 |
| `DDMrlStdEstObj` | `655a905b` | `TDDMaterialStdEstObj` (`d8325b56`) | `5b5676` | 9 |
| `MaterialNull` | `0854d484` | `TMaterialNull` (`4af70b19`) | `116b090` | 5 |
| `DDMrlStdEstScrWater` | `2e97d054` | `TDDMaterialStdEstScrWater` (`8cd93b55`) | `5b71e6` | 3 |

Across the 237 materials, 924 declared pass instances comprise 237 `Default`, 232 `GBufferPass`, 232 `GBufferPassMRT`, and 223 `RSM`. All 1,848 nonzero entry handles (22 distinct roots) resolve. No observed root replacements. The shared union has 24,695 nodes, 48,424 edges, and 2,706 changed targets; individual pass memberships total 56,349 nodes, 99,884 edges, and 4,146 changed targets, including shared occurrences. These are declared pass candidates, not proof that the engine activates all of them or exact runtime variant selection. `Material::setTechniqueState` uses constructor technique handle at `+0x14` and runtime pass argument; other draw-state paths can override it. The class/pass audit includes 474 wrong-handle guards.

PS4 `MATERIAL_INFO` DIE `0x1e02ceb`, `PASS_TYPE` DIE `0x200ee`, and `COMPARISON_FUNC` DIE `0x20194` map PC v34 descriptor `+24/+28` to PS4 words `+28/+32` (PS4 inserts initial padding). Preserve all original 64 bits and named fields: `state_num`, `reserved1`, `id`, `fog`, `tangent`, `half_lambert`, `stencil_ref`, `alphatest_ref`, `polygon_offset`, `alphatest`, `alphatest_func`, `draw_pass`, `layer_id`, `deferred_lighting`. PS4 `loadEnd` at `0x11d4211` transfers `draw_pass` to runtime bits 26–30. `Material::setDrawState` at `0x1168a86` takes caller pass when below `MAX_PASS` (25), otherwise uses the material pass; subsequent conditional overrides mean this is not a complete activation algorithm. Across 237 PC samples: `PASS_SOLID` 171, `PASS_ALPHA_MASK` 55, `PASS_TRANSPARENT` 9, `PASS_OVERLAP` 2; alpha test enabled 68; reference distribution 0/128/120 = 182/46/9; comparison code 4 `CMP_GREATER` throughout; fog 237; deferred lighting 226. Authored alpha-test flag and draw pass are distinct.

PS4 shader `PASS` DIE `0x22d03` has six stage handles ordered `vs, ps, gs, hs, ds, cs`; packed state indices at `+24` are blend low 10 bits, rasterizer next 10, depth-stencil high 12. PC records use the same first 32 bytes and 32-bit string/annotation offsets. Across 248 passes, stage counts are VS 248, PS 248, GS 3, HS 10, DS 10, CS 0. There are 225 nonzero state indices, all resolving exactly by record kind; 519 zero fields are unspecified. All 23 `TDDMaterial*` passes have zero state words. Preserve them separately from MRL header state handles; no inheritance or precedence is assumed. Invalid indices remain present without removing the function graph. The draw-field audit covers 237 material bitfields, 248 pass records, 519 stage handles, 225 nonzero state references, and 1,488 negative slot/kind checks.

`Material::setTechniqueState` instructions at `0x116921a` load original material technique from `+0x14`, write draw context `+0x2d8` at `0x1169251`, and store caller pass byte in context `+0x230` bits `40..47` from `0x1169262` onward. Subsequent state handling updates draw-context fields using material values and calls virtual material setup. This corroborates separate technique and pass state, not full override precedence or runtime scheduling.

## Shader-key reduction and trace

PS4 `calcShaderID` begins at actual VA `0x127e170`. Its input prefix appends each nonzero input handle's high 20 bits plus original input position `0..3` (`0x127e19f..0x127e211`). Stage traversal follows PASS offsets `+0,+12,+16,+8,+4,+20` in order VS, HS, DS, GS, PS, CS. The helper at `0x127f050` emits nonzero masked high-20-bit function words, then traverses the function-dependency partition in source order using runtime `SHADER_STATE` `+8` words, then appends nonzero full words for the non-function partition. `initObjectTable` at `0x127c1a0` constructs those partitions with object kind 2 first, then other kinds, retaining order within each (`0x127c290..0x127c330`). Partition counts occupy two six-bit ranges. Repeated visits are significant; a deduplicated material-inspection closure is not the hash input. `calcShaderVersion` shows runtime values may combine original/selected name-hash bits and numeric state values; raw MRL selection handles are not established as runtime state words.

The reduction at `0x127e2a6..0x127e383` is:

- High 32 bits: initialize `0xffffffff`; reflected CRC32 polynomial `0xedb88320`; consume each original 32-bit word most-significant byte first; no final complement. The original 256-entry table at `0x1c1af20` was verified.
- Low 32 bits: initialize `0x811c9dc5`; XOR each input word with `0x14da14da`; consume least-significant byte first; multiply by `0x01000193` modulo `2^32`, then XOR each byte (FNV-1 ordering).
- `requestShader` at `0x127d746..0x127d768` combines CRC in the upper 32 bits and function return in the lower 32 bits.

The exact reducer is named `ReducePs4Words`. `TryTracePs4Candidate` is a separate candidate traversal of PC MFX declarations with four explicitly supplied input words and a complete caller-supplied slot-indexed state array. It retains provenance, order, and duplicates; rejects bad roots, invalid function targets, cycles, and budget overflow; and does not populate or change MRL bindings. Original 256-word scratch capacity is used as a conservative safety bound. No automatic default-state inference is established.

The initial PC candidate audit verified the 256 CRC-table entries and ten executable instruction signatures; two independent reducers agree on fixed test vectors and candidate streams. PC MFX dependency partitions contain 1,565 function and 826 non-function entries, with maxima 21 and 16 per function. It tested all 248 passes × 76 input combinations × three hypothetical default-state policies (functions use own handle; nonfunctions zero/full handle/high bits): 56,544 candidate streams, zero full-key matches and zero individual half matches against all 5,568 original nonzero PC keys. The PC executable has zero literal occurrences of the PS4 salt and FNV basis; this does not prove absence of equivalent code. This initial zero-match result was for an incomplete stream, not a recovered PC incompatibility conclusion.

Cross-version PDB evidence corrects that stream. Independently inspected Windows symbol packages, linker maps, PE32 executables, and PDB module-local `S_BPREL32` records verify six named parameter records, original file SHA-256 identities, two 110-byte-identical FNV routines, 512 CRC table words, and unconditional fourth-argument emission. `calcShaderID` is at Master VA `0xc2d520` / ROM VA `0xd4b4e0`; the FNV helper is at Master `0xc2acc0` / ROM `0xd48720`. PDB streams are 1379 / 1436; parameter record offsets `0x3034` / `0x3344`; the original parameter `encode_targets` has unsigned 32-bit type `0x75` and stack offset `+16`. It is named in `createShaderKey` and `requestShader` in both builds. This establishes the same reducer in two Windows builds, not exact runtime-state parity with DDON.

**Correction:** the PS4 routine emits the additional word unconditionally, including zero, at actual VA `0x127e211..0x127e218` (`44 89 00 48 83 c0 04`, stores `r8d`). The earlier candidate omitted it. The corrected trace takes explicit `uint encodeTargets` after `stateWords` and records its provenance. With `encode_targets=0`, the revised audit has 4, 4, and 7 exact matches under the same three state policies, with no extra low-only/high-only matches. The 15 hits correspond to seven unique original keys, all with exact SPK input-index correspondence. The first four matches are identical under all policies; three soft-body matches require policy 2, where non-function words contribute high 20 bits only. This is positive PC key compatibility for the audited passes, not arbitrary MRL resolution.

| Technique/pass | Input index | Original 64-bit key | Variant index |
|---|---:|---|---:|
| `TSky/StarrySkyColor` | 47 | `3294302464ec52be` | 1091 |
| `TSoftBody/InitPosition` | 65 | `316128481f4d2a91` | 1068 |
| `TSoftBody/SolveEdgeConst2` | 65 | `ce46faa098f90637` | 4021 |
| `TSoftBody/ToLocalSpace` | 65 | `f03edd0dc339ec64` | 4600 |
| `TSystem/Clear` | 73 | `c52789ac77752161` | 3865 |
| `TSystem/ClearMRT2` | 73 | `ab80c8eeabaf0102` | 3385 |
| `TSystem/ClearStencilRouting` | 47 | `0afea2039626e522` | 256 |

The DDON PC executable exact identity is unchanged. First `.text` raw-section entropy is 7.959 bits/byte and second `.text` is 7.537; DMC4SE Master/ROM `.text` are 6.353/6.347. This is consistent with transformed/packed code but does not establish a packing method. Earlier absence of FNV literals is not evidence of a different reducer. Runtime-state setup, PC branch differences, and valid per-pass input combinations remain open.

## Reproduction

Standalone audit commands, with placeholder paths in place of local original inputs:

```text
python -B Tests~/Reference/check_material_shader_handles.py <PROBE_DIR> <ENV_RESEARCH_ZIP> <PS4_ELF>
python -B Tests~/Reference/check_material_source_graph.py
python -B Tests~/Reference/check_materials.py <PROBE_DIR>
python -B Tests~/Reference/check_material_members.py <PROBE_DIR> <ENV_RESEARCH_ZIP> <PS4_ELF>
python -B Tests~/Reference/check_material_function_selection.py <PROBE_DIR> <ENV_RESEARCH_ZIP> <PS4_ELF>
python -B Tests~/Reference/check_shader_package.py <PROBE_DIR> <ENV_RESEARCH_ZIP> <MFX>
python -B Tests~/Reference/check_shader_input_layouts.py <PROBE_DIR> <ENV_RESEARCH_ZIP> <MFX>
python -B Tests~/Reference/check_vertex_attribute_views.py <PROBE_DIR> <ENV_RESEARCH_ZIP> <MFX>
python -B Tests~/Reference/check_shader_constant_buffers.py <MFX>
python -B Tests~/Reference/check_shader_render_states.py <MFX>
python -B Tests~/Reference/check_shader_functions.py <MFX>
python -B Tests~/Reference/check_shader_ast.py <MFX>
python -B Tests~/Reference/check_shader_operands.py <MFX>
python -B Tests~/Reference/check_shader_structure_members.py <MFX>
python -B Tests~/Reference/check_shader_skinning.py
python -B Tests~/Reference/check_shader_token_declarations.py
python -B Tests~/Reference/check_shader_input_storage.py <MFX> [<PS4_ELF>]
python -BS Tests~/Reference/check_vertex_storage_views.py
python -BS Tests~/Reference/check_material_shader_closure.py
python -B Tests~/Reference/check_material_techniques.py
python -B Tests~/Reference/check_material_draw_fields.py
python -B Tests~/Reference/check_shader_state_fields.py <MFX> [<PS4_ELF>]
python -B Tests~/Reference/check_shader_state_translation.py
python -B Tests~/Reference/check_shader_archive_ids.py <ROOT>
python -B Tests~/Reference/check_shader_texture_arithmetic.py
python -B Tests~/Reference/check_compiled_shader_package.py <SPKG>
python -B Tests~/Reference/check_compiled_shader_metadata.py <SPKG> <MFX>
python -B Tests~/Reference/check_shader_key_research.py <MFX> <SPKG> [<PS4_ELF>] [<PC_EXE>]
python -B Tests~/Reference/check_shader_key_crossversion.py <MASTER_DIR> <ROM_DIR> [<PC_EXE>]
dotnet run --project Tests~/Core -- --material-source-graph
 dotnet run --project Tests~/Core -- --shader-package <MFX>
dotnet run --project Tests~/Core -- --compiled-shader-package <ROOT_ARC> <MFX>
```

### PC compressed texture sampling evidence

Cross-version checkpoint 27 establishes original PC 0x1f BCX_NM2 as BC3/DXT5nm
storage, not the native PS4 BC5-style mapping. All audited top-mip blocks of
78 byte-distinct PC NM2 resources have constant R/B=1; original DX9 shader
first-use evidence across 658 normal texture samples corroborates G/A use and
bias 127/255 before scale 2. One verified compiled program reconstructs
X=2*(A-127/255), Y=2*(G-127/255), q=1-X²-Y², Z=0.01 if q<=0.0001 else sqrt(q).
Other variants use different Z handling; no universal floor or tangent-space
inversion is established. The current Graphlit NormalAG preview retains its
explicit conventional 0.5 bias and saturated reconstruction; this is not exact
PC equation parity. PC 0x19 BCX_GRAYSCALE has BC1-compatible grayscale storage
and observed specular consumers use either G or RGB, not a universal R channel.
Do not change the compressed upload formats based on PS4 mapping alone.

Checkpoint 28 corroborates the original PC MOD-to-MRL identity join across
474 primitives and distinguishes geometry overrides from authored material
state. Controlled shader-key sweeps produced no new exact keys; resource-set
matches do not establish a unique active program. Keep original material
operations, geometry/layout bindings, and host lighting independent rather
than inferring an active compiled program from resource closure.
