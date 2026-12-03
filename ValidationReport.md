# UnityMT 0.4.7 — full-client validation against Dragon's Dogma Online (PC, Season 3)

Validation of the shipped native C# parsers and the shipped Unity import path against the
complete local game installation. This is a coverage and correctness assessment. No parser
behaviour was changed and no assertion was weakened to raise a success rate.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.7 |
| Baseline commit | `21a6e98` (untouched package content, tagged before any validation code) |
| Client | `M:\Windows Games\Dragon's Dogma Online`, Season 3 PC |
| Unity | 6000.0.67f1 (Built-in Render Pipeline), isolated project `Validation~/Project` |
| Harness | `Validation~/Harness`, net8.0 console, links `Editor/Formats/*.cs` unchanged |
| Corpus audit | 2026-12-03 23:26–23:30 (+10:30), 259.7 s |
| Stage audit | 2026-12-03 23:54–23:56, 91.4 s |
| Unity batch | 39.9 s for 15 stages |

## 0. Verdict

1. Indoor stage import is sound. Ten named inns import headless. Nine of them render their
   architecture and every imported stage keeps identical geometry after a forced reimport.
   Prop anchor population runs from 95/100 in White Deer Inn to 474/484 in the largest stage,
   with genuinely unsupported objects accounting for the remainder. External material remaps
   survive two reimports.
2. The stage definition reader is the single largest architectural defect. 154 stage
   definitions that declare a render model are rejected outright. This includes `st0100`
   (Lestania), whose rejection also hides a stage joints file that parses correctly.
3. The draw-mode rule hides primary architecture. In `st0620` and `st0623` the base model
   carries draw mode 7, so the importer deactivates 110 of 122 mesh groups. The same rule is
   harmless in the inns, where only a 1–2 group secondary model is affected.
4. 65 render models across 39 stages are rejected by one signature, a non-finite UV
   half-float, in models whose stride and declaration the parser claims to support.
5. Texture format coverage has four mechanical gaps. Format `0x13` is a BC1 payload by size
   and accounts for 4,391 textures.
6. Skeletal models (4,924) and outdoor cell layouts (50,158) are outside the documented
   scope and are not defects.

## 1. Method

The harness compiles the package's own parser sources. Every audited resource is classified
before the parser runs, so a rejection can be attributed rather than lumped together:

| Class | Meaning |
|---|---|
| `ok` | Parser accepted it and every internal invariant held. |
| `unsupported` | The variant is outside the documented supported set (skinned MOD, cubemap, unknown revision, unobserved LOT record type). Coverage gap, not a defect. |
| `fail` | The resource claims a layout the parser advertises as supported, and the parser rejected it. Defect candidate. |

Archives are processed one at a time. Only the payloads being parsed are decompressed, and
nothing is written to disk. The whole client took 4.3 minutes in memory.

## 2. Corpus coverage

| Measure | Value |
|---|---|
| Files under `nativePC` | 68,515 (40.60 GB) |
| `.arc` archives | 33,817 (34.81 GB) |
| Archives audited | 33,698 (99.65%) |
| Archives not audited | 119, all zero-byte placeholder files, not corruption |
| Bytes read | 34,811,125,400 |
| Payload bytes decompressed and validated | 43,161,012,558 |
| Resources audited | 199,735 |
| Entries in unimplemented formats | 358,033 (sound, movie, particle, UI tables) |

| Format | Total | ok | unsupported | fail |
|---|---:|---:|---:|---:|
| MOD | 22,343 | 9,526 | 4,924 | 7,893 |
| MRL | 22,437 | 22,320 | 0 | 117 |
| TEX | 74,090 | 67,970 | 6,120 | 0 |
| SBC | 8,714 | 8,536 | 0 | 178 |
| SDL | 6,104 | 6,104 | 0 | 0 |
| LOT | 61,659 | 11,501 | 50,158 | 0 |
| STI | 1,113 | 330 | 0 | 783 |
| SJA | 36 | 4 | 0 | 32 |
| PLT | 102 | 102 | 0 | 0 |
| GRS | 379 | 379 | 0 | 0 |
| OMPP | 2,639 | 2,639 | 0 | 0 |

Whole-corpus failure families, grouped by root cause and format signature:

