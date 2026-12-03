# First Unity acceptance gate

- Run Core test against all three ZIPs. Require exit zero; record command, SDK and result.
- Install package in Unity 2022.3; record editor version, compiler errors and warnings. Do not launch Unity without approval.
- Extract the inn ARC using the menu. Expect 46 entries: 2 MOD, 2 MRL, 41 TEX (one cubemap diagnostic), 1 SDL. Repeat: zero newly written files; no changed existing assets or `.meta` files.
- Verify 40 imported Texture2D assets with original dimensions, mip counts, BC compression. Confirm color space settings; sample UV orientation in the scene.
- Open primary MOD prefab: 105 group children, 38,628 triangles, all 24 material hashes assigned. Secondary MOD: 2 groups, 32 triangles, 1 material. Do not auto-enable it as an ordinary stage object. Compare scale and orientation to original known inn geometry.
- Select an MRL material, extract/remap to external `.mat`; edit a visible property. Reimport TEX -> MRL -> MOD; verify dependent references propagate and external `.mat` unchanged. Check stable GUID/local IDs and existing prefab instances. Test missing texture then restoring it.
- Check no missing scripts on imported prefab, no mandatory UnityMT runtime assembly. Record a screenshot of the geometry and material test; no VRChat upload without rights/approval.
- If imports produce warnings about unsupported features, distinguish expected warnings from failures. No claim of visual fidelity until normals, winding, UV, alpha and special draw mode are evaluated.

# Second Unity acceptance gate — stage preview

After the first gate passes, install 0.2 as a replacement, not a second copy. Repeat the Core harness with all three ZIPs and require eight additional scene fixtures. Keep a copy of the original package and project.

1. Extract the six archives in the README. Verify the `.sti`, three `.sdl`, two `.sbc`, two `.mtmod` and MRL/TEX dependencies resolve. No errors and no missing primary model/lighting/collision dependencies. Expected warnings about unresolved rendering and partial formats are not failures.
2. Open the imported `st0322.sti` prefab. Verify active primary model has 105 mesh groups; secondary model has two groups but is inactive. Both collision mesh assets present: 1,518 and 19,544 triangles. Only first collider enabled by default; choose second and none in STI inspector and reimport to test all three options. Inspect collider normals/sidedness, walk stairs and floors with a temporary player, compare doors and obstacles. Do not ship both collision layers as active without understanding masks.
3. Verify 14 active point lights under Lighting. Compare positions and ranges to source metadata. Change SDL intensity multiplier and reimport, check dependency propagates to STI. Do not claim original attenuation, flicker, ambient or shadows match.
4. Change an external `.mat` assigned to the primary MRL, and confirm reimport propagates to MOD/SDL/STI and existing prefab instances without modifying authored `.mat`. Check stable main asset and mesh sub-asset local IDs.
5. Reopen and save the scene; verify no missing runtime scripts. Ensure neither importer modifies global render settings. No VRC upload in this gate.
6. Record any errors, warnings, screenshots, stage sizes, collision selection and winding/UV choices. Stop on parser failure and retain exact input and stack trace. These are acceptance requirements, not tests executed by the package author.

## 0.2.1 extension regression

- Confirm no importer-registration conflict for `.mod`; UnityMT registers `.mtmod` only.
- Extract the inn ARC into a clean root: two `.mtmod` and no `.mod` model files. Verify native MOD bytes unchanged; same-stem MRL dependency resolves.
- Verify SDL resolves both renamed model assets, and STI still assembles the scene. Repeat extraction and verify no new files.
- For an existing project, migrate old model filenames and their `.meta` files as described in README; check GUID and any dependent references.

## 0.2.2 visual regression
- Select both existing inn `.mtmod` files; uncheck Flip V and Apply. Compare a recognizable asymmetric texture with the original game; check whether the orientation is now correct. New models default to Flip V off.
- Confirm the extraction command is a single menu item under Tools > UnityMT, not a chain of nested folders.
- Confirm mesh/material sub-asset identifiers and material remaps are preserved.

### 0.3.0 additions
- Reimport the inn models, verify source normals visually and confirm the UV orientation with Flip V disabled. Compare with Use Source Normals disabled. Inspect TEXCOORD2/3 for retained packed values. Test optional source tangents separately.
- Re-extract st0322_00m00n.arc. Confirm six supported LOT files have 93 anchors total; five unsupported layouts produce no guessed objects. Attach via the stage context menu and confirm 93 anchors under the stage. Explicitly map a verified prop prefab in a LOT importer and confirm reimport updates stage. No prop assets supplied with package.

### 0.3.2 gate

- Install over 0.3.1, compile, re-run prop bundle import on st0322. Expected clean result: 95/100 placements in eight object layouts, 55 validated static primary models; 5 empty anchors remain. Three NPC LOTs remain unsupported intentionally.
- Verify existing explicit material and prefab remaps survive. Test H then E on one LOT and confirm collider overlays match geometry at default source-axis, 0.01 scale. No collision is enabled by default for props. Confirm missing slots do not enable fallback colliders. Restore None if uncertain.
- Extract fd000_m00.arc; inspect dv000_00_md00.mtmod (23 mesh groups), check UVs on 28-byte groups and retained UV channel 4. No claim of complete Lestania or correct terrain shading.
- Run both native fixture gates from README and record Unity Console warnings separately from compilation errors. No Unity execution performed by package author for this revision.

