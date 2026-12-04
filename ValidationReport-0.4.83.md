# UnityMT 0.4.83 validation

Shader render states in the MFX source graph.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.83 |
| Compile | 0 errors |
| Model.cs | excluded, `0x5E7F202C` equivalence re-checked |
| MFX fixture | `nativePC\usershader\DDOShaderPackage.mfx` |

## 1. Integration

Cumulative 0.4.82 to 0.4.83. Changes are confined to `ShaderPackageSourceGraph`, `MfxImporter`,
the shader package check and the probe helper. Facade and compatibility fixes re-applied.

## 2. Checks on the real shader package

| Check | Result |
|---|---|
| C# `--shader-package` | `PASS MFX source graph, exact binding, member shape, serialization and malformed inputs` |
| Python `check_shader_render_states.py` | `PASS state framing` |
| Python `check_shader_constant_buffers.py` | PASS, unchanged: 202 buffers, 838 members, 606 guards |

Render-state framing counts:

| State kind | Count |
|---|---:|
| Type 3 | 56 |
| Sampler extras | 120 |
| Type 4 | 138 |
| Type 5 | 40 |
| Type 6 | 21 |
| Type 10 | 1 |

Named blend, mask, depth and bias comparisons also pass, so the states are not just counted but
cross-checked by name.

## 3. Source graph regressions

| Check | Result |
|---|---|
| `--model-source-graph` | PASS |
| `--material-source-graph` | PASS |

## 4. Stage regression

st0322 is identical to 0.4.80 through 0.4.82:

| Metric | Value |
|---|---|
| Renderers | 107, 105 populated |
| Vertices | 54,148 |
| Skinned props | 5, 5,839 vertices |
| Fallback materials | 0 |
| Reimport | stable |

## 5. Limits

- Render-state parsing is structural. No shader is executed and no rendering parity is claimed.
- One type 10 state exists in the package. It is framed but its semantics are not interpreted.
- Constant-buffer member shapes remain structural, with 22 opaque members counted only.

## 6. Reproduce

```powershell
dotnet build Validation~/EditorCompileCheck/EditorCompileCheck.csproj
dotnet run --project Tests~/Core -- --shader-package "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
python -B Tests~/Reference/check_shader_render_states.py "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0322 -Region 5 -AnimatedProps
```
