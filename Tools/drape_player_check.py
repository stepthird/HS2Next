"""
drape_player_check.py - the drape tools in the built app player (Phase 7.2; the row DrapeCheck.player).

Starts the app player itself, several times, and checks over real HTTP from outside the process, in real frames. For DK2 it also starts a headless Unity Editor
through Tools\\unity_batch.ps1 (BridgeServe: the app in play mode, Burst's JIT) and asks it the same. Python 3.14, standard library only, plus dotnet for the test
plugin. Content: the clothed SFW visual targets of Tools\\targets.json on plain rows (Idle_00, Chair_A), judged by numbers. No image is opened, shown or written.

Usage (the run_tests.ps1 row DrapeCheck.player calls the first form):
    python -I Tools\\drape_player_check.py --exe <path to HS2Next.exe> --project <project root> --out <dir> [--port 17999] [--editor-port 17996] [--timeout-min 90]
    more options: --only <sessions or check ids> (E, K, O, B, U; default all), --baseline-exe <the last build> (DW2), --no-editor (DK2's Editor part not run),
                  --measure-frames 400, --rounds 3, --gfx d3d11 | d3d12, --min-free-gb 8, --ram-wait-min 10, --ready-timeout-min 12, --editor-ready-min 20;
                  a session-B check id also runs the step it depends on (DW4 for DW12, DW9, DW10, DW13, DW6/DW7; DW8 for DW11)
    -I ignores PYTHONUTF8, so the script sets its own stdout/stderr to UTF-8.

The drag of DK2 (the lead's ruling Q3: DK1's drag, S0-2's forward pull of BR-Chan's top, now DD1x; one cloth.drag with bone points): scene.new, BR-Chan, physics and look
off, Idle_00 at time 0 and speed 0, the scene's floor none, cloth.use of her top's renderer, then cloth.drag {at: cf_J_Spine01 + (0, 0, 3), path: (0, -0.25, 3.5),
(0, -0.5, 4) in that bone's space, radius 0.4, strength 0.8, stepsPer 30, relax true} (DN6: it commits at the relax's cap), scene.save with a fixed clock: the drape is the
HNCS blob the scene names (res/<sha256>.bin), the Present the vertices whose offset exceeds 0.01 units (at least 100). bones.dump (exact doubles) is read before the drag.

Sessions (one process at a time):
  E          a headless Editor (unity_batch -Method BridgeServe.Run -NoGraphics on --editor-port): the drag once (Burst JIT; cloth.status.burst must be true)
  K1-K3      -batchmode, no plugin: the drag, cloth.reset, the drag again (DK2p: the same drape twice in one player process)
  O1, OF, O2 windowed 1920 x 1080, -noUi, Tests\\WetProbe's frames-only build, the frame cap off, illusion.hs2#10, both targets 44 units away, no cloth: the frame
             (app.perf, --rounds of --measure-frames): O1 / O2 the last build (--baseline-exe), before and after B; OF this build
  B          windowed 1920 x 1080, -noUi, Tests\\DrapeProbe (built against this player's Managed folder), the frame cap off, illusion.hs2#10, both targets: DW1, DW4,
             DW12, DW9, DW10, DW13, DW6, DW7 on her own top; DW8, DW11 on DV1's masked outfit; then DV1p (HERO107 taken out)
  U          windowed 1920 x 1080 with the UI, Tests\\DrapeProbe, the frame cap off, illusion.hs2#10, both targets, BR-Chan's look off, the view on her chest, the drape
             tool driven through ui.input (synthetic events, one a frame): DW14, DW3, DW5
Checks (spec 17.2 DK2, 17.3 DW1-DW14; the methods the lead approved before any result, Q4):
  DK2   K1-K3 equal (six drapes, one SHA; DN6's commit at the cap included); the Editor's drape against K1's when bones.dump agrees on every input bone (7.1 EK4's rule:
        cf_J_Look_L / _R skin none of the inputs and are listed), else WARN naming the bones; a difference with equal inputs is a named finding (WARN)
  DW1   no cloth: ClothPart.Apply + LateApply <= 1 us a frame, 0 B (the heap against a known allocation), the part inactive, no cloth or jump stage
  DW2   no cloth: the frame (OF) against the last build (O1, O2) <= +0.05 ms
  DW3   a drag frame through the tool on BR-Chan's top: the median over the drag's frames of the LateUpdate phase's script time (SceneRuntime.LateApply: the session's
        steps and the port write) <= 10 ms; the frame's other phases, the steps a frame and the idle frames with the tool on printed
  DW4   the relax after DK2's drag: relax steps <= 120 and the relax's main-thread time (the LateUpdate phase over the frames where the session relaxes) <= 600 ms
  DW5   push and freeze stroke frames through the tool: per frame the tool's own stroke function (its target pick of the garment, then the brush and the port write;
        called by the probe inside the timed frame) + the frame's LateUpdate phase, median <= 2 ms per mode; the pick's share printed
  DW6   a re-settle Idle_00 t 0 -> 0.5 of BR-Chan's settled top: the field's ms + the steps' ms <= 1,350 ms (the wall time and resettle.last printed)
  DW7   the same to Chair_A from the drape: steps, settled, ms (measured, DN2)
  DW8   the body's coverage on DV1's masked outfit (cloth.masks all coverage, the top lifted by DV1's drag): the first refresh with its readback (measured), a second
        with the readback cached <= 100 ms
  DW9   cloth.weights timed in process: original <= 300 ms, body <= 300 ms, a reference top with its load <= 2,000 ms (each undone)
  DW10  cloth.flaps remove on the top with the field ready: the command over the bridge less the median round trip of cloth.inspect <= 100 ms (frames waited printed)
  DW11  a still drape with coverage on in a running scene (both on Idle_00 at speed 1): the frame against none (taken back), alternating rounds <= +0.05 ms
  DW12  a held session (an interactive drag on the top): the character's native bytes during it less before, plus the session's own native arrays, <= 2 x the
        instance's native bytes; the coverage textures' pixels x 4 B printed
  DW13  a field bake cancelled at the start of the frame after its request: the state cancelled in that frame (<= 1 frame); within 120 frames after the
        cancel Unity's allocated memory (Profiler.GetTotalAllocatedMemoryLong, where the bake's native arrays come from) has fallen by at least 70 % of the peak's
        rise over its value before the request, the field holds the bytes it held before the request (0 when none) and the character holds no bake object (the
        lead's ruling 2026-11-11 20:30, after T2's controls C1-C3: a scene's own drift and a one-time residue keep the total above "within 1 MB" in 7.2's player
        too). Present: the bake's peak above 1 MB. The old term (back within 1 MB of before the request within 350 ms, or never in the 10 s window) is printed
        as DW13i (INFO)
  DW14  hover moves over the top with the tool on: picks <= floor(seconds / 0.05) + 1; Present: picks > 0; the last surface pick's ms printed
  DV1p  (the lead's ruling) DV1's mosaic walk of Editor/MosaicTest_Drape.cs in the player with real frames, images in memory: BR-Chan alone, her top lifted and her bottom
        pulled down by fixed cloth.drag paths with the clock still, masks coverage; two walks (her own outfit; DV1's masked outfit: top illusion.hs2#2, bottom #3, the bra #1
        kept on), each a fresh BR-Chan, the idle row from time 0 with 180 stepped frames, then 20 moments 8 stepped frames apart; per
        moment the member o_mnpb from the best of nine directions at 16 units, 960 x 540: (a) 0 marker pixels in the footprint and the positive control > 0, at least 17
        judged of 20 (DV1's 30 of 36); (b) (the wide pass's coverage view is Editor-only) the pass enqueued with >= 1 group, the off / on difference on the group's grid:
        blocks > 0, 0 mixed cells, the changed share of the dilated footprint printed; per walk "short coverage moments: n of m" with the median and range of blocks (a
        moment is short when its blocks < 0.6 x the walk's median or the pass did not run; a short moment is a WARN line DV1p<walk>S and goes to the lead).
        73f (the wide mosaic follows what is visible): the probe counts the seeds itself on the pass's grid (MosaicTest_Seeds.SeededPixels' rule: theta 0.75 for
        the character's blended layers, k 0.25 for the surface members, a 3D member pixel seeds); blocks > 0 is required where a moment seeds and blocks == 0
        where it seeds nothing; every seeded member px covered; the short-moment median is over the moments that seed (one that seeds nothing is not short);
        at least one moment of the walk seeds
  LOAD<s> the free RAM and the CPU load at the start of every timing session (the owner's jobs may load the machine; a time WARN under load is noted)

Outputs:
  <out>\\drape_player_report.txt  first and last line "SUMMARY: N PASS, M FAIL", second line "WARN: K (ids)", then one line per check
  <out>\\drape_player_check.json  details of every check
  <out>\\<session>\\player.log, userdata\\
Exit code: 0 every check passed (WARN allowed), 1 a check failed, 2 setup error, 3 aborted by the game gate. A time over its bar is WARN: the lead decides.
Ports: 17999 (players), 17996 (the Editor; 17990 = DrapeTest.play, 17322 = interactive default). Always 127.0.0.1, never localhost.
"""
import argparse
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
from constraint_player_check import (Abort, Ctx, Results, SetupError, free_gb, game_processes, guard, log, move_aside, port_listeners, running_games,  # noqa: E402
                                     target_rel, CREATE_NO_WINDOW, T0)
