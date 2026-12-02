# AGENTS.md

## Scope

These instructions apply to the whole repository. ARTEMIS is clinical software: prefer small, reviewable changes, preserve existing clinical behavior unless the task explicitly changes it, and make safety-relevant failure modes visible rather than silently recovering.

The repository contains two independent products:

- `preprocessing/`: Python 3.12 preprocessing pipeline, GUI, DICOM networking, and PyInstaller packaging.
- `eclipse_script/`: C#/.NET Eclipse Scripting API (ESAPI) project.

Do not create dependencies between these products. The C# launcher in `preprocessing/eclipse_launcher/` is a standalone, manually deployed bridge to the Python executable; it is not part of `eclipse_script/` and must not gain a project file.

## Read Before Changing Behavior

- Start with `README.md` and the README in the subproject being changed.
- Read `docs/data_protection.md` before working with configuration, logging, fixtures, or DICOM data.
- Read `docs/workflow.md` and `docs/deployment.md` before changing entry points, paths, packaging, or launcher behavior.
- Inspect nearby tests before changing clinical or DICOM behavior. Existing behavior encoded by regression tests is intentional unless the task says otherwise.

## Data Protection and Configuration

- Never commit real clinical data, patient identifiers, DICOM files, credentials, server details, logs, or generated clinical outputs.
- Use only synthetic, programmatically generated DICOM datasets in tests. Do not connect tests to ARIA, Eclipse, or any clinical endpoint.
- Keep `.env`, `AppPaths.local.json`, `USZ_ARTEMIS_Preprocessing.local.config`, and other local configuration untracked. Update only their example files with clearly fictitious values.
- The Python application currently reads `.env`; `preprocessing/configs/config.example.yaml` is documentation only. Do not make YAML authoritative accidentally.
- Do not edit or commit proprietary ESAPI assemblies, files under `reference/`, build outputs, packaged executables, or dependency caches.

## Python Development

Work from `preprocessing/` and use the project virtual environment:

```bash
python3.12 -m venv .venv
. .venv/bin/activate
python -m pip install -c constraints-dev.txt -e '.[dev]'
python -m pytest
```

- Application code belongs under `preprocessing/src/artemis_preprocessing/`; tests belong under `preprocessing/tests/`.
- Preserve both supported entry points: `python -m artemis_preprocessing` and the `artemis-preprocessing` console script.
- Keep GUI orchestration separate from reusable DICOM, registration, imaging, I/O, and database logic where practical.
- For a focused change, run the matching test module first, for example `python -m pytest tests/test_crop_series.py`, then run the full suite before handoff.
- Build the executable only when packaging or frozen-runtime behavior changes: `python packaging/pyinstaller/generate_exe.py`. The authoritative executable build is on Windows with Python 3.12.
- When dependencies change, keep `pyproject.toml`, `requirements.txt`, and `constraints-dev.txt` consistent with their current roles.

### DICOM Safety Invariants

- Preserve spatial geometry and patient-coordinate semantics; do not infer slice order from filenames or instance numbers when orientation and position data are available.
- Generate new Series and SOP Instance UIDs for derived objects, keep file-meta UIDs synchronized, and update all affected RTSTRUCT/REG references.
- Treat multi-file updates as transactions. Validate and stage outputs before replacing originals, and preserve rollback behavior on every failure path.
- Reject unsupported, inconsistent, or ambiguous inputs without partially mutating the source dataset.
- Add synthetic regression tests for geometry, reference integrity, metadata, rollback, and no-mutation failure behavior whenever those paths change.

## C# / ESAPI Development

- The production target for `eclipse_script/` is Varian ESAPI 19.0. Compile and validate against the ESAPI 19.0 assemblies in `eclipse_script/ESAPI-19.0/` and installed Online Help on the licensed Windows workstation. Do not treat older ESAPI references as the target runtime.
- Put ESAPI- and WPF-independent logic in `eclipse_script/USZ_ARTEMIS/Core/` and cover it in `USZ_ARTEMIS.Core.Tests/`.
- Keep Varian, WPF, and Eclipse-dependent code in `eclipse_script/USZ_ARTEMIS/` outside `Core/`. Do not add those references to `Core/` or the offline test solution.

### Shared Core Sources

