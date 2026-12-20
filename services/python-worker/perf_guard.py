"""On-demand process metrics and cooperative limits for background work."""
import sys
import os
import subprocess
from pathlib import Path
import time
import threading

_sample_lock = threading.Lock()
_last_sample = None


def quiet_worker_threads():
    return min(2, os.cpu_count() or 1)


def configure_quiet_env():
    for key in ("OMP_NUM_THREADS", "OPENBLAS_NUM_THREADS", "MKL_NUM_THREADS"):
        os.environ.setdefault(key, "2")
    os.environ.setdefault("OPENCV_LOG_LEVEL", "ERROR")


def pace_step(step_index, every=4, sleep_sec=0.015):
    """Yield after each group of completed steps (one-based)."""
    if every > 0 and step_index > 0 and step_index % every == 0:
        time.sleep(sleep_sec)


def process_stats():
    rss = 0.0
    cpu = time.process_time()
    if sys.platform == "win32":
        import ctypes as ct
        from ctypes import wintypes as wt

        class MemoryCounters(ct.Structure):
            _fields_ = [
                ("cb", wt.DWORD), ("PageFaultCount", wt.DWORD),
                ("PeakWorkingSetSize", ct.c_size_t), ("WorkingSetSize", ct.c_size_t),
                ("quota_and_pagefile", ct.c_size_t * 6),
            ]

        kernel = ct.windll.kernel32
        kernel.GetCurrentProcess.restype = wt.HANDLE
        handle = wt.HANDLE(kernel.GetCurrentProcess())
        counters = MemoryCounters()
        counters.cb = ct.sizeof(counters)
        if ct.windll.psapi.GetProcessMemoryInfo(handle, ct.byref(counters), counters.cb):
            rss = counters.WorkingSetSize / (1024 ** 2)
        # FILETIME values count 100 ns intervals.
        created, exited, system, user = (ct.c_uint64() for _ in range(4))
        if kernel.GetProcessTimes(handle, ct.byref(created), ct.byref(exited),
                                  ct.byref(system), ct.byref(user)):
            cpu = (system.value + user.value) / 10_000_000
    global _last_sample
    with _sample_lock:
        now = time.monotonic()
        percent = 0.0
        if _last_sample and now > _last_sample[0]:
            percent = max(0.0, 100 * (cpu - _last_sample[1]) / (now - _last_sample[0]))
        _last_sample = now, cpu
    return dict(pid=os.getpid(), rss_mb=round(rss, 1), cpu_seconds=cpu, cpu_percent=round(percent, 1),
                quiet_threads=quiet_worker_threads())


_power_check = 0
_battery = False


def on_battery():
    global _power_check, _battery
    now = time.monotonic()
    if now >= _power_check:
        try:
            _battery = _read_battery()
        except (OSError, subprocess.SubprocessError, AttributeError, UnicodeError):
            _battery = False
        _power_check = now + 5
    return _battery


def _read_battery():
    if sys.platform == "win32":
        import ctypes
        status = (ctypes.c_ubyte * 12)()
        return bool(ctypes.windll.kernel32.GetSystemPowerStatus(ctypes.byref(status))
                    and (status[0] == 0 or status[3] == 1))
    if sys.platform == "darwin":
        return b"Battery Power" in subprocess.check_output(
            ["pmset", "-g", "batt"], timeout=2, stderr=subprocess.DEVNULL)
    if sys.platform.startswith("linux"):
        for path in Path("/sys/class/power_supply").glob("*/status"):
            try:
                if path.read_text().strip() == "Discharging":
                    return True
            except OSError:
                continue
    return False
