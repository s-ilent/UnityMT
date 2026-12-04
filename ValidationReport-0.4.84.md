# UnityMT 0.4.84 validation

Shader function directories and techniques in the MFX source graph.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.84 |
| Compile | 0 errors |
| Model.cs | excluded, `0x5E7F202C` equivalence re-checked |
| MFX fixture | `nativePC\usershader\DDOShaderPackage.mfx` |

## 1. Integration

Cumulative 0.4.83 to 0.4.84. Changes are confined to `ShaderPackageSourceGraph`, `MfxImporter`,
the shader package check and a new function audit. Facade and compatibility fixes re-applied.

## 2. Checks on the real shader package

| Check | Result |
|---|---|
| C# `--shader-package` | PASS, graph, binding, member shape, serialization, malformed inputs |
| Python `check_shader_functions.py` | PASS, function directories and techniques |
| Python `check_shader_render_states.py` | PASS, unchanged framing |
| Python `check_shader_constant_buffers.py` | PASS, 606 boundary guards |

Function audit totals:

| Metric | Value |
|---|---:|
| Functions | 1,815 |
| First descriptors | 1,815 |
| Additional descriptors | 8,931 |
| Function mutations rejected | 10,890 |
| Techniques | 70 |
| Passes | 248 |
| Function links | 519 |
| Extra descriptors | 7 |
| Technique mutations rejected | 357 |

The mutation counts are negative cases: malformed duplicate or out-of-range entries that the
parser must refuse. Render-state framing is unchanged at 56 type-3, 120 sampler extras, 138
type-4, 40 type-5, 21 type-6 and one type-10.

## 3. Source graph regressions

| Check | Result |
|---|---|
| `--model-source-graph` | PASS |
| `--material-source-graph` | PASS |

## 4. Stage regression

st0322 is identical to 0.4.80 through 0.4.83:

| Metric | Value |
|---|---|
| Renderers | 107, 105 populated |
| Vertices | 54,148 |
| Skinned props | 5, 5,839 vertices |
| Fallback materials | 0 |
| Reimport | stable |

## 5. Limits

- Function and technique parsing is structural. No shader executes, no pass renders, and no
  rendering parity is claimed.
- The 70 techniques and 248 passes are counted and framed, not mapped to materials here.
- Function mutation counts come from the audit's synthetic negative cases, not from the package
  itself.

## 6. Reproduce

```powershell
dotnet build Validation~/EditorCompileCheck/EditorCompileCheck.csproj
dotnet run --project Tests~/Core -- --shader-package "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
python -B Tests~/Reference/check_shader_functions.py "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0322 -Region 5 -AnimatedProps
```