- `USZ_ARTEMIS/Core/` is a folder of the main project, not a separate assembly. Its files compile into the single ESAPI plugin DLL, and `USZ_ARTEMIS.Core.Tests` compiles the same files as linked source. There is no `USZ_ARTEMIS.Core.dll` to build, embed, or deploy.
- Code under `Core/` must not use ESAPI, WPF, or other Windows-only APIs. The offline test build fails if it does. Keep the `USZ_ARTEMIS.Core.*` namespaces.
- Code under `Core/` must also compile in the plugin as C# 7.3 on .NET Framework 4.8. The offline build uses a newer compiler and runtime and does not catch newer language features or APIs; the Windows build of `USZ_ARTEMIS.sln` does.
- When adding a file under `Core/`, add a matching `<Compile Include>` entry to `USZ_ARTEMIS.csproj`. The test project picks up every file under `Core/` automatically.
- An ESAPI-independent helper that belongs to one workflow may stay outside `Core/`. Test it by linking that file in `USZ_ARTEMIS.Core.Tests.csproj`, as done for the launchers and plan-copy helpers.
- Do not reintroduce a separate Core project or Costura-embedded Core assembly without an explicit packaging decision.

### Using the Local ESAPI References

The repository-local, read-only references are under `eclipse_script/reference/`. Read each directory's `AGENTS.md` or `README.md` before relying on it.

- Use `eclipse_script/reference/esapi-19/symbols.tsv` to locate ESAPI 19.0 types, members, enum values, and their reference files. Open the matching `API/<Type>.md` or `Types/<Type>.md` for exact declarations, parameters, return values, and remarks.
- Use `eclipse_script/reference/esapi-19/guide/02-eclipse-scripting-api.md` for compatibility, assembly versions, upgrade instructions, and the 19.0 breaking changes. The other guide chapters cover scripting, automation, and deployment workflows.
- Search from the repository root instead of scanning the whole archive manually. For example:

```bash
rg -n 'GetDVHCumulativeData|PlanSetup' eclipse_script/reference/esapi-19/symbols.tsv
rg -n 'AddCouchStructures' eclipse_script/reference/esapi-19/API/StructureSet.md
rg -n 'Breaking Changes|Plan Checker' eclipse_script/reference/esapi-19/guide
```

- Keep the version boundary explicit in reasoning and handoff notes. The 19.0 API reference supplies member-level declarations; guide examples can retain older signatures, so prefer the member reference and supplied 19.0 assemblies when they differ.
- Do not guess undocumented configuration names or dictionary keys. Verify exact signatures and behavior against the ESAPI 19.0 reference and assemblies, and validate clinical behavior on the licensed Eclipse 19.0 workstation; if that is unavailable, state the uncertainty and required verification.
- Treat source links, version labels, and printed guide page references in these files as provenance. Cite the specific local reference and version when it materially informs an implementation decision.
- Do not modify, regenerate, redistribute, or add files under `reference/` as part of normal feature work. These references inform implementation but do not replace compilation against the intended assemblies, Eclipse integration tests, commissioning, or clinical validation.

- Run cross-platform tests from `eclipse_script/`:

```bash
dotnet test USZ_ARTEMIS.Offline.sln
```

- The full `USZ_ARTEMIS.sln` build and Eclipse integration testing are Windows-only and require Visual Studio, .NET Framework 4.8 targeting support, and the local proprietary ESAPI assemblies. State explicitly when those checks could not be run.
- Preserve public namespaces, assembly names, and ESAPI-facing signatures unless a coordinated deployment change is explicitly requested.
- Treat `Script.cs` clinical-mode behavior, application paths, process launches, and Published Scripts deployment as safety-sensitive. Never replace local configuration with hard-coded deployment paths.

## Change and Validation Rules

- Keep edits scoped to the requested subproject; do not reformat unrelated legacy code.
- Respect `.gitattributes`: Python/Markdown/configuration files use LF, while C#, project, solution, XAML, and XML files use CRLF.
- Add or update regression tests for behavior changes and bug fixes. Prefer precise assertions about observable outputs and failure behavior.
- Run the smallest relevant check during development, followed by the broadest locally supported suite for the changed subproject.
- For changes spanning the launcher boundary, verify the argument contract on both sides and document any required manual Eclipse test.
- Before handoff, inspect `git diff`, confirm that no sensitive or generated files were added, and report which tests ran plus any Windows/clinical validation still required.
