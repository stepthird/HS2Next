"""
undress_player_check.py - undressing, tearing and grabbing in the built app player (Phase 7.3; the rows UndressCheck.player and, with --rehearsal,
UndressRehearsal.player).

Starts the app player itself, several times, and checks over real HTTP from outside the process, in real frames. For OR2 it also starts a headless Unity
Editor through Tools\\unity_batch.ps1 (BridgeServe: the app in play mode, Burst's JIT) and asks it the same; for OW1 and OS5 it starts the last build
(--baseline-exe, Builds\\AppPrev: 7.2's player). Python 3.14, standard library only, plus dotnet for the test plugin Tests\\UndressProbe. Content: the clothed
SFW visual targets of Tools\\targets.json and the owner's trial outfit (spec 17.6) on plain rows (Idle_00, Chair_A), judged by numbers; the mosaic is never
turned off; images stay in the player's memory (the probe counts pixels); no image is opened, shown or written.

Usage (the run_tests.ps1 rows call these forms):
    python -I Tools\\undress_player_check.py --exe <HS2Next.exe> --project <root> --out <dir> [--port 17969] [--editor-port 17966] [--timeout-min 110]
                                             [--baseline-exe <the last build>]                                          (UndressCheck.player)
    python -I Tools\\undress_player_check.py --rehearsal --exe <HS2Next.exe> --project <root> --out <dir> [--port 17969] [--timeout-min 40]
                                                                                                                         (UndressRehearsal.player)
    more options: --only <sessions or check ids> (E, K, O, B, U, S; or OR2, OW1-OW12, OB7, OV1P, OS5), --no-editor, --measure-frames 400, --rounds 3,
                  --gfx d3d11 | d3d12, --min-free-gb 8, --ram-wait-min 10, --ready-timeout-min 12, --editor-ready-min 20, --pull 1.6
    -I ignores PYTHONUTF8, so the script sets its own stdout/stderr to UTF-8.

Sessions (one process at a time; players on --port, the Editor on --editor-port):
  K1-K3  -batchmode with Tests\\UndressProbe (its FrontLine and reads only): OR1's slide and tear of BR-Chan's bottom from one state, twice each, saved with a
         fixed clock (the drape blob's SHA-256; the blob holds the tear log, sections 5 and 6)
  E      a headless Editor (unity_batch -Method BridgeServe.Run -NoGraphics, no plugin): the same slide and tear once each, with K1's stroke points literally
  O1, OF, O2  windowed 1920 x 1080, -noUi, Tests\\WetProbe's frames-only build, the frame cap off, illusion.hs2#10, both targets 44 units away, no cloth:
         the frame (app.perf medians); O1 / O2 the last build before and after B, OF this build (OW1, 7.2 DW2's form)
  B      windowed 1920 x 1080, -noUi, Tests\\UndressProbe, the frame cap off, illusion.hs2#10, both targets (BR-Chan at x -5, HERO107 at x +5, Idle_00 at time 0
         speed 0, physics off), a fresh pair before every check: OW2, OW5, OW9 with OW8, OW4 with OW6, OW10, OW7, OB7 (two variants), then OV1p (the pair
         deleted; each walk a fresh BR-Chan at the origin, physics and look off)
  U      windowed 1920 x 1080 with the UI, Tests\\UndressProbe, the frame cap off, illusion.hs2#10, BR-Chan added by the UI's op (ui.action add.female: the app's
         defaults, physics and look on) and still; «Make cloth» and the buttons through ui.input on the Drape panel: OW3, OW11, OW12
  S      OS5: S1 this player (-batchmode + the probe) tears her REAL top (cloth.tear) and grabs it, saves; S2 the last build (-batchmode, no plugin) opens the
         file, drags the top (cloth.drag, DK1's request), saves; S3 this player (-batchmode + the probe) opens that file
  R      (--rehearsal only) windowed with the UI, the owner's mods (the settings' content roots), the probe for reads only: OP13
Checks (spec 17.2 / 17.3 with the common file's rulings; terms set before any result; a time over its bar is WARN, never FAIL):
  OR2   K1-K3: every slide drape one SHA and every tear drape one SHA over 3 processes x 2 (OR2), each process's two equal (OR2K<n>); Present: the slide's drape
        moved >= 100 vertices past 0.01, the tear's blob holds a log of 1 operation. OR2j: the Editor's (JIT) against K1's (AOT) when bones.dump agrees on every
        input bone (7.1 EK4's rule, judge_dk's form): equal PASS; inputs differ or the Editor not Burst: WARN; a difference with equal inputs: WARN (named finding)
  OW1   no cloth: this build's frame (OF) against the last build's (median of O1 + O2): <= +0.05 ms
  OW2   a still drape (her top cloth, the field baked) with a grab to her standing right hand (OW7H's grab form): the frame with the grab against without it
        (undo / redo of «Grab»), alternating rounds of --measure-frames (DW11's): <= +0.05 ms; the watch's own ms a frame (ClothPart.WatchTicks) printed with and
        without; Present: the grab listed and the watch ticking with it
  OW3   (U) «Up 5 cm» of her top's hem through the panel (drape-opening-0-out): the LateUpdate phase's median over the slide's frames (sess slide, not relaxing)
        <= 22 ms (the lead's 17:02: the actions' 16 ms budget + one step; 7.2's 10 ms was the drag tool's); Present: >= 5 such frames, the top moved >= 0.2, one «Slide»
  OW4   cloth.takeoff {item: false} end to end (the command's wall time): her top (o_top_h2main_2_t_a cloth) <= 14 s, her bottom <= 6 s; the stages' steps and
        the recorder's stage spans printed; Present: the fall ran and the slot went off
  OW5   cloth.cut hole radius 0.2 (seed 11) at her top's front particle (UndressTest.FrontParticle): the frame it lands in (the first whose end shows one more
        tear operation): its LateUpdate phase (SceneRuntime.LateApply: the session's commit and the instance's rebuild) <= 10 ms, its whole frame (the first
        player-loop system to the last) <= 20 ms; the Update phase and the next frame printed; Present: the hole landed (1 operation, removed > 0); OW5c (information,
        the lead's 17:02): the commit frame of a plain 1-unit cloth.drag on the same top in the same session
  OW6   the fall stage of OW4's top: steps <= 300 (the reply's fall), seconds <= 2.5 (the recorder's frames whose session stage is fall: the end of the last
        less the end of the frame before the first)
  OW7   a grab of her top's particle nearest her right hand's skin to that hand (bone form, radius 0.2), IK on, 1 s, the hand's IK target moved (0, 0.6, 0.8) in
        20 ik.set steps 2 frames apart (OW7H's method): the follow's commit («Grab follows», the history's newest) <= 4 s after the drag's end (the recorder's
        clock); its start and first step printed; Present: the hand moved >= 0.9 and the entry made
  OW8   (on OW9's cut) the scene saved and loaded: ClothTearLog.ReplayOf of the entry's drape on the source arrays, the least of 3, <= 20 ms; the instance's
        rebuild = ClothInstance.Rebuild() least of 3 less the replay's least (Rebuild replays the log itself), <= 10 ms; Present: torn after the load, 1 operation
  OW9   a cut line of about 100 splits (FrontLine(0, 0.6, 10) on her bottom, OW9H's line): native bytes torn <= 1.2 x untorn + the added vertices' arrays
        (added x the untorn instance's bytes per render vertex); OW9L (bar 128 B per split, the lead's 17:02): the log's bytes from the saved blob's sections 5 and 6 (payloads
        and with their 6-byte headers) per split (a vertex record a = b, t = 0) and per operation, beside 7.2's "96 KB at 1,024 operations" (96 B an operation)
  OW10  cloth.slide of her bottom's waist by +10.5 (command path): the command's wall time <= 4.0 s; Present: the band moved >= 8
  OW11  (U) «Take off» through the panel: her top part (both readable renderers of clothes:top made cloth by «Make cloth») <= 15 s, her bottom <= 6 s, from the
        click to the frame the take-off ends; Present: one entry «Take off», the slot off
  OW12  (U, 73f) «Quick tear» through the panel on her top made cloth by «Make cloth»: one click on drape-quick-tear gives one entry «Quick tear» and 4 or 5
        operations in the log (3 slits and 1 or 2 holes); the drawn mesh's triangles (the recorder's rows) change within 1 s of the click (over: WARN; never: FAIL);
        the click's frames to the entry printed (whole frame median / p95 / max, LateUpdate max; information, no bar). OW12u: undo restores the drawn mesh's
        vertices and triangles and the log's operations
  OB7   (block 4e's recipe) her bottom made cloth (OB7: cloth.use; OB7p: «Make cloth» through StudioOps at her root on the map), the spot = her hips + 4 x her
        forward, the map's height there (MapSurface.Surface from hips.y + 2 down 60); cloth.takeoff's op with the item, at (spot.x, height + 3, spot.z): the
        item's lowest drawn point within 0.05 of the map's height under it (from 1 unit above); Present: the fall's drop (FallFrom - FallTo) >= 2
  OV1p  the five walks of 15.5 in real frames, 20 moments each, images in memory (the probe's cameras; MosaicTest_Undress's moment); the lead's ruling: walks
        1 (slides) and 2 (take-offs) in both variants (OV1p1 / OV1p2 plain cloth.use, OV1p1p / OV1p2p the panel's «Make cloth»), 3-5 plain: seven lines; each
        moment v / c / m
        (the lead's 11:30 / 12:07); per walk >= 17 of 20 judged and >= 10 v, marker pixels 0 in every judged moment, a control in every v moment, the wide pass
        ran with blocks and no mixed cell in every v moment, and the walk's Present; a short moment (not judged, or a v moment whose blocks are under 0.6 x the
        walk's median or whose pass did not run) is a WARN line OV1p<n>S to the lead at once. 73f (the wide mosaic follows what is visible; the lead's 22:23 /
        23:04, M's "For the integration"): (b) is read on the judge's own seeds (the probe's MSeeds, MosaicTest_Seeds.SeededPixels' rule on the pass's grid: theta
        0.75 for the character's blended layers, k 0.25 for the surface members, a 3D member pixel seeds): every seeded member px covered (FAIL otherwise), the
        seeded px' 1.5-block dilation uncovered only at the margin makes the moment short (WARN OV1p<n>S); blocks > 0 where a moment seeds, blocks == 0 where it
        seeds nothing; at least one v moment of the walk seeds; the whole visible footprint's cover printed only
  OS5   both orders (13.4): the 7.2 save keeps sections 5 and 6 byte-equal and its section 1 differs (Present: the 7.2 drag moved >= 1); this player then reads
        cloth.tears operations 1, no cloth.tearMismatch finding, the instance torn, the entry's drape = the 7.2 save's blob (its name, = SHA-256), a re-save
        without an edit names the same blob, the grab listed by cloth.grabs. (The lead's ruling of 2026-11-13) "sections 5 and 6 byte-equal" is the 7.2 form,
        judged only when the last build keeps unknown sections verbatim (its build.json's commit has no ClothTearLog.cs); with a 7.3 or later last build:
        section 5 byte-equal to S1's and section 6 of S2 equal to S3's re-save (a 7.3 writer re-writes section 6's offsets after its drag); the form and why print
  OP13  (--rehearsal) spec 17.6 steps 1-5 once through ui.input on the trial outfit (lines OP13_<step><x>): each press's visible change measured (a motion of
        >= 0.05 units, an operation, an entry, a state) and its time; a step that changes nothing is a FAIL line (to the lead); one later than the one-second
        rule is a WARN; a missing mod is a WARN "development input absent" (OD10's)
  LOAD<s> the free RAM and the CPU load at the start of every timing session
Outputs:
  <out>\\undress_player_report.txt  first and last line "SUMMARY: N PASS, M FAIL", second line "WARN: K (ids)", then one line per check
  <out>\\undress_player_check.json  details of every check
  <out>\\<session>\\player.log, userdata\\
Exit code: 0 every check passed (WARN allowed), 1 a check failed, 2 setup error, 3 aborted by the game gate.
Ports: 17969 (players), 17966 (the Editor). Always 127.0.0.1, never localhost.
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
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)        # python -I does not add the script's folder
from constraint_player_check import (Abort, Results, SetupError, free_gb, game_processes, guard, log, move_aside, port_listeners, running_games,  # noqa: E402
                                     target_rel, CREATE_NO_WINDOW, T0)
from wet_player_check import ROW_IDLE, ab, frames_of, kill, new_map, stop, two, utc_now  # noqa: E402
from cloth_player_check import NOT_INPUTS, bone_diffs, bones_of, key_of, load, wait_ready, check_log, kill_editor, stop_editor  # noqa: E402
from drape_player_check import DV1P_MASKED, Session, bad, drag_request, largest, med, pct, undo  # noqa: E402

BAR = {"OW1": 0.05, "OW2": 0.05, "OW3": 22.0, "OW4top": 14.0, "OW4bottom": 6.0, "OW5late": 10.0, "OW5frame": 20.0, "OW6steps": 300, "OW6s": 2.5, "OW7": 4.0,
       "OW8replay": 20.0, "OW8rebuild": 10.0, "OW9": 1.2, "OW10": 4.0, "OW9L": 128.0, "OW11top": 15.0, "OW11bottom": 6.0, "OB7": 0.05}
CLOCK = "2026-11-11T00:00:00Z"
TOP_PART, BOTTOM_PART, INNER_BOTTOM = "clothes:top", "clothes:bottom", "clothes:innerBottom"
TOP_RENDERER, BOTTOM_RENDERER = "o_top_h2main_2_t_a", "o_bot_h2mcon_a"
GUID = "stp3.test.undressplayerprobe"
PROBE_DIR, PROBE_PROJ = os.path.join("Tests", "UndressProbe"), "UndressPlayerProbe.csproj"
HAND_R = "cf_J_Hand_R"
MOVED, MOVED_LEAST = 0.01, 100
SLIDE_BY = 0.5                  # OR1's slide (UndressTest_Repeat.cs: the main opening by 0.5)
STROKE = (0.25, 0.5, 8)         # OR1's stroke: FrontLine(dy 0.25, half 0.5, 8) on her bottom
CUT100 = (0.0, 0.6, 10)         # OW8H / OW9H's line: FrontLine(dy 0, half 0.6, 10) on her bottom (140 splits headless)
OW10_BY = 10.5
OV_MOMENTS, OV_JUDGED, OV_VISIBLE, OV_FRAMES = 20, 17, 10, 8
WHEEL_PER_UNIT = 15.0           # OP6: a shift+wheel of 15 pulls the drag's target 1 unit toward the camera
# spec 17.6's trial outfit as OD10 dresses her (UndressTest_Listing.TrialOutfit): the path relative to appearance., the mod's guid, the row's id
TRIAL = (("coord.clothes.top.item", "stp3.jmsdf.summer.female", 78320301, "the JMSDF summer uniform's top"),
         ("coord.clothes.bottom.item", "stp3.jmsdf.summer.female", 78320303, "the JMSDF summer uniform's skirt"),
         ("coord.clothes.innerTop.item", "DMC.LessNippyBras", 1, "the bra"),
         ("coord.clothes.innerBottom.item", "illusion.hs2", 1, "the base-game shorts"),
         ("coord.clothes.pantyhose.item", "com.3dh9527.pantyhose", 77777, "the pantyhose"),
         ("coord.clothes.shoes.item", "illusion.hs2", 4, "the base-game pumps"))


def ms_of(ticks, freq):
    return ticks * 1000.0 / freq if freq else 0.0


# ---------------------------------------------------------------- the test plugin and the players

def build_probe(a, out):
    """Tests\\UndressProbe against the player's own Managed folder, into <out>\\plugins\\<guid>. Returns the plugins folder."""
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


def start(C, kind, deadline):
    """Starts a player: A -batchmode, no plugin; AP -batchmode with the probe; B windowed 1920 x 1080, -noUi, the probe; U and R the same with the UI."""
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
        if kind == "AP":
            args += ["-batchmode", "-pluginsDir", plugins]
        else:
            si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
            si.wShowWindow = 4   # SW_SHOWNOACTIVATE
            args += ["-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-window-mode", "windowed", "-pluginsDir", plugins]
            if kind == "B":
                args.append("-noUi")
    if a.gfx and kind not in ("A", "AP"):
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
    """A headless Editor serving the app (BridgeServe) through unity_batch, which takes the Unity lock and the free-RAM wait; no plugin."""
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
            "-SkipOfflineCompile", "-StallMin", "0", "-LogName", "t73_undresscheck_editor", "-TimeoutMin", str(int(a.editor_ready_min + 20)),
            "-MethodArgs:-serveMinutes,%d,-bridgePort,%d" % (int(a.editor_ready_min + 15), C.port)]
    C.info["commandLine"] = args
    log("session E: starting a headless Editor: %s" % subprocess.list2cmdline(args))
    t0 = time.time()
    C.console = open(console, "w", encoding="utf-8")
    C.proc = subprocess.Popen(args, cwd=C.project, env=env, stdin=subprocess.DEVNULL, stdout=C.console, stderr=subprocess.STDOUT, creationflags=CREATE_NO_WINDOW)
    C.pid = C.proc.pid
    wait_ready(C, t0, min(deadline, t0 + a.editor_ready_min * 60), console)


