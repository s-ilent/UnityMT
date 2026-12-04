# UnityMT 0.4.40 validation tranche

Cumulative 0.4.35 to 0.4.40 applied to the validated checkout, with the local
`0x5E7F202C` correction preserved. Validates the intervening EFL work, SJA additional-region
support and the experimental rigid skeletal importer.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.40 |
| Integration | `95f5d54` |
| Validation harness | `ab573b4` |
| Preceding tranche | `EnvironmentalCoverage.md`, commits `a70e15f`, `ed385ef`, `d08fc4c` |
| Client / Unity | Season 3 PC / 6000.0.67f1 |
| Corpus audit | 213.7 s, 33,698 archives, 441,051 resources |

## 1. Integration

The supplied artefact is a full package zip, not a diff, so it was applied cumulatively over
0.4.35. `Editor/Formats/Model.cs` was excluded and the equivalence verified first:

- Local: `case 0x5e7f202c: Bin.Require(g.Stride==28, ...); g.UVOffset=20; break;`
- Upstream: `0x5e7f202c` added to the shared `case 0xa14e003c: case 0x49b4f029: case 0x5e7f202c:`
  arm with the same `Require(g.Stride==28)` and `UVOffset=20`.

Semantics are identical, so the local file stays untouched and the diff for that file is empty.
The batch facade and `TreeViewCompat` were re-applied afterwards. Editor assembly compiles with
zero errors against the Unity 6 reference set and in Unity itself.

## 2. Toolchain additions

- `RigidTest` mode: enables `experimentalRigidSkinPreview` for one asset, inspects the resulting
  `SkinnedMeshRenderer` (vertices, triangles, bones, bones' rest transforms, library versus
  fallback materials, bounds), renders it with the fixed camera set, then restores the flag to
  its original value. The flag is never enabled globally.
- `RenderViews`: shared deterministic camera/lighting code used by both stage captures and the
  rigid test.
- Audit coverage for `EFL`, `EFS` and `EPV` through the package's own `OtherResources` reader.
- Audit metrics for rigid candidate validity per skinned MOD and for SJA declared versus actual
  region counts.

## 3. EFL / EFS / EPV

| Format | Resources | ok | unsupported |
|---|---:|---:|---:|
| EFL | 29,559 | 28,512 | 1,047 |
| EFS | 113 | 113 | 0 |
| EPV | 2,901 | 1,652 | 1,249 |

Rejections are envelope-level and each is one family:

| Family | Count |
|---|---:|
| `EFL: Invalid EFL parameter offset` | 1,047 |
| `EPV: Unexpected EPV trailing size` | 669 |
| `EPV: Unsupported EPV resource variant` | 497 |
| `EPV: UTF-8 decode failure at index 0` | 64 |
| `EPV: truncated payload` | 14 |

`check_effect_manifest_usage.py` passes (1,013 blocks, 1,424 references, 31 files). The
`check_effect_parameters.py` regression needs `ddon-*.zip` probe bundles that are not present in
this checkout, so it was not run. Source trees that do build expose named fields and path
candidates; no runtime placement is implied.

## 4. SJA additional region

All 36 joints files now parse. Every file reports `declared + 1` regions, and the additional
record is the trailing one:

| Check | Result |
|---|---|
| SJA accepted | 36 / 36 |
| Declared versus actual | +1 in 36 of 36 |
| Grid dimensions | unchanged per file |
| Previously supported files | st0100, st0101, st4697, st4698 still parse, 24 declared regions, 50x80 grid |

st0100 region 05 imports exactly as before: 79 of 79 renderers, 235 of 242 anchors populated,
5,300 tree renderers, 767 grass chunks, 29,749 collision vertices, 34 lights, stable reimport.

**st0134 imports for the first time.** Its 58 records are 57 empty regions plus one populated
trailing region, and only that trailing region has a render model
(`scr\sfd\sfd002\sdl\sfd002_m04`). Region 57 imports as 166 of 166 renderers, 155,990 vertices,
114,732 triangles, stable reimport, and renders as the region's rocky terrain shell.

