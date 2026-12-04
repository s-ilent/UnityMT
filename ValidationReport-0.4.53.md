# UnityMT 0.4.53 validation

Cumulative 0.4.48 to 0.4.53. Covers DD83 to DD87: corrected LMT vector quantisation and keyed
local translation, authored OMPP resource references, particle intensity and scale keyframes,
EFL auxiliary particle payloads, and authored object effect source closure.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.53 |
| Integration | `7ce4437` |
| Preceding tranche | `ValidationReport-0.4.47.md` |
| Compile | 0 errors, editor assembly and in Unity |
| Corpus audit | 225.1 s, 33,698 archives, 441,051 resources |

## 1. Integration

Full package applied cumulatively. `Editor/Formats/Model.cs` excluded again after confirming
upstream still carries `0x5E7F202C` in the same stride-28 arm with identical stride assertion
and UV offset 20. Batch facade and TreeViewCompat re-applied.

## 2. Regressions

| Check | Result |
|---|---|
| Rigid motion | `PASS 11 clips, 6 keyed tracks, 275 keys, 6 rejected mutations; four synthetic translation cases and four mismatched references` |
| Rigid forest | `PASS rigid forest and three negative cases` |
| Compile | 0 errors |

The new translation cases are synthetic: a constant-translation fixture is edited into an
otherwise original clip, then the preview is checked. They test the keyed local translation
math without claiming the sampled prop originally translates.

## 3. Corpus

Acceptance is unchanged from 0.4.48 for every format.

| Format | Total | ok | unsupported | fail |
|---|---:|---:|---:|---:|
| MOD | 22,343 | 17,303 | 4,924 | 116 |
| SJA | 36 | 36 | 0 | 0 |
| STI | 1,113 | 1,110 | 0 | 3 |
| MRL | 22,437 | 22,320 | 0 | 117 |
| TEX | 74,090 | 74,078 | 12 | 0 |
| OMPP | 2,639 | 2,639 | 0 | 0 |
| EFL | 29,559 | 28,512 | 1,047 | 0 |
| EFS | 113 | 113 | 0 | 0 |
| EPV | 2,901 | 1,652 | 1,249 | 0 |

New authored-reference measurement across the 2,639 OMPP records:

| Metric | Count |
|---|---:|
| Records with an effect provider reference | 690 |
| Records with a motion list reference | 157 |
| Records with zero non-null references | 36 |

Authored reference count distribution (0 through 10): 36, 718, 433, 851, 222, 104, 87, 91, 71,
23, 3. The modal object authors three references.

EFL and EPV acceptance did not change, so the particle keyframe and auxiliary payload work is
inspection-level rather than widening the accepted envelope.

## 4. Generated clips

Sampled from the stored curves after integration:

| Object | Clips | Animated | Length | Endpoint |
|---|---:|---:|---:|---:|
| om510280 | 7 | 4 | 2.0 s | 90.0° |
| om522121 | 4 | 2 | 1.0 s | 60.0° |

Angles are unchanged from 0.4.48, so the corrected vector quantisation does not disturb the
existing rotations. Neither object's clips carry `m_LocalPosition` curves: their authored
translation is constant, which is exactly the case the synthetic regression covers.

## 5. Object effect closure on a stage

st0330 with the experimental assembly option enabled reports:

| Metric | Value |
|---|---|
| Rendered placements | 93 of 96 |
| Mapped | 93 |
| Layouts attached | 8 of 8 |
| Rigid model assets | 3 |
| Motion assets | 2 (11 clips) |
| Object effect providers | 17 |
| Effect-list references retained | 18 of 18, source only |
| Validated primary models | 43 |

Rigid props stay at 12 rendered skinned renderers, 8,953 vertices and zero fallback materials.
The stage reports a partial preview, consistent with its 98 of 100 renderers.

Effect resources are imported as source assets (for example `l_om513112_00.mtefl`) and retained
against their authored provider. They are not placed or rendered, which matches "source only".

## 6. Motion selection

Prop assembly now uses the authored OMPP path and type pair before considering compatibility.
om510280 and om522121 still resolve to 7 and 4 clips, so the stricter selection preserves the
previous result for these objects. The earlier ambiguity rule still holds: two compatible local
LMT resources select none.

## 7. Visual results

st0330 renders the same building and props as in 0.4.48, with no material regressions and
stable reimport. No new visible effect was expected or observed, because effect resources are
retained as sources rather than projected.

## 8. Limits

- Translation preview is validated by synthetic fixtures, not by an original clip that
  translates. No sampled object in the fixture set has keyed local translation.
- Effect closure is measured at stage level for one stage. The corpus-wide resolution rate of
  the 690 effect providers was not computed.
- Particle keyframe and auxiliary payload changes are inspection-only and were not exercised
  against a visual result.
- EFL 1,047 and EPV 1,249 envelope rejections remain as reported in the 0.4.40 tranche.

## 9. Reproduce

```powershell
dotnet run --project Tests~/Core -- --rigid-motion Validation~/probes
dotnet run --project Tests~/Core -- --rigid-forest C:\Users\Arukas\Downloads\env-research-0.4.35.zip
Validation~/Harness/bin/Release/net8.0/UnityMT.Validation.exe audit --root "<install>" --section all --out Validation~/Results-0.4.53
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st0330 -Region 5 -AnimatedProps
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages "" -Render -MotionTest "Assets/DDON/.../om510280.mtmod::obj/om/om510280/motion/om510280"
```
