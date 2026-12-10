# Graphlit integration

UnityMT's proposed material backend is [Graphlit](https://github.com/z3y/Graphlit), an
MIT-licensed shader graph package for Built-in and URP. Install Graphlit separately in
an isolated Unity project using this Git URL in Package Manager:

```
https://github.com/z3y/Graphlit.git#c6d709a6a80d6b4e29d3b0eaa43447c586fc6990
```

This is Graphlit 2.7.5 (Unity 2022.3 minimum; Core RP 14.0.10 dependency). UnityMT's
manifest and assembly references are unchanged. The smoke test checks the installed
package version; the Git URL pins the inspected source revision. A local package with
the same version is not proof of that revision.

## Generation smoke test

In an isolated validation project with UnityMT and Graphlit installed, create a dedicated
empty folder under Assets, for example Assets/UnityMTGenerated. Launch Unity with:

```text
-batchmode -projectPath <isolated project> -executeMethod UnityMT.GraphlitProbe.RunBatch
--graphlit-output Assets/UnityMTGenerated/GraphlitProbe.graphlit -quit
```

Supply these arguments on one command line. Use a graphics-enabled editor invocation
for the shader support check; do not use -nographics. Run separately in Built-in and
URP projects. The tool requires a dedicated explicit output path and refuses to replace
different existing content. Do not point it at original resources or user materials.

The tool emits a deterministic three-node Lit graph with two editable float3 properties
(albedo and emission), connected to the corresponding Lit template ports. It imports
the graph through the external importer, checks the public Graphlit reader round-trip,
shader identity, exposed property defaults, nonempty pass list, shader error diagnostics
and support on the active graphics device, and checks that synchronous reimport preserves
the shader local ID and source bytes. A successful run logs a PASS line. Open the graph
in Graphlit to inspect the two connections and edit the properties. The smoke test does
not assert the rendered colors or every variant's compilation. It does not touch an MRL,
translate a material function, or change global rendering settings.

## Integration boundary

The generator uses a small explicit JSON schema matching the inspected version's
SerializableGraph, SerializableNode, NodeConnection and property fields, without
copying Graphlit source or referencing its assembly at compile time. The external
public reader is used through reflection solely for validation. A version/schema change
requires an explicit compatibility check.

The intended translator consumes the existing typed MFX/MRL source representation
and resolves material operations independently of Unity shader property names. Graphlit
provides native Lit and custom lighting targets, editable nodes and custom function
nodes. Share graph assets by operation and state signature, keeping authored values
on materials. Prepare shared graph files outside ScriptedImporter callbacks. The MRL importer
can read prepared shader artifacts and project stable material subassets without
writing files. Preserve source graphs, external remaps and stable asset IDs. No original
rendering parity is implied by successful graph compilation.

## Importing Graphlit materials with a stage

Install the pinned Graphlit package and enable **Graphlit Material Preview** in
the Scene Browser experimental import options. The ordinary Import Prefab action
prepares primary-UV modulated Lit graphs for the actual stage's imported MRL
dependencies, including imported props and trees. The original audited
usershader/DDOShaderPackage.mfx is copied through the no-overwrite resource
extractor into the project source tree. Shared graphs are prepared in
Assets/DDON/Generated/Graphlit. Existing differing graph content is not
overwritten. The importer creates the same material hash subassets, using
exact authored texture bindings and property assignments, without creating
external .mat files or remaps.

Eligible MRLs receive the shader package, graph folder and opt-in setting.
Libraries with a custom default shader, different shader package or different
configured graph folder are skipped. Disable experimentalGraphlitPreview on
an MRL importer to return to its prior preview. Unchecking the stage option
only skips preparation on subsequent imports; it does not silently undo
persistent settings shared by other stages. An explicitly assigned default shader
also takes precedence over Graphlit during subsequent MRL imports.

Ordinary repeated stage imports reuse exact existing graph files only after
checking the imported shader, property contract and Graphlit reader. An
unavailable artifact takes the full generation/validation path; a differing
graph is never overwritten. Already configured MRLs avoid a forced reimport
only when the current published materials pass the same source-plan,
texture, property and identity checks, and no unremapped unsupported entry
still uses a generated surface. The final published-library and stage-slot
checks run in both cases. Explicit Graphlit research probes continue forcing
two imports to test shader identity. Reuse counts are reported separately
from newly configured libraries; this does not establish a measured speedup.

The stage validation configuration accepts `graphlitMaterials: true`, the batch CLI
accepts `--graphlit-materials 1`, and the existing PowerShell wrapper accepts
`-GraphlitMaterials`. All use the same Scene Browser path. The stage report
records the requested option; actual renderer shader counts remain separate. Preparation checks each successfully prepared candidate again
after MRL import: shader identity, persistent material subasset identity,
texture and authored property values, and supported surface state. The stage
report distinguishes preparation failures from projection failures and lists
actual renderer material slots by ownership and projection status. A bounded
inventory logs material path/name, old and new shaders, status and slot
occurrences. The same before/after slot audit runs in the existing stage
preview batch. Slot correspondence is based on hierarchy sibling indices,
renderer component ordinal and material slot, not names; it is not a geometry
or pixel comparison. All renderer slots, including inactive renderers, are
included. No visual improvement is inferred from these counts. The final audit requires
unchanged material identities at corresponding renderer slots and checks
expected shaders against the original slot IDs. Actual non-Graphlit slots
are logged separately, with exact recipe rejection reasons even for libraries
that contained no candidates, bound albedo identity, texture import status,
and recorded albedo/UV selections where available. An absent named binding
is not the same as a missing imported texture.

For the Mysree scenery-water and reported prop material cases, run the
read-only original-resource audit outside Unity:

```text
python Tests~/Reference/check_area_material_selections.py --mfx <original PC MFX> --root <extracted original MRL tree>
```

It identifies the three ma005 water MRL stems and six prop MRL stems,
reports any missing targets, and preserves material hashes, class IDs,
authored draw state, raw commands, exact MFX object/selection identities,
texture-table references and declared pixel roots. Additional relative MRL
paths can be supplied with `--mrl`. It does not establish runtime activation,
texture availability in Unity or visual quality. Keep output private; no
game payloads are written. Missing Graphlit or an
unsupported source revision retains the normal stage projection with a
diagnostic. This is an opt-in primary-UV preview, not automatic layered or
original BRDF parity. The explicit batch/remap generator below remains a
validation and research path.

