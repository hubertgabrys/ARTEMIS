import os
import time

import pytest

from artemis_preprocessing.io import quiet_period
from artemis_preprocessing.io.quiet_period import (
    DEFAULT_QUIET_WINDOW_S,
    QUIET_WINDOW_ENV,
    is_probe_file,
    newest_mtime,
    quiet_window_from_env,
    remove_stale_probes,
    server_now,
    wait_for_quiet_directory,
)

# Fixed synthetic "server time" so tests do not depend on the local clock.
NOW = 1_700_000_000.0


def touch(path, mtime):
    path.write_bytes(b"synthetic")
    os.utime(path, (mtime, mtime))
    return path


def probe_name(tag="test"):
    return f"{quiet_period.PROBE_PREFIX}{tag}{quiet_period.PROBE_SUFFIX}"


class FakeServer:
    """Fake server clock and sleep; optional hooks simulate files arriving."""

    def __init__(self, start=NOW, on_sleep=None):
        self.now = start
        self.sleeps = []
        self.on_sleep = on_sleep or []

    def clock(self, _directory):
        return self.now

    def sleep(self, seconds):
        self.sleeps.append(seconds)
        self.now += seconds
        if self.on_sleep:
            self.on_sleep.pop(0)(self.now)


def test_quiet_window_defaults_to_fifteen_seconds():
    assert DEFAULT_QUIET_WINDOW_S == 15.0
    assert quiet_window_from_env({}) == 15.0
    assert quiet_window_from_env({QUIET_WINDOW_ENV: "  "}) == 15.0


def test_quiet_window_reads_configured_value():
    assert quiet_window_from_env({QUIET_WINDOW_ENV: "20"}) == 20.0
    assert quiet_window_from_env({QUIET_WINDOW_ENV: " 7.5 "}) == 7.5


@pytest.mark.parametrize("raw", ["0", "-1", "abc", "nan", "inf", "15s"])
def test_quiet_window_rejects_invalid_values(raw):
    with pytest.raises(ValueError, match=QUIET_WINDOW_ENV):
        quiet_window_from_env({QUIET_WINDOW_ENV: raw})


def test_server_now_returns_probe_mtime_and_removes_probe(tmp_path):
    before = time.time()
    stamp = server_now(str(tmp_path))
    after = time.time()

    assert before - 2 <= stamp <= after + 2  # local folder: server clock == local clock
    assert list(tmp_path.iterdir()) == []


def test_server_now_fails_visibly_for_missing_folder(tmp_path):
    with pytest.raises(FileNotFoundError):
        server_now(str(tmp_path / "missing"))


def test_newest_mtime_uses_newest_entry_and_ignores_probes(tmp_path):
    touch(tmp_path / "MR_1.dcm", NOW - 30)
    touch(tmp_path / "CT_2.dcm", NOW - 12)
    touch(tmp_path / probe_name(), NOW)

    assert is_probe_file(probe_name())
    assert not is_probe_file("CT_2.dcm")
    assert newest_mtime(str(tmp_path)) == pytest.approx(NOW - 12)


def test_newest_mtime_of_empty_folder_is_none(tmp_path):
    touch(tmp_path / probe_name(), NOW)
    assert newest_mtime(str(tmp_path)) is None


def test_remove_stale_probes_keeps_recent_probes_and_data(tmp_path):
    stale = touch(tmp_path / probe_name("stale"), NOW - 120)
    recent = touch(tmp_path / probe_name("recent"), NOW - 5)
    data = touch(tmp_path / "CT_1.dcm", NOW - 120)

    remove_stale_probes(str(tmp_path), NOW)

    assert not stale.exists()
    assert recent.exists()
    assert data.exists()


def test_quiet_folder_continues_without_waiting(tmp_path):
    touch(tmp_path / "CT_1.dcm", NOW - 15)
    server = FakeServer()

    wait_for_quiet_directory(str(tmp_path), 15, clock=server.clock, sleep=server.sleep)

    assert server.sleeps == []


def test_empty_folder_continues_without_waiting(tmp_path):
    server = FakeServer()

    wait_for_quiet_directory(str(tmp_path), 15, clock=server.clock, sleep=server.sleep)

    assert server.sleeps == []


def test_recent_write_waits_only_for_the_remaining_window(tmp_path):
    touch(tmp_path / "CT_1.dcm", NOW - 30)
    touch(tmp_path / "CT_2.dcm", NOW - 4)
    server = FakeServer()

    wait_for_quiet_directory(str(tmp_path), 15, clock=server.clock, sleep=server.sleep)

    assert server.sleeps == [pytest.approx(11)]


def test_arrival_during_wait_restarts_the_window(tmp_path):
    touch(tmp_path / "CT_1.dcm", NOW - 5)

    def late_slice(now):
        touch(tmp_path / "CT_2.dcm", now - 1)

    server = FakeServer(on_sleep=[late_slice])

    wait_for_quiet_directory(str(tmp_path), 15, clock=server.clock, sleep=server.sleep)

    assert server.sleeps == [pytest.approx(10), pytest.approx(14)]


def test_entry_newer_than_probe_waits_full_window(tmp_path):
    # A file stamped after the probe (written during the scan) must not be
    # treated as old; the full window applies.
    touch(tmp_path / "CT_1.dcm", NOW + 3)
    server = FakeServer()

    wait_for_quiet_directory(
        str(tmp_path), 15, clock=server.clock, sleep=server.sleep
    )

    assert server.sleeps == [pytest.approx(15), pytest.approx(3)]


def test_local_clock_offset_does_not_matter(tmp_path):
    # Files and probe share the server clock; a skewed workstation clock is never read.
    server_time = time.time() + 3600
    touch(tmp_path / "CT_1.dcm", server_time - 20)
    server = FakeServer(start=server_time)

    wait_for_quiet_directory(str(tmp_path), 15, clock=server.clock, sleep=server.sleep)

    assert server.sleeps == []


def test_real_probe_waits_for_recent_file(tmp_path):
    (tmp_path / "CT_1.dcm").write_bytes(b"synthetic")
    sleeps = []

    def fake_sleep(seconds):
        sleeps.append(seconds)
        # Age the file instead of really sleeping.
        stamp = os.stat(tmp_path / "CT_1.dcm").st_mtime - seconds - 1
        os.utime(tmp_path / "CT_1.dcm", (stamp, stamp))

    wait_for_quiet_directory(str(tmp_path), 15, sleep=fake_sleep)

    assert len(sleeps) == 1
    assert 0 < sleeps[0] <= 15
    assert [p.name for p in tmp_path.iterdir()] == ["CT_1.dcm"]


def test_non_positive_window_is_rejected(tmp_path):
    with pytest.raises(ValueError):
        wait_for_quiet_directory(str(tmp_path), 0)