# ---------------------------------------------------------------- the saved scene: drape blobs and their sections

def blob_sections(data):
    """An HNCS blob: (version, n, {section id: payload}); version 1 has the offsets only (id 1)."""
    if data[:4] != b"HNCS":
        raise RuntimeError("no HNCS blob")
    version = struct.unpack_from("<H", data, 4)[0]
    n = struct.unpack_from("<I", data, 8)[0]
    if version == 1:
        return version, n, {1: data[12:12 + 12 * n]}
    count = struct.unpack_from("<H", data, 6)[0]
    pos, secs = 12, {}
    for _ in range(count):
        sid, length = struct.unpack_from("<HI", data, pos)
        secs[sid] = data[pos + 6:pos + 6 + length]
        pos += 6 + length
    return version, n, secs


def parse_log(p):
    """Section 5 (the tear log, version 1): per operation its kind, path points, new vertices (splits: a = b, t = 0; else edge vertices), triangle changes."""
    ver = struct.unpack_from("<H", p, 0)[0]
    if ver != 1:
        return {"version": ver, "operations": []}
    n, tris, count = struct.unpack_from("<III", p, 2)
    at, ops = 14, []
    for _ in range(count):
        kind = p[at]
        seed = struct.unpack_from("<I", p, at + 1)[0]
        at += 1 + 4 + 12
        npts = struct.unpack_from("<I", p, at)[0]
        at += 4 + 12 * npts + 4
        nv = struct.unpack_from("<I", p, at)[0]
        at += 4
        splits = 0
        for _ in range(nv):
            va, vb, vt = struct.unpack_from("<IIf", p, at)
            at += 12
            if va == vb and vt == 0.0:
                splits += 1
        nc = struct.unpack_from("<I", p, at)[0]
        at += 4
        for _ in range(nc):
            action = p[at + 4]
            at += 5 + (12 if action in (0, 2) else 0) + (2 if action == 2 else 0)
        ops.append({"kind": kind, "seed": seed, "points": npts, "vertices": nv, "splits": splits, "edges": nv - splits, "changes": nc})
    return {"version": ver, "n": n, "triangles": tris, "operations": ops, "digest": p[at:at + 32].hex(), "rest": len(p) - at - 32}


def moved_of(offsets, n):
    c = 0
    for i in range(n):
        x, y, z = struct.unpack_from("<3f", offsets, 12 * i)
        if (x * x + y * y + z * z) ** 0.5 > MOVED:
            c += 1
    return c


def scene_drapes(path):
    """The drape blobs a saved scene names, in the file's order: dicts {part, renderer, name, sha, version, n, sections, moved, log, grabs}; each blob's SHA-256
    checked against its name (res/<sha256>.bin)."""
    out = []
    with zipfile.ZipFile(path) as z:
        doc = json.loads(z.read("scene.json").decode("utf-8"))
        rows = []

        def walk(o):
            if isinstance(o, dict):
                if "part" in o and "renderer" in o and ("drape" in o or "grabs" in o):
                    rows.append(o)
                for v in o.values():
                    walk(v)
            elif isinstance(o, list):
                for v in o:
                    walk(v)
        walk(doc)
        for r in rows:
            row = {"part": r["part"], "renderer": r["renderer"], "name": r.get("drape"), "grabs": r.get("grabs") or [], "values": r.get("values")}
            if r.get("drape"):
                data = z.read(r["drape"])
                sha = hashlib.sha256(data).hexdigest()
                if not r["drape"].endswith(sha + ".bin"):
                    raise RuntimeError("%s: the blob's SHA-256 is %s" % (r["drape"], sha))
                version, n, secs = blob_sections(data)
                row.update(sha=sha, version=version, n=n, sections=secs, size=len(data), moved=moved_of(secs.get(1, b""), n) if 1 in secs else 0,
                           log=parse_log(secs[5]) if 5 in secs else None)
            out.append(row)
    return out


def save_scene(C, name):
    s = C.call({"cmd": "scene.save", "name": name, "overwrite": True, "thumb": "placeholder", "clock": CLOCK}, timeout=600)
    return s["path"]


def drape_row(rows, renderer):
    r = [x for x in rows if x["renderer"] == renderer and x.get("sha")]
    if len(r) != 1:
        raise RuntimeError("the saved scene names %d drapes of %s (%s)" % (len(r), renderer, [(x["renderer"], x.get("name")) for x in rows]))
    return r[0]


def remove(path):
    try:
        os.remove(path)
    except OSError:
        pass


# ---------------------------------------------------------------- small helpers over the probe

def probe(C, cmd, **args):
    return C.call(dict(args, cmd="undressplayer." + cmd), timeout=300)


def now(C):
    r = probe(C, "now")
    return r["t"], r["frequency"]


def rec_on(C, key="", part="", renderer=""):
    return probe(C, "rec", on=True, key=key, part=part, renderer=renderer or "")


def rec_take(C):
    return probe(C, "rec.take")


def rec_off(C):
    C.call({"cmd": "undressplayer.rec", "on": False}, check=False)


def frames_off(C):
    probe(C, "frames", vsync=0, fps=-1)


def garment(C, k, part, renderer=None):
    return probe(C, "garment", key=k, part=part, renderer=renderer or "")


def pick(C, k, part, renderer, rule, **more):
    return probe(C, "pick", key=k, part=part, renderer=renderer or "", rule=rule, **more)


def frontline(C, k, part, renderer, spec):
    dy, half, count = spec
    return probe(C, "frontline", key=k, part=part, renderer=renderer or "", dy=dy, half=half, count=count)["points"]


def state(C, k):
    return probe(C, "state", key=k)


def wait_for(C, cond, limit, step=5):
    """Frames until cond() holds (by real time, cap limit seconds); True when it held."""
    end = time.time() + limit
    while time.time() < end:
        if cond():
            return True
        C.frames(step)
    return cond()


def idle(C, k, limit=120):
    """The character's cloth idle: no session, settle or rest; no take-off."""
    return wait_for(C, lambda: (lambda s: s["busy"] == "None" and not s["takingOff"] and s["session"] is None)(state(C, k)), limit)


def use(C, k, part, renderer=None, bake=True):
    q = {"cmd": "cloth.use", "key": k, "part": part}
    if renderer:
        q["renderer"] = renderer
    C.call(q)
    C.frames(3)
    if bake:
        C.call({"cmd": "cloth.bake", "key": k}, timeout=300)
        C.frames(3)


def redo(C, label):
    r = C.call({"cmd": "redo", "n": 1})
    if r.get("labels") not in (None, [label]):
        raise RuntimeError("redo expected the entry %s, found %s" % (label, r.get("labels")))
    return r


def top_label(C):
    h = C.call({"cmd": "history"})
    return (h.get("undo") or [None])[0], len(h.get("undo") or [])


# ---------------------------------------------------------------- OR2: OR1's slide and tear in three processes and the Editor

def or_scene(C):
    C.call({"cmd": "scene.new"})
    k = key_of(C.call({"cmd": "chara.load", "path": target_rel(C, "female"), "sex": "female"}, timeout=300))
    C.call({"cmd": "chara.motion", "key": k, "physics": False, "look": False})
    C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=0.0))
    C.call({"cmd": "cloth.set", "scope": "scene", "values": {"floor": "none"}})
    C.frames(10)
    return k


def or_session(C, stroke_given):
    """OR1's slide (the main opening by 0.5) and tear (FrontLine(0.25, 0.5, 8) on her bottom) from one state, each saved and undone; twice in a player."""
    k = or_scene(C)
    bones = bones_of(C, k)
    st = C.call({"cmd": "cloth.status"})
    use(C, k, BOTTOM_PART, BOTTOM_RENDERER)
    rows = C.call({"cmd": "cloth.openings", "key": k, "part": BOTTOM_PART, "renderer": BOTTOM_RENDERER})["openings"]
    main = [o for o in rows if o.get("kind") == "band"]
    if not main:
        raise RuntimeError("her bottom lists no main band: %s" % bad(rows))
    mine = None if C.editor else frontline(C, k, BOTTOM_PART, BOTTOM_RENDERER, STROKE)
    stroke = stroke_given if stroke_given is not None else mine
    if not stroke:
        raise RuntimeError("no stroke points")
    reqs = (("slide", "Slide", {"cmd": "cloth.slide", "key": k, "part": BOTTOM_PART, "renderer": BOTTOM_RENDERER, "opening": main[0]["index"], "by": SLIDE_BY}),
            ("tear", "Tear", {"cmd": "cloth.tear", "key": k, "part": BOTTOM_PART, "renderer": BOTTOM_RENDERER, "points": stroke}))
    runs = {"slide": [], "tear": []}
    for what, label, req in reqs:
        for i in range(1 if C.editor else 2):
            r = C.call(req, timeout=900)
            path = save_scene(C, "t73_undresscheck_%s_%s_%d" % (C.letter.lower(), what, i))
            d = drape_row(scene_drapes(path), BOTTOM_RENDERER)
            remove(path)
            ops = len(d["log"]["operations"]) if d.get("log") else 0
            runs[what].append({"sha": d["sha"], "moved": d["moved"], "n": d["n"], "version": d["version"], "operations": ops, "sections": sorted(d["sections"]),
                               "reply": r})
            undo(C, label)
            C.frames(3)
    return {"bones": bones, "burst": st.get("burst"), "runs": runs, "stroke": stroke, "mine": mine, "main": main[0]}


def or_line(C, res):
    def txt(what):
        return "; ".join("%s %d: %s (v%s, sections %s, moved %d of %d, operations %d)" % (what, i + 1, x["sha"][:16], x["version"], x["sections"], x["moved"], x["n"],
                                                                                      x["operations"]) for i, x in enumerate(res["runs"][what]))
    return "%s; %s" % (txt("slide"), txt("tear"))


def or_present(res):
    s, t = res["runs"]["slide"], res["runs"]["tear"]
    return all(x["moved"] >= MOVED_LEAST for x in s) and all(x["operations"] == 1 and 5 in x["sections"] and 6 in x["sections"] for x in t)


def judge_or(a, R, orr):
    k = [orr[x] for x in ("K1", "K2", "K3") if x in orr]
    if len(k) == 3:
        sl = [x["sha"] for e in k for x in e["runs"]["slide"]]
        te = [x["sha"] for e in k for x in e["runs"]["tear"]]
        same_stroke = [e["mine"] == k[0]["stroke"] for e in k[1:]]
        ok = len(set(sl)) == 1 and len(set(te)) == 1 and all(or_present(e) for e in k)
        R.add("OR2", "PASS" if ok else "FAIL", "OR1's slide and tear of BR-Chan's bottom in three player processes, twice in each: slides %d drapes, %d distinct (%s); tears %d drapes, "
              "%d distinct (%s); Present: the slide moved >= %d vertices, the tear's blob holds sections 5 and 6 with 1 operation (%s); the stroke K2 / K3 computed by "
              "themselves equal to K1's (used in all): %s" % (len(sl), len(set(sl)), ", ".join(sorted(set(s[:16] for s in sl))), len(te), len(set(te)),
                                                             ", ".join(sorted(set(s[:16] for s in te))), MOVED_LEAST, all(or_present(e) for e in k), same_stroke))
    elif a.session_on("K", ["OR2"]):
        R.add("OR2", "FAIL", "not judged: %d of the three player sessions gave their runs" % len(k))
    if "E" in orr and "K1" in orr:
        e, p = orr["E"], orr["K1"]
        diffs, missing = bone_diffs(e["bones"], p["bones"])
        outside = [(pth, dd) for pth, dd in diffs if pth.rsplit("/", 1)[-1] in NOT_INPUTS]
        diffs = [(pth, dd) for pth, dd in diffs if pth.rsplit("/", 1)[-1] not in NOT_INPUTS]
        note = ("; %d bones that are no input differ (%s)" % (len(outside), ", ".join("%s %.3g" % (pth.rsplit("/", 1)[-1], dd) for pth, dd in outside))) if outside else ""
        pairs = [(w, e["runs"][w][0]["sha"], p["runs"][w][0]["sha"]) for w in ("slide", "tear")]
        txt = ", ".join("%s %s (Editor) / %s (player)" % (w, se[:16], sp[:16]) for w, se, sp in pairs)
        if diffs or missing:
            R.add("OR2j", "WARN", "inputs differ: bones.dump of the Editor and of the player disagree on %d of %d bones (%s)%s; %s are therefore not a JIT / AOT comparison"
                  % (len(diffs), len(set(e["bones"]) & set(p["bones"])), ", ".join("%s %.3g" % (pth, d) for pth, d in diffs[:10]),
                     ("; on one side only: %s" % missing[:10]) if missing else "", txt), bones=diffs[:200], missing=missing[:200])
        elif not e.get("burst"):
            R.add("OR2j", "WARN", "the Editor's cloth.status.burst is %s: its runs are not Burst's JIT; %s" % (e.get("burst"), txt))
        elif all(se == sp for _, se, sp in pairs):
            R.add("OR2j", "PASS", "the Editor's Burst JIT and the player's AOT code give the same drapes (%s; %d bones read, the inputs equal; K1's stroke used in both)%s" % (txt, len(e["bones"]), note))
        else:
            R.add("OR2j", "WARN", "named finding: with the same inputs (%d bones equal) the Editor's Burst JIT and the player's AOT code differ: %s; the promise stays per compiled form"
                  % (len(e["bones"]), txt))
    elif a.session_on("E", ["OR2"]) and not a.no_editor:
        R.add("OR2j", "FAIL", "not judged: the Editor's runs %s, K1's %s" % ("E" in orr, "K1" in orr))
    elif a.no_editor:
        R.add("OR2j", "WARN", "not run (--no-editor)")


# ---------------------------------------------------------------- session B: the bars in the player

def fresh(C):
    """A fresh pair for a check (UndressTest's rule: no check inherits the state of the one before): both deleted, both loaded again (two())."""
    for k in (C.key_a, C.key_b):
        if k:
            C.call({"cmd": "delete", "key": k}, check=False)
    C.key_a = C.key_b = None
    C.frames(5)
    two(C)
    C.frames(30)
    return C.key_a


def ow2(C):
    k = fresh(C)
    use(C, k, TOP_PART, TOP_RENDERER)
    p = pick(C, k, TOP_PART, TOP_RENDERER, "handskin")
    C.call({"cmd": "cloth.grab", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "at": p["at"], "to": {"key": k, "bone": HAND_R, "offset": p["skinOffset"]},
            "radius": 0.2})
    C.frames(30)
    grabs = []
    glabel = top_label(C)[0]           # cloth.grab's entry (a 7.1 command: its own label, read from the history; dry run dry1's F1)

    def off():
        undo(C, glabel)
        C.frames(10)

    def on():
        redo(C, glabel)
        C.frames(10)
        grabs.append(len(C.call({"cmd": "cloth.grabs", "key": k})["rows"]))
    off_m, on_m, d, offs, ons = ab(C, off, on)

    def watch(n=300):
        rec_on(C)
        C.frames(n)
        rows = rec_take(C)["rows"]
        rec_off(C)
        return med([x["watch"] for x in rows]), statistics.mean([x["watch"] for x in rows]) if rows else 0.0, len(rows)
    w_with = watch()
    undo(C, glabel)
    C.frames(10)
    w_none = watch()
    present = bool(grabs) and all(g >= 1 for g in grabs) and w_with[1] > w_none[1]
    C.R.add("OW2", "FAIL" if not present else ("PASS" if d <= BAR["OW2"] else "WARN"),
            "a still drape (BR-Chan's top cloth, the field baked) with a grab of particle %s (%.3f from her right hand's skin) to her standing right hand: the frame %.3f ms against "
            "%.3f without it (undo / redo of «Grab»): %+.4f ms (median of the rounds' differences; with %s, without %s; grabs listed per round %s); the follow watch's own time a "
            "frame %.5f ms (median %.5f) with the grab, %.5f (%.5f) without, over %d / %d frames. Bar +0.05 ms" % (p["particle"], p["start"], on_m, off_m, d, ons, offs, grabs, w_with[1],
                                                                                                             w_with[0], w_none[1], w_none[0], w_with[2], w_none[2]))