In a disposable project with a prepared MRL and Graphlit installed, the focused
validation-only entry point `UnityMT.GraphlitProbe.RunImportedFallbackBatch`
accepts `--isolated-validation --mrl-asset <imported MRL asset path>`. Optional
`--fallback-case disabled|missing|missing-file|custom` isolates a transition in a
disposable project. `missing` starts directly from a prepared MRL and selects
an absent folder. `missing-file` requires `--empty-graph-folder <registered empty Assets folder>`
and starts from the same prepared state, testing the separate missing-source-file
case. The default runs disabled, missing-folder and explicit shader transitions.
Each step checks the original source file, .meta and GUID before and after the
settings commit; a lost identity is not repaired. The probe neither creates nor
deletes graph folders. Each step reports its source GUID and success.
A failed restoration is reported separately rather than replacing the first error.
Do not reuse a failed validation project for stage acceptance. The importer avoids
registering a source dependency under an unregistered graph folder and avoids
registering built-in shader pseudo-paths as imported artifacts. Ordinary stage
preparation explicitly reimports the library after generating missing graphs.
The probe checks
stable original and selected material identities and external remaps while
disabling Graphlit, selecting an absent graph folder, assigning the Standard
shader explicitly, and restoring the initial settings in a finally block. It
requires at least one originally Graphlit-projected material. It does not delete
or move graph files, and does not simulate package removal. An interrupted Unity
process can prevent restoration; use only a disposable validation project.

## Expression lowering smoke test

The second batch entry point connects the synthetic MRL/MFX selection graph to the
backend-neutral material operation representation and then to native Graphlit nodes:

```text
-batchmode -projectPath <isolated project> -executeMethod UnityMT.GraphlitProbe.RunExpressionBatch
--graphlit-output Assets/UnityMTGenerated/GraphlitExpressionProbe.graphlit -quit
```

The generated Lit graph connects one explicitly selected float3 expression to emission.
It contains a float3 property, scalar constants, Append nodes and native Multiply, Add,
Subtract and Divide nodes. Scalar constants are used for vector components to avoid the
vector constant node's formatted-vector text path. The scalar JSON round-trip must retain
original bits; GPU precision and arithmetic results still require rendering checks.
The generator supports float1–4 leaves, equal-width or scalar-broadcast arithmetic, and
explicit float2–4 constructors from scalar arguments; the original probe uses float3.
It also rejects unresolved expressions, forward/cyclic operands, nonfinite literals and
unsupported surface ports. Graphlit vector property defaults use formatted vector text;
the basic probe uses two-decimal-exact values, and expression graph defaults are zero.
Authored material assignments are separate numeric values, not shader defaults.
The graph has neutral property defaults and separately retained authored assignments.
Two synthetic source materials with different values must produce identical graph JSON
and distinct property assignments on two temporary materials sharing the shader. Both
probe entry points use the same file/reader/import/identity guards. Open the resulting
graph and inspect arithmetic input order and the emission connection. No retail shader
function, active pass, original BRDF, or complete material translation is claimed.

## Expanded expression probe

```text
-batchmode -projectPath <isolated project> -executeMethod UnityMT.GraphlitProbe.RunExpandedExpressionBatch
--graphlit-output Assets/UnityMTGenerated/GraphlitExpandedExpressionProbe.graphlit -quit
```

The synthetic expression is scalar / (property + float3(a,b,c)). It verifies the
constructor and explicit scalar broadcast via native Append nodes, including the
left scalar in noncommutative division. The existing import, identity and property
gates apply. Unequal non-scalar vector widths, casts, swizzles and arbitrary vector
constructor arguments remain unsupported. No GPU arithmetic parity is claimed.

## Retail expression coverage (read-only)

```powershell
dotnet run --project Tests~/Core -- --material-operation-coverage <PC MFX file> <extracted MRL directory>
```

The native harness reads the specified MFX and recursively inventories extracted MRL
files. The JSON report separates file framing, declared/framed materials, selection
accounting, translated/rejected selection occurrences, distinct selected functions,
expression keys, rejection reasons and token kinds in rejected functions. A function
can translate for one material but not another. Counts are occurrences, not unique
functions unless explicitly labelled; token counts inventory the whole rejected
function and are not counts of first blockers. No source file is modified. The command
requires one matching PC shader package; do not aggregate across package revisions.
The output is a coverage survey, not evidence of native rendering or active passes.

## Direct helper call translation

The operation representation can inline single-return float helpers,
including a one-step original MRL function replacement. Both the original and selected
callee declarations must agree with the supplied arguments and have no additional local
declarations, and the exact selection closure must corroborate the target. The expanded IR retains per-operation
function handles and call records (caller, token offset, original/effective handle,
selection command and operation range). Recursion, ambiguous substitutions and a
bounded total token/depth budget fail closed. The expression key schema includes call
identity; flattened expressions use the same Graphlit arithmetic/property nodes.
The native synthetic regression checks cover default/replaced helper bodies, operand
remapping after expansion, contradictory closure, unresolved replacement and recursion.
The expression key schema is version 3; use a fresh dedicated probe output folder when
retesting after an earlier key schema run, because existing different graph files are never overwritten.
Argument-bearing calls now support a narrow candidate subset: at most 16 exact-shape
float arguments, unflagged original and effective declarations, no additional local
declarations, pure single-return body. Parameter direction bits remain undecoded;
nonzero attributes are rejected rather than interpreted. Parameter reads become IR
references to the original argument operations, with no extra Graphlit node. Unused
arguments are rejected instead of silently discarding their evaluation. Native tests
cover reverse operand order, flagged parameters, shape/order mismatch and unused
arguments. Writable arguments, local-variable assignment and runtime pass selection
are not implemented.

## Mathematical intrinsic probe

The translator recognizes a conservative subset of the recovered FUNCTION_TYPE enum:
abs, ceil, clamp, cos, dot, floor, frac, lerp, max, min, normalize, pow, saturate, sin
and sqrt. These use the pinned Graphlit native HLSL nodes. Only same-width float
arguments are accepted (dot and normalize require vectors); dot returns a scalar.
No implicit intrinsic overload conversion, writable argument, derivative, texture
operation, or numerical equivalence is inferred. Length is deliberately excluded:
the pinned LengthhNode inherits input width, while HLSL length returns a scalar.
The original numeric intrinsic code is retained in the IR and expression key.

```text
-batchmode -projectPath <isolated project> -executeMethod UnityMT.GraphlitProbe.RunIntrinsicExpressionBatch
--graphlit-output Assets/UnityMTGenerated/GraphlitIntrinsicExpressionProbe.graphlit -quit
```

This graph exercises all fifteen native intrinsic nodes and the scalar dot output.
It is a synthetic IR probe; source dispatch and rejection tests run in the native
harness. Compilation and rendering are separate validation gates.

## Texture/sampler binding survey

The coverage command also inventories sampling member-call sites (FT_SAMPLE through
FT_SAMPLE_LEVEL) in the material's candidate selection and technique closure, once per
function per material. A direct texture receiver and direct ordinary sampler argument
are checked against exact package object identity and original material commands. The
binding record retains ordered operand token indices, original texture declaration and
MRL texture-table index/path, sampler record words and authored sampler command value,
and coordinate token identity/declaration shape when available. Unresolved sites remain
in the survey. A missing sampler command does not imply a default sampler, and a named
sampler does not imply a known PC filter/address/LOD mapping. The PC sampler tail and
runtime command application are not established. No texture-sampling nodes are emitted
by the material translator yet. Graphlit's pinned SampleTexture2DNode exposes explicit
texture (1), sampler (8), UV (0), RGBA (3), RGB (2), and channel outputs; LOD and bias
variants expose ports 9 and 10. Its UVNode selects Unity UV0–3, not an original MT
semantic. Mapping original coordinate expressions and sampler behavior remains required.

