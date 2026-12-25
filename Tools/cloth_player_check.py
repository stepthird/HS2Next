"""
cloth_player_check.py - cloth in the built app player (Phase 7.1; the row ClothCheck.player).

Starts the app player itself, several times, and checks over real HTTP from outside the process, in real frames. For EK4 it also starts a headless Unity Editor through
Tools\\unity_batch.ps1 (BridgeServe: the app in play mode, Burst's JIT) and asks it the same. Python 3.14, standard library only, plus dotnet for the test plugins. Content:
the clothed SFW visual targets of Tools\\targets.json on plain rows (Idle_00, Chair_A), judged by numbers. No image is opened, shown or written.

Usage (the run_tests.ps1 row ClothCheck.player calls the first form):
    python -I Tools\\cloth_player_check.py --exe <path to HS2Next.exe> --project <project root> --out <dir> [--port 17979] [--editor-port 17978] [--timeout-min 110]
    more options: --only <sessions or check ids> (E, K, P, O, B, M; default all), --baseline-exe <the last build> (EW2), --probe-exe16 <exe> --probe-exe64 <exe> (EK5: builds with
                  CpuTargetsX64 16 and 64), --no-editor (EK4 not run), --steps 600, --measure-frames 400, --rounds 3, --gfx d3d11 | d3d12, --min-free-gb 8, --ram-wait-min 10,
                  --ready-timeout-min 12, --editor-ready-min 20
    -I ignores PYTHONUTF8, so the script sets its own stdout/stderr to UTF-8.

The settle of EK (the same in every process): scene.new, BR-Chan, physics and look off, Idle_00 at time 0 and speed 0, the scene's floor none, cloth.use of her top's renderer, cloth.settle
of --steps steps, scene.save with a fixed clock: the drape is the HNCS blob the scene names (res/<sha256>.bin, its name the SHA-256 of its bytes), the Present the vertices whose
offset exceeds 0.01 units (at least 100). bones.dump (exact doubles, root all) is read before the settle: the inputs of two processes are the same only when it agrees.

Sessions (one process at a time):
  E          a headless Editor (unity_batch -Method BridgeServe.Run -NoGraphics on --editor-port): the settle once (Burst JIT; cloth.status.burst must be true)
  K1-K3      -batchmode, no plugin: the settle, cloth.reset, the settle again (EK1p: the same drape twice in one player process)
  K16, K64   the probe builds (-batchmode, no plugin): the settle once
  O1, OF, O2 windowed 1920 x 1080, -noUi, Tests\\WetProbe's frames-only build, the frame cap off, illusion.hs2#10, BR-Chan and HERO107 standing 44 units away, no cloth: the frame
             (app.perf, --rounds of --measure-frames): O1 / O2 the last build (--baseline-exe), before and after B; OF this build
  B          windowed 1920 x 1080, -noUi, Tests\\ClothProbe (built against this player's Managed folder), the frame cap off, illusion.hs2#10, both targets: ED4, EW1, EW13, EW3, EW4,
             EW9, EW7 (the top), EW5, EW6, EW8, EW12, EW11, EW10, EY4p, EW7 (the p90 body suit Cybor#0 dressed on BR-Chan as her bottom); C's
             Tests\\Plugins\\ClothProbe is staged beside (Tools\\plugins.ps1 against the player's Managed folder) for EY4p
  M          the same player with Burst's runtime switch --burst-disable-compilation: ED4m (the managed side) and EW14 (EW7's step as managed code)
Checks:
  EK2   K1-K3 equal; EK4 E against K1 when bones.dump agrees (else WARN naming the bones and the largest difference); EK5 K16 against K64 (and K1). A difference in EK4 or EK5 is a
        named finding (WARN): the promise narrows to one compiled form (spec 11.2)
  ED4   burst: enabled in the player log, cloth.status.burst true, BurstCompiler.IsEnabled, the kernel's probe job's managed flag 0, its control 1; ED4m the reverse with the switch
  EW1   no cloth: ClothPart.Apply + LateApply <= 1 us a frame, 0 B (the heap against a known allocation), the part inactive, no cloth or jump stage
  EW2   no cloth: the frame (OF) against the last build (O1, O2) <= +0.05 ms
  EW3   field bakes at 0.05 (both targets, Idle_00 and Chair_A, cloth.bake's ms) <= 350 ms; EW4 at 0.035 <= 900 ms
  EW5   self-collision's share of a settle step of BR-Chan's top (measured); EW6 the layers' share (her top over her inner top; measured)
  EW7   a settle step without self-collision (cloth.settle's ms / steps, the median of 5 rounds of 120 steps from cloth.reset): the top <= 5 ms; the p90 body suit <= 8.5 ms
  EW8   native bytes per instance <= 2 MB per 4,000 particles; a field at 0.05 <= 24 MB
  EW9   a still instance in a running scene: the frame against no instance (alternating rounds) <= +0.05 ms
  EW10  one live instance (the top): ClothChara.StepLive of a 1/60-s frame (8 substeps) <= 5 ms median
  EW11  the vertex port's write (ClothInstance.WritePort; measured)
  EW12  a settle end to end from a new pose: the field's ms + the steps' ms <= 350 + steps x 5 ms (the wall time beside it)
  EW13  PhysicsJumps.ResetNow with no instance: its extra cost over the stage resets called directly <= 0.05 ms
  EW14  EW7's step of the top as managed code (measured; NOT MEASURED when the switch does not take: the probe flag stays 0)
  EY4p  ICloth in the player: a sphere through AddCollider, following a node at the top's front, moves the settled top by > 0.02 units (EC11's bar); after its dispose
        the same settle gives the drape of before bit for bit (EY2's form), the particles read after 3 paused frames back bit for bit, and the solver's ends
        (copied by Tests\\ClothProbe in its handler of ICloth.Settled) bit-equal; physics and look off; Present: the top renderer's bone matrices a against c
  LOAD<s> the free RAM and the CPU load at the start of every timing session (the owner's jobs may load the machine; a time WARN under load is noted)

Outputs:
  <out>\\cloth_player_report.txt  first and last line "SUMMARY: N PASS, M FAIL", second line "WARN: K (ids)", then one line per check
  <out>\\cloth_player_check.json  details of every check
  <out>\\<session>\\player.log, userdata\\
Exit code: 0 every check passed (WARN allowed), 1 a check failed, 2 setup error, 3 aborted by the game gate. A time over its bar is WARN: the lead decides.
Ports: 17979 (players), 17978 (the Editor; 17989 = ClothTest.play, 17322 = interactive default). Always 127.0.0.1, never localhost.
"""
import argparse
import ctypes
import hashlib
import json
import math
import os
import shutil
import statistics
import struct
import subprocess
import sys
import threading
import time
import traceback
import types
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)        # python -I does not add the script's folder
from constraint_player_check import (Abort, Ctx, Results, SetupError, endpoint_pid_check, free_gb, game_processes, guard, log, move_aside, port_listeners,  # noqa: E402
                                     running_games, target_rel, CREATE_NO_WINDOW, T0, http)
from wet_player_check import ROW_IDLE, ab, frames_of, kill, new_map, read_log, stop, two, utc_now  # noqa: E402

BAR = {"EW1": 1.0, "EW2": 0.05, "EW3": 350.0, "EW4": 900.0, "EW7": 5.0, "EW7suit": 8.5, "EW8": 2.0 * 1024 * 1024, "EW8field": 24.0 * 1024 * 1024, "EW9": 0.05, "EW10": 5.0,
       "EW12field": 350.0, "EW12step": 5.0, "EW13": 0.05}
CLOCK = "2026-11-10T00:00:00Z"
ROW_CHAIR = {"group": 19, "category": 1, "no": 11}
TOP_PART, TOP_RENDERER = "clothes:top", "o_top_h2main_2_t_a"
INNER_PART = "clothes:innerTop"
SUIT_REF, SUIT_PATH, SUIT_PART, SUIT_RENDERER = "Cybor#0", "coord.clothes.bottom.item", "clothes:bottom", "Genesis8Female.Shape"
GUID = "stp3.test.clothplayerprobe"
PROBE_DIR, PROBE_PROJ = os.path.join("Tests", "ClothProbe"), "ClothPlayerProbe.csproj"
BURST_OFF = "--burst-disable-compilation"
MOVED = 0.01            # a drape vertex counts as moved past this offset (units)
MOVED_LEAST = 100
# EK4 judges only when the settle's inputs agree (the lead's refinement after 20261110-0540's re-run): bones that skin none of the inputs - the body renderer
# o_body_cf (101 bones), the head renderer o_head (43) and the top o_top_h2main_2_t_a (47), read from their bundles' m_Bones - may differ; they are listed.
NOT_INPUTS = ("cf_J_look_L", "cf_J_look_R")