from wet_player_check import ROW_IDLE, ab, frames_of, kill, new_map, stop, two, utc_now  # noqa: E402
from cloth_player_check import NOT_INPUTS, bone_diffs, bones_of, key_of, load, wait_ready, check_log, kill_editor, stop_editor  # noqa: E402

BAR = {"DW1": 1.0, "DW2": 0.05, "DW3": 10.0, "DW4steps": 120, "DW4": 600.0, "DW5": 2.0, "DW6": 1350.0, "DW8": 100.0, "DW9": 300.0, "DW9ref": 2000.0, "DW10": 100.0,
       "DW11": 0.05, "DW12": 2.0, "DW13": 350.0, "DW14": 0.05}
CLOCK = "2026-11-10T00:00:00Z"
ROW_CHAIR = {"group": 19, "category": 1, "no": 11}
TOP_PART, TOP_RENDERER = "clothes:top", "o_top_h2main_2_t_a"
GUID = "stp3.test.drapeplayerprobe"
PROBE_DIR, PROBE_PROJ = os.path.join("Tests", "DrapeProbe"), "DrapePlayerProbe.csproj"
MOVED = 0.01            # a drape vertex counts as moved past this offset (units)
MOVED_LEAST = 100
MEM_BACK = 1 << 20     # DW13i (INFO, the old term): Unity's allocated memory back within 1 MB of its value before the request
DW13_FRAMES, DW13_FALL = 120, 0.70   # DW13 (the lead's 20:30): within 120 frames after the cancel the total falls by >= 70 % of the peak's rise
SPINE = "cf_J_Spine01"
# DK1's drag (R's S02Drag in Editor/DrapeTest_Repeat.cs): S0-2's forward pull of the top, as one cloth.drag with points in cf_J_Spine01's space
DRAG_AT, DRAG_PATH = [0.0, 0.0, 3.0], [[0.0, -0.25, 3.5], [0.0, -0.5, 4.0]]
DRAG_RADIUS, DRAG_STRENGTH, DRAG_STEPS = 0.4, 0.8, 30


def bad(r):
    return json.dumps(r, ensure_ascii=False)[:240]


def med(v):
    return statistics.median(v) if v else 0.0


# ---------------------------------------------------------------- the test plugin and the players

def build_probe(a, out):
    """Tests\\DrapeProbe against the player's own Managed folder, into <out>\\plugins\\<guid>. Returns the plugins folder."""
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


def start(C, kind, deadline):
    """Starts a player: kind A -batchmode, no plugin; B windowed 1920 x 1080, -noUi, Tests\\DrapeProbe; U the same with the UI."""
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
        si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        si.wShowWindow = 4   # SW_SHOWNOACTIVATE
        args += ["-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-window-mode", "windowed", "-pluginsDir", plugins]
        if kind == "B":
            args.append("-noUi")
    if a.gfx:
        args.append("-force-" + a.gfx)
    args += ["-bridgePort", str(C.port), "-bridgeAllowQuit", "-settings", settings, "-cacheDir", os.path.join(C.project, "Cache"), "-userData", ud, "-bridgeOutputDir", bo, "-logFile", logf]
    C.info["commandLine"] = args
    log("session %s: starting the player: %s" % (C.letter, subprocess.list2cmdline(args)))
    t0 = time.time()
    C.proc = subprocess.Popen(args, cwd=os.path.dirname(C.exe), env=env, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                              creationflags=CREATE_NO_WINDOW, startupinfo=si)
    C.pid = C.proc.pid
    wait_ready(C, t0, min(deadline, t0 + a.ready_timeout_min * 60), logf, endpoint=ep)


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
            "-SkipOfflineCompile", "-StallMin", "0", "-LogName", "t72_drapecheck_editor", "-TimeoutMin", str(int(a.editor_ready_min + 20)),
            "-MethodArgs:-serveMinutes,%d,-bridgePort,%d" % (int(a.editor_ready_min + 15), C.port)]
    C.info["commandLine"] = args
    log("session E: starting a headless Editor: %s" % subprocess.list2cmdline(args))
    t0 = time.time()
    C.console = open(console, "w", encoding="utf-8")
    C.proc = subprocess.Popen(args, cwd=C.project, env=env, stdin=subprocess.DEVNULL, stdout=C.console, stderr=subprocess.STDOUT, creationflags=CREATE_NO_WINDOW)
    C.pid = C.proc.pid
    wait_ready(C, t0, min(deadline, t0 + a.editor_ready_min * 60), console)


# ---------------------------------------------------------------- DK2: DK1's drag of BR-Chan's top

def drape_of(path):
    """The drape blobs a saved scene names: [(part, renderer, sha, moved, vertices, version)] in the order of the file; each blob's SHA-256 checked against its name.
    HNCS version 1: "HNCS", u16 1, u16, u32 n, then n x 3 f32; version 2: "HNCS", u16 2, u16 sections, u32 n, then {u16 id, u32 length, payload} with id 1 the offsets."""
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
            version = struct.unpack_from("<H", data, 4)[0]
            n = struct.unpack_from("<I", data, 8)[0]
            at = 12
            if version == 2:
                sections = struct.unpack_from("<H", data, 6)[0]
                at = None
                pos = 12
                for _ in range(sections):
                    sid, length = struct.unpack_from("<HI", data, pos)
                    if sid == 1:
                        at = pos + 6
                    pos += 6 + length
                if at is None:
                    raise RuntimeError("%s: version 2 without offsets" % name)
            moved = 0
            for i in range(n):
                x, y, zz = struct.unpack_from("<3f", data, at + 12 * i)
                if math.sqrt(x * x + y * y + zz * zz) > MOVED:
                    moved += 1
            out.append((r["part"], r["renderer"], sha, moved, n, version))
    return out


def point(k, offset):
    return {"key": k, "bone": SPINE, "offset": offset}


def dk_scene(C):
    C.call({"cmd": "scene.new"})
    r = C.call({"cmd": "chara.load", "path": target_rel(C, "female"), "sex": "female"}, timeout=300)
    k = key_of(r)
    C.call({"cmd": "chara.motion", "key": k, "physics": False, "look": False})
    C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=0.0))
    C.call({"cmd": "cloth.set", "scope": "scene", "values": {"floor": "none"}})
    C.frames(10)
    return k


def drag_request(k):
    return {"cmd": "cloth.drag", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "at": point(k, DRAG_AT), "path": [point(k, p) for p in DRAG_PATH],
            "radius": DRAG_RADIUS, "strength": DRAG_STRENGTH, "stepsPer": DRAG_STEPS, "relax": True}


def dk_drag(C, k, tag, first):
    if first:
        C.call({"cmd": "cloth.use", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER})
    else:
        C.call({"cmd": "cloth.reset", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER})
    C.frames(2)
    r = C.call(drag_request(k), timeout=900)
    s = C.call({"cmd": "scene.save", "name": "t72_drapecheck_%s" % tag, "overwrite": True, "thumb": "placeholder", "clock": CLOCK}, timeout=600)
    rows = drape_of(s["path"])
    try:
        os.remove(s["path"])
    except OSError:
        pass
    top = [x for x in rows if x[1] == TOP_RENDERER]
    if len(top) != 1:
        raise RuntimeError("the saved scene names %d drapes of %s (%s)" % (len(top), TOP_RENDERER, rows))
    return {"sha": top[0][2], "moved": top[0][3], "vertices": top[0][4], "version": top[0][5], "steps": r.get("steps"), "relaxSteps": r.get("relaxSteps"),
            "settled": r.get("settled"), "centre": r.get("centre"), "movedCentre": r.get("moved")}


def dk_session(C, repeat):
    k = dk_scene(C)
    bones = bones_of(C, k)
    st = C.call({"cmd": "cloth.status"})
    runs = [dk_drag(C, k, C.letter.lower() + "_1", True)]
    if repeat:
        runs.append(dk_drag(C, k, C.letter.lower() + "_2", False))
    C.info["dk"] = {"bones": bones, "runs": runs, "burst": st.get("burst")}
    txt = "; ".join("drag %d: %s + relax %s steps, settled %s, centre %s moved %s, drape %s (v%s), moved %d of %d" % (
        i + 1, x["steps"], x["relaxSteps"], x["settled"], x["centre"], x["movedCentre"], x["sha"][:16], x["version"], x["moved"], x["vertices"]) for i, x in enumerate(runs))
    same = len(set(x["sha"] for x in runs)) == 1
    ok = same and all(x["moved"] >= MOVED_LEAST for x in runs)
    if repeat:
        C.R.add("DK2p", "PASS" if ok else "FAIL", "session %s (cloth.status.burst %s): the same drag twice in one player process: %s. Bones read %d" % (C.letter, st.get("burst"), txt, len(bones)),
                runs=runs)
    else:
        C.R.add("DK2" + C.letter, "PASS" if runs[0]["moved"] >= MOVED_LEAST else "FAIL", "session %s (cloth.status.burst %s): %s. Bones read %d" % (C.letter, st.get("burst"), txt, len(bones)),
                runs=runs)
    return C.info["dk"]