| Count | Kind | Verdict | Signature | Smallest representative |
|---:|---|---|---|---|
| 50,158 | LOT | unsupported | record layout outside types 40/8/6 | `scr/st4275/etc/st4275_05m00n_e15` (182 B) |
| 7,893 | MOD | defect | non-finite UV half-float | `scr/rm/rm107/model/rm107_00_w02` (4,396 B) |
| 5,012 | TEX | unsupported | compression `0x13`/`0x28`/`0x2b`/`0x0e`/`0x0a` | `obj/np/np410015/model/np410015_CMM` (76 B) |
| 4,924 | MOD | unsupported | skeletal (bones > 0) | n/a, by design |
| 1,108 | TEX | unsupported | faces = 6 cubemap | `effect/mod/cm/m_cm04_01/m_cm04_01_00_CM` (1,276 B) |
| 783 | STI | defect | fixed-prefix field desync | `scr/st4697/etc/st4697` (449 B) |
| 178 | SBC | defect | bounds mismatch (175), face normal (3) | `scr/sfd/sfd002/collision/sfd002_03_eg063` (638 B) |
| 119 | ARCHIVE | environment | zero-byte placeholder archive | `rom/pw/pw_f11.arc` (0 B) |
| 117 | MRL | defect | texture command index out of range (107), duplicate hash (10) | see §3.2 |
| 32 | SJA | defect | unexpected tail (30), invalid cell region (2) | `scr/st0103/etc/st0103` (4,535 B) |

## 3. Binary resource audit

### 3.1 MOD — 22,343 resources

9,526 static models parse completely. 4,924 are skeletal and correctly refused. 7,893 are
rejected with one signature, `Non-finite half`.

Successful-model statistics. These confirm the 0.4.7 vertex-window change is exercised.

| Property | Observed |
|---|---|
| Strides | 20: 2,209 models. 24: 4,738. 28: 4,784. 32: 555 |
| Declarations | `0x03`: 8,127 models. `0x43`: 5,256 |
| Models using `BaseVertex > 0` | 168, largest 49,333 |

Failure distribution by path:

| Section | Count |
|---|---:|
| `effect/mod` | 7,757 |
| `scr/sky` | 65 |
| `scr/rm` | 27 |
| `scr/pd` | 17 |
| `scr/fd` | 12 |
| `scr/sfd`, `scr/lb`, `obj/om` | 12 |

The rejected effect models are not imported by the browser, which skips `effect/`. The 133
non-effect rejections matter. They include the Lestania architecture models
`scr/fd/model/ma/*` and water and room models such as `scr/rm/rm107/model/rm107_00_w02`.

Root cause evidence. `rm107_00_w02` is a clean case. Version 210, no bones, 4 groups,
106 vertices, stride 24, declaration `0x03`. It passes every gate and then a UV half-float at
byte 20 decodes to a non-finite value. Declaration `0x03` therefore does not uniquely
determine the 24-byte vertex layout, and the UV offset is wrong for this model.

### 3.2 MRL — 22,437 resources

22,320 parse. 107 resources carry a texture command whose index exceeds the declared texture
count. 10 contain duplicate material hashes. Both are defects in the supposedly supported v34
path. Observed command kinds and slots are recorded per resource in `audit-all.jsonl` if
further analysis is wanted.

### 3.3 TEX — 74,090 resources

67,970 parse. 6,120 are refused. The reader rejects before recording a payload, so the block
layout below is inferred by matching the resource size against a full mip chain.

| Format | Count | Inferred layout | Note |
|---|---:|---|---|
| `0x13` | 4,391 | BC1, 8 bytes per block | Same payload shape as the accepted `0x14`. Common sizes 256×256, 64×256, 128×256 |
| `0x14` faces 6 | 1,108 | BC1 cubemap | Six full mip chains in one resource |
| `0x28` | 312 | Uncompressed RGBA8 | |
| `0x2b` | 266 | BC2/BC3, 16 bytes per block | Mostly 1024×1024 |
| `0x0e` | 31 | RGBA8, 128×4 | Ramp or LUT textures |
| `0x0a`, `0x27`, `0x16`, `0x25` | 12 | undetermined | |

Adding four format entries and face-count handling would cover roughly 5,100 of the 6,120
currently unsupported textures.

### 3.4 SBC — 8,714 resources

8,536 parse. 178 fail. 175 fail the exact bounds equality test against the header, and 3 fail
face-normal agreement. Both are exact-comparison assertions, so a single different rounding or
bit pattern in the header rejects the whole mesh. Distribution: `obj/om` 81, `scr/rm` 36,
`scr/sfd` 32, `scr/pd` 29. Collision for these props and rooms is therefore absent in Unity.

### 3.5 SDL — 6,104 resources

All parse. Track kinds, decoded values and resource types are recorded per resource.

