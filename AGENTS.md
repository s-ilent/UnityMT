# Agent guidelines

This repository is maintained with automated agents. These rules exist because the work is
evidence-driven reverse engineering: an unverified claim in the code or docs costs more than
a missing feature, and a leaked local path or game payload cannot be taken back once pushed.

They apply to any agent or tool contributing here. Read them before the first edit.

## Read first

- `Documentation~/index.md` — the documentation map and the status vocabulary.
- `Documentation~/Architecture.md` — layers, import order, design constraints.
- `Documentation~/SourceGraph.md` — the source-representation contract.
- `Documentation~/Validation.md` — what each test layer proves and how to run it.

Inspect the existing implementation before proposing changes. Most format questions in this
codebase were settled by earlier evidence; re-deriving them wastes a cycle and risks
contradicting a recorded finding.

## Repository invariants

These are not preferences. A change that breaks one is wrong even if it compiles.

1. **No game data.** Never commit archives, extracted payloads, rendered screenshots of game
   content, or any fixture containing original bytes. Reference fixtures contain paths,
   digests, counts and metadata only; every payload is read from the user's installation at
   run time. Research bundles stay outside the repository.
2. **No machine-specific paths.** No drive letters, `/mnt/...`, home directories or user
   names in code, scripts, documentation or configuration. Tooling takes an explicit
   `--root`, `DDON_ROOT` or parameter, and fails with a clear message when it is absent.
   There is no fallback default.
3. **No agent bookkeeping in the repository.** No "Codex"/"Claude"/"the agent" comments, no
   `DD` identifiers, no per-release `ValidationReport-*.md`, no dated progress files, no
   session notes. Work reports belong in the task tracker. Findings belong in the research
   documents.
4. **Never modify original files.** Importers read the installation. Extraction writes only
   under `Assets/DDON/nativePC/rom` and refuses to overwrite differing content. No tool may
   rewrite an archive or an imported source file.
5. **No new dependencies in the shipped package.** The Editor assembly uses Unity only. The
   Python reference tools use the standard library; PyCryptodome or OpenSSL is optional and
   only for archive decryption. Do not add DLLs, package dependencies or a runtime assembly.
6. **Licence compatibility.** The repository is GPL-3.0. Do not introduce code under an
   incompatible licence.

## Working on parsers — `Editor/Formats`

- These files must not reference `UnityEngine`. The native harness compiles them unchanged
  with `dotnet`, and that is the only way to run the shipped parsers outside Unity.
- Do not invent structure. Unknown fields stay opaque, unrecognised record variants stop the
  walk, and there is no speculative resynchronisation. If a boundary is not evidenced, say so
  in code rather than guessing it.
- A candidate interpretation is not a decoded field. Keep the numeric value canonical and
  attach the candidate as a separate view, with the evidence that supports it.
- Preserve original bytes. Parsers may index the source snapshot; they must not rewrite it.
- Bound every variable-length expansion. Follow the existing caps and add one when a new
  structure can grow without limit.
- Bump the `ScriptedImporter` version when parsed output or asset structure changes, so Unity
  reimports affected assets.

## Working on importers — `Editor/Importers`, `Editor/Tools`

- `OnImportAsset` must not write files. Filesystem work belongs to explicit tool actions that
  commit settings through `ImporterSettings.Commit` and force a synchronous import.
- Attach the source graph before projecting. When strict parsing or known data validation
  fails, the source asset becomes the main asset; never substitute a partial prefab.
- Do not add user-facing Editor menu actions or standalone workflows without explicit maintainer approval. Prefer importer settings and on-import projection for source-derived assets; keep validation-only entry points separate from authoring UI.
- Preserve asset identity: main asset and sub-asset IDs, material hashes and mesh group IDs
  stay stable across reimports of an unchanged source revision.
- Never modify a user's external `.mat`, prefab overrides or importer settings. Import must
  leave global render and lighting settings untouched.
- `SceneBrowser.ImportForValidation` is the batch entry point used by `ValidationBatch` and
  the corpus harness. It must track the window import path exactly. If you change the window
  path, change the facade in the same commit.
- Any projection that can be wrong must be opt-in, documented as a preview, and reversible
  without deleting user assets.

## Evidence standard

State which of these a change achieves, and do not imply a stronger one:

| Level | Meaning |
|---|---|
| Recognised | Signature or extension dispatch only |
| Decoded | Fields or framing established against original bytes |
| Structured import | Source graph and typed records built |
| Native conversion | Unity assets generated |
| Validated | Imported and inspected in Unity, on a named stage |

Every new decoding claim needs three things: a reference script under `Tests~/Reference`, a
fixture manifest it regenerates, and a C# assertion in `Tests~/Core`. The reference
implementation must stay independent — do not translate the C# code into Python and call the
agreement evidence.

Negative results are results. If a hypothesis fails, record the failure and its evidence
rather than deleting it.

## Tests

```powershell
dotnet run --project Tests~/Core -- Tests~/Reference/expected.json <archive.zip>
dotnet run --project Tests~/Core -- --props Tests~/Reference/props_expected.json <archive.zip>
python Tests~/Reference/check_scene.py <archives>
python Validation~/EditorCompileCheck/run_compile_check.py --editor "<unity-version-dir>"
```

- Run the checks that cover your change, and report which ones you ran. Do not run builds or
  the Unity editor unless the task asks for it.
- The editor compile check needs a Unity installation path and compiles `Editor/` against
  the assemblies inside it. It is not the editor's compile and proves nothing about editor
  interaction, imports or rendering.
- Fixtures regenerate only from a retail client. Never commit the inputs, and never invent a
  fixture value to make a check pass.
- `Validation~/Harness` audits the installed corpus; `Validation~/Project` is an isolated
  Unity project. Do not point either at a user's project.

## Documentation

Place information where its audience will look:

| Audience | Location |
|---|---|
| New reader, install, quick start | `README.md` |
| Operating the tools | `Documentation~/Usage.md` |
| Implementation and invariants | `Documentation~/Architecture.md`, `SourceGraph.md` |
| Testing and measured state | `Documentation~/Validation.md` |
| Format status | `Documentation~/FormatCoverage.md` |
| Research and evidence | `Documentation~/Effects.md`, `Motion.md`, `Sound.md`, `Shaders.md`, `Environment.md` |

- Describe what the software does and what it cannot do. Prefer measured specifics over
  adjectives.
- No changelog, release notes, version history or milestone log in any document. If a fact is
  superseded, replace it and keep only the sentence needed to prevent misreading the old one.
- Preserve uncertainty where it matters. Distinguish candidate from established.
- Update documentation in the same change as the behaviour, not in a later pass.

## Git

- Commit only in this repository. Any other repository needs explicit authorisation.
- Imperative, specific commit subjects. One logical change per commit; a follow-up correction
  gets its own commit.
- Never commit build output, archives, bundles, caches, screenshots or generated reports.
  Check `git status` and the staged file list before committing.
- Do not rewrite published history or force-push `main`. Do not add remotes or mirrors.
- Do not commit credentials, tokens or local paths, including in commit messages.

## Before you report

- Say what changed, what you verified and how, what remains unverified, and any blocker.
- Do not claim Unity or visual verification you did not perform. Compilation and passing
  reference checks do not establish rendering, placement or visual fidelity.
- Report unrelated defects separately instead of fixing them unbidden.
- Prefer reversible changes. If a change cannot be reverted cleanly, say so before making it.
