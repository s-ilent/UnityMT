# UnityMT 0.4.44 and 0.4.45 validation

Covers the cumulative 0.4.40 to 0.4.44 integration and the 0.4.44 to 0.4.45 follow-up.
The validation harness, batch facade and Unity compatibility fixes are preserved.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.45 |
| Integrations | `472159c` (0.4.44), `f9323c6` (0.4.45) |
| Tooling | `d2065ea`, plus the independent-root fix in this tranche |
| Previous tranche | `ValidationReport-0.4.40.md` |
| Corpus audit | 219.0 s (0.4.44), 214.8 s (0.4.45), 33,698 archives |

## 1. Integration

Both zips are full packages. `Editor/Formats/Model.cs` was excluded each time after
verifying that upstream carries `0x5E7F202C` in the same stride-28 case arm with the same
`Require(g.Stride==28)` and `UVOffset=20`. The local file is unchanged in both commits and
the diff for it is empty.

0.4.44 adds multi-root rigid support, `ModelProjectionAudit` and the empty-region guard.
0.4.45 adds unpacked LMT v67 rotation values to the motion inspection trees, a rotation
regression script and documentation. The editor assembly compiles with zero errors in Unity
against the Unity 6 reference set, and in Unity itself.

## 2. Full-client rigid candidate audit

| Class | 0.4.40 | 0.4.44 / 0.4.45 |
|---|---:|---:|
| Static accepted by `Model` | 17,303 | 17,303 |
| Skinned, rigid candidate validates | 1,364 | **1,386** |
| Skinned, rigid candidate rejected | 3,560 | 3,538 |
| Static parse failures | 116 | 116 |

Multi-root support recovers 22 models, including the requested `om513051`. Rejection reasons
are now mostly framing, quantization-matrix disagreement or residual checks rather than root
count.

`dotnet run --project Tests~/Core -- --rigid-forest env-research-0.4.35.zip` prints
`PASS rigid forest and three negative cases` on 0.4.44 and again on 0.4.45. The fixture is
the original two-root `om513051` payload from the research bundle: two roots, six groups,
1,731 vertices, shared decompression matrix, plus rootless cycle, out-of-range parent and
inconsistent second root rejections.

## 3. om513051 rigid preview

The object is a treasure chest: body and lid are the two original roots.

| Property | Value |
|---|---|
| Skinned renderers | 3 |
| Vertices / triangles | 1,419 / 1,288 |
| Bones | 2 (`bone_001`, `bone_002`) |
| Bone rest transforms | origin; `(0, 0.356, -0.357)` |
| Materials | 3 library materials, 0 fallbacks |
| Bounds | 1.075 x 0.788 x 0.753 |
| Root 1 movement | 713 vertices, 1.0 displacement |
| Root 2 movement | 706 vertices, 1.0 displacement |
| Disjoint | true, 713 + 706 = 1,419 |

The independence test moves each root bone by one unit, re-bakes every skinned renderer and
compares against a baseline captured before any movement. Both roots move their own vertex
set and nothing else, so the lid can articulate independently of the body.

Visual result: correctly oriented, correctly textured wooden chest with iron bands, arched
lid and four feet. No missing surfaces, no stretched skin, no material fallbacks.

The flag is enabled per asset for the test and restored in a `finally` block. It is not
enabled globally and no default was changed.

## 4. st0134 empty regions

Previewing region 5 now fails with an actionable message:

> Selected stage or region declares no render scheduler; choose a populated region or collect source data only.

That replaces the previous `Unsafe resource path:` failure. Region 57, the additional
trailing region that carries the only render model, still imports at 166 of 166 renderers
with a stable reimport.

## 5. DD76 inn geometry projection audit on st0322

`ModelProjectionAudit.Audit` compares each imported mesh against its source MOD group in
mesh-local coordinates, including position error and index remapping.

| Mesh | Vertices | Geometry | Max position error | Material |
|---|---:|---|---:|---|
| `mesh_0016` | 165 | match | 0 | `material_181dea8f`, Standard, opaque |
| `mesh_0040` | 1,432 | match | 0 | `material_9f2e1fc9`, Standard, opaque |
| `mesh_0091` | 474 | match | 0 | `material_08fcc641`, Standard, opaque |

World bounds are building scale: `mesh_0040` spans 16.8 x 5.4 x 25.6 units, `mesh_0091`
18.7 x 9.4 x 25.8. All three are enabled, on layer 0, and not force-off. The reported
`active=False` is `activeInHierarchy` on a prefab asset and is an artefact, not a hidden
state.

Rendering only these three meshes shows an L-shaped exterior wall run with window and door
openings, plus a separate plate. They are the inn's wall panelling and they project and
render correctly in the full capture as well.

**Retraction.** The earlier reading that the inn lacks its walls and that GPL must supply
them was wrong. The MOD carries wall geometry and it renders. Three of 105 groups carry
panelling (2,071 vertices), and the remaining open timber structure is genuine model content,
not a projection failure. GPL v70 remains undecoded, but it is no longer evidence for missing
walls and should not be cited as the cause.

## 6. 0.4.45 LMT rotation values

Corpus counts are unchanged from 0.4.44: MOD 17,303 ok, SJA 36/36, EFL 28,512 of 29,559,
EPV 1,652 of 2,901, EFS 113/113, STI 1,110 of 1,113.

The rotation regressions (`check_rotation_values.py`, `check_packed_rotation.py`) require
`ddon-*.zip` probe archives. None exist on this machine, so neither was run. Coverage of the
rotation change is limited to compilation and the unchanged corpus results.

## 7. Regression

| Stage | 0.4.40 | 0.4.44 | 0.4.45 |
|---|---|---|---|
| st0100 region 05 | 79/79, 235/242, 5,300 trees, 767 grass | identical | identical |
| st0322 | 105/107, 95/100 | identical | identical |

Remaps survive reimport, UV orientation unchanged, reimport stable.

## 8. Deliverables

- `Validation~/Results-0.4.44/`, `Validation~/Results-0.4.45/`: audit JSONL, summary, failures.
- `Validation~/Results/st0322-projection-audit.txt`: full per-mesh projection report.
- `Validation~/Results/st0322-region5-iso-*.png`: isolated wall capture.
- `Validation~/Results/om513051-rigid-rigid.json` and its renders.
- Handover bundle unchanged: `C:\Users\Arukas\Downloads\env-research-0.4.35.zip`.

Reproduce:

```powershell
dotnet build Validation~/Harness/Validation.csproj -c Release
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out Validation~/Results-0.4.45
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0322 -Render -ProjectionAudit -Isolate "mesh_0091,mesh_0016,mesh_0040"
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages "" -Render -RigidAsset "Assets/DDON/nativePC/rom/obj/om/om513050/model/om513051.mtmod"
dotnet run --project Tests~/Core -- --rigid-forest C:\Users\Arukas\Downloads\env-research-0.4.35.zip
```

## 9. Limits

- Rigid validation covers rest pose, materials and rigid root articulation, not LMT playback.
- Projection audit checks geometry and material binding, not shader parity with the game.
- LMT rotation values could not be tested against probes.
- `activeInHierarchy` is meaningless on prefab assets, so activity claims must come from the
  batch `ActiveInPrefab` walk, not from the projection audit line.
