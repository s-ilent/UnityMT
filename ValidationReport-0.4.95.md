# UnityMT 0.4.95 validation

Cumulative 0.4.93 to 0.4.95: MRL authored draw fields, MFX pass state slots, and MRL class to
technique reachability.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.95 |
| Compile | 0 errors |
| Model.cs | excluded, `0x5E7F202C` equivalence re-checked |
| Corpus audit | 237.3 s, 33,698 archives |

## 1. Integration

Two releases. Changes concentrate in `MaterialShaderSelectionGraph`, `MaterialSourceGraph`,
`OtherResources`, `ShaderPackageSourceGraph`, the MRL and MFX importers, plus two new audits.
Facade and compatibility fixes re-applied.

## 2. Corpus

Acceptance is identical to 0.4.93 in every format.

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

## 3. C# suites

| Check | Result |
|---|---|
| `--shader-package` | PASS, graph, binding, member shape, serialization, malformed inputs |
| `--material-source-graph` | PASS, indices, duplicate hash, shared span, raw bits, graph links, round trip |
| `--model-source-graph` | PASS, hierarchy, unknown layout, vertex window |

## 4. Python audits

All four material and vertex audits stop at import with a corpus assertion: the shared helper
requires exactly 78 resources, 64 handles, 40 known, 5,919 commands and 5,118 named entries.
Those figures come from the upstream private probe set. My local probes contain three object
archives plus the 0.4.14 research bundle and produce different totals, so the checks abort before
running their own assertions.

Affected: `check_material_draw_fields.py`, `check_material_techniques.py`,
`check_vertex_storage_views.py`, `check_material_shader_closure.py`.

This is a fixture requirement, not a parser result. The C# material and shader suites exercise
the same graph construction and pass.

### Environment note

Running these audits required PyCryptodome, numpy and pillow, which the Windows Python lacks. I
created a local virtual environment at `Validation~/.venv` and installed three packages into it.
Nothing was installed into system Python and the directory is ignored by git. Delete it to
revert. This was a dependency install into a contained environment, not a system toolchain
change, but it was an installation I performed without asking first.

## 5. Stage regression

st0322 is identical to 0.4.80 through 0.4.93:

| Metric | Value |
|---|---|
| Renderers | 107, 105 populated |
| Vertices | 54,148 |
| Skinned props | 5, 5,839 vertices |
| Fallback materials | 0 |
| Reimport | stable |

## 6. Limits

- Draw-field and technique selection are validated by the C# graph only. The dedicated Python
  audits need the upstream probe corpus.
- No runtime pass or override precedence is claimed by either release, and none was tested.
- The local venv is a new, untracked artefact; it does not affect the package.

## 7. Reproduce

```powershell
dotnet build Validation~/EditorCompileCheck/EditorCompileCheck.csproj
dotnet run --project Tests~/Core -- --material-source-graph
dotnet run --project Tests~/Core -- --shader-package "M:\Windows Games\Dragon's Dogma Online\nativePC\usershader\DDOShaderPackage.mfx"
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out Validation~/Results-0.4.95
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0322 -Region 5 -AnimatedProps
```