## 0.4.1 browser gate

- Open Scene Browser, select the actual game root. Verify stage enumeration, search by st0322 and White Deer Inn, import and add to current scene; check render mesh count, collision, light positions and LOT mappings. Expect 95/100 static placement mappings in a clean inn when all archives are present; unsupported records must be reported.
- Select st0100 via Mysree Forest search and region 05. Import with trees checked; verify all seven scenery model references, six collision dependencies and 1096 tree anchors with ten mapped primary models. Check for placeholder/unsupported textures, rotation/scale, visibility and frame cost. No grass/region cell prop rendering expected.
- Import the same stage twice; verify no duplicate source assets, no changed independent material override and no automatic scene save. Test Add existing prefab and Undo. Changing the SJA selection updates the same imported asset; check this before creating art-directed variants.


## 0.4.3 regression gate (Unity)

- Upgrade an existing 0.4.2 project that produced 0/8 attached LOTs. Do not remove meta files or material overrides.
- Historical 0.4.3 test, superseded by 0.4.5: the former bulk command enabled Flip V. Both UV sets should use the same orientation, and texture source hashes must not change.
- Import White Deer Inn in Scene Browser with Resolve static props enabled. Expected 95/100 rendered placements and 8/8 attached layouts. Inspect STI `layoutResources` and the LOT importer `props` arrays after reimport, and inspect the actual prefab children. Repeat import and reopen the project to check persisted settings. No duplicate layouts or modified material overrides.
- Confirm a material remap and an SJA region selection survive reimport/restart. These tools now share the same settings commit path.
- These are local acceptance tests; not executed in the authoring environment.

## 0.4.5 gate (Unity)

- Update the package, run Tools > UnityMT > Use source UV orientation on DDON models... and confirm. Verify existing `.mtmod` inspectors show Flip V off; test a new model import too. Existing scene instances should update if linked; compare a fresh instance if unpacked.
- Inspect a generated wood or stone Standard material: its primary `_NM` texture should be assigned to `_BumpMap` with `_NORMALMAP` enabled. Inspect lighting from both sides to check normal component signs and tangent basis. Do not use Unity's regular texture conversion on the already-packed source.
- Inspect a flower/window/foliage `_NUKI` material: sRGB colour, Cutout mode, alpha test, no opaque black background. If transparency fails, inspect BC1 alpha on the target graphics API.
- Reimport an MRL with an external material remap and verify the separate .mat is unchanged.
- Refresh the inn using the Scene Browser and verify 95/100 rendered placements, 8/8 layouts, and no regression in light or collision assembly.

## 0.4.6 acceptance

- Dock Scene Browser in a tall and short Editor pane. Verify the ListView fills the available area with no selection and with an indoor/outdoor selection; scroll to the end and filter/search.
- Reimport st0322; verify architecture, 95 static prop placements, light rig, and preserved user materials. Reimport st0100 region 5; verify terrain and tree placement.
- Import st0330. Check Console and Copy render diagnostic for exact MOD paths, parser validation, active scheduler meshes. If scenery is absent, export the render probe; browser must not report success or instantiate a prop-only stage.
- If a required model payload resides outside the selected archive, check that directory-table lookup resolves the exact resource path and rejects conflicting payloads.

## 0.4.7 acceptance

- Compile in Unity: no ambiguous CompressionLevel reference.
- Refresh st0330 using Scene Browser. Expect 94 primary model mesh groups plus four active secondary groups (98 active in the scheduler); the two special draw-mode groups stay inactive with default settings. Confirm architecture, collision and previously populated props are present.
- Confirm a missing active scenery model displays a warning even when another model imports.
- Reimport st0322 and Mysree region 5; verify no UV option or material remap changes.

## 0.4.8 acceptance

- Keep Codex's 0.4.7 validation checkout untouched. Install 0.4.8 separately or after that baseline run.
- Search for Mysree Forest; verify a dedicated entry appears, selects `st0100` region 05 and can import directly. Switch region, reselect Mysree, rescan and reopen the browser; it should return to the correct region without constructing a synthetic stage path.
- Import with Populate trees checked and All source groups. Confirm terrain, 1096 tree anchors and mapped prefabs. Repeat with Near and Middle; inspect the tree shapes for missing parts or overlapping detail levels. Expected source triangle counts are 3,009,098 (all), 2,341,389 (near), 735,792 (middle), 345,072 (far with nearer fallback), assuming all original trees and no user overrides. Counts are source-data estimates, not measured rendered frame triangles.
- Check the PLT report: the Far preview should fall back on 916 trees. Custom prefab mappings must remain unchanged. Restore All source groups if visual results are incorrect. Existing UV and material remaps must survive.
- This revision does not implement visible grass or cell props. Use Copy render diagnostic if the named region fails to import; preserve the exact Console message.
