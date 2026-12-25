"""
alloc_player_check.py - the allocation checks that need a development player (Phase 7.4a; the row AllocCheck.devplayer).

A release player has no allocation counter (the profiler's GC.Alloc recorder is valid there but counts nothing), so RagdollCheck.player's RW7 and
ChainCheck.player's IT1a read the heap only, as INFO lines. This script runs their counted forms on a development player of the same sources
(PlayerBuild.BuildAppDevelopment, the row PlayerBuild.appdev): Tools/ragdoll_player_check.py --only RW7c and Tools/chain_player_check.py --only IT1c,
each in its own session (windowed 1920 x 1080, -noUi, the test plugins Tests/RagdollProbe + Tests/WetProbe, Tests/ChainProbe + Tests/ClothProbe, built
against the player's own Managed folder), and judges their two lines:
  RW7c  a live control; RagdollPart.Tick with every body woken: 0 allocations over 1,000 frames (the smallest of three windows); real frames with a body
        running: median at most the median without one, the control of 10 arrays a frame seen in both
  IT1c  a live control; ClothPart.Apply + LateApply with no chains: 0 allocations over 100,000 calls
Tests/ProbeKit/ProbeAllocMeter.cs is the counter (the main thread's "GC.Alloc" samples; a control of the same number of 16-byte arrays). Python 3.14,
standard library only, plus dotnet for the test plugins. Content: the clothed SFW targets of Tools/targets.json, numbers only, nothing rendered or saved.

Usage (the run_tests.ps1 row AllocCheck.devplayer):
    python -I Tools/alloc_player_check.py --exe <development player HS2Next.exe> --project <project root> --out <dir> [--port-r 18031] [--port-c 18032]
           [--timeout-min 30]
Outputs: <out>/alloc_player_report.txt (first and last line "SUMMARY: N PASS, M FAIL", one line per check), <out>/ragdoll, <out>/chain (the two
scripts' own reports). Exit code: 0 both PASS, 1 a check failed, 2 setup error, 3 aborted by the game gate (a child's exit 3).
Ports: 18031 and 18032 by default; always 127.0.0.1.
"""
import argparse
import os
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))


def line_of(report, cid):
    """(verdict, text) of a check's line in a player script's report, or None."""
    if not os.path.isfile(report):
        return None
    with open(report, encoding="utf-8-sig", errors="replace") as f:
        for l in f:
            parts = l.rstrip("\n").split(None, 2)
            if len(parts) >= 2 and parts[0] == cid:
                return parts[1], (parts[2] if len(parts) > 2 else "")
    return None


def fails_of(report):
    if not os.path.isfile(report):
        return []
    with open(report, encoding="utf-8-sig", errors="replace") as f:
        return [l.split(None, 1)[0] for l in f if len(l.split(None, 2)) >= 2 and l.split(None, 2)[1] == "FAIL"]


def main(argv):
    for s in (sys.stdout, sys.stderr):
        try:
            s.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError):
            pass
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--project", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--port-r", type=int, default=18031)
    ap.add_argument("--port-c", type=int, default=18032)
    ap.add_argument("--timeout-min", type=float, default=30)
    a = ap.parse_args(argv)
    a.exe, a.project, a.out = os.path.abspath(a.exe), os.path.abspath(a.project), os.path.abspath(a.out)
    os.makedirs(a.out, exist_ok=True)
    rows, code, t0 = [], 0, time.time()
    if not os.path.isfile(a.exe):
        rows.append(("SETUP", "FAIL", "no player: %s (build it with PlayerBuild.BuildAppDevelopment, the row PlayerBuild.appdev)" % a.exe))
        code = 2
    else:
        runs = (("RW7c", "ragdoll_player_check.py", "ragdoll", "ragdoll_player_report.txt",
                 ["--only", "RW7c", "--port", str(a.port_r), "--port-b", str(a.port_r), "--port-c", str(a.port_r)]),
                ("IT1c", "chain_player_check.py", "chain", "chain_player_report.txt", ["--only", "IT1c", "--port", str(a.port_c), "--no-editor"]))
        for cid, script, sub, rep, extra in runs:
            out = os.path.join(a.out, sub)
            report = os.path.join(out, rep)
            if os.path.isfile(report):
                os.remove(report)
            cmd = [sys.executable, "-I", os.path.join(HERE, script), "--exe", a.exe, "--project", a.project, "--out", out, "--timeout-min", str(a.timeout_min)] + extra
            print("[alloc_player_check] %s: %s" % (cid, subprocess.list2cmdline(cmd)), flush=True)
            try:
                p = subprocess.run(cmd, timeout=a.timeout_min * 60 + 120)
                rc = p.returncode
            except subprocess.TimeoutExpired:
                rc = 124
            got = line_of(report, cid)
            other = [x for x in fails_of(report) if x != cid]
            if rc == 3:
                rows.append((cid, "FAIL", "aborted by the game gate (exit 3): repeat later"))
                code = max(code, 3)
            elif got is None:
                rows.append((cid, "FAIL", "no %s line in %s (exit %s)" % (cid, report, rc)))
                code = max(code, 1)
            else:
                v, text = got
                rows.append((cid, v, text + ("; other FAIL lines of the session: %s" % ", ".join(other) if other else "")))
                if v != "PASS" or other:
                    code = max(code, 1)
    n_pass = sum(1 for r in rows if r[1] == "PASS")
    n_fail = sum(1 for r in rows if r[1] == "FAIL")
    summary = "SUMMARY: %d PASS, %d FAIL" % (n_pass, n_fail)
    with open(os.path.join(a.out, "alloc_player_report.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write(summary + "\n")
        f.write("alloc_player_check %s; exe %s; %.0f s\n" % (time.strftime("%Y-%m-%dT%H:%M:%S"), a.exe, time.time() - t0))
        for cid, v, text in rows:
            f.write("%-7s %-5s %s\n" % (cid, v, text))
        f.write(summary + "\n")
    print(summary, flush=True)
    return code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
