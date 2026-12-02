# ARTEMIS Preprocessing

Python GUI and preprocessing pipeline for the ARTEMIS workflow.

## Layout

- `src/artemis_preprocessing/`: application code.
- `src/artemis_preprocessing/cli.py`: console entry point.
- `src/artemis_preprocessing/__main__.py`: module entry point for `python -m artemis_preprocessing`.
- `configs/`: example configuration files.
- `packaging/pyinstaller/`: executable build files.
- `eclipse_launcher/`: single manually deployed Eclipse launcher script.
- `tests/`: automated smoke and regression tests.

## Local Setup

```bash
cd preprocessing
python3.12 -m venv .venv
. .venv/bin/activate
python -m pip install -c constraints-dev.txt -e '.[dev]'
python -m pytest
```

Python 3.12 is the shared development baseline. The Windows executable should
be built with the same Python minor version on the work PC.
`constraints-dev.txt` keeps the resolved development packages consistent across
the Mac and Windows environments.

Runtime configuration is still loaded from `.env`. Start from `configs/env.example` and keep real clinical paths, registration log locations, and credentials out of Git.

### Imaging quiet period

Before "Get imaging" renames, resamples, or lists files, it waits until nothing
in the patient input folder has been written for `IMAGING_QUIET_WINDOW_SECONDS`
(default 15). Ages are measured against a short-lived probe file
(`.artemis_clock_probe_*.tmp`) created in the same folder, so on a network share
both timestamps come from the file server's clock rather than the workstation's.
The folder must therefore be writable. Invalid values stop startup.

The quiet period lowers, but does not remove, the risk of processing a series
that is still arriving: a transfer that stalls for longer than the window still
looks finished. On SMB shares without directory leasing, the Windows client can
cache directory listings and file metadata for about 10 s, so keep the window
above that.

## Run

```bash
python -m artemis_preprocessing <patient_id> <rtplan_label> <rtplan_uid>
```

The Eclipse launcher passes those values when the executable is started from Eclipse.

## Build Executable

```bash
cd preprocessing
python packaging/pyinstaller/generate_exe.py
```

The generated executable is named `artemis_preprocessing.exe` on Windows.