## Synthetic texture sampling probe

```text
-batchmode -projectPath <isolated project> -executeMethod UnityMT.GraphlitProbe.RunSamplingBatch
--graphlit-output Assets/UnityMTGenerated/GraphlitSamplingProbe.graphlit -quit
```

This 15-node synthetic graph exercises explicit Unity UV1 selection, editable float2
scale/offset, and ordinary, LOD and bias texture sampling, all connected to emission.
The texture input comes from one Texture2D property; the sampler input comes from the
sampler output of a separate Texture2D property. This uses the pinned Graphlit contract:
TexturePropertyNode exposes texture port 0 and sampler port 1, but there is no standalone
sampler-state node in the inspected version. The carrier is a synthetic test mechanism,
not an approved retail representation. The probe assigns two temporary textures with
different filtering/address settings and checks independent assignments, shader property
types, exact serialized edges, deterministic generation and reimport identity. It does
not measure pixel results or prove the GPU uses the carrier state. Do not map MT UV
semantics to UV1 or MT sampler words to this carrier without additional evidence.

## Candidate surface operation audit

The native coverage command additionally walks direct call tokens from each declared
pixel entry (stage index 1), applying exact one-step material selections corroborated
by the technique closure. It does not treat vertex-only dependencies or every object
listed in a material as a pixel call. Each function is visited once per material/pass;
call occurrences are syntactic, not dynamic execution counts. The audit keeps the
original/effective handles, call and statement offsets, immediate operand consumer,
and direct assignment destination structure/member when bounded. It labels exact
original FAlbedoMap, FEmission, FTransparency/FTransparencyAlpha, FBumpNormalMap and
FDiffuse objects as role candidates. These are not automatic Lit port assignments.
The latter is a diffuse-lighting candidate, not a proven base-colour output. No
specular-to-metallic, reflectivity-to-roughness, or opacity inference is made.
Synthetic checks verify pixel-root traversal, immediate assignment identity and
contradictory closure rejection. Use the corpus report's pixelPassStatuses,
surfaceRoleCandidates and surfaceImmediateConsumers to select actual functions for
independent dataflow and surface-output mapping. The report also includes all original/effective
pixel function occurrences and direct assignment destinations, including unclassified
functions, so specular and reflectivity candidates can be discovered without guessing names.
Runtime pass activation, full
assignment/alias analysis, and native shader output remain separate gates.

## Original MATERIAL_CONTEXT access audit

The pixel-stage syntax walk now records explicit member tokens of the exact original
MATERIAL_CONTEXT structure, including original member ordinal, descriptor offset,
declared shape, owning function and receiver token. A receiver is classified only
when it is a direct local with a corroborated structure declaration. Whole-field
writes require a single-root direct assignment; direct return, assignment RHS and
basic arithmetic uses are classified as reads. Unknown argument direction, partial
writes, nested receivers and unrecognized operations remain unclassified. A direct
write from a resolved function call retains original/effective producer handles;
other writes retain the RHS token identity and kind. No field default, aliasing,
last-writer, branch execution or cross-function context identity is inferred.
The coverage report includes contextMemberAccesses, contextMemberFunctions and
contextAssignmentProducers, aggregated per candidate pixel pass. These are syntactic
occurrences, not evaluated surface fields. Native synthetic tests exercise exact
receiver identity, direct assignment, producer substitution evidence and rejection
of ambiguous uses. No native material conversion is enabled by this audit.

## Symbolic context expressions

A single-return expression with one unflagged root MATERIAL_CONTEXT argument can
now translate exact direct scalar/vector float member reads to ContextInput IR
operations. Original and effective signatures, receiver and member declaration
provenance, numeric shape and postfix operand identity must agree. No arrays,
matrices, nested structure reads, context writes or context-object forwarding are
accepted. A ContextInput has no authored/default value and retains the structure
handle, parameter ordinal, member ordinal and descriptor offsets. Its identity
participates in the expression key. Numeric helper inlining continues to work
for already-read field values, but forwarding the structure itself is unsupported.
The Graphlit lowerer explicitly rejects a symbolic input until a producer binding
is supplied. Coverage distinguishes translatedSymbolicContextSelections from
translatedSelectionsWithoutContext; neither is a complete shader or pass mapping.
Synthetic checks cover identity, member shape, malformed operand and mutation
rejection. No retail eligibility or field initialization is inferred.

## Integrated explicit surface conversion

This is the first outside-importer material generation path, not automatic retail
material reconstruction. It combines translated source expressions, symbolic context
binding, native texture sampling, explicit component/UV selection and multiple Lit
outputs into one graph. A caller specifies the mapping and approximation policy.

Inspect an extracted source pair and material index without Unity:

```powershell
dotnet run --project Tests~/Core -- --material-surface-inputs <PC MFX> <PC MRL> <index> > inputs.json
```

The JSON includes source SHA-256s, command indices and exact function handles,
translated expressions, candidate sampling sites, texture indices/paths, draw fields
and pixel/context audit evidence. Do not infer a surface mapping merely from a name.
Create a recipe with the following schema (illustrative identifiers and source hashes,
not a retail material recipe):

```json
{
  "materialIndex": 0,
  "packageSha256": "<exact hash from inputs.json>",
  "materialSha256": "<exact hash from inputs.json>",
  "recipe": {
    "surfaceMode": "Opaque",
    "producers": [
      {"id": 0, "kind": "UV", "uvChannel": 0},
      {"id": 1, "kind": "Sample2D", "samplingFunctionHandle": 1234,
       "samplingTokenIndex": 7, "uvProducer": 0, "levelProducer": -1,
       "samplePort": 3, "samplerPolicy": "TextureAssociatedApproximation"},
      {"id": 2, "kind": "Swizzle", "inputProducer": 1, "swizzle": "xyz"},
      {"id": 3, "kind": "Expression", "commandIndex": 4}
    ],
    "contextBindings": [
      {"consumer": 3, "structureHandle": 5678, "parameterIndex": 0,
       "memberIndex": 5, "producer": 2}
    ],
    "outputs": [{"port": 3, "producer": 3}]
  },
  "textures": [
    {"textureIndex": 0, "sourcePath": "<exact MRL path>",
     "assetPath": "Assets/Imported/Example.tex"}
  ]
}
```

