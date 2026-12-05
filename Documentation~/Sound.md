# Sound and spatial audio

PC sound containers are decoded into editor-only metadata assets: waveforms become
`AudioClip`s, banks and requests keep their original records, and spatial resources keep
their schema and references. Nothing here plays: no emitter, mixer, reverb zone or
runtime behaviour is generated, and placement is left to the user.

Evidence is the supplied PC Season 3 samples, independently decoded by the reference
scripts under `Tests~/Reference`, with PS4 Season 2 debug information used only as
corroboration of member names and layouts. The PS4 ABI is wider than the PC serialisation
in several structures, so PS4 names are not proof of PC disk layout.

## Waveforms

RIFF WAVE resources are extracted as `.mtwav` and imported as `AudioClip`s. The decoder
handles mono MS ADPCM and preserves sampler loop records in importer metadata. All 268
unique supplied waveforms decode; four representative PCM outputs were compared
byte-for-byte with FFmpeg. Stereo and other codecs, exact loop-region trimming and
streamed music remain unimplemented.

## Banks — SBKR v4

20-byte header (version, program count, element count, bus count), 12-byte program
records, then for each element a NUL-terminated ASCII resource path and an 80-byte
parameter payload, then 8 bytes per bus.

A program's low 16 bits identify it; bits 17–23 give the observed element count, followed
by the first element index and an uninterpreted flags word. In the supplied 48 banks this
partitions all 398 element slots exactly, with 15 empty slots; 383 populated references
resolve to 268 distinct RIFF files and 129 programs. Parameter and bus semantics remain
raw.

## Requests — SRQR v3

Observed 52-byte header and 132-byte request records, followed by absolute offsets to
NUL-terminated bank paths. The first record word is the observed request number. The 31
supplied resources hold 286 records and 66 bank references to 49 distinct banks, 48 of
which are supplied; the missing shared weapon-material bank is not evidence of a broken
client. Auxiliary speaker and directional curve table variants are rejected until
sampled. Request-to-program selection, sequencing and playback flags are not decoded.

## Stream requests — STQR v2

56-byte header, 36-byte stream records with the absolute path offset first, 140-byte
request records, zero padding to a 16-byte boundary, and NUL-terminated wave paths. Four
samples contain 116 stream records and 297 request records. Streamed audio payloads are
neither supplied nor decoded.

## Sound areas — SAR v17

Packed 72-byte header. Stage number at +8; serialised area field at +12, zero even for
the Mysree sample, so region must be selected by resource path; flags at +16, +29, +30
and +43; signed BGM IDs at +17/+21/+25 (base, day, night), +31/+35/+39 (secondary) and
+44/+48/+52 (cycle, battle, outro); four float equaliser lengths at +56. Reference tokens
are indexed from byte 72. Both samples name three zone resources; 29 scanned references
in the corpus. Material slot and ambient/stream assignment are unresolved.

## Reverb — REVR v1

12-byte header and 64-byte records: ID, 56-byte original parameter structure, float output
level. 75 unique IDs in one supplied resource. The PS4 named layout supplies
`Room`, `RoomHF`, `DecayTime`, `DecayHFRatio`, `Reflections`, `ReflectionsDelay`,
`Reverb`, `ReverbDelay`, `Diffusion`, `Density`, `HFReference`, `EarlyReflectionScaler`,
`LFreference`, `RoomLF`. Units and conversion to Unity's reverb model are not validated.

## XFS v15 schemas

24-byte header, relative type-offset array, type hash and field count, 24-byte field
descriptors and NUL-terminated UTF-8 names; type and field offsets are relative to byte
24. All 33 standalone files and the first embedded schema in all 10 ZON files match,
covering 345 type records and 1,547 field descriptors including repeated schemas. Object
values, nested objects and property type encodings were originally undecoded; the value
stream is now framed (below).

## XFS value stream

All 43 first streams — 33 standalone plus 10 embedded — traverse to their declared frame
counts: 1,716 unique-per-stream object IDs and 127 four-byte markers. Each tag's low word
is `2 * schemaIndex + 1`, the high word is the object ID, and the 32-bit length includes
its own four bytes. Fields are serialised in descriptor order, each with a `uint32`
element count. Observed nested types are 1 and 2, resource type 128 (marker 0 or 2, then
class and path), NUL-terminated type 14 strings, and fixed-width primitive and packed
fields. Special tags 0 and `0xfffe` are retained verbatim; their semantic distinction is
unresolved. Non-UTF-8 strings stay opaque rather than being converted.

A framed stream is not a semantically decoded one. Zone bytes outside the first XFS
envelope remain opaque.

## ZON

Category string and DTI hash, observed layout count, and the first structurally valid
embedded XFS schema. Scanning for that schema is provisional; later embedded XFS instances
and layout or shape records are not parsed. Do not read the layout count as a count of
playable sources — White Deer Inn has 3 generator layouts and 1 trigger, Mysree has 91
generator layouts and 2 triggers, and both occlusion resources have zero layout entries.
The category label is not a reliable semantic discriminator: the sky zone also calls
itself SoundTrigger.

A separate sound reference index records only observed NUL-separated class/path pairs
(`rZone`, `rSoundRequest`, `rSoundSequenceSe`, `rSoundStreamRequest`, `rSoundReverb`) with
paths under `sound/`. Offsets and duplicate occurrences are retained. This is a token
index, not a value tree or proof of specific playback relationships.

## Import

`Tools > UnityMT > Extract audio clips and banks from ARC...` extracts `.mtwav`, `.mtsbk`,
`.mtsrq`, `.mtstq`, `.mtsar` and `.mtrvr` from the selected archives; sound XFS and ZON
come from the same command or the general `Extract ARC...`. `.mtsbk` creates a
`SoundBankAsset` with program ranges, element raw bytes and `AudioClip` dependencies;
`.mtsrq` creates a `SoundRequestAsset` with raw request records and bank dependencies;
`.xfs`, `.zon`, `.mtsar`, `.mtrvr` and `.mtstq` import into `SpatialResourceAsset`.

Assets must preserve the original `/rom/` directory hierarchy so that path references
resolve. These are editor-only ScriptableObjects, not runtime behaviours. Missing
dependencies remain explicit nulls. Legacy `.res_*` files are not removed; extract again
to obtain the typed extensions, and do not rename shared assets without considering GUID
references.

## Reproduction

```powershell
python Tests~/Reference/check_sound_resources.py <archive-dir>
python Tests~/Reference/check_spatial_sound.py <archive-dir>
python Tests~/Reference/check_xfs_values.py <archive-dir>
python Tests~/Reference/check_xfs_frame_manifest.py <archive-dir>
dotnet run --project Tests~/Core -- --sound <archive-dir> Tests~/Reference/sound_resources_expected.json
dotnet run --project Tests~/Core -- --spatial-sound <archive-dir> Tests~/Reference/spatial_sound_expected.json
dotnet run --project Tests~/Core -- --audio-source-graph
```

The reference manifests contain metadata and hashes, not waveforms. The commands take
archives extracted from the retail client; no game content is distributed with the
package.
