# UnityMT 0.4.101 validation

Cumulative 0.4.95 to 0.4.101: compiled shader packages (SPKG revision 2), shader key research,
texture declarations, state fields and translation, and texture arithmetic.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.101 |
| Compile | 0 errors |
| Model.cs | excluded, `0x5E7F202C` equivalence re-checked |
| MFX fixture | `nativePC\usershader\DDOShaderPackage.mfx` |
| Corpus audit | 330.5 s, 33,698 archives |

## 1. Integration

Six releases. New `CompiledShaderPackage`, `CompiledShaderMetadata`, `CompiledShaderReflection`
and `ShaderKeyResearch`, an `SpkgImporter` for the `spkg` extension, and expansions to
`ShaderPackageSourceGraph`. Facade and compatibility fixes re-applied.

## 2. Corpus

Acceptance is identical to 0.4.95 in every format.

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

## 3. Shader audits

MFX-based audits, all executed against the real package:

| Audit | Result |
|---|---|
| C# `--shader-package` | PASS |
| `check_shader_functions.py` | PASS |
| `check_shader_ast.py` | PASS |
| `check_shader_constant_buffers.py` | PASS |
| `check_shader_render_states.py` | PASS |
| `check_shader_texture_declarations.py` | PASS |
| `check_shader_state_fields.py` | PASS |
| `check_shader_state_translation.py` | PASS |
| `check_shader_texture_arithmetic.py` | PASS |

## 4. Compiled shader package: blocked on a fixture

No `.spkg` file exists anywhere in the client. The only shader artefact on disk is
`DDOShaderPackage.mfx`. The SPKG importer and the new C# check need a compiled package plus the
MFX (`--compiled-shader-package <spkg> <mfx>`), so none of the SPKG-specific work was executed:

- `--compiled-shader-package`
- `check_compiled_shader_package.py`
- `check_compiled_shader_metadata.py`
- `check_shader_key_research.py` and `check_shader_key_crossversion.py`
- `check_shader_archive_ids.py` (expects the 122-archive probe set)

This is the same class as the earlier probe-corpus gaps: the release was authored against a
private corpus that is not present here. It is not evidence of a parser defect.

## 5. Source graph and stage regressions

| Check | Result |
|---|---|
| `--model-source-graph` | PASS |
| `--material-source-graph` | PASS |
| st0322 | 107 renderers, 105 populated, 54,148 vertices, 5 skinned props, zero fallback materials, stable |

The stage run took 518 s, consistent with the importer revisions forcing a wider reimport, and
produced the same figures as 0.4.80 through 0.4.95.

## 6. Limits

- Compiled shader package, shader key research and archive-id work are entirely unvalidated.
  This tranche's headline feature is therefore integration-only.
- The MFX audits remain structural. No shader is compiled or rendered.
- Texture declaration and state audits validate framing, not sampling behaviour.

## 7. Reproduce

```powershell
dotnet build Validation~/EditorCompileCheck/EditorCompileCheck.csproj
dotnet run --project Tests~/Core -- --shader-package "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
python -B Tests~/Reference/check_shader_ast.py "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out Validation~/Results-0.4.101
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0322 -Region 5 -AnimatedProps
```
