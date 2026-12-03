# Skeletal MOD and regional LOT — 0.4.18

## MOD v210, inspection before projection

Eight supplied skeletal resources, including the raw `mod/om603008.mod` from the 0.4.14 research pack, contain 65 bone descriptors, 130 matrices and 119 mesh descriptors. Their header at 0x24 points to the skeleton block; the next header offset at 0x28 bounds it. Observed block length: `152 * boneCount + 256`. Layout:

- `24 * boneCount` bytes: records with ID byte, parent storage-slot byte (255 root), two unresolved bytes and five finite floats.
- Two contiguous banks of 64-byte matrices, each indexed by storage slot. Both banks are finite and have affine last columns in all samples. Matrix semantics, space, scaling and bind poses remain unresolved; in particular the banks are not simply assumed inverse matrices.
- 256-byte ID-to-slot map (255 unmapped). IDs may be out of storage order and may not start at zero. Validate both directions and parent chains before presenting the hierarchy.

Unsupported v210 models now retain the header, material names, mesh descriptors, and bounded index/vertex payloads independently of the static mesh decoder. Skeletal source models and their companion MRL/TEX/LMT resources are extracted when encountered during prop collection. No SkinnedMeshRenderer or skin weight decoding yet. All unchanged static geometry projection is still delegated to `Model`.

## LMT v67

Constant tracks with encoding 1 or 2 and no key data have four finite floats at descriptor +0x10. The 68 encoding-1 and 41 encoding-2 tracks in the samples are exposed as vector/quaternion candidates; all 41 encoding-2 values have unit magnitude within 2e-8. Channel and target bindings and compressed tracks remain unresolved. No AnimationClip projection.

## Lestania region-filtered LOT preview

Opt in with **Resolve regional static props (experimental)** in the Scene Browser when selecting Lestania or Mysree. The setting is independent of the indoor static-prop toggle. Only Lestania is enabled until additional stage naming and coordinate conventions are tested. Collect the global `00m00n` archive and available cell archives for the selected SJA region; ignore empty optional ARC placeholders. Evaluate world-space source X/Z in centimetres using `floor((coord - origin) / cellSize)` and bounds-check the grid. This filters both shared and selected-cell placements. Preserve whole LOT source assets and per-object remaps; clone only matching anchors into the SJA region's generated layout children. Per-region layout resource settings persist independently. Turning the option off clears the selected region's layout projection, not source assets or remaps.

Reference sample: 249 layouts, 112 fully supported; 115 selected placements in 10 layouts, 109 shared and 6 cell-local, 20 distinct IDs. These are eligible placement anchors, **not** measured rendered objects. Most matching object archives are not present in the research corpus. The local browser resolves them using the existing OMPP/MOD mapping path. Other 137 layouts remain unsupported for projection; 1,242 validated prefix records now remain visible in the Inspector, with unparsed remainder opaque. A partially decoded layout never emits GameObjects. Region membership and rotation still require visual checks; boundary-spanning objects and special layout conditions are unresolved. Source graph additions do not broaden the normal projection to unrelated stage layout files.

## Validation

Independent reference audit: `python Tests~/Reference/check_skeleton_region.py <research bundle directory>`; compare against `skeleton_region_expected.json`. C# regression entry: `dotnet run --project Tests~/Core -- --skeleton-region Tests~/Reference/skeleton_region_expected.json <research bundle directory>`. The Python audit passed against the supplied zips. Existing browser and motion/gimmick reference outputs matched, and region archive naming check passed. C# compilation and Unity execution remain pending. No original game files or copyrighted payloads are included in the package.
