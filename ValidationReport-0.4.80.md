# UnityMT 0.4.80 and 0.4.81 validation

Cumulative 0.4.57 to 0.4.80 (23 releases, DD92 to DD114) and 0.4.81 (MOD vertex attribute
views).

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.81 |
| Compile | 0 errors at 0.4.80 and 0.4.81 |
| Model.cs | excluded both times, `0x5E7F202C` equivalence re-checked |
| Corpus audit | 293.6 s, 33,698 archives, 441,051 resources |

## 1. What changed

0.4.80 adds a source-graph layer across the format surface: MOD, MRL material, geometry,
placement, scheduler, stage definition, vegetation, weather, audio, XFS, and shader packages.
It also adds particle appearance curves, particle atlas preview, particle subclass fields, MRL
shader object handle identities and function selection identities, plus a PC MFX shader
package importer.

0.4.81 adds MOD vertex attribute views to the model source graph.

This is inspection and representation work. Nothing in the corpus acceptance changed.

## 2. Corpus

Every format reports exactly the same totals as 0.4.57.

| Format | Total | ok | unsupported | fail |
|---|---:|---:|---:|---:|
| MOD | 22,343 | 17,303 | 4,924 | 116 |
| MRL | 22,437 | 22,320 | 0 | 117 |
| TEX | 74,090 | 74,078 | 12 | 0 |
| SBC | 8,714 | 8,536 | 0 | 178 |
| SDL | 6,104 | 6,104 | 0 | 0 |
| LOT | 61,659 | 15,693 | 45,966 | 0 |
| SJA | 36 | 36 | 0 | 0 |
| STI | 1,113 | 1,110 | 0 | 3 |
| OMPP | 2,639 | 2,639 | 0 | 0 |
| EFL | 29,559 | 28,512 | 1,047 | 0 |
| EPV | 2,901 | 1,652 | 1,249 | 0 |
| XFS | 10,246 | 9,087 | 183 | 976 |
| WAVE | 190,108 | 190,034 | 74 | 0 |

The graph layer therefore adds depth to inspection without widening or narrowing acceptance.

## 3. Source-graph suites

Self-contained suites, all executed against the integrated package:

| Switch | Result |
|---|---|
| `--model-source-graph` | PASS: invalid hierarchy, unknown layout, round trip, invalid vertex window |
| `--material-source-graph` | PASS: invalid indices, duplicate hash, shared span, raw bits, graph links, round trip |
| `--geometry-source-graph` | PASS: supported and unknown TEX, invalid offsets, truncation, nonfinite SBC vertex |
| `--placement-source-graph` | PASS: invalid ID, nonfinite words, unknown framing, counts, round trips |
| `--scheduler-source-graph` | PASS: multi-key, resource, malformed descriptor, round trip, strict gate |
| `--stage-definition-source-graph` | PASS: invalid cells, partial framing, serialization |
| `--vegetation-source-graph` | PASS: raw words, malformed windows, serialization |
| `--weather-source-graph` | PASS: curves, invalid times, nonfinite words, sky strings, payload bounds, round trip |
| `--audio-source-graph` | PASS: malformed fields, raw bit preservation, round trip |
| `--xfs-source-graph` | PASS: schema, nesting, empty arrays, markers, resource links, unresolved property, round trip |

Ten of eleven suites pass. `--shader-package` requires a specific original shader package file
and asserts 2,904 records; no `.mfx` file is present loose on disk and the harness does not
classify MFX payloads inside archives, so it was not run.

The Python `check_vertex_attribute_views.py` could not run on Windows because it loads
`libcrypto.so` through ctypes. The C# `--model-source-graph` suite covers the same code path and
passes.

## 4. Stage regressions under 0.4.80

| Stage | Renderers | Skinned props | Skinned vertices | Stable |
|---|---|---|---:|---|
| st0100 | 79 / 79 | 3 | 1,419 | yes |
| st0322 | 105 / 107 | 5 | 5,839 | yes |
| st0330 | 98 / 100 | 12 | 8,953 | yes |

st0330 props summary: 93 of 96 placements, 17 effect providers, 18 of 18 effect lists, and
**137 of 248** local render references. That is one more resolved than 0.4.57, and the rest is
unchanged: 3 rigid model assets, 2 motion assets with 11 clips, zero fallback materials.

Under 0.4.81, st0322 reports the identical figures, so the vertex attribute views do not alter
projection.

## 5. Motion and rigid checks

| Check | Result |
|---|---|
| `--rigid-motion` | PASS, 11 clips, 275 keys, translation and mismatch cases |
| `--rigid-forest` | PASS, three negative cases |
| `--particle-entry-preview` | PASS, 9 entries, 3 malformed sources |

## 6. Limits

- No per-feature validation of the 23 releases beyond the self-contained suites and the stage
  regressions. The particle appearance curve, atlas preview, MFX input layout and material
  function-selection work were not exercised against original samples individually.
- MFX presence in the corpus is unmeasured because the harness does not detect MFX.
- The shader package and vertex attribute Python checks need fixtures unavailable here.
- Visual output was not re-reviewed; the stage captures show no count or material regression,
  which is not a visual correctness claim.

## 7. Reproduce

```powershell
dotnet build Validation~/EditorCompileCheck/EditorCompileCheck.csproj
dotnet run --project Tests~/Core -- --model-source-graph
dotnet run --project Tests~/Core -- --material-source-graph
dotnet run --project Tests~/Core -- --weather-source-graph
dotnet run --project Tests~/Core -- --rigid-motion Validation~/probes
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out Validation~/Results-0.4.80
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0100,st0322,st0330 -AnimatedProps -Grass -OutdoorProps -Render
```
