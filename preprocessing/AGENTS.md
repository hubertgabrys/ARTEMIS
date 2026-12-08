# AGENTS.md: preprocessing

These instructions apply to `preprocessing/` and add to the repository-wide rules in the root `AGENTS.md`, including its data-protection rules and DICOM safety invariants. Paths below are relative to `preprocessing/`.

## Environment

Work from `preprocessing/` and use the project virtual environment with Python 3.13, the version in `.python-version`.

macOS or Linux:

```bash
python3.13 -m venv .venv
. .venv/bin/activate
python -m pip install -c constraints-dev.txt -e '.[dev]'
python -m pytest
```

Windows (PowerShell; create the environment with a Python 3.13 interpreter, for example `py -3.13` where the Python launcher is installed):

```powershell
python -m venv .venv
.venv\Scripts\python -m pip install -c constraints-dev.txt -e '.[dev]'
.venv\Scripts\python -m pytest
```

The `python -m ...` commands below assume the virtual environment is active or are run with `.venv\Scripts\python` on Windows.

## Code Layout

- Application code belongs under `src/artemis_preprocessing/`; tests belong under `tests/`.
- Preserve both supported entry points: `python -m artemis_preprocessing` and the `artemis-preprocessing` console script.
- Keep GUI orchestration separate from reusable DICOM, registration, imaging, I/O, and database logic where practical.
- `eclipse_launcher/` holds the standalone C# launcher described in the root `AGENTS.md`. It is not Python code and is deployed separately.

## Configuration

- The application currently reads `.env`; start from `configs/env.example`. `configs/config.example.yaml` is documentation only. Do not make YAML authoritative accidentally.

## Dependencies

- When dependencies change, keep `pyproject.toml`, `requirements.txt`, and `constraints-dev.txt` consistent with their current roles. `constraints-dev.txt` pins the shared Python 3.13 baseline for macOS and Windows, including the PyInstaller build toolchain, and CI installs with it. Upgrade PyInstaller deliberately, together with its pinned dependencies, and rebuild the executable to confirm it.

## Testing

- For a focused change, run the matching test module first, for example `python -m pytest tests/test_crop_series.py`, then run the full suite before handoff.

## Packaging

- Build the executable only when packaging or frozen-runtime behavior changes: `python packaging/pyinstaller/generate_exe.py`. The authoritative executable build is on Windows with Python 3.13.
