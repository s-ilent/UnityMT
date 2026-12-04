# UnityMT 0.4.57 validation

Cumulative 0.4.55 to 0.4.57: finite particle authoring schedule (DD90, v0.4.56) and authored
particle render-source closure (DD91, v0.4.57).

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.57 |
| Compile | 0 errors, editor assembly and in Unity |
| Model.cs | excluded, `0x5E7F202C` equivalence re-checked |
| Fixture | `env-research-0.4.35.zip`, original `om520170` EFL |

## 1. Checks

| Check | Result |
|---|---|
| `--particle-entry-preview` | `PASS 9 entries, 3 malformed sources` |
| `--rigid-motion` | PASS, 11 clips, 275 keys, translation and mismatch cases |
| `--rigid-forest` | PASS, three negative cases |
| `--effect-render-sources` | not runnable here, asserts upstream corpus totals |

## 2. Finite schedule source words

Measured in Unity through the preview reader on the original EFL:

| Field | Observed |
|---|---|
| Entries | 9 |
| LoopNum base | 1 for entries 0-4, 0 for entries 5-8 |
| Interval base | 0 for 0-4, 10 for 5-8 |
| Interval range | 0 for 0-4, 10, 10, 0, 0 for 5-8 |
| SetFrame range | 0 in all nine |
| LoopNum range | 0 in all nine |
| Lifetime phase ranges | 0 in all nine |
| Timing bounds eligible | 4, identical to nominal |

Bounds equal nominal because every range is zero, which is exactly what DD90 describes for
this sample. Per entry at 30 fps: delay 0.0333 s, lifetime 1.0 s for entries 5 and 6, 0.5333 s
for entries 7 and 8.

This confirms the editor exposes minimum and maximum values from the base plus range words, and
that the four unheld entries are the only eligible ones. The words are observed source values,
not a measured playback schedule.

## 3. Render-source closure on a stage

st0330 with the experimental assembly option:

| Metric | Value |
|---|---|
| Rendered placements | 93 of 96 |
| Object effect providers | 17 |
| Effect-list references retained | 18 of 18 |
| **Local render references retained** | **136 of 248** |
| Rigid model assets | 3 |
| Motion assets | 2 with 11 clips |
| Validated primary models | 43 |

The new closure resolves 136 of 248 authored render references inside the object archive. The
remaining 112 refer to resources outside it, which the release notes anticipate: a complete
reconstruction needs the shared effect texture and model archives. Nothing is substituted.

All previous stage figures are unchanged: 12 skinned renderers, 8,953 skinned vertices, zero
fallback materials, stable reimport, 98 of 100 renderers with a partial-preview warning.

## 4. Effect dependency chain

ResolveRenderSources walks the EFL list resource to the render references, and PropBundleTools
retains the matched resources as sources. This produces the same source-only behaviour as
0.4.53, now with the render layer counted. No resource is placed, instantiated or rendered by
this step.

Ambiguity handling is unchanged: duplicated providers or lists resolve to zero matches with a
note rather than guessing.

## 5. Not run

`--effect-render-sources` and `--object-effects` assert fixed corpus totals (references,
matched counts, negatives) against the upstream probe archive set. Those archives are not
present, so both abort on a fixture assertion. The equivalent local measurement is the stage
line above and the earlier 690 effect-bearing OMPP records from the 0.4.53 audit.

## 6. Limits

- The 112 unresolved render references are attributed to missing shared archives, not proven
  individually.
- Bound arithmetic is verified against one sample with all-zero ranges; a sample with non-zero
  lifetime ranges would exercise the maximum more meaningfully.
- The finite burst schedule in the editor preview was not exercised interactively. Defaults are
  one burst and a 3600-second cap, nonlooping.
- Source import defaults, materials and UVs are unchanged.

## 7. Reproduce

```powershell
dotnet run --project Tests~/Core -- --particle-entry-preview C:\Users\Arukas\Downloads\env-research-0.4.35.zip
dotnet run --project Tests~/Core -- --rigid-motion Validation~/probes
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages "" -ParticleAssets "<path to l_om520170_00.mtefl>"
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0330 -Region 5 -AnimatedProps
```