The Expression producer may alternatively specify both signed int32 objectHandle
and selectionHandle from the report, allowing the same mapping to be reused despite
command-order differences. The recipe is tied to the exact MFX/MRL bytes. Context
bindings are explicit per producer instance and member identity; they must be complete,
acyclic and dimension-correct. No unbound inputs or unused producers are accepted.
Constant producers take explicit IEEE float32 words (e.g. 1056964608 for 0.5).
Swizzle producers specify xyzw channels, not a guessed interpretation of packed MFX
subscripts. UV producers explicitly select Unity UV0–3. Sample2D producers refer to an
exact candidate sampling site with a resolved 2D texture and known ordinary sampler
identity; comparison/gradient methods and ambiguous sampler bindings are rejected.
Sample ports: 2 RGB, 3 RGBA, 4 R, 5 G, 6 B, 7 A. Methods 97 and 101 need a scalar
levelProducer (bias or mip level respectively); ordinary 96 requires -1. The UV and
LOD/bias producers are explicit chosen expressions, not automatically inferred from
the sample's original AST. TextureAssociatedApproximation deliberately uses the imported
Unity texture's sampler; no importer settings are changed. Do not claim original state parity.

Lit ports: 3 base color (float3), 4 alpha, 5 cutoff, 6 roughness, 7 metallic,
8 occlusion, 9 emission (float3), 10 tangent-space normal (float3), 14 specular
color (float3). Port 11 is not exposed by the pinned template. No automatic
reflectivity/roughness/metallic mapping is provided. Opaque excludes alpha/cutoff;
Cutout requires both; TransparentAlpha requires alpha and excludes cutoff. These are
explicit modern Lit modes, not original MT state translations. Other Lit inputs use
Graphlit defaults. The Graphlit material-state setup is called for queue, keywords,
blend and depth-write configuration; the explicit conversion uses back-face culling.

Preflight the complete plan in the native harness:

```powershell
dotnet run --project Tests~/Core -- --material-surface-plan <PC MFX> <PC MRL> <recipe.json> > plan.json
```

This validates expression composition, texture assignment identities and the
assignment-independent graph key. It does not resolve Unity asset paths or compile HLSL.
Generate in a graphics-enabled isolated Unity project with the pinned Graphlit installed,
existing imported textures and an existing dedicated Assets output folder:

```text
-executeMethod UnityMT.GraphlitProbe.RunSurfaceBatch
--mfx <PC MFX> --mrl <PC MRL> --surface-recipe <recipe.json>
--graphlit-folder Assets/UnityMTGenerated --material-output Assets/UnityMTGenerated/Example.mat
```

The shader asset is Surface_<key>.graphlit. Material values and texture assignments
are kept separate from graph identity; same graph key and identical generated bytes
reuse a shader. Output paths are guarded; differing graph bytes or existing materials
with differing managed values/state are refused, never overwritten. Other existing
material settings are not modified. The explicit tool does not write from importers,
modify source/texture assets or change global settings. A failure after graph creation
can leave the graph as a usable/reviewable artifact; there is no multi-asset transaction.

### Consolidated validation checkpoint

```powershell
dotnet run --project Tests~/Core -- --material-source-graph
dotnet run --project Tests~/Core -- --material-operation-coverage <PC MFX> <extracted MRL root>
```

```text
-executeMethod UnityMT.GraphlitProbe.RunSurfaceIntegrationBatch
--graphlit-folder Assets/UnityMTGenerated --surface-test-texture Assets/TestTexture.png
```

The integration gate uses one existing persistent Texture2D, generates three shared
shaders (Opaque/Cutout/TransparentAlpha) and six separate material assets, and verifies
context composition, sample reuse, channel selection, property assignments, state,
serialized graph identity and repeat generation. This replaces the need to run
individual smoke probes as the main milestone gate; retain them for targeted debugging.
Test in URP and Built-in, run twice with the same folder, then run one actual source
recipe and visually inspect the mesh/material. No pixel-equivalence or full original
lighting claims are made. Automatic recipe extraction, local assignments/control flow,
context-object forwarding, packed swizzle decoding, exact PC sampler behavior and
original lighting remain outstanding.

### Expanded numeric translator

The integrated checkpoint also adds eleven recovered intrinsic identities (acos, asin,
atan, atan2, cross, distance, fmod, round, smoothstep, step, tan), bringing the native
node subset to 26. Exact-width floating-point overloads only; cross requires float3,
distance returns a scalar. Explicit constructors can concatenate scalar/vector
arguments whose total component count exactly equals the declared width. The lowerer
uses explicit Graphlit swizzles to extract the vector components for Append. This does
not establish the semantics of original packed SQT_SUBSCRIPT indices. The original
15-node intrinsic probe remains a targeted regression; the native checks include the
additional dispatch rules and vector concatenation.

## Automatic primary-UV preview and MRL library integration

The explicit PrimaryUVTexturePreview policy can now select recipes without manually
writing JSON per material. It requires a supported authored opaque or greater-than
alpha-test state, a unique candidate pixel-stage call of FAlbedoMap, a bound ordinary
2D tAlbedoMap sample in its effective function, and an exact FUVAlbedoMap -> FUVPrimary
replacement corroborated by the closure. If tNormalMap is bound, a corresponding
FBumpNormalMap sample and FUVNormalMap -> FUVPrimary replacement are required; it is
not silently omitted. Direct authored emission is included only when its exact
translated property return is also a candidate pixel call. All other shader work is
outside the preview: albedo is raw sampled RGB, cutout uses sampled A and the authored
reference, and other Lit inputs use defaults. The policy does not evaluate original
albedo modulation, transparency, normal intensity, layering, BRDF or active pass.
The UV channel is an explicit caller choice, not an inferred engine semantic.
Sampler behavior uses the imported texture-associated approximation.

NormalAG is a native-node preview unpack of the observed DXT5nm-compatible _NM
encoding (xy = AG*2-1; positive z = sqrt(1-saturate(dot(xy,xy)))). Generation requires
an original imported _NM TEX with supported 2D BC3 format (0x18/0x1f) and linear DXT5
Unity texture. No texture mutation, original normal-strength inference or handedness
correction is performed. Render validation must inspect normal orientation.

The native coverage survey reports autoPreviewStatuses, autoPreviewPlanCandidatesUV0
and autoPreviewDistinctGraphKeys. These are candidate recipe counts at a hypothetical
explicit UV0 selection, not successful Unity imports or original shader parity. TEX
format and persistent texture existence are checked only at generation.

Generate all eligible previews from one already imported MRL library:

