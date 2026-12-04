# UnityMT 0.4.82 validation

Shader package constant buffers, MRL shader binding and the MFX importer.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.82 |
| Compile | 0 errors |
| Model.cs | excluded, `0x5E7F202C` equivalence re-checked |
| MFX fixture | `nativePC\usershader\DDOShaderPackage.mfx`, 1,315,517 bytes |

## 1. Integration

Cumulative 0.4.81 to 0.4.82. Changes are confined to `ShaderPackageSourceGraph`, `MfxImporter`,
`MrlImporter`, the material graph and the shader package check. Batch facade and TreeViewCompat
re-applied.

This also closes the gap from the previous tranche: the MFX file exists at
`nativePC\usershader\DDOShaderPackage.mfx`. The earlier recursive search for `*.mfx` returned
nothing, which was wrong.

## 2. Shader package checks on the real file

| Check | Result |
|---|---|
| C# `--shader-package` | `PASS MFX source graph, exact binding, member shape, serialization and malformed inputs` |
| Python `check_shader_constant_buffers.py` | `PASS complete constant-buffer framing` |

Python totals:

| Metric | Value |
|---|---:|
| Constant buffers | 202 |
| Default words | 6,948 |
| Members | 838 |
| Shaped members | 816 |
| Shaped words | 5,175 |
| Opaque members | 22 |
| Opaque words | 1,244 |
| Invalid boundary cases rejected | 606 |

So the earlier "not runnable" note is resolved. The complete shader package parses, every
member is either shaped or explicitly opaque, and 606 malformed boundary cases are rejected.

## 3. Other checks

| Check | Result |
|---|---|
| `--model-source-graph` | PASS |
| `--material-source-graph` | PASS |
| `--particle-entry-preview` | PASS, 9 entries, 3 malformed sources |

## 4. Stage regression

st0322 is identical to 0.4.80 and 0.4.81:

| Metric | Value |
|---|---|
| Renderers | 107, 105 populated |
| Vertices | 54,148 |
| Skinned props | 5, 5,839 vertices |
| Fallback materials | 0 |
| Reimport | stable |
| Props | 97 of 100 placements, 2 rigid model assets, 2 motion assets with 11 clips |
| Effects | 15 providers, 16 of 16 effect lists, 132 of 244 local render references |

The renderer, vertex and skinned figures are unchanged, so the shader-package work does not
disturb projection.

## 5. Limits

- The MFX audit is structural: constant-buffer framing and member shapes, not shader execution
  or rendering parity.
- The 22 opaque members are counted, not interpreted.
- MRL binding to shader objects is covered by the material source-graph suite, not by a visual
  material comparison.

## 6. Reproduce

```powershell
dotnet build Validation~/EditorCompileCheck/EditorCompileCheck.csproj
dotnet run --project Tests~/Core -- --shader-package "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
python -B Tests~/Reference/check_shader_constant_buffers.py "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0322 -Region 5 -AnimatedProps
```
