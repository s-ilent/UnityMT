# Architecture

UnityMT is an Editor-only package. It reads binary resources from a Dragon's Dogma Online
PC installation, retains what it can decode as source data, and projects a conservative
subset into native Unity assets. Nothing it generates requires a runtime script, and no
generated object references the game at runtime.

## Package layout

```
Editor/
  Formats/      binary readers and writers; no Unity dependencies
  Importers/    ScriptedImporters and asset construction
  Tools/        windows, menu commands and the batch entry point
Shaders/        grass preview shader
Documentation~/ this documentation set
Tests~/         reference decoders and the native parser harness
Validation~/    isolated Unity project, corpus harness and validation tooling
```

Directories ending in `~` are not imported by Unity. `Tests~` and `Validation~` are
therefore outside the package's own compilation and are not part of what a consuming
project loads.

## Assemblies

`Editor/UnityMT.Editor.asmdef` declares a single assembly, `UnityMT.Editor`, with
`includePlatforms: ["Editor"]` and `rootNamespace: UnityMT`. All importers, windows and
parsers live in it. There is no runtime assembly.

`Editor/Formats` contains no `UnityEngine` references at all. That separation is what
lets the native harness compile those exact files into a plain `net8.0` executable
(`Tests~/Core`) and test the shipped parsers without Unity.

## Lighting and material reconstruction

Unity-native lighting is a first-class target, not a fallback for incomplete MT
Framework reverse engineering. Source records and reconstructed surface operations
are independent of the lighting model. The same decoded textures, authored constants,
UV operations, layering and geometry should be usable with Graphlit Lit (the primary
Unity integration target) or an optional original-equation/custom-lighting target.
Preserve original BRDF selection and parameters as source evidence; do not require
a specific original BRDF before exposing reconstructed materials to native lighting.
Baked lighting, directional lightmaps, light/shadow probes, reflection probes, Unity
real-time lights and optional VRChat Light Volumes should use the host pipeline and
Graphlit's existing integrations where supported. Do not bake original light
accumulation into material colors or add a second ambient/BRDF pass to Lit.
Do not require optional VRChat packages in UnityMT or alter project lighting settings.
Native settings belong to explicit material generation/authoring, separate from
source interpretation and shared shader identity. A bake-ready mesh needs a separately
validated lightmap UV channel; original MT texture UVs must not be overwritten
or confused with Unity's lightmap UV convention. In particular the existing MOD
projection uses mesh.uv2 (UV1) for original secondary texture coordinates. A future
bake-ready derived projection must preserve and relocate source channels explicitly,
with matching material UV bindings, rather than re-unwrap the original subasset.
The optional MOD importer projection implements this for a bounded static subset
with stable mesh subasset IDs. Preserve is the default; GenerateIfFree never
relocates source UV1, and GenerateWithPackedUVs requires matching material UV
bindings, checked against actual known material graph UV reads on import.
A certified logical secondary-coordinate producer uses one shared shader and
an importer-owned material binding copy when the secondary pair is relocated.
Physical UV reads are not implicitly reinterpreted. The original material and
source mesh data remain authoritative.
Failed, incompatible or unsupported unwraps retain the original projection and use
probe-only receiving. Use probe/Light Volumes-only receivers where no safe
unwrap is available or desired;
lightmaps are optional, not a prerequisite for native lighting. Native lighting
acceptance requires actual rendered baked and real-time tests, not merely shader
compilation.

## Environment integration boundaries

Original environment data is independent of the material lighting target. Keep
weather ID selection/blend and time-of-day keys separate; authored local fog
overrides, analytic atmospheric aerial perspective, sky/cloud resources and
water color/reflection controls are not interchangeable global lighting values.
The host Unity environment may supply lighting, sky, reflection probes and fog
instead of the original renderer. Original weather script effect/sound phases
and effect color correction tracks should remain separate consumers of the
source data, not baked into textures, intrinsic particle colors or a material BRDF.
Sky optical-depth/scattering LUTs, sky bodies and geometry clouds, water
surface/scene-composite effects and weather control can be implemented as
independent optional consumers. Do not assume reconstructed native resource
layouts establish PC wire parity or that original render-target scheduling and
runtime state selection are known. Preserve authored values and source resource
references even when host-native replacements are used. Do not add runtime
assemblies or change global environment settings from source importers.

