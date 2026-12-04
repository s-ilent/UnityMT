# UnityMT 0.4.47 and 0.4.48 validation

Native motion clip generation and opt-in automatic skeletal prop assembly. Harness, batch
facade and Unity compatibility fixes preserved.

| | |
|---|---|
| Package | `com.silent.unitymt` 0.4.48 |
| Integrations | 0.4.47, 0.4.48 (both exclude `Editor/Formats/Model.cs`, equivalence re-checked) |
| Compile | 0 errors, editor assembly and in Unity |
| Fixtures built locally | `Validation~/probes/ddon-inn-props.zip` from three original object archives |
| Reference check | `dotnet run --project Tests~/Core -- --rigid-motion <probe dir>` |

## 1. LMT resolution and clip counts

`RigidMotionChecks` passes: `PASS 11 clips, 6 keyed tracks, 275 keys, 6 rejected mutations`.
Per object, resolved from the archive-local candidates with no name guessing:

| Object | Model | Clips | Animated | Frame count | Target bone |
|---|---|---:|---:|---:|---|
| om510280 | `obj/om/om510280/model/om510280` | **7** | 4 | 61 | bone_001 |
| om522121 | `obj/om/om522120/model/om522121` | **4** | 2 | 31 | bone_002 |

Both match the expected 7 and 4. Selection is unique-or-nothing: one compatible LMT selects it,
two is ambiguous and selects nothing, none leaves a rest preview.

## 2. Generated clips sampled in Unity

Clips are sub-assets of the MOD asset. Sampling is done by evaluating the stored curves at
`t=0` and `t=length`, not by reading the source LMT again.

| Object | Clip | Length | Endpoint angle | Axis | Binding |
|---|---|---:|---:|---|---|
| om510280 | motion_003 | 2.0 s | 90.0° | Y | `bone_000/bone_001` |
| om510280 | motion_004 | 2.0 s | 90.0° | Y | `bone_000/bone_001` |
| om510280 | motion_005 | 2.0 s | 90.0° | Y | `bone_000/bone_001` |
| om510280 | motion_006 | 2.0 s | 90.0° | Y | `bone_000/bone_001` |
| om522121 | motion_002 | 1.0 s | 60.0° | X | `bone_001/bone_002` |
| om522121 | motion_003 | 1.0 s | 60.0° | X | `bone_001/bone_002` |

Static clips (motion_000 to motion_002 for om510280, motion_000 and motion_001 for om522121)
have zero length and no changing curves.

Quaternion endpoints are exact: `y = ±0.7071, w = 0.7071` for 90°, `x = ±0.5, w = 0.866` for
60°. Values are normalised and sign-continuous along the track. Bindings resolve to the real
bone transforms, so the clips animate the intended pivot.

Pivot behaviour: the animated bone is a child of a translated parent, and only rotation curves
change. The chest lid rotates about its hinge (bone_002 at `(0, 0.356, -0.357)`), which is the
translated pivot working as intended. No translation drift appears on rigid props.

Coordinate conversion: the Y axis carries the 90° turn on the standing prop and the X axis
carries the 60° lid swing, matching each object's own bone frame. Scale and mirror settings are
applied before curve export; no axis swap artifacts were observed.

Explicit overrides and guards:

| Case | Result |
|---|---|
| Explicit motion resource, 60 fps | 7 clips, animated length 1.0 s, still 90.0° |
| Explicit motion pointing at an incompatible LMT | 0 clips, rejection warning |
| Default playback slot `-1` | no playback component, clips only |

## 3. Experimental assembly on stages

Option: **Resolve rigid props and native motion clips (experimental)**. Stage measurements are
renderer instances present and active in the assembled prefab, not placement records.

| Stage | Option off | Option on | Skinned vertices | Clips |
|---|---|---|---|---|
| st3410 | 0 | **163** rendered | 103,433 | 14 |
| st0330 | see caveat | **12** rendered | 8,953 | 11 |
| st3211 | see caveat | **105** rendered | 52,938 | 10 |

Static figures are unchanged by the option: st3410 stays at 1,828 renderers, 1,821 populated,
1,068,203 vertices. st0330 stays at 98 of 100 renderers with 88,971 vertices.