### 3.6 LOT — 61,659 resources

11,501 indoor layouts are supported and parse. 50,158 resources use record layouts beyond the
observed types 40, 8 and 6. Record sizes cluster at 200, 209, 272, 300, 318, 358, 400 and 444
bytes, which indicates several distinct cell layouts rather than one. This matches the
documented indoor-only scope. It is the largest single coverage gap for outdoor scenes.

### 3.7 STI — 1,113 resources

330 parse. 783 fail. The failures are not one thing.

| Group | Count | Description |
|---|---:|---|
| Model-bearing, accepted | 315 | model, `rScheduler`, `rNavigationMesh` in the expected positions |
| Model-bearing, rejected | 154 | declares a render model, desynchronises |
| No render model | 644 | 603 begin with `rStartPos`, these are location, sky or event definitions |

The reader consumes a fixed prefix of eleven strings: model, filter type, filter value, six
collision slots, navigation type, navigation value. Byte evidence from three definitions:

- `st0322` (542 B) has both typed pairs. It parses.
- `st0100` (449 B) declares `scr/fd/sdl/fd000_m00` and then nine empty fields before
  `rStartPos`. The reader consumes `rStartPos` as the navigation value and rejects the record.
- `st0400` (763 B) declares a model, an empty field, two collision paths, five empty fields,
  then `rNavigationMesh`. The absent filter pair shifts every following field.

The rule is therefore wrong for records where a typed pair is absent. The reader must treat an
absent pair as one empty field, not two. The smallest reproduction is
`scr/st4697/etc/st4697` (449 B).

Runtime consequence, verified in Unity: `SceneBrowser.LoadStage` constructs `StageInfo` inside
the definition loop. The exception aborts the loop before the `.sja` entry in the same archive
is reached. `st0100` contains a stage joints file that parses correctly, and it is never read.
No outdoor stage can be imported in 0.4.7 for this reason.

### 3.8 SJA — 36 resources

Only four parse: `st0100`, `st0101`, `st4697`, `st4698`. The other 32 fail with `Unexpected SJA
tail` (30) or `Invalid SJA cell region` (2). The reader requires a 117-byte tail and a fixed
region record layout, and resource sizes range from 4,535 to 22,583 bytes, so the tail is
version dependent.

The four that parse carry the outdoor data. `st0100` resolves 24 regions, 59 of 59 collision
references parse, 15,854 tree anchors resolve to 361 distinct tree models, and each region
declares a render scheduler. The outdoor data path is therefore largely sound at source level.
What blocks it is the definition load described in §3.7, not the SJA payload.

### 3.9 PLT, GRS, OMPP

102 plant files, 379 grass files and 2,639 object parameter records all parse. GRS coverage is
complete for the corpus, including the 1,096-anchor Mysree tree file.

### 3.10 Archives

119 archives are zero-length files. They are shipped placeholders, not corrupt data. No archive
failed for any other reason.

## 4. Stage dependency audit

1,113 stage definitions with a main archive were resolved from the corpus index.

| Measure | Value |
|---|---:|
| Stage definitions | 1,113 |
| Definitions parsed | 332 (328 STI, 4 SJA) |
| Definitions rejected or absent | 781 |
| Architecture closure complete | 282 |
| Furnishing closure complete | 29 |
| Both complete | 12 |
| Render models declared | 3,212 |
| Render models parsed | 3,147 |
| Render models rejected | 65, across 39 stages |
| Placements declared | 35,025 |
| Placements resolved | 32,650 (93.2%) |
| Placements skeletal | 385 |
| Placements with no primary model | 494 |

**Stages where furnishings resolve but architecture does not: 17.** Two distinct causes.

| Cause | Stages | Detail |
|---|---|---|
| 1 or 2 render models rejected | `st1105`, `st1106`, `st2021`, `st3100`, `st3200`, `st3300`, `st3400`, `st3602`, `st4884`, `st4885`, `st4913`, `st4916`, `st4921`, `st4923` | Non-finite UV family. The rest of the stage renders, so the symptom is missing pieces, not a missing building. |
| Render scheduler unreadable | `st4378`, `st4758`, `st4926` | `rm131_st4758_m02.sdl` and siblings are absent or rejected. Props are complete, for example 263/263 placements in `st4758`, and the Unity import then fails with `Render scheduler missing`. |

A third, distinct cause was found only in Unity, not in the source audit: two stages hide their
primary architecture behind the draw-mode rule. See §5.

## 5. Unity integration validation

