# UnityMT 0.4.34 — DDON stage importer (preview)

First native C# implementation tranche for Unity 2022.3 LTS, Built-in Render Pipeline, and PC DDON. No game assets, runtime components, Python or third-party DLLs are required by the Unity package. The Python reference tools under Tests~ are optional development tools only.

## Install and try the inn

1. Extract this package into a folder outside `Assets`. In Unity's Package Manager, choose **Add package from disk** and select its `package.json`.
2. From the game's installation select `nativePC/rom/scr/rm/rm000/sdl/rm000_m00.arc` using **Tools > UnityMT > Extract ARC...**. Extraction retains original resource paths. The command also accepts the archive extracted from the previously supplied ZIP. Do not extract the entire client yet.
3. Find `Assets/DDON/nativePC/rom/scr/rm/rm000/model/rm000_00_md00.mtmod` in the Project window. Drag its main prefab into a test scene. The `.mrl` beside it contains editable-material candidates as sub-assets; `.tex` resources contain original compressed 2D mip chains. The stage preview includes the secondary model as an inactive object because its special draw mode is unresolved.
4. For a material override, expand an MRL asset, select a generated `material_<hash>` sub-asset and use **Assets > UnityMT > Extract and remap material**. Save outside the generated source tree. This creates a separate `.mat` and sets the MRL importer's external remap. Reimporting must not modify that `.mat`. A global family remapping UI is future work.

## Architecture

- ARC: ARCC v7, managed Blowfish ECB with DDON little-endian words, zlib/Deflate with exact output length and Adler-32 checks. `.arc` ScriptedImporter makes a text index only; archive extraction is a separate explicit editor command. Extraction refuses differing existing files and does not overwrite identical files or their `.meta`.
- TEX: 2D BC1/BC3 (`14`, `18`, `19`, `1f` hexadecimal); raw mip bytes retained. `_BM` and `_NUKI` default to sRGB, everything else to linear (heuristic, configurable). Observed `_NM` textures are DXT5nm-compatible; tangent-space component signs, cubemap and arrays need verification. Unsupported face counts make a diagnostic text asset instead of a fake texture.
- MRL: v34, texture paths and original header/command words exposed on an editor-only MaterialLibrary asset; generated Standard or chosen shader material sub-assets, primary albedo and normal textures wired automatically; `_NUKI` albedo uses a provisional cutout Standard material. Parameter payloads and unparsed data remain in the original `.mrl`. Remaps are keyed by stable material hash, with original materials retained as fallbacks. No original shaders are reproduced.
- MOD: v210 static 20/24-byte vertex stride, XYZ, candidate half-float UV, triangle lists and name hashes. Each group becomes a mesh child. Defaults are 0.01 scale, no V flip, no mirror, no winding reversal, recomputed normals/tangents. These are diagnostic choices and not a faithful final vertex decoder. Packed vertex bytes remain in the extracted `.mtmod` (byte-identical native MOD).
- Unity dependencies: fixed import queue order TEX -> MRL -> MOD plus explicit artifact/source dependencies. Stable mesh group IDs and material hash IDs within an unchanged source revision. No files are generated from inside `OnImportAsset`. No runtime script components are attached to the prefab.

## Validation

The Python reference audit ran on the supplied ZIPs: 11 archives, 246 entries, 52 2D mip chains and 2 matching inn model/material pairs. SHA-256 checksums and expected metadata are in `Tests~/Reference/expected.json`. No asset payloads are included. The managed Blowfish algorithm was mirrored in Python and its header results compared to the independent reference decoder; this is not execution of the C# code.

The native C# core and Unity Editor code have **not** been compiled or executed in this environment (no .NET SDK, C# compiler or Unity installation). Use .NET 8 for the independent parser test executable, run from the extracted package folder:

```powershell
dotnet run --project .\Tests~\Core -- .\Tests~\Reference\expected.json .\ddon-inn-probe.zip .\ddon-stage-probe.zip .\ddon-research.zip
```

Change the ZIP paths to wherever you stored them. The test checks every extracted payload SHA-256, texture metadata, known model geometry counts/material-name hashes, and eight additional scene fixtures. It intentionally does not compile the Unity-facing classes. `Documentation~/Acceptance.md` specifies the Unity Editor gate.

## Scope / next

Partial SDL/STI assembly, original collision geometry and static point-light previews are implemented in 0.2. See the new stage workflow below. No full stage assembly, NAV importer, audio, vegetation, model LOD or native normals/tangents. No global stage dependency closure, full renderer, VRC upload or verified platform compatibility beyond the intended desktop editor. Not hardened for arbitrary untrusted archive inputs; use known local game archives only. Original authored materials and parameters are a creative reference, not an imposed rendering target.