```text
-executeMethod UnityMT.GraphlitProbe.RunLibraryPreviewBatch
--mfx <PC MFX> --mrl-asset Assets/DDON/nativePC/rom/<resource>.mrl
--graphlit-folder Assets/UnityMTGenerated --preview-policy PrimaryUVTexturePreview
--preview-uv 0
````

Use an existing dedicated Assets folder and explicitly choose the channel matching
the model's reconstructed primary coordinates. This creates native materials and
shared Graphlit assets but does not change importer settings by default. The optional
--apply-remaps switch adds external material remaps by original material hash after
generation, using the existing MRL importer mechanism. Existing remaps are always
skipped; original subasset IDs and fallback materials remain intact. The tool checks
strict MRL framing, unique hashes, imported library identity and texture resource
paths, caches validated shader keys per library, refuses differing output assets, and
checks the library references after synchronous reimport. If remap verification fails,
it attempts to remove the additions and reimport again. No global settings, original
source files, texture settings or user-owned external materials are modified.
Unsupported records remain on their old preview; generation errors are logged and
successful generated outputs retained. This is not a multi-asset transaction. To
revert, remove the explicitly added remaps from the MRL importer and reimport.
Validate on a named imported MOD/stage by checking renderer material references,
normal direction, cutout coverage and actual rendered appearance; no visual result
is claimed by the automated generation check alone.

Inspect one automatic recipe without Unity:

```powershell
dotnet run --project Tests~/Core -- --material-auto-preview <PC MFX> <PC MRL> <index> <UV-channel>
```

The JSON includes eligibility, reason, recipe request and composed plan. Texture
asset paths are intentionally unset in the request; supply the actual imported paths
before using the explicit recipe generator. Exit 2 means the policy is ineligible.

To process every imported MRL dependency of an already imported stage asset, replace
RunLibraryPreviewBatch and --mrl-asset with:

```text
-executeMethod UnityMT.GraphlitProbe.RunStagePreviewBatch
--mfx <PC MFX> --stage-asset <imported stage asset under Assets/>
--graphlit-folder Assets/UnityMTGenerated --preview-policy PrimaryUVTexturePreview
--preview-uv 0
```

The stage action uses Unity's existing dependency graph; it never scans guessed
resource names or opens/saves a scene. Add --apply-remaps only when explicitly
intending to replace generated fallbacks for eligible library entries. Reported
post-action dependency counts and prefab renderer material slots are diagnostic,
not an assertion of rendered parity. No stage file or prefab override is edited.

## Straight-line shader bodies

The bounded expression translator accepts a flat block of float scalar/vector
local declarations (with or without an initializer), direct local assignments and arithmetic compound assignments, ending
in one return. LocalRead/LocalWrite alias nodes retain original declaration and statement
identity, and lower to earlier graph outputs. Parameter writes, partial writes, unknown
flags, reads of uninitialized locals, unsupported control flow and disconnected operations remain
rejected. No branch or loop is linearized. The shared token and operation limits remain
in force. This is a candidate pure numeric translation, not an interpreter for arbitrary
shader side effects. Corpus coverage must establish the gain.

Numeric root arguments with exact unflagged float signatures now become ArgumentInput
leaves, preserving parameter ordinal and declaration offset. Recipes can bind them
with `argumentBindings: [{"consumer":1,"parameterIndex":0,"producer":0}]` to an
explicit producer of the same width (for example a UV node). Composition validates
complete, acyclic, used bindings and aliases the bound values. The lowerer refuses
unbound numeric arguments. The coverage survey distinguishes symbolic argument and
straight-line local selections from input-free expressions. No automatic mapping of
original numeric arguments to Unity semantics is made.

The corpus report also includes selectedFunctionProfiles and selectedFunctionOutcomes
for prioritizing actual distinct functions rather than treating repeated material
selection occurrences as independent bodies. Return declaration rejection is now
separate from body framing, unsupported control flow and assignment failures.

## Original-lighting equation primitives and controlled direct preview

The PC MFX rendering equation audit in the research repository
(native/ddon-season2/serialization-v0.1/RENDER-SHADER-EQUATIONS-AUDIT-20.md,
commit b944c87) establishes the numerical forms of distance/angle attenuation,
half-Lambert diffuse and exponent specular, five distance fog variants, tone curves
and logarithmic light accumulation. LegacyLightingEquations exposes these scalar
primitives separately from the modern material path. No assumed runtime pass,
light conversion, exposure or default parameter value is attached to them.

An explicit surface recipe can set lightingModel to LegacyDirectPreview (omitted
or ModernLit keeps the existing Lit path and keys). This uses a native Graphlit
CustomFunctionNode connected to an Unlit target, avoiding a second BRDF. It accepts
explicit output producers: 3 albedo float3, 9 emission float3, 10 tangent-space normal
float3, 14 specular color float3, 100 shininess float, 101 half-Lambert blend float,
102 ambient float3, 103 world-space direction toward a controlled light float3,
104 light RGB float3. All nine are mandatory. Alpha/cutoff ports 4/5 retain the existing
mode requirements. Geometry normal/tangent/bitangent and view direction use Graphlit
world-space bindings; the caller supplies valid normalized lighting inputs and
nondegenerate half vector. The recovered diffuse and specular weights feed an
explicit direct RGB sum. That composition, dot clamp for numerical robustness and
normalization are preview choices, not original FLighting or forward gate behavior.
No Unity light enumeration, shadows, actual MT light accumulation, ambient SH,
reflection, fog, tone mapping, layer gating or half-Lambert flag mapping is enabled.
Use a controlled comparison recipe; do not automatically apply it to retail stages.
The other equation primitives are numerical reference functions for subsequent
lighting/post-process implementation, not automatically applied rendering effects.

Run the existing material-source-graph native checks for numerical endpoint/curve
cases and explicit target validation. Add --legacy-direct-test to the consolidated
RunSurfaceIntegrationBatch invocation for a fourth controlled Graphlit graph/material
using the existing test texture. The gate requires the Unlit target and one custom
function, checks compilation/property/state/identity, and leaves pixel comparison to
controlled rendering tests. The original three modern modes are unchanged.

## Explicit authored property modulation and layering

Source inspection and recipe preflight expose boundProperties from the same strict
MRL constant binding path used by translated AST property reads. A Property producer
selects bufferHandle (full signed int32 identity) and memberIndex (original ordinal).
Only finite scalar/vector float values from corroborated bounded original material
spans qualify; defaults and unbound buffers do not. The property value is editable
and excluded from graph identity. This permits mapping recovered equations without
waiting for general context mutation and shader control-flow translation.

A Combine producer takes operation and ordered operands (producer IDs). Supported
operations are Add, Subtract, Multiply, Divide (exact widths or scalar broadcast),
Construct (exact component concatenation), and the supported exact intrinsic names
with their original intrinsicCode. For example, multiply a sampled RGB producer 1
by authored property producer 2 with
`{"id":3,"kind":"Combine","operation":"Multiply","operands":[1,2]}`.
For layered blending, Lerp uses intrinsicCode 40 and three equal-width float inputs.
These are explicit recipe operations, not inferred original albedo or blend policies.
The automatic primary-UV policy remains unchanged until exact material function
semantics are confirmed. Native tests exercise full handle identity, operation widths,
property assignment-independent keys and rejection of mismatched intrinsic IDs.

## Audited albedo modulation preview

PrimaryUVModulatedPreview is an opt-in second automatic policy. Material audit 21
(research commit e64b351) recovered FAlbedoMap RGB multiplication by authored albedo.
The policy is restricted to the audited PC package SHA-256, exact FAlbedoMap slot
1393/offset 378932, and a unique original bound $Globals fAlbedoColor float3 at
word offset 1, referenced by the function AST. It emits sampled RGB multiplied by
the authored value as editable graph operations. No guessed white fallback.
It deliberately retains the earlier alpha/AG normal/sampler/modern lighting preview
limitations; original context transparency and final combiner are not reconstructed.
The primary UV selection and ordinary sample restrictions still apply. The existing
PrimaryUVTexturePreview policy, graph keys and output names are unchanged.

Use the same library/stage batch command with --preview-policy PrimaryUVModulatedPreview
and a fresh output folder. Existing external remaps are preserved, so remove only
previous generated preview remaps in the isolated project before applying the new
policy. New material filenames include the policy to avoid collisions. The native
--material-auto-preview command accepts the policy as an optional final argument.
The corpus survey reports modulatedPreviewPlanCandidatesUV0, modulatedPreviewStatuses
and modulatedPreviewDistinctGraphKeys independently of the baseline counts.
Synthetic policy tests establish the guards, not retail coverage or visual correctness.

## Unity-driven legacy forward preview

LegacyForwardPreview uses the recovered material combiner from audit 21, with
Graphlit's native Unlit custom-lighting target and its pinned Unity light adapter.
It requires explicit albedo (3), emission (9), tangent-space normal (10), specular
color (14), shininess (100), half-Lambert blend (101), ambient (102), occlusion (105),
scalar Fresnel (106), diffuse color (107) and reflection RGB (108). It does not accept
the controlled direction/color inputs 103/104. All inputs are mandatory; no material
defaults are inferred. It computes diffuse=(direct+ambient)*diffuseColor*occlusion,
specular=(direct*specularColor+reflection)*occlusion and albedo*diffuse+specular*fresnel,
with explicitly supplied emission added as a preview choice. Unity supplies main and
additional light inputs, shadows and attenuation through Graphlit; Built-in additive
passes suppress ambient, reflection and emission. URP uses the pinned Graphlit light-loop
pattern (including Forward+ inputData and additional light layer filtering). This is
an original-equation/Unity-light hybrid, NOT the original MT light groups, attenuation,
forward gating, deferred buffer pipeline, environment probes or fog implementation.
Actual shader variants and output remain unvalidated. Test the integrated gate with
--legacy-forward-test (separately from --legacy-direct-test) in graphics-enabled Built-in
and URP, then compare a lit test mesh under moving directional and point lights.
LegacyLightingEquations also contains exact scalar Schlick, diffuse/specular/final
combiner and seven-float4 packed SH reference evaluation. Native SHFACTOR packing and
coefficient conversion are not assumed; SH is not automatically applied to shaders.

## Automatic legacy diffuse scene preview

PrimaryUVLegacyDiffusePreview builds on the audited modulated policy. It requires
exact FBRDF -> FBRDF (slot 1370, offset 355588), no authored half-Lambert flag,
FDiffuse -> FDiffuse (slot 1433, offset 393536), FAmbient or FAmbientSH selection,
and FSpecular -> FSpecularDisable with corroborated direct zero literal writes to
the original specular member. The diffuse color is an exact original bound float3
property referenced by FDiffuse. Direct emission must already qualify. This is an
explicit diffuse-only hybrid; Unity SH replaces original ambient coefficients,
lightmaps and ambient occlusion; unit occlusion is an explicit preview choice.
The zero specular/reflection and inert shininess/Fresnel inputs are not generalized
material defaults. Normal/alpha/UV/sampler and active-pass limitations remain.
The UnitySH recipe producer accepts a float3 tangent-space normal and uses Graphlit
SampleSH with its world-space frame and position. This does not claim native SHFACTOR
conversion or original coefficient equality. The previous two automatic policies
and shader keys remain unchanged. Use --preview-policy PrimaryUVLegacyDiffusePreview
with the existing library/stage tool in a separate validation output folder. The
same policy is accepted by the optional final native auto-preview argument; survey
reports legacyDiffusePreviewPlanCandidatesUV0 and rejection reasons separately.
No eligibility or rendered result is asserted until the corpus and Unity gates run.

For the consolidated gate use --legacy-scene-test (separate invocation from the
legacy-direct and legacy-forward modes) to exercise the extra UnitySH custom node.
The synthetic complete-policy fixture checks original/effective command identity,
diffuse property binding, specular write evidence, and the half-Lambert flag.
The stage policy is deliberately not a coverage-maximizing fallback; compare its
eligibility against the prior two policies and do not relax gates merely to increase
counts. Confirm actual shader pass compilation and render response to scene lights
and probes in the local Unity project.

## Explicit layered material recipes

Vegetation audit 22 (research commit 0b7c18f) recovered several original layer
functions, including FAlbedoMapBlendVertexAlpha, BlendTransparencyMap, BlendMaxAlpha
and constant Blend. The explicit recipe path now supports VertexColor (Unity float4
vertex input) and LayerBlend (ordered base, overlay and scalar weight producers;
RGB or RGBA, explicit scalar broadcast and lerp, no implicit weight clamp).
For two independently tinted RGBA samples, use Sample2D, Property and Combine
Multiply, then LayerBlend. Its blended RGBA output can feed separate RGB and alpha
swizzles. Original BlendVertexAlpha uses context.transparency as weight and
multiplies transparency by blended alpha. BlendTransparencyMap instead weights
by transparency-map sample times blend-color alpha and multiplies transparency by
base alpha only. BlendMaxAlpha uses overlay alpha times blend factor and multiplies
transparency by max(base,overlay alpha). These distinctions must be represented
explicitly; do not substitute a single generic alpha output for all variants.
No automatic vertex-color/context-transparency or secondary UV mapping is enabled.
The --legacy-scene-test gate includes a native vertex-color and scalar-weight layer
blend in the synthetic scene graph. Actual original terrain recipes await exact
material selection, vertex channel and context initialization evidence.

## Unity-native lighting as the primary integration target

Original shading functions are preserved as evidence and optional comparison targets,
not a requirement for reconstruction. ModernLit delegates lighting to the pinned
Graphlit Lit target, including its Meta pass, lightmap variants, probes and optional
VRC Light Volumes integration (when its compatible package is installed). The original
material operations remain independent of host lighting; legacy forward and direct
previews do not have equivalent native GI coverage. Do not automatically translate
original ambient or specular accumulation into Lit emission.

The explicit generation request may include nativeLighting with vrcLightVolumes
and/or bakedEmission set true. These are material assignment flags, not graph topology;
identical graphs retain their existing key. VRC Light Volumes requires the Graphlit
recognized include Packages/red.sim.lightvolumes/Shaders/LightVolumes.cginc, an actual
shader property and a valid local keyword; the tool enables _VRC_LightVolumes and
_VRC_LIGHTVOLUMES together. No package is installed automatically. Baked emission
requires an explicit emission output, opaque/cutout mode and a Lit Meta pass; it sets
MaterialGlobalIlluminationFlags.BakedEmissive. Neither option changes scene settings,
initiates a bake or implies a valid lightmap unwrap. The library/stage batch accepts
--vrc-light-volumes and --baked-emission with the Lit preview policies; the latter is
applied only to entries with an explicit emission output. Existing remaps are still
preserved and output material filenames distinguish opt-in flags. Existing assets
with different requested settings are not overwritten. The native options are
rejected for legacy custom-lighting targets.

Run the consolidated gate with --native-lighting-test, optionally adding
--vrc-light-volumes in a project with the compatible integration installed. This
checks the native flag persistence and reuse of the existing opaque Lit graph, not
lighting output. Validate baked indirect, directional lightmaps, mixed shadows,
light probes, reflection probes and optional Light Volumes on a named scene. Preserve
original UV channels; establish bake UV availability and non-overlapping charts
before baking. No original BRDF selection should prevent a native Lit conversion
solely because the original lighting equation is unsupported.

### Bake geometry preflight

ModImporter currently projects original secondary coordinates to mesh.uv2 (Unity
UV1), retains packed data in channels 2–4 when enabled, and named extra views in
channels 5–6. UV1 occupancy is therefore not evidence of a lightmap chart layout.
Never call secondary unwrap in-place on an existing imported asset. The optional
MOD import projection prepares a temporary mesh, verifies it, and publishes it
with the original group subasset ID. Source UVs and material UV bindings must
agree. Reversible geometry projection is independent of BRDF.

Run the read-only stage audit before any bake:

```text
-executeMethod UnityMT.GraphlitProbe.RunNativeLightingAuditBatch
--stage-asset <imported prefab-like stage under Assets/>
```

It counts unique meshes and channel occupancy, imported MOD UV1 versus absent or
other UV1, invalid/out-of-range coordinates, degenerate UV triangles, renderer GI
flags and assigned lightmap indices, Meta passes and optional native material flags.
It neither opens a scene nor changes assets or settings. Index and vertex scans are
bounded. The audit does not certify chart overlap, padding, density, or a valid
lightmap; those require real unwrap and bake validation on derived geometry.

### Optional on-import lightmap UVs and packed coordinates

The allocation policy preserves source UV1 as follows: when absent, reserve UV1
directly; when it is a float32 pair, prefer a float32 UV0.xy + original UV1.zw
packing, alternatively pack into UV3.zw or move into vacant UV3.xy. It never
clobbers occupied zw, packed channels, or UV2 (which may be used for dynamic
lightmaps). Other cases are ProbeOnly candidates. The read-only stage audit reports
these candidate layouts, not verified bake eligibility.

An explicit UV producer may specify uvPair: "xy" (the existing default and key)
or "zw" (Graphlit float4 UV plus native swizzle). This is a physical Unity vertex
binding and does not imply an original semantic. Original UV0 remains xy when
UV1 is packed into UV0.zw. The explicit zw operation is available for separately
validated coordinate layouts; it does not authorize relocating an existing
material's source UV1 reads. The importer conservatively rejects a relocation
that changes any currently read physical pair.

The MOD importer exposes Lightmap Mode. Preserve (default) keeps the original
projection and receiver behavior. GenerateIfFree unwraps only when source UV1 is
absent and the material does not read it. GenerateWithPackedUVs also allows the
allocation above when it preserves existing material reads. The original source
graph stays intact. On import, the allocator checks actual
material UV dependencies: the known generated Graphlit Lit subset is inspected
from canonical serialized graph data, including explicit UV nodes and sampling
coordinates. Unity's built-in Standard detail UV switch is also recognized.
Unknown/custom/edited graphs, physical UV1 readers and occupied destination
pairs refuse the projection rather than silently changing texture sampling.
A float4 UV read conservatively reserves both pairs, even if a later swizzle
only uses one. Certified logical secondary inputs are handled as described below.
ProbeOnly preserves original UVs and uses
probe receiving. Unsupported or rejected unwraps also use probe receiving and
retain the original mesh. Generated mesh subasset IDs and group associations stay
stable; each non-Preserve group exposes lighting metadata with actual layout,
status and vertex counts.

The importer prepares and verifies a temporary mesh in memory. Only a successful
unwrap replaces the newly constructed projection before AddObjectToAsset. It
refuses skinning/blend shapes, unsupported channels, nontriangle or over-budget
meshes and unwraps that fail the ordered triangle-corner preservation checks.
Generated UV1 is checked for finite in-range nondegenerate triangles, not chart
overlap or packing density. No external files, user materials or scene settings
are written. The renderer receives Lightmaps for successful unwraps, LightProbes
with scaleInLightmap=0 otherwise. ContributeGI remains a stage/scene choice, not
an automatic static flag for every reusable model. Rigid/skinned preview is
unchanged. Lightmaps are optional; probe/volume lighting remains first-class.

The validation-only RunBakeUVIntegrationBatch exercises actual Unity unwrap,
packed/moved/free UV1 and safe fallback. Validate the same importer settings on
a representative MOD and reimport dependent stages, preserving group IDs and
material associations. Compare source and packed UV sampling and perform a bake
before claiming lightmap readiness.

The consolidated RunSurfaceIntegrationBatch also accepts --packed-uv-test, which
checks the distinct graph key, Graphlit float4 UV node and explicit zw selection,
then generates a native material. Combine this with RunBakeUVIntegrationBatch
(packed/moved/free source UV1) and a GPU comparison using distinct xy/zw coordinate
patterns on the same mesh. The mesh and shader checks alone do not prove that
lightmap charts are nonoverlapping or that the material samples match on screen.

Material compatibility is checked per material and cached within a MOD import.
The importer depends on the material/shader graph assets so a changed UV consumer
can invalidate the projection. Current automatic primary-UV recipes need no
retargeting when original secondary coordinates are packed. A physical UV1
consumer still forces probe-only receiving.

### Logical secondary coordinate binding

The Lit recipe producer `{"id":1,"kind":"SourceUV1"}` reads the secondary pair
of the original MOD projection, independent of its physical layout. It does
not assert the original MT shader meaning of that pair. Do not specify
uvChannel or uvPair for this producer. Its Graphlit custom node has exact
generated code and a shared local float binding property, _MT_SourceUV1Binding:

| Selector | Physical pair |
|---:|---|
| 0 (default) | UV1.xy |
| 1 | UV0.zw |
| 2 | UV3.zw |
| 3 | UV3.xy |

The importer recognizes only the exact generated binding node and a unique
unmodified selector property exclusively connected to those nodes. Additional
physical UV reads remain protected. Missing secondary coordinates, unknown
graphs, nonzero original material selector or unsafe allocation prevent
unwrapping. With GenerateWithPackedUVs, a successful relocation selects the
corresponding value on an importer-owned material copy, shared by groups with
the same material index and selector. The copy retains the original shader,
textures, authored properties, keywords and GI options. The original material
and its remap are never changed. The projected material and binding are recorded
with the mesh metadata. Source material/shader dependencies invalidate copies
on reimport. Preserve and probe fallback use the original material; primary-only
materials do not acquire a copy. Existing mesh and material-library subasset
identities remain unchanged. No new menu action, shader file write on import or
runtime component is involved.

The existing --packed-uv-test integration mode also compiles the logical
secondary graph, tests its exact dependency contract and rejects edited code
or defaults, then checks all three material binding copies. Native layout tests
cover alternate allocations and missing source coordinates. Actual mesh/shader
sampling in the Lit Forward and Meta passes and a real bake are still required.
The node can consume additional interpolators, so do not use it for primary-only
materials. Automatic source semantic selection for secondary UVs remains separate:
an explicit physical UV or logical secondary producer is not a decoded FUVSecondary
mapping.

### Audited albedo-layer composition

An AlbedoLayer producer takes an explicit function name in operation and ordered
producer IDs in operands. It returns float4: blended RGB and updated context
transparency. The two layer inputs are already-prepared RGBA values; the caller
must establish original modulation and alpha sources before supplying them.
There is no implicit vertex-color, UV semantic, tint or transparency initialization.

| operation | operands | RGB weight | Output alpha |
|---|---|---|---|
| FAlbedoMapBlendVertexAlpha | base, overlay, contextTransparency | contextTransparency | contextTransparency * lerped alpha |
| FAlbedoMapBlendTransparencyMap | base, overlay, contextTransparency, mapScalar, blendColorAlpha | mapScalar * blendColorAlpha | contextTransparency * base alpha |
| FAlbedoMapBlendMaxAlpha | base, overlay, contextTransparency, blendFactor | overlay alpha * blendFactor | contextTransparency * max(base alpha, overlay alpha) |

These are the specific composition equations described in vegetation audit 22.
The macro expands to native swizzle, multiply, max, append and lerp operations;
no additional custom code, shader backend or material lighting model is required.
Alpha is not the final framebuffer alpha: global transparency, later context
operations and final combiner gates remain separate. Weight is not clamped.
FAlbedoMapBlend is not included because this audit does not establish its complete
transparency equation. Use an explicit LayerBlend if a generic lerp is desired.
Automatic selection of these macros for retail materials still requires original
sampling-site, context initialization and UV correspondence evidence. Synthetic
arithmetic tests distinguish all three output-alpha rules and rejection cases.

### Explicit PC normal decoder variants

NormalAG retains the conventional AG*2-1 preview and its prior graph identity.
NormalAGPC instead uses AG minus 127/255, then multiplies by 2, with the
existing saturated square-root guard. NormalAGPCFloor additionally clamps the
Z radicand to at least 0.0001, numerically equivalent to the recovered program
1504 threshold and 0.01 floor for finite samples (not a bit-exact GPU claim).
Both options require the audited PC package and an explicit direct RGBA sample
from one of the four normal texture roles corroborated in checkpoint 27. Asset
generation further requires linear imported DXT5 with original TEX format 0x1f.
The saturated variant is an explicit preview choice, not evidence of a particular
active compiled program. No automatic switch from NormalAG, tangent inversion,
or universal Z-guard claim. The graph remains editable native arithmetic.

The existing --packed-uv-test also exercises three synthetic cutout graphs
combining independent base/overlay samples, logical secondary UVs, the three
AlbedoLayer rules and the two PC normal modes. The test texture is deliberately
reused across distinct texture-binding identities. It tests graph compilation,
UV-dependency certification, assignment and deterministic identity, not retail
normal TEX validation, exact original sampling or visual parity. No new authoring
action is introduced.

### Layered material evidence in the existing corpus survey

The existing material-source coverage survey now counts exact direct UV call
operands by bound texture, original function and selected function. A UV call
must be the actual sample coordinate operand and agree with exact package and
MRL closure identities; a function elsewhere in the closure is not enough.
A local float2 initializer with an exact direct call can also be associated when
it precedes the sample in the same flat block and no other references to that
local intervene. The report separates this candidate from direct operands.
Arbitrary assignments, aliases and computed UV expressions remain unresolved.
This is not a semantic mapping to a MOD vertex attribute or Unity UV channel.
The survey additionally groups candidate pixel-stage layered functions by their
sample roles and UV-call identities, counting material occurrences and retaining
up to 256 example signatures with relative MRL, material index/hash, sampling
binding and bounded context-access provenance. Direct whole-context-field
arithmetic assignments are recorded as ReadWrite with the original operator
and RHS producer. No execution order, alias/liveness or final alpha is inferred.
Use these candidates to choose actual MRL/MOD fixtures for the existing explicit
layer recipes; do not infer a retail conversion policy from name counts alone.

The same survey joins layered candidates to the sibling model using the
current importer's exact material-name hash relationship. It recognizes UnityMT's
extracted `.mtmod` suffix (via `Arc.ModelExtension`) and raw `.mod` files, refusing
an ambiguous pair if both are present. It refuses duplicate
MRL hashes and ambiguous MOD names, never joins globally by material ordinal or
hash, and reports absent/unframed/over-budget sibling geometry independently.
For each matched group the geometry signature includes full layout handle,
stride, named input layout and source-byte correspondence of UV_Primary,
UV_Secondary and UV_Extend with the legacy projected pair offsets. Named views
must have matching F16 pair shape and a unique offset. The example includes
all bounded attribute descriptors (including Color/Occlusion where present),
group/material indices, relative paths and framed coordinate availability.
Counts describe candidate material-group occurrences, not unique scene renderer
instances. This establishes a source-window comparison, not a GPU input-layout
or FUV function semantic mapping. The existing coverage invocation now emits
layerCandidateGeometryJoinStatuses, layerCandidateGeometryGroupOccurrences and
up to 256 deterministic layerCandidateGeometryExamples. No new authoring UI.

For the same layered candidates, layerCandidateUVFunctionProfiles retains bounded
metadata for the actual selected UV helper bodies and their resolved nested calls.
It includes statement roots, declaration shapes, operand identities, referenced
structure/buffer member names and original subscript fields, not raw source bytes
or interpreted swizzle values. This makes it possible to compare the input member
used by a UV function with the named MOD attribute window in one coverage run.
Profiles over the per-function budget are explicitly marked unexpanded. These
profiles are syntactic and do not establish that the active GPU program uses the
same vertex-fetch layout or control-flow branch.

### Import-owned material projection

The MRL importer has an opt-in experimentalGraphlitPreview setting. Assign the
matching imported MFX source asset and the graphlitShaderFolder containing the
prepared Surface_<key>.graphlit files. The importer uses the audited modulated
primary-UV Lit policy, checks the canonical graph file and imported shader,
validates exact texture bindings and preserves existing material subasset IDs.
Missing or differing graphs and unsupported records retain the prior preview
with a reason in the material library. Existing external remaps still win.
No .mat or graph files are written from OnImportAsset.
