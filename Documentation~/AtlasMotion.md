# DD52–DD54 — Atlas rectangles, quantized vector keys and common effect fields

## EAN texture atlases

All 14 sampled EANs (90 entries, 473 records) contain normalized rectangle bounds. The 24-byte record holds two packed unsigned-16 pairs (origin XY and size WH), followed by four float32 UV coordinates. The second packed word matches entry descriptor +28 for every sampled record. Independently reconstructing the atlas coordinate extent from packed width / UV width and packed height / UV height yields a single integer extent per resource; all origin/extent products agree within 0.01 source unit. The packed coordinate unit is unresolved (several descriptor sizes differ by a factor of two); do not equate it with the actual texture resolution. No frame rate, loop rule or playback order interpretation is asserted beyond stored record order. In the Inspector select an **Atlas UV bounds** node, assign a Texture2D, and optionally flip preview V. This is a manual texture binding; it does not mutate the texture or source UVs. Records that fail the observed relationships remain opaque.

## LMT vector encodings 4 and 5

The observed LMT v67 encoding 4 payload uses four unsigned 16-bit values per key (8 bytes); encoding 5 uses four unsigned 8-bit values (4 bytes). The first three are quantized vector components; the fourth is a delta to the next frame. All 20 sampled tracks (11 encoding 4, 9 encoding 5; 1,747 keys) have strictly positive nonterminal deltas, a zero terminal delta, and a sum exactly equal to the motion descriptor frame count minus one. The auxiliary reference targets eight finite float32 values. Expose the raw components, deltas, cumulative frames and auxiliary values. A provisional vector reconstruction uses bias + scale * raw / unsignedMaximum. It is an approximation: the stored reference values do not exactly match the first decoded key, and the quantizer endpoint/padding conventions are unverified. No AnimationClip generation or quaternion decoder yet. Unmatched encodings/variants remain opaque.

## EFL slot 0

All 292 slot-0 references across 31 EFLs point to 188 distinct per-file 192-byte spans. They now expose every original word and the finite six- and eight-float groups at +0x60 and +0x80 respectively. The float groups are candidates; there is no asserted lifetime, spawn rate, scale or motion semantics. Shared data remains a single block, and integer sentinels are never decoded as floats simply because their bits resemble one. No particle simulation changes.

## Regression

`python Tests~/Reference/check_atlas_motion.py <research-bundle-dir>` generates the expected manifest. `dotnet run --project Tests~/Core -- --atlas-motion Tests~/Reference/atlas_motion_expected.json <research-bundle-dir>` verifies the corresponding source tree and key ranges; native execution is pending. No game binaries included. The Unity Inspector texture preview needs compilation and visual confirmation.