def bad(r):
    return json.dumps(r, ensure_ascii=False)[:240]


# ---------------------------------------------------------------- the machine's load

class _FT(ctypes.Structure):
    _fields_ = [("lo", ctypes.c_ulong), ("hi", ctypes.c_ulong)]


def _times():
    i, k, u = _FT(), _FT(), _FT()
    ctypes.windll.kernel32.GetSystemTimes(ctypes.byref(i), ctypes.byref(k), ctypes.byref(u))
    f = lambda x: (x.hi << 32) | x.lo  # noqa: E731
    return f(i), f(k), f(u)


def cpu_load(seconds=2.0):
    try:
        i0, k0, u0 = _times()
        time.sleep(seconds)
        i1, k1, u1 = _times()
        total = (k1 - k0) + (u1 - u0)
        return 100.0 * (1.0 - (i1 - i0) / total) if total > 0 else None
    except Exception:
        return None


def load(R, letter):
    g, c = free_gb(), cpu_load()
    R.add("LOAD" + letter, "INFO", "at the start of session %s: free RAM %s GB, CPU load %s %%" % (letter, "?" if g is None else "%.1f" % g, "?" if c is None else "%.0f" % c),
          freeGb=g, cpu=c)


# ---------------------------------------------------------------- the test plugin and the players

def build_probe(a, out):
    """Tests\\ClothProbe against the player's own Managed folder, into <out>\\plugins\\<guid>. Returns the plugins folder."""
    managed = os.path.join(os.path.dirname(a.exe), "HS2Next_Data", "Managed")
    plugins = os.path.join(out, "plugins")
    target = os.path.join(plugins, GUID)
    os.makedirs(target, exist_ok=True)
    obj = os.path.join(out, "probe_obj") + os.sep
    cmd = ["dotnet", "build", os.path.join(a.project, PROBE_DIR, PROBE_PROJ), "-c", "Release", "-nologo", "-v", "q", "-o", target, "-p:PlayerManaged=" + managed,
           "-p:BaseIntermediateOutputPath=" + obj]
    p = subprocess.run(cmd, capture_output=True, timeout=300, creationflags=CREATE_NO_WINDOW)
    if p.returncode != 0:
        raise SetupError("the test plugin did not build: " + p.stdout.decode("utf-8", "replace")[-600:])
    shutil.copyfile(os.path.join(a.project, PROBE_DIR, "manifest.json"), os.path.join(target, "manifest.json"))
    return plugins


SERVICES_GUID, SERVICES_DIR = "stp3.test.clothprobe", os.path.join("Tests", "Plugins", "ClothProbe")


def stage_services_probe(a, plugins):
    """C's test plugin of the cloth services (ICloth), built by Tools\\plugins.ps1 against the player's own Managed folder and staged into the same plugins folder."""
    managed = os.path.join(os.path.dirname(a.exe), "HS2Next_Data", "Managed")
    tool = os.path.join(a.project, "Tools", "plugins.ps1")
    exe = shutil.which("pwsh") or shutil.which("powershell") or "powershell.exe"
    p = subprocess.run([exe, "-NoProfile", "-NonInteractive", "-File", tool, "-Build", os.path.join(a.project, SERVICES_DIR), "-Stage", plugins, "-ApiDir", managed],
                       capture_output=True, timeout=600, creationflags=CREATE_NO_WINDOW)
    if p.returncode != 0 or not os.path.isfile(os.path.join(plugins, SERVICES_GUID, "manifest.json")):
        raise SetupError("the cloth services' test plugin did not build or stage: %s" % (p.stdout + p.stderr).decode("utf-8", "replace")[-600:])


class Session(Ctx):
    def __init__(self, a, R, letter, port, exe=None):
        n = types.SimpleNamespace(**vars(a))
        n.port = port
        n.out = os.path.join(a.out, letter.lower())
        n.exe = exe or a.exe
        n.only = None
        n.attach = False
        super().__init__(n)
        self.R = R
        self.letter = letter
        self.key_a = self.key_b = None
        self.editor = False


def start(C, kind, deadline, extra=()):
    """Starts a player: kind A -batchmode, no plugin; B windowed 1920 x 1080, -noUi, Tests\\ClothProbe."""
    a = C.a
    move_aside(C.out)     # a session starts in a fresh folder: an earlier run's is moved aside (the newest such copy kept)
    os.makedirs(C.out, exist_ok=True)
    busy = port_listeners(C.port)
    if busy:
        raise SetupError("port %d is already in use (PID %s)" % (C.port, ", ".join(map(str, sorted(busy)))))
    settings = os.path.join(C.project, "Config", "settings.local.json")
    if not os.path.isfile(settings):
        raise SetupError("settings file not found: %s" % settings)
    if not os.path.isfile(C.exe):
        raise SetupError("exe not found: %s" % C.exe)
    ud, bo, logf = os.path.join(C.out, "userdata"), os.path.join(C.out, "bridge_out"), os.path.join(C.out, "player.log")
    ep = os.path.join(ud, "Bridge", "endpoint.json")
    if os.path.isfile(ep):
        os.remove(ep)
    env = dict(os.environ)
    env["HS2NEXT_PRIVATE_OFF"] = "1"
    env.pop("HS2NEXT_DATA_ROOT", None)
    args = [C.exe]
    si = subprocess.STARTUPINFO()
    if kind == "A":
        env["HS2NEXT_NO_PLUGINS"] = "1"
        args.append("-batchmode")
    else:
        env.pop("HS2NEXT_NO_PLUGINS", None)
        plugins = build_probe(a, C.out)
        stage_services_probe(a, plugins)
        si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        si.wShowWindow = 4   # SW_SHOWNOACTIVATE
        args += ["-noUi", "-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-window-mode", "windowed", "-pluginsDir", plugins]
    if a.gfx:
        args.append("-force-" + a.gfx)
    args += list(extra)
    args += ["-bridgePort", str(C.port), "-bridgeAllowQuit", "-settings", settings, "-cacheDir", os.path.join(C.project, "Cache"), "-userData", ud, "-bridgeOutputDir", bo, "-logFile", logf]
    C.info["commandLine"] = args
    log("session %s: starting the player: %s" % (C.letter, subprocess.list2cmdline(args)))
    t0 = time.time()
    C.proc = subprocess.Popen(args, cwd=os.path.dirname(C.exe), env=env, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                              creationflags=CREATE_NO_WINDOW, startupinfo=si)
    C.pid = C.proc.pid
    wait_ready(C, t0, min(deadline, t0 + a.ready_timeout_min * 60), logf, endpoint=ep)


def wait_ready(C, t0, limit, what, endpoint=None):
    """Waits for ping.appReady; with `endpoint` (a player's <userdata>/Bridge/endpoint.json, deleted before the launch) it must also name
    C.pid. An Editor session passes none: its C.pid is unity_batch's, which endpoint.json never names."""
    while True:
        if C.proc.poll() is not None:
            raise SetupError("session %s: the process exited with code %s before it was ready (see %s)" % (C.letter, C.proc.returncode, what))
        if C.aborted:
            raise SetupError("before the app was ready: " + C.aborted)
        try:
            if C.br.call({"cmd": "ping"}, timeout=5, check=False).get("appReady"):
                break
        except (OSError, http.client.HTTPException, ValueError, RuntimeError):
            pass
        if time.time() > limit:
            raise SetupError("session %s: not ready after %.0f s" % (C.letter, time.time() - t0))
        time.sleep(1.0)
    ready = time.time() - t0
    if endpoint:
        endpoint_pid_check(C, endpoint)
    with open(os.path.join(C.project, "Tools", "targets.json"), encoding="utf-8") as f:
        C.targets = json.load(f)
    p = C.call({"cmd": "ping"})
    C.R.add("SETUP" + C.letter, "PASS", "session %s ready in %.1f s (pid %s, port %d); api %s" % (C.letter, ready, C.pid, C.port, p.get("api")), readySeconds=round(ready, 2))


