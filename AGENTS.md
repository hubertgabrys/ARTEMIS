# AGENTS.md

## Scope

These instructions apply to the whole repository. ARTEMIS is clinical software: prefer small, reviewable changes, preserve existing clinical behavior unless the task explicitly changes it, and make safety-relevant failure modes visible rather than silently recovering.

The repository contains two independent products:

- `preprocessing/`: Python 3.13 preprocessing pipeline, GUI, DICOM networking, and PyInstaller packaging. Read `preprocessing/AGENTS.md` before working there.
- `eclipse_script/`: C#/.NET Framework 4.8 Eclipse Scripting API (ESAPI) 19.0 plugin. Read `eclipse_script/AGENTS.md` before working there.

This file holds the rules shared by both products. Each subproject's `AGENTS.md` adds its own environment, layout, build, and test rules.

Do not create dependencies between these products. The C# launcher in `preprocessing/eclipse_launcher/` is a standalone, manually deployed bridge to the Python executable; it is not part of `eclipse_script/` and must not gain a project file.

## Read Before Changing Behavior

- Start with `README.md` and the README in the subproject being changed.
- Read `docs/data_protection.md` before working with configuration, logging, fixtures, or DICOM data.
- Read `docs/workflow.md` and `docs/deployment.md` before changing entry points, paths, packaging, or launcher behavior.
- Inspect nearby tests before changing clinical or DICOM behavior. Existing behavior encoded by regression tests is intentional unless the task says otherwise.

## Data Protection and Configuration

- Never commit real clinical data, patient identifiers, DICOM files, credentials, server details, logs, or generated clinical outputs.
- Use only synthetic, programmatically generated DICOM datasets in tests. Do not connect tests to ARIA, Eclipse, or any clinical endpoint.
- Keep local configuration untracked and change only the tracked example files, with clearly fictitious values:

  | Local file (untracked) | Tracked example |
  | --- | --- |
  | `.env` | `preprocessing/configs/env.example` |
  | `USZ_ARTEMIS.esapi.json`, or the file named by `USZ_ARTEMIS_APP_PATHS` | `eclipse_script/USZ_ARTEMIS/Configuration/USZ_ARTEMIS.AppPaths.example.json` |
  | `USZ_ARTEMIS_Preprocessing.local.config` | `preprocessing/eclipse_launcher/USZ_ARTEMIS_Preprocessing.example.config` |

- Do not edit or commit proprietary ESAPI assemblies, files under `eclipse_script/reference/`, build outputs, packaged executables, or dependency caches.

## DICOM Safety Invariants

These apply wherever either product reads, derives, or exports DICOM.

- Preserve spatial geometry and patient-coordinate semantics; do not infer slice order from filenames or instance numbers when orientation and position data are available.
- Generate new Series and SOP Instance UIDs for derived objects, keep file-meta UIDs synchronized, and update all affected RTSTRUCT/REG references.
- Treat multi-file updates as transactions. Validate and stage outputs before replacing originals, and preserve rollback behavior on every failure path.
- Reject unsupported, inconsistent, or ambiguous inputs without partially mutating the source dataset.
- Add synthetic regression tests for geometry, reference integrity, metadata, rollback, and no-mutation failure behavior whenever those paths change.

## Change and Validation Rules

- Keep edits scoped to the requested subproject; do not reformat unrelated legacy code.
- Follow the line-ending rules in `.gitattributes`, and do not change the line endings of files you otherwise leave untouched.
- Add or update regression tests for behavior changes and bug fixes. Prefer precise assertions about observable outputs and failure behavior.
- Run the smallest relevant check during development, followed by the broadest locally supported suite for the changed subproject.
- For changes spanning the launcher boundary, verify the argument contract on both sides and document any required manual Eclipse test.
- Before handoff, inspect `git diff`, confirm that no sensitive or generated files were added, and report which tests ran plus any Windows/clinical validation still required.
