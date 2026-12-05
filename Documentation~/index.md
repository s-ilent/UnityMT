# UnityMT documentation

Start with the [README](../README.md) for what the package does and how to import a stage.

## Using it

- [Usage](Usage.md) — installation, archive extraction, the Scene Browser workflow,
  material overrides, UV orientation, preview tools, audio, and the source inspector.
- [FormatCoverage](FormatCoverage.md) — which formats are projected, which are only
  inspectable, and what each decoder establishes.

## Extending or debugging it

- [Architecture](Architecture.md) — assembly layout, import order and dependencies, the
  importer table, the headless validation entry point, and the design constraints that
  keep imports side-effect free.
- [SourceGraph](SourceGraph.md) — the source-representation contract and what each
  format's graph retains, including its expansion budgets.
- [Validation](Validation.md) — the four test layers, the reference fixtures, measured
  corpus acceptance and the Unity acceptance checks.

- [Graphlit integration](Graphlit.md) — optional shader graph generation and smoke test.

## Research

These record what was established about the original formats, with the evidence and the
limits of that evidence. They are not user guides.

- [Effects](Effects.md) — EFL and EPV, particle subclasses, movement and lifetime,
  keyframe streams, EAN atlases, WEP and WSI weather, scheduler atmosphere.
- [Motion](Motion.md) — skeletal and quantised rigid MOD decoding, LMT v67 tracks,
  quantised vector and rotation encodings, rigid motion clips.
- [Sound](Sound.md) — waveform decoding, banks, requests, sound areas, reverb, and the
  XFS and ZON spatial schemas.
- [Shaders](Shaders.md) — MFX package framing, expression trees, structure declarations,
  render states, compiled shader packages, CTAB reflection, shader-key reduction.
- [Environment](Environment.md) — placement coverage across the full client, diagnostic
  renders, the SJA trailing region, and the capabilities that remain missing.

## Conventions

- Status words are used consistently: **projected** means turned into Unity assets,
  **inspectable** means decoded into source data, **unsupported** means the payload is
  retained but not understood.
- Measurements come from the supplied sample corpus, not the complete client, unless they
  are stated as corpus-audit results.
- Where a finding is a candidate rather than an established fact, the document says so.
  Do not promote a candidate to a decoded field without evidence.
