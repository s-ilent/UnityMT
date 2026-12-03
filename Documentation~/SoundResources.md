# Sound resources — DD32

This tranche is intentionally a dependency-data implementation, not a soundscape simulator.

## Evidence and layout

PC SBKR v4: 20-byte header (version, program count, element count, bus count), 12-byte program records, then each element's NUL-terminated ASCII resource path and 80-byte parameter payload, then 8 bytes per bus. A program's low 16 bits identify it; bits 17–23 give the observed element count, followed by the first element index and an uninterpreted flags word. In the supplied 48 banks this partitions all 398 element slots exactly, with 15 empty slots. 383 populated references resolve to 268 distinct RIFF files. The PS4 Season 2 debug class rSoundBank has named program, element and bus arrays; its loader uses wider native records, so PC serialization is verified separately from the PS4 ABI. Parameter and bus semantics remain raw.

PC SRQR v3: observed 52-byte header, 132-byte request records, then absolute offsets to NUL-terminated bank paths. The first record word is the observed request number. Auxiliary speaker/directional curve table variants are explicitly rejected until sampled. All 31 supplied resources have this layout: 286 records, 66 bank references, 49 distinct banks, of which 48 are supplied. The missing shared weapon-material bank is not evidence of a broken client. The request-to-program selection, sequencing and playback flags are not yet decoded. No automatic playback.

## Import

Extract relevant local sound ARCs using Tools > UnityMT > Extract audio clips and banks from ARC... (or Extract ARC). `.mtsbk` creates a SoundBankAsset with program ranges, element raw bytes, and AudioClip dependencies; `.mtsrq` creates a SoundRequestAsset with raw request records and bank dependencies. Assets must preserve the original `/rom/` directory hierarchy. These ScriptableObjects are editor-only data, not runtime behaviours. Missing dependencies remain explicit nulls. Existing legacy `.res_*` files are not removed; extract again for the typed extensions. Do not manually rename shared assets without considering GUID references.

## Regression

Run from the package directory, with the original six research ZIPs in a separate fixture directory:

```
python Tests~/Reference/check_sound_resources.py <fixture-directory>
dotnet run --project Tests~/Core -- --sound <fixture-directory> Tests~/Reference/sound_resources_expected.json
```

The reference JSON contains metadata and hashes, not waveforms. Python reference passes; C# parity and Unity execution require the local environment. Validate both dependency import orders and repeat reimport before promoting this feature.

## Next

Decode rSoundAreaInfo/SAR references and sound-zone serialization (ZON and XFS), request-to-program semantics, attenuation, day/night and looping, then generate optional native AudioSources and reverb zones only from confirmed authored emitters. No guessed placements. Streamed music and effects remain separate milestones.