def start_editor(C, deadline):
    """A headless Editor serving the app (BridgeServe) through unity_batch, which takes the Unity lock and the free-RAM wait."""
    a = C.a
    os.makedirs(C.out, exist_ok=True)
    busy = port_listeners(C.port)
    if busy:
        raise SetupError("port %d is already in use (PID %s)" % (C.port, ", ".join(map(str, sorted(busy)))))
    env = dict(os.environ)
    env["HS2NEXT_PRIVATE_OFF"] = "1"
    env["HS2NEXT_NO_PLUGINS"] = "1"
    console = os.path.join(C.out, "unity_batch.console.txt")
    args = ["pwsh", "-NoProfile", "-NonInteractive", "-File", os.path.join(C.project, "Tools", "unity_batch.ps1"), "-Method", "BridgeServe.Run", "-NoQuit", "-NoGraphics",
            "-SkipOfflineCompile", "-StallMin", "0", "-LogName", "t71_clothcheck_editor", "-TimeoutMin", str(int(a.editor_ready_min + 20)),
            "-MethodArgs:-serveMinutes,%d,-bridgePort,%d" % (int(a.editor_ready_min + 15), C.port)]
    C.info["commandLine"] = args
    log("session E: starting a headless Editor: %s" % subprocess.list2cmdline(args))
    t0 = time.time()
    C.console = open(console, "w", encoding="utf-8")
    C.proc = subprocess.Popen(args, cwd=C.project, env=env, stdin=subprocess.DEVNULL, stdout=C.console, stderr=subprocess.STDOUT, creationflags=CREATE_NO_WINDOW)
    C.pid = C.proc.pid
    wait_ready(C, t0, min(deadline, t0 + a.editor_ready_min * 60), console)


def stop_editor(C):
    if C.proc is None:
        return
    if C.proc.poll() is None:
        try:
            C.br.call({"cmd": "app.quit", "code": 0}, timeout=30)
        except Exception as e:
            log("app.quit (Editor): %s" % e)
        try:
            code = C.proc.wait(240)
            C.R.add("QUITE", "PASS" if code == 0 else "WARN", "the Editor's serve ended: unity_batch exit code %s" % code)
        except subprocess.TimeoutExpired:
            subprocess.run(["taskkill", "/PID", str(C.proc.pid), "/T", "/F"], capture_output=True, creationflags=CREATE_NO_WINDOW)
            C.R.add("QUITE", "WARN", "the Editor did not end within 4 min of app.quit: its process tree was stopped by PID %s" % C.proc.pid)
    try:
        C.console.close()
    except Exception:
        pass


def kill_editor(C):
    if C.proc is not None and C.proc.poll() is None:
        subprocess.run(["taskkill", "/PID", str(C.proc.pid), "/T", "/F"], capture_output=True, creationflags=CREATE_NO_WINDOW)


def check_log(C):
    lines = read_log(C)
    exc = [l for l in lines if "Exception" in l]
    C.R.add("LOG" + C.letter, "FAIL" if exc else "PASS", "player.log %d lines; %d with 'Exception'%s" % (len(lines), len(exc), (" (first: %s)" % exc[0][:160]) if exc else ""), exceptions=exc[:20])


def burst_lines(C):
    return [l.strip() for l in read_log(C) if l.strip().startswith("burst: ")]


# ---------------------------------------------------------------- EK: one settle of BR-Chan's top

def key_of(reply):
    return reply.get("key") or reply["added"][0]["key"]


def drape_of(path):
    """The drape blobs a saved scene names: [(part, renderer, sha, moved, vertices)] in the order of the file; each blob's SHA-256 checked against its name."""
    out = []
    with zipfile.ZipFile(path) as z:
        doc = json.loads(z.read("scene.json").decode("utf-8"))
        rows = []

        def walk(o):
            if isinstance(o, dict):
                if "drape" in o and "part" in o and "renderer" in o:
                    rows.append(o)
                for v in o.values():
                    walk(v)
            elif isinstance(o, list):
                for v in o:
                    walk(v)
        walk(doc)
        for r in rows:
            name = r["drape"]
            data = z.read(name)
            sha = hashlib.sha256(data).hexdigest()
            if not name.endswith(sha + ".bin"):
                raise RuntimeError("%s: the blob's SHA-256 is %s" % (name, sha))
            if data[:4] != b"HNCS":
                raise RuntimeError("%s is no HNCS blob" % name)
            n = struct.unpack_from("<I", data, 8)[0]
            moved = 0
            for i in range(n):
                x, y, zz = struct.unpack_from("<3f", data, 12 + 12 * i)
                if math.sqrt(x * x + y * y + zz * zz) > MOVED:
                    moved += 1
            out.append((r["part"], r["renderer"], sha, moved, n))
    return out


def bones_of(C, k):
    r = C.call({"cmd": "bones.dump", "key": k, "root": "all"}, timeout=180)
    return {b["path"]: (tuple(b["lp"]), tuple(b["lq"]), tuple(b["ls"])) for b in r["bones"]}


def ek_scene(C):
    C.call({"cmd": "scene.new"})
    r = C.call({"cmd": "chara.load", "path": target_rel(C, "female"), "sex": "female"}, timeout=300)
    k = key_of(r)
    # the look off as well: the neck and eyes follow the camera over real frames, so with it on the pose a settle is requested at depends on how many
    # frames passed (the first run of 20261110-0540: the 1st settle of each process differed, the bones cf_J_Neck / cf_J_Head / cf_J_look_* moving)
    C.call({"cmd": "chara.motion", "key": k, "physics": False, "look": False})
    C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=0.0))
    C.call({"cmd": "cloth.set", "scope": "scene", "values": {"floor": "none"}})
    C.frames(10)
    return k


def ek_settle(C, k, tag, first):
    if first:
        C.call({"cmd": "cloth.use", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER})
    else:
        C.call({"cmd": "cloth.reset", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER})
    C.frames(2)
    r = C.call({"cmd": "cloth.settle", "key": k, "parts": [TOP_PART], "steps": C.a.steps, "wait": True}, timeout=900)
    inst = [x for x in r.get("instances") or [] if x.get("renderer") == TOP_RENDERER]
    if not inst:
        raise RuntimeError("cloth.settle: no row of %s: %s" % (TOP_RENDERER, bad(r)))
    s = C.call({"cmd": "scene.save", "name": "t71_clothcheck_%s" % tag, "overwrite": True, "thumb": "placeholder", "clock": CLOCK}, timeout=600)
    rows = drape_of(s["path"])
    try:
        os.remove(s["path"])
    except OSError:
        pass
    top = [x for x in rows if x[1] == TOP_RENDERER]
    if len(top) != 1:
        raise RuntimeError("the saved scene names %d drapes of %s (%s)" % (len(top), TOP_RENDERER, rows))
    return {"sha": top[0][2], "moved": top[0][3], "vertices": top[0][4], "steps": inst[0]["steps"], "settled": inst[0]["settled"], "ms": inst[0]["ms"]}


def ek_session(C, repeat):
    k = ek_scene(C)
    bones = bones_of(C, k)
    st = C.call({"cmd": "cloth.status"})
    runs = [ek_settle(C, k, C.letter.lower() + "_1", True)]
    if repeat:
        runs.append(ek_settle(C, k, C.letter.lower() + "_2", False))
    C.info["ek"] = {"bones": bones, "runs": runs, "burst": st.get("burst")}
    txt = "; ".join("settle %d: %d steps, settled %s, %.1f ms, drape %s, moved %d of %d" % (i + 1, x["steps"], x["settled"], x["ms"], x["sha"][:16], x["moved"], x["vertices"])
                    for i, x in enumerate(runs))
    same = len(set(x["sha"] for x in runs)) == 1
    ok = same and all(x["moved"] >= MOVED_LEAST for x in runs)
    if repeat:
        C.R.add("EK1p", "PASS" if ok else "FAIL", "session %s (cloth.status.burst %s): the same settle twice in one player process: %s. Bones read %d" % (C.letter, st.get("burst"), txt, len(bones)),
                runs=runs)
    else:
        C.R.add("EK" + C.letter, "PASS" if runs[0]["moved"] >= MOVED_LEAST else "FAIL", "session %s (cloth.status.burst %s): %s. Bones read %d" % (C.letter, st.get("burst"), txt, len(bones)),
                runs=runs)
    return C.info["ek"]