def ow5(C):
    k = fresh(C)
    use(C, k, TOP_PART, TOP_RENDERER)
    p = pick(C, k, TOP_PART, TOP_RENDERER, "front")
    rec_on(C, k, TOP_PART, TOP_RENDERER)
    try:
        r = C.call({"cmd": "cloth.cut", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "kind": "hole", "at": p["at"], "radius": 0.2, "seed": 11}, timeout=600)
        C.frames(3)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    ops0 = next((x.get("ops") for x in rows if x.get("ops") is not None), 0)
    land = next((i for i, x in enumerate(rows) if (x.get("ops") or 0) > ops0), None)
    sess = [x for x in rows if x.get("sess")]
    longest = max([x["frame"] for x in sess] or [0.0])
    g = garment(C, k, TOP_PART, TOP_RENDERER)
    present = land is not None and g.get("operations") == 1 and (r.get("removed") or 0) > 0
    if present:
        L, nx = rows[land], rows[land + 1] if land + 1 < len(rows) else {}
        ok = L["late"] <= BAR["OW5late"] and L["frame"] <= BAR["OW5frame"]
        txt = ("the frame it landed in (frame %s, the first whose end shows %d operation): LateUpdate phase %.2f ms (the session's commit and the instance's rebuild; bar 10 ms), "
               "the whole frame %.2f ms (bar 20 ms), Update phase %.2f ms; the next frame: LateUpdate %.2f, Update %.2f, whole %.2f ms" % (L["f"], L.get("ops"), L["late"], L["frame"],
                                                                                                                                   L["upd"], nx.get("late", -1), nx.get("upd", -1), nx.get("frame", -1)))
    else:
        ok, txt = False, "the hole did not land (operations %s, frames %d)" % (g.get("operations"), len(rows))
    C.R.add("OW5", "FAIL" if not present else ("PASS" if ok else "WARN"),
            "a hole of radius 0.2 (cloth.cut, seed 11) at BR-Chan's top's front particle %s: %s; the session's %d frames, the longest %.2f ms; added %s, removed %s"
            % (p["particle"], txt, len(sess), longest, r.get("added"), r.get("removed")), reply=r)
    undo(C, "Hole")
    C.frames(3)
    # OW5c (the lead's 17:02; information, no bar): the commit frame of a plain 1-unit cloth.drag on the same top in the same session, so the record says
    # whether the landing frame's cost is any session's commit or the tear's own
    at = p["at"]
    rec_on(C, k, TOP_PART, TOP_RENDERER)
    try:
        rd = C.call({"cmd": "cloth.drag", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "at": at, "path": [[at[0], at[1], at[2] + 1.0]], "radius": 0.4,
                     "strength": 0.8, "relax": True}, timeout=600)
        C.frames(3)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    end = next((i for i in range(1, len(rows)) if rows[i - 1].get("sess") and not rows[i].get("sess")), None)
    sess = [x for x in rows if x.get("sess")]
    if end is not None:
        E = rows[end]
        txt = "the frame it committed in (frame %s, the first whose end shows no session): LateUpdate phase %.2f ms, the whole frame %.2f ms; the session's %d frames: LateUpdate "               "median %.2f, the longest frame %.2f ms" % (E["f"], E["late"], E["frame"], len(sess), med([x["late"] for x in sess]), max([x["frame"] for x in sess] or [0.0]))
    else:
        txt = "no commit frame seen (%d rows)" % len(rows)
    C.R.add("OW5c", "INFO", "a plain 1-unit cloth.drag of BR-Chan's top at the same particle in the same session (steps %s + relax %s, moved %s): %s" % (
        rd.get("steps"), rd.get("relaxSteps"), rd.get("moved"), txt), reply=rd)
    undo(C, top_label(C)[0])
    C.frames(3)


def ow9_8(C):
    k = fresh(C)
    use(C, k, BOTTOM_PART, BOTTOM_RENDERER)
    g0 = garment(C, k, BOTTOM_PART, BOTTOM_RENDERER)
    line = frontline(C, k, BOTTOM_PART, BOTTOM_RENDERER, CUT100)
    r = C.call({"cmd": "cloth.cut", "key": k, "part": BOTTOM_PART, "renderer": BOTTOM_RENDERER, "kind": "line", "points": line}, timeout=600)
    C.frames(3)
    g1 = garment(C, k, BOTTOM_PART, BOTTOM_RENDERER)
    path = save_scene(C, "t73_undresscheck_ow9")
    d = drape_row(scene_drapes(path), BOTTOM_RENDERER)
    lg = d.get("log") or {"operations": []}
    ops = len(lg["operations"])
    splits = sum(o["splits"] for o in lg["operations"])
    edges = sum(o["edges"] for o in lg["operations"])
    s5, s6 = len(d["sections"].get(5, b"")), len(d["sections"].get(6, b""))
    b0, b1, n0, added = g0["bytes"], g1.get("bytes", 0), max(1, g0["sourceVertices"]), g1.get("added", 0)
    per_vertex = b0 / float(n0)
    allow = BAR["OW9"] * b0 + added * per_vertex
    present = added > 0 and ops >= 1
    C.R.add("OW9", "FAIL" if not present else ("PASS" if b1 <= allow else "WARN"),
            "a cut line across BR-Chan's bottom (FrontLine(0, 0.6, 10), %d points; clipped %s, added %s): native bytes untorn %d, torn %d (%.3f x); the bar 1.2 x untorn + the added "
            "vertices' arrays (%d added x %.1f B, the untorn instance's bytes per render vertex of %d) = %d B" % (len(line), r.get("clipped"), r.get("added"), b0, b1, b1 / float(max(1, b0)),
                                                                                                             added, per_vertex, n0, allow))
    tot, tot_h = s5 + s6, s5 + s6 + 12
    per_split = tot / float(max(1, splits))
    C.R.add("OW9L", "FAIL" if splits <= 0 else ("PASS" if per_split <= BAR["OW9L"] else "WARN"),
            "the log in the saved blob (one user operation is one log operation since 06:33, so the bar is per split: the lead's 17:02): section 5 %d B + section 6 %d B = %d B "
            "(%d with the two 6-byte headers) for %d operation(s) of %d splits (vertex records a = b, t = 0) and %d edge vertices: %.1f B per split, %.1f B per operation. Bar "
            "128 B per split" % (s5, s6, tot, tot_h, ops, splits, edges, per_split, tot / float(max(1, ops))), log=lg)
    # OW8 on the same file: loaded, the replay and the rebuild timed in process
    t0 = time.perf_counter()
    C.call({"cmd": "scene.load", "path": path}, timeout=600)
    load_ms = (time.perf_counter() - t0) * 1000.0
    built = wait_for(C, lambda: garment(C, k, BOTTOM_PART, BOTTOM_RENDERER).get("torn") is True, 60, 2)
    rp = probe(C, "replay", key=k, part=BOTTOM_PART, renderer=BOTTOM_RENDERER, n=3) if built else {}
    replay, rebuild_all = rp.get("replayMs", -1.0), rp.get("rebuildMs", -1.0)
    rebuild = rebuild_all - replay if built else -1.0
    present8 = built and rp.get("code") is None and rp.get("operations") == ops and splits >= 1
    ok8 = replay <= BAR["OW8replay"] and rebuild <= BAR["OW8rebuild"]
    C.R.add("OW8", "FAIL" if not present8 else ("PASS" if ok8 else "WARN"),
            "the cut of OW9 (%d splits, %d added vertices) saved and loaded (scene.load %.0f ms over the bridge; torn after the load %s): ClothTearLog.ReplayOf %.2f ms (the least "
            "of 3; %s), ClothInstance.Rebuild() %.2f ms (the least of 3: %s; it replays the log itself) less the replay = the rebuild %.2f ms. Bars 20 ms; 10 ms"
            % (splits, added, load_ms, built, replay, rp.get("code") or "ok", rebuild_all, rp.get("rebuilds"), rebuild), replay=rp)
    remove(path)


def stage_spans(rows, freq):
    """The recorder's take-off frames: per stage its frames and its span (the end of its last frame less the end of the frame before its first)."""
    out = {}
    for i, x in enumerate(rows):
        st = (x.get("sess") or {}).get("stage")
        if st:
            s = out.setdefault(st, {"frames": 0, "from": rows[i - 1]["t"] if i > 0 else x["t"], "to": x["t"]})
            s["frames"] += 1
            s["to"] = x["t"]
    for s in out.values():
        s["seconds"] = ms_of(s["to"] - s["from"], freq) / 1000.0
    return out


def ow4_6(C):
    for what, part, renderer, bar in (("top", TOP_PART, TOP_RENDERER, BAR["OW4top"]), ("bottom", BOTTOM_PART, BOTTOM_RENDERER, BAR["OW4bottom"])):
        k = fresh(C)
        use(C, k, part, renderer)
        rec_on(C, k)
        try:
            t0 = time.perf_counter()
            r = C.call({"cmd": "cloth.takeoff", "key": k, "part": part, "item": False}, timeout=600)
            wall = time.perf_counter() - t0
            C.frames(3)
            tk = rec_take(C)
        finally:
            rec_off(C)
        spans = stage_spans(tk["rows"], tk["frequency"])
        steps = r.get("steps") or {}
        states = r.get("states") or {}
        present = (steps.get("fall") or 0) > 0 and 2 in states.values()
        C.R.add("OW4" + ("" if what == "top" else "b"), "FAIL" if not present else ("PASS" if wall <= bar else "WARN"),
                "cloth.takeoff {item: false} of BR-Chan's %s (%s cloth) end to end: %.2f s (the command over the bridge); steps %s / %s / %s (slide / lift / fall), settled %s, forced %s, "
                "renderers %s, left out %s, crossed %s, states %s; the recorder's stages %s. Bar %.0f s"
                % (what, renderer, wall, steps.get("slide"), steps.get("lift"), steps.get("fall"), r.get("settled"), r.get("forced"), r.get("renderers"), r.get("leftOut"),
                   r.get("crossed"), states, ", ".join("%s %d frames %.2f s" % (s, v["frames"], v["seconds"]) for s, v in spans.items()), bar), reply=r)
        if what == "top":
            fall = spans.get("fall")
            fs = steps.get("fall") or 0
            ok = fall is not None and fs <= BAR["OW6steps"] and fall["seconds"] <= BAR["OW6s"]
            C.R.add("OW6", "FAIL" if fall is None or fs <= 0 else ("PASS" if ok else "WARN"),
                    "the fall stage of OW4's top: %d steps in %s s over %s frames (the recorder's frames whose session stage is fall). Bars 300 steps, 2.5 s"
                    % (fs, "%.3f" % fall["seconds"] if fall else "?", fall["frames"] if fall else "?"))
        undo(C, "Take off")
        C.frames(5)


def ow10(C):
    k = fresh(C)
    use(C, k, BOTTOM_PART, BOTTOM_RENDERER)
    t0 = time.perf_counter()
    r = C.call({"cmd": "cloth.slide", "key": k, "part": BOTTOM_PART, "renderer": BOTTOM_RENDERER, "by": OW10_BY}, timeout=600)
    wall = time.perf_counter() - t0
    present = (r.get("moved") or 0) >= 8.0
    C.R.add("OW10", "FAIL" if not present else ("PASS" if wall <= BAR["OW10"] else "WARN"),
            "cloth.slide of BR-Chan's bottom's waist by +10.5 (whole, the command over the bridge): %.2f s; steps %s + relax %s, moved %s, atEnd %s, stuck %s %s, crossed %s. Bar 4.0 s; "
            "Present: the band moved >= 8" % (wall, r.get("steps"), r.get("relaxSteps"), r.get("moved"), r.get("atEnd"), r.get("stuck"), r.get("stuckAt"), r.get("crossed")), reply=r)
    undo(C, "Slide")
    C.frames(3)


def ow7(C):
    k = fresh(C)
    use(C, k, TOP_PART, TOP_RENDERER)
    p = pick(C, k, TOP_PART, TOP_RENDERER, "handskin")
    g = C.call({"cmd": "cloth.grab", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "at": p["at"], "to": {"key": k, "bone": HAND_R, "offset": p["skinOffset"]},
                "radius": 0.2, "undo": False})
    C.call({"cmd": "ik.enable", "key": k, "on": True, "undo": False})
    C.frames(3)
    t1 = time.time() + 1.0
    while time.time() < t1:
        C.frames(5)
    hand0 = probe(C, "bones", key=k, names=[HAND_R])[HAND_R]
    rec_on(C, k, TOP_PART, TOP_RENDERER)
    try:
        for i in range(1, 21):
            t = [hand0[0], hand0[1] + 0.6 * i / 20.0, hand0[2] + 0.8 * i / 20.0]
            C.call({"cmd": "ik.set", "key": k, "space": "world", "targets": {"RightHand": {"pos": t}}, "undo": False})
            C.frames(2)
        t_end, freq = now(C)
        done = wait_for(C, lambda: (lambda s: s["top"] == "Grab follows" and s["busy"] == "None")(state(C, k)), 20, 3)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    hand1 = probe(C, "bones", key=k, names=[HAND_R])[HAND_R]
    moved = sum((u - v) ** 2 for u, v in zip(hand0, hand1)) ** 0.5
    f0 = rows[0].get("follows", 0) if rows else 0          # the watch's follows begun when the recorder was armed (before the drag)
    began = next((x for x in rows if (x.get("follows") or 0) > f0), None)
    first = next((x for x in rows if (x.get("sess") or {}).get("mode") == "follow" and (x.get("sess") or {}).get("steps", 0) > 0), None)
    commit = next((x for x in rows if x["t"] >= t_end and x.get("top") == "Grab follows"), None)

    def sec(x):
        return "%.3f" % (ms_of(x["t"] - t_end, freq) / 1000.0) if x else "never"
    secs = ms_of(commit["t"] - t_end, freq) / 1000.0 if commit else None
    rows_g = C.call({"cmd": "cloth.grabs", "key": k})["rows"]
    reach = rows_g[0].get("reach") if rows_g else None
    present = moved >= 0.9 and commit is not None and done
    C.R.add("OW7", "FAIL" if not present else ("PASS" if secs <= BAR["OW7"] else "WARN"),
            "a grab %s of BR-Chan's top (particle %s, %.3f from the hand's skin) to her right hand, IK on, her hand's target moved (0, 0.6, 0.8) in 20 ik.set steps: the hand moved %.3f; "
            "after the drag's end the follow began %s s, its first step %s s, its commit («Grab follows») %s s; reach %s. Bar 4 s" % (g.get("grab"), p["particle"], p["start"], moved,
                                                                                                                                     sec(began), sec(first), sec(commit), reach))


def ob7(C, panel):
    cid = "OB7p" if panel else "OB7"
    k = fresh(C)
    if panel:
        make_cloth_ops(C, k, BOTTOM_PART, BOTTOM_RENDERER)
    else:
        use(C, k, BOTTOM_PART, BOTTOM_RENDERER)
    b = probe(C, "bones", key=k, names=["cf_J_Hips"])
    hips, fwd = b["cf_J_Hips"], b["forward"]
    fl = (fwd[0] ** 2 + fwd[2] ** 2) ** 0.5 or 1.0
    spot = [hips[0] + 4.0 * fwd[0] / fl, hips[1], hips[2] + 4.0 * fwd[2] / fl]
    m = probe(C, "map.under", points=[spot[0], hips[1] + 2.0, spot[2]], above=0.0, below=60.0)
    row = m["rows"][0]
    if not row["hit"]:
        raise RuntimeError("no map surface under the spot %s (map loaded %s)" % (spot, m.get("loaded")))
    at = [spot[0], row["height"] + 3.0, spot[2]]
    t = probe(C, "takeoff", key=k, part=BOTTOM_PART, item=True, at=at)
    if not t.get("started"):
        raise RuntimeError("the take-off did not start: %s" % bad(t))
    wait_for(C, lambda: probe(C, "takeoff.state")["done"], 180, 5)
    C.frames(5)
    st = probe(C, "takeoff.state")
    inst = (st.get("instances") or [{}])[0]
    drop = (inst.get("fallFrom") or 0.0) - (inst.get("fallTo") or 0.0)
    item = st.get("item")
    low = probe(C, "item.lowest", item=item) if item else {}
    lowest, mh = (low.get("lowest") or [None, None, None])[1], low.get("mapHeight")
    present = item is not None and drop >= 2.0 and lowest is not None and mh is not None
    ok = present and abs(lowest - mh) <= BAR["OB7"]
    C.R.add(cid, "FAIL" if not ok else "PASS",
            "the landing on illusion.hs2#10 (%s): the spot 4 units ahead of her hips %s, the map's height there %.4f (%s); cloth.takeoff's op with the item at %s: %s, steps %s / %s / %s, "
            "the fall's drop %.3f (FallFrom %s -> FallTo %s; Present >= 2); the item %s (%s triangles, renderers %s): its lowest drawn point %s, the map's height under it %s (%s): "
            "%s. Bar 0.05" % ("«Make cloth» at her root on the map" if panel else "cloth.use", [round(v, 3) for v in spot], row["height"], row.get("source"), [round(v, 3) for v in at],
                              st.get("code") or "ok", st.get("slide"), st.get("lift"), st.get("fall"), drop, inst.get("fallFrom"), inst.get("fallTo"), item, low.get("triangles"),
                              low.get("renderers"), low.get("lowest"), mh, low.get("mapSource"), "%+.4f" % (lowest - mh) if present else "not measured"), state=st, lowest=low)
    if st.get("code") is None:
        undo(C, "Take off")
    C.frames(5)


# ---------------------------------------------------------------- OV1p: the five walks of 15.5 in the player's real frames

