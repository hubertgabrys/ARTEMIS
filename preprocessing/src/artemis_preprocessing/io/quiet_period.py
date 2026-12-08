"""Wait until nothing in an input folder has been written for a quiet period.

The input folder can live on a network share, where the workstation clock and
the file server clock may differ. Ages are therefore measured against the
modification time of a short-lived probe file created in the same folder, so
both timestamps come from the clock that stamps the incoming DICOM files.
"""

from __future__ import annotations

import math
import os
import time
import uuid
from collections.abc import Callable, Mapping

from artemis_preprocessing.utils import get_datetime

QUIET_WINDOW_ENV = "IMAGING_QUIET_WINDOW_SECONDS"
DEFAULT_QUIET_WINDOW_S = 15.0

PROBE_PREFIX = ".artemis_clock_probe_"
PROBE_SUFFIX = ".tmp"
STALE_PROBE_AGE_S = 60.0


def quiet_window_from_env(environ: Mapping[str, str] | None = None) -> float:
    """Return the configured quiet window in seconds, or the default.

    Raises ``ValueError`` for values that are not finite positive numbers, so a
    mistyped setting cannot silently disable the wait.
    """

    env = os.environ if environ is None else environ
    raw = (env.get(QUIET_WINDOW_ENV) or "").strip()
    if not raw:
        return DEFAULT_QUIET_WINDOW_S
    try:
        value = float(raw)
    except ValueError:
        raise ValueError(
            f"{QUIET_WINDOW_ENV} must be a number of seconds, got {raw!r}"
        ) from None
    if not math.isfinite(value) or value <= 0:
        raise ValueError(
            f"{QUIET_WINDOW_ENV} must be a positive number of seconds, got {raw!r}"
        )
    return value


def is_probe_file(name: str) -> bool:
    """Return True if *name* is a clock probe created by this module."""

    return name.startswith(PROBE_PREFIX) and name.endswith(PROBE_SUFFIX)


def server_now(directory: str) -> float:
    """Return the file-server time for *directory* using a temporary probe file.

    The probe is created, closed, stat'ed and removed. Failure to create or stat
    it raises, so an unwritable input folder fails the refresh visibly.
    """

    name = f"{PROBE_PREFIX}{os.getpid()}_{uuid.uuid4().hex}{PROBE_SUFFIX}"
    path = os.path.join(directory, name)
    try:
        with open(path, "xb") as handle:
            handle.write(b"ARTEMIS clock probe")
        return os.stat(path).st_mtime
    finally:
        try:
            os.remove(path)
        except FileNotFoundError:
            pass
        except OSError as exc:
            # A leftover probe is ignored by every scan and removed later.
            print(f"{get_datetime()} Could not remove clock probe {path}: {exc}")


def newest_mtime(directory: str) -> float | None:
    """Return the newest modification time of the entries in *directory*.

    Probe files are ignored. ``os.stat`` is used instead of the cached
    ``DirEntry.stat()`` because on Windows the directory listing can carry stale
    timestamps for files that are still open for writing.
    """

    with os.scandir(directory) as entries:
        names = [entry.name for entry in entries if not is_probe_file(entry.name)]

    newest: float | None = None
    for name in names:
        try:
            mtime = os.stat(os.path.join(directory, name)).st_mtime
        except FileNotFoundError:
            continue  # removed between listing and stat
        if newest is None or mtime > newest:
            newest = mtime
    return newest


def remove_stale_probes(directory: str, now: float,
                        max_age_s: float = STALE_PROBE_AGE_S) -> None:
    """Delete probe files older than *max_age_s* left behind by a crash."""

    with os.scandir(directory) as entries:
        names = [entry.name for entry in entries if is_probe_file(entry.name)]
    for name in names:
        path = os.path.join(directory, name)
        try:
            if now - os.stat(path).st_mtime > max_age_s:
                os.remove(path)
        except FileNotFoundError:
            continue
        except OSError as exc:
            print(f"{get_datetime()} Could not remove stale clock probe {path}: {exc}")


def wait_for_quiet_directory(
    directory: str,
    quiet_window_s: float,
    *,
    clock: Callable[[str], float] = server_now,
    sleep: Callable[[float], None] = time.sleep,
) -> None:
    """Block until nothing in *directory* was modified for *quiet_window_s*.

    Returns immediately when the newest entry is already old enough. Otherwise
    it sleeps for the remaining time and checks again, so every new arrival
    restarts the window. The probe time is taken before the folder scan; an
    entry that is newer than the probe therefore restarts the full window.
    """

    if quiet_window_s <= 0:
        raise ValueError("quiet_window_s must be positive")

    cleaned = False
    waited = False
    while True:
        now = clock(directory)
        if not cleaned:
            remove_stale_probes(directory, now)
            cleaned = True
        newest = newest_mtime(directory)
        if newest is None:
            return
        age = max(now - newest, 0.0)
        if age >= quiet_window_s:
            if waited:
                print(
                    f"{get_datetime()} Input folder quiet for {age:.1f} s; continuing."
                )
            return
        remaining = quiet_window_s - age
        print(
            f"{get_datetime()} Input folder changed {age:.1f} s ago; waiting "
            f"{remaining:.1f} s for a {quiet_window_s:g} s quiet period..."
        )
        waited = True
        sleep(remaining)
