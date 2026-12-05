# UnityMT

Unity editor package that imports assets from the PC version of *Dragon's Dogma Online*
into Unity as native, editable assets: stage geometry, materials and textures, static
props, collision, trees and grass, with source data for everything it can decode.

It is an asset pipeline. It attaches no runtime scripts and generates no gameplay
behaviour. Every projection is a derived preview; the original files remain authoritative
and are never modified.

- Package identifier `com.silent.unitymt`, version `0.4.101`
- Built-in Render Pipeline, editor only
- 35 resource extensions, 23 importers, 11 menu commands

## Requirements

- A Unity project using the Built-in Render Pipeline. `package.json` declares `2022.3` as
  the minimum; development and validation use `6000.0.67f1`.
- A local PC installation of *Dragon's Dogma Online* (Season 3). The importer reads its
  archives directly. No game content is included in this repository or the package, and
  none is redistributed — extract only from a copy you are entitled to use.
- .NET 8 only if you want to run the native test harness.

## Install

1. Place the package folder outside your project's `Assets` directory.
2. **Window > Package Manager > + > Add package from disk…**
3. Select the package's `package.json`.

## Quick start

1. **Tools > UnityMT > Scene Browser**, then point it at the game installation (or its
   `nativePC/rom` directory). The path is remembered per project.
2. Select **White Deer Inn** (`st0322`) and choose **Import / refresh prefab**.
3. Drag the imported prefab into a scene.

A clean inn import produces a renderer hierarchy with 105 active of 107 renderers, 95 of
100 static prop placements across 8 attached layouts, 14 static point lights and selectable
H or E collision. Mysree Forest (`st0100`, region 05) imports terrain, 5,300 tree anchors
and an optional grass preview.

Start with one stage. Manual extraction writes every entry in the archive you select, so
extract individual archives rather than the whole client; the Scene Browser instead pulls
only the resources a stage references.

## What it can do

| Area | Result |
|---|---|
| Archives | Extraction to original resource paths, refusing to overwrite differing bytes |
| Static models | Mesh groups with source UV orientation and packed vertex channels retained |
| Materials | Generated Unity materials with stable hashes and external `.mat` overrides |
| Textures | BC1/BC3 2D and some cubemaps, original compressed mip chains, no transcoding |
| Stages | Inn and outdoor stage prefabs with collision layers, props, lights |
| Props | Static props resolved through OMPP and placed from LOT records |
| Collision | Original SBC partition topology as a separate collision mesh |
| Vegetation | Tree anchors with a fixed LOD preview; optional billboard grass |
| Rigid props | Quantised rigid models as single-weight skinned meshes, with optional motion clips |
| Audio | Waveform clips plus bank, request and spatial metadata — data only, no playback |
| Effects | EPV/EFL/EAN source trees, placement anchors, single-entry particle preview |
| Shaders | MFX and compiled shader package source inspection, including reflection tables |
| Source data | Inspector over every decoded format, including files whose parser fails |

## What it does not do

- **Skeletal characters are not skinned.** Skeletal MODs are decoded and inspectable, but
  skin weights and palettes are unresolved. The quantised rigid path covers a subset.
- **Nothing plays.** No skeletal animation, no effect simulation, no audio, no gameplay
  state. Rigid prop clips are exported as native `AnimationClip`s and need an Animator you
  assign yourself.
- **Original shaders are not reproduced.** Shader packages are inspected as source data;
  materials are previews built on Unity's Standard shader.
- **Navigation and gimmick composition are not projected.** NAV geometry is framed in the
  reference decoder only, and GPL group framing is not turned into rooms or walls.
- **Outdoor support is regional, not complete.** Only `st0100` region 05 is validated for
  cell props. Distant scenery, terrain blending and grass shading are approximations.
- **Visual fidelity is not claimed.** Winding, normal signs, alpha behaviour, lighting and
  rotation order still need comparison against the original.
- **Not hardened for untrusted input.** Treat archives as coming from a trusted local
  installation.

## Documentation

| Document | Contents |
|---|---|
| [Usage](Documentation~/Usage.md) | Install, extraction, Scene Browser, materials, previews, audio, source inspector |
| [Architecture](Documentation~/Architecture.md) | Assembly layout, import order, importers, design constraints |
| [SourceGraph](Documentation~/SourceGraph.md) | What each format's source graph contains and the guarantees it makes |
| [FormatCoverage](Documentation~/FormatCoverage.md) | Per-format status and decoding notes |
| [Validation](Documentation~/Validation.md) | Test layers, fixtures, corpus measurements, Unity acceptance |
| [Effects](Documentation~/Effects.md) | EPV, EFL, EAN, EFS, WEP, WSI research and evidence |
| [Motion](Documentation~/Motion.md) | Skeletal and quantised rigid models, LMT motion |
| [Sound](Documentation~/Sound.md) | WAVE, banks, requests, spatial schemas |
| [Shaders](Documentation~/Shaders.md) | MFX packages, compiled shaders, CTAB, shader keys |
| [Environment](Documentation~/Environment.md) | Placement coverage and remaining gaps |

[Documentation~/index.md](Documentation~/index.md) is a reading guide for the whole set, including the vocabulary used for status and evidence.

[AGENTS.md](AGENTS.md) states the engineering rules that agents and tooling must follow when changing this repository.

## Tests

The reference fixtures contain metadata and digests, not payloads. They are generated from
archives extracted from the retail client, so they cannot be regenerated without one.

```powershell
# Reference decoders (Python)
python Tests~/Reference/check_scene.py <archives>
python Tests~/Reference/check_props.py <archives>
python Tests~/Reference/check_shader_package.py <mfx>

# Native harness (.NET 8, compiles the shipped parsers unchanged)
dotnet run --project Tests~/Core -- Tests~/Reference/expected.json <archive.zip>
dotnet run --project Tests~/Core -- --props Tests~/Reference/props_expected.json <archive.zip>
dotnet run --project Tests~/Core -- --shader-package <mfx>
```

`dotnet run --project Tests~/Core` with no arguments lists the available commands. Python
agreement establishes decoding; it does not establish rendering, placement or visual
correctness. See `Documentation~/Validation.md` for what each layer proves.

The corpus audit and Unity acceptance run from `Validation~/`, which also carries an
isolated Unity project so that no user project is opened.

## Repository layout

```
Editor/          importers, format readers, editor tools
Shaders/         grass preview shader
Documentation~/  this documentation
Tests~/          reference decoders and the native parser harness
Validation~/     corpus harness, isolated Unity project, analysis scripts
```

Directories ending in `~` are not imported by Unity and are not part of the installed
package.

## Ownership

UnityMT distributes tools, not content. It ships no game assets, and it neither contains
nor requires original data to build. Imported assets remain the property of their owners;
keep them out of repositories and distributions.

## Licence

GNU General Public License v3.0. See [LICENSE](LICENSE).