def judge_dk(a, R, dk):
    """DK2 from the sessions' drags (7.1 EK2 / EK4's form)."""
    k = [dk[x] for x in ("K1", "K2", "K3") if x in dk]
    if len(k) == 3:
        shas = [r["sha"] for e in k for r in e["runs"]]
        moved = min(r["moved"] for e in k for r in e["runs"])
        ok = len(set(shas)) == 1 and moved >= MOVED_LEAST
        R.add("DK2", "PASS" if ok else "FAIL", "DK1's drag of BR-Chan's top in three player processes, twice in each: %d drapes, %d distinct SHA-256 (%s); relax %s steps, settled %s; "
              "vertices moved > 0.01 at least %d" % (len(shas), len(set(shas)), ", ".join(sorted(set(s[:16] for s in shas))),
                                                     sorted(set(r["relaxSteps"] for e in k for r in e["runs"])), sorted(set(str(r["settled"]) for e in k for r in e["runs"])), moved))
    elif a.session_on("K", ["DK2"]):
        R.add("DK2", "FAIL", "not judged: %d of the three player sessions gave a drag" % len(k))
    if "E" in dk and "K1" in dk:
        e, p = dk["E"], dk["K1"]
        diffs, missing = bone_diffs(e["bones"], p["bones"])
        se, sp = e["runs"][0]["sha"], p["runs"][0]["sha"]
        outside = [(pth, dd) for pth, dd in diffs if pth.rsplit("/", 1)[-1] in NOT_INPUTS]
        diffs = [(pth, dd) for pth, dd in diffs if pth.rsplit("/", 1)[-1] not in NOT_INPUTS]
        note = ("; %d bones that are no input of the drag differ (%s)" % (len(outside), ", ".join("%s %.3g" % (pth.rsplit("/", 1)[-1], dd) for pth, dd in outside))) if outside else ""
        if diffs or missing:
            R.add("DK2j", "WARN", "inputs differ: bones.dump of the Editor and of the player disagree on %d of %d bones (%s)%s; the drapes %s (Editor) and %s (player) are therefore not a "
                  "JIT / AOT comparison" % (len(diffs), len(set(e["bones"]) & set(p["bones"])), ", ".join("%s %.3g" % (pth, d) for pth, d in diffs[:10]),
                                            ("; on one side only: %s" % missing[:10]) if missing else "", se[:16], sp[:16]), bones=diffs[:200], missing=missing[:200])
        elif not e.get("burst"):
            R.add("DK2j", "WARN", "the Editor's cloth.status.burst is %s: its drag is not Burst's JIT; drapes %s (Editor) and %s (player)" % (e.get("burst"), se[:16], sp[:16]))
        elif se == sp:
            R.add("DK2j", "PASS", "the Editor's Burst JIT and the player's AOT code: the same drape %s (%d bones read, the drag's inputs equal in both, vertices moved > 0.01: %d and %d)%s"
                  % (se[:16], len(e["bones"]), e["runs"][0]["moved"], p["runs"][0]["moved"], note))
        else:
            R.add("DK2j", "WARN", "named finding: with the same inputs (%d bones equal) the Editor's Burst JIT gives the drape %s and the player's AOT code %s; the promise stays per compiled form"
                  % (len(e["bones"]), se[:16], sp[:16]))
    elif a.session_on("E", ["DK2"]) and not a.no_editor:
        R.add("DK2j", "FAIL", "not judged: the Editor's drag %s, the player's %s" % ("E" in dk, "K1" in dk))
    elif a.no_editor:
        R.add("DK2j", "WARN", "not run (--no-editor)")


# ---------------------------------------------------------------- the probe's recorder

def rec_on(C, key, ticks=False):
    C.call({"cmd": "drapeplayer.rec", "on": True, "key": key, "ticks": ticks})


def rec_take(C):
    return C.call({"cmd": "drapeplayer.rec.take"}, timeout=60)


def rec_off(C):
    C.call({"cmd": "drapeplayer.rec", "on": False}, check=False)


def wait_idle(C, key, limit=180):
    """Frames until the character's drape session is over (cloth.inspect's session null); False after <limit> s."""
    end = time.time() + limit
    while time.time() < end:
        ins = C.call({"cmd": "cloth.inspect", "key": key})
        if not ins.get("session"):
            return True
        C.frames(5)
    return False


def frames_off(C):
    C.call({"cmd": "drapeplayer.frames", "vsync": 0, "fps": -1})


def anime(C, k, row, t=0.0, speed=0.0):
    C.call(dict(row, cmd="chara.anime", key=k, time=t, speed=speed))


def undo(C, label):
    """Undoes the newest entry when it is <label>; another entry undone by mistake is redone at once (the check's own steps must not undo the scene's)."""
    r = C.call({"cmd": "undo", "n": 1})
    if r.get("labels") != [label]:
        C.call({"cmd": "redo", "n": 1}, check=False)
        raise RuntimeError("undo expected the entry %s, found %s (redone)" % (label, r.get("labels")))
    return r


# ---------------------------------------------------------------- session B

def dw1(C):
    r = C.call({"cmd": "drapeplayer.idle", "n": 400000, "keys": [C.key_a, C.key_b]}, timeout=300)
    us, alloc, frames = r["usPerFrame"] - r["emptyLoopUs"], r["bytes"], r["frames"]
    good = r["allocationControl"] >= frames * 8 or r["controlCollections"] > 0
    none = alloc < frames // 4 and r["collections"] == 0
    clean = not r["active"] and r["charas"] == 0 and r["extraColliders"] == 0 and r["clothStages"] == 0 and r["keys"] == 2
    v = "FAIL" if not clean else ("PASS" if us <= BAR["DW1"] and none and good else "WARN")
    C.R.add("DW1", v, "no cloth: ClothPart.Apply + LateApply %.4f us a frame (the loop alone %.4f); the heap moved %d B over %d frames, %d collections; one 16-byte array a frame moves it %d B, "
            "%d collections; the part active %s, characters %d, plugin colliders %d, cloth or jump stages on the two characters %d. Bars 1 us, 0 B"
            % (us, r["emptyLoopUs"], alloc, frames, r["collections"], r["allocationControl"], r["controlCollections"], r["active"], r["charas"], r["extraColliders"], r["clothStages"]), raw=r)


def dw4(C):
    """DK2's drag (cloth.drag) on BR-Chan's top in session B: the relax's steps and main-thread time."""
    k = C.key_a
    C.call({"cmd": "cloth.use", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER})
    C.frames(3)
    C.call({"cmd": "cloth.bake", "key": k}, timeout=300)     # the field of the pose now, so the drag's frames are the session's
    C.frames(3)
    rec_on(C, k)
    try:
        r = C.call(drag_request(k), timeout=900)
        C.frames(3)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    sess = [x for x in rows if x.get("sess")]
    gesture = [x for x in sess if not x["sess"]["relaxing"]]
    relax = [x for x in sess if x["sess"]["relaxing"]]
    relax_ms = sum(x["late"] for x in relax)
    present = len(gesture) > 0 and r.get("steps", 0) > 0
    ok = r.get("relaxSteps", 999) <= BAR["DW4steps"] and relax_ms <= BAR["DW4"]
    C.R.add("DW4", "FAIL" if not present else ("PASS" if ok else "WARN"),
            "the relax after DK2's drag of BR-Chan's top (cloth.drag: %s steps, relax %s steps, settled %s, centre moved %s): the relax's main-thread time %.1f ms over %d frames (the "
            "LateUpdate phase where the session relaxes; median %.3f ms a frame); the gesture %d frames, median %.3f ms. Bars 120 steps, 600 ms"
            % (r.get("steps"), r.get("relaxSteps"), r.get("settled"), r.get("moved"), relax_ms, len(relax), med([x["late"] for x in relax]), len(gesture),
               med([x["late"] for x in gesture])), reply=r, relaxFrames=len(relax))
    C.info["dragged"] = True


def masks(C, k, **m):
    return C.call(dict(m, cmd="cloth.masks", key=k), timeout=120)