An isolated project at `Validation~/Project` references the package by path. The user's VRChat
project was never opened, so its scenes and materials could not be touched. The batch entry
point `UnityMT.ValidationBatch.Run` calls the same `SceneBrowser` import path as the GUI through
a new internal facade, imports each stage, then inspects the resulting prefab asset.

| stage | active/total renderers | meshes | vertices | triangles | layouts | anchors | populated | collision verts | lights | reimport stable |
|---|---|---|---|---|---|---|---|---|---|---|
| st0322 | 105/107 | 107 | 54,148 | 38,660 | 8 | 100 | 95 | 13,956 | 14 | yes |
| st0330 | 98/100 | 100 | 88,971 | 68,150 | 8 | 96 | 86 | 17,540 | 0 | yes |
| st0331 | 98/100 | 100 | 88,971 | 68,150 | 7 | 59 | 51 | 17,540 | 0 | yes |
| st0370 | 50/51 | 51 | 21,651 | 19,258 | 5 | 35 | 32 | 2,531 | 0 | yes |
| st0380 | 77/78 | 78 | 50,921 | 45,515 | 6 | 121 | 111 | 8,755 | 0 | yes |
| st0381 | 77/78 | 78 | 50,921 | 45,515 | 3 | 8 | 3 | 8,755 | 0 | yes |
| st0620 | 12/122 | 122 | 82,901 | 56,659 | 3 | 17 | 13 | 9,611 | 0 | yes |
| st0623 | 12/122 | 122 | 82,901 | 56,659 | 1 | 1 | 0 | 9,611 | 0 | yes |
| st0630 | 96/98 | 98 | 30,334 | 22,276 | 7 | 26 | 19 | 11,884 | 0 | yes |
| st0631 | 77/78 | 78 | 50,921 | 45,515 | 7 | 83 | 80 | 8,755 | 0 | yes |
| st0635 | 92/94 | 94 | 23,952 | 17,608 | 8 | 30 | 23 | 9,253 | 0 | yes |
| st3400 | 156/156 | 156 | 400,420 | 399,359 | 4 | 47 | 47 | 2,722 | 8 | yes |
| st4261 | 400/400 | 400 | 281,927 | 250,145 | 16 | 484 | 474 | 19,160 | 47 | yes |
| st4758 | import failed: `Render scheduler missing: scr/rm/rm131/sdl/rm131_st4758_m02.sdl` | | | | | | | | | |
| st0100 | import failed: `Stage metadata unavailable: STI nav layout` | | | | | | | | | |

What the checks establish:

- Mesh attributes are finite. Zero non-finite positions, normals or UVs in every imported
  stage. Non-unit normals occur at 0 to 20 per stage out of tens of thousands of vertices.
- Materials bind. Every renderer has a material and all of them use the `Standard` shader. The
  distinct material count per stage is 20 to 24.
- Collision is present. Two collision slots per indoor stage, both with `MeshCollider` meshes.
- Lights are present for the stages whose scheduler declares them (14 in `st0322`, 47 in
  `st4261`).
- Reimport is stable. Forced reimport reproduced identical mesh count, vertex count and active
  renderer count in all 13 imported stages.
- External material remap survived two forced reimports and the library resolved the external
  asset. The test created its own material, then restored the importer and deleted it.

Prop anchor parity. Unity population was compared against the source-level resolution of the
same stage, so importer loss and resolution loss stay distinguishable.

| Stage | Source resolved | Unity populated | Match |
|---|---|---|---|
| st0322 | 95/100 | 95/100 | yes |
| st0330 | 86/96 | 86/96 | yes |
| st0331 | 51/59 | 51/59 | yes |
| st0370 | 32/35 | 32/35 | yes |
| st0380 | 111/121 | 111/121 | yes |
| st0381 | 3/8 | 3/8 | yes |
| st0620 | 13/17 | 13/17 | yes |
| st0630 | 19/26 | 19/26 | yes |
| st0631 | 80/83 | 80/83 | yes |
| st0635 | 23/30 | 23/30 | yes |
| st3400 | 47/47 | 47/47 | yes |
| st4261 | 478/484 | 474/484 | **no, 4 short** |

Twelve of thirteen stages match exactly, so the Unity prop path loses nothing that source
resolution produced. `st4261` is 4 placements short with no importer error logged. Its
diagnostics list three skeletal objects and two objects without a primary model, which is
5 ids and does not by itself explain the gap. This is the one prop discrepancy in the run and
it is worth a targeted re-run with per-layout diagnostics.