The option adds geometry only. Fallback materials are zero on every measured stage, so the
added props resolve their MRL and textures.

One prop can contribute several renderers (om513051 alone is three), so renderer counts are an
upper bound on placement counts.

## 4. Disabled baseline and persistence

A controlled reset returns every rigid source asset to its default, rebuilds the stage, and
measures with the option off:

| Stage | Flags found true | Reset | After rebuild with option off |
|---|---:|---:|---|
| st3410 | 12 of 88 assets | 12 | **0 skinned props**, static counts unchanged |

So a fresh state with the option disabled produces no rigid props, which is the previous
behaviour. Two caveats matter:

- The option persists per model importer. Merely unticking it after an enabled import leaves
  baked rigid props in place until the stage is rebuilt.
- st0330 and st3211 were already assembled with rigid props before the reset experiment, and
  their skinned counts did not drop after a reset plus forced rebuild. Their off-state numbers
  are therefore not clean baselines, and no delta is claimed for them. Only st3410 gives a
  controlled off/on pair.

## 5. Correction on om513051

The premise that om513051 has no compatible LMT is wrong. Its archive-local motion
`obj/om/om513050/motion/om513051` is compatible and produces **4 clips**: two static poses and
two animated at 60.0° on the lid, exactly like the other hinge props. om513051 populates and
plays natively.

The objects that genuinely populate **without any compatible LMT** (rest preview only) on
st3410 are:

`om507340`, `om507341`, `om510310`, `om510381`, `om510382`, `om513052`, `om523241`, `om523242`

All eight are added as rigid rest previews and render; they simply carry no clip. That is the
behaviour the request asked to verify, and it holds for these objects.

## 6. Overrides, remaps, UVs, reimports

| Check | Result |
|---|---|
| Material remap survival with props enabled | stable after two forced reimports, 98 rendered of 100, 88,971 vertices |
| Reimport stability | stable on every measured stage |
| Skinned fallback materials | 0 |
| UV orientation | unchanged; rigid previews consume source UVs, no flip introduced |
| Explicit motion override | honoured over automatic selection |
| Playback | disabled by default, slot `-1` |

## 7. Visual results

- st0330 with the option on renders the same building as before with 12 additional rigid props
  inside and around it. At whole-building framing they are small; no missing or pink materials.
- om513051 renders as a correctly textured iron-banded chest, upright, with no skin stretching.
- st3410 gains 163 prop renderers with no change to the static environment.

## 8. Unresolved skeletal objects and animation dependencies

- 8 skeletal objects have no compatible archive-local LMT and stay rest-preview only (listed
  above).
- No conflicting motion candidates were observed on st3410 (conflicting archive motion count 0).
- Skeletal models whose rigid candidate fails remain unresolved at stage level; the corpus count
  from the previous tranche is 3,538 rejected skinned MODs, of which 1,386 are candidates.
- Animation playback is not wired into stages; clips exist as assets on prop models and the
  playback component stays unconfigured unless an explicit slot is chosen.

## 9. Deliverables

- `Validation~/probes/ddon-inn-props.zip`: three original object archives used as the motion
  fixture, local only.
- `Validation~/Results/motion-test.json`: clip sampling output.
- `Validation~/Results/st3410-on.log`: prop assembly log with rest-preview and conflict notes.
- `Validation~/Results/case-*.json`: per-case stage reports.
- `Validation~/Tools/summarize_stage.py`: stage summary helper.

Reproduce:

```powershell
dotnet run --project Tests~/Core -- --rigid-motion Validation~/probes
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages "" -Render -MotionTest "Assets/DDON/.../om510280.mtmod::obj/om/om510280/motion/om510280"
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st3410 -AnimatedProps
pwsh -File Validation~/Tools/run-unity-validation.ps1 -Stages st3410 -ResetRigid
```

## 10. Limits

- Placement counts are renderer instances; a prop with multiple renderers is counted per
  renderer.
- Only st3410 has a controlled disabled baseline. st0330 and st3211 retain rigid props because
  the per-asset option persists and their stage assets were built with it enabled.
- Clip verification covers sampled endpoints, bindings, pivots and time conversion, not runtime
  playback quality.
- The stage-level clip count is the number of clip assets on placed prop models, not a count of
  actively playing animators.