## Material translation

The backend-neutral `MaterialOperationGraph` consumes an already bound PC MRL/MFX
source graph. It retains one result per function-selection command, with exact source
identity and explicit rejection status. The initial expression subset is a single return
of a float scalar/vector expression: exact authored PC buffer members, finite literal
words, same-shape or scalar-broadcast add/subtract/multiply/divide, and explicit
float vector constructors from scalar arguments. Operands retain original order;
property values and literal bits are separate. Single-return direct helpers
can be inlined using exact one-step material substitutions corroborated by the selection
closure. Call provenance and function identity are retained; recursive or ambiguous calls and expansions beyond eight nested calls or 256 tokens are rejected.
Unflagged exact-shape float parameter reads are candidate bindings only; parameter
attribute semantics are unresolved. Flagged or unused arguments and additional local
declarations are rejected. Fifteen recovered mathematical intrinsic identities have candidate exact-width
float overloads and native Graphlit counterparts. Dot returns a scalar; no derivative,
texture or writable-argument intrinsic is inferred. No control flow, implicit casts, swizzles,
textures, UVs, pass activation or original lighting are evaluated. An expression key
includes package identity, original selection identities, operation topology and literal
words, but excludes authored property values. It is not a full shader-sharing key.
The synthetic mechanism checks run through `dotnet run --project Tests~/Core --
--material-source-graph`. Retail eligibility and backend compilation are separate gates.

## Import pipeline

Unity resolves a resource against the importer registered for its extension. Three
importers cooperate on a stage, and their registration order enforces the dependency
direction:

| Order | Importer | Extension |
|---:|---|---|
| −300 | `TexImporter` | `.tex` |
| −200 | `MrlImporter` | `.mrl` |
| −100 | `ModImporter` | `.mtmod` |
| −100 | `SbcImporter` | `.sbc` |
| −100 | `GrsImporter` | `.grs` |
| −50 | `SdlImporter` | `.sdl` |
| −10 | `LotImporter` | `.lot` |
| −10 | `PltImporter` | `.plt` |
| 0 | `StiImporter` | `.sti` |
| 10 | `SjaImporter` | `.sja` |

Lower values import first. The stage importers additionally declare explicit artifact
dependencies on the assets they consume, so a reimport of a texture or material library
propagates to the model, and a model propagates to the stage.

`OnImportAsset` never writes files. Everything that touches the filesystem — archive
extraction, attaching layouts, changing importer settings — is an explicit tool action
that commits settings and forces a synchronous import. This keeps an asset import
side-effect free and repeatable.

Asset identity is stable for an unchanged source revision: material assets are keyed by
the original material name hash, mesh groups keep their source identifiers, and the main
asset plus sub-assets keep their local IDs across reimports. External `.mat` overrides
live outside the generated tree and are never rewritten by an import.

## Source-first representation

Every importer attaches a source graph before it projects anything, and the graph is
independent of the projection. A resource whose strict parser fails still produces an
inspectable source asset — never a substitute prefab, and never a silently discarded
byte range. When projection is refused, the source asset becomes the main asset.

The rule for the graph is that it may say "unknown" but must not invent structure:
unknown fields stay opaque, unrecognised record variants stop the walk rather than being
resynchronised speculatively, and every node keeps the exact source range it came from.
The original bytes are stored once per file and read on demand, not duplicated per node.

`Documentation~/SourceGraph.md` describes what each format's graph contains.

## Importers

