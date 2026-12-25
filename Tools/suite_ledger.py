"""The suite's ledger: per row, the minutes over the stored runs of Tools/run_tests.ps1 and how often a row failed and then
passed when it ran again (a flake or a fix; the older summaries do not record the tree, newer ones carry a "Git:" line).

    python -I Tools/suite_ledger.py [--tests <Spike/out/tests>] [--out <file>] [--rows <pattern,...>] [--last 8] [--quiet]
    python -I Tools/suite_ledger.py --write-budgets Tools/test_budgets.json [--factor 1.5] [--min-minutes 1.0] [--median-of 5]

It reads every <tests>/<run id>/summary.md (run ids yyyyMMdd-HHmm, or yyyyMMdd-HHmmss since Phase 7.4a). A run's class is "quick"
when its Mode line has -Quick, else "other": a -Quick row may run a part of its groups, so its minutes are kept apart.
Per row it prints: the runs that list it, its FAIL count, its fail -> pass count (a FAIL whose next result of the same row,
within --rerun-hours, is a PASS; "same tree" when both summaries carry the same Git line), the median minutes of its last
--median-of passing results per class, and its last --last results (class letter, minutes, result).
The ledger is written to --out (default <tests>/ledger/suite_ledger.md, under the git-ignored run output) and printed; it stays on
this machine: the summaries' notes name card files. --write-budgets writes the runner's budget table instead (row id -> the
median minutes per class; Tools/run_tests.ps1 says "over budget" when a row takes longer than median x factor, at least
--min-minutes more than nothing). Standard library only. Exit 0; 2 when no summary was found.
"""
import argparse
import datetime
import fnmatch
import json
import os
import re
import statistics
import sys

RUN_ID = re.compile(r"^\d{8}-\d{4}(\d{2})?$")
ROW = re.compile(r"^\| (.+?) \| (PASS|FAIL|WARN|NOT RUN) \| ([\d.]+) \|")
HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)


def utf8():
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass


def shown(path):
    """A path as printed: relative to the project when inside it, else only its last two parts (no machine path on the console)."""
    p = os.path.abspath(path)
    try:
        rel = os.path.relpath(p, PROJECT)
    except ValueError:
        rel = None
    if rel and not rel.startswith(".."):
        return rel.replace("\\", "/")
    return "<...>/" + "/".join(p.replace("\\", "/").split("/")[-2:])


def run_time(run_id):
    fmt = "%Y%m%d-%H%M%S" if len(run_id) == 15 else "%Y%m%d-%H%M"
    return datetime.datetime.strptime(run_id, fmt)


def read_summary(path):
    """{mode, git, rows: [(test, result, minutes)]}; None when the file has no table."""
    mode, git, rows = "", "", []
    with open(path, encoding="utf-8-sig", errors="replace") as f:
        for line in f:
            line = line.rstrip("\r\n")
            if line.startswith("Mode: "):
                mode = line[6:]
            elif line.startswith("Git: "):
                git = line[5:].strip()
            else:
                m = ROW.match(line)
                if m:
                    rows.append((m.group(1).strip(), m.group(2), float(m.group(3))))
    return {"mode": mode, "git": git, "rows": rows} if rows else None


def load_runs(tests):
    runs = []
    if not os.path.isdir(tests):
        return runs
    for name in sorted(os.listdir(tests)):
        if not RUN_ID.match(name):
            continue
        p = os.path.join(tests, name, "summary.md")
        if not os.path.isfile(p):
            continue
        s = read_summary(p)
        if not s:
            continue
        s["id"] = name
        s["time"] = run_time(name)
        s["cls"] = "quick" if re.search(r"(^|\s)-Quick(\s|;|$)", s["mode"]) else "other"
        runs.append(s)
    runs.sort(key=lambda r: (r["time"], r["id"]))
    return runs


def ledger(runs, rerun_hours, median_of):
    rows = {}
    for r in runs:
        for test, res, minutes in r["rows"]:
            rows.setdefault(test, []).append((r, res, minutes))
    out = {}
    for test, hist in rows.items():
        fails = sum(1 for _, res, _ in hist if res == "FAIL")
        flips, same_tree = 0, 0
        for i in range(len(hist) - 1):
            (r0, res0, _), (r1, res1, _) = hist[i], hist[i + 1]
            if res0 == "FAIL" and res1 == "PASS" and (r1["time"] - r0["time"]).total_seconds() <= rerun_hours * 3600:
                flips += 1
                if r0["git"] and r0["git"] == r1["git"]:
                    same_tree += 1
        med = {}
        for cls in ("quick", "other"):
            vals = [m for r, res, m in hist if res == "PASS" and r["cls"] == cls][-median_of:]
            med[cls] = (statistics.median(vals), len(vals)) if vals else None
        out[test] = {"hist": hist, "fails": fails, "flips": flips, "sameTree": same_tree, "median": med}
    return out