def masked_outfit(C):
    """DW8 and DW11's fixture: BR-Chan (key_a) in DV1's masked outfit (top illusion.hs2#2, bottom #3, the bra #1), whose top and bottom carry the game's
    body masks (her own carry none, so coverage acts as game there: R's finding, spec 10.2); the top and the bottom as cloth, the masks at coverage, the
    top lifted by DV1's fixed drag (radius 0.6, strength 1, cf_J_Spine01 (0, -0.5, 1) to (0, 1, 2.5), (0, 2.5, 2.5), 60 steps a point, relax)."""
    k = C.key_a
    for path, ref in DV1P_MASKED:
        C.call({"cmd": "chara.edit.item", "key": k, "path": path, "ref": ref}, timeout=300)
    C.frames(10)
    top, bottom = largest(C, k, TOP_PART), largest(C, k, "clothes:bottom")
    C.call({"cmd": "cloth.use", "key": k, "part": TOP_PART, "renderer": top})
    C.call({"cmd": "cloth.use", "key": k, "part": "clothes:bottom", "renderer": bottom})
    C.frames(3)
    C.call({"cmd": "cloth.bake", "key": k}, timeout=300)
    C.info["mtop"] = top
    C.info["mlift"] = {"cmd": "cloth.drag", "key": k, "part": TOP_PART, "renderer": top, "at": point(k, [0.0, -0.5, 1.0]),
                       "path": [point(k, [0.0, 1.0, 2.5]), point(k, [0.0, 2.5, 2.5])], "radius": 0.6, "strength": 1.0, "stepsPer": 60, "relax": True}


def dw8(C):
    k = C.key_a
    masked_outfit(C)
    masks(C, k, upper="coverage", lower="coverage", bra="coverage")
    b0 = C.call({"cmd": "drapeplayer.bytes", "key": k})
    # the first coverage texture comes with the first drape of the source garment (spec 10.2: undraped, the switch acts as game): the refresh at the
    # drag's commit is the first with a readback
    lift = C.call(C.info["mlift"], timeout=900)
    C.frames(3)
    b1 = C.call({"cmd": "drapeplayer.bytes", "key": k})
    masks(C, k, upper="off")
    r2 = masks(C, k, upper="coverage")
    b2 = C.call({"cmd": "drapeplayer.bytes", "key": k})
    m1, m2 = b1.get("masks") or {}, b2.get("masks") or {}
    cov = (r2.get("coverage") or {})
    states = {w: (cov.get(w) or {}).get("state") for w in ("upper", "lower", "bra")}
    revealed = {w: (cov.get(w) or {}).get("revealed") for w in ("upper", "lower", "bra")}
    texels = {w: (cov.get(w) or {}).get("texels") for w in ("upper", "lower", "bra")}
    tex = m2.get("textures") or []
    present = any(s == "coverage" for s in states.values()) and (m2.get("lastMs") or -1) >= 0 and bool(tex)
    C.info["textures"] = tex
    C.R.add("DW8", "FAIL" if not present else ("PASS" if m2["lastMs"] <= BAR["DW8"] else "WARN"),
            "the body's coverage on DV1's masked outfit (cloth.masks all coverage on the undraped garments: %.1f ms, no texture; then the top lifted by DV1's drag, moved %.3f): the "
            "refresh at the drag's commit %.1f ms with the first readback %.1f ms (measured); a second refresh (upper off and back) with the readback cached %.1f ms (bar 100 ms); states %s, "
            "revealed vertices %s, texels %s; textures %s; owned %s"
            % ((b0.get("masks") or {}).get("lastMs", -1), lift.get("moved", 0), m1.get("lastMs", -1), m1.get("readbackMs", -1), m2.get("lastMs", -1), states, revealed, texels,
               ", ".join("%s %dx%d %s" % (t["which"], t["w"], t["h"], t["format"]) for t in tex), m2.get("owned")), first=m1, second=m2, reply=r2)


def dw11(C):
    a, b = C.key_a, C.key_b
    anime(C, a, ROW_IDLE, 0.0, 1.0)
    anime(C, b, ROW_IDLE, 0.0, 1.0)
    C.frames(30)
    st = []

    top = C.info.get("mtop") or TOP_RENDERER

    def off():
        C.call({"cmd": "cloth.use", "key": a, "part": TOP_PART, "renderer": top, "on": False})
        C.frames(10)

    def on():
        undo(C, "Cloth")
        C.frames(10)
        ins = C.call({"cmd": "cloth.inspect", "key": a})
        cov = ((ins.get("coverage") or {}).get("upper") or {}).get("state")
        rows = [x for x in ins.get("rows") or [] if x.get("renderer") == top]
        st.append((len(rows), cov))
    off_m, on_m, d, offs, ons = ab(C, off, on)
    present = bool(st) and all(n == 1 and cov == "coverage" for n, cov in st)
    C.R.add("DW11", "FAIL" if not present else ("PASS" if d <= BAR["DW11"] else "WARN"),
            "a still drape (the masked outfit's top lifted by DV1's drag, DW8) with coverage on in a running scene (both on Idle_00 at speed 1): the frame %.3f ms against %.3f with the top taken back: %+.4f ms "
            "(median of the rounds' differences; with %s, without %s; the drape and the upper coverage per round %s). Bar +0.05 ms" % (on_m, off_m, d, ons, offs, st))
    anime(C, a, ROW_IDLE)
    anime(C, b, ROW_IDLE)
    C.frames(10)


def dw12(C):
    k = C.key_a
    C.call({"cmd": "cloth.bake", "key": k}, timeout=300)     # the field of the pose now: the session starts at once
    C.frames(3)
    before = C.call({"cmd": "drapeplayer.bytes", "key": k, "collect": True})
    inst = [x for x in before["instances"] if x["renderer"] == TOP_RENDERER]
    p = C.call({"cmd": "drapeplayer.press", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "mode": "drag", "bone": SPINE, "at": DRAG_AT, "radius": DRAG_RADIUS,
                "strength": DRAG_STRENGTH})
    try:
        during = {}
        end = time.time() + 20
        while time.time() < end:          # the session's arrays exist once it started (its request frame's inputs taken)
            C.frames(5)
            during = C.call({"cmd": "drapeplayer.bytes", "key": k, "collect": True})
            if (during.get("session") or {}).get("arrays", 0) > 0:
                break
    finally:
        C.call({"cmd": "drapeplayer.cancel", "key": k})
        C.frames(5)
    after = C.call({"cmd": "drapeplayer.bytes", "key": k, "collect": True})
    s = during.get("session") or {}
    ib = inst[0]["bytes"] if inst else 0
    native = during.get("total", before["total"]) - before["total"]
    cost = native + s.get("bytes", 0) + s.get("fieldBytes", 0)
    present = ib > 0 and s.get("arrays", 0) > 0 and not p.get("code")
    tex = C.info.get("textures") or []
    C.R.add("DW12", "FAIL" if not present else ("PASS" if cost <= BAR["DW12"] * ib else "WARN"),
            "a held session (an interactive drag of BR-Chan's top, the probe's press): the character's native bytes %d -> %d (%+d), the session's own native arrays %d B in %d arrays%s; "
            "the cost %d B against the instance's %d B (%.2f x; bar 2 x); after the cancel %d; the managed heap %+d B (collected, printed). The coverage textures: %s"
            % (before["total"], during.get("total", -1), native, s.get("bytes", 0), s.get("arrays", 0), (", its own field %d B" % s["fieldBytes"]) if s.get("ownsField") else "", cost, ib,
               cost / ib if ib else 0.0, after["total"], during.get("heap", before["heap"]) - before["heap"],
               "; ".join("%s %d x %d x 4 = %d B" % (t["which"], t["w"], t["h"], t["bytes"]) for t in tex) or "none"), press=p, session=s)