def bone_diffs(x, y):
    """The bones whose local position, rotation or scale differ, worst first: [(path, largest difference)]; and the paths one side lacks."""
    diffs = []
    for p in sorted(set(x) & set(y)):
        if x[p] != y[p]:
            d = max(abs(u - v) for a, b in zip(x[p], y[p]) for u, v in zip(a, b))
            diffs.append((p, d))
    diffs.sort(key=lambda t: -t[1])
    return diffs, sorted(set(x) ^ set(y))


# ---------------------------------------------------------------- session B

def frames_off(C):
    C.call({"cmd": "clothplayer.frames", "vsync": 0, "fps": -1})


def ed4(C, managed):
    r = C.call({"cmd": "clothplayer.burst"})
    st = C.call({"cmd": "cloth.status"})
    lines = burst_lines(C)
    want_line = "burst: managed" if managed else "burst: enabled"
    if managed:
        took = r["probeManaged"] == 1
        ok = took and r["switchedOff"] and r["controlManaged"] == 1 and not r["partBurst"] and st.get("burst") is False and want_line in lines
        cid = "ED4m"
    else:
        ok = (r["burstCompiler"] and r["probeManaged"] == 0 and r["controlManaged"] == 1 and r["kernelEnabled"] and r["partBurst"] and st.get("burst") is True and want_line in lines
              and not r["switchedOff"])
        took = True
        cid = "ED4"
    C.R.add(cid, "PASS" if ok else ("WARN" if managed and not took else "FAIL"),
            "%s: BurstCompiler.IsEnabled %s, the kernel's probe job's managed flag %s, its control %s, ClothBurst.Enabled %s, ClothPart.BurstEnabled %s, cloth.status.burst %s, the log's "
            "burst lines %s, %s on the command line %s%s" % ("Burst switched off" if managed else "the app player", r["burstCompiler"], r["probeManaged"], r["controlManaged"],
                                                            r["kernelEnabled"], r["partBurst"], st.get("burst"), lines, BURST_OFF, r["switchedOff"],
                                                            "" if took else ": the switch did not take (NOT MEASURED; a measurement build is the lead's call)"), raw=r)
    return took


def ew1(C):
    r = C.call({"cmd": "clothplayer.idle", "n": 400000, "keys": [C.key_a, C.key_b]})
    us, alloc, frames = r["usPerFrame"] - r["emptyLoopUs"], r["bytes"], r["frames"]
    good = r["allocationControl"] >= frames * 8 or r["controlCollections"] > 0
    none = alloc < frames // 4 and r["collections"] == 0
    clean = not r["active"] and r["charas"] == 0 and r["extraColliders"] == 0 and r["armedJumpStages"] == 0 and r["clothStages"] == 0 and r["keys"] == 2
    v = "FAIL" if not clean else ("PASS" if us <= BAR["EW1"] and none and good else "WARN")
    C.R.add("EW1", v, "no cloth: ClothPart.Apply + LateApply %.4f us a frame (the loop alone %.4f); the heap moved %d B over %d frames, %d collections; one 16-byte array a frame moves it %d B, "
            "%d collections; the part active %s, characters %d, plugin colliders %d, armed jump stages %d, cloth or jump stages on the two characters %d. Bars 1 us, 0 B"
            % (us, r["emptyLoopUs"], alloc, frames, r["collections"], r["allocationControl"], r["controlCollections"], r["active"], r["charas"], r["extraColliders"],
               r["armedJumpStages"], r["clothStages"]), raw=r)


def ew13(C):
    r = C.call({"cmd": "clothplayer.jump", "key": C.key_a, "n": 2000, "rounds": 7}, timeout=300)
    extra_ms = r["extraMedianUs"] / 1000.0
    present = r["dynamicBoneStages"] >= 1 and r["counted"] >= 2000 * 7 and r["clothStages"] == 0
    C.R.add("EW13", "FAIL" if not present else ("PASS" if extra_ms <= BAR["EW13"] else "WARN"),
            "PhysicsJumps.ResetNow on BR-Chan without cloth: %.3f us a call (rounds %s) against the stage resets called directly %.3f us (%s): extra %.4f ms (median of the rounds' "
            "differences); dynamic-bone stages %d, bust stages %d, calls counted by the rule %d. Bar 0.05 ms"
            % (r["viaRuleMedianUs"], r["viaRuleUs"], r["directMedianUs"], r["directUs"], extra_ms, r["dynamicBoneStages"], r["bustStages"], r["counted"]), raw=r)


def anime(C, k, row, t=0.0, speed=0.0):
    C.call(dict(row, cmd="chara.anime", key=k, time=t, speed=speed))


def ew3_4(C):
    rows, worst = [], {0.05: 0.0, 0.035: 0.0}
    bytes05 = []
    cached = 0
    for name, k in (("BR-Chan", C.key_a), ("HERO107", C.key_b)):
        for pose, row in (("Idle_00", ROW_IDLE), ("Chair_A", ROW_CHAIR)):
            anime(C, k, row)
            C.frames(5)
            for voxel in (0.05, 0.035):
                r = C.call({"cmd": "cloth.bake", "key": k, "voxel": voxel}, timeout=300)
                cached += 1 if r.get("cached") else 0
                worst[voxel] = max(worst[voxel], r["ms"])
                if voxel == 0.05:
                    bytes05.append(r["bytes"])
                rows.append("%s %s %.3f: %.1f ms, %d nodes, %.2f MB%s" % (name, pose, voxel, r["ms"], r["nodes"], r["bytes"] / 2.0 ** 20, " (cached)" if r.get("cached") else ""))
        anime(C, k, ROW_IDLE)
    C.frames(5)
    C.info["fieldBytes05"] = bytes05
    present = cached == 0 and len(rows) == 8
    C.R.add("EW3", "FAIL" if not present else ("PASS" if worst[0.05] <= BAR["EW3"] else "WARN"), "field bakes at 0.05 (cloth.bake): the slowest %.1f ms. Bar 350 ms. %s"
            % (worst[0.05], "; ".join(x for x in rows if " 0.050:" in x)))
    C.R.add("EW4", "FAIL" if not present else ("PASS" if worst[0.035] <= BAR["EW4"] else "WARN"), "field bakes at 0.035 (cloth.bake): the slowest %.1f ms. Bar 900 ms. %s"
            % (worst[0.035], "; ".join(x for x in rows if " 0.035:" in x)))


def use_top(C, on=True, mode=None):
    q = {"cmd": "cloth.use", "key": C.key_a, "part": TOP_PART, "renderer": TOP_RENDERER, "on": on}
    if mode:
        q["mode"] = mode
    return C.call(q, check=on)      # taking back a part that is not cloth is no error here


def ew9(C):
    a, b = C.key_a, C.key_b
    anime(C, a, ROW_IDLE, 0.0, 1.0)
    anime(C, b, ROW_IDLE, 0.0, 1.0)
    C.frames(30)
    st = []

    def off():
        use_top(C, False)
        C.frames(10)

    def on():
        r = use_top(C, True)
        st.append(sum(1 for x in r.get("instances") or [] if x.get("particles")))
        C.frames(10)
    off_m, on_m, d, offs, ons = ab(C, off, on)
    present = bool(st) and min(st) >= 1
    C.R.add("EW9", "FAIL" if not present else ("PASS" if d <= BAR["EW9"] else "WARN"),
            "a still instance (BR-Chan's top, undraped) in a running scene (both on Idle_00 at speed 1): the frame %.3f ms against %.3f with none: %+.4f ms (median of the rounds' "
            "differences; with %s, without %s; instances built per round %s). Bar +0.05 ms" % (on_m, off_m, d, ons, offs, st))
    anime(C, a, ROW_IDLE)
    anime(C, b, ROW_IDLE)
    C.frames(10)


