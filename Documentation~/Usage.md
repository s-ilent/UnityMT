# Using UnityMT

UnityMT is an Editor-only package. It imports assets from a Dragon's Dogma Online PC
installation into the current Unity project as native, editable Unity assets. It attaches
no runtime scripts, generates no gameplay behaviour and never modifies the game files.

## Requirements

- Unity with a project using the Built-in Render Pipeline. The package declares `2022.3`
  as its minimum; the validation project runs `6000.0.67f1`.
- A local installation of the PC client. The importer reads its archives directly; no
  pre-extraction step is required for the Scene Browser workflow.
- The package folder must live outside `Assets`, which Unity's package layout requires.

`Shaders/GrassPreview.shader` is the only runtime asset in the package, and it is used
only by the optional grass preview.

## Install

1. Place the package folder outside the project's `Assets` directory.
2. In Unity, open **Window > Package Manager > + > Add package from disk…**
3. Select the package's `package.json`.

To update, replace the installed folder with the new revision. Do not install a second
copy alongside it; the package identifier is the same.

## Extracting archives

**Tools > UnityMT > Extract ARC…** reads an `.arc` file, extracts every entry, and writes
it under `Assets/DDON/nativePC/rom` using its original resource path. Entries whose type is
recognised get their typed extension; anything unrecognised is written as
`.res_<eight-hex-digit-type>.mtres`, the same convention as stage source collection.
Unity imports these files as opaque source assets with the original numeric ARC type ID,
any catalogue name candidate and the complete byte snapshot. Earlier bare `.res_<type>`
files are not renamed or removed automatically. Re-extract to obtain the importable name.

- Extraction refuses to overwrite an existing file whose bytes differ, and skips files
  that are already identical. Repeating an extraction is safe.
- Existing `.meta` files are preserved, so asset identities survive re-extraction.
- **Tools > UnityMT > Extract audio clips and banks from ARC…** performs the same job for
  sound archives, producing `.mtwav`, `.mtsbk`, `.mtsrq`, `.mtstq`, `.mtsar` and `.mtrvr`.
- **Tools > UnityMT > Extract outdoor probe bundle…** extracts archives from a supplied
  research bundle without needing a full client installation.

Resource extensions each map to a ScriptedImporter:

| Extension | Resource |
|---|---|
| `.arc` | Archive index only; extraction is explicit |
| `.mtmod` | Model (`MOD`) |
| `.mrl` | Material library |
| `.tex` | Texture |
| `.sdl` | Scene scheduler |
| `.sti` | Stage definition |
| `.sja` | Stage joints and region grid |
| `.lot` | Object placement layout |
| `.sbc` | Static collision mesh |
| `.plt` | Tree placement |
| `.grs` | Grass cells |
| `.xfs`, `.zon` | Spatial schema and zones |
| `.mtwav`, `.mtsbk`, `.mtsrq`, `.mtstq`, `.mtsar`, `.mtrvr` | Sound |
| `.mtepv`, `.mtefl`, `.mtean`, `.mtefs`, `.mtwep`, `.mtwsi` | Effects, animation and weather |
| `.mtlmt`, `.mtswm`, `.mtcol`, `.mtrbd`, `.mtompp`, `.nav`, `.gpl` | Motion, swing, collision, rigid body, object parameters, navigation, gimmick |
| `.mfx`, `.spkg` | Shader package and compiled shader package |
| `.mtres` | Opaque resource, retained for inspection |

`MOD` resources are extracted as `.mtmod` because Unity reserves `.mod` for its tracker
audio importer. The bytes are unchanged.

## Scene Browser

**Tools > UnityMT > Scene Browser** is the main workflow. Point it at the game
installation (or its `nativePC/rom` directory) once; the path is remembered per project.

The list enumerates stage folders that contain a main archive. Named entries are available
for the inns and for Mysree Forest, which maps to `st0100` region 05; unnamed stage IDs are
listed but not labelled. Search filters by stage ID or name.

### Options

