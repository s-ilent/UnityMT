# DD33 — Spatial audio and XFS schema foundation

No AudioSource or zone geometry is generated in this tranche. These are editor metadata assets, with source files remaining authoritative. Field offsets and path tokens are verified on the supplied PC samples; the PS4 DWARF names are corroborating evidence, not a substitute for PC serialization tests.

- XFS v15: 24-byte header, relative type-offset array, type hash/field count, 24-byte field descriptors and NUL-terminated UTF-8 names. Type and field offsets relative to byte 24. All 33 standalone files and first embedded schema in all 10 ZON files match; 345 type records and 1,547 field descriptors (including repeated schemas). Object values, nested objects and property type encodings are not decoded. Declared count is preserved without assigning semantics.
- ZON: category string and DTI hash, observed layout count, first structurally valid embedded XFS schema. Scanning for that schema is provisional; later embedded XFS instances and layout/shape records are not yet parsed. Do not interpret layout count as a count of playable sources. White Deer Inn has 3 generator layouts and 1 trigger; Mysree has 91 generator layouts and 2 triggers. Both occlusion resources have zero layout entries. The category label is not a reliable semantic discriminator: the sky zone also calls itself SoundTrigger.
- Sound reference index: only observed NUL-separated class/path pairs (`rZone`, `rSoundRequest`, `rSoundSequenceSe`, `rSoundStreamRequest`, `rSoundReverb`), with paths under `sound/`. Offsets and duplicate occurrences retained. This is a token index, not a full value tree or proof of specific playback relationships. Null slots, flags and unknown resource classes remain in original bytes. Missing dependency warnings reflect extraction completeness, not a proven absent client asset.
- SAR v17: packed 72-byte header. Stage number 8, serialized area field 12 (zero even for the Mysree sample; region must be selected by resource path), flags at 16/29/30/43. Signed BGM IDs at 17/21/25 (base/day/night), 31/35/39 (secondary), 44/48/52 (cycle/battle/outro); four float EQ lengths at 56. Reference tokens indexed from 72; material slot and ambient/stream assignment still unresolved. Both samples name three zone resources.
- REVR v1: 12-byte header and 64-byte records, ID + 56-byte original parameter structure + float output level. 75 unique IDs. PS4 named parameter layout: Room, RoomHF, DecayTime, DecayHFRatio, Reflections, ReflectionsDelay, Reverb, ReverbDelay, Diffusion, Density, HFReference, EarlyReflectionScaler, LFreference, RoomLF. Units and conversion to Unity's reverb model not validated.
- STQR v2: 56-byte header, 36-byte stream records with absolute path offset first, 140-byte request records, zero padding to 16-byte boundary, NUL-terminated wave paths. Four samples, 116 stream records and 297 request records. Auxiliary tables rejected until sampled. Streamed audio payloads not supplied or decoded.

## Import and validation

Use the existing Extract audio clips and banks from ARC command (also includes sound XFS/ZON, SAR, REVR and STQR), or normal Extract ARC. `.xfs`, `.zon`, `.mtsar`, `.mtrvr`, `.mtstq` import into SpatialResourceAsset. Extract relevant referenced ARCs preserving `/rom/` paths; missing links are explicit. No runtime behaviours. No modifications to geometry formats except extension recognition in ARC.

```
python Tests~/Reference/check_spatial_sound.py <fixture-directory>
dotnet run --project Tests~/Core -- --spatial-sound <fixture-directory> Tests~/Reference/spatial_sound_expected.json
```

The Python metadata regression passes on 50 distinct resources. C# parity and Unity import require local testing. Next gate: decode XFS value stream and ZON layout/shape transforms, then map individual cue IDs to bank programs before creating any AudioSources.