def settle_rounds(C, part, renderer, rounds, steps):
    rows = []
    for _ in range(rounds):
        C.call({"cmd": "cloth.reset", "key": C.key_a, "part": part, "renderer": renderer})
        C.frames(2)
        r = C.call({"cmd": "cloth.settle", "key": C.key_a, "parts": [part], "steps": steps, "wait": True}, timeout=900)
        inst = [x for x in r.get("instances") or [] if x.get("renderer") == renderer]
        if not inst:
            raise RuntimeError("cloth.settle: no row of %s: %s" % (renderer, bad(r)))
        rows.append((inst[0]["ms"] / max(1, inst[0]["steps"]), inst[0]["steps"]))
    return statistics.median(x[0] for x in rows), rows


def ew7_top(C):
    use_top(C, True)
    C.frames(5)
    m, rows = settle_rounds(C, TOP_PART, TOP_RENDERER, 5, 120)
    C.info["ew7top"] = m
    st = C.call({"cmd": "cloth.status", "key": C.key_a, "part": TOP_PART})
    row = [x for x in st["rows"] if x.get("renderer") == TOP_RENDERER][0]
    C.R.add("EW7", "PASS" if m <= BAR["EW7"] else "WARN", "a settle step of BR-Chan's top (%d particles, self-collision off, n 8): %.3f ms median of 5 rounds of 120 steps (%s). Bar 5 ms"
            % (row["particles"], m, ", ".join("%.3f" % x[0] for x in rows)), rows=rows)


def ew5(C):
    C.call({"cmd": "cloth.set", "key": C.key_a, "part": TOP_PART, "renderer": TOP_RENDERER, "values": {"selfCollision": "on"}})
    try:
        on, rows = settle_rounds(C, TOP_PART, TOP_RENDERER, 3, 60)
    finally:
        C.call({"cmd": "cloth.set", "key": C.key_a, "part": TOP_PART, "renderer": TOP_RENDERER, "values": {"selfCollision": "off"}})
    off = C.info["ew7top"]
    share = (on - off) / on if on > 0 else 0.0
    C.R.add("EW5", "INFO", "self-collision's share of a settle step of BR-Chan's top: %.3f ms with it (3 rounds of 60 steps: %s), %.3f ms without (EW7): %.0f %% of the step. Measured (EN2)"
            % (on, ", ".join("%.3f" % x[0] for x in rows), off, 100 * share), on=on, off=off)


def ew6(C):
    parts = C.call({"cmd": "cloth.parts", "key": C.key_a})["parts"]
    inner = [p for p in parts if p.get("part") == INNER_PART and p.get("renderer")]
    if not inner:
        C.R.add("EW6", "WARN", "BR-Chan wears no %s with a skinned renderer (parts: %s): the layers' share is not measured" % (INNER_PART, sorted(set(p.get("part") for p in parts))))
        return
    C.call({"cmd": "cloth.use", "key": C.key_a, "part": INNER_PART})
    try:
        C.frames(5)
        withl, rows = settle_rounds(C, TOP_PART, TOP_RENDERER, 3, 120)
    finally:
        C.call({"cmd": "cloth.use", "key": C.key_a, "part": INNER_PART, "on": False})
        C.frames(5)
    off = C.info["ew7top"]
    share = (withl - off) / withl if withl > 0 else 0.0
    C.R.add("EW6", "INFO", "the layers' share of a settle step of BR-Chan's top over her inner top (%s, %d vertices): %.3f ms with it (3 rounds of 120 steps: %s), %.3f ms without (EW7): "
            "%.0f %% of the step. Measured (EN2)" % (", ".join(p["renderer"] for p in inner), sum(p.get("vertices", 0) for p in inner), withl, ", ".join("%.3f" % x[0] for x in rows), off,
                                                    100 * share), withLayers=withl, off=off)


def bytes_line(r):
    per = []
    worst = 0.0
    for x in r["instances"]:
        if x["particles"]:
            per4000 = x["bytes"] * 4000.0 / x["particles"]
            worst = max(worst, per4000)
            per.append("%s %s: %d particles, %.2f MB (graph %.2f, kernel %.2f), %.2f MB per 4,000 particles"
                       % (x["part"], x["renderer"], x["particles"], x["bytes"] / 2.0 ** 20, x["graphBytes"] / 2.0 ** 20, x["simBytes"] / 2.0 ** 20, per4000 / 2.0 ** 20))
    return worst, per


def ew8(C, label="EW8"):
    r = C.call({"cmd": "clothplayer.bytes", "key": C.key_a})
    worst, per = bytes_line(r)
    fields = C.info.get("fieldBytes05") or []
    fmax = max(fields + [r["fieldBytes"] if abs(r["fieldVoxel"] - 0.05) < 1e-6 else 0])
    ok = worst <= BAR["EW8"] and fmax <= BAR["EW8field"]
    present = bool(per) and fmax > 0
    C.R.add(label, "FAIL" if not present else ("PASS" if ok else "WARN"), "native memory: %s; the fields at 0.05 the largest %.2f MB (EW3's bakes: %s). Bars 2 MB per 4,000 particles, 24 MB"
            % ("; ".join(per), fmax / 2.0 ** 20, ", ".join("%.2f" % (x / 2.0 ** 20) for x in fields)), raw=r)


def ew12(C):
    anime(C, C.key_a, ROW_IDLE, 0.5, 0.0)     # a pose whose field is not cached
    C.frames(5)
    C.call({"cmd": "cloth.reset", "key": C.key_a, "part": TOP_PART, "renderer": TOP_RENDERER})
    C.frames(2)
    t0 = time.perf_counter()
    r = C.call({"cmd": "cloth.settle", "key": C.key_a, "parts": [TOP_PART], "wait": True}, timeout=1200)
    wall = (time.perf_counter() - t0) * 1000.0
    inst = [x for x in r.get("instances") or [] if x.get("renderer") == TOP_RENDERER][0]
    st = C.call({"cmd": "cloth.status", "key": C.key_a, "part": TOP_PART})
    row = [x for x in st["rows"] if x.get("renderer") == TOP_RENDERER][0]
    field = row.get("field") or {}
    compute = (field.get("ms") or 0.0) + inst["ms"]
    bar = BAR["EW12field"] + inst["steps"] * BAR["EW12step"]
    present = (field.get("ms") or 0) > 0 and inst["steps"] > 0
    C.R.add("EW12", "FAIL" if not present else ("PASS" if compute <= bar else "WARN"),
            "a settle of BR-Chan's top from a new pose (Idle_00 at 0.5), end to end: the field %.1f ms (voxel %s) + %d steps %.1f ms = %.1f ms (settled %s, max move %s); the command's wall time "
            "%.0f ms (over frames of the settle's main-thread budget). Bar 350 + steps x 5 = %.0f ms" % (field.get("ms") or 0.0, field.get("voxel"), inst["steps"], inst["ms"], compute,
                                                                                                          inst["settled"], inst.get("maxMove"), wall, bar), raw=inst, field=field)
    anime(C, C.key_a, ROW_IDLE)
    C.frames(5)


def ew11(C):
    r = C.call({"cmd": "clothplayer.port", "key": C.key_a, "part": TOP_PART, "n": 200}, timeout=300)
    C.R.add("EW11", "PASS" if r["renderVertices"] > 0 else "FAIL", "the vertex port's write of BR-Chan's top (%s, %d render vertices, %d particles): median %.3f ms, p95 %.3f, max %.3f over %d writes. "
            "Measured" % (r["mode"], r["renderVertices"], r["particles"], r["median"], r["p95"], r["max"], r["n"]), raw=r)


def ew10(C):
    use_top(C, True, "live")
    C.frames(10)
    C.call({"cmd": "scene.pause", "paused": True})
    try:
        C.frames(3)
        r = C.call({"cmd": "clothplayer.live", "key": C.key_a, "part": TOP_PART, "n": 180, "warm": 30}, timeout=300)
    finally:
        C.call({"cmd": "scene.pause", "paused": False})
    present = r["substepsLeast"] >= 1 and r["portWrites"] >= r["n"]
    C.R.add("EW10", "FAIL" if not present else ("PASS" if r["median"] <= BAR["EW10"] else "WARN"),
            "one live instance (BR-Chan's top, %d particles): a 1/60-s frame of substeps (ClothChara.StepLive) median %.3f ms, p95 %.3f, max %.3f over %d frames; substeps %d-%d a frame, "
            "port writes %d, dropped %d. Bar 5 ms" % (r["particles"], r["median"], r["p95"], r["max"], r["n"], r["substepsLeast"], r["substepsMost"], r["portWrites"], r["dropped"]), raw=r)
    use_top(C, True, "still")
    C.frames(5)