| Option | Applies to | Effect |
|---|---|---|
| Region | Stages with an SJA grid | Selects which region to preview; each region has its own render scheduler |
| Collision | All stages | `None`, `H` (first collision reference) or `E` (second). Default `None` for props |
| Resolve static props | Indoor stages | Resolves object placements through OMPP and maps them to prop prefabs |
| Populate trees | Outdoor stages | Resolves `PLT` anchors and maps tree models by hash |
| Resolve regional static props (experimental) | `st0100` | Filters the shared and cell LOT layouts to the selected region |
| Grass preview (experimental) | Outdoor stages | Generates one quad per grass anchor with the preview shader |
| Resolve rigid props and native motion clips (experimental) | All stages | Allows quantised rigid models to build `SkinnedMeshRenderer`s and their clips |
| Include authored lights | All stages | Projects the scheduler's static point lights |
| Collect additional source resources (experimental) | All stages | Follows decoded references and extracts the source graph, with no scene projection |

Turning an option off does not delete assets already extracted, nor user mappings already
set. Changing the region rewrites the shared SJA asset, so linked prefab instances update;
unpack a copy for art passes.

### Actions

- **Import / refresh prefab** rebuilds the stage prefab at its asset path.
- **Import + add to scene** does the same and adds an undoable prefab instance. No scene
  file is saved.
- **Add existing prefab** reuses the imported prefab without re-extracting.
- **Copy render diagnostic** puts the per-model source, parser and import status on the
  clipboard; **Export render probe…** writes the relevant archives and that report to a
  zip for a smaller reproduction.

The browser only reports success when the stage's render subtree contains active
renderers. Props and collision alone do not qualify.

## Optional model lightmap UVs

Select an imported MOD and configure Lightmap Mode in its importer Inspector.
Preserve leaves the original projection unchanged. GenerateIfFree creates
lightmap UV1 only if no original secondary UV is present. GenerateWithPackedUVs
may pack/relocate original UV1 when the current material UV reads are compatible.
Unknown material layouts or reads of repurposed physical coordinates fall back
to probes. Generated Lit materials using the certified SourceUV1 logical
producer are rebound automatically through a local importer-owned material
copy when the secondary pair is relocated.
ProbeOnly retains the original coordinates and marks the generated static
renderers as probe receivers. Unwrap rejection also falls back to probes.
Lightmap UV generation does not enable scene-wide baking or modify external
materials. See [Graphlit](Graphlit.md) for the binding contract.

## Materials

Each MRL produces a `MaterialLibrary` asset with generated `material_<hash>` sub-assets.
These are derived: the original `.mrl` remains the source of truth, and unparsed
parameters stay in it.

To override one material:

1. Expand the MRL asset and select a `material_<hash>` sub-asset.
2. **Assets > UnityMT > Extract and remap material** writes a separate `.mat` outside the
   generated tree and records the external remap on the MRL importer.
3. Edit the `.mat` freely. Reimporting the MRL or MOD must not modify it.

Remaps are keyed by the stable material hash, and original materials remain as fallbacks
for anything unmapped.

**Source-driven material preview (experimental).** Enable Experimental Source Material
Preview on an MRL importer using Unity Standard or Standard (Specular setup). It resolves
`tAlbedoMap` and `tNormalMap` by source identity (bound MFX or exact corroborated handle),
not just a slot. Supported authored solid and alpha-mask states select opaque or cutout;
the cutout reference is divided by 255. Standard clip is an approximation of the original
strict greater comparison. Unknown passes/comparisons retain the legacy alpha heuristic;
conflicting or unresolved relevant bindings retain the full legacy preview. The material
library records a per-entry Projection Status including external overrides. An explicit PC function selection returning a single authored float3 `fEmissionColor`
can additionally set Standard emission for supported solid/mask materials. All other
constant functions remain unprojected. This is an approximation, not original GI or
shader execution. No transparency, lighting equation, blend/depth/cull is inferred.
Custom shaders, material IDs and external remaps are unchanged. Off by default.