References: previous DDON Python probes; [Riftstone](https://github.com/Nyrquellts/Riftstone) and [ddon-extractor](https://github.com/ddon-research/ddon-extractor) format research; UnityNN-style importer workflow. Preserve original game ownership; distribute tools rather than original content.

## 0.2: Import a stage preview

Finish the v0.1 acceptance test first. Replace the installed package with this revision (same package identifier; existing code .meta GUIDs retained), not a second simultaneous installation. Back up your Unity project. In 0.2.1, model assets use `.mtmod` to avoid Unity’s built-in tracker-module importer. No binary format changes.

Extract the following six archives using the existing Tools > UnityMT extraction menu. It is fine to extract the same ARC twice; identical source files are skipped.

- `nativePC/rom/scr/rm/rm000/sdl/rm000_m00.arc`
- `nativePC/rom/stage/st0322/st0322.arc`
- `nativePC/rom/stage/st0322/st0322_nonfreq.arc`
- `nativePC/rom/stage/st0322/st0322_sbc.arc`
- `nativePC/rom/stage/st0322/st0322_sound.arc`
- `nativePC/rom/stage/st0322/lot/st0322_00m00n.arc`

Select `Assets/DDON/nativePC/rom/scr/st0322/etc/st0322.sti` and drag its prefab into a new test scene. Its SDL model dependencies and both SBC meshes are imported as separate assets. The primary model is active; the special draw-mode-7 model is inactive by default. The first collision reference is active; the second is inactive. Change collision choice in the STI inspector to compare either mesh or no collision. The light scheduler generates 14 static point lights; intensity multiplier defaults to 0.15 and is adjustable on the SDL importer. Filters are retained as inactive hierarchy/metadata, not applied to global scene settings. Make a normal scene/prefab variant or unpack a copy for your own art changes. Material external remaps still belong to the MRL importer.

- SBC: exact original topology, face-normal verification, partition-local index rebasing, per-triangle material index and attribute TSV/CSV metadata. No renderer on collision prefab. Original masks and sidedness unverified.
- SDL: v22 track table and selected single-key scalar/vector/resource values, metadata TSV, preview models and point lights. Other track types, animation, object hierarchy/placement, and draw semantics unresolved. Strings are decoded as UTF-8 (verified ASCII names for inn; CP932 Japanese names are not yet supported).
- STI: observed v0x109 prefix, model/filter, six collision slots, NAV reference, and heuristic typed local light `_l00` path. Identity stage transform assumed; later fields not structurally decoded. Outdoor previews are incomplete. No automatic extraction inside importers.
- Source axes, source winding and 0.01 scale shared with MOD default; non-default MOD scale/mirror rejected during SDL assembly. Render winding, UV, collider sidedness and original masks must be checked in Unity.
- No global lighting settings or editor-only runtime components are added to generated GameObjects. No new shader or art direction imposed.

### Additional validation

`Tests~/Reference/check_scene.py` ran successfully against the three existing ZIPs. It generated eight expectations: 2 SBC, 3 SDL, 3 STI. The independent Python parser verifies geometry and indices, material attributes, and track values. The native harness now checks byte-exact SHA-256 of decoded collision positions, indices, material indices and attributes, and SDL static values / STI dependency paths against that fixture. C# execution and Unity import remain unverified. See `Documentation~/Acceptance.md` for the 0.2 gate. No original game payloads are bundled.

## 0.2.1: Unity model extension conflict hotfix

Unity already reserves `.mod` for tracker audio. Extracted MOD resources now use `.mtmod`, with identical file contents and original resource stem. The MOD ScriptedImporter, ARC extraction and SDL lookup share the extension constant. SDL importer version is bumped to force dependency reevaluation. Existing `.mrl` and `.tex` files are unaffected.

If you extracted files using 0.1/0.2, close Unity and rename only DDON MOD model files under `Assets/DDON/nativePC/rom` from `name.mod` to `name.mtmod`, together with any accompanying `name.mod.meta` to `name.mtmod.meta`. Do not overwrite existing destination files, and do not rename tracker audio files. Alternatively remove the old extracted model files (if disposable) and extract the archive again. Reopen Unity and reimport the affected models and SDL/STI assets if needed. Keeping the meta file preserves the asset GUID but does not guarantee local sub-asset IDs across the switch from the built-in audio importer.

The C# test harness now checks the model output extension against the existing archive fixtures. The hotfix has been statically reviewed; Unity registration and reimport require a local test.

## 0.2.2: UV orientation and extraction menu

User-side Unity test confirmed model import works, but reported vertically inverted texturing. The prior MOD importer default flipped V. New model imports now default to preserving source V; raw BC texture data is unchanged. MOD importer version is incremented. Existing imported assets can retain their serialized Flip V setting, so select the existing `.mtmod` model(s), uncheck **Flip V**, and Apply. Reimport referencing SDL/STI if needed. This correction is a hypothesis based on the user-side observation, not a verified rendering test. No coordinate axes, winding, material IDs or geometry changed.

The extraction command now appears under **Tools > UnityMT > Extract ARC...**; its destination remains `Assets/DDON/nativePC/rom`.

The stage layout archive for st0322 has eleven `lot` v138 resources, and the main stage ARC contains three `gpl` v70 resources and two XFS files. These are investigation targets for missing props, not yet decoded or included in the stage prefab.

## 0.3.0 — packed vertex attributes and LOT preview

MOD now decodes packed normals for observed declarations 0x03 and 0x43, falling back to calculated normals for invalid vectors. `Use Source Normals` defaults on. `Use Source Tangents` is experimental, off by default, and only applies to declaration 0x43 where the packed basis passes validity tests. Calculated tangents remain the default. Raw packed channels are available as four-component UV channels 2 and 3 (zero-based, TEXCOORD2/3); they are NOT identified as vertex colors. Existing `Flip V` settings are retained. Mixed-stride models such as Lestania's distant mesh remain unsupported.

Re-extract `st0322_00m00n.arc` to get `.lot` resources; the previous `.res_*` files can be left alone or removed after checking their identity. Select the stage STI and use **Assets > UnityMT > Attach sibling LOT layouts** to register supported sibling layouts. This is explicit, not automatic global discovery. Six layouts (93 placements) are supported. Other variants produce empty diagnostic prefabs and warnings. `Props` on each LOT importer is an explicit object ID to prefab mapping; unmapped entries are empty transforms, not visible prop models. Positions use centimetres converted to metres; Euler interpretation is provisional. No gameplay behaviour imported. Original files are untouched. Do not attach stage/LOT prefabs as prop mappings (would risk dependency cycles).

Native implementation has not been compiled in this environment; only Python reference checks have run. The standalone test harness now includes all 11 LOT files and their supported/unsupported classification and transforms. The next gate requires actual prop archives to identify their render dependencies and generalize the MOD parser to per-declaration layouts.

## 0.3.1 — automatic static prop population

The 59 supplied object archives contain 584 entries. OMPP v69 records (406 bytes) identify the primary render model by inverted CRC32 of the original backslash-separated resource path. The reference audit resolves 57 primary models, of which 55 are unskinned; two OMPP records have no primary model. The static subset contains 35,728 vertices and 30,136 triangles. This is source-data validation, not a Unity execution result.

MOD now uses each group's byte base (+16), first vertex (+12), stride and declaration to decode the range, rebasing the original indices into a flattened array while retaining mesh identifiers. Static 20/24-byte declarations 0x03/0x43 are supported; odd index counts may have two zero alignment bytes. Skeletal, effect-specific and other declarations remain unsupported. MRL command count now masks the low 12 bits; upper flags remain uninterpreted. The corpus validates these changes, including the previously failing om522130 material library.

### Import the furnishings

1. Install 0.3.1 over the earlier UnityMT revision (do not install both). Re-extract `st0322_00m00n.arc` if the `.lot` files are not present.
2. Select `Assets/DDON/nativePC/rom/scr/st0322/etc/st0322.sti` in the Project window.
3. Choose **Assets > UnityMT > Import prop bundle for stage...**, and select the original `ddon-inn-props.zip` directly. No manual ZIP extraction required.
4. The command reads the supported sibling LOTs, selects matching OMPP resources, resolves their primary model, validates MOD/MRL, extracts the static model/material and textures to their original resource paths, refreshes Unity synchronously, adds explicit LOT prefab mappings, then reimports the stage. Existing explicit mappings and independent material overrides are preserved. It refuses to overwrite different existing resource bytes. The ZIP itself is not copied into Assets.
5. Inspect the stage prefab and the Console summary. In a clean inn import, expect 92/93 mapped placements (52 distinct static models across six supported layouts); `om510280` remains an empty anchor. Existing user mappings can change that count. The remaining seven known object references in mixed layouts are not automatically placed. This is a static visual preview; prop collision, animation, special effect geometry, game state, LOD selection, rotation order and lighting behavior are not verified. Cubemap source files are retained but not rendered. It does not import all 59 object archives' gameplay resources.

Reference audit: `python Tests~/Reference/check_props.py /path/to/ddon-inn-props.zip` produces the included `props_expected.json`. Native gate: `dotnet run --project Tests~/Core -- --props Tests~/Reference/props_expected.json /path/to/ddon-inn-props.zip`. Compare hashes of decoded vertex and index arrays for all 55 static primary models. The previous Python reference audit also passes unchanged (11 archives, 246 resources). C# compilation and Unity import/reimport are still untested in this environment. No game assets are included in the package.

## 0.3.2 — complete observed inn prop records and distant terrain preview

- LOT v138 supports the observed type 40 (100 bytes), type 8 (104 bytes), and type 6 (193 bytes) object records, including mixed files. Require exact record boundaries, per-type header counts, sequential IDs, numeric/name agreement and finite transforms; unknown record types remain unsupported. The three NPC layouts (six NPCs) remain intentionally excluded. Eight object layouts now account for all 100 known prop references: 95 static, two skeletal, and three without an OMPP primary model. This does not imply all gameplay states should be active simultaneously.
- OMPP v69 hashes at byte offsets 337 and 353 resolve the original h00/e00 collision resources, including shared object directories. The Python reference audit validates all 30 prop collision resources (985 triangles) against partition, bounds and normal invariants. The bundle tool extracts the collision resources for supported static models only (26 meshes). No arbitrary suffix-based matching. Existing explicit render or collision overrides are preserved.
- Re-run **Assets > UnityMT > Import prop bundle for stage...** on the STI using the same prop ZIP. No new uploads or manual extraction needed. Inspect individual LOT importers: set `Collision` to H or E and Apply to test one original layer. Default is None; a missing selected layer does not substitute another layer. Both collision references are retained on the mapping. In a clean preview, 22 static placements have H and 32 have E. Original gameplay collision masks and render/collider alignment in Unity remain unverified. Keep model import scale 0.01 and source axes/winding for matching collision.
- MOD v210 now supports the observed 28-byte declaration 0x03, with the 24-byte prefix (UV half-floats at byte 20) and a raw four-byte tail retained as normalized TEXCOORD4 (zero-based UV channel 4). Do not assume this is vertex colour. The distant Lestania model `scr/fd/model/dv/dv000_00_md00` passes the Python reference audit: 18,315 vertices, 26,181 triangles, 23 groups and eight resolved material slots. Extract `nativePC/rom/scr/fd/sdl/fd000_m00.arc` and drag the `.mtmod` directly into a test scene to preview; it is not the full detailed outdoor map. Shader semantics, LOD, foliage, sector assembly and lighting are still incomplete.
- Reference fixture regeneration: `python Tests~/Reference/check_scene.py ddon-research.zip ddon-stage-probe.zip ddon-inn-probe.zip` (20 scene fixtures) and `python Tests~/Reference/check_props.py ddon-inn-props.zip` (59 archives). The native test harness now checks exact placement types/indices/transforms, prop collision hashes/topology and distant model geometry hashes. Python checks ran; C# and Unity have not been executed here. Reimporting may change the generated hierarchy; work on your own scene/prefab variants and keep overrides separate.

## 0.4.0 — Mysree Forest selective preview

Install over 0.3.2. Use **Tools > UnityMT > Extract outdoor probe bundle...** and select `ddon-mysree-probe.zip`. Separately use **Tools > UnityMT > Extract ARC...** on `nativePC/rom/stage/st0100/st0100.arc` (from the original client or research ZIP), to obtain `Assets/DDON/nativePC/rom/scr/st0100/etc/st0100.sja`. Select that SJA asset, set Regions size to 1 and element 0 to 5, Apply, and drag its prefab into a test scene. It references the regional render SDL, tree anchors and selectable H/E collision. Keep world coordinates and 0.01 model scale. The SJA preview does not yet assemble cell LOTs, distant terrain, regional lighting by default, or grass. The PLT importer accepts explicit tree prefab mappings; no tree model assets are provided. GRS assets expose a diagnostic point mesh, not a grass renderer; quantisation, rotation and material semantics are provisional. Terrain UV2 and raw channels are preserved; no terrain blending shader is supplied. Existing material overrides remain separate. Some extracted models or layouts outside the validated subset may remain unsupported.

Python audit: `python Tests~/Reference/check_outdoor.py /path/to/ddon-mysree-probe.zip` reproduces `outdoor_expected.json` (42 archives, 694 unique resources, seven scenery models, six collision resources, 56 2D textures, 1096 tree anchors, eight GRS resources with 59775 quads and 1509 batches). Native gate: `dotnet run --project Tests~/Core -- --outdoor Tests~/Reference/outdoor_expected.json /path/to/ddon-mysree-probe.zip`. No C# compiler or Unity available here; the native tests and editor workflow remain unexecuted. Verify region 5 geometry, model positions, collisions and material assignments before relying on them.

## 0.4.1 — Scene Browser and tree population

Open **Tools > UnityMT > Scene Browser**, browse to the DDON install (or nativePC/rom), search for `White Deer Inn` (`st0322`) or `Mysree Forest` (`st0100`, select region 05 `ma005`). The installation is remembered per project. Stage enumeration is driven by the local stage folders with main archives; only the known inns and Lestania currently have human-readable names. Select **Import / refresh prefab** or **Import + add to scene**. The latter adds an undoable prefab instance to the current scene; no scene file is saved. After import, **Add existing prefab** skips extraction. Import reads the local archives directly, extracts the supported resource subset to `Assets/DDON/nativePC/rom`, refreshes the asset database, attaches supported indoor LOTs and maps static props or PLT tree models by OMPP hash. No ZIP preparation is necessary. The browser sets the existing STI/SJA preview options, not a separate importer. Other stages and SJA revisions are experimental; missing or unsupported dependencies are reported, not silently repaired. Disabling Resolve static props skips new prop resolution and leaves previous mappings and attached layouts intact. Audio, effects, cell LOT assembly, distant scenery and grass rendering remain outside this workflow. Existing independent material remaps are preserved. Conflicting source files are not overwritten. Changing the region changes the shared SJA asset, so linked instances will update; unpack a copy or use an independent scene/prefab for your art edits. The browser only chooses one region at a time.

Tree ZIP alternative: select the imported `st0100_ma005.plt`, choose **Assets > UnityMT > Import tree bundle...**, then select `ddon-mysree-trees.zip`. Ten primary static MODs resolve against their OMPP hashes; 68,534 unique source vertices and 81,371 triangles pass the Python reference audit. All 1,096 authored PLT placements have corresponding archive IDs. Tree mapping preserves existing nonempty prefab overrides. No tree collision, LOD selection, special foliage shaders or GPU batching have been added; the expanded source triangle count is 3,009,098 before terrain, so this is an editor diagnostic, not a finished VRC forest. Original texture and alpha semantics remain incomplete.

Source-data gate: `python Tests~/Reference/check_scene_browser.py /directory/with/probe/zips` reproduces `browser_expected.json` (5 main inn archives, 6 main Mysree archives; every render scheduler/model, collision and selected tree reference resolves). The independent tree audit is `python Tests~/Reference/check_props.py ddon-mysree-trees.zip`; compare to `trees_expected.json`. The existing .NET core gate also supports `dotnet run --project Tests~/Core -- --props Tests~/Reference/trees_expected.json ddon-mysree-trees.zip`. Unity and the native C# harness have not been executed here. Test both browser flows in a clean project, inspect Console for missing resources and test reimport with a remapped material. Browser paths and all 69 object ARC paths have been checked against the provided installation inventory. The package does not include game assets.

## 0.4.2 — indoor prop assembly diagnostics and repair

The user reported that White Deer Inn loads without furnishings through the browser. The source archives contain all eight supported LOTs and 100 object placements; 95 have supported static models. The exact Unity-side cause has not been reproduced. The browser now uses the same layout discovery routine as the ZIP importer, resolves missing prefab mappings instead of preserving null entries, retains the source asset path for automatically resolved mappings, retries failed model imports synchronously, and rebuilds the stage after LOT imports. The result is checked against actual MeshFilters with MeshRenderers under each attached layout, not just the number of mapping records. The browser reports rendered/mapped/expected counts, and warns if White Deer Inn has fewer than 95 rendered anchors. Existing nonempty explicit mappings and material remaps are preserved.

Install over 0.4.1, open Scene Browser, select White Deer Inn, enable Resolve static props and choose Import / refresh prefab. Add a fresh prefab instance for comparison if your old instance is unpacked or overridden. The expected browser status on a clean project is `Props: 95/100 rendered placements; 95 mapped; 8/8 layouts attached.` Console lists the individual LOT counts, failed model paths, and unsupported skeletal/no-model cases. If the count is still low, copy the UnityMT messages and first importer exception from Console. No assets need to be deleted. No changes to outdoor imports or model/material decoding. Unity execution not available in this environment.


## 0.4.3 — importer settings persistence and UV orientation

The Unity Console reported 95 mapped placements but 0/8 attached LOTs, and the user confirmed vertically inverted UVs. The previous tools assigned ScriptedImporter fields without explicitly marking them dirty. All programmatic importer mutations now use `ImporterSettings.Commit`: mark dirty, write settings and force a synchronous import. LOT counts are read from the importer after the commit; the STI settings and actual attached hierarchy are checked independently. This is a targeted fix to a documented API misuse, not a reproduced Unity-side diagnosis. If the result still fails, the warning includes the missing layout paths and saved mapping counts. The same persistence fix covers SJA options, tree mappings, material remaps and manual layout attachment.

In 0.4.3, MODs defaulted to **Flip V enabled** (superseded by 0.4.5), applying `1 - v` to both decoded UV sets and adjusting experimental tangent handedness. Existing importer metadata can retain the old value; the historical bulk command enabled Flip V; do not use it as the current correction. The bulk command only touches `.mtmod` importers under `Assets/DDON/nativePC/rom/` after confirmation; no texture bytes or source assets are rewritten. Rebuild White Deer Inn via Scene Browser with Resolve static props checked after the correction. Use a fresh linked instance if the old one was unpacked. UV orientation and actual Unity hierarchy still need visual/local verification. No changes to geometry decoding, material IDs or collision.


## 0.4.4 — docked Scene Browser layout

The stage list expands to fill the available vertical space, leaving the stage options, action buttons and status at the bottom. Search resets the list scroll position and the footer wraps. The former 250px cap is removed. The stage list count now says names are shown where known (unnamed stage IDs are still included).

The screenshot also still showed 0/8 attached LOTs; it is unclear whether the result was from a fresh 0.4.3 import. STI child names now derive from the source resource path, rather than the Unity prefab object's name, so the layout attachment counter uses the same naming rule as stage assembly. On incomplete assembly, the Console includes rendered anchors in the standalone LOT prefabs, saved layout references, actual STI root children, and the importer report. This is a diagnostic hardening change, not proof that the Unity-side prop issue is resolved. No changes to UV conversion or asset settings from 0.4.3. Unity execution remains untested here.

## 0.4.5 — confirmed source UV orientation and baseline materials

User-side test confirms that disabling Flip V makes the inn textures upright, and furnishings now appear. New MODs default to Flip V off. For existing models run **Tools > UnityMT > Use source UV orientation on DDON models...**; the separate **Flip V on DDON models...** command is an explicit alternative for testing. Both update only the `flipV` field on existing `.mtmod` assets under the DDON extraction root, synchronously reimport and verify the persisted value. Source texture bytes, material IDs and external remaps are unchanged. Both UV channels follow the same convention and source tangent handedness tracks the setting.

The primary normal slot 0x370 resolves to `_NM` resources; the audit across the inn, props, Mysree scenery and tree bundles decoded 84 distinct normal textures (path and payload hash), all BC3 format 0x1f with red and blue constant 255. Alpha and green carry the two components, consistent with desktop Unity DXT5nm. Normal maps remain linear, with untouched compressed mips; the preview binds `_BumpMap` and enables `_NORMALMAP` on Standard. Component signs and source tangent basis still need visual comparison. 25 distinct `_NUKI` colour textures all contain transparent pixels. Their default colour space is now sRGB and Standard materials with `_NUKI` primary albedo use alpha test with provisional cutoff 0.5, depth writing and AlphaTest queue. Custom shader render states and external material overrides are not changed. Other blend/mask/material parameters and terrain secondary layers are still metadata only. No attempt to recreate the original lighting or shading.

Reference gate: `python Tests~/Reference/check_materials.py /directory/with/probe/zips` compared to `materials_expected.json`. Unity execution and the shader rendering result are untested here. See Acceptance.md for the local check.

## 0.4.6 — Scene Browser layout and scenery import gate

The browser uses a UI Toolkit virtualized ListView with flex layout, replacing IMGUI's auto-sized scroll view. Header and footer take their content height; the list gets the remainder. Search, selection, import options and existing material remaps are retained.

The browser now preflights the selected render scheduler and its static MOD/MRL references, validates payloads, and searches encrypted ARC directory tables under `scr` and the selected stage directory only when an explicit dependency is absent. Candidate payloads are checked by path, type and byte equality; ambiguous content is rejected. It retries unavailable model artifacts, forcibly rebuilds the render SDL, and checks for active mesh renderers in the stage's dedicated Render subtree before declaring success. Props and collision do not qualify as scenery. The special draw-mode rule is unchanged.

If a stage is incomplete, choose **Copy render diagnostic** for per-model source/parser/import information, or **Export render probe…** for the main stage archive, nonfreq archive, named render archive, any supplemental archives found during dependency lookup, and the diagnostic report. The save dialog starts in the process working directory. No full client extraction is required.

Reference gate: the independent browser fixtures for White Deer Inn, Mysree Forest, and 95 static inn prop placements pass unchanged. The C# harness now has streaming ARC index parity checks, not executed here. Black Grape Inn (`st0330`) payloads were not provided, so its precise failure remains unknown. No Unity compilation or GUI execution performed in this environment.

## 0.4.7 — Large static model vertex windows

Black Grape Inn (`st0330`) primary MOD uses two 16-bit index windows. Group field `+0x20` is the base vertex (in vertices, not bytes). Buffer addressing is `ByteOffset + (BaseVertex + SourceFirst + i) * Stride`; index validation remains relative to SourceFirst. All 94 group ranges tile the complete vertex buffer with no gaps or overlaps, and decoded position bounds equal the header. The supplied MRL resolves 26 material slots and contains 43 texture references (texture payload availability not checked). The standalone reference fixture contains only metadata and hashes, not game content. Earlier browser, props, outdoor and tree fixtures reproduce unchanged.

Fixed ambiguous `CompressionLevel` in SceneBrowser by qualifying the System.IO.Compression enum. Missing active scenery models now visibly mark a partial import even if another model is available. MOD importer revision bumped; existing importer options and remaps retained.

Run the new independent native test with .NET 8: `dotnet run --project Tests~/Core -- --model Tests~/Reference/model_window_expected.json PATH_TO_MOD PATH_TO_MRL`. Python validation ran successfully; C# and Unity execution still require local testing.

## 0.4.8 — Mysree direct selection and vegetation research

The browser lists **Mysree Forest — Lestania (st0100 / 05)** as a named region entry when the base stage is present. It maps the UI entry to the original `st0100` archive and region 5; the SJA's actual scheduler name is checked before proceeding. The entry is searchable by name, does not change the archive path or create a synthetic stage, and preserves the general Lestania region selector. The selected SJA asset remains shared across region selections, just as before.

An opt-in fixed tree LOD preview is available in the browser and PLT inspector: All source groups (default/legacy), Near (bit 0), Middle (bit 1), Far (bit 2 with nearer fallback). PS4 debug data identifies `rModel::PRIMITIVE_INFO.lod`, the eight-bit high field of the word at offset 4 in the observed PC primitive records. All ten tree samples have masks within the low four bits; overlapping memberships are consistent with the triangle counts and shared groups. The mask interpretation and mapping of levels to distances still require in-engine comparison. The preview only disables nonmatching children on instantiated PLT objects, checks the expected generated model hierarchy, caches the mask plan per source model, and leaves unknown or custom prefab assets alone. Models without a requested level use the nearest available lower bit; 916 of the 1,096 trees require that fallback at the third level. No source MOD, material remap, or external prefab is modified. No automatic distance switching or render-pass filtering yet.

Grass audit: 2,400 deterministically sampled anchors (300 per resource) all intersect the detailed original E collision when projected vertically. Nearest hit to the candidate anchor height has median absolute error 0.00397 m, p90 0.01915 m using origin + unsigned byte/255 * extent. The /256 variant has 0.00761 m median error, and the centered signed alternative has 1.1635 m. This is strong independent evidence for the existing diagnostic position formula; collision can differ from rendered terrain, so it is not proof of exact shader behavior. Every GRS tail contains references to a matching embedded BM texture; all eight resolve in the probe. Corner byte values 0/17/34/51 are consistent; byte 4 is quad-constant and spans 0..255; bytes 5/6 are constant 205/255; byte 7 has a shared value on the first two corners and 255 on the last two. Template dimensions, exact corner expansion, and shading remain unknown. Grass is still not rendered or assembled in the stage.

Reference reproduction: `python Tests~/Reference/check_vegetation_preview.py /directory/with/probe/zips`, compare output to `vegetation_preview_expected.json`. Unity compilation and execution are still local acceptance gates; the format parsers and material/UV settings are unchanged from 0.4.7 so the Codex binary-audit baseline remains comparable.

## 0.4.9 — Catalogue, grass preview and audio foundations

- Scene Browser automatically loads the local `DDON-translation/DDON-Translation-CSV/ui/00_message/common/stage_list.csv`, or use **Load localisation CSV…**. Numeric SLT join supports 561 entries; 479/508 stage directories matched in the supplied inventory. English/Japanese search; remaining IDs are not guessed. No localisation strings distributed beyond the existing built-in labels.
- In Mysree Forest, enable **Grass preview (experimental)** and refresh the prefab. GRS importers create tile meshes with exactly one quad per original anchor, source texture, raw packed bytes in UV2/UV3 and local anchor in UV1. Editable width/height, alpha threshold, material remap and preview shader. Source scheduler fade distances and threshold retained in region metadata; shader defaults are 30–50 m and 0.5. Preview is unlit, uses approximate billboard facing, UVs and size, no shadows, no original wind; no mandatory scripts. Do not static-batch billboard geometry, since shader depends on object-local anchor positions. 767 chunks for Mysree; performance not measured. Existing GRS diagnostic points retained as a mesh subasset. Grass preview disabled by default in SJA and browser.
- **Tools → UnityMT → Extract audio clips from ARC...** extracts RIFF WAVE as `.mtwav`; new ScriptedImporter creates AudioClips and preserves sampler loop records in metadata. Not yet connected to stages, banks, emitters or reverb. No audio auto-play or guessed emitters. All 268 unique supplied waveforms decoded by Python reference; four representative PCM outputs compared byte-for-byte with FFmpeg. Native C# gate remains to be run.
- See [FormatCoverage.md](Documentation~/FormatCoverage.md) for the completion register. The Codex v0.4.7 baseline remains unchanged; 0.4.9 is a separate release. Existing model/texture parsers untouched; ARC extension dispatch extended only for WAVE.

Local validation:

```powershell
python Tests~/Reference/check_catalogue_grass.py <probe-directory>
python Tests~/Reference/check_audio.py <probe-directory>
dotnet run --project Tests~/Core -- --audio <probe-directory> Tests~/Reference/audio_expected.json
```

Unity gate: compile, open the browser and rescan with local CSV, verify stage name/search, import Mysree with grass enabled, confirm grass meshes and inspect texture orientation/size, switch grass off and verify no grass subtree. Extract an inn sound ARC and verify imported AudioClip length, sample rate, audition and loop metadata. Verify material remaps survive reimport. No Unity or C# runtime was available during package construction.

## 0.4.10 — corpus audit repair pass 1

- STI: handle the observed st0100 empty navigation slot immediately followed by rStartPos; correct the Python reference expectation (not a navigation resource). Scene Browser parses independent SJA metadata first and can preview a valid SJA when STI fails, with a visible warning. The unsupported STI is not extracted by that preview; original archives and existing extracted files are untouched.
- SDL: shared preview policy activates mode-7 ScrBaseModel, based on local st0620/st0623 validation. Other mode-7 objects keep the previous opt-in behavior. Not a complete draw-bit interpretation.
- MOD: report exact bad UV word, byte offset, group/vertex/channel/stride/declaration, without suppressing the error.
- Preserve 0.4.9 functionality, importer settings and external material remaps. Merge into the local validation checkout rather than replacing it; keep Validation~/, ValidationBatch.cs, and the SceneBrowser validation facade.
- Native C#/Unity rerun required. No texture format or UV encoding guess in this release.

## 0.4.11 — Sound dependency assets

Use Tools > UnityMT > Extract audio clips and banks from ARC... to import `.mtwav`, `.mtsbk` and `.mtsrq` from local sound archives. Banks link clips; request assets link banks and preserve original records. Existing `.res_*` files are untouched; re-extract sound archives to obtain the new typed extensions. No emitters or playback behaviours are inferred. Missing dependencies are reported; the original files and user materials remain unchanged. See Documentation~/SoundResources.md for limits and regression instructions.

### 0.4.12 — Spatial sound / XFS schema preview

Adds schema and reference inspection for XFS, ZON, SAR, REVR and STQR. See [DD33 spatial sound research](Documentation~/SpatialSound.md) for validation and limitations. No automatic playback or zone geometry yet.

## v0.4.13 — Data-driven source Inspector

Expand XFS/ZON/SDL/LOT assets and select **Source data** to inspect the original hierarchy, values, projection status and exact source bytes. See [SourceRepresentation.md](Documentation~/SourceRepresentation.md). XFS first-stream framing validated independently on 43 resources, with native C# and Unity execution outstanding. No new audio playback or scene rendering behavior.

## 0.4.14 — Corpus audit repair pass 2

- Explicit MOD vertex-layout hashes fix the invalid-half family without clamping. New layout hashes require classification; current seven validated layouts cover the supplied sample groups.
- STI optional filter/navigation/occluder records parsed separately, with rStartPos boundary validation.
- New TEX format and cubemap preview support; PC colour/channel conventions and cube orientation still need visual confirmation.
- Source data subassets on MOD/STI/TEX. Unknown payloads preserved.
- Python reference regression: `python Tests~/Reference/check_research0412.py <unitymt-research-0.4.12.zip>`; compare with `Tests~/Reference/research0412_expected.json`. Native gate: `dotnet run --project Tests~/Core -- --research0412 <unitymt-research-0.4.12.zip> Tests~/Reference/research0412_expected.json`. Existing browser and prop reference fixtures reproduced unchanged. No C# or Unity runtime available here.
- Integrate as changes on top of the local validation checkout, retaining Validation~/ and the SceneBrowser facade. Do not redistribute original game data.

## 0.4.15 — Non-audio resource inspection

General ARC extraction now recognises EPV/EFL/EAN/EFS, WEP/WSI, LMT, SWM, COL/RBD and OMPP as explicit metadata assets; NAV and GPL use their existing extensions. Re-extract the relevant ARC to obtain the newly named assets; old `.res_<hash>` files are left untouched. The scene browser is still a geometry-first selective extractor, not a complete resource dependency collector. MRL now exposes original material and command nodes.

EAN entry/record framing and NAV geometry/links are structurally decoded. Effect path candidates can be browsed to existing imported assets but are not proven owning-field references. Weather, animation, collision, gimmick and wind resources have opaque source views, not functional projections. NAV has 156 links whose indicated edge is not shared by both triangles: do not assume ordinary adjacency or bake Unity navigation from this preview. No new runtime components.

Reference: `python Tests~/Reference/check_other_resources.py <directory-containing-research-zips>`; native gate: `dotnet run --project Tests~/Core -- --other-resources Tests~/Reference/other_resources_expected.json <directory-containing-research-zips>`. Native/Unity execution pending.

### 0.4.16 — Effect, weather and scheduler source inspection

See [EffectWeather.md](Documentation~/EffectWeather.md). Expand SDL or select EPV/EFL/WEP/WSI source data to inspect authored entries, parameters, curves and links. Existing scene projections are unchanged.

### 0.4.17

- Experimental Scene Browser **Collect additional source resources** toggle and **Collect source graph only (copy report)** button. Source-only collection works independently of mesh projection. The optional traversal can perform a full ARC directory index, is cancelable, and reports unresolved links; it does not reconstruct effects, animations, weather or emitters. Unknown ARC types use `.res_<type>.mtres` for opaque inspection in this pass. See `Documentation~/FormatCoverage.md`.
- LMT v67 motion slots / track descriptors / encoded key spans and GPL v70 indexed flag table exposed in the Source data Inspector. No AnimationClip or gimmick projection yet.
- Reference check: `python Tests~/Reference/check_motion_gimmick.py <research-bundle-dir>`; C# counterpart: `dotnet run --project Tests~/Core -- --motion-gimmick Tests~/Reference/motion_gimmick_expected.json <research-bundle-dir>`.

### 0.4.18
- Unsupported MOD source inspection now includes known v210 mesh/material tables and skeletal hierarchy, two matrix banks and ID lookup; no skinning projection yet.
- LMT constant vector/quaternion candidate components; compressed tracks remain opaque.
- Optional Lestania regional static prop projection using SJA grid membership, including filtered stage-global LOT records. Existing indoor mappings preserved. Mixed LOTs retain their validated prefix in the source Inspector, but remain excluded from reconstruction.
- See `Documentation~/SkeletonRegion.md` and `--skeleton-region` reference fixture. Python audits pass; C# / Unity validation pending.

## 0.4.19 — Effect placement and atmosphere previews

- `Tools > UnityMT > Effect placement preview...` uses imported EPV source nodes and optional reusable EffectPrefabMap assets to create editable effect anchors or replacement prefab instances. Candidate positions require explicit acknowledgement; no native EFL particle simulation yet.
- `Tools > UnityMT > Atmosphere preview...` previews native directional lights and optionally applies approximate trilight ambient and linear fog to the active scene. No global settings are changed automatically by import. Ambient/fog application replaces settings, is not Undo-enabled, and requires confirmation.
- EFL candidate paths now appear within their containing parameter blocks. Existing references are preserved.
- Reference audit: 34 EPV positions, 264 EFL paths, 5 SDL atmospheric records. Mysree 13/13 candidates map to region 05. Native execution remains pending. See `Documentation~/EnvironmentPreview.md`.

### 0.4.20
Atlas rectangle inspection and optional texture crop preview, LMT quantized vector keys (encodings 4/5), and common EFL parameter fields. See `Documentation~/AtlasMotion.md` for confidence boundaries and validation command. Source tree only; no new automatic scene projection.

### 0.4.21
DD55: EFL source Inspector now exposes named generator, entry, joint, life and candidate particle/movement parameter fields based on PS4 DWARF layouts cross-checked against PC EFLs. 31 fixtures pass independent reference audit. Existing source ranges retained; no particle playback changes. See Documentation~/EffectParameters.md and the `--effect-parameters` C# regression (not executed here).

### 0.4.22
DD56: EFL parameter blocks expose incoming entry references with numeric type tags, including shared blocks. Offline retained-manifest audit available via `python Tests~/Reference/check_effect_manifest_usage.py`. No new particle simulation or enum semantics. See FormatCoverage.md for limitations.

### 0.4.31 — DD65
Recovered original research corpus; added candidate inherited primitive particle fields and typed texture paths. See FormatCoverage for evidence and limitations. Apply incremental patch to the validated local checkout, preserving Codex validation and Unity compatibility fixes.