def ey4p(C):
    """EY4p: ICloth in the player through C's test plugin - a sphere following a node at the top's front moves the settled top, its dispose gives the drape back.
    The scene as EK's: physics and look off (the lead's ruling 08:39 after 20261110-0834). The lead's ruling 08:55 after the diagnostics (EN11: a still
    instance's X is skin(drape) from the bones at its last build or apply, so a read right after the reply depends on when Apply last ran): X is read at a
    defined point - the scene paused, 3 frames, then the read - and the solver's ends, copied by the row's probe in its handler of ICloth.Settled, must be
    bit-equal between a and c. Present: the top renderer's bone matrices read with the particles, a against c; when the particles are not back, the 10 that
    differ most with their weighted bones and those bones' differences."""
    k = C.key_a
    C.call({"cmd": "chara.motion", "key": k, "physics": False, "look": False})
    try:
        _ey4p(C, k)
    finally:
        C.call({"cmd": "scene.pause", "paused": False}, check=False)
        C.call({"cmd": "chara.motion", "key": k, "look": True}, check=False)


def _bone_diffs(sa, sc):
    """Per bone of the renderer: the largest absolute difference of its localToWorldMatrix between two reads."""
    out = []
    for x, y in zip(sa["bones"], sc["bones"]):
        out.append((max(abs(p - q) for p, q in zip(x["m"], y["m"])), x["name"]))
    return out


def _end_of(events):
    """The first Settled event that carries the instance's particles: (X, the event), else (None, the first event or {})."""
    for e in events:
        if e.get("x") is not None:
            return e["x"], e
    return None, (events[0] if events else {})


def _ey4p(C, k):
    use_top(C, True, "still")
    anime(C, k, ROW_IDLE)
    C.frames(5)
    skin_q = {"cmd": "clothplayer.skin", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER}
    C.call({"cmd": "clothplayer.ends.listen", "renderer": TOP_RENDERER})

    def settled(tag):
        C.call({"cmd": "cloth.reset", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER})
        C.frames(2)
        C.call({"cmd": "clothplayer.ends.take"})
        r = C.call({"cmd": "cloth.settle", "key": k, "parts": [TOP_PART], "steps": 120, "wait": True}, timeout=900)
        if not [x for x in r.get("instances") or [] if x.get("renderer") == TOP_RENDERER]:
            raise RuntimeError("cloth.settle: no row of %s: %s" % (TOP_RENDERER, bad(r)))
        # the defined point of the read (EN11): the clock paused, 3 frames, then X and the bones
        C.call({"cmd": "scene.pause", "paused": True})
        C.frames(3)
        pos = C.call({"cmd": "clothprobe.read", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "all": True})["positions"]
        skin = C.call(skin_q)
        C.call({"cmd": "scene.pause", "paused": False})
        end, ev = _end_of(C.call({"cmd": "clothplayer.ends.take"})["events"])
        sv = C.call({"cmd": "scene.save", "name": "t71_clothcheck_ey4p_" + tag, "overwrite": True, "thumb": "placeholder", "clock": CLOCK}, timeout=600)
        rows = [x for x in drape_of(sv["path"]) if x[1] == TOP_RENDERER]
        try:
            os.remove(sv["path"])
        except OSError:
            pass
        return pos, rows[0][2] if rows else None, skin, end, ev

    a_pos, a_sha, a_skin, a_end, a_ev = settled("a")
    far = max(range(len(a_pos)), key=lambda i: a_pos[i][2]) if a_pos else 0
    node = key_of(C.call({"cmd": "camera.add"}))
    C.call({"cmd": "obj.transform", "key": node, "pos": a_pos[far]})
    add = C.call({"cmd": "clothprobe.collider", "shape": "Sphere", "radius": 0.3, "follow": node})
    b_pos, b_sha, _, _, _ = settled("b")
    moved = max((math.dist(p, q) for p, q in zip(a_pos, b_pos)), default=0.0)
    rem = C.call({"cmd": "clothprobe.remove"})
    c_pos, c_sha, c_skin, c_end, c_ev = settled("c")
    back = max((math.dist(p, q) for p, q in zip(a_pos, c_pos)), default=-1.0)
    ends_ok = a_end is not None and c_end is not None and len(a_end) == len(c_end) > 0
    end_back = max((math.dist(p, q) for p, q in zip(a_end, c_end)), default=-1.0) if ends_ok else None
    bd = _bone_diffs(a_skin, c_skin)
    worst = max(bd, default=(0.0, None))
    differing = sorted((x for x in bd if x[0] > 0), reverse=True)
    ok = (bool(add.get("added")) and moved > 0.02 and rem.get("removed") == 1 and a_sha is not None and c_sha == a_sha and back == 0.0 and len(a_pos) == len(c_pos) > 0
          and ends_ok and end_back == 0.0)
    detail = ""
    listed = []
    if back != 0.0 and a_pos and len(a_pos) == len(c_pos):
        top = sorted(range(len(a_pos)), key=lambda i: -math.dist(a_pos[i], c_pos[i]))[:10]
        w = C.call(dict(skin_q, particles=top))
        names = [x["name"] for x in a_skin["bones"]]
        per_bone = dict((n, d) for d, n in bd)
        for p in w["particles"]:
            weighted = [(names[b] if 0 <= b < len(names) else "#%d" % b, wt) for b, wt in zip(p["bones"], p["weights"]) if wt > 0]
            listed.append({"particle": p["i"], "moved": math.dist(a_pos[p["i"]], c_pos[p["i"]]),
                           "bones": [{"bone": n, "weight": wt, "diff": per_bone.get(n)} for n, wt in weighted]})
        detail = "; the 10 particles that differ most: " + "; ".join(
            "#%d %.3g (%s)" % (x["particle"], x["moved"], ", ".join("%s w%.3f d%.3g" % (b["bone"], b["weight"], b["diff"] or 0.0) for b in x["bones"])) for x in listed)

    def ev_text(e):
        return "frame %s, main thread %s, sigDrape %s%s" % (e.get("frame"), e.get("mainThread"), e.get("sigDrape") or "-", (", " + e["error"]) if e.get("error") else "")
    C.R.add("EY4p", "PASS" if ok else "FAIL",
            "ICloth in the player (C's test plugin %s), physics and look off: a sphere r 0.3 following a node at the top's front (%s) added %s; it moves BR-Chan's settled "
            "top (120 steps) by %.4f (bar > 0.02; %d particles); removed %s; the same settle after the dispose: drape %s against %s before (%s), particles back by %s "
            "(read after 3 paused frames); the solver's ends at ICloth.Settled, a against c: %r (a: %s; c: %s). "
            "Present: the top renderer's bone matrices, read a against read c: largest difference %s (%s) over %d bones, %d differ%s%s"
            % (SERVICES_GUID, [round(v, 3) for v in a_pos[far]] if a_pos else None, add.get("added"), moved, len(a_pos), rem.get("removed"), (c_sha or "?")[:16], (a_sha or "?")[:16],
               "equal" if c_sha == a_sha else "DIFFERENT", back, end_back if ends_ok else "NOT READ", ev_text(a_ev), ev_text(c_ev), worst[0], worst[1], len(bd), len(differing),
               (" (" + ", ".join("%s %.3g" % (n, d) for d, n in differing[:10]) + ")") if differing else "", detail),
            moved=moved, shaBefore=a_sha, shaWith=b_sha, shaAfter=c_sha, back=back, endBack=end_back, boneDiffs=[{"bone": n, "diff": d} for d, n in bd], particles=listed)
    C.call({"cmd": "delete", "key": node}, check=False)