def fmt_med(m):
    return "-" if not m else "%.1f (%d)" % m


def main():
    utf8()
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--tests", default=os.path.join(PROJECT, "Spike", "out", "tests"))
    ap.add_argument("--out", help="the ledger file (default <tests>/ledger/suite_ledger.md)")
    ap.add_argument("--rows", help="comma-separated row patterns (fnmatch), e.g. 'ChainTest*,Mono.*'")
    ap.add_argument("--last", type=int, default=8, help="results shown per row")
    ap.add_argument("--median-of", type=int, default=5, help="passing results per class in a median")
    ap.add_argument("--rerun-hours", type=float, default=24.0, help="a PASS this soon after a FAIL counts as fail -> pass")
    ap.add_argument("--quiet", action="store_true", help="print only where the ledger went")
    ap.add_argument("--write-budgets", metavar="JSON", help="write the runner's budget table instead of the ledger")
    ap.add_argument("--factor", type=float, default=1.5)
    ap.add_argument("--min-minutes", type=float, default=1.0)
    a = ap.parse_args()
    runs = load_runs(a.tests)
    if not runs:
        print("[suite_ledger] no summary.md under %s" % shown(a.tests))
        return 2
    data = ledger(runs, a.rerun_hours, a.median_of)
    pats = [p.strip() for p in (a.rows or "").split(",") if p.strip()]
    names = sorted(t for t in data if not pats or any(fnmatch.fnmatchcase(t, p) for p in pats))

    if a.write_budgets:
        doc = {
            "about": "Per-row time budgets of Tools/run_tests.ps1 (Phase 7.4a): a row over max(median x factor, median + minMinutes) gets an "
                     "'over budget' line in summary.md; it never changes a verdict. Medians of the last passing results per class "
                     "(quick: runs with -Quick, whose rows may run a part of their groups; other). Written by Tools/suite_ledger.py "
                     "--write-budgets; write it again after an integration -Quick and a -Full.",
            "written": datetime.datetime.now().strftime("%Y-%m-%d %H:%M"),
            "runs": "%s .. %s (%d summaries)" % (runs[0]["id"], runs[-1]["id"], len(runs)),
            "factor": a.factor,
            "minMinutes": a.min_minutes,
            "medianOf": a.median_of,
            "quick": {},
            "other": {},
        }
        for t in names:
            for cls in ("quick", "other"):
                m = data[t]["median"][cls]
                if m:
                    doc[cls][t] = round(m[0], 2)
        with open(a.write_budgets, "w", encoding="utf-8", newline="\n") as f:
            f.write(json.dumps(doc, indent=1, ensure_ascii=False) + "\n")
        print("[suite_ledger] budget table written to %s: %d quick and %d other medians from %d summaries" %
              (shown(a.write_budgets), len(doc["quick"]), len(doc["other"]), len(runs)))
        return 0

    lines = ["# Suite ledger (%d runs: %s .. %s)" % (len(runs), runs[0]["id"], runs[-1]["id"]), "",
             "Minutes per row over the stored runs of Tools/run_tests.ps1. fail->pass: a FAIL whose next result of the row within "
             "%g h is a PASS (a flake or a fix; 'same tree' when both summaries name the same Git line). Medians of the last %d "
             "passing results per class (q = a -Quick run, o = any other run); last: class, minutes, result." % (a.rerun_hours, a.median_of),
             "This file stays on this machine (the summaries' notes name card files).", "",
             "| row | runs | FAIL | fail->pass (same tree) | median q | median o | last |", "|---|---:|---:|---:|---:|---:|---|"]
    for t in names:
        d = data[t]
        last = ", ".join("%s%s %.1f%s" % (r["id"][4:8] + "-" + r["id"][9:], "q" if r["cls"] == "quick" else "o", m,
                                          "" if res == "PASS" else " " + res) for r, res, m in d["hist"][-a.last:])
        lines.append("| %s | %d | %d | %d (%d) | %s | %s | %s |" % (t, len(d["hist"]), d["fails"], d["flips"], d["sameTree"],
                                                               fmt_med(d["median"]["quick"]), fmt_med(d["median"]["other"]), last))
    text = "\n".join(lines) + "\n"
    out = a.out or os.path.join(a.tests, "ledger", "suite_ledger.md")
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    if not a.quiet:
        print(text)
    print("[suite_ledger] %d rows over %d runs written to %s; it stays on this machine (the summaries' notes name card files): "
          "do not commit or publish it" % (len(names), len(runs), shown(out)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