def make_cloth_ops(C, k, part, renderer):
    """The panel's «Make cloth» through StudioOps (the probe): the flaps' removal ended and nothing runs; a field that is not ready then (the pose moved since
    the make) is baked by cloth.bake and awaited (dry run dry1's F2)."""
    mk = probe(C, "makecloth", key=k, part=part, renderer=renderer)
    if not mk.get("ok"):
        raise RuntimeError("«Make cloth» of %s: %s" % (renderer, bad(mk)))
    if not wait_for(C, lambda: (lambda st: st["makeDone"] is not False and st["busy"] == "None")(state(C, k)), 90):
        raise RuntimeError("«Make cloth» of %s did not end: %s" % (renderer, bad(state(C, k))))
    if state(C, k)["field"] != "ready":
        # session B's pair has physics and look on: the pose keeps moving, so the probe's read may stay short of ready; the take-off bakes its own field when
        # it needs one (dry run dry3's F2b: no wait on ready)
        C.call({"cmd": "cloth.bake", "key": k}, timeout=300)
        wait_for(C, lambda: (lambda st: st["field"] == "ready" and st["busy"] == "None")(state(C, k)), 20)
    return state(C, k)["field"]


def walk_char(C, masked, off_kinds, parts, panel=False):
    """A fresh BR-Chan at the origin (physics and look off, Idle_00 at 0), the masked outfit or her own, kinds off by state, the parts made cloth (her own
    garments by name, the masked ones by their largest readable renderer; panel: the panel's «Make cloth» through StudioOps, its inner flaps removed, else
    cloth.use), the field baked, the three masks at coverage, the probe's walk set up."""
    k = key_of(C.call({"cmd": "chara.load", "path": target_rel(C, "female"), "sex": "female"}, timeout=300))
    C.call({"cmd": "chara.motion", "key": k, "physics": False, "look": False})
    C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=0.0))
    if masked:
        for path, ref in DV1P_MASKED:
            C.call({"cmd": "chara.edit.item", "key": k, "path": path, "ref": ref}, timeout=300)
        C.frames(10)
    if off_kinds:
        C.call({"cmd": "chara.clothes", "key": k, "states": {str(x): 2 for x in off_kinds}})
        C.frames(5)
    keys = []
    for part in parts:
        r = (BOTTOM_RENDERER if part == BOTTOM_PART else TOP_RENDERER if part == TOP_PART else None) if not masked else largest(C, k, part)
        if r is None:
            r = largest(C, k, part)
        if panel:
            make_cloth_ops(C, k, part, r)
        else:
            C.call({"cmd": "cloth.use", "key": k, "part": part, "renderer": r})
        keys.append((part, r))
    C.frames(3)
    C.call({"cmd": "cloth.bake", "key": k}, timeout=300)
    C.call({"cmd": "cloth.masks", "key": k, "upper": "coverage", "lower": "coverage", "bra": "coverage"}, timeout=120)
    C.frames(3)
    su = probe(C, "walk.setup", key=k)
    return k, keys, su


def moment(C, label):
    C.frames(2)                                  # real frames between the scene's change and the moment's renders
    return probe(C, "walk.moment", label=label)


def ov_w1(C, panel=False):
    """OV1: her bottom (kinds 2-7 off) and the masked bottom (kinds 3-7 off), each slid from its band to the mid-knees by cloth.slide in 10 stages, a moment after each;
    panel: the garments made cloth by the panel's «Make cloth»."""
    rows, present = [], []
    ok = True
    for masked in (False, True):
        k, keys, _ = walk_char(C, masked, list(range(3 if masked else 2, 8)), [BOTTOM_PART], panel)
        try:
            part, r = keys[0]
            kn = probe(C, "knees", key=k, part=part, renderer=r)
            total = kn["total"]
            moved, refused = 0.0, 0
            for s in range(1, 11):
                rp = C.call({"cmd": "cloth.slide", "key": k, "part": part, "renderer": r, "by": total / 10.0}, timeout=600, check=False)
                if not rp.get("ok"):
                    refused += 1
                else:
                    moved += rp.get("moved") or 0.0
                rows.append(moment(C, "%s stage %d" % ("masked" if masked else "own", s)))
            present.append("%s %s: the band at %.3f on its path, the knees at %.3f: asked %.3f in 10 stages, moved %.3f, refused %d" % ("masked" if masked else "own", r, kn["pathAt"],
                                                                                                                                  kn["knees"], total, moved, refused))
            ok = ok and refused == 0 and total > 2.0 and moved >= 0.8 * total
        finally:
            probe(C, "walk.end")
            C.call({"cmd": "delete", "key": k}, check=False)
            C.frames(5)
    return rows, ok, "; ".join(present)


def ov_w2(C, panel=False):
    """OV2: the masked outfit (kinds 4-7 off); cloth.takeoff's op of the masked top, then the masked bottom, then her inner bottom: pass 1 without the item gives the
    steps (undone), pass 2 with the item (ClothPart.SettleFrameMs 1, R5's fixture) renders moments inside its frames at the marks and in the frame the slot turns off."""
    k, keys, _ = walk_char(C, True, [4, 5, 6, 7], [TOP_PART, BOTTOM_PART, INNER_BOTTOM], panel)
    rows, present, ok = [], [], True
    last_off = None
    try:
        for part, kind in ((TOP_PART, 0), (BOTTOM_PART, 1), (INNER_BOTTOM, 3)):
            name = part.split(":", 1)[1]
            probe(C, "takeoff", key=k, part=part, item=False)
            wait_for(C, lambda: probe(C, "takeoff.state")["done"], 180, 5)
            p1 = probe(C, "takeoff.state")
            S, L, F = p1["slide"], p1["lift"], p1["fall"]
            undone = p1.get("code") is None
            if undone:
                undo(C, "Take off")
                C.frames(5)

            def q(n, a, b):
                return max(1, -(-n * a // b))
            marks = ["%s A 1/2|0|%d" % (name, q(S, 1, 2)), "%s B start|1|1" % name, "%s C start|2|1" % name, "%s C 1/2|2|%d" % (name, q(F, 1, 2))]
            rows.append(moment(C, name + " start"))
            probe(C, "walk.marks", marks=marks, kind=kind, off=name + " off")
            t = probe(C, "takeoff", key=k, part=part, item=True, settleFrameMs=1)
            got = []

            def off_done():
                w = probe(C, "walk.take")          # the moments the frames rendered so far (taken as they come)
                got.extend(w["rows"])
                return bool(w.get("offDone"))
            wait_for(C, off_done, 240, 5)
            rows.extend(got)
            p2 = probe(C, "takeoff.state")
            if part != TOP_PART:
                C.frames(30)
                rows.append(moment(C, name + " off + 30 frames"))
            last_off = name + " off"
            late = sum(1 for x in got if "not reached" in x.get("label", ""))
            same = (p2["slide"], p2["lift"], p2["fall"]) == (S, L, F)
            st = state(C, k)
            off = (st.get("clothes") or [0] * 8)[kind] == 2
            present.append("%s: pass 1 %d/%d/%d (undone %s), pass 2 %s/%s/%s %s, marks after the end %d, forced %s, state off %s, item %s" % (
                name, S, L, F, undone, p2["slide"], p2["lift"], p2["fall"], p2.get("code") or ("ok" if t.get("started") else "refused"), late, p2.get("forced"), off, p2.get("item")))
            ok = ok and t.get("started") and p2.get("code") is None and undone and same and late == 0 and off and p2.get("item") is not None
    finally:
        probe(C, "walk.end")
        C.call({"cmd": "delete", "key": k}, check=False)
        C.frames(5)
    judged_last = any(x.get("label", "").startswith(last_off or "\0") and x.get("kind") in ("v", "c", "m") for x in rows) if last_off else False
    return rows, bool(ok and judged_last), "; ".join(present) + "; the frame the last lower garment's slot turns off (%s) judged: %s" % (last_off, judged_last)


def ov_w3(C):
    """OV3: the masked outfit (kinds 3-7 off), cloth.cut hole r 0.5 at the masked bottom's kept particle nearest o_mnpb's region centre, then the idle row plays
    (scene paused, 8 stepped frames between moments)."""
    k, keys, _ = walk_char(C, True, [3, 4, 5, 6, 7], [BOTTOM_PART])
    rows = []
    try:
        part, r = keys[0]
        p = pick(C, k, part, r, "region")
        h = C.call({"cmd": "cloth.cut", "key": k, "part": part, "renderer": r, "kind": "hole", "at": p["at"], "radius": 0.5}, timeout=600)
        rows.append(moment(C, "the hole"))
        C.call({"cmd": "scene.pause", "paused": True})
        C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=1.0))
        for i in range(1, OV_MOMENTS):
            C.call({"cmd": "scene.step", "n": OV_FRAMES}, timeout=120)
            rows.append(moment(C, "idle +%d frames" % (i * OV_FRAMES)))
    finally:
        C.call({"cmd": "scene.pause", "paused": False}, check=False)
        probe(C, "walk.end")
        C.call({"cmd": "delete", "key": k}, check=False)
        C.frames(5)
    ok = (h.get("removed") or 0) > 0
    return rows, ok, "the hole at particle %s, %.3f from the region's centre: removed %s, added %s" % (p["particle"], p["distance"], h.get("removed"), h.get("added"))


def ov_w4(C):
    """OV4: the masked outfit (kinds 1, 3-7 off), the masked top's hem band's front particle grabbed (to its own point) and moved 2 units away from her hips by
    cloth.grab.move in 20 stages, a moment after each."""
    k, keys, _ = walk_char(C, True, [1, 3, 4, 5, 6, 7], [TOP_PART])
    rows, refused, reach = [], 0, None
    try:
        part, r = keys[0]
        p = pick(C, k, part, r, "bandfront")
        g = C.call({"cmd": "cloth.grab", "key": k, "part": part, "renderer": r, "at": p["at"], "to": p["at"], "undo": False})["grab"]
        C.frames(20)
        for s in range(1, OV_MOMENTS + 1):
            to = [p["at"][i] + p["away"][i] * 2.0 * s / OV_MOMENTS for i in range(3)]
            rp = C.call({"cmd": "cloth.grab.move", "key": k, "part": part, "renderer": r, "grab": g, "to": to}, timeout=600, check=False)
            if not rp.get("ok"):
                refused += 1
            else:
                reach = rp.get("reach")
            rows.append(moment(C, "stage %d (%.3f away)" % (s, 2.0 * s / OV_MOMENTS)))
        q = pick(C, k, part, r, "index", index=p["particle"])
        moved = sum((u - v) ** 2 for u, v in zip(q["at"], p["at"])) ** 0.5
    finally:
        probe(C, "walk.end")
        C.call({"cmd": "delete", "key": k}, check=False)
        C.frames(5)
    return rows, refused == 0 and moved >= 1.5, "grab %s of the hem's particle %s: moved %.3f (Present >= 1.5), the last reach %s, refused %d" % (g, p["particle"], moved, reach, refused)


def ov_w5(C):
    """OV5: the masked outfit (kinds 4-7 off), the masked top, bottom and her inner bottom taken off by cloth.takeoff with items, then the idle row plays (scene
    paused, 8 stepped frames between moments); no item holds a mosaic member, her set keeps its size."""
    k, keys, su = walk_char(C, True, [4, 5, 6, 7], [TOP_PART, BOTTOM_PART, INNER_BOTTOM])
    rows, lines, items, hits = [], [], [], 0
    try:
        for part, _ in keys:
            t = C.call({"cmd": "cloth.takeoff", "key": k, "part": part, "item": True}, timeout=600, check=False)
            item = t.get("item")
            if item:
                items.append(item)
                mb = probe(C, "walk.members", item=item, key=k)
                hits += len(mb["members"])
                lines.append("%s: item %s, members in it %s, set %s" % (part, item, mb["members"], mb["setSize"]))
            else:
                lines.append("%s: no item (%s %s)" % (part, t.get("code"), t.get("unavailable") or t.get("error")))
        size1 = probe(C, "walk.members", item=items[0], key=k)["setSize"] if items else -1
        C.call({"cmd": "scene.pause", "paused": True})
        C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=1.0))
        for i in range(OV_MOMENTS):
            if i > 0:
                C.call({"cmd": "scene.step", "n": OV_FRAMES}, timeout=120)
            rows.append(moment(C, "idle +%d frames" % (i * OV_FRAMES)))
    finally:
        C.call({"cmd": "scene.pause", "paused": False}, check=False)
        probe(C, "walk.end")
        C.call({"cmd": "delete", "key": k}, check=False)
        C.frames(5)
    ok = len(items) == 3 and hits == 0 and su.get("members", 0) > 0 and size1 == su.get("members")
    return rows, ok, "; ".join(lines) + "; the set's size %s -> %s" % (su.get("members"), size1)


def seeds_of(r):
    """The moment's seed count by the judge's own rule (73f; the probe's MSeeds), or {} when the moment has none (not v, the pass did not run)."""
    return r.get("seeds") or {}


def judge_walk(C, cid, rows, present_ok, present_txt):
    """The lead's ruling (16:1x) read by the 73f rule (the lead's 22:23 / 23:04; M's "For the integration"): the probe counts the seeds itself on the pass's
    grid (MosaicTest_Seeds.SeededPixels' rule: a block with a visible 3D member pixel, or whose visible surface-member pixels are at least SeedK of the surface
    members' own pixels there; a pixel under the character's blended layers at least Theta opaque is not visible). Per v moment: every seeded member pixel
    covered by the wide pass, else FAIL; uncovered px of the seeded pixels' 1.5-block dilation alone make the moment short (a WARN line to the lead); blocks > 0
    when the moment seeds (S > 0), blocks == 0 when it seeds nothing (S == 0: no seed, no block, by design); 0 mixed cells; markers 0 and the (a) control as
    before. The walk's (b) Present: at least one v moment seeds. The whole visible footprint's cover is printed (information: blocks below SeedK need none)."""
    n = cid[4:]
    for r in rows:                       # the moments' lines take an id the runner's summary regex does not list (V1p<n>m: 20 a walk)
        s = seeds_of(r)
        C.R.add("V1p%sm" % n, "INFO", "m%02d %s: kind %s, view %s, footprint %s px (most at half size %s), markers %s%s%s" % (
            r.get("i", -1), r.get("label"), r.get("kind"), r.get("view"), r.get("footprint"), r.get("most"), r.get("markers"),
            ", control %s; (b) ran %s, seeds %s of %s blocks with a member px (%s by a 3D member, %s below k; member px %s, 3D %s, under layers >= theta %s), seeded px %s "
            "of which covered %s, their dilation %s px of which covered %s, %s blocks, %s mixed, changed %s; the whole visible footprint %s px of which covered %s, "
            "its dilation %s of which covered %s%s" % (
                r.get("control"), r.get("ran"), s.get("seeds"), s.get("memberBlocks"), s.get("seeds3D"), s.get("belowK"), s.get("visible"), s.get("visible3D"),
                s.get("hidden"), s.get("seededPx"), s.get("seededCovered"), s.get("seededDilated"), s.get("seededDilatedCovered"), r.get("blocks"), r.get("mixed"),
                r.get("changed"), r.get("visible"), r.get("fpCovered"), r.get("dilated"), r.get("dilatedChanged"),
                (" [%s]" % s["error"]) if s.get("error") else "") if r.get("kind") == "v" else "", (" (%s)" % r["why"]) if r.get("why") else ""))
    judged = [r for r in rows if r.get("kind") in ("v", "c", "m")]
    v = [r for r in judged if r["kind"] == "v"]
    kinds = {x: sum(1 for r in judged if r["kind"] == x) for x in ("v", "c", "m")}
    markers = sum(r.get("markers") or 0 for r in judged)
    no_ctrl = sum(1 for r in v if not r.get("control"))
    no_seeds = [r for r in v if r.get("ran") and (seeds_of(r).get("error") or seeds_of(r).get("seeds") is None)]
    fp_bad = [r for r in v if r.get("ran") and r not in no_seeds and (seeds_of(r).get("seededCovered") or 0) < (seeds_of(r).get("seededPx") or 0)]
    short = [r for r in v if r.get("ran") and r not in no_seeds and r not in fp_bad
             and (seeds_of(r).get("seededDilatedCovered") or 0) < (seeds_of(r).get("seededDilated") or 0)]
    seeding = [r for r in v if (seeds_of(r).get("seeds") or 0) > 0]
    blocks_bad = [r for r in v if r.get("ran") and r not in no_seeds and (((seeds_of(r).get("seeds") or 0) > 0) != ((r.get("blocks") or 0) > 0))]
    not_judged = [r for r in rows if r.get("kind") not in ("v", "c", "m")]
    b_ok = all(r.get("ran") for r in v) and not no_seeds and not blocks_bad and sum(r.get("mixed", 0) for r in v) == 0 and len(seeding) > 0
    a_ok = len(rows) == OV_MOMENTS and len(judged) >= OV_JUDGED and len(v) >= OV_VISIBLE and markers == 0 and no_ctrl == 0 and not fp_bad
    if short:
        C.R.add(cid + "S", "WARN", "walk %s: %d moment(s) whose seeded pixels' dilation the wide pass leaves partly uncovered (the margin only; every seeded px covered, "
                "markers 0): %s - to the lead at once with this run and the moment" % (n, len(short), "; ".join(
                    "m%02d %s: seeded px %s all covered, dilated %s px of which covered %s (%s uncovered)" % (
                        r.get("i", -1), r.get("label"), seeds_of(r).get("seededPx"), seeds_of(r).get("seededDilated"), seeds_of(r).get("seededDilatedCovered"),
                        (seeds_of(r).get("seededDilated") or 0) - (seeds_of(r).get("seededDilatedCovered") or 0))
                    for r in short)))
    C.R.add(cid, "PASS" if a_ok and b_ok and present_ok else "FAIL",
            "walk %s in the player (%d moments, images in memory): judged %d (%d v + %d c + %d m; bars %d judged, %d v), marker pixels %d, v moments without the control %d (least %s px); "
            "(b) by the judge's own seeds (theta %s, k %s): the wide pass ran in %d of %d v moments, %d of them seed (seeds %s), every seeded px covered in %d of the ran "
            "(FAIL otherwise: %s), the seeded px' dilation fully covered in %d (short: %d), blocks against seeds wrong in %d (%s), no seed count in %d, %d mixed cells, "
            "blocks %s; not judged %d%s; Present: %s (%s)"
            % (n, len(rows), len(judged), kinds["v"], kinds["c"], kinds["m"], OV_JUDGED, OV_VISIBLE, markers, no_ctrl, min([r.get("control") or 0 for r in v] or [0]),
               next((seeds_of(r).get("theta") for r in v if seeds_of(r)), None), next((seeds_of(r).get("k") for r in v if seeds_of(r)), None),
               sum(1 for r in v if r.get("ran")), len(v), len(seeding), sorted(set(seeds_of(r).get("seeds") or 0 for r in v)),
               sum(1 for r in v if r.get("ran")) - len(fp_bad) - len(no_seeds),
               ", ".join("m%02d %s/%s" % (r.get("i", -1), seeds_of(r).get("seededCovered"), seeds_of(r).get("seededPx")) for r in fp_bad) or "none",
               sum(1 for r in v if r.get("ran")) - len(fp_bad) - len(no_seeds) - len(short), len(short), len(blocks_bad),
               ", ".join("m%02d S %s blocks %s" % (r.get("i", -1), seeds_of(r).get("seeds"), r.get("blocks")) for r in blocks_bad) or "none", len(no_seeds),
               sum(r.get("mixed", 0) for r in v), sorted(set(r.get("blocks", 0) for r in v)), len(not_judged),
               (" (%s)" % "; ".join("m%02d %s %s" % (r.get("i", -1), r.get("label"), r.get("why")) for r in not_judged)) if not_judged else "", present_ok, present_txt))