def dw9(C):
    k = C.key_a
    rows, worst = [], {}
    for source, bar in (("original", BAR["DW9"]), ("body", BAR["DW9"]), ("top", BAR["DW9ref"])):
        t = C.call({"cmd": "drapeplayer.timed", "command": "cloth.weights", "args": {"key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "source": source}}, timeout=300)
        reply = json.loads(t["reply"]) if t.get("reply") else {}
        rows.append((source, t["ms"], t["ok"], reply.get("changed"), reply.get("addedBones"), reply.get("dropped"), reply.get("meanDistance"), bar))
        worst[source] = (t["ms"], bar, t["ok"])
        if t["ok"]:
            undo(C, "Weights")
        C.frames(3)
    present = all(x[2] for x in rows)
    over = [s for s, (ms, bar, ok) in worst.items() if ms > bar]
    C.R.add("DW9", "FAIL" if not present else ("PASS" if not over else "WARN"),
            "the weight re-paint of BR-Chan's top (cloth.weights timed in process, each undone): %s. Bars 300 ms (original, body), 2,000 ms (a reference with its load)"
            % "; ".join("%s %.1f ms (ok %s, changed %s, bones added %s, dropped %s, mean distance %s)" % (s, ms, ok, ch, ab_, dr, md) for s, ms, ok, ch, ab_, dr, md, _ in rows), rows=rows)


def dw10(C):
    k = C.key_a
    C.call({"cmd": "cloth.bake", "key": k}, timeout=300)
    C.frames(3)
    rts = []
    for _ in range(5):
        t0 = time.perf_counter()
        C.call({"cmd": "cloth.inspect", "key": k})
        rts.append((time.perf_counter() - t0) * 1000.0)
    rec_on(C, k)
    try:
        t0 = time.perf_counter()
        r = C.call({"cmd": "cloth.flaps", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "op": "remove"}, timeout=200)
        wall = (time.perf_counter() - t0) * 1000.0
        frames = len(rec_take(C)["rows"])
    finally:
        rec_off(C)
    ms = wall - med(rts)
    present = (r.get("removed") or 0) > 0
    C.R.add("DW10", "FAIL" if not present else ("PASS" if ms <= BAR["DW10"] else "WARN"),
            "inner flaps of BR-Chan's top with the field ready (cloth.flaps remove: %s of %s triangles): %.1f ms over the bridge less the median round trip of cloth.inspect %.1f ms (%s) = %.1f ms; "
            "frames during the call %d. Bar 100 ms" % (r.get("removed"), r.get("triangles"), wall, med(rts), ", ".join("%.1f" % x for x in rts), ms, frames), reply=r)
    if present:
        undo(C, "Inner flaps")
    C.frames(3)


def dw13(C):
    k = C.key_a
    anime(C, k, ROW_IDLE, 0.25, 0.0)     # a pose whose field is not cached
    C.frames(5)
    rec_on(C, k)
    try:
        q = C.call({"cmd": "drapeplayer.cancelfield", "key": k, "voxel": 0.05})
        rows, cancel, freq = [], None, None
        end = time.time() + 10
        while time.time() < end:
            t = rec_take(C)
            rows += t["rows"]
            freq = t["frequency"]
            cancel = t.get("cancel") or cancel
            # the term needs DW13_FRAMES frames after the cancel; the old term (DW13i) reads the 10 s window until the total is back within 1 MB
            if (cancel and rows and rows[-1]["f"] >= cancel.get("frame", 1 << 30) + DW13_FRAMES and len(rows) > 10 and
                    any(x["t"] >= cancel.get("t", 0) and x.get("mem", 1 << 62) <= q["memBefore"] + MEM_BACK for x in rows)):
                break
            C.frames(2)
    finally:
        rec_off(C)
    mb = 2.0 ** 20
    mb0 = q["memBefore"]
    after = [x for x in rows if cancel and x["t"] >= cancel.get("t", 0)]
    # the old term (INFO): Unity's total allocated memory back within MEM_BACK of the value before the request, in the 10 s window
    back = [x for x in after if x.get("mem", 1 << 62) <= mb0 + MEM_BACK]
    ms_back = (back[0]["t"] - cancel["t"]) * 1000.0 / freq if back and cancel else None
    peak = max([x.get("mem", 0) for x in rows] + [cancel.get("mem", 0) if cancel else 0]) - mb0
    frames_to = cancel["frame"] - q["frame"] if cancel else None
    fb = [x for x in after if x.get("field", {}).get("bytes") == 0]
    fb_ms = (fb[0]["t"] - cancel["t"]) * 1000.0 / freq if fb and cancel else None
    trail = ", ".join("f%s %s %s %s %+.1f MB" % (x["f"], x.get("field", {}).get("state"), x.get("field", {}).get("bytes"), x.get("bake"), (x.get("mem", 0) - mb0) / mb)
                      for x in rows[:14])
    counted = mb0 > 0 and any(x.get("mem", 0) > 0 for x in rows)
    state_ok = cancel is not None and cancel.get("stateBefore") == "baking" and cancel.get("stateAfter") == "cancelled" and frames_to is not None and frames_to <= 1
    present = cancel is not None and cancel.get("stateBefore") == "baking" and (peak > MEM_BACK or not counted)
    # the term (the lead's 20:30): within DW13_FRAMES frames after the cancel the total has fallen by >= DW13_FALL of the peak's rise over the start (the peak
    # over the rows up to that frame), the field holds the bytes it held before the request (0 when none; a field of an earlier pose stays by design: PollField
    # keeps it) and the character holds no bake object (the probe's row: "none")
    cf = cancel.get("frame") if cancel else None
    win = [x for x in rows if cf is not None and x["f"] <= cf + DW13_FRAMES]
    last = win[-1] if win and win[-1]["f"] >= (cf or 0) + DW13_FRAMES else None
    rise = (max(x.get("mem", 0) for x in win) - mb0) if win else 0
    pk = max(win, key=lambda x: x.get("mem", 0)) if win else None
    low = min((x for x in win if pk and x["f"] > pk["f"]), key=lambda x: x.get("mem", 1 << 62), default=None)
    fell = (pk.get("mem", 0) - low.get("mem", 0)) / rise if (low and rise > 0) else 0.0
    field_ok = last is not None and last.get("field", {}).get("bytes") == q.get("bytesBefore")
    bake_ok = last is not None and last.get("bake") == "none"
    ok = present and state_ok and counted and last is not None and fell >= DW13_FALL and field_ok and bake_ok
    verdict = "FAIL" if not present or not state_ok else ("PASS" if ok else "WARN")
    C.R.add("DW13", verdict, ("NOT MEASURED (the memory term: Profiler.GetTotalAllocatedMemoryLong reads 0 in this player); " if not counted else "") +
            "a field bake of BR-Chan (Idle_00 t 0.25, voxel 0.05) requested at frame %s and cancelled at the start of frame %s (%s frame later): state %s -> %s right after the cancel "
            "(progress %s); within %d frames after the cancel (to f%s): Unity's allocated memory rose to %+.1f MB over before the request (f%s) and fell to %+.1f MB (f%s): "
            "%.0f %% of the rise (bar %.0f %%); the field %s B at f%s (before the request %s B); the bake object %s. Bars 1 frame, %.0f %% in %d frames"
            % (q["frame"], cf, frames_to, cancel and cancel.get("stateBefore"), cancel and cancel.get("stateAfter"), cancel and cancel.get("progressBefore"), DW13_FRAMES,
               (cf or 0) + DW13_FRAMES, rise / mb, pk and pk["f"], ((low.get("mem", 0) - mb0) / mb) if low else float("nan"), low and low["f"], fell * 100.0,
               DW13_FALL * 100.0, last and last.get("field", {}).get("bytes"), last and last["f"], q.get("bytesBefore"), last and last.get("bake"), DW13_FALL * 100.0,
               DW13_FRAMES), request=q, cancel=cancel)
    C.R.add("DW13i", "INFO", "the old term: Unity's allocated memory back within %.0f MB of before the request after %s ms (the bake's peak %+.1f MB; the 10 s window to f%s); "
            "the field's bytes 0 after %s ms. Frames: %s" % (MEM_BACK / mb, "%.1f" % ms_back if ms_back is not None else "never", peak / mb, rows[-1]["f"] if rows else None,
                                                            "%.1f" % fb_ms if fb_ms is not None else "never", trail))
    anime(C, k, ROW_IDLE)
    C.frames(5)


def resettle(C, k):
    t0 = time.perf_counter()
    r = C.call({"cmd": "cloth.resettle", "key": k, "parts": [TOP_PART], "wait": True}, timeout=900)
    wall = (time.perf_counter() - t0) * 1000.0
    inst = [x for x in r.get("instances") or [] if x.get("renderer") == TOP_RENDERER]
    if not inst:
        raise RuntimeError("cloth.resettle: no row of %s: %s" % (TOP_RENDERER, bad(r)))
    ins = C.call({"cmd": "cloth.inspect", "key": k})
    last = ((ins.get("resettle") or {}).get("last") or {})
    field = r.get("field") or {}
    return inst[0], field, wall, last


def dw6_7(C):
    k = C.key_a
    C.call({"cmd": "cloth.reset", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER})
    C.frames(2)
    s = C.call({"cmd": "cloth.settle", "key": k, "parts": [TOP_PART], "wait": True}, timeout=1200)
    base = [x for x in s.get("instances") or [] if x.get("renderer") == TOP_RENDERER]
    anime(C, k, ROW_IDLE, 0.5, 0.0)
    C.frames(5)
    inst, field, wall, last = resettle(C, k)
    compute = (field.get("ms") or 0.0) + inst["ms"]
    present = inst["steps"] > 0 and not field.get("cached")
    C.R.add("DW6", "FAIL" if not present else ("PASS" if compute <= BAR["DW6"] else "WARN"),
            "a re-settle of BR-Chan's settled top (cloth.settle %s) Idle_00 t 0 -> 0.5: the field %.1f ms (cached %s) + %d steps %.1f ms = %.1f ms (settled %s, max move %s); the command's wall "
            "time %.0f ms; resettle.last %s. Bar 1,350 ms" % (base[0]["steps"] if base else "?", field.get("ms") or 0.0, field.get("cached"), inst["steps"], inst["ms"], compute,
                                                             inst["settled"], inst.get("maxMove"), wall, last), raw=inst, field=field)
    anime(C, k, ROW_CHAIR, 0.0, 0.0)
    C.frames(5)
    inst, field, wall, last = resettle(C, k)
    C.R.add("DW7", "PASS", "a re-settle of the drape to Chair_A (DN2): the field %.1f ms + %d steps %.1f ms, settled %s, max move %s; wall %.0f ms. Measured"
            % (field.get("ms") or 0.0, inst["steps"], inst["ms"], inst["settled"], inst.get("maxMove"), wall), raw=inst, field=field)
    anime(C, k, ROW_IDLE)
    C.frames(5)


# ---------------------------------------------------------------- DV1p (the lead's ruling): DV1's mosaic walks in the player

DV1P_MOMENTS, DV1P_FRAMES, DV1P_SETTLE = 20, 8, 180
DV1P_JUDGED = 17          # DV1's "30 judged of 36" (5/6) for a walk of 20 moments
# DV1's second walk (MosaicTest.MaskedOutfit): an outfit whose top and bottom carry the game's body masks, the bra kept on
DV1P_MASKED = (("coord.clothes.top.item", "illusion.hs2#2"), ("coord.clothes.bottom.item", "illusion.hs2#3"), ("coord.clothes.innerTop.item", "illusion.hs2#1"))


def largest(C, k, part):
    rows = [p for p in C.call({"cmd": "cloth.parts", "key": k})["parts"] if p.get("part") == part and p.get("renderer") and p.get("readable")]
    if not rows:
        raise RuntimeError("no readable skinned renderer of %s" % part)
    return sorted(rows, key=lambda p: -(p.get("vertices") or 0))[0]["renderer"]


def dv1p_walk(C, label, masked):
    """One walk as MosaicTest.DrapeRule: a fresh BR-Chan (the masked outfit for the second), physics and look off, the clock paused, the idle row at speed
    1 and 180 stepped frames, top and bottom as cloth with the masks at coverage, her other garments (the bra kept for the masked outfit) and
    accessories hidden, the two fixed drags with the clock still, then 20 moments 8 stepped frames apart with 2 real frames before each."""
    k = key_of(C.call({"cmd": "chara.load", "path": target_rel(C, "female"), "sex": "female"}, timeout=300))
    out = {"label": label, "masked": masked, "dressed": []}
    try:
        if masked:
            for path, ref in DV1P_MASKED:
                r = C.call({"cmd": "chara.edit.item", "key": k, "path": path, "ref": ref}, timeout=300, check=False)
                out["dressed"].append("%s %s %s" % (path, ref, "worn" if r.get("ok") else "%s %s" % (r.get("code"), r.get("error"))))
            C.frames(10)
        C.call({"cmd": "chara.motion", "key": k, "physics": False, "look": False})
        C.call({"cmd": "scene.pause", "paused": True})
        anime(C, k, ROW_IDLE, 0.0, 1.0)
        C.call({"cmd": "scene.step", "n": DV1P_SETTLE}, timeout=300)
        top, bottom = largest(C, k, TOP_PART), largest(C, k, "clothes:bottom")
        C.call({"cmd": "cloth.use", "key": k, "part": TOP_PART, "renderer": top})
        C.call({"cmd": "cloth.use", "key": k, "part": "clothes:bottom", "renderer": bottom})
        masks(C, k, upper="coverage", lower="coverage", bra="coverage")
        setup = C.call({"cmd": "drapeplayer.mosaic.setup", "key": k, "keepBra": masked})
        try:
            C.frames(3)
            rt = C.call({"cmd": "cloth.drag", "key": k, "part": TOP_PART, "renderer": top, "at": point(k, [0.0, -0.5, 1.0]),
                         "path": [point(k, [0.0, 1.0, 2.5]), point(k, [0.0, 2.5, 2.5])], "radius": 0.6, "strength": 1.0, "stepsPer": 60, "relax": True}, timeout=900)
            lf = C.call({"cmd": "drapeplayer.mosaic.lowfront", "key": k, "part": "clothes:bottom", "renderer": bottom})
            at = lf["at"]
            rb = C.call({"cmd": "cloth.drag", "key": k, "part": "clothes:bottom", "renderer": bottom, "at": at,
                         "path": [[at[0], at[1] - 1.5, at[2]], [at[0], at[1] - 3.0, at[2]]], "radius": 0.6, "strength": 1.0, "stepsPer": 60, "relax": True}, timeout=900)
            C.frames(3)
            b = C.call({"cmd": "drapeplayer.bytes", "key": k})
            out.update(top=top, bottom=bottom, topMoved=rt.get("moved", 0), bottomMoved=rb.get("moved", 0), textures=len((b.get("masks") or {}).get("textures") or []),
                       members=setup.get("members", 0))
            rows = []
            for i in range(DV1P_MOMENTS):
                if i > 0:
                    C.call({"cmd": "scene.step", "n": DV1P_FRAMES}, timeout=120)
                C.frames(2)                       # real frames between the scene's step and the moment's renders (the player's frame count advances)
                r = C.call({"cmd": "drapeplayer.mosaic.moment"}, timeout=300)
                r["i"] = i
                rows.append(r)
        finally:
            C.call({"cmd": "drapeplayer.mosaic.end"}, check=False)
    finally:
        C.call({"cmd": "scene.pause", "paused": False}, check=False)
        C.call({"cmd": "delete", "key": k}, check=False)
        C.frames(5)
    judged = [r for r in rows if r.get("judged")]
    # 73f (M's "For the integration" (2)-(3)): the probe counts the seeds itself on the pass's grid; the short-moment median is over the moments that seed;
    # a moment that seeds nothing (S == 0) is not short and must draw no block; a moment with no seed count (the pass did not run) is short as before
    seeding = [r for r in judged if (r.get("seeds") or {}).get("seeds", 0) > 0]
    blocks = sorted(r.get("blocks", 0) for r in seeding)
    medb = blocks[len(blocks) // 2] if blocks else 0
    short = [r for r in judged if not r.get("ran") or (r in seeding and r.get("blocks", 0) < 0.6 * medb)]
    lines = ["the outfit: %s" % ("; ".join(out["dressed"]) if masked else "her own"), "the drags: top %s moved %.3f, bottom %s moved %.3f; coverage textures %d; members %d"
             % (out["top"], out["topMoved"], out["bottom"], out["bottomMoved"], out["textures"], out["members"])]
    for r in rows:
        if not r.get("judged"):
            lines.append("m%02d: view %s, footprint %s px NOT JUDGED" % (r["i"], r.get("view"), r.get("footprint")))
        else:
            sd = r.get("seeds") or {}
            lines.append("m%02d: view %s, footprint %s px, markers %s, left out %s; (b) ran %s, groups %s, block %s px, %s blocks, %s mixed, changed %s px, visible member %s px, "
                         "dilated footprint %s px of which changed %s; seeds %s of %s blocks with a member px (%s by a 3D member, %s below k; member px %s, 3D %s, under layers "
                         ">= theta %s), seeded px %s of which covered %s, their dilation %s of which covered %s%s"
                         % (r["i"], r["view"], r["footprint"], r["markers"], r["control"], r["ran"], r.get("groups"), r.get("block"), r.get("blocks"), r.get("mixed"),
                            r.get("changed"), r.get("visible"), r.get("dilated"), r.get("dilatedChanged"), sd.get("seeds"), sd.get("memberBlocks"), sd.get("seeds3D"),
                            sd.get("belowK"), sd.get("visible"), sd.get("visible3D"), sd.get("hidden"), sd.get("seededPx"), sd.get("seededCovered"), sd.get("seededDilated"),
                            sd.get("seededDilatedCovered"), (" [%s]" % sd["error"]) if sd.get("error") else ""))
    out["shortLine"] = "short coverage moments: %d of %d (the %d that seed: blocks %s..%s, median %s)%s" % (
        len(short), len(judged), len(seeding), blocks[0] if blocks else "-", blocks[-1] if blocks else "-", medb,
        (" " + " ".join("m%02d blocks %s, ran %s, visible member %s px" % (r["i"], r.get("blocks"), r.get("ran"), r.get("visible")) for r in short)) if short else "")
    out.update(rows=rows, judged=judged, short=short, lines=lines, median=medb, seeding=seeding)
    return out


def dv1p(C):
    if C.key_b:
        C.call({"cmd": "delete", "key": C.key_b}, check=False)     # the walks' character alone in the scene (DV1's scene)
        C.key_b = None
    if C.key_a:
        C.call({"cmd": "delete", "key": C.key_a}, check=False)
        C.key_a = None
    C.frames(5)
    walks = []
    for label, masked in (("a", False), ("b", True)):
        try:
            walks.append(dv1p_walk(C, label, masked))
        except Exception as e:
            C.R.add("DV1p" + label, "FAIL", "walk %s did not run: %s: %s" % (label, type(e).__name__, str(e)[:300]), traceback=traceback.format_exc(limit=6))
            C.alive()
    for w in walks:
        for line in w["lines"]:
            C.R.add("DV1p" + w["label"], "INFO", line)
        j = w["judged"]
        present = w["topMoved"] > 1.0 and w["bottomMoved"] > 1.0 and w["members"] > 0 and (w["textures"] > 0 or not w["masked"])
        markers = sum(r["markers"] for r in j)
        no_ctrl = sum(1 for r in j if r["control"] == 0)
        least_ctrl = min([r["control"] for r in j] or [0])
        a_ok = present and len(j) >= DV1P_JUDGED and markers == 0 and no_ctrl == 0
        ran = sum(1 for r in j if r.get("ran"))
        mixed = sum(r.get("mixed", 0) for r in j)
        blocks = sum(r.get("blocks", 0) for r in j)
        # 73f: blocks > 0 where the moment seeds, blocks == 0 where it seeds nothing; every seeded member px covered; a seed count in every moment that ran
        def sd(r):
            return r.get("seeds") or {}
        no_seeds = [r for r in j if r.get("ran") and (sd(r).get("error") or sd(r).get("seeds") is None)]
        wrong = [r for r in j if r.get("ran") and r not in no_seeds and ((sd(r).get("seeds") or 0) > 0) != ((r.get("blocks") or 0) > 0)]
        uncovered = [r for r in j if r.get("ran") and r not in no_seeds and (sd(r).get("seededCovered") or 0) < (sd(r).get("seededPx") or 0)]
        b_ok = present and ran == len(j) and mixed == 0 and not no_seeds and not wrong and not uncovered and len(w["seeding"]) > 0
        seedline = ("seeds by the judge's own count (theta %s, k %s): %d of %d moments seed (%s); blocks against seeds wrong at %d (%s); seeded px uncovered at %d (%s); "
                    "no seed count at %d" % (next((sd(r).get("theta") for r in j if sd(r)), None), next((sd(r).get("k") for r in j if sd(r)), None),
                                             len(w["seeding"]), len(j), sorted(set((sd(r).get("seeds") or 0) for r in j)), len(wrong),
                                             ", ".join("m%02d S %s blocks %s" % (r["i"], sd(r).get("seeds"), r.get("blocks")) for r in wrong) or "none", len(uncovered),
                                             ", ".join("m%02d %s/%s" % (r["i"], sd(r).get("seededCovered"), sd(r).get("seededPx")) for r in uncovered) or "none",
                                             len(no_seeds)))
        if w["short"]:
            C.R.add("DV1p" + w["label"] + "S", "WARN", "walk %s: %s - a short moment in the player is a product defect of the official rule: to the lead at once with this run and the moment"
                    % (w["label"], w["shortLine"]))
        C.R.add("DV1p" + w["label"], "PASS" if a_ok and b_ok else "FAIL",
                "walk %s of DV1's mosaic rule in the player (%s; BR-Chan, the top lifted (moved %.3f) and the bottom pulled down (moved %.3f) by fixed drags with the clock still, masks "
                "coverage (%d coverage textures), %d mosaic members; 20 moments 8 frames apart, images in memory): (a) %d judged of %d (bar %d), marker pixels %d, moments without the "
                "positive control %d (least %d px); (b) the wide pass ran at %d of %d, %d blocks, %d mixed cells; %s; %s"
                % (w["label"], "the masked outfit" if w["masked"] else "her own outfit", w["topMoved"], w["bottomMoved"], w["textures"], w["members"], len(j), len(w["rows"]),
                   DV1P_JUDGED, markers, no_ctrl, least_ctrl, ran, len(j), blocks, mixed, seedline, w["shortLine"]), shortLine=w["shortLine"], median=w["median"])


B_NEEDS = {"DW12": "DW4", "DW9": "DW4", "DW10": "DW4", "DW13": "DW4", "DW6": "DW4", "DW11": "DW8"}   # a step's fixture: DW4's cloth.use of her top, DW8's masked outfit and coverage


def run_b(C):
    new_map(C, no=10)
    two(C)
    frames_off(C)
    C.frames(60)
    # her own top for DW4, DW12, DW9, DW10, DW13, DW6, DW7; then DV1's masked outfit for DW8 and DW11 (coverage needs a garment with a game body mask); DV1p last;
    # a check id selected alone (--only) brings the step its fixture comes from (B_NEEDS); that step's row is reported too
    steps = (("DW1", dw1), ("DW4", dw4), ("DW12", dw12), ("DW9", dw9), ("DW10", dw10), ("DW13", dw13), ("DW6", dw6_7), ("DW8", dw8), ("DW11", dw11), ("DV1P", dv1p))
    chosen = set(cid for cid, _ in steps if C.a.want(cid) or C.a.want("B") or (cid == "DW6" and C.a.want("DW7")))
    chosen |= set(B_NEEDS[c] for c in chosen if c in B_NEEDS)
    for cid, fn in steps:
        if cid in chosen:
            guard(C, cid, fn)


# ---------------------------------------------------------------- session U (the UI, the tool through ui.input)

def pointer(x, y, phase, mods=None, button=0):
    e = {"type": "pointer", "x": x, "y": y, "phase": phase, "button": button, "clicks": 1}
    if mods:
        e["mods"] = mods
    return e


def ui_input(C, events, frames=1):
    return C.call({"cmd": "ui.input", "events": events, "frames": frames}, timeout=300)


def tool(C):
    return C.call({"cmd": "drapeplayer.ui.tool"})


def u_setup(C):
    k = C.key_a
    C.call({"cmd": "chara.motion", "key": k, "physics": False, "look": False})
    C.frames(30)                       # the head back from the look before the field is baked (the pose digest the tool's press checks)
    C.call({"cmd": "cloth.use", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER})
    C.call({"cmd": "drapeplayer.ui.setup", "key": k})
    C.frames(10)
    C.call({"cmd": "cloth.bake", "key": k}, timeout=300)
    C.frames(5)
    spots = C.call({"cmd": "drapeplayer.ui.spots", "key": k, "renderer": TOP_RENDERER})["spots"]
    if not spots:
        raise RuntimeError("no point of the view meets BR-Chan's top")
    # the middle of the garment's points on the panel, and its neighbours to the right on the same row
    spots.sort(key=lambda s: (round(s["y"]), s["x"]))
    C.info["spots"] = spots
    return spots[len(spots) // 2]


def dw14(C):
    s = C.info.get("spot") or u_setup(C)
    C.info["spot"] = s
    C.call({"cmd": "drapeplayer.ui.mode", "mode": "drag"})
    C.frames(3)
    t0 = tool(C)
    ui_input(C, [pointer(s["x"] + (1 if i % 2 == 0 else -1), s["y"], "move") for i in range(60)], 1)
    t1 = tool(C)
    picks = t1["hoverPicks"] - t0["hoverPicks"]
    sec = (t1["t"] - t0["t"]) / C.info["freq"] if C.info.get("freq") else None
    if sec is None:
        sec = 60 / 60.0
    allowed = math.floor(sec / BAR["DW14"]) + 1
    C.R.add("DW14", "FAIL" if picks <= 0 else ("PASS" if picks <= allowed else "WARN"),
            "the hover with the drape tool on (drag), 60 pointer moves over BR-Chan's top, one a frame: %d picks in %.2f s (allowed %d: one per 50 ms + 1); the last surface pick %.2f ms; "
            "frames %s. Present: picks > 0" % (picks, sec, allowed, t1.get("surfacePickMs", -1), t1["frame"] - t0["frame"]), before=t0, after=t1)


def dw3(C):
    k = C.key_a
    s = C.info.get("spot") or u_setup(C)
    C.info["spot"] = s
    C.call({"cmd": "drapeplayer.ui.mode", "mode": "drag"})
    C.frames(3)
    rec_on(C, k)
    try:
        ui_input(C, [pointer(s["x"], s["y"], "move") for _ in range(30)], 1)                 # idle frames with the tool on (hover)
        ev = [pointer(s["x"], s["y"], "down")] + [pointer(s["x"], s["y"] - 3 * i, "move") for i in range(1, 61)] + [pointer(s["x"], s["y"] - 180, "up", mods=["alt"])]
        ui_input(C, ev, 3)
        if not wait_idle(C, k):
            raise RuntimeError("the drag's session did not end within 180 s")
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    drag = [x for x in rows if x.get("sess") and x["sess"]["mode"] == "drag" and not x["sess"]["relaxing"]]
    idle = [x for x in rows if not x.get("sess")][:30]
    steps = [b["sess"]["steps"] - a["sess"]["steps"] for a, b in zip(drag, drag[1:])]
    m = med([x["late"] for x in drag])
    present = len(drag) >= 30 and sum(steps) > 0
    C.R.add("DW3", "FAIL" if not present else ("PASS" if m <= BAR["DW3"] else "WARN"),
            "a drag of BR-Chan's top through the drape tool (ui.input: a press, 60 moves of 3 px up, a release with Alt): over its %d frames the LateUpdate phase (the session's steps "
            "and the port write) median %.3f ms (p95 %.3f, max %.3f), the Update phase %.3f, the whole frame %.3f; steps a frame %s (median %s); the idle frames with the tool on: "
            "LateUpdate %.3f, Update %.3f, frame %.3f. Bar 10 ms" % (len(drag), m, pct([x["late"] for x in drag], 95), max([x["late"] for x in drag] or [0]),
                                                                    med([x["upd"] for x in drag]), med([x["frame"] for x in drag]), sorted(set(steps))[:8], med(steps),
                                                                    med([x["late"] for x in idle]), med([x["upd"] for x in idle]), med([x["frame"] for x in idle])))
    undo(C, "Drag")
    C.frames(3)


def pct(v, p):
    if not v:
        return 0.0
    s = sorted(v)
    return s[min(len(s) - 1, int(len(s) * p / 100.0))]


def stroke(C, mode):
    k = C.key_a
    s = C.info["spot"]
    C.call({"cmd": "drapeplayer.ui.mode", "mode": mode})
    C.frames(3)
    rec_on(C, k, ticks=True)
    try:
        ev = [pointer(s["x"], s["y"], "down")] + [pointer(s["x"] + 2 * (i % 15) - 14, s["y"] + (i // 15), "move") for i in range(1, 31)] + \
             [pointer(s["x"], s["y"], "up", mods=["alt"])]
        ui_input(C, ev, 3)
        if not wait_idle(C, k):
            raise RuntimeError("the %s stroke's session did not end within 180 s" % mode)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    t = tool(C)
    fr = [x for x in rows if "tick" in x]
    per = [x["tick"] + x["late"] for x in fr]
    share = (sum(x["pick"] for x in fr) / sum(x["tick"] for x in fr)) if fr and sum(x["tick"] for x in fr) > 0 else 0.0
    hits = sum(1 for x in fr if x.get("pickHit"))
    undo(C, {"push": "Push", "freeze": "Freeze"}[mode])
    C.frames(3)
    return fr, per, share, hits, t


def dw5(C):
    if not C.info.get("spot"):
        C.info["spot"] = u_setup(C)
    out = []
    worst = 0.0
    present = True
    for mode in ("push", "freeze"):
        fr, per, share, hits, t = stroke(C, mode)
        m = med(per)
        worst = max(worst, m)
        present = present and len(fr) >= 10 and hits > 0
        out.append("%s: %d frames, the tool's stroke frame function %.3f ms median (p95 %.3f) + the LateUpdate phase %.3f = %.3f ms median (p95 %.3f); the target pick alone %.3f ms median, "
                   "%.0f %% of the function; picks that hit %d; the tool's points %s, misses %s" % (mode, len(fr), med([x["tick"] for x in fr]), pct([x["tick"] for x in fr], 95),
                                                                                                    med([x["late"] for x in fr]), m, pct(per, 95), med([x["pick"] for x in fr]),
                                                                                                    100 * share, hits, t.get("strokePoints"), t.get("strokeMisses")))
    C.R.add("DW5", "FAIL" if not present else ("PASS" if worst <= BAR["DW5"] else "WARN"),
            "stroke frames through the drape tool on BR-Chan's top (ui.input: a press, 30 moves, a release with Alt; the tool's own frame function Tick - its target pick, then the brush "
            "and the port write - called by the probe inside the timed frame, the panel ticker's call then returning; the pick timed again alone on the same ray): %s. Bar 2 ms"
            % "; ".join(out))


def run_u(C):
    new_map(C, no=10)
    two(C)
    frames_off(C)
    C.frames(60)
    p = C.call({"cmd": "drapeplayer.rec.take"})
    C.info["freq"] = p.get("frequency")
    for cid, fn in (("DW14", dw14), ("DW3", dw3), ("DW5", dw5)):
        if C.a.want(cid) or C.a.want("U"):
            guard(C, cid, fn)
    C.call({"cmd": "drapeplayer.ui.mode", "mode": "off"}, check=False)


# ---------------------------------------------------------------- reports and main

def write_reports(a, R, exit_code, started):
    n_pass, n_fail, n_warn = R.count("PASS"), R.count("FAIL"), R.count("WARN")
    summary = "SUMMARY: %d PASS, %d FAIL" % (n_pass, n_fail)
    warns = [x["id"] for x in R.items if x["verdict"] == "WARN"]
    lines = [summary, "WARN: %d%s" % (n_warn, (" (" + ", ".join(warns) + ")") if warns else ""), "drape_player_check %s; exe %s; exit code %d; %.0f s" % (started, a.exe, exit_code, time.perf_counter() - T0)]
    for x in R.items:
        lines.append("%-7s %-4s  %s" % (x["id"], x["verdict"], x["text"]))
    lines.append(summary)
    with open(os.path.join(a.out, "drape_player_report.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(a.out, "drape_player_check.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"started": started, "exe": a.exe, "exitCode": exit_code, "summary": summary, "checks": R.items}, f, ensure_ascii=False, indent=1, default=str)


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
    ap.add_argument("--port", type=int, default=17999)
    ap.add_argument("--editor-port", type=int, default=17996)
    ap.add_argument("--timeout-min", type=float, default=90)
    ap.add_argument("--only", default="")
    ap.add_argument("--baseline-exe", default=None)
    ap.add_argument("--no-editor", action="store_true")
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
    os.makedirs(a.out, exist_ok=True)
    started = utc_now()
    R = Results()
    deadline = time.time() + a.timeout_min * 60
    exit_code = 0
    live = []
    stop_gate = threading.Event()
    gated = [False]
    dk = {}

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

    def session(letter, port, kind, body, exe=None, timing=False):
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
                start(C, kind, deadline)
            body(C)
            if kind == "E":
                stop_editor(C)
            else:
                stop(C)
        except SetupError as e:
            R.add("SETUP" + letter, "WARN" if gated[0] else "FAIL", str(e))
            if gated[0]:
                exit_code = 3
            elif kind != "E":       # the Editor's setup failing leaves DK2's JIT part unjudged (a FAIL line) but not the players' sessions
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

    def dk_body(repeat):
        def body(C):
            def f(c):
                dk[c.letter] = dk_session(c, repeat)
            guard(C, "DK2" + C.letter, f)
        return body

    o_code = 0      # a failed frame session's exit code, applied at the end so the sessions after it still run
    try:
        gate_warning = game_processes()[1]
        if gate_warning:
            R.add("GATE", "WARN", gate_warning)
        games = running_games()
        if games:
            R.add("SETUP", "WARN", "the game gate: %s runs; no player row now" % ", ".join(games))
            exit_code = 3
        if a.session_on("E", ["DK2"]) and not a.no_editor:
            session("E", a.editor_port, "E", dk_body(False))
        if a.session_on("K", ["DK2"]):
            for letter in ("K1", "K2", "K3"):
                session(letter, a.port, "A", dk_body(True))
        judge_dk(a, R, dk)
        old1 = []
        if exit_code == 0 and a.baseline_exe and a.session_on("O", ["DW2"]):
            wait_ram()
            load(R, "O1")
            old1, c = frames_of(a, R, os.path.abspath(a.baseline_exe), "1", a.port, deadline, live, gated)
            o_code = max(o_code, c)
        this = []
        if exit_code == 0 and a.session_on("O", ["DW2"]):
            wait_ram()
            load(R, "OF")
            this, c = frames_of(a, R, a.exe, "F", a.port, deadline, live, gated)
            o_code = max(o_code, c)
        if exit_code == 0 and a.session_on("B", ["DW1", "DW4", "DW6", "DW7", "DW8", "DW9", "DW10", "DW11", "DW12", "DW13", "DV1P"]):
            session("B", a.port, "B", run_b, timing=True)
        if exit_code == 0 and a.baseline_exe and a.session_on("O", ["DW2"]):
            wait_ram()
            load(R, "O2")
            old2, c = frames_of(a, R, os.path.abspath(a.baseline_exe), "2", a.port, deadline, live, gated)
            o_code = max(o_code, c)
            if this and old1 and old2:
                before = statistics.median(old1 + old2)
                d = statistics.median(this) - before
                R.add("DW2", "PASS" if d <= BAR["DW2"] else "WARN", "no cloth, the frame: this player %.3f ms (%s), the last build %.3f ms (before %s, after %s): %+.3f ms. Bar +0.05 ms"
                      % (statistics.median(this), this, before, old1, old2, d))
        elif exit_code == 0 and a.session_on("O", ["DW2"]):
            R.add("DW2", "WARN", "no last build (--baseline-exe): this player's frame with no cloth %s, not compared" % this)
        if exit_code == 0 and a.session_on("U", ["DW3", "DW5", "DW14"]):
            session("U", a.port, "U", run_u, timing=True)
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
        log("SUMMARY: %d PASS, %d FAIL, %d WARN -> exit %d; report %s" % (R.count("PASS"), R.count("FAIL"), R.count("WARN"), exit_code, os.path.join(a.out, "drape_player_report.txt")))
    return exit_code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