| Extension | Importer | Output |
|---|---|---|
| `.arc` | `ArcImporter` | Text index only; no extraction |
| `.mtmod` | `ModImporter` | Mesh groups, materials, prefab; optional quantised skeleton |
| `.mrl` | `MrlImporter` | `MaterialLibrary` and generated `material_<hash>` sub-assets |
| `.tex` | `TexImporter` | `Texture2D`, cubemaps, raw mip chains |
| `.sdl` | `SdlImporter` | Renderer and light projection, source tree |
| `.sti` | `StiImporter` | Stage prefab with collision choice |
| `.sja` | `SjaImporter` | Regional stage prefab, tree anchors, grass cells |
| `.lot` | `LotImporter` | Placement records and prop prefab mappings |
| `.plt` | `PltImporter` | Tree anchors, optional fixed LOD preview |
| `.grs` | `GrsImporter` | Diagnostic points and optional billboard tiles |
| `.sbc` | `SbcImporter` | Collision mesh |
| `.xfs`, `.zon` | `XfsImporter`, `ZoneImporter` | Spatial schema assets |
| `.mtsbk`, `.mtsrq`, `.mtstq`, `.mtsar`, `.mtrvr`, `.mtwav` | Sound importers | Clips and editor-only metadata |
| `.mtepv`, `.mtefl`, `.mtean`, `.mtefs`, `.mte2d`, `.mtwep`, `.mtwsi`, `.mtlmt`, `.mtswm`, `.mtcol`, `.mtrbd`, `.mtompp`, `.nav`, `.gpl` | `OtherResourceImporter` | Typed source assets |
| `.mfx`, `.spkg` | `MfxImporter`, `SpkgImporter` | Shader package and compiled program source |
| `.mtgmd` | `GuiMessageImporter` | Message package source tree, no localisation projection |
| `.mtfmd`, `.mtmsd`, `.mtmsl`, `.mtsts`, `.mtwal`, `.mtlcd`, `.mtnmp`, `.mtnci`, `.mtncs`, `.mtnsp`, `.mtsta`, `.mtomp`, `.mtocc`, `.mtali`, `.mteli` | `WorldTableCandidateImporter` | Earlier-source candidate row windows, no projection |
| `.mtgpt` | `GraphPatchImporter` | Explicitly selected source-only graph-patch candidate profiles |
| `.mtjex2`, `.mtjnt_info`, `.mtjnt_order`, `.mtmot_filter`, `.mtmotparam`, `.mtikctrl`, `.mtedt_muscle`, `.mtcaip`, `.mtedt_color_def`, `.mtedt_voice_pal`, `.mtedt_mod_pal`, `.mtedt_tex_pal`, `.mtedt_pset_pal`, `.mtdwm`, `.mtedt` | `CharacterSourceImporter` | Earlier-source candidate records or opaque snapshot |
| `.mtres` | `OpaqueResourceImporter` | Unrecognised payload, inspectable only |

## Editor tools

`Editor/Tools` holds the windows and commands: the Scene Browser, the material and UV
commands, and the effect, atmosphere and particle previews. They follow the same rule as
the importers — generate native objects the user can edit, never modify source bytes, and
require explicit confirmation before changing global scene settings.

`Editor/Tools/ValidationBatch.cs` exposes the same import path as the Scene Browser
without a window, so a headless run exercises shipped code:

```
Unity.exe -batchmode -nographics -quit -projectPath <project> \
  -executeMethod UnityMT.ValidationBatch.Run -- --install <dir> --out <dir> --stages st0322,st0330
```

It writes `stage-unity.json` and returns a non-zero exit code when a stage cannot be
imported.

## Design constraints

- No runtime components are attached to generated prefabs.
- Import never changes global render settings, lighting settings or scene files.
- Anything that replaces settings or writes assets outside the generated tree is an
  explicit, confirmed user action.
- Original bytes remain authoritative; projections are derived views that can be
  regenerated.
- Unknown data stays visible. A parser that cannot continue stops and reports, rather
  than guessing a boundary.