def ov_locate(C):
    """OV1pL (the lead's ruling 16:1x, report-only): walk 1's masked sub-walk (the masked pants slid to the mid-knees in 10 stages) in both variants; the moments
    after stages 3, 4 and 5 are captured as the walk does and then again with the masked pants' renderers (o_bot_*) hidden (not recorded, put back at once)."""
    for panel in (False, True):
        k, keys, _ = walk_char(C, True, list(range(3, 8)), [BOTTOM_PART], panel)
        try:
            part, r = keys[0]
            kn = probe(C, "knees", key=k, part=part, renderer=r)
            total = kn["total"]
            for st in range(1, 6):
                C.call({"cmd": "cloth.slide", "key": k, "part": part, "renderer": r, "by": total / 10.0}, timeout=600, check=False)
                if st < 3:
                    continue
                C.frames(2)
                m = probe(C, "walk.moment", label="masked stage %d" % st, hide="o_bot_")
                h = m.get("hide") or {}
                C.R.add("OV1pL", "INFO", "%s, masked stage %d: kind %s, view %s, footprint %s px, markers %s, control %s; first capture: visible footprint %s px of which covered %s, "
                        "dilated %s of which covered %s; uncovered: footprint %s px, margin %s px - of these drawn by the hidden %s: %s, distance to the footprint min / median / "
                        "max %s px; second capture (the pants hidden): ran %s, visible footprint %s px of which covered %s, dilated %s of which covered %s, the first capture's "
                        "dilated %s px covered %s" % (
                            "panel «Make cloth»" if panel else "plain cloth.use", st, m.get("kind"), m.get("view"), m.get("footprint"), m.get("markers"), m.get("control"),
                            m.get("visible"), m.get("fpCovered"), m.get("dilated"), m.get("dilatedChanged"), h.get("firstFootprintUncovered"), h.get("margin"), h.get("hidden"),
                            h.get("marginDrawnByHidden"), h.get("marginDist"), h.get("ran"), h.get("footprint"), h.get("fpCovered"), h.get("dilated"), h.get("dilatedChanged"),
                            h.get("firstDilated"), h.get("firstDilatedCovered")), moment=m)
        finally:
            probe(C, "walk.end")
            C.call({"cmd": "delete", "key": k}, check=False)
            C.frames(5)


def ov1p(C):
    for k in (C.key_a, C.key_b):
        if k:
            C.call({"cmd": "delete", "key": k}, check=False)
    C.key_a = C.key_b = None
    C.frames(5)
    # the lead's ruling (14:5x): w1 (the slides) and w2 (the take-offs) in both variants (p: the panel's «Make cloth»), w3-w5 plain only; seven walk lines
    walks = (("OV1p1", lambda c: ov_w1(c, False), "1 plain"), ("OV1p1p", lambda c: ov_w1(c, True), "1 panel"), ("OV1p2", lambda c: ov_w2(c, False), "2 plain"),
             ("OV1p2p", lambda c: ov_w2(c, True), "2 panel"), ("OV1p3", ov_w3, "3"), ("OV1p4", ov_w4, "4"), ("OV1p5", ov_w5, "5"))
    if "OV1PL" in C.a.only_walks:
        guard(C, "OV1pL", ov_locate)
    for cid, fn, name in walks:
        if C.a.only_walks and cid.upper() not in C.a.only_walks:
            continue
        try:
            rows, ok, txt = fn(C)
            judge_walk(C, cid, rows, ok, "walk %s: %s" % (name, txt))
        except Abort:
            raise
        except Exception as e:
            C.R.add(cid, "FAIL", "walk %s did not run: %s: %s" % (name, type(e).__name__, str(e)[:300]), traceback=traceback.format_exc(limit=6))
            C.alive()


def run_b(C):
    new_map(C, no=10)
    two(C)
    frames_off(C)
    C.frames(60)
    steps = (("OW2", ow2), ("OW5", ow5), ("OW9", ow9_8), ("OW4", ow4_6), ("OW10", ow10), ("OW7", ow7), ("OB7", lambda c: ob7(c, False)), ("OB7P", lambda c: ob7(c, True)),
             ("OV1P", ov1p))
    for cid, fn in steps:
        if C.a.want(cid) or C.a.want("B") or (cid == "OW9" and C.a.want("OW8")) or (cid == "OW4" and C.a.want("OW6")) or (cid == "OB7P" and C.a.want("OB7")) or (cid == "OV1P" and C.a.only_walks):
            guard(C, cid, fn)


# ---------------------------------------------------------------- session U and the rehearsal: the UI through ui.input

def female_path(C):
    with open(os.path.join(C.project, "Config", "settings.local.json"), encoding="utf-8-sig") as f:
        root = json.load(f).get("hs2Root")
    if not root:
        raise SetupError("Config/settings.local.json names no hs2Root (the targets' cards lie under its UserData)")
    return os.path.join(root, "UserData", C.targets["visual"]["female"].replace("/", os.sep))


def ui_add(C):
    """BR-Chan added as the character list adds her (ui.action add.female: StudioOps.AddChara with the app's defaults), built and standing still."""
    r = C.call({"cmd": "ui.action", "action": "add.female", "args": {"path": female_path(C)}}, timeout=300)
    k = r.get("result")
    if not k:
        raise RuntimeError("ui.action add.female: %s" % bad(r))
    if not wait_for(C, lambda: C.call({"cmd": "cloth.parts", "key": k}, check=False).get("ok"), 120):
        raise RuntimeError("BR-Chan not built")
    still(C, k)
    return k


def still(C, k, limit=15):
    return wait_for(C, lambda: state(C, k)["still"] >= 0.5, limit, 3)


def ui_in(C, events, frames=1):
    return C.call({"cmd": "ui.input", "events": events, "frames": frames}, timeout=300)


def pt(x, y, phase, mods=None, button=0):
    e = {"type": "pointer", "x": x, "y": y, "phase": phase, "button": button, "clicks": 1}
    if mods:
        e["mods"] = mods
    return e


def key_ev(key, mods=None):
    e = {"type": "key", "key": key}
    if mods:
        e["mods"] = mods
    return e


def panel_shown(C):
    p = probe(C, "ui.panel")
    if not p.get("visible"):
        C.call({"cmd": "ui.panel", "panel": "drape", "op": "show"}, check=False)
        C.frames(3)
        p = probe(C, "ui.panel")
    return p


def element(C, name, child=""):
    panel_shown(C)
    probe(C, "ui.el", name=name, child=child, reveal=True)
    C.frames(3)
    return probe(C, "ui.el", name=name, child=child, reveal=False)


def press(C, name, child=""):
    """A click on a Drape panel element by name (revealed first, the panel shown), through ui.input at its centre; the recorder's clock just before it."""
    e = element(C, name, child)
    if not e.get("found") or not e.get("visible"):
        raise RuntimeError("the element %s%s is not shown: %s" % (name, ("/" + child) if child else "", bad(e)))
    t0, _ = now(C)
    ui_in(C, [pt(e["x"], e["y"], "click")])
    return t0, e


def garment_row(C, part, renderer):
    """The panel's garment row of a renderer (matched by the renderer's name: the panel's part keys may be written another way than cloth.parts')."""
    names = panel_shown(C).get("garments") or []
    hits = [i for i, x in enumerate(names) if x.split(" ", 1)[-1] == renderer]
    if not hits:
        raise RuntimeError("the panel does not list %s %s (it lists %s)" % (part, renderer, names))
    return hits[0]


def make_cloth(C, k, part, renderer):
    """«Make cloth» through the panel: its garment row, then drape-make; the flaps' removal ended, the field ready, she standing still."""
    press(C, "drape-garment-%d" % garment_row(C, part, renderer))
    C.frames(3)
    t0, _ = press(C, "drape-make")
    ok = wait_for(C, lambda: garment(C, k, part, renderer).get("built") is True, 30, 2)
    ready = wait_for(C, lambda: (lambda s, p: s["field"] == "ready" and s["busy"] == "None" and p.get("makeDone") is not False)(state(C, k), probe(C, "ui.panel")), 120, 5)
    still(C, k)
    return ok and ready, t0


def ow3(C):
    k = ui_add(C)
    probe(C, "ui.setup", key=k)
    C.frames(10)
    made, _ = make_cloth(C, k, TOP_PART, TOP_RENDERER)
    if not made:
        raise RuntimeError("«Make cloth» on her top did not end")
    e = element(C, "drape-opening-0-out")
    rec_on(C, k, TOP_PART, TOP_RENDERER)
    try:
        ui_in(C, [pt(e["x"], e["y"], "click")])
        wait_for(C, lambda: (lambda s: s["top"] == "Slide" and s["busy"] == "None")(state(C, k)), 15, 3)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    slide = [x for x in rows if (x.get("sess") or {}).get("mode") == "slide" and not x["sess"]["relaxing"]]
    relax = [x for x in rows if (x.get("sess") or {}).get("mode") == "slide" and x["sess"]["relaxing"]]
    m = med([x["late"] for x in slide])
    moved = max([x.get("moved") or 0.0 for x in rows] or [0.0])
    top = state(C, k)["top"]
    present = len(slide) >= 5 and moved >= 0.2 and top == "Slide"
    C.R.add("OW3", "FAIL" if not present else ("PASS" if m <= BAR["OW3"] else "WARN"),
            "a slide of BR-Chan's top through the panel ('%s' = drape-opening-0-out, the hem band's button out of the body; BR-Chan added by the UI's op, «Make cloth» through the "
            "panel): over its %d stage frames the LateUpdate phase median %.3f ms (p95 %.3f, max %.3f), the Update phase %.3f, the whole frame %.3f; the relax's %d frames LateUpdate "
            "median %.3f; the top moved %.3f; the newest entry «%s». Bar 22 ms (the lead's 17:02: a panel slide runs on the actions' 16 ms budget + one step)" % (e.get("text"), len(slide), m, pct([x["late"] for x in slide], 95), max([x["late"] for x in slide] or [0]),
                                                                                    med([x["upd"] for x in slide]), med([x["frame"] for x in slide]), len(relax),
                                                                                    med([x["late"] for x in relax]), moved, top))


def ow11(C):
    for what, part, bar in (("top", TOP_PART, BAR["OW11top"]), ("bottom", BOTTOM_PART, BAR["OW11bottom"])):
        new_map(C, no=10)
        frames_off(C)
        k = ui_add(C)
        probe(C, "ui.setup", key=k)
        C.frames(10)
        parts = [p for p in C.call({"cmd": "cloth.parts", "key": k})["parts"] if p.get("part") == part and p.get("renderer") and p.get("readable")]
        made = []
        for p in parts:                         # the part as the panel takes it off: every readable renderer of it made cloth (the lead's review addition (3))
            ok, _ = make_cloth(C, k, part, p["renderer"])
            made.append("%s %s" % (p["renderer"], ok))
        row = garment_row(C, part, parts[0]["renderer"])
        press(C, "drape-garment-%d" % row)
        C.frames(3)
        s0 = state(C, k)
        rec_on(C, k)
        try:
            t0, _ = press(C, "drape-takeoff")
            wait_for(C, lambda: (lambda s: not s["takingOff"] and s["busy"] == "None" and s["session"] is None)(state(C, k)), bar + 45, 3)
            tk = rec_take(C)
        finally:
            rec_off(C)
        rows, freq = tk["rows"], tk["frequency"]
        last = max([i for i, x in enumerate(rows) if x.get("takingOff") or (x.get("sess") or {}).get("stage")] or [-1])
        end = rows[last + 1] if 0 <= last < len(rows) - 1 else (rows[last] if last >= 0 else None)
        secs = ms_of(end["t"] - t0, freq) / 1000.0 if end else None
        s1 = state(C, k)
        kind = 0 if part == TOP_PART else 1
        lt = probe(C, "ui.lasttakeoff")
        present = end is not None and s1["top"] == "Take off" and (s1.get("clothes") or [0] * 8)[kind] == 2 and s1["undos"] == s0["undos"] + 1
        C.R.add("OW11" + ("" if what == "top" else "b"), "FAIL" if not present else ("PASS" if secs <= bar else "WARN"),
                "«Take off» of BR-Chan's %s part through the panel (made cloth: %s): from the click to the frame it ended %s s; the panel's take-off %s; the newest entry «%s», the slot %s, "
                "entries +%d, items %d -> %d. Bar %.0f s" % (what, ", ".join(made), "%.2f" % secs if secs is not None else "never", bad(lt), s1["top"],
                                                               (s1.get("clothes") or [None] * 8)[kind], s1["undos"] - s0["undos"], len(s0["items"]), len(s1["items"]), bar))


def ow12(C):
    """«Quick tear» through the panel (73f): her top made cloth by «Make cloth», one click on drape-quick-tear; the entry, the log, the drawn triangles within
    one second (the recorder's rows), the click's frame times (information), and undo."""
    new_map(C, no=10)
    frames_off(C)
    k = ui_add(C)
    probe(C, "ui.setup", key=k)
    C.frames(10)
    made, _ = make_cloth(C, k, TOP_PART, TOP_RENDERER)
    if not made:
        raise RuntimeError("«Make cloth» on her top did not end")
    press(C, "drape-garment-%d" % garment_row(C, TOP_PART, TOP_RENDERER))
    wait_for(C, lambda: (lambda e: e.get("found") and e.get("visible") and e.get("enabled"))(element(C, "drape-quick-tear")), 5, 3)
    g0, s0 = garment(C, k, TOP_PART, TOP_RENDERER), state(C, k)
    rec_on(C, k, TOP_PART, TOP_RENDERER)
    try:
        t0, e = press(C, "drape-quick-tear")
        wait_for(C, lambda: (lambda s: s["undos"] >= s0["undos"] + 1 and s["busy"] == "None" and s["session"] is None)(state(C, k)), 20, 3)
        tk = rec_take(C)
    finally:
        rec_off(C)
    rows, freq = tk["rows"], tk["frequency"]
    g1, s1 = garment(C, k, TOP_PART, TOP_RENDERER), state(C, k)
    tri0 = g0.get("copyTriangles")
    after = [x for x in rows if x["t"] >= t0]
    first = next((x for x in after if x.get("tris") is not None and x["tris"] != tri0), None)
    secs = ms_of(first["t"] - t0, freq) / 1000.0 if first else None
    entry = next((x for x in after if x.get("top") == "Quick tear" and (x.get("undos") or 0) >= s0["undos"] + 1), None)
    span = [x for x in after if entry is None or x["t"] <= entry["t"]]
    ops = (g1.get("operations") or 0) - (g0.get("operations") or 0)
    present = s1["undos"] == s0["undos"] + 1 and s1["top"] == "Quick tear" and ops in (4, 5)
    frames = [x["frame"] for x in span]
    C.R.add("OW12", "FAIL" if not present or first is None else ("PASS" if secs <= 1.0 else "WARN"),
            "«Quick tear» on BR-Chan's top through the panel ('%s' = drape-quick-tear; added by the UI's op, «Make cloth» through the panel): entries +%d «%s», the log's "
            "operations %s -> %s (+%d; 3 slits and 1 or 2 holes), the drawn triangles %s -> %s first changed %s s after the click (bar 1 s), vertices %s -> %s; the click's "
            "%d frames to the entry: whole frame median %.3f ms, p95 %.3f, max %.3f, LateUpdate max %.3f (information, no bar)"
            % (e.get("text"), s1["undos"] - s0["undos"], s1["top"], g0.get("operations"), g1.get("operations"), ops, tri0, g1.get("copyTriangles"),
               "%.3f" % secs if secs is not None else "never", g0.get("copyVertices"), g1.get("copyVertices"), len(frames), med(frames), pct(frames, 95),
               max(frames or [0]), max([x["late"] for x in span] or [0])))
    # undo restores the drawn mesh
    undo(C, "Quick tear")
    idle(C, k, 30)
    C.frames(5)
    g2 = garment(C, k, TOP_PART, TOP_RENDERER)
    back = g2.get("copyVertices") == g0.get("copyVertices") and g2.get("operations") == g0.get("operations") and g2.get("copyTriangles") == tri0
    C.R.add("OW12u", "PASS" if back else "FAIL",
            "undo of «Quick tear»: vertices %s -> %s -> %s, triangles %s -> %s -> %s, operations %s -> %s -> %s"
            % (g0.get("copyVertices"), g1.get("copyVertices"), g2.get("copyVertices"), tri0, g1.get("copyTriangles"), g2.get("copyTriangles"),
               g0.get("operations"), g1.get("operations"), g2.get("operations")))


