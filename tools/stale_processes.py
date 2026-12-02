#!/usr/bin/env python3
"""List the job processes that sessions left running (read-only).

Why: a headless Blender export finished its work on 2026-11-29 and then held one full core for three days, and about two
hundred log watchers of finished jobs stayed for up to a week. The cleanup rule was written down in three docs and nothing
showed the leftovers.

Usage:
    python tools/stale_processes.py            the list, the heavy jobs first
    python tools/stale_processes.py --brief    one line for the session-start banner, or nothing

Two kinds:
    heavy      a job at least 3 hours old that used a quarter of a core or more over its whole life
    watchers   `tail` and `grep` older than 24 hours: what is left of a log watch whose session moved on

A job is a headless Blender, a Python script, a test host, a dotnet, java or capture process. A Blender window is a person's, and an MCP
or language server belongs to a live session, so neither is listed. Being listed is a question to the owner, not a verdict: a long render is
heavy and may be wanted.

It stops nothing. End only what your own session started, by its process id, after you read its command line; ask the maintainer about the
rest. Exit 0 with or without findings, 2 when the process list cannot be read (Windows only).
"""
import argparse
import ctypes
import os
import re
import sys
import time

HEAVY_MIN_AGE_H = 3
HEAVY_MIN_CORES = 0.25      # CPU hours over age: the average share of one core
WATCHER_MIN_AGE_H = 24
WATCHER_BANNER_MIN = 20     # fewer than this cost nothing worth a line in every session

JOB = re.compile(r"^(blender|pythonw?[\d.]*|testhost[\w.]*|dotnet|java|nvidia-smi|presentmon[\w.-]*)\.exe$", re.I)
WATCHER = re.compile(r"^(tail|grep)\.exe$", re.I)
SERVICE = re.compile(r"mcp|--stdio|language[-_.]server|\blsp\b|debugpy|ipykernel|\bjedi\b|(?:^|[\s\\/\"]|_)server\.py\b", re.I)
HEADLESS = re.compile(r"(?:^|\s)(?:-b|--background)(?:\s|$)", re.I)
SESSION = re.compile(r"[\\/]claude[\\/][^\\/\s]+[\\/]([0-9a-f]{8})-[0-9a-f]{4}-", re.I)
WORKTREE = re.compile(r"\b([A-Z]:[\\/]repos[\\/][^\\/\s\"']+)", re.I)
WORK_FOLDER = re.compile(r"(_auto_workspace(?:[\\/][^\\/\s\"']+){1,2})", re.I)


def is_job(row):
    if not JOB.match(row["name"]) or SERVICE.search(row["cmd"]):
        return False
    return row["name"].lower() != "blender.exe" or bool(HEADLESS.search(row["cmd"]))


def classify(rows):
    """{'heavy': rows, 'watchers': rows} out of rows with pid, name, age_h, cpu_h, mb and cmd."""
    heavy = [r for r in rows if r["age_h"] >= HEAVY_MIN_AGE_H and r["cpu_h"] >= HEAVY_MIN_CORES * r["age_h"] and is_job(r)]
    watchers = [r for r in rows if r["age_h"] >= WATCHER_MIN_AGE_H and WATCHER.match(r["name"])]
    return {"heavy": sorted(heavy, key=lambda r: -r["cpu_h"]), "watchers": sorted(watchers, key=lambda r: -r["age_h"])}


def owner(cmd):
    """Who may own a process, read from the paths in its command line."""
    for pattern, shape in ((SESSION, "session {}"), (WORKTREE, "{}"), (WORK_FOLDER, "{}")):
        m = pattern.search(cmd)
        if m:
            return shape.format(m.group(1).replace("\\", "/"))
    return "unknown"


def brief(found):
    parts = []
    if found["heavy"]:
        top = found["heavy"][0]
        parts.append(f"{len(found['heavy'])} job(s) at least {HEAVY_MIN_AGE_H} h old and still busy, first {top['name']} {top['pid']}: "
                     f"{top['age_h']:.0f} h old, {top['cpu_h']:.0f} CPU hours")
    if len(found["watchers"]) >= WATCHER_BANNER_MIN:
        parts.append(f"{len(found['watchers'])} log watchers older than {WATCHER_MIN_AGE_H} h")
    if not parts:
        return ""
    return "LEFTOVER PROCESSES: " + "; ".join(parts) + ". Run python tools/stale_processes.py. End only what your session started; ask Mike about the rest."


def report(found):
    lines = []
    for r in found["heavy"]:
        lines.append(f"HEAVY {r['name']} pid {r['pid']}: {r['age_h']:.1f} h old, {r['cpu_h']:.1f} CPU hours, {r['mb']:.0f} MB, owner {owner(r['cmd'])}")
        lines.append("      " + r["cmd"][:300])
    if found["watchers"]:
        total = sum(r["mb"] for r in found["watchers"])
        lines.append(f"WATCHERS {len(found['watchers'])} tail and grep older than {WATCHER_MIN_AGE_H} h, {total:.0f} MB together, the oldest "
                     f"{found['watchers'][0]['age_h']:.0f} h. The first ten:")
        lines += [f"      pid {r['pid']} {r['age_h']:.0f} h {r['cmd'][:160]}" for r in found["watchers"][:10]]
    lines.append("This tool stops nothing. A listed job may be wanted: ask its owner." if lines else "no leftover processes")
    return "\n".join(lines)


