# Data-driven source representation

The source graph is independent of the generated Unity prefab. An importer's reconstruction must never be the only way to inspect its source. Keep unknown data visible and preserve exact source bytes, including unknown flags, types, and unsupported object records. Do not invent boundaries. Keep metadata in editor-only assets; no extra runtime MonoBehaviours are needed for inspection.

## Inspector

Expand an imported XFS, ZON, SDL or LOT file in the Project window and select the **Source data** subasset. Spatial resource metadata also has an **Inspect source node tree** button. Search by name, kind, value, status or projection. Select a node for its exact source range, field types, original values, resource path and paginated hex data. Raw pages are read from the imported file and checked against its stored SHA-256; reimport if it has changed. Original bytes are not duplicated into each node. A fully unsupported parser header may produce a source-only main asset with a warning, not a fake prefab.

- `Decoded`: observed fields or framing are understood, not necessarily engine semantics.
- `Container` / `Framed`: hierarchy or object boundaries known.
- `Partial`: known structure with unresolved data.
- `Opaque`: known byte range (or explicitly unknown-length offset), unknown semantics. XFS unknown property types stop parsing the current frame, retaining the unresolved remainder; parsing may resume at the next bounded frame. No speculative resynchronization.

SDL: every track retained; known object/property links shown, single-keyframe decoded values and unknown offsets shown; models/lights report projection status. Multi-keyframe track payload boundaries remain unresolved. LOT: every placement in supported variants; unsupported layouts retain the whole unresolved record block. XFS: schema descriptors, object frames, properties, values, and sentinel markers. ZON: first embedded XFS stream plus opaque outer bytes. Later embedded schemas, external zone shape records and unidentified payloads are not individually enumerated until framing is established. Other formats will adopt the same representation as their decoders expand. Existing prefab and spatial metadata main asset identifiers remain unchanged for supported inputs.

## Regression contract

Maintain stable source indices/IDs and precise source ranges. Every known node must remain inspectable regardless of projection outcome. Missing referenced assets and unsupported semantics must not erase source nodes. Add source-tree tests whenever adding a decoder, and validate the generated Unity output separately.
