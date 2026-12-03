# DD50–DD51 — Effect placement and static atmosphere previews (0.4.19)

## Effect providers

All 34 observed EPV entries across 18 providers have finite XYZ triples at +0x20 relative to the 226-byte parameter payload after the EFL path terminator. In `p_ma005_00`, all 13 triples map to region 05 using the original st0100 SJA grid. The inn and object-provider vectors are zero in the observed samples. This is strong evidence for a position field in source centimetres, not proof of parent binding, coordinate space, rotation, scaling, trigger behaviour, or the final particle origins. Do not interpret the later float-like fields as positions without more evidence. Non-finite candidates remain opaque rather than invalidating the provider.

In the 31 sampled EFLs, all 264 conservatively scanned path candidates lie within bounded parameter spans. They now appear beneath the owning source block; no path becomes a confirmed typed pointer. Other resource collection and candidate extension rules are unchanged. Shared block references remain intact.

## Authoring workflow

1. In Scene Browser, collect the additional source graph, or extract the relevant EPV/EFL resources directly from ARC. Select the `.mtepv` Source data asset.
2. Tools > UnityMT > Effect placement preview... shows every entry with an identified candidate position and EFL path. Assign replacement prefab assets if desired; unbound entries create empty anchors. A provider may require an unresolved parent transform, especially indoors. Explicitly acknowledge use of candidate positions before generating the hierarchy.
3. For reusable bindings, create Assets > Create > UnityMT > Effect prefab map, assign it in the window, and use Load map / Save bindings to map. Saving writes the current complete map, not a merge with unseen mappings. Generated scene objects are native and editable; no editor-only component is added. Creation is explicit and Undo-grouped; repeated clicks create separate hierarchies. Original EFL playback is not implemented.

## Static atmosphere

Tools > UnityMT > Atmosphere preview... accepts the Source data subasset of an SDL scheduler. It reads the original single-key fields of `InfiniteLight`, `DayNightInfiniteLight`, `HemiSphereLightExt`, and `ColorFogExt`.

- Directional lights are native, editable Light components; direction sign is a toggle (default negated), intensity multiplier defaults to 0.15, shadows are off. These are preview choices, not proven conversions. Creation is Undo-grouped. Existing point-light projection is unchanged.
- Ambient and fog are independently opt-in. The chosen hemisphere upper/lower values become trilight sky/ground colours with arithmetic mean at the equator. Fog uses linear distance and source RGB with centimetres converted to metres. These are approximations, not the original equations. Applying replaces selected settings on the active scene, requires confirmation, is not Undo-enabled and never saves the scene automatically. Save a copy first. No import-time global changes occur.
- For White Deer Inn select `scr/rm/rm000/sdl/rm000_f00.sdl` Source data. It contains an authored directional record, hemisphere light and fog record. Existing stage filter prefab remains inactive. The observed source fog distances are 10–100 m; whether fog should be active or blended and its actual density equation remain unresolved. The outdoor common `fd000_f00` contains a day/night directional controller; only its static source colour/direction are used.

## Validation

`python Tests~/Reference/check_environment_preview.py <sample-root>` reproduces `environment_preview_expected.json` (18 EPVs, 34 candidates; 31 EFLs, 264 paths; 5 atmospheric records in three SDLs). `dotnet run --project Tests~/Core -- --environment-preview Tests~/Reference/environment_preview_expected.json <sample-root>` checks the C# source graph and values, when a .NET SDK is available. Existing `check_effect_weather.py` output is unchanged. Neither editor window nor native scene projection has been compiled/run in Unity in this environment. No game binaries included.