def ew7_suit(C):
    C.call({"cmd": "chara.edit.item", "key": C.key_a, "path": SUIT_PATH, "ref": SUIT_REF}, timeout=300)
    C.frames(10)
    parts = C.call({"cmd": "cloth.parts", "key": C.key_a})["parts"]
    rows = [p for p in parts if p.get("part") == SUIT_PART and p.get("renderer")]
    pick = [p for p in rows if p["renderer"] == SUIT_RENDERER] or sorted(rows, key=lambda p: -(p.get("vertices") or 0))[:1]
    if not pick:
        raise RuntimeError("no skinned renderer of %s after dressing %s: %s" % (SUIT_PART, SUIT_REF, bad(parts)))
    ren = pick[0]["renderer"]
    C.call({"cmd": "cloth.use", "key": C.key_a, "part": SUIT_PART, "renderer": ren})
    C.frames(5)
    m, srows = settle_rounds(C, SUIT_PART, ren, 3, 60)
    st = C.call({"cmd": "cloth.status", "key": C.key_a, "part": SUIT_PART})
    row = [x for x in st["rows"] if x.get("renderer") == ren][0]
    C.R.add("EW7", "PASS" if m <= BAR["EW7suit"] else "WARN", "a settle step of the p90 body suit (%s, %s: %d particles, self-collision off, n 8): %.3f ms median of 3 rounds of 60 steps (%s). "
            "Bar 8.5 ms" % (SUIT_REF, ren, row["particles"], m, ", ".join("%.3f" % x[0] for x in srows)), rows=srows)
    ew8(C, "EW8")


def run_b(C):
    new_map(C, no=10)
    two(C)
    frames_off(C)
    C.frames(60)
    # each step with the check ids it reports or that need it (EW5 and EW6 subtract EW7's median); the first id names the step
    steps = ((("ED4",), lambda c: ed4(c, False)), (("EW1",), ew1), (("EW13",), ew13), (("EW3", "EW4"), ew3_4), (("EW9",), ew9), (("EW7", "EW5", "EW6"), ew7_top),
             (("EW5",), ew5), (("EW6",), ew6), (("EW8",), ew8), (("EW12",), ew12), (("EW11",), ew11), (("EW10",), ew10), (("EY4P",), ey4p), (("EW7S", "EW7"), ew7_suit))
    for ids, fn in steps:
        if C.a.want("B") or any(C.a.want(i) for i in ids):
            guard(C, ids[0], fn)


def run_m(C):
    new_map(C, no=10)
    two(C)
    frames_off(C)
    C.frames(60)
    took = True

    def e(c):
        nonlocal took
        took = ed4(c, True)
    guard(C, "ED4m", e)
    if not took:
        C.R.add("EW14", "WARN", "NOT MEASURED: %s did not switch Burst off in this player (the probe job's managed flag stayed 0)" % BURST_OFF)
        return

    def ew14(c):
        use_top(c, True)
        c.frames(5)
        m, rows = settle_rounds(c, TOP_PART, TOP_RENDERER, 3, 30)
        burst = c.a.ew7top
        c.R.add("EW14", "INFO", "a settle step of BR-Chan's top as managed code (%s): %.3f ms median of 3 rounds of 30 steps (%s)%s. Measured (Z3: 19.3 ms)"
                % (BURST_OFF, m, ", ".join("%.3f" % x[0] for x in rows), "; %.1f x EW7's %.3f ms" % (m / burst, burst) if burst else ""), rows=rows)
    guard(C, "EW14", ew14)


# ---------------------------------------------------------------- reports and main

def write_reports(a, R, exit_code, started):
    n_pass, n_fail, n_warn = R.count("PASS"), R.count("FAIL"), R.count("WARN")
    summary = "SUMMARY: %d PASS, %d FAIL" % (n_pass, n_fail)
    warns = [x["id"] for x in R.items if x["verdict"] == "WARN"]
    lines = [summary, "WARN: %d%s" % (n_warn, (" (" + ", ".join(warns) + ")") if warns else ""), "cloth_player_check %s; exe %s; exit code %d; %.0f s" % (started, a.exe, exit_code, time.perf_counter() - T0)]
    for x in R.items:
        lines.append("%-7s %-4s  %s" % (x["id"], x["verdict"], x["text"]))
    lines.append(summary)
    with open(os.path.join(a.out, "cloth_player_report.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(a.out, "cloth_player_check.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"started": started, "exe": a.exe, "exitCode": exit_code, "summary": summary, "checks": R.items}, f, ensure_ascii=False, indent=1, default=str)


