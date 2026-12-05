# UnityMT 0.4.93 validation

Cumulative 0.4.84 to 0.4.93: MFX shader AST, material-shader selection graph, vertex storage
views, and shader input/operand analysis.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.93 |
| Compile | 0 errors |
| Model.cs | excluded, `0x5E7F202C` equivalence re-checked |
| MFX fixture | `nativePC\usershader\DDOShaderPackage.mfx` |
| Corpus audit | 282.6 s, 33,698 archives, 441,051 resources |

## 1. Integration

Nine releases. New `ShaderAstSourceGraph` and `MaterialShaderSelectionGraph`, a substantially
expanded `ShaderPackageSourceGraph`, MOD vertex storage views, and ten new Python audits plus
`MfxAstResearch.md`. Facade and compatibility fixes re-applied.

## 2. Corpus

Acceptance is identical to 0.4.84 in every format.

| Format | ok | unsupported | fail |
|---|---:|---:|---:|
| MOD | 17,303 | 4,924 | 116 |
| MRL | 22,320 | 0 | 117 |
| TEX | 74,078 | 12 | 0 |
| SBC | 8,536 | 0 | 178 |
| LOT | 15,693 | 45,966 | 0 |
| SJA | 36 | 0 | 0 |
| STI | 1,110 | 0 | 3 |
| OMPP | 2,639 | 0 | 0 |
| EFL | 28,512 | 1,047 | 0 |
| EPV | 1,652 | 1,249 | 0 |
| XFS | 9,087 | 183 | 976 |

## 3. Shader audits on the real package

All executed against `DDOShaderPackage.mfx`.

| Audit | Result | Highlights |
|---|---|---|
| C# `--shader-package` | PASS | graph, binding, member shape, serialization, malformed inputs |
| `check_shader_ast.py` | PASS | 22,704 statements, 24,047 local references, 1,815 functions, 488,884 body bytes, 15,691 rejected mutations; packed token fields also pass |
| `check_shader_input_storage.py` | PASS | input storage framing |
| `check_shader_operands.py` | PASS | operand decoding |
| `check_shader_reference_provenance.py` | PASS | reference provenance |
| `check_shader_skinning.py` | PASS | skinning references |
| `check_shader_structure_members.py` | PASS | 247 structures, 1,485 members, 1,364 semantic names, 5,453 member references, 730 rejected malformed structures |
| `check_shader_token_declarations.py` | PASS | token declarations |
| `check_shader_vertex_annotations.py` | PASS | 109 layout correspondences, 762 members, 654 rejected mutations |
| `check_shader_constant_buffers.py` | PASS | 202 buffers, 838 members |
| `check_shader_render_states.py` | PASS | unchanged framing |
| `check_shader_functions.py` | PASS | 1,815 functions, 70 techniques, 248 passes |

Nine vertex layouts remain unmatched by the annotation audit: `IACollisionInput`,
`IASkinVelocytyEdge`, `IAGSDOFFilter`, `IAGrassSPU`, `IAMirage`, `IASimWaterForViewInput`,
`IAAmbientShadow`, `IATriangleF32`, `IATriangleF16`. These are reported by the audit, not
silently dropped.

Two audits could not run: `check_vertex_storage_views.py` and
`check_material_shader_closure.py` import helpers that load `libcrypto.so`, which is absent on
Windows, and the WSL Python lacks numpy. Installing either is a system change outside this
task's scope. The C# `--model-source-graph` and `--material-source-graph` suites exercise the
same integration points and pass.

## 4. Source graph regressions

| Check | Result |
|---|---|
| `--model-source-graph` | PASS |
| `--material-source-graph` | PASS |

## 5. Stage regression

st0322 is identical to 0.4.80 through 0.4.84:

| Metric | Value |
|---|---|
| Renderers | 107, 105 populated |
| Vertices | 54,148 |
| Skinned props | 5, 5,839 vertices |
| Fallback materials | 0 |
| Reimport | stable |

## 6. Limits

- Shader analysis is structural. No shader is compiled, executed or rendered, so no visual
  parity is claimed.
- The rejected-mutation counts are the audits' own negative cases, not properties of the
  package.
- The nine unmatched vertex layouts are listed but not interpreted.
- Vertex storage views and material shader closure are covered only by the C# graph suites
  here, not by their Python audits.

## 7. Reproduce

```powershell
dotnet build Validation~/EditorCompileCheck/EditorCompileCheck.csproj
dotnet run --project Tests~/Core -- --shader-package "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
python -B Tests~/Reference/check_shader_ast.py "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
python -B Tests~/Reference/check_shader_structure_members.py "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out Validation~/Results-0.4.93
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0322 -Region 5 -AnimatedProps
```
