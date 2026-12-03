# Effect, weather and scheduler research — DD39

## EFL (31 PC samples, envelope revision 0x20120306)

Header is 48 bytes. Payload size at +8; two 16-bit counts at +16/+18. First count selects 16-byte entries at payload start, each with four 32-bit values: low byte is an index/type tag, high 24 bits form a payload-relative aligned byte offset. Second count selects consecutive plain 32-bit offsets. Every offset lies after the tables, is 16-byte aligned and lies within the payload. An optional offset at header +44 marks a final region. Offset spans end at the next distinct offset, not necessarily the logical end of the individual structures; this retains possible padding and non-indexed data. References can share the same span. Do not assume the entry count equals Unity particle systems. PS4 Season 2 `rEffectList` debug data names generator, movement, joint and unit parameter offsets, but the mapping from PC descriptor slots to these names has not yet been verified.

## EPV v22 (18 samples)

Count at +8, followed by counted groups, including empty groups. The observed records contain a leading word, null-terminated EFL path and 226 bytes of unresolved parameters. All sample streams terminate with an 8-byte remainder. Other resource variants may differ. The leading word and parameters are not assigned speculative meanings. Effect group/entry names are ordinal rather than inferred emitter types. Source paths are typed `rEffectList` references. There are 34 entries across 58 groups, including 13 in Mysree's provider and three in White Deer Inn's provider.

## WEP v3 (4 samples)

Header of 12 bytes, six sequential counted curves (each with a 32-bit key count). Each 40-byte record has a monotonically increasing time-like integer at +0, packed colour-like words at +4 and +24, four floats at +8 and three at +28. All keys are below 86,400,000 and correspond to plausible time-of-day values in milliseconds. All 840 float components are finite. Common clear/fog/rain resources have identical times across their six curves within each file. The packed colour channel order, seven scalar meanings, curve categories and interpolation are unresolved; no Unity rendering parameters are applied.

## WSI v7 (one sample)

Header +0..11, null-terminated `rTexture` class and path, one opaque byte and eleven floats. Verified source dependency `scr/sky/hoshi2_BM`. The semantic field order is unresolved. This is not a complete decoder for the separate SKY/WTF/WTL resource families; no samples of those signatures are in these bundles.

## SDL v22 (nine samples)

All tracks retained. Distinct key/value offsets define bounded spans; spans can include padding and are not declared key-record widths. Preserve the existing static renderer projection and parser API. Source inspection adds 9 target-light references (all point to valid object tracks), 8 null wind words, 9 64-byte finite float payloads (mHorizontalReduction and ToneCurveRGB), 8 command words (`clear`). No interpolation or animated value evaluation yet. Existing resource types for model, grass and the observed environment cubemap are mapped to resource classes for Inspector links; other type hashes remain visible. Multiple keyframes were not encountered in these nine samples; collect them before implementing a timeline evaluator.

## Validation

`Tests~/Reference/check_effect_weather.py` re-extracts all local ddon-*.zip bundles, validates record/offset invariants, records SHA-256 checksums and produces `effect_weather_expected.json`. C# `--effect-weather` checks source node ranges, shared blocks, reference paths, group counts, weather times and scheduler links against that manifest. No game binaries bundled. Native execution remains pending; the Python reference audit, previous non-audio and scene browser reference audits pass. The existing geometry, sound and prefab projection algorithms are unchanged.