def judge_ek(a, R, ek):
    """EK2, EK4, EK5 from the sessions' settles."""
    k = [ek[x] for x in ("K1", "K2", "K3") if x in ek]
    if len(k) == 3:
        shas = [r["sha"] for e in k for r in e["runs"]]
        moved = min(r["moved"] for e in k for r in e["runs"])
        ok = len(set(shas)) == 1 and moved >= MOVED_LEAST
        R.add("EK2", "PASS" if ok else "FAIL", "the same settle of BR-Chan's top (%d steps) in three player processes, twice in each: %d drapes, %d distinct SHA-256 (%s); vertices moved > 0.01 at least %d"
              % (a.steps, len(shas), len(set(shas)), ", ".join(sorted(set(s[:16] for s in shas))), moved))
    elif a.session_on("K", ["EK2"]):
        R.add("EK2", "FAIL", "not judged: %d of the three player sessions gave a settle" % len(k))
    if "E" in ek and "K1" in ek:
        e, p = ek["E"], ek["K1"]
        diffs, missing = bone_diffs(e["bones"], p["bones"])
        se, sp = e["runs"][0]["sha"], p["runs"][0]["sha"]
        outside = [(pth, dd) for pth, dd in diffs if pth.rsplit("/", 1)[-1] in NOT_INPUTS]
        diffs = [(pth, dd) for pth, dd in diffs if pth.rsplit("/", 1)[-1] not in NOT_INPUTS]
        note = ("; %d bones that are no input of the settle differ (%s)" % (len(outside), ", ".join("%s %.3g" % (pth.rsplit("/", 1)[-1], dd) for pth, dd in outside))) if outside else ""
        if diffs or missing:
            R.add("EK4", "WARN", "inputs differ: bones.dump of the Editor and of the player disagree on %d of %d bones (%s)%s; the drapes %s (Editor) and %s (player) are therefore not a "
                  "JIT / AOT comparison" % (len(diffs), len(set(e["bones"]) & set(p["bones"])), ", ".join("%s %.3g" % (pth, d) for pth, d in diffs[:10]),
                                            ("; on one side only: %s" % missing[:10]) if missing else "", se[:16], sp[:16]), bones=diffs[:200], missing=missing[:200])
        elif not e.get("burst"):
            R.add("EK4", "WARN", "the Editor's cloth.status.burst is %s: its settle is not Burst's JIT; drapes %s (Editor) and %s (player)" % (e.get("burst"), se[:16], sp[:16]))
        elif se == sp:
            R.add("EK4", "PASS", "the Editor's Burst JIT and the player's AOT code: the same drape %s (%d bones read, the settle's inputs equal in both, vertices moved > 0.01: %d and %d)%s"
                  % (se[:16], len(e["bones"]), e["runs"][0]["moved"], p["runs"][0]["moved"], note))
        else:
            R.add("EK4", "WARN", "named finding: with the same inputs (%d bones equal) the Editor's Burst JIT gives the drape %s and the player's AOT code %s; the promise stays per compiled form"
                  % (len(e["bones"]), se[:16], sp[:16]))
    elif a.session_on("E", ["EK4"]) and not a.no_editor:
        R.add("EK4", "FAIL", "not judged: the Editor's settle %s, the player's %s" % ("E" in ek, "K1" in ek))
    elif a.no_editor:
        R.add("EK4", "WARN", "not run (--no-editor)")
    p16, p64 = ek.get("K16"), ek.get("K64")
    if p16 and p64:
        s16, s64 = p16["runs"][0]["sha"], p64["runs"][0]["sha"]
        same_in = not bone_diffs(p16["bones"], p64["bones"])[0]
        base = ek.get("K1", {}).get("runs", [{}])[0].get("sha")
        if s16 == s64:
            R.add("EK5", "PASS", "the probe builds with CpuTargetsX64 16 (SSE4) and 64 (AVX2): the same drape %s (this build's: %s; vertices moved > 0.01: %d)"
                  % (s16[:16], (base or "?")[:16], p16["runs"][0]["moved"]))
        else:
            R.add("EK5", "WARN", "named finding: CpuTargetsX64 16 gives %s, 64 gives %s (inputs %s; this build %s): the promise stays per CPU target"
                  % (s16[:16], s64[:16], "equal" if same_in else "differ", (base or "?")[:16]))
    elif a.session_on("P", ["EK5"]):
        R.add("EK5", "WARN", "not run: the probe builds were not given (--probe-exe16 %s, --probe-exe64 %s)" % (a.probe_exe16, a.probe_exe64))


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
    ap.add_argument("--port", type=int, default=17979)
    ap.add_argument("--editor-port", type=int, default=17978)
    ap.add_argument("--timeout-min", type=float, default=110)
    ap.add_argument("--only", default="")
    ap.add_argument("--baseline-exe", default=None)
    ap.add_argument("--probe-exe16", default=None)
    ap.add_argument("--probe-exe64", default=None)
    ap.add_argument("--no-editor", action="store_true")
    ap.add_argument("--steps", type=int, default=600)
    ap.add_argument("--measure-frames", type=int, default=400)
    ap.add_argument("--rounds", type=int, default=3)
    ap.add_argument("--gfx", choices=["d3d11", "d3d12"], default=None)
    ap.add_argument("--min-free-gb", type=float, default=8)
    ap.add_argument("--ram-wait-min", type=float, default=10)
    ap.add_argument("--ready-timeout-min", type=float, default=12)
    ap.add_argument("--editor-ready-min", type=float, default=20)
    a = ap.parse_args(argv)
    a.exe, a.project, a.out = os.path.abspath(a.exe), os.path.abspath(a.project), os.path.abspath(a.out)
    only = set(x.strip().upper() for x in a.only.split(",") if x.strip())
    a.want = lambda c: not only or c.upper() in only
    a.session_on = lambda letter, ids: not only or letter in only or bool(only & set(i.upper() for i in ids))
    a.ew7top = None
    os.makedirs(a.out, exist_ok=True)
    started = utc_now()
    R = Results()
    deadline = time.time() + a.timeout_min * 60
    exit_code = 0
    live = []
    stop_gate = threading.Event()
    gated = [False]
    ek = {}

    def stop_all(why):
        for C in live:
            C.aborted = why
            if C.editor:
                kill_editor(C)
            else:
                kill(C)

    def on_timeout():
        log("timed out after %.1f min" % a.timeout_min)
        stop_all("timed out after %.1f min (--timeout-min); the started process was killed" % a.timeout_min)

    def gate_poll():
        nonlocal exit_code
        while not stop_gate.wait(30):
            try:
                games = running_games()
            except Exception:
                continue
            if games:
                gated[0] = True
                exit_code = 3
                if not live:   # between sessions: no session reports the gate, so its line is written here
                    R.add("GATE", "WARN", "aborted by the game gate (%s): no further session is started" % ", ".join(games))
                stop_all("aborted by the game gate (%s)" % ", ".join(games))
                return

    watchdog = threading.Timer(a.timeout_min * 60, on_timeout)
    watchdog.daemon = True
    watchdog.start()
    threading.Thread(target=gate_poll, daemon=True).start()

    def wait_ram():
        need, end = a.min_free_gb, time.time() + a.ram_wait_min * 60
        g = free_gb()
        while g is not None and g < need and time.time() < end:
            log("free RAM %.1f GB < %.1f GB: waiting" % (g, need))
            time.sleep(15)
            g = free_gb()

    def session(letter, port, kind, body, exe=None, extra=(), timing=False):
        nonlocal exit_code
        if exit_code:
            return
        wait_ram()
        if gated[0]:
            R.add("GATE", "WARN", "session %s not started: the game gate tripped" % letter)
            exit_code = 3
            return
        if time.time() >= deadline:
            R.add("SETUP" + letter, "FAIL", "session %s not started: past --timeout-min" % letter)
            exit_code = 2
            return
        C = Session(a, R, letter, port, exe)
        live.append(C)
        if timing:
            load(R, letter)
        try:
            if kind == "E":
                C.editor = True
                start_editor(C, deadline)
            else:
                start(C, kind, deadline, extra)
            body(C)
            if kind == "E":
                stop_editor(C)
            else:
                stop(C)
        except SetupError as e:
            R.add("SETUP" + letter, "WARN" if gated[0] else "FAIL", str(e))
            if gated[0]:
                exit_code = 3
            elif kind != "E":       # the Editor's setup failing leaves EK4 unjudged (a FAIL line) but not the players' sessions
                exit_code = 2
        except Abort as e:
            if gated[0]:
                R.add("GATE", "WARN", str(e))
                exit_code = 3
            else:
                R.add("ABORT", "FAIL", "session %s stopped: %s" % (letter, e))
        finally:
            if kind == "E":
                kill_editor(C)
            else:
                kill(C)
                try:
                    check_log(C)
                except Exception as e:
                    R.add("LOG" + letter, "WARN", "player.log not read: %s" % e)
            live.remove(C)

    def ek_body(repeat):
        def body(C):
            def f(c):
                ek[c.letter] = ek_session(c, repeat)
            guard(C, "EK" + C.letter, f)
        return body

    def b_body(C):
        run_b(C)
        a.ew7top = C.info.get("ew7top")

    o_code = 0      # a failed frame session's exit code, applied at the end so the sessions after it still run
    try:
        gate_warning = game_processes()[1]
        if gate_warning:
            R.add("GATE", "WARN", gate_warning)
        games = running_games()
        if games:
            R.add("SETUP", "WARN", "the game gate: %s runs; no player row now" % ", ".join(games))
            exit_code = 3
        if a.session_on("E", ["EK4"]) and not a.no_editor:
            session("E", a.editor_port, "E", ek_body(False))
        if a.session_on("K", ["EK2", "EK4", "EK5"]):
            for letter in ("K1", "K2", "K3"):
                session(letter, a.port, "A", ek_body(True))
        if a.session_on("P", ["EK5"]):
            for bits, exe in (("16", a.probe_exe16), ("64", a.probe_exe64)):
                if exe:
                    session("K" + bits, a.port, "A", ek_body(False), exe=os.path.abspath(exe))
        judge_ek(a, R, ek)
        old1 = []
        if exit_code == 0 and a.baseline_exe and a.session_on("O", ["EW2"]):
            wait_ram()
            load(R, "O1")
            old1, c = frames_of(a, R, os.path.abspath(a.baseline_exe), "1", a.port, deadline, live, gated)
            o_code = max(o_code, c)
        this = []
        if exit_code == 0 and a.session_on("O", ["EW2"]):
            wait_ram()
            load(R, "OF")
            this, c = frames_of(a, R, a.exe, "F", a.port, deadline, live, gated)
            o_code = max(o_code, c)
        if exit_code == 0 and a.session_on("B", ["ED4", "EW1", "EW3", "EW4", "EW5", "EW6", "EW7", "EW8", "EW9", "EW10", "EW11", "EW12", "EW13", "EY4P", "EW7S"]):
            session("B", a.port, "B", b_body, timing=True)
        if exit_code == 0 and a.baseline_exe and a.session_on("O", ["EW2"]):
            wait_ram()
            load(R, "O2")
            old2, c = frames_of(a, R, os.path.abspath(a.baseline_exe), "2", a.port, deadline, live, gated)
            o_code = max(o_code, c)
            if this and old1 and old2:
                before = statistics.median(old1 + old2)
                d = statistics.median(this) - before
                R.add("EW2", "PASS" if d <= BAR["EW2"] else "WARN", "no cloth, the frame: this player %.3f ms (%s), the last build %.3f ms (before %s, after %s): %+.3f ms. Bar +0.05 ms"
                      % (statistics.median(this), this, before, old1, old2, d))
        elif exit_code == 0 and a.session_on("O", ["EW2"]):
            R.add("EW2", "WARN", "no last build (--baseline-exe): this player's frame with no cloth %s, not compared" % this)
        if exit_code == 0 and a.session_on("M", ["ED4", "EW14"]):
            session("M", a.port, "B", run_m, extra=(BURST_OFF,), timing=True)
    except Exception as e:
        R.add("RUN", "FAIL", "%s: %s" % (type(e).__name__, e), traceback=traceback.format_exc(limit=8))
    finally:
        stop_gate.set()
        watchdog.cancel()
        if exit_code == 0 and o_code:
            exit_code = o_code
        if exit_code == 0 and R.count("FAIL"):
            exit_code = 1
        write_reports(a, R, exit_code, started)
        log("SUMMARY: %d PASS, %d FAIL, %d WARN -> exit %d; report %s" % (R.count("PASS"), R.count("FAIL"), R.count("WARN"), exit_code, os.path.join(a.out, "cloth_player_report.txt")))
    return exit_code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
