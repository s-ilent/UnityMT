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
on materials. Generate assets only in an explicit tool action, outside ScriptedImporter
callbacks. Preserve source graphs, external remaps and stable asset IDs. No original
rendering parity is implied by successful graph compilation.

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
