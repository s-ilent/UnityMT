# UnityMT 0.4.55 validation

Cumulative 0.4.53 to 0.4.55: bounded native particle entry authoring preview (DD88, v0.4.54)
and explicit nominal particle timing (DD89, v0.4.55).

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.55 |
| Compile | 0 errors, editor assembly and in Unity |
| Model.cs | excluded, `0x5E7F202C` equivalence re-checked |
| Fixture | `env-research-0.4.35.zip`, original `om520170` OMPP and EFL |

## 1. Provided checks

| Check | Result |
|---|---|
| C# `--particle-entry-preview` | `PASS particle entry preview: 9 entries, 3 malformed sources` |
| Python `check_particle_entry_preview.py` | `PASS om520170 model-less OMPP, 9 EFL entries (7 texture, 2 model), 5 hold flags, 3 malformed cases` |
| Python `check_particle_nominal_timing.py` | `PASS 9 original entries: 4 nominal one-shot timings, 5 held excluded, 9 guard cases` |

The EFL SHA256 matches the documented value
`8e19471b67d09025050885e26998ba6120897ec717925d6f7a838e5f562a7d36`, so the fixture is the
exact source the release was authored against.

## 2. Entries measured inside Unity

`ParticlePreviewEntry.Read` run against the original EFL inside the editor:

| Index | Type | Generator | Joint | SetFrame | LifeFlags | Nominal | Delay | Lifetime | Resource |
|---:|---:|---:|---:|---:|---:|---|---:|---:|---|
| 0 | 0 | 1 | 0 | 1 | 1 | no | - | - | t_cm00_00_BM |
| 1 | 1 | 1 | 1 | 1 | 1 | no | - | - | t_cm00_00_BM |
| 2 | 1 | 1 | 1 | 1 | 1 | no | - | - | t_cm00_00_BM |
| 3 | 1 | 1 | 1 | 1 | 1 | no | - | - | t_cm00_00_BM |
| 4 | 0 | 1 | 0 | 1 | 1 | no | - | - | t_cm00_00_BM |
| 5 | 5 | 2 | 2 | 1 | 0 | yes | 0.0333 s | 1.0000 s | m_cm09_01_03 |
| 6 | 5 | 2 | 0 | 1 | 0 | yes | 0.0333 s | 1.0000 s | m_cm09_01_03 |
| 7 | 0 | 2 | 3 | 1 | 0 | yes | 0.0333 s | 0.5333 s | t_cm00_00_BM |
| 8 | 0 | 2 | 3 | 1 | 0 | yes | 0.0333 s | 0.5333 s | t_cm00_00_BM |

Counts match the release notes exactly: 9 entries, 7 texture and 2 model, five held entries
excluded from the timing shortcut, four eligible. Delay is one frame at 30 fps (0.0333 s);
lifetimes are 30 frames (1.0 s) and 16 frames (0.5333 s), matching the documented phase sums.

The two resource paths present are `effect/tex/cm/t_cm00_00_BM` and
`effect/mod/cm/m_cm09_01/m_cm09_01_03`. The archive header survey note stands: the exact BM
path is absent from the probe archives and must not be substituted with `t_cm00_00` (a
different resource type).

## 3. Regression

| Check | Result |
|---|---|
| `--rigid-motion` | PASS, 11 clips, 275 keys, translation and mismatch cases |
| `--rigid-forest` | PASS, three negative cases |
| st0330 assembly | unchanged: 93/96 placements, 17 effect providers, 18/18 references retained, 3 rigid models, 2 motion assets (11 clips), 12 skinned renderers, stable |

No source import default, automatic projection or placement behaviour changed. The editor tool
creates a scene object only on explicit acknowledgement.

## 4. Not run

`--object-effects` asserts corpus totals (69 unique effect-bearing OMPP records, 15 providers,
16 references, 13 lists, 60 negatives) against the upstream probe corpus. Those archives are not
present here, so the check aborts on a fixture assertion rather than a code defect. The
equivalent measurement is available from this checkout: 690 effect-bearing OMPP records in the
0.4.53 corpus audit, and 17 providers with 18 of 18 resolved references on st0330.

`check_effect_parameters.py` still needs `ddon-*.zip` probes.

## 5. Character of the feature

- Manual, single-entry authoring only. The tool builds one native one-shot ParticleSystem from
  one selected EFL row, at the origin, undoable.
- No source asset is modified and no prop is placed automatically.
- Nominal timing copies base SetFrame and phase sums at a chosen FPS. The 30 fps default is an
  authoring choice, not a verified original rate.
- Ranges, repeated emission, hold and release, phase fades, movement, colour, blend state and
  looping are explicitly not implemented.
- No rendering or placement coverage increase is claimed by the release, and none was measured
  here.

## 6. Limits

- Playback quality and the authored ParticleSystem's runtime appearance were not verified
  interactively. This session validates parsing, field extraction, eligibility decisions and
  the timing arithmetic.
- Time values are nominal source-frame arithmetic, not a measured emitter schedule.
- The mesh-backed entries reference a model path that is absent from the bundle, so a visual
  preview would need the shared effect model resources.

## 7. Reproduce

```powershell
dotnet run --project Tests~/Core -- --particle-entry-preview C:\Users\Arukas\Downloads\env-research-0.4.35.zip
python -B Tests~/Reference/check_particle_entry_preview.py C:\Users\Arukas\Downloads\env-research-0.4.35.zip
python -B Tests~/Reference/check_particle_nominal_timing.py C:\Users\Arukas\Downloads\env-research-0.4.35.zip
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages "" -ParticleAssets "<path to l_om520170_00.mtefl>"
```