**Named primary UV (experimental).** Assign an imported MFX Source data asset to a MOD
importer's Shader Package field and enable Experimental Named Primary UV to preview
its named `UV_Primary` half-float pair. The option is off by default. Only groups
with strictly validated topology and known static layouts are eligible. Absent, ambiguous
or nonfinite named views fall back to legacy UV selection; if the selected channel is
nonfinite the import remains source-only. A finite named pair can be selected before
legacy UV decoding, so invalid unselected UV0 values no longer block that preview.
Secondary UV and packed channels are unchanged. This does not establish PC GPU input
parity or resolve unknown layouts. Scene extraction and dependency preflight still use
the strict legacy reader.

**Named extra channels (experimental).** Enable Experimental Named Extra Channels on a
static MOD with a bound MFX Source data asset. Exact named, nonambiguous, finite CPU-reader
views can emit `UV_Extend` (F16 pair) to TEXCOORD5, `Color` (four U8N or COLOR4N components)
to COLOR, and `Occlusion` (scalar U8N) to TEXCOORD6.x (y=0). Missing or unsupported views
leave the channel absent. This preserves the existing TEXCOORD0–4 assignments; Flip V applies
only to UV pairs. The option is off by default, independent of named primary UV selection.
No color-space conversion, occlusion lighting, normal/tangent reinterpretation or PC GPU
input parity is claimed. Other color names/encodings and signed/nonlinear occlusion remain
source-only. A shader must explicitly consume the new channels to use them.

**UV orientation.** New model imports preserve the source V coordinate. Two commands
change the setting on existing models without touching texture bytes: **Tools > UnityMT >
Use source UV orientation on DDON models…** and **Tools > UnityMT > Flip V on DDON
models…**. Both update only the `flipV` field on `.mtmod` assets under the DDON extraction
root, reimport, and verify the persisted value.

## Previews

These tools create ordinary scene objects that you can edit, and never modify the source
assets.

- **Effect placement preview…** reads an imported EPV source asset and creates one
  transform per entry with a candidate position, optionally instancing a replacement
  prefab. Candidate positions must be acknowledged explicitly; parent binding and
  coordinate space are not decoded, especially indoors.
- **Atmosphere preview…** reads an SDL scheduler's single-key lighting records. Directional
  lights are created as native `Light` components with a direction-sign toggle, an
  intensity multiplier and shadows disabled. Applying ambient or fog replaces the active
  scene's settings after confirmation; it is not undoable and does not save the scene.
- **Native particle entry preview…** reads an EFL source asset and builds a single
  one-shot `ParticleSystem` for one selected entry, with a user-assigned material or mesh.
  Count, lifetime and size come from source candidates; movement, colour, timing and
  subclass behaviour are not simulated.
- **Tree LOD** is a preview switch on the PLT importer: it disables groups that do not
  match the selected level. Press **Assets > UnityMT > Attach sibling LOT layouts** to
  register supported sibling placement layouts on a stage.

## Audio

Extracting sound archives produces clips and editor-only metadata assets: banks link
clips, requests link banks, and spatial resources keep their original records. Nothing is
placed or played. Missing dependencies remain explicit nulls rather than being guessed.

## Source data

Every importer attaches an editor-only **Source data** sub-asset, and spatial resources add
an **Inspect source node tree** button. Expanding an asset and selecting that sub-asset
shows the original hierarchy, values and status per node, with exact source ranges and
paged hex read from the imported file and checked against its recorded SHA-256.

Nodes carry an explicit status. `Decoded` means observed fields or framing are understood,
not that the engine semantics are known. `Partial` means structure with unresolved data.
`Opaque` means a known byte range with unknown meaning. A file whose parser fails still
produces a source-only asset rather than a fake prefab.

## Where extracted files go

All extraction writes under `Assets/DDON/nativePC/rom`, mirroring the game's resource
paths. This location is fixed: dependency resolution is by original resource path, and
moving files breaks it. Generated prefabs and materials sit beside their sources; keep
user overrides outside that tree.