The draw-mode finding. Each inn deactivates exactly one small subtree, 1 or 2 mesh groups, named
`rm000_XX_md01_5` or `ScrBaseModelDayNight_5`. This is the intended special draw-mode rule. In
`st0620` and `st0623` the disabled subtree is `ScrBaseModel_1` and holds 110 mesh groups. Their
render scheduler `scr/rm/rm002/sdl/rm002_m02` binds `rm002_02_md00` with draw mode 7. That model
is 110 groups and 54,087 vertices. The importer therefore hides the primary architecture while
props, lights and collision remain. This is the clearest reproduction of "furnishings load but
the building does not".

Verified UV convention. The generated `.mtmod` importers in the validation project carry
`flipV: 0`, `scale: 0.01`, `useSourceNormals: 1`, which is the documented 0.4.5 default. This
validation did not render the result, so orientation is confirmed at the importer setting and
mesh data level only, not visually.

## 6. Prioritised defect list

Ordered by corpus and stage impact per unit of change.

| Priority | Defect | Impact | Smallest representative |
|---|---|---|---|
| P1 | STI fixed-prefix reader rejects 154 model-bearing definitions, and the exception hides a valid SJA in the same archive | No outdoor stage importable. 781 stages without a parsed definition | `scr/st4697/etc/st4697` (449 B) |
| P2 | Draw-mode 7 hides the primary model in `rm002_m02`-based stages | 110 of 122 mesh groups inactive in `st0620`, `st0623` | `scr/rm/rm002/sdl/rm002_m02` |
| P3 | MOD 24-byte declaration `0x03` UV decode rejects valid models | 7,893 models, 65 render models across 39 stages, 133 non-effect | `scr/rm/rm107/model/rm107_00_w02` (4,396 B) |
| P4 | TEX format table missing `0x13`, `0x28`, `0x2b`, `0x0e`, and cubemap faces | 6,120 textures | `obj/np/np410015/model/np410015_CMM` (76 B) |
| P5 | SJA tail and region layout hardcoded | 32 of 36 stage joints | `scr/st0103/etc/st0103` (4,535 B) |
| P6 | SBC exact bounds equality | 175 collision meshes absent | `scr/sfd/sfd002/collision/sfd002_03_eg063` (638 B) |
| P7 | MRL texture index and duplicate hash | 117 material libraries | see `audit-all.jsonl` |
| P8 | LOT outdoor cell layouts | 50,158 resources, documented gap | n/a |

Not defects: skeletal MOD (4,924), zero-byte archives (119), unsupported cubemaps as a policy.

## 7. Reproduction

```powershell
# corpus audit (all archives, in memory)
dotnet run --project Validation~/Harness -c Release -- audit --root "M:\Windows Games\Dragon's Dogma Online" --section all

# stage dependency audit (reads the audit JSONL and the archive index)
dotnet run --project Validation~/Harness -c Release -- stages --root "M:\Windows Games\Dragon's Dogma Online"

# single resource, with the MOD group table and the STI string table
dotnet run --project Validation~/Harness -c Release -- probe --arc <archive> --stem <path> --type <hex> --strings

# headless Unity import and prefab inspection
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0322,st0330,st0623

# regenerate the JSON deliverables
python Validation~/Tools/make_reports.py Validation~/Results .
```

The harness compiles `Editor/Formats/*.cs` directly. It does not copy or reimplement a parser.
`Validation~/EditorCompileCheck` compiles the full editor assembly against the installed Unity
6 DLLs so editor-side errors surface in seconds.

## 8. What this does not establish

- No rendered image was inspected. Vertex orientation, tangent handedness, alpha behaviour and
  lighting remain unverified visually.
- Stage category labels are not asserted. DDON stage IDs are not mapped to dungeon, town or inn
  names except for the 11 inns in the browser's name table. `st4261` is reported by measurable
  properties, 484 placements across 16 layouts, not by an assumed category.
- Town and settlement validation is not possible in 0.4.7, because every stage that would
  provide one is SJA-backed and blocked by P1.
- Tree population was validated at source level only. `st0100` resolves 15,854 anchors and 361
  tree models, and all 102 PLT files parse, but the Unity-side population lives behind the
  blocked SJA import so it could not be exercised end to end.
- The 3-stage `Render scheduler unreadable` case was measured from the audio-free source path.
  The scheduler files may exist in archives the resolver does not search.
- Lot rotation order, prop collision masks, LOD selection and special draw semantics remain
  unresolved, as documented in the package README.