Importer robustness gap: previewing any *empty* region throws `Unsafe resource path:` because
`SceneBrowser.ImportPreview` builds a key from an empty model path. It is a small guard, not a
format problem, and it is why region 05 of st0134 fails while region 57 succeeds.

## 5. Experimental rigid skeletal importer

Corpus measurement of the candidate:

| Class | MOD resources |
|---|---:|
| Static models accepted by `Model` | 17,303 |
| Skinned, rigid candidate validates | **1,364** |
| Skinned, rigid candidate rejected | 3,560 |
| Static parse failures | 116 |

### om513051, the requested object

Rejected as a rigid candidate: two bones, **two roots** (`1<root`, `2<root`), six groups,
1,731 vertices, 44,084 bytes. The importer requires a single root, so no rest pose is produced
for this object. This is a structural property of the model, not a parse error: the bone table
at `0x84` genuinely declares two root bones. It is a candidate for multi-root support, not for
the current single-root path.

### Working representative: om510330

Selected because it validates and is a genuine environmental prop.

| Property | Value |
|---|---|
| Bones / roots | 2 / 1 (`0<root`, `1<0`) |
| Groups | 1 |
| Rigid quantum | 0.0544 |
| Matrix residual | 0 |
| Bounds residual | 0.0094 |
| Skinned renderers | 1 |
| Vertices / triangles | 24 / 12 |
| Materials | 1 library material, 0 fallbacks |
| Bounds | 6.315 x 14.647 x 0.701 |
| Reimport | stable, flag restored to false |

Bone rest transforms are identity for both bones (position 0, rotation 0). That is correct for
this format: the vertices are already quantised into the decompression frame, so the rest pose
lives in the mesh and the bones carry no additional offset. The render confirms it: a carved
stone relief panel, upright, correctly scaled, correctly textured, no missing or pink materials.

Caveat: this validates the *rest-pose* rigid path. It does not validate animation, because the
bone transforms carry no motion and no LMT binding is exercised.

## 6. Regression against 0.4.35

| Stage | 0.4.35 | 0.4.40 |
|---|---|---|
| st0100 region 05 | 79/79, 235/242, 5,300 trees, 767 grass | identical |
| st0322 | 105/107, 95/100 | identical |
| st0330 | 98/100, 86/96 | identical |
| st4261 | 400/400, 474/484 | identical |

Material remaps survive reimport. Source UV orientation unchanged.

## 7. Ranked remaining gaps

| Rank | Gap | Impact |
|---|---|---|
| 1 | Multi-root rigid skeletons (om513051 family) | Unlocks the largest single object family still unresolved |
| 2 | GPL v70 stage composition | Interior wall panels and room assembly |
| 3 | EFL/EPV envelope variants (1,047 + 1,249) | Effect placement in environments |
| 4 | Empty-region guard in preview | Robustness for 57-region stages like st0134 |
| 5 | Skeletal animation (LMT) | Animated scenery |

## 8. Deliverables

- `Validation~/Results-0.4.40/`: audit JSONL, summary, failures, and the SJA/rigid records.
- `Validation~/Results/om510330-rigid-rigid.json` and its two renders.
- `Validation~/Results/st0134-region57-*.png`.
- Handover bundle: `C:\Users\Arukas\Downloads\env-research-0.4.35.zip`, unchanged from the 0.4.35
  tranche, with the two GPL v70 samples from st0322 under `stage/`.
- Harness sources: `ValidationBatch.cs` rigid test, `Audit.cs` effect and rigid metrics,
  `Program.cs` rigid bone dump, `run-unity-validation.ps1` `-RigidAsset`.

Reproduce:

```powershell
dotnet build Validation~/Harness/Validation.csproj -c Release
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out Validation~/Results-0.4.40
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0134 -Region 57 -Render -RigidAsset "Assets/DDON/nativePC/rom/obj/om/om510330/model/om510330.mtmod"
```

## 9. Limits

- The cumulative patch was a zip, not an incremental diff; application is by file copy with
  `Model.cs` excluded after equivalence checking.
- The rigid test covers rest-pose geometry and static materials only.
- EFL/EPV validation is envelope and source-tree level, not runtime effect behaviour.
- `check_effect_parameters.py` could not run without its probe bundles.
