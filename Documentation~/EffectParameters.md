# DD55 — EFL named parameter schema recovery

PS4 Season 2 (`DDOORBIS.elf`, version 02020005) DWARF, first `rEffectList` definition DIE `0x4fd93`, contains nested layout descriptions. PC Season 3 EFL revision `0x20120306` compared independently against 31 existing research resources. Source runtime class layout is evidence, not proof of disk compatibility or playback behavior. Named fields remain Partial in the Inspector.

| Structure | DIE | Runtime size | PC correspondence |
|---|---|---:|---|
| EFL_INDEX | 0x502ea | 16 | 292 entry records; joint indices match secondary table |
| EFL_GENERATOR | 0x503df | 192 | 188 distinct blocks, all exactly 192 bytes |
| EFL_PARTICLE_COMMON | 0x50812 | 64 | 270 distinct candidate prefixes, finite scalar fields |
| EFL_LIFE_FRAME | 0x50bce | 16 | 129 distinct type-1 blocks, exactly 16 bytes |
| EFL_MOVE_COMMON | 0x50c6c | 16 | 145 distinct candidate prefixes, finite ForceRate |
| EFL_JOINT | 0x50f35 | 112 | 256 joint blocks, matching index; 246 exact spans, 10 with additional bytes |

EFL_INDEX offsets are encoded in the upper 24 bits. Slot 0 low byte is JointIndex; slot 1 low byte ParticleType; slot 2 low nibbles GeneratorType and LifeType; slot 3 low nibbles MoveType and ParticleAlternativeFlag. DWARF bit offsets are from the high end of the containing word. JointIndex resolves to the secondary offset table for all 292 entries; each secondary record starts with the expected low-byte ID. Both quaternions (+48 and +80) are unit length within 1e-4 in all 256 records. This corroborates the correspondence rather than relying on structure sizes alone.

Generator ParticleNum is a U16 in the low half of +12 (1–40 in sample); RandomNoNum is the high byte (1 in all sampled blocks). ParticleScale +64 is MtRangeF (s,r float pair); SetNum, LoopNum, SetFrame and IntervalFrame are MtRangeU16 pairs. Range +96 is three MtRangeF pairs. RangeDirBlendRate and RangeScaleXYZ at +128 are four further float pairs. Names, bit widths and offsets recovered from symbols; runtime range randomization, units, loops, flags, relative offset bases and keyframe parameter formats remain unresolved. Do not infer actual emission count or seconds solely from these fields.

Source tree keeps the existing word/float candidate nodes and offset-derived spans. Named schema nodes annotate the relevant record; unknown or additional bytes are preserved. Shared blocks remain shared. No generated particle systems or geometry changes. Reimport `.mtefl` assets after update (metadata importer version incremented). Other particle types, life type 7, movement extensions, keyframe curves, enum meanings, texture/material bindings and particle reconstruction remain open. Skeletal decoding, compressed quaternion tracks and weather semantics were not changed in this tranche.

## Reproduction

`python Tests~/Reference/check_effect_parameters.py <directory-containing-ddon-zip-bundles>` produces `effect_parameters_expected.json` (no binaries). `dotnet run --project Tests~/Core -- --effect-parameters Tests~/Reference/effect_parameters_expected.json <same-directory>` verifies the actual C# source nodes against the Python fixture. C# and Unity execution were not available here. Previous reference manifests are retained, not rerun in this tranche.