# ---- the Windows process list, without a PowerShell start (about two seconds each) ------------------------------------------------

class _Entry(ctypes.Structure):
    _fields_ = [("dwSize", ctypes.c_uint32), ("cntUsage", ctypes.c_uint32), ("pid", ctypes.c_uint32), ("heap", ctypes.c_size_t),
                ("module", ctypes.c_uint32), ("threads", ctypes.c_uint32), ("parent", ctypes.c_uint32), ("pri", ctypes.c_long),
                ("flags", ctypes.c_uint32), ("exe", ctypes.c_wchar * 260)]


class _Memory(ctypes.Structure):
    _fields_ = [("cb", ctypes.c_uint32), ("faults", ctypes.c_uint32)] + [(n, ctypes.c_size_t) for n in (
        "peak_ws", "ws", "peak_paged", "paged", "peak_nonpaged", "nonpaged", "pagefile", "peak_pagefile", "private")]


class _UnicodeString(ctypes.Structure):
    _fields_ = [("length", ctypes.c_uint16), ("maximum", ctypes.c_uint16), ("buffer", ctypes.c_void_p)]


def _command_line(ntdll, handle):
    size = ctypes.c_uint32(0)
    ntdll.NtQueryInformationProcess(handle, 60, None, 0, ctypes.byref(size))        # 60: ProcessCommandLineInformation
    if not size.value:
        return ""
    raw = ctypes.create_string_buffer(size.value)
    if ntdll.NtQueryInformationProcess(handle, 60, raw, size, ctypes.byref(size)) != 0:
        return ""
    text = _UnicodeString.from_buffer(raw)
    return ctypes.wstring_at(text.buffer, text.length // 2) if text.buffer else ""


def list_processes():
    """Rows for every process of the job and watcher names that this user may read. OSError when Windows gives no list."""
    if os.name != "nt":
        raise OSError("the process list is read on Windows only")
    k32, ntdll, psapi = ctypes.WinDLL("kernel32", use_last_error=True), ctypes.WinDLL("ntdll"), ctypes.WinDLL("psapi")
    handle_t = ctypes.c_void_p
    k32.CreateToolhelp32Snapshot.restype = k32.OpenProcess.restype = handle_t
    k32.Process32FirstW.argtypes = k32.Process32NextW.argtypes = [handle_t, ctypes.POINTER(_Entry)]
    k32.CloseHandle.argtypes = [handle_t]
    k32.GetProcessTimes.argtypes = [handle_t] + [ctypes.POINTER(ctypes.c_uint64)] * 4
    psapi.GetProcessMemoryInfo.argtypes = [handle_t, ctypes.POINTER(_Memory), ctypes.c_uint32]
    ntdll.NtQueryInformationProcess.argtypes = [handle_t, ctypes.c_uint32, ctypes.c_void_p, ctypes.c_uint32, ctypes.POINTER(ctypes.c_uint32)]
    snap = k32.CreateToolhelp32Snapshot(2, 0)                                        # 2: TH32CS_SNAPPROCESS
    if snap in (None, ctypes.c_void_p(-1).value):
        raise OSError(f"no process snapshot (error {ctypes.get_last_error()})")
    now = time.time() * 1e7 + 116444736000000000                                     # Unix time as a Windows file time
    rows, entry = [], _Entry(dwSize=ctypes.sizeof(_Entry))
    try:
        more = k32.Process32FirstW(snap, ctypes.byref(entry))
        if not more:
            raise OSError(f"empty process snapshot (error {ctypes.get_last_error()})")
        while more:
            if JOB.match(entry.exe) or WATCHER.match(entry.exe):
                handle = k32.OpenProcess(0x1000, False, entry.pid)                   # 0x1000: PROCESS_QUERY_LIMITED_INFORMATION
                if handle:
                    born, died, kernel, user = (ctypes.c_uint64() for _ in range(4))
                    memory = _Memory(cb=ctypes.sizeof(_Memory))
                    if k32.GetProcessTimes(handle, *(ctypes.byref(t) for t in (born, died, kernel, user))):
                        psapi.GetProcessMemoryInfo(handle, ctypes.byref(memory), memory.cb)
                        rows.append({"pid": entry.pid, "name": entry.exe, "age_h": max(0.0, (now - born.value) / 3.6e10),
                                     "cpu_h": (kernel.value + user.value) / 3.6e10, "mb": memory.private / 2 ** 20, "cmd": _command_line(ntdll, handle)})
                    k32.CloseHandle(handle)
            more = k32.Process32NextW(snap, ctypes.byref(entry))
    finally:
        k32.CloseHandle(snap)
    return rows


def main(argv=None):
    parser = argparse.ArgumentParser(description="List the job processes that sessions left running. Stops nothing.")
    parser.add_argument("--brief", action="store_true", help="one line for the session-start banner, or nothing")
    args = parser.parse_args(argv)
    try:
        found = classify(list_processes())
    except OSError as error:
        print(f"ERROR: {error}", file=sys.stderr)
        return 2
    text = brief(found) if args.brief else report(found)
    if text:
        print(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