def run_u(C):
    new_map(C, no=10)
    frames_off(C)
    C.frames(60)
    for cid, fn in (("OW3", ow3), ("OW11", ow11), ("OW12", ow12)):
        if C.a.want(cid) or C.a.want("U"):
            guard(C, cid, fn)


# ---------------------------------------------------------------- S: OS5, both orders

def os5_scene(C):
    k = or_scene(C)
    use(C, k, TOP_PART, TOP_RENDERER)
    return k


TEAR_LOG_FILE = "Assets/HS2Next/Runtime/Scene/Cloth/ClothTearLog.cs"     # 7.3's tear log (4558e813): a build whose tree has it re-writes section 6


def last_build_form(a):
    """OS5's form by the last build (the lead's ruling of 2026-11-13 06:2x): its build.json's commit; '7.3+' when that commit's tree has 7.3's tear log
    (TEAR_LOG_FILE, git cat-file in --project), else '7.2' (it keeps unknown sections verbatim). Unread or unknown: the 7.2 form, said so."""
    bj = os.path.join(os.path.dirname(os.path.abspath(a.baseline_exe)), "HS2Next_Data", "StreamingAssets", "build.json")
    try:
        with open(bj, encoding="utf-8-sig") as f:
            info = json.load(f)
    except (OSError, ValueError) as e:
        return "7.2", "the last build's build.json unread (%s): the strict 7.2 form" % type(e).__name__
    commit = str(info.get("commit") or "")
    if not commit:
        return "7.2", "the last build's build.json names no commit (version %s): the strict 7.2 form" % info.get("version")
    try:
        r = subprocess.run(["git", "-C", a.project, "cat-file", "-e", "%s:%s" % (commit, TEAR_LOG_FILE)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                           creationflags=CREATE_NO_WINDOW, timeout=60)
    except subprocess.TimeoutExpired:
        return "7.2", "the last build %s %s (build.json): git cat-file timed out after 60 s: the strict 7.2 form" % (info.get("version"), commit)
    has = r.returncode == 0
    return ("7.3+" if has else "7.2"), "the last build %s %s (build.json): its tree %s 7.3's tear log %s" % (
        info.get("version"), commit, "has" if has else "has not", TEAR_LOG_FILE.rsplit("/", 1)[-1])


def os5(a, R, deadline, session):
    """S1 this player tears her real top and grabs it, saves; S2 the last build opens it, drags the top (DK1's request), saves; S3 this player opens that."""
    box = {}
    shared = os.path.join(a.out, "os5")
    os.makedirs(shared, exist_ok=True)

    def s1(C):
        k = os5_scene(C)
        line = frontline(C, k, TOP_PART, TOP_RENDERER, (0.0, 0.5, 8))
        t = C.call({"cmd": "cloth.tear", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "points": line}, timeout=600)
        p = pick(C, k, TOP_PART, TOP_RENDERER, "handskin", atLeast=0.0)
        g = C.call({"cmd": "cloth.grab", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "at": p["at"], "to": {"key": k, "bone": HAND_R, "offset": p["skinOffset"]},
                    "radius": 0.2})
        C.frames(10)
        path = save_scene(C, "t73_undresscheck_os5_73")
        dst = os.path.join(shared, "os5_73.hs2nscene")
        shutil.copyfile(path, dst)
        d = drape_row(scene_drapes(dst), TOP_RENDERER)
        box["k"], box["s1"] = k, {"tear": t, "grab": g.get("grab"), "path": dst, "drape": d, "garment": garment(C, k, TOP_PART, TOP_RENDERER)}

    def s2(C):
        r = C.call({"cmd": "scene.load", "path": box["s1"]["path"]}, timeout=600)
        k = box["k"]
        C.frames(10)
        dr = C.call(drag_request(k), timeout=900)
        path = save_scene(C, "t73_undresscheck_os5_72")
        dst = os.path.join(shared, "os5_72.hs2nscene")
        shutil.copyfile(path, dst)
        box["s2"] = {"load": {x: r.get(x) for x in ("findings", "newerFormat", "missingRequiredExt", "built", "failed")}, "drag": dr, "path": dst,
                     "drape": drape_row(scene_drapes(dst), TOP_RENDERER)}

    def s3(C):
        r = C.call({"cmd": "scene.load", "path": box["s2"]["path"]}, timeout=600)
        k = box["k"]
        wait_for(C, lambda: garment(C, k, TOP_PART, TOP_RENDERER).get("built") is True, 60, 2)
        C.frames(5)
        g = garment(C, k, TOP_PART, TOP_RENDERER)
        tears = [x for x in C.call({"cmd": "cloth.tears", "key": k})["rows"] if x.get("renderer") == TOP_RENDERER]
        status = [x for x in C.call({"cmd": "cloth.status", "key": k})["rows"] if x.get("renderer") == TOP_RENDERER]
        grabs = [x for x in C.call({"cmd": "cloth.grabs", "key": k})["rows"] if x.get("renderer") == TOP_RENDERER]
        path = save_scene(C, "t73_undresscheck_os5_73b")
        dst = os.path.join(shared, "os5_73b.hs2nscene")
        shutil.copyfile(path, dst)
        box["s3"] = {"load": {x: r.get(x) for x in ("findings", "built", "failed")}, "garment": g, "tears": tears, "status": status, "grabs": grabs,
                     "drape": drape_row(scene_drapes(dst), TOP_RENDERER)}

    if not a.baseline_exe:
        R.add("OS5", "WARN", "not run: no last build (--baseline-exe)")
        return
    session("S1", a.port, "AP", lambda C: guard(C, "OS5s1", s1))
    if "s1" in box:
        session("S2", a.port, "A", lambda C: guard(C, "OS5s2", s2), exe=os.path.abspath(a.baseline_exe))
    if "s2" in box:
        session("S3", a.port, "AP", lambda C: guard(C, "OS5s3", s3))
    if "s3" not in box:
        R.add("OS5", "FAIL", "not judged: the sessions gave %s" % sorted(x for x in box if x.startswith("s")))
        return
    d1, d2, d3 = box["s1"]["drape"], box["s2"]["drape"], box["s3"]["drape"]
    s1sec, s2sec, s3sec = d1["sections"], d2["sections"], d3["sections"]
    # (the lead's ruling of 2026-11-13 06:2x, a test change after a result) the 7.2 form "sections 5 and 6 byte-equal to S1's" holds only for a last build that
    # keeps unknown sections verbatim (a player before 7.3's tear log); a 7.3 or later writer re-writes section 6's offsets after its drag, so with such a
    # last build the term is: section 5 byte-equal to S1's, section 6 of S2 equal to S3's re-save (and the replay without mismatch, below)
    form, why = last_build_form(a)
    if form == "7.2":
        kept = 5 in s1sec and 6 in s1sec and s2sec.get(5) == s1sec.get(5) and s2sec.get(6) == s1sec.get(6)
        kept_text = "the 7.2 form (%s): sections 5 and 6 byte-equal to S1's %s" % (why, kept)
    else:
        k5, k6 = s2sec.get(5) == s1sec.get(5), s2sec.get(6) is not None and s3sec.get(6) == s2sec.get(6)
        kept = 5 in s1sec and 6 in s1sec and k5 and k6
        kept_text = "the 7.3+ form (%s): section 5 byte-equal to S1's %s, section 6 of S2 equal to S3's re-save %s (S1's section 6 kept %s)" % (
            why, k5, k6, s2sec.get(6) == s1sec.get(6))
    n = d1["n"]
    changed = sum(1 for i in range(n) if s1sec[1][12 * i:12 * i + 12] != s2sec[1][12 * i:12 * i + 12]) if 1 in s1sec and 1 in s2sec else 0
    drag_moved = box["s2"]["drag"].get("moved") or 0.0
    g3 = box["s3"]["garment"]
    ops = box["s3"]["tears"][0].get("operations") if box["s3"]["tears"] else None
    findings = [f for x in box["s3"]["status"] for f in (x.get("findings") or [])] + list(g3.get("findings") or [])
    mismatch = [f for f in findings if "tearMismatch" in f]
    same_blob = g3.get("drape") == d2["name"] and d3["sha"] == d2["sha"]
    grab_ok = len(box["s3"]["grabs"]) >= 1
    ok = kept and changed > 0 and drag_moved >= 1.0 and ops == 1 and not mismatch and g3.get("torn") is True and same_blob and grab_ok
    R.add("OS5", "PASS" if ok else "FAIL",
          "a 7.3 file (S1: cloth.tear across BR-Chan's real top, %s splits, added %s; grab %s to her right hand; blob v%s sections %s, log %s) opened by the last build (S2: load findings "
          "%s), dragged by DK1's cloth.drag (moved %.3f; Present >= 1) and saved: %s, section 1 differs in %d of %d vertices; opened by this player "
          "(S3): cloth.tears operations %s, findings %s (tearMismatch %d), torn %s, the entry's drape %s = the 7.2 save's blob %s: %s, a re-save names %s (= %s); cloth.grabs %d row(s) %s. "
          "Compared: the blobs' bytes by section (Python), the drape by its blob name (its SHA-256)"
          % (box["s1"]["tear"].get("splits"), box["s1"]["tear"].get("added"), box["s1"]["grab"], d1["version"], sorted(s1sec), [(o["kind"], o["vertices"]) for o in (d1["log"] or {}).get("operations", [])],
             box["s2"]["load"].get("findings"), drag_moved, kept_text, changed, n, ops, findings, len(mismatch), g3.get("torn"), (g3.get("drape") or "")[-24:], d2["name"][-24:],
             g3.get("drape") == d2["name"], d3["sha"][:16], d3["sha"] == d2["sha"], len(box["s3"]["grabs"]), [(x.get("grab"), x.get("target")) for x in box["s3"]["grabs"]]),
          s1=box["s1"]["garment"], s2load=box["s2"]["load"], s3=box["s3"]["garment"])


# ---------------------------------------------------------------- the rehearsal: OP13 (spec 17.6 steps 1-5 through ui.input)

def trial_ref(C, k, path, guid, no):
    r = C.call({"cmd": "chara.edit.list", "key": k, "path": path, "limit": 10000}, check=False)
    if not r.get("ok"):
        return None
    want = "#%d" % no
    for row in r.get("rows") or []:
        rf = row.get("ref") or ""
        if rf.endswith(want) and rf[:-len(want)].lower() == guid.lower():
            return rf
    return None


class Step:
    """One measured press of the rehearsal: its id, what it should do, and what moved; FAIL when nothing changed, WARN when the change missed the one-second rule."""

    def __init__(self, C, sid, what):
        self.C, self.sid, self.what = C, sid, what

    def report(self, changed, in_time, numbers, **data):
        v = "FAIL" if not changed else ("PASS" if in_time else "WARN")
        self.C.R.add(self.sid, v, "%s: %s%s" % (self.what, numbers, "" if changed else " - NOTHING CHANGED: to the lead"), **data)
        return changed


def motion(C, rows, t0, freq, at_least=0.05):
    """The first recorder frame at or after t0 whose tracked garment moved at least at_least from where it was when armed: its seconds after t0, and the largest move."""
    first = next((x for x in rows if x["t"] >= t0 and (x.get("moved") or 0.0) >= at_least), None)
    most = max([x.get("moved") or 0.0 for x in rows] or [0.0])
    return (ms_of(first["t"] - t0, freq) / 1000.0 if first else None), most


def watched(C, k, part, renderer, act, done, cap):
    """The recorder armed on the garment, act() (returns the press's clock), frames until done() or cap seconds (at least 1 s), the rows taken."""
    rec_on(C, k, part, renderer)
    try:
        t0 = act()
        end = time.time() + cap
        one = time.time() + 1.0
        while time.time() < end and (time.time() < one or not done()):
            C.frames(3)
        tk = rec_take(C)
    finally:
        rec_off(C)
    return t0, tk["rows"], tk["frequency"]


def undo_key(C, k):
    s0 = state(C, k)
    ui_in(C, [key_ev("Z", ["ctrl"])], 3)
    C.frames(5)
    s1 = state(C, k)
    how = "ctrl+Z"
    if s1["undos"] == s0["undos"]:
        C.call({"cmd": "ui.action", "action": "edit.undo"})
        C.frames(5)
        s1, how = state(C, k), "edit.undo (ctrl+Z did nothing)"
    return s0, s1, how


def redo_key(C, k):
    s0 = state(C, k)
    ui_in(C, [key_ev("Y", ["ctrl"])], 3)
    C.frames(5)
    s1 = state(C, k)
    how = "ctrl+Y"
    if s1["redos"] == s0["redos"]:
        C.call({"cmd": "ui.action", "action": "edit.redo"})
        C.frames(5)
        s1, how = state(C, k), "edit.redo (ctrl+Y did nothing)"
    return s0, s1, how


def drag(C, a, b, n=30, mods=None):
    ev = [pt(a[0], a[1], "down")] + [pt(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n, "move") for i in range(1, n + 1)] + [pt(b[0], b[1], "up", mods)]
    ui_in(C, ev, 3)


def screen(C, *pts):
    flat = [v for p in pts for v in p]
    return [(p["x"], p["y"], p["inView"]) for p in probe(C, "ui.screen", points=flat)["points"]]


def spot(C, k, part, renderer, **how):
    s = probe(C, "ui.spot", key=k, part=part, renderer=renderer, **how)
    waits = 0
    while not s.get("found") and not s.get("tried") and waits < 6:
        # F8 (dry10): no candidate point lay on the view's element (all 403 covered for a while after the scene's load): wait 30 frames and look again
        C.frames(30)
        waits += 1
        s = probe(C, "ui.spot", key=k, part=part, renderer=renderer, **how)
    if waits:
        s["waits"] = waits
    if not s.get("found") and "near" in how:
        # dry run dry4's F4: no point near the picked particle met the garment on the screen (the skirt slid down in step 1): any point of the garment, nearest
        # the view's centre, that the view's pick meets; the first answer is printed with it
        s2 = probe(C, "ui.spot", key=k, part=part, renderer=renderer)
        s2["nearFirst"] = {x: s.get(x) for x in ("tried", "candidates", "hits")}
        s = s2
    if not s.get("found"):
        raise RuntimeError("no view point on %s %s (%s)" % (part, renderer, bad(s)))
    return s


def tool_size(C, text):
    """(7.3a, the lead's ruling of 2026-11-12, QI9) The tool's «Size» typed into its field as a user types it: a click on the field of the Drape panel's
    drape-size slider, Ctrl+A, Delete, the text, Return (the field is delayed: it takes the value on Return). The panel shows the radius x 10, so "2.5" is a
    radius of 0.25 (size 0.5). Returns the field's value before and after (ui.query of the field that lies inside the slider's bounds; None if unread)."""
    def value():
        sl = element(C, "drape-size")
        if not sl.get("found"):
            return None
        q = C.call({"cmd": "ui.query", "name": "field", "all": True}, check=False)
        for x in q.get("elements") or []:
            wb = x.get("worldBound") or []
            if len(wb) == 4 and abs(wb[0] + wb[2] / 2 - sl["x"]) <= sl["w"] / 2 and abs(wb[1] + wb[3] / 2 - sl["y"]) <= sl["h"] / 2:
                return x.get("value")
        return None
    f = element(C, "drape-size", "field")
    if not f.get("found") or not f.get("visible"):
        raise RuntimeError("the tool's size field is not shown: %s" % bad(f))
    v0 = value()
    ui_in(C, [pt(f["x"], f["y"], "down"), pt(f["x"], f["y"], "up")], 2)
    ui_in(C, [key_ev("A", ["ctrl"]), key_ev("Delete"), {"type": "text", "text": text}, key_ev("Return")], 3)
    return v0, value()


def tool_mode(C, mode):
    t = probe(C, "ui.tool")
    if (t.get("mode") if t.get("running") else "off") == mode:
        return
    press(C, "drape-mode-" + mode)
    C.frames(3)


def rehearsal(C):
    C.call({"cmd": "scene.new"})
    C.frames(30)
    k = ui_add(C)
    worn, missing = 0, []
    for path, guid, no, what in TRIAL:
        ref = trial_ref(C, k, path, guid, no)
        if ref is None:
            missing.append("%s (%s#%d)" % (what, guid, no))
            continue
        r = C.call({"cmd": "chara.edit.item", "key": k, "path": path, "ref": ref}, timeout=300, check=False)
        worn += 1 if r.get("ok") else 0
    if missing:
        C.R.add("OP13dev", "WARN", "development input absent: %s is not in the catalogue; not worn" % "; ".join(missing))
    C.frames(10)
    still(C, k)
    parts = C.call({"cmd": "cloth.parts", "key": k})["parts"]
    skirt = max([p for p in parts if p.get("part") == BOTTOM_PART and p.get("readable")], key=lambda p: p.get("vertices") or 0)["renderer"]
    tops = [p for p in parts if p.get("part") == TOP_PART and p.get("readable")]
    top = next((p["renderer"] for p in tops if p["renderer"].endswith("_a")), None) or max(tops, key=lambda p: p.get("vertices") or 0)["renderer"]
    C.R.add("OP13set", "PASS", "BR-Chan added by the UI's op with the defaults, %d of %d trial items worn; the skirt %s, the top %s (the active one: the opened front _b is drawn in "
            "the half state only)" % (worn, len(TRIAL), skirt, top))
    probe(C, "ui.setup", key=k)
    C.frames(10)
    ui_state = C.call({"cmd": "ui.state"})
    drape_shown = any(p.get("id") == "drape" and p.get("visible") for p in ui_state.get("panels") or [])
    Step(C, "OP13_1v", "View → Drape: the Drape panel shown (ui.state)").report(drape_shown, True, "panels %s" % [p.get("id") for p in ui_state.get("panels") or [] if p.get("visible")])
    # ---- step 1: the skirt
    press(C, "drape-garment-%d" % garment_row(C, BOTTOM_PART, skirt))
    C.frames(3)
    t0, _ = press(C, "drape-make")
    t_built = None
    end = time.time() + 30
    while time.time() < end:
        if garment(C, k, BOTTOM_PART, skirt).get("built"):
            t_built = (now(C)[0] - t0) / float(now(C)[1])
            break
        C.frames(2)
    made = wait_for(C, lambda: (lambda s, p: s["field"] == "ready" and s["busy"] == "None" and p.get("makeDone") is not False)(state(C, k), probe(C, "ui.panel")), 120, 5)
    still(C, k)
    Step(C, "OP13_1a", "«Make cloth» on the skirt: the cloth instance").report(t_built is not None, t_built is not None and t_built <= 1.0,
                                                                            "the instance after %s s, the flaps' removal and the field ready %s" % ("%.2f" % t_built if t_built is not None else "never", made))
    e = element(C, "drape-opening-0-out")
    downs = []
    for i in range(3):
        s0 = state(C, k)
        t0, rows, freq = watched(C, k, BOTTOM_PART, skirt, lambda: press(C, "drape-opening-0-out")[0],
                                 lambda: (lambda s: s["top"] == "Slide" and s["busy"] == "None")(state(C, k)), 10)
        tm, most = motion(C, rows, t0, freq)
        s1 = state(C, k)
        downs.append((tm, most, s1["undos"] - s0["undos"], s1["top"]))
    Step(C, "OP13_1b", "«%s» of the skirt's waist three times (spec 17.6's «Off 5 cm»): the skirt slides down" % e.get("text")).report(
        all(d[1] >= 0.05 and d[2] == 1 for d in downs), all(d[0] is not None and d[0] <= 1.0 for d in downs),
        "; ".join("press %d: first motion >= 0.05 at %s s, moved %.3f, entries +%d «%s»" % (i + 1, "%.3f" % d[0] if d[0] is not None else "never", d[1], d[2], d[3]) for i, d in enumerate(downs)))
    # «Slide» mode: a drag of the skirt along the legs from a point near its band
    tool_mode(C, "slide")
    ops = C.call({"cmd": "cloth.openings", "key": k, "part": BOTTOM_PART, "renderer": skirt})["openings"]
    band = next((o for o in ops if o.get("kind") == "band"), ops[0])
    sp = spot(C, k, BOTTOM_PART, skirt, ring=True, within=0.3)
    goal = [sp["world"][i] + band["axis"][i] * 1.0 for i in range(3)]
    (gx, gy, _), = screen(C, goal)
    s0 = state(C, k)
    t0, rows, freq = watched(C, k, BOTTOM_PART, skirt, lambda: (now(C)[0], drag(C, (sp["x"], sp["y"]), (gx, gy), 40))[0],
                             lambda: (lambda s: s["busy"] == "None" and s["session"] is None)(state(C, k)), 15)
    tm, most = motion(C, rows, t0, freq)
    s1 = state(C, k)
    Step(C, "OP13_1c", "«Slide» mode: a drag of the skirt along the legs (from a view point near its band, 1 unit along the band's axis on the screen)").report(
        most >= 0.05 and s1["undos"] > s0["undos"], tm is not None and tm <= 1.0, "first motion at %s s, moved %.3f, entries +%d «%s»" % (
            "%.3f" % tm if tm is not None else "never", most, s1["undos"] - s0["undos"], s1["top"]))
    tool_mode(C, "off")
    # undo and redo, then save and load: the skirt comes back where it was
    d0 = garment(C, k, BOTTOM_PART, skirt)["drape"]
    u0, u1, uhow = undo_key(C, k)
    C.frames(5)
    du = garment(C, k, BOTTOM_PART, skirt)["drape"]
    r0, r1, rhow = redo_key(C, k)
    C.frames(5)
    dr = garment(C, k, BOTTOM_PART, skirt)["drape"]
    path = save_scene(C, "t73_rehearsal_step1")
    C.call({"cmd": "scene.load", "path": path}, timeout=600)
    wait_for(C, lambda: garment(C, k, BOTTOM_PART, skirt).get("built") is True, 60, 3)
    dl = garment(C, k, BOTTOM_PART, skirt)["drape"]
    Step(C, "OP13_1d", "undo and redo (keys), save and load: the skirt comes back where it was").report(
        du != d0 and dr == d0 and dl == d0, True, "undo by %s: the drape changed %s; redo by %s: back %s; save and load (scene.save / scene.load): the same drape %s" % (
            uhow, du != d0, rhow, dr == d0, dl == d0))
    probe(C, "ui.setup", key=k)
    C.frames(10)
    # ---- step 2: the top taken off and put back on
    made2, _ = make_cloth(C, k, TOP_PART, top)
    press(C, "drape-garment-%d" % garment_row(C, TOP_PART, top))
    C.frames(3)
    s0 = state(C, k)
    rec_on(C, k, TOP_PART, top)
    try:
        t0, _ = press(C, "drape-takeoff")
        line, cancel = False, False
        one = time.time() + 1.0
        while time.time() < one:
            p = probe(C, "ui.panel")
            line = line or (p.get("status") or "").startswith("Taking off")
            cancel = cancel or bool(probe(C, "ui.el", name="drape-takeoff-cancel").get("visible"))
            C.frames(2)
        wait_for(C, lambda: (lambda s: not s["takingOff"] and s["busy"] == "None")(state(C, k)), 60, 5)
        tk = rec_take(C)
    finally:
        rec_off(C)
    tm, most = motion(C, tk["rows"], t0, tk["frequency"], 0.2)
    last = max([x["t"] for x in tk["rows"] if x.get("takingOff")] or [t0])
    secs = (last - t0) / float(tk["frequency"])
    s1 = state(C, k)
    new_items = [x for x in s1["items"] if x not in s0["items"]]
    Step(C, "OP13_2a", "«Make cloth» on the top, then «Take off»: it leaves over the head, falls, lies as an item, the slot off").report(
        most >= 0.2 and s1["top"] == "Take off" and (s1.get("clothes") or [0])[0] == 2 and len(new_items) == 1, tm is not None and tm <= 1.0 and line and cancel and secs <= BAR["OW11top"],
        "made %s; the first motion >= 0.2 at %s s, «Taking off… n %%» %s and «Cancel» shown %s within 1 s; ended after %.2f s; entry «%s», the slot %s, items +%s" % (
            made2, "%.3f" % tm if tm is not None else "never", line, cancel, secs, s1["top"], (s1.get("clothes") or [None])[0], new_items))
    u0, u1, uhow = undo_key(C, k)
    C.frames(5)
    Step(C, "OP13_2b", "undo once: the top on her again, the item gone").report(
        (u1.get("clothes") or [2])[0] == 0 and len(u1["items"]) == len(s0["items"]), True, "by %s: the slot %s, items %d -> %d" % (uhow, (u1.get("clothes") or [None])[0], len(s1["items"]),
                                                                                                                               len(u1["items"])))
    r0, r1, rhow = redo_key(C, k)
    C.frames(5)
    Step(C, "OP13_2c", "redo: the top off again, the item back").report((r1.get("clothes") or [0])[0] == 2 and len(r1["items"]) == len(s1["items"]), True,
                                                                         "by %s: the slot %s, items %d" % (rhow, (r1.get("clothes") or [None])[0], len(r1["items"])))
    s0 = state(C, k)
    press(C, "drape-putbackon")
    C.frames(3)
    s1 = state(C, k)
    Step(C, "OP13_2d", "«Put back on»: the top on her again at the next frames").report((s1.get("clothes") or [2])[0] == 0, True, "the slot %s, entry «%s» (+%d)" % (
        (s1.get("clothes") or [None])[0], s1["top"], s1["undos"] - s0["undos"]))
    still(C, k)
    idle(C, k)
    # ---- step 3: «Tears when pulled», a hard pull with «Drag»; save and load
    t0, _ = press(C, "drape-tearable", "toggle")
    armed = False
    end = time.time() + 0.5
    while time.time() < end and not armed:
        armed = "Pull it hard" in (probe(C, "ui.panel").get("status") or "")
        C.frames(1)
    p = probe(C, "ui.panel")
    Step(C, "OP13_3a", "«Tears when pulled» on for the top: the line names the limit at once").report(p.get("tearable") is True, armed, "line '%s' within 0.5 s %s; tearable %s, limit %s"
                                                                                                    % (p.get("status"), armed, p.get("tearable"), p.get("tearLimit")))
    tool_mode(C, "drag")
    fr = pick(C, k, TOP_PART, top, "front")
    sp = spot(C, k, TOP_PART, top, near=fr["at"], within=0.4)
    g0 = garment(C, k, TOP_PART, top)
    s0 = state(C, k)

    def pull():
        t = now(C)[0]
        ui_in(C, [pt(sp["x"], sp["y"], "down")], 2)
        ui_in(C, [{"type": "wheel", "x": sp["x"], "y": sp["y"], "delta": WHEEL_PER_UNIT * C.a.pull, "mods": ["shift"]}], 2)
        wend = time.time() + 1.0
        while time.time() < wend:
            C.frames(5)
        ui_in(C, [pt(sp["x"], sp["y"], "up")], 2)
        return t
    t0, rows, freq = watched(C, k, TOP_PART, top, pull, lambda: (lambda s: s["busy"] == "None" and s["session"] is None)(state(C, k)), 15)
    tm, most = motion(C, rows, t0, freq)
    g1 = garment(C, k, TOP_PART, top)
    s1 = state(C, k)
    tl = probe(C, "ui.tool").get("last") or {}
    Step(C, "OP13_3b", "«Drag» mode: a hard pull of the top's front (%.1f units toward the camera; the trial top tears first at 1.5, the lead's 12:35): it tears" % C.a.pull).report(
        (g1.get("operations") or 0) > (g0.get("operations") or 0) or (tl.get("splits") or 0) > 0, tm is not None and tm <= 1.0,
        "the first motion at %s s, moved %.3f; splits %s, operations %s -> %s, entry «%s» (+%d)" % ("%.3f" % tm if tm is not None else "never", most, tl.get("splits"),
                                                                                                  g0.get("operations"), g1.get("operations"), s1["top"], s1["undos"] - s0["undos"]))
    tool_mode(C, "off")
    path = save_scene(C, "t73_rehearsal_step3")
    C.call({"cmd": "scene.load", "path": path}, timeout=600)
    wait_for(C, lambda: garment(C, k, TOP_PART, top).get("built") is True, 60, 3)
    g2 = garment(C, k, TOP_PART, top)
    Step(C, "OP13_3c", "save and load: the tear is there").report(g2.get("torn") is True and g2.get("operations") == g1.get("operations"), True,
                                                                 "torn %s, operations %s, findings %s" % (g2.get("torn"), g2.get("operations"), g2.get("findings")))
    probe(C, "ui.setup", key=k)
    C.frames(10)
    still(C, k)
    # ---- step 4: «Tear» across the skirt, «Cut» across the top and a hole on its back, mending
    press(C, "drape-garment-%d" % garment_row(C, BOTTOM_PART, skirt))
    C.frames(3)
    tool_mode(C, "tear")
    probe(C, "ui.view", key=k, bone="cf_J_Hips", yaw=180.0, dist=14.0)   # the skirt slid down in step 1: the view on her hips (dry run dry2's F3)
    C.frames(30)                                    # F9 (dry10, dry12): a view move the selection started may still run: set the view again after it
    probe(C, "ui.view", key=k, bone="cf_J_Hips", yaw=180.0, dist=14.0)
    C.frames(3)
    fs = pick(C, k, BOTTOM_PART, skirt, "front")
    sp = spot(C, k, BOTTOM_PART, skirt, near=fs["at"], within=0.4)
    g0, s0 = garment(C, k, BOTTOM_PART, skirt), state(C, k)
    t0, rows, freq = watched(C, k, BOTTOM_PART, skirt, lambda: (now(C)[0], drag(C, (sp["x"], sp["y"]), (sp["x"] + 120, sp["y"]), 30))[0],   # F5: the press on the found point
                             lambda: (lambda s: s["busy"] == "None" and s["session"] is None)(state(C, k)), 15)
    g1, s1 = garment(C, k, BOTTOM_PART, skirt), state(C, k)
    tm, most = motion(C, rows, t0, freq)
    # F6 (dry run dry7): a tear's visible change is the slit, i.e. the frame whose instance shows one more operation, not a translation of the garment
    ops0 = next((x.get("ops") for x in rows if x.get("ops") is not None), None)
    slit = next((x for x in rows if x["t"] >= t0 and x.get("ops") is not None and ops0 is not None and x["ops"] > ops0), None)
    ts = ms_of(slit["t"] - t0, freq) / 1000.0 if slit else None
    Step(C, "OP13_4a", "«Tear» mode: a stroke across the skirt's front: a slit opens").report(
        (g1.get("operations") or 0) > (g0.get("operations") or 0), ts is not None and ts <= 1.0 + 0.5,
        "operations %s -> %s, added %s, entry «%s» (+%d); the slit (one more operation on the instance) at %s s after the press (the stroke itself takes about half a "
        "second); the first motion of 0.05 at %s s, moved %.3f" % (
            g0.get("operations"), g1.get("operations"), g1.get("added"), s1["top"], s1["undos"] - s0["undos"], "%.3f" % ts if ts is not None else "never",
            "%.3f" % tm if tm is not None else "never", most))
    probe(C, "ui.setup", key=k)                                         # the view back on her chest for the top's cut (F3)
    C.frames(10)
    press(C, "drape-garment-%d" % garment_row(C, TOP_PART, top))
    C.frames(3)
    tool_mode(C, "cut")
    ft = pick(C, k, TOP_PART, top, "front")
    sp = spot(C, k, TOP_PART, top, near=ft["at"], within=0.4)
    g0, s0 = garment(C, k, TOP_PART, top), state(C, k)
    drag(C, (sp["x"], sp["y"]), (sp["x"] + 120, sp["y"]), 30)     # F5: the press on the found point (a press off the garment is a view click)
    idle(C, k, 30)
    g1, s1 = garment(C, k, TOP_PART, top), state(C, k)
    Step(C, "OP13_4b", "«Cut» mode: a line across the top: it is cut").report((g1.get("operations") or 0) > (g0.get("operations") or 0), True,
                                                                            "operations %s -> %s, entry «%s» (+%d)" % (g0.get("operations"), g1.get("operations"), s1["top"], s1["undos"] - s0["undos"]))
    idle(C, k, 30)                                  # F7 (dry9): nothing runs and she stands still before the next press (a press while busy is refused)
    still(C, k)
    # (7.3a, the lead's ruling of 2026-11-12, QI9: UndressTest.play OP8's form) a «Cut» click cuts a mesh hole only when half the size reaches 1.5 of the
    # garment's mean edges; the default size (the tool's radius 0.4, the panel's 4.0: a hole of radius 0.2) draws a small hole on a coarse garment.
    # (the lead's ruling of 2026-11-13 06:3x, a route; no bar or judge change) the size comes from the garment clicked: the click's hole radius is
    # HoleShare 0.5 x the tool's radius (DrapeTool), the panel shows the tool's radius x 10, and StudioOps.UndressCutClick cuts a mesh hole when that radius
    # >= UndressMeshHoleEdges (1.5) x the garment's source mean edge (StudioOps.UndressMeanEdge through the probe's garment reply); the smallest panel value
    # (one decimal, within the slider's 0.1-8.0) whose hole radius reaches 1.5 mean edges with a margin of 10 % is typed
    me = g1.get("meanEdge")
    edges = g1.get("meshHoleEdges") or 1.5
    if not isinstance(me, (int, float)) or me <= 0:
        raise RuntimeError("the top's mean edge was not read (the probe's garment reply: %s)" % {x: g1.get(x) for x in ("built", "meanEdge", "meshHoleEdges")})
    need_r = edges * me * 1.1
    panel = max(0.1, math.ceil(need_r * 20.0 * 10.0 - 1e-9) / 10.0)
    size_text = "%.1f" % min(panel, 8.0)
    holes0 = len(C.call({"cmd": "cloth.holes", "key": k, "part": TOP_PART, "renderer": top}, check=False).get("holes") or [])
    size_was, size_now = tool_size(C, size_text)
    C.frames(10)
    probe(C, "ui.view", key=k, yaw=0.0)            # the view from behind (a user turns the view to reach the back)
    C.frames(30)                                    # F9
    probe(C, "ui.view", key=k, yaw=0.0)
    C.frames(5)
    bk = pick(C, k, TOP_PART, top, "back")
    sp = spot(C, k, TOP_PART, top, near=bk["at"], within=0.4)
    g0, s0 = g1, s1
    ui_in(C, [pt(sp["x"], sp["y"], "down"), pt(sp["x"], sp["y"], "up")], 3)
    idle(C, k, 30)
    g1, s1 = garment(C, k, TOP_PART, top), state(C, k)
    holes1 = len(C.call({"cmd": "cloth.holes", "key": k, "part": TOP_PART, "renderer": top}, check=False).get("holes") or [])
    made = (g1.get("operations") or 0) > (g0.get("operations") or 0)
    Step(C, "OP13_4c", "«Cut» mode at the garment's mesh-hole size: a click on the top's back: a mesh hole").report(made and panel <= 8.0, True,
                                                                             "%s mean edge %.5f (source, StudioOps.UndressMeanEdge), the threshold %.1f x = %.5f, with 10 %% %.5f; the size "
                                                                             "typed %s (the hole's radius %.4f = 0.5 x %s / 10; the field %s -> %s; it read %s before: the tool's default "
                                                                             "radius 0.4 shows 4.0, no earlier step types a size); the click made: operations %s -> %s, small holes %d -> %d, "
                                                                             "entry «%s» (+%d)%s" % (
                                                                                 top, me, edges, edges * me, need_r, size_text, float(size_text) / 20.0, size_text, size_was,
                                                                                 size_now, size_was, g0.get("operations"), g1.get("operations"), holes0, holes1, s1["top"],
                                                                                 s1["undos"] - s0["undos"],
                                                                                 "" if made else (" - the slider's top 8.0 does not reach the threshold (%.1f wanted)" % panel if panel > 8.0
                                                                                                  else " - at a size that reaches the threshold the click made no mesh hole: the product (to the lead)")))
    tool_size(C, "%.1f" % size_was if isinstance(size_was, (int, float)) else "4.0")   # the size as it was (the tool's default 4.0 when unread)
    probe(C, "ui.view", key=k, yaw=180.0)
    C.frames(5)
    tool_mode(C, "off")
    g0 = garment(C, k, TOP_PART, top)
    press(C, "drape-mend-last")
    C.frames(2)
    g1, s1 = garment(C, k, TOP_PART, top), state(C, k)
    Step(C, "OP13_4d", "«Mend the last tear»: one operation fewer at the next frames").report((g1.get("operations") or 0) == (g0.get("operations") or 0) - 1, True,
                                                                                            "operations %s -> %s, entry «%s»" % (g0.get("operations"), g1.get("operations"), s1["top"]))
    press(C, "drape-mend-tears")
    C.frames(2)
    g2, s2 = garment(C, k, TOP_PART, top), state(C, k)
    Step(C, "OP13_4e", "«Mend all tears»: the top whole").report((g2.get("operations") or 0) == 0 and (g1.get("operations") or 0) > 0, True,
                                                                 "operations %s -> %s, torn %s, entry «%s»" % (g1.get("operations"), g2.get("operations"), g2.get("torn"), s2["top"]))
    # ---- step 5: «Grab» the top's hem to her right hand, an IK drag of the hand, the release from the list
    idle(C, k)
    idle(C, k, 30)                                  # F7 (dry9)
    still(C, k)
    C.frames(10)
    tool_mode(C, "grab")
    sp = spot(C, k, TOP_PART, top, ring=True, within=0.15)
    hand = probe(C, "bones", key=k, names=[HAND_R])[HAND_R]
    (hx, hy, _), = screen(C, hand)
    s0 = state(C, k)
    drag(C, (sp["x"], sp["y"]), (hx, hy), 6)
    idle(C, k, 30)
    C.frames(15)                                 # the section's line refreshes every 0.25 s
    s1 = state(C, k)
    line = probe(C, "ui.panel").get("status") or ""
    grabs = s1.get("grabs") or []
    Step(C, "OP13_5a", "«Grab» mode: the top's hem dragged and released on her right hand: held by her right hand").report(
        len(grabs) >= 1 and grabs[0].get("target") == "handR", "Held by" in line, "grabs %s, the line '%s', entry «%s» (+%d)" % (
            [(g.get("grab"), g.get("target"), g.get("reach")) for g in grabs], line, s1["top"], s1["undos"] - s0["undos"]))
    tool_mode(C, "off")
    C.call({"cmd": "ui.action", "action": "drape.panel"})        # the panel closed (its menu action), as a user closes it before posing
    C.frames(3)
    if probe(C, "ui.panel").get("shown"):                       # U's finding: the first press may only bring its region forward
        C.call({"cmd": "ui.action", "action": "drape.panel"})
        C.frames(3)
    C.call({"cmd": "ik.enable", "key": k, "on": True})
    C.call({"cmd": "select", "sub": k + "/ik/RightHand"})
    ui_in(C, [key_ev("W")], 3)
    probe(C, "ui.ikview")
    C.frames(5)
    gr = probe(C, "ui.ikgrip", key=k, units=1.0)
    if not gr.get("found"):
        Step(C, "OP13_5b", "an IK drag of her right hand: the hem follows").report(False, False, "the move gizmo's axis could not be gripped: %s" % bad(gr))
    else:
        hand0 = probe(C, "bones", key=k, names=[HAND_R])[HAND_R]
        s0 = state(C, k)

        def ikdrag():
            ui_in(C, [pt(gr["x"], gr["y"], "down"), pt(gr["x"] + gr["dx"] * 0.25, gr["y"] + gr["dy"] * 0.25, "move")], 1)
            ui_in(C, [pt(gr["x"] + gr["dx"] * f, gr["y"] + gr["dy"] * f, "move") for f in (0.5, 0.75, 1.0)] + [pt(gr["x"] + gr["dx"], gr["y"] + gr["dy"], "up")], 1)
            return now(C)[0]
        t0, rows, freq = watched(C, k, TOP_PART, top, ikdrag, lambda: (lambda s: s["top"] == "Grab follows" and s["busy"] == "None")(state(C, k)), 8)
        hand1 = probe(C, "bones", key=k, names=[HAND_R])[HAND_R]
        hm = sum((u - v) ** 2 for u, v in zip(hand0, hand1)) ** 0.5
        tm, most = motion(C, rows, t0, freq)
        s1 = state(C, k)
        reach = (s1.get("grabs") or [{}])[0].get("reach")
        Step(C, "OP13_5b", "her right hand moved by IK (its handle dragged 1 unit along the gizmo axis most perpendicular to the arm): the hem follows").report(
            hm >= 0.5 and most >= 0.05, tm is not None and tm <= 1.5 and reach is not None and reach <= 0.15,
            "the hand moved %.3f; the hem's first motion >= 0.05 at %s s after the release (bar 1.5), moved %.3f; reach %s (0.15 within 4 s); entry «%s» (+%d)" % (
                hm, "%.3f" % tm if tm is not None else "never", most, reach, s1["top"], s1["undos"] - s0["undos"]))
    C.call({"cmd": "ui.action", "action": "drape.panel"})
    C.frames(3)
    idle(C, k, 30)
    s0 = state(C, k)
    press(C, "drape-grab-0-release")
    C.frames(2)
    s1 = state(C, k)
    idle(C, k, 30)
    s2 = state(C, k)
    Step(C, "OP13_5c", "the grab released from the list: it leaves at once").report(len(s1.get("grabs") or []) < len(s0.get("grabs") or []) or len(s2.get("grabs") or []) == 0,
                                                                                   len(s1.get("grabs") or []) < len(s0.get("grabs") or []),
                                                                                   "grabs %d -> %d at the next frames -> %d; entry «%s»" % (len(s0.get("grabs") or []), len(s1.get("grabs") or []),
                                                                                                                                           len(s2.get("grabs") or []), s2["top"]))
    fails = [x["id"] for x in C.R.items if x["id"].startswith("OP13_") and x["verdict"] == "FAIL"]
    C.R.add("OP13", "FAIL" if fails else "PASS", "spec 17.6 steps 1-5 once through ui.input on the trial outfit: %d presses measured, nothing changed at %s" % (
        sum(1 for x in C.R.items if x["id"].startswith("OP13_")), fails or "none"))


def run_r(C):
    try:
        rehearsal(C)
    except Abort:
        raise
    except Exception as e:
        C.R.add("OP13", "FAIL", "the rehearsal stopped: %s: %s" % (type(e).__name__, str(e)[:300]), traceback=traceback.format_exc(limit=8))
        C.alive()


# ---------------------------------------------------------------- reports and main

def write_reports(a, R, exit_code, started):
    n_pass, n_fail, n_warn = R.count("PASS"), R.count("FAIL"), R.count("WARN")
    summary = "SUMMARY: %d PASS, %d FAIL" % (n_pass, n_fail)
    warns = [x["id"] for x in R.items if x["verdict"] == "WARN"]
    lines = [summary, "WARN: %d%s" % (n_warn, (" (" + ", ".join(warns) + ")") if warns else ""),
             "undress_player_check %s%s; exe %s; exit code %d; %.0f s" % ("(--rehearsal) " if a.rehearsal else "", started, a.exe, exit_code, time.perf_counter() - T0)]
    for x in R.items:
        lines.append("%-7s %-4s  %s" % (x["id"], x["verdict"], x["text"]))
    lines.append(summary)
    with open(os.path.join(a.out, "undress_player_report.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(a.out, "undress_player_check.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"started": started, "exe": a.exe, "rehearsal": a.rehearsal, "exitCode": exit_code, "summary": summary, "checks": R.items}, f, ensure_ascii=False, indent=1,
                  default=lambda o: o.hex() if isinstance(o, (bytes, bytearray)) else str(o))


def main(argv):
    for s in (sys.stdout, sys.stderr):
        try:
            s.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError):
            pass
    ap = argparse.ArgumentParser(description="Phase 7.3's player rows: UndressCheck.player (default) and UndressRehearsal.player (--rehearsal). See the module's text.")
    ap.add_argument("--exe", required=True)
    ap.add_argument("--project", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--rehearsal", action="store_true", help="OP13: spec 17.6 steps 1-5 through ui.input on the trial outfit (UndressRehearsal.player)")
    ap.add_argument("--port", type=int, default=17969)
    ap.add_argument("--editor-port", type=int, default=17966)
    ap.add_argument("--timeout-min", type=float, default=110)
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
    ap.add_argument("--pull", type=float, default=1.6, help="OP13 step 3: the pull in units (the trial top tears first at 1.5; the lead's 12:35)")
    a = ap.parse_args(argv)
    a.exe, a.project, a.out = os.path.abspath(a.exe), os.path.abspath(a.project), os.path.abspath(a.out)
    only = set(x.strip().upper() for x in a.only.split(",") if x.strip())
    a.want = lambda c: not only or c.upper() in only
    a.session_on = lambda letter, ids: not only or letter in only or bool(only & set(i.upper() for i in ids))
    a.only_walks = set(x for x in only if x.startswith("OV1P") and x != "OV1P")      # OV1P1, OV1P1P, ... pick walks; none named: every walk
    os.makedirs(a.out, exist_ok=True)
    started = utc_now()
    R = Results()
    deadline = time.time() + a.timeout_min * 60
    exit_code = 0
    live = []
    stop_gate = threading.Event()
    gated = [False]
    orr = {}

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
            elif kind != "E":       # the Editor's setup failing leaves OR2's JIT part unjudged (a FAIL line) but not the players' sessions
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

    def or_body(C):
        def f(c):
            res = or_session(c, orr["K1"]["stroke"] if c.letter != "K1" and "K1" in orr else None)
            orr[c.letter] = res
            if not c.editor:
                same = all(len(set(x["sha"] for x in res["runs"][w])) == 1 for w in ("slide", "tear"))
                R.add("OR2" + c.letter, "PASS" if same and or_present(res) else "FAIL", "session %s (cloth.status.burst %s): the same slide and tear twice in one process: %s; bones read %d"
                      % (c.letter, res["burst"], or_line(c, res), len(res["bones"])), runs=res["runs"])
            else:
                R.add("OR2E", "PASS" if or_present(res) else "FAIL", "session E (the Editor, cloth.status.burst %s; K1's stroke): %s; bones read %d" % (res["burst"], or_line(c, res),
                                                                                                                                               len(res["bones"])), runs=res["runs"])
        guard(C, "OR2" + C.letter, f)

    o_code = 0      # a failed frame session's exit code, applied at the end so the sessions after it still run
    try:
        gate_warning = game_processes()[1]
        if gate_warning:
            R.add("GATE", "WARN", gate_warning)
        games = running_games()
        if games:
            R.add("SETUP", "WARN", "the game gate: %s runs; no player row now" % ", ".join(games))
            exit_code = 3
        if a.rehearsal:
            if exit_code == 0:
                session("R", a.port, "R", run_r, timing=True)
        else:
            if a.session_on("K", ["OR2"]):
                for letter in ("K1", "K2", "K3"):
                    session(letter, a.port, "AP", or_body)
            if a.session_on("E", ["OR2"]) and not a.no_editor and "K1" in orr:
                session("E", a.editor_port, "E", or_body)
            judge_or(a, R, orr)
            old1 = []
            if exit_code == 0 and a.baseline_exe and a.session_on("O", ["OW1"]):
                wait_ram()
                load(R, "O1")
                old1, c = frames_of(a, R, os.path.abspath(a.baseline_exe), "1", a.port, deadline, live, gated)
                o_code = max(o_code, c)
            this = []
            if exit_code == 0 and a.session_on("O", ["OW1"]):
                wait_ram()
                load(R, "OF")
                this, c = frames_of(a, R, a.exe, "F", a.port, deadline, live, gated)
                o_code = max(o_code, c)
            if exit_code == 0 and (a.session_on("B", ["OW2", "OW4", "OW5", "OW6", "OW7", "OW8", "OW9", "OW10", "OB7", "OV1P"]) or bool(a.only_walks)):
                session("B", a.port, "B", run_b, timing=True)
            if exit_code == 0 and a.baseline_exe and a.session_on("O", ["OW1"]):
                wait_ram()
                load(R, "O2")
                old2, c = frames_of(a, R, os.path.abspath(a.baseline_exe), "2", a.port, deadline, live, gated)
                o_code = max(o_code, c)
                if this and old1 and old2:
                    before = statistics.median(old1 + old2)
                    d = statistics.median(this) - before
                    R.add("OW1", "PASS" if d <= BAR["OW1"] else "WARN", "no cloth, the frame: this player %.3f ms (%s), the last build %.3f ms (before %s, after %s): %+.3f ms. Bar +0.05 ms"
                          % (statistics.median(this), this, before, old1, old2, d))
                else:
                    R.add("OW1", "FAIL", "not judged: frames this %s, the last build before %s, after %s" % (this, old1, old2))
            elif exit_code == 0 and a.session_on("O", ["OW1"]):
                R.add("OW1", "WARN", "no last build (--baseline-exe): this player's frame with no cloth %s, not compared" % this)
            if exit_code == 0 and a.session_on("U", ["OW3", "OW11", "OW12"]):
                session("U", a.port, "U", run_u, timing=True)
            if exit_code == 0 and a.session_on("S", ["OS5"]):
                os5(a, R, deadline, session)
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
        log("SUMMARY: %d PASS, %d FAIL, %d WARN -> exit %d; report %s" % (R.count("PASS"), R.count("FAIL"), R.count("WARN"), exit_code, os.path.join(a.out, "undress_player_report.txt")))
    return exit_code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
