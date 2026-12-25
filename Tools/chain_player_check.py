"""
chain_player_check.py - hair, skirt and accessory chains in the built app player (Phase 7.4; the rows ChainCheck.player and, with --rehearsal,
ChainRehearsal.player).

Starts the app player itself, several times, and checks over real HTTP from outside the process, in real frames. For IR4 it also starts a headless Unity
Editor through Tools\\unity_batch.ps1 (BridgeServe: the app in play mode, Burst's JIT; 7.1's EK4 form); for IT1b and IS4 it starts the player before 7.4
(--baseline-exe, Builds\\AppPrev: the 69d52555 player with 7.1's minimal chain). Python 3.14, standard library only, plus dotnet for the test plugins
Tests\\ChainProbe (this row's) and Tests\\ClothProbe (7.1's, for IT1a's clothplayer.idle). It reuses the 7.1-7.3a player scripts' helpers by import.
Content: the clothed SFW visual targets of Tools\\targets.json and the chain-rich variant (spec 4.1: BR-Chan with the bottom illusion.hs2#4 and the back
hair «Straight2») on plain rows (dance_00, Idle_00, Chair_A), the look off where a test compares; images stay in the player's memory (the probe counts
pixels); the mosaic is never turned off; no image is opened, shown or written.

Usage (the run_tests.ps1 rows call these forms):
    python -I Tools\\chain_player_check.py --exe <HS2Next.exe> --project <root> --out <dir> [--port 18022] [--editor-port 18005] [--timeout-min 180]
                                           [--baseline-exe <Builds\\AppPrev\\HS2Next.exe>]                                         (ChainCheck.player)
    python -I Tools\\chain_player_check.py --rehearsal --exe <HS2Next.exe> --project <root> --out <dir> [--port 18023] [--timeout-min 60]
                                                                                                                                (ChainRehearsal.player)
    more options: --only <sessions or check ids> (sessions K, E, O, B, V, S; ids IT1 .. IT9, IR2, IR4, IR5, IS4, IV1P; a walk alone: IV1P1 .. IV1P5,
                  IV1P1P .. IV1P5P), --no-editor, --pairs 1 (IT1b: alternating sessions with the last build), --rounds 3, --measure-frames 400,
                  --steps 600 (IR2 / IR4), --walk-frames 10, --surface-frames 120, --gfx d3d11 | d3d12, --min-free-gb 8, --ram-wait-min 10,
                  --ready-timeout-min 12, --editor-ready-min 20, --quiet-cpu 15, --probe-dir <Tests\\ChainProbe> (default under --project)
    For T's 7 timed runs: --only B (or O) --rounds 7 --pairs 7, one row at a time on a quiet machine.
    -I ignores PYTHONUTF8, so the script sets its own stdout/stderr to UTF-8.

Sessions (one process at a time; players on --port, the Editor on --editor-port; "-batchmode" players have a graphics device, the Editor runs -nographics):
  K1-K3  -batchmode with the probe: IR2's scene (scene.new, paused at once; the chain-rich BR-Chan, look off, dance_00 at time 0 speed 1, every chain part
         under hair physics; bones.dump before; scene.step --steps; every part's hair.state as float bits, the chain bones by bones.dump and as written)
  E      a headless Editor (unity_batch -Method BridgeServe.Run -NoGraphics -NoQuit, no plugin): the same scene once, K1's chain bone names (IR4)
  O..    windowed 1920 x 1080, -noUi, Tests\\WetProbe's frames-only build, the frame cap off, illusion.hs2#10, BR-Chan and HERO107 44 units away, no chains:
         the frame (app.perf medians, 7.1's EW2 form): the last build and this one alternating, --pairs of this (Op1, Oc1, Op2, Oc2, ..., Op<pairs+1>)
  B      windowed 1920 x 1080, -noUi, Tests\\ChainProbe and Tests\\ClothProbe, the frame cap off: IT1a (illusion.hs2#10, both targets, no chains), then from
         scene.new each fixture alone (BR-Chan, HERO107, chain-rich) with every chain part under hair physics in dance_00: IT2 / IT3 / IT4, IT5, IT7, IT8;
         IT6 (a fresh BR-Chan and HERO107 per round, by real time); IT9 (BR-Chan and chain-rich in one scene); IR5 (chain-rich at 60 and 144 fps capture time)
  V      windowed 1920 x 1080 with the UI, the probe: IV1p, the five walks of 19.4 in real frames, each in both variants (hair.use by command; «New physics» of
         the State tab's «Hair physics» section through ui.input)
  S1-S3  IS4: S1 this player (-batchmode) writes a 7.4 file; S2 the last build (-batchmode) opens and saves it, opens and saves S's fixture
         Tests\\SaveFormat\\fixtures\\cloth\\scene_r6_chains.hs2nscene (a copy in the run's folder), and writes a 7.1-style hair.use file; S3 this player
         opens the last build's three files and the fixture and saves each
  R      (--rehearsal only, port 18023) windowed with the UI, the probe for reads only: spec 19.9 steps 1-8 once (CR<step><x>)
Checks (spec 19.2 / 19.5 with the lead's rulings; terms set before any result; a time over its bar is WARN (the lead decides); a time read while the other
processes' CPU over the minute before is at or above --quiet-cpu (15 %) is a WARN "under load, not judged"; every time line prints the free RAM and the load):
  IT1    no chains: IT1a (B) ClothPart.Apply + LateApply a frame through Tests\\ClothProbe's clothplayer.idle (7.1 EW1's form) <= 1 us (the heap's bytes
         are INFO since Phase 7.4a; IT1c, run only when --only names it, counts the calls' allocations in a development player: 0 over 100,000 calls with a
         live control - the row AllocCheck.devplayer); IT1b (O) the frame
         against the last build (EW2's form, frames_of) <= +0.05 ms (the median of this build's sessions minus the median of the last build's)
  IT2-4  BR-Chan / HERO107 / chain-rich, every chain part under hair physics, dance_00: stage 810 a frame (app.perf {motion}: stages "810", the median over
         --rounds of --measure-frames real frames) <= 0.50 / 0.30 / 2.3 ms (the lead's FINAL bars of 17:13); the particles, the frame median, the load beside;
         Present: particles > 0, every row active, the skinned body a field, stage 810 timed
  IT5    (b, h, r per fixture) the garments' skinning + hash a frame: the probe's private ChainSurfaces (the product's class on its own GarmentSurface; the
         product's surfaces are not touched) stepped in --surface-frames real frames with the frame's chains: median / p95 ms (measured, named; INFO)
  IT6    (b, h) the skinned field's bake (body + head) in the player, by real time: the probe's recorder at the frame's end from the first frame a bake runs to
         the first frame the body is a field with no bake running (hair.use's reply to that frame printed beside): <= 900 ms (median of --rounds fresh characters)
  IT7    (b, h, r) a skinned-field query: SkinnedField.Query (Burst) at the chains' particles, us a query warm and cold, one thread and parallel (measured; INFO)
  IT8    (b, h, r) memory: each skinned field with weights <= 24 MB (7.1 EW8's bar), the instances' bytes a particle printed (not a time)
  IT9    BR-Chan and chain-rich in one scene (5 units apart), every chain part of both, dance_00: stage 810 of the two and the frame, against ZQ6's share
         (0.5 ms a character at a p90 card of 51 particles, 1.0 ms at the p99 card of 130: 1.5 ms for the two): INFO within, WARN over; never FAIL
  IR2    K1-K3: when bones.dump before the steps agrees in the three, every part's particles (float bits) and the chain bones (bones.dump and as written) bit-equal;
         inputs that differ are a WARN naming the bones; Present: the tips moved > 0.05 from their first read
  IR4    E against K1: bit-equal when the inputs agree (EK4's rule), else WARN naming the bones; equal inputs and different bits are a FAIL to the lead
  IR5    chain-rich in dance_00 at 60 and 144 fps capture time (the probe sets Time.captureDeltaTime): the tips at the common scene times j / 12 s (j = 1..24) read
         by the probe's recorder at the frame's end; the largest and median difference reported (named, spec 4.7; INFO); Present: the tips moved > 0.05
  IV1p   the walks of 19.4, 20 moments each a --walk-frames apart in stepped frames after 60 frames of warm-up: IV1p1 the skirt in dance_00, IV1p2 the skirt in a
         wind of 100 units/s from her front and below (yaw 180, pitch 45) then gusts 1, IV1p3 Chair_A, IV1p4 «Straight2» in dance_00, IV1p5 switches mid-walk
         (compare on / off, a paint stroke, the wind on / off); her inner bottom and pantyhose off (kinds 3, 5) so the member can show under the skirt (7.3's
         OV / 7.3a's QV walks took kinds off the same way); each moment v / c / m by 7.3a's judge (7.3's judge_walk and 73f's seeds, the second clause of the
         lead's ruling of 2026-11-13 and its self-test IV1pJ); per walk >= 17 of 20 judged with >= 10 v, markers 0; the variant p switches the parts on
         through the State tab (U's chains-section-<p>-new; hair.status rows active checked). A failing walk is FAIL (T stops at the lead)
  IS4    IS4a S1 -> S2: the 7.4 file's chain entries (paint, neighbours, the values) and the scene's wind JSON-equal after the last build's save, and the last build
         runs its chain on them (hair.status rows active, particles > 0); IS4b S2's file read back by this player runs the new chain with S1's values, neighbours
         and wind and its save keeps S1's paint; IS4c S's fixture saved by the last build keeps every chain entry and the wind JSON-equal, and this player's read
         and save of it (and of the last build's save) keep them; IS4d a 7.1-style hair.use file written by the last build runs the new chain here (15.4);
         Present: the members in S1's file
  CR<s><x> (--rehearsal) spec 19.9 steps 1-8 through ui.input / ui.query / ui.state; each press's visible change within about 1 s; a step whose effect is
         not visible within about 1 s is a FAIL line (to the lead); step 4 writes the values per kind; step 7 moves her by transform.pos (no gizmo route is
         driven: said in its line); step 8 drapes the top through the Drape panel
  LOAD<s> the free RAM and the CPU load over the minute before, at the start of every timing session
Outputs:
  <out>\\chain_player_report.txt  first and last line "SUMMARY: N PASS, M FAIL", second line "WARN: K (ids)", then one line per check
  <out>\\chain_player_check.json  details of every check
  <out>\\<session>\\player.log, userdata\\
Exit code: 0 every check passed (WARN allowed), 1 a check failed, 2 setup error, 3 aborted by the game gate.
Ports: 18022 (players), 18005 (the Editor), 18023 (--rehearsal); spec 20.4. Never 17322. Always 127.0.0.1, never localhost.
"""
import argparse
import hashlib
import json
import math
import os
import re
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
from constraint_player_check import (Abort, Results, SetupError, free_gb, game_processes, guard, log, move_aside, port_listeners, running_games,  # noqa: E402
                                     target_rel, CREATE_NO_WINDOW, T0)
from wet_player_check import ROW_IDLE, frames_of, kill, new_map, stop, two, utc_now  # noqa: E402
from cloth_player_check import Session, bone_diffs, check_log, key_of, kill_editor, stop_editor, wait_ready  # noqa: E402
import cloth_player_check as CL  # noqa: E402
import tearlook_player_check as TL  # noqa: E402   (CPU watch, load and verdict rules, the walks' second clause and its self-test)
import undress_player_check as U  # noqa: E402     (judge_walk, the walks' bars, the UI's event helpers)

BAR = {"IT1a": 1.0, "IT1b": 0.05, "IT2": 0.50, "IT3": 0.30, "IT4": 2.3, "IT6": 900.0, "IT8": 24.0 * 1024 * 1024, "IT9share": (0.5, 1.0), "IR2moved": 0.05,
       "IR5moved": 0.05, "second": 1.0}
CLOCK = "2026-11-17T00:00:00Z"
GUID, PREFIX = "stp3.test.chainplayerprobe", "chainplayer."
PROBE_PROJ = "ChainPlayerProbe.csproj"
ROW_DANCE = {"group": 11, "category": 5, "no": 0}
ROW_CHAIR = {"group": 19, "category": 1, "no": 11}
RICH = (("coord.clothes.bottom.item", "illusion.hs2#4"), ("chara.hair.back.item", ".0.k1t0k1tn.HAIR.Straight2#6660012"))   # spec 4.1 (ChainTest.PleatSkirt, Straight2)
BACK, FRONT, BOTTOM, TOP = "hair:back", "hair:front", "clothes:bottom", "clothes:top"
TOP_RENDERER = "o_top_h2main_2_t_a"
WALK_MOMENTS = U.OV_MOMENTS              # 20 moments a walk; >= 17 judged with >= 10 v (spec 19.4's player bars)
WALK_OFF = (3, 5)                        # her inner bottom and pantyhose off during the walks (the member can show under the skirt)
IR5_EVERY, IR5_COUNT = 1.0 / 12.0, 24    # common instants of 60 and 144 fps (spec 4.7), 2 s
IV2_WIND = {"speed": 100.0, "yaw": 180.0, "pitch": 45.0}   # from her front (she faces +z; yaw 0 blows toward +z) and below (pitch up: hair.wind's sign, unverified)


# ---------------------------------------------------------------- small helpers

def bad(r):
    return json.dumps(r, ensure_ascii=False)[:240]


def med(v):
    return statistics.median(v) if v else None


def fmt(v, d=3):
    return "?" if v is None else ("%.*f" % (d, v))


def probe(C, cmd, **args):
    return C.call(dict(args, cmd=PREFIX + cmd), timeout=300)


def tag(part):
    """U's element names: the part key with every character outside [A-Za-z0-9_] replaced by '-'."""
    return re.sub(r"[^A-Za-z0-9_]", "-", part)


def wait_for(C, cond, limit, step=1):
    """Frames until cond() holds (by real time, cap limit seconds); True when it held."""
    end = time.time() + limit
    while time.time() < end:
        if cond():
            return True
        C.frames(step)
    return cond()


def ram():
    """The free RAM, for the time lines that print their load already."""
    g = free_gb()
    return "free RAM %s GB" % ("?" if g is None else "%.1f" % g)


def machine(C):
    """The free RAM and the others' CPU over the minute before, for every time line."""
    g = free_gb()
    judged, txt = TL.quiet(C)
    return "free RAM %s GB; %s" % ("?" if g is None else "%.1f" % g, txt)


def frames_off(C):
    probe(C, "frames", vsync=0, fps=-1)


def load_chara(C, sex="female"):
    k = key_of(C.call({"cmd": "chara.load", "path": target_rel(C, sex), "sex": sex}, timeout=300))
    if not wait_for(C, lambda: C.call({"cmd": "cloth.parts", "key": k}, check=False).get("ok"), 120, 2):
        raise RuntimeError("the character %s was not built within 120 s" % k)
    return k


def make_rich(C, k):
    for path, ref in RICH:
        r = C.call({"cmd": "chara.edit.item", "key": k, "path": path, "ref": ref}, timeout=300, check=False)
        if not r.get("ok"):
            raise RuntimeError("chara.edit.item %s = %s: %s (the chain-rich variant needs the install's pleated skirt and the «Straight2» mod)" % (path, ref, bad(r)))
    C.frames(10)
    if not wait_for(C, lambda: C.call({"cmd": "cloth.parts", "key": k}, check=False).get("ok"), 120, 2):
        raise RuntimeError("the chain-rich variant was not rebuilt within 120 s")


def chain_parts(C, k):
    """The parts with chains (cloth.parts rows with chains > 0), in their order, each once."""
    out = []
    for p in C.call({"cmd": "cloth.parts", "key": k})["parts"]:
        if (p.get("chains") or 0) > 0 and p["part"] not in out:
            out.append(p["part"])
    return out


def hair_rows(C, k=None, part=None):
    q = {"cmd": "hair.status"}
    if k:
        q["key"] = k
    if part:
        q["part"] = part
    return C.call(q)


def use_all(C, k, parts=None):
    parts = parts or chain_parts(C, k)
    r = C.call({"cmd": "hair.use", "key": k, "parts": parts})
    return parts, r


def fields_ready(C, k, limit=120):
    """Every row of the character active with its skinned body a field (bakes awaited by real time, the lead's rule 7)."""
    def ok():
        rows = hair_rows(C, k).get("rows") or []
        return bool(rows) and all(r.get("active") and r.get("body") in ("field", "off") for r in rows)
    return wait_for(C, ok, limit, 2)


def fixture(C, which, row=ROW_DANCE, speed=1.0, at=None, use=True):
    """BR-Chan, HERO107 or chain-rich (spec 4.1) from the current scene, look off, the row from time 0 at speed; every chain part under hair physics."""
    k = load_chara(C, "male" if which == "HERO107" else "female")
    C.call({"cmd": "chara.motion", "key": k, "look": False})
    if which == "chain-rich":
        make_rich(C, k)
    if at is not None:
        C.call({"cmd": "obj.transform", "key": k, "pos": at})
    C.call(dict(row, cmd="chara.anime", key=k, time=0.0, speed=speed))
    C.frames(10)
    parts = []
    if use:
        parts, _ = use_all(C, k)
    return k, parts


def particles_of(C, k):
    rows = hair_rows(C, k).get("rows") or []
    return sum(r.get("particles") or 0 for r in rows), rows


def floats_sha(points):
    b = b"".join(struct.pack("<3f", *p) for p in points)
    return hashlib.sha256(b).hexdigest()


# ---------------------------------------------------------------- the test plugins and the players

def build_probe(a, out, managed):
    """Tests\\ChainProbe against the given Managed folder, into <out>\\plugins\\<guid>. Returns the plugins folder."""
    plugins = os.path.join(out, "plugins")
    target = os.path.join(plugins, GUID)
    os.makedirs(target, exist_ok=True)
    obj = os.path.join(out, "chainprobe_obj") + os.sep
    cmd = ["dotnet", "build", os.path.join(a.probe_dir, PROBE_PROJ), "-c", "Release", "-nologo", "-v", "q", "-o", target, "-p:PlayerManaged=" + managed,
           "-p:BaseIntermediateOutputPath=" + obj]
    p = subprocess.run(cmd, capture_output=True, timeout=300, creationflags=CREATE_NO_WINDOW)
    if p.returncode != 0:
        raise SetupError("the test plugin did not build: " + p.stdout.decode("utf-8", "replace")[-600:])
    shutil.copyfile(os.path.join(a.probe_dir, "manifest.json"), os.path.join(target, "manifest.json"))
    return plugins


def start(C, kind, deadline):
    """Starts a player: A -batchmode, no plugin; AP -batchmode with the probe; B windowed 1920 x 1080, -noUi, the probe and Tests\\ClothProbe; U and R the
    same with the UI and the probe alone."""
    a = C.a
    move_aside(C.out)     # a session starts in a fresh folder: an earlier run's is moved aside (the newest such copy kept)
    os.makedirs(C.out, exist_ok=True)
    busy = port_listeners(C.port)
    if busy:
        raise SetupError("port %d is already in use (PID %s)" % (C.port, ", ".join(map(str, sorted(busy)))))
    if C.port == 17322:
        raise SetupError("port 17322 is the owner's app: never used")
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
    managed = os.path.join(os.path.dirname(C.exe), "HS2Next_Data", "Managed")
    if kind == "A":
        env["HS2NEXT_NO_PLUGINS"] = "1"
        args.append("-batchmode")
    else:
        env.pop("HS2NEXT_NO_PLUGINS", None)
        plugins = build_probe(a, C.out, managed)
        if kind == "B":
            CL.build_probe(C.a, C.out)          # Tests\\ClothProbe beside it (IT1a: clothplayer.idle), into the same plugins folder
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
    C.kind = kind
    log("session %s: starting the player: %s" % (C.letter, subprocess.list2cmdline(args)))
    t0 = time.time()
    C.proc = subprocess.Popen(args, cwd=os.path.dirname(C.exe), env=env, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                              creationflags=CREATE_NO_WINDOW, startupinfo=si)
    C.pid = C.proc.pid
    TL.CPU.track(C.proc)
    wait_ready(C, t0, min(deadline, t0 + a.ready_timeout_min * 60), logf, endpoint=ep)
    C.probe_ok = kind != "A" and bool(C.call({"cmd": PREFIX + "now"}, check=False).get("t"))
    if kind != "A" and not C.probe_ok:
        raise SetupError("session %s: the probe %s did not load (chainplayer.now unanswered)" % (C.letter, GUID))


def start_editor(C, deadline):
    """A headless Editor serving the app (BridgeServe) through unity_batch, which takes the Unity lock and the free-RAM wait (7.1's EK4 session, no plugin)."""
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
            "-SkipOfflineCompile", "-StallMin", "0", "-LogName", "t74_chaincheck_editor", "-TimeoutMin", str(int(a.editor_ready_min + 25)),
            "-MethodArgs:-serveMinutes,%d,-bridgePort,%d" % (int(a.editor_ready_min + 20), C.port)]
    C.info["commandLine"] = args
    log("session E: starting a headless Editor: %s" % subprocess.list2cmdline(args))
    t0 = time.time()
    C.console = open(console, "w", encoding="utf-8")
    C.proc = subprocess.Popen(args, cwd=C.project, env=env, stdin=subprocess.DEVNULL, stdout=C.console, stderr=subprocess.STDOUT, creationflags=CREATE_NO_WINDOW)
    C.pid = C.proc.pid
    wait_ready(C, t0, min(deadline, t0 + a.editor_ready_min * 60), console)
    C.probe_ok = False


# ---------------------------------------------------------------- IR2 / IR4: one chain scene in three players and the Editor

def ir_scene(C):
    """scene.new paused at once (nothing steps before the steps: the HS2 chains, the clock and the animation stand), the chain-rich BR-Chan, look off,
    dance_00 at time 0 speed 1, every chain part under hair physics."""
    C.call({"cmd": "scene.new"})
    C.call({"cmd": "scene.pause", "paused": True})
    k = load_chara(C)
    C.call({"cmd": "chara.motion", "key": k, "look": False})
    make_rich(C, k)
    C.call(dict(ROW_DANCE, cmd="chara.anime", key=k, time=0.0, speed=1.0))
    C.frames(10)
    parts, use = use_all(C, k)
    C.frames(5)
    return k, parts, use


def ir_session(C, given_names=None):
    """IR2 / IR4's run in one process: inputs, first read, --steps steps, the reads."""
    k, parts, use = ir_scene(C)
    inputs = CL.bones_of(C, k)
    first = {p: C.call({"cmd": "hair.state", "key": k, "part": p})["particles"] for p in parts}
    names = given_names
    bits_before = None
    if C.probe_ok:
        ch = probe(C, "chara", key=k, bones=True)
        names = {x["part"]: x.get("bones") or [] for x in ch.get("instances") or []}
        bits_before = probe(C, "bonebits", key=k)
    s = C.call({"cmd": "scene.step", "n": C.a.steps}, timeout=900)
    after = {p: C.call({"cmd": "hair.state", "key": k, "part": p})["particles"] for p in parts}
    dump = CL.bones_of(C, k)
    chain_names = set(n for v in (names or {}).values() for n in v if n)
    chain_bones = {pth: v for pth, v in dump.items() if pth.rsplit("/", 1)[-1] in chain_names}
    bits = probe(C, "bonebits", key=k) if C.probe_ok else None
    moved = max((math.dist(p, q) for part in parts for p, q in zip(first[part], after[part])), default=0.0)
    st = C.call({"cmd": "cloth.status"})
    return {"key": k, "parts": parts, "inputs": inputs, "names": names, "after": after, "sha": {p: floats_sha(after[p]) for p in parts}, "counts": {p: len(after[p]) for p in parts},
            "chainBones": chain_bones, "chainBonesSha": hashlib.sha256(json.dumps(sorted(chain_bones.items()), separators=(",", ":")).encode()).hexdigest(),
            "bits": {x["part"]: x["sha"] for x in (bits or {}).get("parts") or []}, "bitsBefore": bits_before is not None, "moved": moved, "steps": s.get("steps"),
            "stepMs": s.get("ms"), "burst": st.get("burst"), "use": {x: use.get(x) for x in ("chains", "particles", "findings")}, "missingNames": len(chain_names) - len(set(
                pth.rsplit("/", 1)[-1] for pth in chain_bones))}


def ir_line(x):
    return "parts %s, particles %s, steps %s (%.0f ms), tips moved %.3f, cloth.status.burst %s; particles' SHA-256 %s; chain bones in bones.dump %d (%s), not in it %d; as written %s" % (
        x["parts"], sum(x["counts"].values()), x["steps"], x["stepMs"] or 0, x["moved"], x["burst"], {p: v[:12] for p, v in x["sha"].items()}, len(x["chainBones"]),
        x["chainBonesSha"][:12], x["missingNames"], {p: v[:12] for p, v in x["bits"].items()})


def judge_ir(a, R, ir):
    k = [ir[x] for x in ("K1", "K2", "K3") if x in ir]
    if len(k) == 3:
        diffs = []
        for x in k[1:]:
            d, miss = bone_diffs(k[0]["inputs"], x["inputs"])
            diffs.append((d, miss))
        present = min(x["moved"] for x in k) > BAR["IR2moved"]
        same_in = all(not d and not m for d, m in diffs)
        same = (len(set(json.dumps(x["sha"], sort_keys=True) for x in k)) == 1 and len(set(x["chainBonesSha"] for x in k)) == 1
                and len(set(json.dumps(x["bits"], sort_keys=True) for x in k)) == 1)
        txt = "; ".join("%s: %s" % (n, ir_line(x)) for n, x in zip(("K1", "K2", "K3"), k))
        if not same_in:
            named = [p for d, m in diffs for p, _ in d[:10]]
            R.add("IR2", "WARN", "inputs differ: bones.dump before the steps disagrees between the processes on %s; the particles are therefore not compared as one state. %s" % (
                sorted(set(named))[:12], txt))
        else:
            R.add("IR2", "PASS" if same and present else "FAIL", "three player processes, the same scene and %d steps (inputs equal: bones.dump before the steps, %d bones): "
                  "every part's particles (float bits), the chain bones (bones.dump, exact doubles) and as written (float bits) %s; Present: the tips moved > %.2f from their "
                  "first read: least %.3f. %s" % (a.steps, len(k[0]["inputs"]), "bit-equal" if same else "DIFFERENT", BAR["IR2moved"], min(x["moved"] for x in k), txt),
                  runs={n: {kk: v for kk, v in x.items() if kk not in ("inputs", "chainBones")} for n, x in zip(("K1", "K2", "K3"), k)})
    elif a.session_on("K", ["IR2"]):
        R.add("IR2", "FAIL", "not judged: %d of the three player sessions gave a run" % len(k))
    if "E" in ir and "K1" in ir:
        # the lead's ruling of 2026-11-17 19:2x (Q7): inputs that differ are a FAIL (the comparison did not hold); equal inputs with different bits are a named
        # WARN as 7.1's EK4 (the inputs shown equal, the first differing particle and its difference printed)
        e, p = ir["E"], ir["K1"]
        d, miss = bone_diffs(e["inputs"], p["inputs"])
        if d or miss:
            R.add("IR4", "FAIL", "inputs differ: bones.dump of the Editor and of the player disagree on %d bones (%s)%s; the chains are therefore not a JIT / AOT comparison" % (
                len(d), ", ".join("%s %.3g" % (pth, dd) for pth, dd in d[:10]), ("; on one side only: %s" % miss[:10]) if miss else ""), bones=d[:200])
        elif not e.get("burst"):
            R.add("IR4", "WARN", "the Editor's cloth.status.burst is %s: its chains are not Burst's JIT" % e.get("burst"))
        else:
            same = e["sha"] == p["sha"] and e["chainBonesSha"] == p["chainBonesSha"]
            first = "-"
            if not same:
                for part in p["parts"]:
                    ea, pa = (e.get("after") or {}).get(part) or [], (p.get("after") or {}).get(part) or []
                    for i2, (x, y) in enumerate(zip(ea, pa)):
                        if struct.pack("<3f", *x) != struct.pack("<3f", *y):
                            first = "%s particle %d: Editor %s, player %s, difference %.3g" % (part, i2, x, y, math.dist(x, y))
                            break
                    if first != "-":
                        break
                    if len(ea) != len(pa):
                        first = "%s: %d particles in the Editor, %d in the player" % (part, len(ea), len(pa))
                        break
            R.add("IR4", "PASS" if same else "WARN", "the Editor's Burst JIT against the player's AOT code on one chain scene (inputs shown equal: bones.dump before the steps, "
                  "%d bones): the particles (float bits) and the chain bones (bones.dump) %s%s. Editor: %s; player: %s" % (
                      len(e["inputs"]), "bit-equal" if same else "DIFFERENT",
                      "" if same else "; the first differing particle: %s (a named WARN, the lead's ruling Q7 as 7.1's EK4)" % first, ir_line(e), ir_line(p)))
    elif a.session_on("E", ["IR4"]) and not a.no_editor:
        R.add("IR4", "FAIL", "not judged: the Editor's run %s, the player's %s" % ("E" in ir, "K1" in ir))
    elif a.no_editor:
        R.add("IR4", "WARN", "not run (--no-editor)")


# ---------------------------------------------------------------- session B: IT1a, IT2-IT9, IR5

def perf810(C, n):
    """The motion stages over n real frames: (stage 810's median ms, the frame's median ms, frames)."""
    C.call({"cmd": "app.perf", "motion": True})
    C.frames(20)
    C.call({"cmd": "app.perf", "motion": True, "reset": True})
    C.frames(n)
    r = C.call({"cmd": "app.perf", "motion": True})
    st = ((r.get("motion") or {}).get("stages") or {}).get("810") or {}
    return st.get("medianMs"), (r.get("frameMs") or {}).get("median"), r.get("frames")


def it1a(C):
    r = C.call({"cmd": "clothplayer.idle", "n": 400000, "keys": [C.key_a, C.key_b]})
    us, alloc, frames = r["usPerFrame"] - r["emptyLoopUs"], r["bytes"], r["frames"]
    good = r["allocationControl"] >= frames * 8 or r["controlCollections"] > 0
    none = alloc < frames // 4 and r["collections"] == 0
    clean = not r["active"] and r["charas"] == 0 and r["extraColliders"] == 0 and r["armedJumpStages"] == 0 and r["clothStages"] == 0 and r["keys"] == 2
    # Phase 7.4a (the lead's ruling): the heap's bytes are INFO (a player's heap cannot show them); IT1c counts the allocations in a development player
    v, load = TL.timed_verdict(C, clean, us <= BAR["IT1a"])
    C.R.add("IT1a", v, "no chains (BR-Chan and HERO107 on illusion.hs2#10, nothing under hair physics): ClothPart.Apply + LateApply %.4f us a frame (the loop alone %.4f; "
            "Tests\\ClothProbe's clothplayer.idle, 7.1 EW1's form); INFO, no verdict (the allocations are judged in a development player by IT1c, AllocCheck.devplayer): "
            "the heap moved %d B over %d frames, %d collections; one 16-byte array a frame moves it %d B, %d collections (the heap form would read %s); "
            "the part active %s, characters %d, plugin colliders %d, armed jump stages %d, cloth or jump stages %d. Bar 1 us; %s; %s"
            % (us, r["emptyLoopUs"], alloc, frames, r["collections"], r["allocationControl"], r["controlCollections"], "0 B" if none and good else "NOT 0 B or no control",
               r["active"], r["charas"], r["extraColliders"], r["armedJumpStages"], r["clothStages"], load, ram()), raw=r)


def it1c(C):
    """IT1a counted (Phase 7.4a, the lead's ruling): in a development player, Tests/ProbeKit's counter over clothplayer.idle's Apply + LateApply."""
    r = C.call({"cmd": "clothplayer.idle", "n": 400000, "keys": [C.key_a, C.key_b]}, timeout=300)
    al, an, st = r.get("allocs") or {}, r.get("allocsNothing") or {}, r.get("allocsSelfTest") or {}
    clean = not r["active"] and r["charas"] == 0 and r["extraColliders"] == 0 and r["armedJumpStages"] == 0 and r["clothStages"] == 0 and r["keys"] == 2
    live = bool(al.get("live")) and bool(an.get("live"))
    ok = live and clean and al.get("allocations") == 0 and al.get("steps", 0) >= 100000
    head = "" if live else "NOT READ: the control did not show (a release player has no allocation counter: a development player is needed, AllocCheck.devplayer); "
    C.R.add("IT1c", "PASS" if ok else "FAIL", head + "no chains (BR-Chan and HERO107 on illusion.hs2#10): ClothPart.Apply + LateApply, the main thread's allocations counted "
            "(Tests/ProbeKit, development build %s) %s (windows %s); steps doing nothing %s; the meter's self-test %s; the part active %s, characters %d, cloth or jump stages %d. Bar 0 allocations"
            % (r.get("debugBuild"), counted_text(al), al.get("windows"), counted_text(an), st.get("text"), r["active"], r["charas"], r["clothStages"]), raw={k: r.get(k) for k in ("allocs", "allocsNothing", "allocsSelfTest", "debugBuild")})

def frames_counted(C, cmd, n, control=0):
    """Tests/ProbeKit's frame meter over n real frames: start (with a control of n 16-byte arrays a frame), the frames, read."""
    C.call({"cmd": cmd, "op": "start", "capacity": n + 50, "control": control})
    C.frames(n)
    return C.call({"cmd": cmd, "op": "read"})


def control_seen(base, plus, control=10):
    """A frame meter's control shows: both readings have frames and the +control reading's median is the base's plus the control."""
    return base.get("frames", 0) > 2 and plus.get("frames", 0) > 2 and base.get("median", -1) >= 0 and plus.get("median", -1) >= base.get("median", -1) + control


def counted_text(x):
    return "%s/%s (control %s, %s)" % (x.get("allocations"), x.get("steps"), x.get("control"), "live" if x.get("live") else "NOT live")


def frames_text(x):
    return "median %s (least %s, most %s) over %s frames" % (x.get("median"), x.get("least"), x.get("most"), x.get("frames"))



def surface_frames(C, k, n):
    probe(C, "surface", key=k, op="open")
    rows = []
    try:
        for _ in range(n):
            rows.append(probe(C, "surface", key=k, op="step"))
    finally:
        probe(C, "surface", key=k, op="close")
    ms = sorted(x["ms"] for x in rows[5:]) or [0.0]
    return ms[len(ms) // 2], ms[min(len(ms) - 1, int(len(ms) * 0.95))], rows


def split_round(C, which, cid, off_ms):
    """IT2s / IT3s / IT4s / IT9s: stage 810's split by part a frame over one more round of real frames with K12's ChainStageTimes on (named INFO)."""
    try:
        probe(C, "split", on=True, reset=True)
        C.frames(20)
        r0 = probe(C, "split", reset=True)
        C.frames(C.a.measure_frames)
        sp = probe(C, "split", on=False)
        judged, q = TL.quiet(C)
        # per real frame (summed over the characters, as IT's stage): ChainStageTimes reads the parts per chain frame and the stage per stage frame
        frames = max(1, sp["frame"] - r0["frame"])
        cf, sf = sp["chainFrames"] / float(frames), sp["stageFrames"] / float(frames)
        parts = ("gather", "settings", "body", "garments", "collide", "waitGarments", "waitChains", "port", "orient")
        pf, stf = sp["parts"] * cf, sp["stage"] * sf
        C.R.add(cid, "INFO", "%s: stage 810's split a real frame, summed over the characters (K12's ChainStageTimes on for %d real frames after 20; while on the garments' frame "
                "is completed before the chains' job): %s; parts %s ms; stage %s ms with the split on (%s off, IT); the rest of 810 (the cloth instances, the seek test, held "
                "frames) %s ms; chain frames %s, stage frames %s. Measured (named)%s; %s"
                % (which, frames, ", ".join("%s %s" % (p, fmt(sp[p] * cf, 4)) for p in parts), fmt(pf, 4), fmt(stf, 4), fmt(off_ms, 4), fmt(stf - pf, 4),
                   sp["chainFrames"], sp["stageFrames"], "" if judged else " - under load", ram()), raw=sp)
    except Exception as e:
        try:
            probe(C, "split", on=False)
        except Exception:
            pass
        C.R.add(cid, "FAIL", "%s: the probe's split did not run: %s: %s" % (which, type(e).__name__, str(e)[:240]))


def it_fixture(C, which, sfx, cid, bar):
    """IT2 / IT3 / IT4 and IT5, IT7, IT8 on one fixture alone (scene.new first)."""
    C.call({"cmd": "scene.new"})
    C.frames(10)
    k, parts = fixture(C, which)
    ready = fields_ready(C, k)
    C.frames(60)
    rows = [perf810(C, C.a.measure_frames) for _ in range(C.a.rounds)]
    st = [x[0] for x in rows if x[0] is not None]
    fr = [x[1] for x in rows if x[1] is not None]
    n, hr = particles_of(C, k)
    m = med(st)
    present = ready and n > 0 and bool(st) and all(r.get("active") for r in hr)
    v, load = TL.timed_verdict(C, present, m is not None and m <= bar)
    C.R.add(cid, v, "%s, every chain part under hair physics (%s), dance_00: stage 810 a frame %s ms (the median of %d rounds of %d real frames: %s); the frame %s ms (%s); "
            "particles %d in %d parts; the skinned body ready %s. Bar %.2f ms (the lead's FINAL bar of 17:13); %s; %s"
            % (which, parts, fmt(m, 4), len(rows), C.a.measure_frames, [fmt(x, 4) for x in st], fmt(med(fr)), [fmt(x) for x in fr], n, len(hr), ready, bar, load, ram()),
            rounds=rows, rows=hr)
    C.info.setdefault("it810", {})[which] = m
    split_round(C, which, cid + "s", m)
    # IT5: the garments' frame on the probe's private ChainSurfaces
    try:
        md, p95, srows = surface_frames(C, k, C.a.surface_frames)
        last = srows[-1] if srows else {}
        judged, q = TL.quiet(C)
        C.R.add("IT5" + sfx, "INFO", "%s: the garments' skinning + hash a frame (the probe's private ChainSurfaces stepped with the frame's chains, %d real frames after 5): "
                "median %.3f ms, p95 %.3f; garments %s (the product's %s), triangles %s, kept %s, reach %s, point reach %s, particles %s. Measured (named)%s; %s"
                % (which, max(0, len(srows) - 5), md, p95, last.get("garments"), last.get("productGarments"), last.get("triangles"), last.get("activeTriangles"), last.get("reach"),
                   last.get("pointReach"), last.get("particles"), "" if judged else " - under load", machine(C)), rows=srows[:20])
    except Exception as e:
        C.R.add("IT5" + sfx, "FAIL", "%s: the probe's surface did not run: %s: %s" % (which, type(e).__name__, str(e)[:240]))
    # IT7: queries
    try:
        q7 = probe(C, "query", key=k, n=200, copies=4)
        judged, q = TL.quiet(C)
        C.R.add("IT7" + sfx, "INFO", "%s: a skinned-field query (SkinnedField.Query, Burst %s) at the chains' %d particles x 4: %s. Measured (named)%s; %s" % (
            which, q7.get("burst"), q7.get("particles"), "; ".join("field %d (%.2f MB): one thread warm %s us / cold %s us, parallel warm %s us / cold %s us, found %s, inside %s" % (
                i, f["bytes"] / 2.0 ** 20, f["oneThreadWarmUs"], f["oneThreadColdUs"], f["parallelWarmUs"], f["parallelColdUs"], f["oneThreadFound"], f["oneThreadInside"])
                for i, f in enumerate(q7.get("fields") or [])), "" if judged else " - under load", machine(C)), raw=q7)
    except Exception as e:
        C.R.add("IT7" + sfx, "FAIL", "%s: the probe's query did not run: %s: %s" % (which, type(e).__name__, str(e)[:240]))
    # IT8: memory
    ch = probe(C, "chara", key=k)
    fb = [f["bytes"] for f in ch.get("fields") or []]
    inst = ch.get("instances") or []
    ok8 = bool(fb) and max(fb) <= BAR["IT8"]
    C.R.add("IT8" + sfx, ("PASS" if ok8 else "WARN") if fb else "FAIL",
            "%s: the skinned fields with weights %s MB (sparse grid %s MB, weights %s MB; bar 24 MB each, 7.1 EW8); the instances %s; the garments' surface %.2f MB"
            % (which, [round(x / 2.0 ** 20, 2) for x in fb], [round(f["sparseBytes"] / 2.0 ** 20, 2) for f in ch.get("fields") or []],
               [round(f["weightBytes"] / 2.0 ** 20, 2) for f in ch.get("fields") or []],
               "; ".join("%s %d particles %.1f KB (%.0f B a particle)" % (x["part"], x["particles"], x["bytes"] / 1024.0, x["bytesPerParticle"]) for x in inst),
               (ch.get("garmentBytes") or 0) / 2.0 ** 20), raw=ch)
    return k


def it6(C):
    """The skinned field's bake by real time on fresh characters: the probe's recorder at the frame's end."""
    for which, sfx in (("BR-Chan", "b"), ("HERO107", "h")):
        rows = []
        for _ in range(C.a.rounds):
            C.call({"cmd": "scene.new"})
            C.frames(10)
            k, _ = fixture(C, which, use=False)
            C.frames(30)
            probe(C, "sample.arm", key=k, watch=True)
            t_use = probe(C, "now")
            parts, use = use_all(C, k)
            seen = {"rows": []}

            def done():
                seen["rows"] += probe(C, "sample.take").get("rows") or []
                return any(r.get("kind") == "body" and r.get("body") == "field" and not r.get("baking") for r in seen["rows"])
            ok = wait_for(C, done, 120, 1)
            probe(C, "sample.take", stop=True)
            f = t_use["frequency"]
            body = [r for r in seen["rows"] if r.get("kind") == "body"]
            start_ = next((r for r in body if r.get("baking")), None)
            end = next((r for r in body if r.get("body") == "field" and not r.get("baking")), None)
            bake = (end["t"] - start_["t"]) * 1000.0 / f if start_ and end else None
            whole = (end["t"] - t_use["t"]) * 1000.0 / f if end else None
            rows.append({"ok": ok, "bake": bake, "whole": whole, "bakes": end.get("bakes") if end else None, "frames": (end["frame"] - start_["frame"]) if start_ and end else None})
        b = [x["bake"] for x in rows if x["bake"] is not None]
        m = med(b)
        present = len(b) == len(rows) and all((x["bakes"] or 0) >= 1 for x in rows)
        v, load = TL.timed_verdict(C, present, m is not None and m <= BAR["IT6"])
        C.R.add("IT6" + sfx, v, "%s: the skinned field's bake (body + head) in the player by real time (the probe's recorder at the frame's end: the first frame a bake runs to the "
                "first frame the body is a field with no bake running): median %s ms of %d fresh characters (%s); from hair.use's call %s ms; bakes %s; frames %s. Bar 900 ms; %s; %s"
                % (which, fmt(m, 1), len(rows), [fmt(x["bake"], 1) for x in rows], [fmt(x["whole"], 1) for x in rows], [x["bakes"] for x in rows], [x["frames"] for x in rows],
                   load, ram()), rows=rows)


def it9(C):
    C.call({"cmd": "scene.new"})
    C.frames(10)
    a_, pa = fixture(C, "BR-Chan", at=[-5.0, 0.0, 0.0])
    b_, pb = fixture(C, "chain-rich", at=[5.0, 0.0, 0.0])
    ready = fields_ready(C, a_) and fields_ready(C, b_)
    C.frames(60)
    rows = [perf810(C, C.a.measure_frames) for _ in range(C.a.rounds)]
    st = [x[0] for x in rows if x[0] is not None]
    fr = [x[1] for x in rows if x[1] is not None]
    na, _ = particles_of(C, a_)
    nb, _ = particles_of(C, b_)
    m = med(st)
    share = BAR["IT9share"][0] + BAR["IT9share"][1]
    judged, load = TL.quiet(C)
    alone = C.info.get("it810") or {}
    v = "WARN" if not judged else ("INFO" if m is not None and m <= share and ready else "WARN")
    C.R.add("IT9", v, "BR-Chan (%d particles) and chain-rich (%d, above the p99 card's 130) in one scene, every chain part of both, dance_00: stage 810 of the two %s ms a frame "
            "(median of %d rounds: %s), the frame %s ms; alone in this session: BR-Chan %s, chain-rich %s ms. Against ZQ6's share: 0.5 ms a character at the p90 card (51) and "
            "1.0 ms at the p99 card (130): %.1f ms for the two%s; the skinned bodies ready %s; %s; %s. Reported, never FAIL"
            % (na, nb, fmt(m, 4), len(rows), [fmt(x, 4) for x in st], fmt(med(fr)), fmt(alone.get("BR-Chan"), 4), fmt(alone.get("chain-rich"), 4), share,
               "" if judged else " (under load, not judged)", ready, load, ram()), rounds=rows)
    split_round(C, "BR-Chan and chain-rich", "IT9s", m)


def ir5(C):
    """chain-rich in dance_00 at 60 and 144 fps capture time; the tips at the same scene times."""
    got = {}
    for rate in (60, 144):
        C.call({"cmd": "scene.new"})
        C.call({"cmd": "scene.pause", "paused": True})
        k = load_chara(C)
        C.call({"cmd": "chara.motion", "key": k, "look": False})
        make_rich(C, k)
        C.call(dict(ROW_DANCE, cmd="chara.anime", key=k, time=0.0, speed=1.0))
        C.frames(10)
        parts, _ = use_all(C, k)
        C.frames(5)
        probe(C, "capture", dt=1.0 / rate)
        rows = []
        try:
            probe(C, "sample.arm", key=k, parts=parts, every=IR5_EVERY, count=IR5_COUNT, tipsOnly=True)
            C.call({"cmd": "scene.pause", "paused": False})

            def done():
                rows.extend(r for r in probe(C, "sample.take").get("rows") or [] if r.get("kind") == "sample")
                return len(rows) >= IR5_COUNT
            wait_for(C, done, 120, 2)
        finally:
            probe(C, "capture", dt=0.0)
            probe(C, "sample.take", stop=True)
            C.call({"cmd": "scene.pause", "paused": True}, check=False)
        got[rate] = {"parts": parts, "rows": rows}
        C.call({"cmd": "scene.pause", "paused": False}, check=False)
    a6, a14 = got[60]["rows"], got[144]["rows"]
    diffs, moved = [], 0.0
    first = {}
    for r6, r14 in zip(a6, a14):
        worst = 0.0
        for p in got[60]["parts"]:
            x, y = (r6["parts"].get(p) or {}).get("positions") or [], (r14["parts"].get(p) or {}).get("positions") or []
            for u, w in zip(x, y):
                worst = max(worst, math.dist(u, w))
            if p not in first and x:
                first[p] = x
            if p in first:
                moved = max(moved, max((math.dist(u, w) for u, w in zip(first[p], x)), default=0.0))
        diffs.append((r6.get("target"), worst, r6.get("time"), r14.get("time")))
    ok = len(a6) >= IR5_COUNT and len(a14) >= IR5_COUNT
    worst = max(diffs, key=lambda t: t[1]) if diffs else (None, None, None, None)
    C.R.add("IR5", "INFO" if ok and moved > BAR["IR5moved"] else "WARN",
            "chain-rich in dance_00 at 60 and 144 fps capture time (the probe's Time.captureDeltaTime), every chain part under hair physics: the tips at the common scene "
            "times j / 12 s (j = 1..%d; read at the frame's end) differ by at most %s units (at %s s; scene times read %s / %s), median %s; records %d / %d; Present: the tips "
            "moved %s (> %.2f). Reported (named, spec 4.7)"
            % (IR5_COUNT, fmt(worst[1], 4), fmt(worst[0], 3), fmt(worst[2], 4), fmt(worst[3], 4), fmt(med([d[1] for d in diffs]), 4), len(a6), len(a14), fmt(moved), BAR["IR5moved"]),
            diffs=diffs)


def run_b(C):
    frames_off(C)
    C.frames(30)
    if C.a.counted_only:
        def fc(c):
            new_map(c, no=10)
            two(c)
            c.frames(60)
            it1c(c)
        guard(C, "IT1c", fc)       # the development player's counted IT1a alone (AllocCheck.devplayer)
        return
    if C.a.want("B") or C.a.want("IT1") or C.a.want("IT1A"):
        def f(c):
            new_map(c, no=10)
            two(c)
            c.frames(60)
            it1a(c)
        guard(C, "IT1a", f)
    for which, sfx, cid in (("BR-Chan", "b", "IT2"), ("HERO107", "h", "IT3"), ("chain-rich", "r", "IT4")):
        if any(C.a.want(x) for x in ("B", cid, "IT5", "IT7", "IT8")):
            guard(C, cid, lambda c, w=which, s=sfx, i=cid: it_fixture(c, w, s, i, BAR[i]))
    for cid, fn in (("IT6", it6), ("IT9", it9), ("IR5", ir5)):
        if C.a.want("B") or C.a.want(cid):
            guard(C, cid, fn)


# ---------------------------------------------------------------- the UI (session V's panel variant and the rehearsal)

def ui_in(C, events, frames=1):
    r = C.call({"cmd": "ui.input", "events": events, "frames": frames}, timeout=300)
    if r.get("errors"):
        raise RuntimeError("ui.input: %s" % r["errors"])
    return r


def ui_q(C, name):
    r = C.call({"cmd": "ui.query", "name": name}, check=False)
    els = r.get("elements") or []
    return els[0] if els else None


def shown(C, name):
    e = ui_q(C, name)
    return bool(e and e.get("visible"))


def reveal(C, name):
    """The element scrolled into view (the probe's ui.reveal: its scroll views only); its query."""
    e = ui_q(C, name)
    if e is None:
        return None
    if C.probe_ok:
        probe(C, "ui.reveal", name=name)
        C.frames(2)
    return ui_q(C, name)


def click(C, name, ox=None, oy=None, frames=2):
    """A click on an element by name (scrolled into view first) through ui.input's target form."""
    e = reveal(C, name)
    if e is None or not e.get("visible"):
        raise RuntimeError("the element %s is not shown: %s" % (name, bad(e)))
    ev = {"type": "pointer", "target": name, "phase": "click"}
    if ox is not None:
        ev["ox"], ev["oy"] = ox, oy
    t0 = time.perf_counter()
    ui_in(C, [ev], frames)
    return t0


def select(C, k):
    C.call({"cmd": "select", "keys": [k]})
    C.frames(3)


def open_state_section(C, k):
    """The State tab of the selected character with the section «Hair physics» open: the inspector shown, «tab-state» clicked, the fold's header clicked when closed."""
    select(C, k)
    C.call({"cmd": "ui.panel", "panel": "inspector", "op": "show"}, check=False)
    C.frames(3)
    click(C, "tab-state", frames=4)
    if not shown(C, "chains-section-list") and not shown(C, "chains-section-none"):
        click(C, "section-chains.section", ox=12, oy=10, frames=5)
    if not shown(C, "chains-section-list") and not shown(C, "chains-section-none"):
        raise RuntimeError("the section «Hair physics» did not open (chains-section-list %s)" % bad(ui_q(C, "chains-section-list")))


def switch_new(C, k, part, cap=3.0):
    """«New physics» of the part's row in the State tab's section: the seconds until hair.status lists the part active (None: not within cap)."""
    t0 = click(C, "chains-section-%s-new" % tag(part))
    while time.perf_counter() - t0 < cap:
        rows = hair_rows(C, k, part).get("rows") or []
        if any(r.get("active") and (r.get("particles") or 0) > 0 for r in rows):
            return time.perf_counter() - t0
        C.frames(1)
    return None


# ---------------------------------------------------------------- session V: IV1p, the walks in real frames

def walk_moment(C, label):
    C.frames(2)                                  # real frames between the scene's change and the moment's renders
    return TL.judge_correct(probe(C, "walk.moment", label=label))


def walk_char(C, panel, parts, row):
    """A fresh chain-rich BR-Chan (look off; her inner bottom and pantyhose off), the row at time 0 speed 0, the parts under hair physics by hair.use (plain) or by
    «New physics» of the State tab's section (panel), the skinned body awaited, the probe's walk set up."""
    C.call({"cmd": "scene.new"})
    C.frames(10)
    k = load_chara(C)
    C.call({"cmd": "chara.motion", "key": k, "look": False})
    make_rich(C, k)
    C.call({"cmd": "chara.clothes", "key": k, "states": {str(x): 2 for x in WALK_OFF}})
    C.call(dict(row, cmd="chara.anime", key=k, time=0.0, speed=0.0))
    C.frames(10)
    how = []
    if panel:
        open_state_section(C, k)
        for p in parts:
            s = switch_new(C, k, p)
            how.append("%s «New physics» %s" % (p, "in %.2f s" % s if s is not None else "NOT TAKEN"))
    else:
        C.call({"cmd": "hair.use", "key": k, "parts": parts})
        how.append("hair.use %s" % parts)
    rows = hair_rows(C, k).get("rows") or []
    on = {r["part"]: (r.get("active"), r.get("particles")) for r in rows}
    ok = all(on.get(p, (False, 0))[0] and (on.get(p)[1] or 0) > 0 for p in parts)
    ready = fields_ready(C, k)
    su = probe(C, "walk.setup", key=k)
    return k, ok and ready, "%s; rows %s; the skinned body ready %s; the walk's set %s" % ("; ".join(how), on, ready, su.get("members"))


def walk_run(C, k, row, events=None):
    """60 stepped frames of warm-up from the row at time 0 speed 1, then WALK_MOMENTS moments a --walk-frames apart; events {moment index: fn} run before
    that moment. Returns the rows and the events' results."""
    done = []
    rows = []
    C.call({"cmd": "scene.pause", "paused": True})
    try:
        C.call(dict(row, cmd="chara.anime", key=k, time=0.0, speed=1.0))
        C.call({"cmd": "scene.step", "n": 60}, timeout=300)
        for i in range(WALK_MOMENTS):
            if events and i in events:
                done.append(events[i]())
            rows.append(walk_moment(C, "frame %d" % (60 + i * C.a.walk_frames)))
            C.call({"cmd": "scene.step", "n": C.a.walk_frames}, timeout=300)
    finally:
        C.call({"cmd": "scene.pause", "paused": False}, check=False)
    return rows, done


def end_walk(C, k):
    probe(C, "walk.end")
    C.call({"cmd": "delete", "key": k}, check=False)
    C.frames(5)


def iv_w1(C, panel):
    k, ok, txt = walk_char(C, panel, [BOTTOM], ROW_DANCE)
    try:
        rows, _ = walk_run(C, k, ROW_DANCE)
    finally:
        end_walk(C, k)
    return rows, ok, "the pleated skirt in dance_00: " + txt


def iv_w2(C, panel):
    k, ok, txt = walk_char(C, panel, [BOTTOM], ROW_DANCE)
    # from her front (computed from her root's forward, the lead's ruling of 19:2x; yaw 0 blows toward +z) and below (pitch +45 upward)
    fw = (probe(C, "chara", key=k).get("forward") or [0.0, 0.0, 1.0])
    wind = dict(IV2_WIND, yaw=round(math.degrees(math.atan2(-fw[0], -fw[2])), 3))
    w0 = C.call(dict(wind, cmd="hair.wind"), check=False)
    try:
        g = []
        rows, _ = walk_run(C, k, ROW_DANCE, {WALK_MOMENTS // 2: lambda: g.append(C.call({"cmd": "hair.wind", "gust": 1.0}, check=False))})
        wnow = hair_rows(C, k).get("wind") or {}
    finally:
        end_walk(C, k)
    wok = bool(w0.get("ok")) and bool(g) and g[0].get("ok") and abs((wnow.get("speed") or 0) - IV2_WIND["speed"]) < 1e-3 and abs((wnow.get("gust") or 0) - 1.0) < 1e-3
    return rows, ok and wok, "the skirt in a wind %s (her forward %s), gusts 1 from moment %d: the scene's wind at the end %s; %s" % (wind, fw, WALK_MOMENTS // 2, wnow, txt)


def iv_w3(C, panel):
    k, ok, txt = walk_char(C, panel, [BOTTOM], ROW_CHAIR)
    try:
        rows, _ = walk_run(C, k, ROW_CHAIR)
    finally:
        end_walk(C, k)
    return rows, ok, "the skirt in Chair_A against the skinned body: " + txt


def iv_w4(C, panel):
    k, ok, txt = walk_char(C, panel, [BACK], ROW_DANCE)
    try:
        rows, _ = walk_run(C, k, ROW_DANCE)
    finally:
        end_walk(C, k)
    return rows, ok, "«Straight2» in dance_00: " + txt


def iv_w5(C, panel):
    k, ok, txt = walk_char(C, panel, [BOTTOM, BACK], ROW_DANCE)
    try:
        ev = {4: lambda: C.call({"cmd": "hair.compare", "key": k, "part": BACK, "show": "game"}, check=False),
              7: lambda: C.call({"cmd": "hair.compare", "key": k, "part": BACK, "show": "physics"}, check=False),
              10: lambda: C.call({"cmd": "hair.paint", "key": k, "part": BACK, "at": {"key": k, "bone": "cf_J_Head"}, "radius": 1.0, "shape": 200, "op": "set"}, check=False),
              13: lambda: C.call({"cmd": "hair.wind", "speed": 30.0}, check=False),
              16: lambda: C.call({"cmd": "hair.wind", "speed": 0.0}, check=False)}
        rows, done = walk_run(C, k, ROW_DANCE, ev)
    finally:
        end_walk(C, k)
    eok = len(done) == 5 and all(d.get("ok") for d in done) and (done[2].get("painted") or 0) > 0 if len(done) == 5 else False
    return rows, ok and eok, "the skirt and «Straight2» in dance_00 with compare on (moment 4) / off (7), a paint stroke (10: painted %s), the wind on (13) / off (16): %s; %s" % (
        done[2].get("painted") if len(done) > 2 else None, [d.get("ok") for d in done], txt)


def iv1p(C):
    C.call({"cmd": "scene.new"})
    C.frames(10)
    walks = []
    for n, fn in ((1, iv_w1), (2, iv_w2), (3, iv_w3), (4, iv_w4), (5, iv_w5)):
        walks.append(("IV1p%d" % n, fn, False))
        walks.append(("IV1p%dp" % n, fn, True))
    for cid, fn, panel in walks:
        if C.a.only_walks and cid.upper() not in C.a.only_walks:
            continue
        try:
            rows, ok, txt = fn(C, panel)
            U.judge_walk(C, cid, rows, ok, "walk %s %s: %s" % (cid[4:], "the State tab's «New physics» through ui.input" if panel else "hair.use by command", txt))
            add, bad2 = TL.clause2_line(rows)
            item = next((x for x in reversed(C.R.items) if x["id"] == cid), None)
            if item is not None:
                item["text"] += add
                if bad2:
                    item["verdict"] = "FAIL"
        except Abort:
            raise
        except Exception as e:
            C.R.add(cid, "FAIL", "walk %s did not run: %s: %s" % (cid, type(e).__name__, str(e)[:300]), traceback=traceback.format_exc(limit=6))
            C.alive()


def run_v(C):
    frames_off(C)
    C.frames(30)
    guard(C, "IV1P", iv1p)


# ---------------------------------------------------------------- IS4: both orders with the last build

def scene_doc(path):
    with zipfile.ZipFile(path) as z:
        return json.loads(z.read("scene.json").decode("utf-8"))


def chain_entries(doc):
    """{(part, ref): entry} of every character node's cloth.chains, and the scene's cloth.wind."""
    out = {}
    for n in doc.get("nodes") or []:
        cl = ((n.get("chara") or {}).get("cloth") or {}) if isinstance(n, dict) else {}
        for e in cl.get("chains") or []:
            out[(n.get("id") or "?", e.get("part"), e.get("ref"))] = e
    return out, (doc.get("cloth") or {}).get("wind")


def save_scene(C, name, dst):
    s = C.call({"cmd": "scene.save", "name": name, "overwrite": True, "thumb": "placeholder", "clock": CLOCK}, timeout=600)
    shutil.copyfile(s["path"], dst)
    try:
        os.remove(s["path"])
    except OSError:
        pass
    return dst


def open_scene(C, path):
    r = C.call({"cmd": "scene.load", "path": path}, timeout=600)
    C.frames(30)
    keys = [o.get("key") for o in (C.call({"cmd": "scene"}).get("objects") or []) if o.get("kind") == "chara"]
    for k in keys:
        wait_for(C, lambda kk=k: C.call({"cmd": "cloth.parts", "key": kk}, check=False).get("ok"), 120, 2)
    C.frames(10)
    return r, keys


def rows_any(C):
    """hair.status rows of every character (7.1's reply read the same way: rows with part, active, particles)."""
    r = C.call({"cmd": "hair.status"}, check=False)
    return r.get("rows") or [], r.get("wind")


def cmp_entries(e1, e2, keys=("paint", "neighbours", "values")):
    """The members that differ between two chain entries (canonical JSON)."""
    return [m for m in keys if TL.canon(e1.get(m)) != TL.canon(e2.get(m))]


def is4(a, R, session):
    box = {}
    shared = os.path.join(a.out, "is4")
    os.makedirs(shared, exist_ok=True)
    fixture_src = os.path.join(a.project, "Tests", "SaveFormat", "fixtures", "cloth", "scene_r6_chains.hs2nscene")
    fixture_in = os.path.join(shared, "scene_r6_chains.hs2nscene")

    def s1(C):
        C.call({"cmd": "scene.new"})
        k = load_chara(C)
        C.call({"cmd": "chara.motion", "key": k, "look": False})
        C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=0.0))
        C.frames(10)
        u = C.call({"cmd": "hair.use", "key": k, "part": BACK})
        st = C.call({"cmd": "hair.set", "key": k, "part": BACK, "values": {"shape": 1.5, "windResponse": 20}})
        pt = C.call({"cmd": "hair.paint", "key": k, "part": BACK, "at": {"key": k, "bone": "cf_J_Head"}, "radius": 2.0, "shape": 150, "op": "set"})
        nb = C.call({"cmd": "hair.neighbors", "key": k, "part": BACK, "op": "list"})
        rm = None
        pa = (nb.get("pairs") or [None])[0] or ((nb.get("rings") or [[]])[0][:2] if nb.get("rings") else None)
        if pa and len(pa) == 2:
            rm = C.call({"cmd": "hair.neighbors", "key": k, "part": BACK, "op": "remove", "a": pa[0], "b": pa[1]})
        wd = C.call({"cmd": "hair.wind", "speed": 30.0, "yaw": 90.0})
        C.frames(10)
        hs = hair_rows(C, k, BACK)
        rows = hs.get("rows") or []
        nb2 = C.call({"cmd": "hair.neighbors", "key": k, "part": BACK, "op": "list"})
        path = save_scene(C, "t74_chaincheck_is4_74", os.path.join(shared, "is4_74.hs2nscene"))
        box["s1"] = {"key": k, "use": u.get("particles"), "set": st.get("changed"), "painted": pt.get("painted"), "removed": rm, "wind": wd.get("wind"),
                     "values": (rows[0].get("values") if rows else None), "pairs": nb2.get("pairs"), "rule": nb2.get("rule"), "path": path,
                     "statusWind": hs.get("wind")}

    def s2(C):
        r, keys = open_scene(C, box["s1"]["path"])
        rows, wind = rows_any(C)
        p1 = save_scene(C, "t74_chaincheck_is4_prev", os.path.join(shared, "is4_prev.hs2nscene"))
        shutil.copyfile(fixture_src, fixture_in)
        rf, _ = open_scene(C, fixture_in)
        frows, _ = rows_any(C)
        p2 = save_scene(C, "t74_chaincheck_is4_fixture_prev", os.path.join(shared, "is4_fixture_prev.hs2nscene"))
        C.call({"cmd": "scene.new"})
        k = load_chara(C)
        C.frames(10)
        u71 = C.call({"cmd": "hair.use", "key": k, "part": BACK}, check=False)
        s71 = C.call({"cmd": "hair.set", "key": k, "part": BACK, "values": {"chainReach": 0.3}}, check=False)
        C.frames(10)
        p3 = save_scene(C, "t74_chaincheck_is4_71", os.path.join(shared, "is4_71.hs2nscene"))
        box["s2"] = {"load": {x: r.get(x) for x in ("findings", "newerFormat", "built", "failed")}, "rows": rows, "wind": wind, "path": p1, "fixtureLoad": rf.get("findings"),
                     "fixtureRows": frows, "fixturePath": p2, "use71": u71, "set71": s71, "path71": p3}

    def s3(C):
        out = {}
        r, keys = open_scene(C, box["s2"]["path"])
        rows, wind = rows_any(C)
        k = box["s1"]["key"]
        nb = C.call({"cmd": "hair.neighbors", "key": k, "part": BACK, "op": "list"}, check=False)
        out["back"] = {"rows": rows, "wind": wind, "pairs": nb.get("pairs"), "rule": nb.get("rule"), "path": save_scene(C, "t74_chaincheck_is4_back", os.path.join(shared, "is4_back.hs2nscene"))}
        for tagn, src in (("fixture", fixture_in), ("fixturePrev", box["s2"]["fixturePath"]), ("old71", box["s2"]["path71"])):
            rr, _ = open_scene(C, src)
            fr, fw = rows_any(C)
            out[tagn] = {"rows": fr, "wind": fw, "findings": rr.get("findings"), "path": save_scene(C, "t74_chaincheck_is4_" + tagn, os.path.join(shared, "is4_%s_this.hs2nscene" % tagn))}
        box["s3"] = out

    if not a.baseline_exe:
        R.add("IS4", "WARN", "not run: no last build (--baseline-exe Builds\\AppPrev\\HS2Next.exe)")
        return
    if not os.path.isfile(fixture_src):
        R.add("IS4dev", "WARN", "development input absent: S's fixture %s" % fixture_src)
    session("S1", a.port, "A", lambda C: guard(C, "IS4s1", s1))
    if "s1" in box:
        session("S2", a.port, "A", lambda C: guard(C, "IS4s2", s2), exe=os.path.abspath(a.baseline_exe))
    if "s2" in box:
        session("S3", a.port, "A", lambda C: guard(C, "IS4s3", s3))
    if "s3" not in box:
        R.add("IS4", "FAIL", "not judged: the sessions gave %s" % sorted(x for x in box if x.startswith("s")))
        return
    s1v, s2v, s3v = box["s1"], box["s2"], box["s3"]
    e1, w1 = chain_entries(scene_doc(s1v["path"]))
    e2, w2 = chain_entries(scene_doc(s2v["path"]))
    back1 = [e for kk, e in e1.items() if kk[1] == BACK]
    present = bool(back1) and bool(back1[0].get("paint")) and bool(back1[0].get("neighbours")) and "shape" in (back1[0].get("values") or {}) and bool(w1)
    diff_a = {"%s %s" % (kk[1], kk[2]): cmp_entries(e, e2.get(kk) or {}) for kk, e in e1.items()}
    missing_a = [kk for kk in e1 if kk not in e2]
    prev_rows = [r for r in s2v["rows"] if r.get("part") == BACK]
    prev_runs = bool(prev_rows) and all(r.get("active") is not False and (r.get("particles") or 0) > 0 for r in prev_rows)
    ok_a = present and not missing_a and not any(diff_a.values()) and TL.canon(w1) == TL.canon(w2) and prev_runs
    R.add("IS4a", "PASS" if ok_a else "FAIL",
          "a 7.4 file (S1: BR-Chan's back hair under hair physics, %s particles; hair.set %s; painted %s; a neighbour pair removed %s; the wind %s) opened and saved by the last "
          "build (S2: findings %s): chain entries kept %d of %d, members differing %s; the wind JSON-equal %s (%s against %s); the last build's hair.status rows of the back hair %s "
          "(runs its chain: %s); Present: paint, neighbours, values and wind in S1's file %s"
          % (s1v["use"], s1v["set"], s1v["painted"], bool(s1v["removed"]), s1v["wind"], s2v["load"].get("findings"), len(e1) - len(missing_a), len(e1),
             {x: v for x, v in diff_a.items() if v} or "none", TL.canon(w1) == TL.canon(w2), w1, w2, [{x: r.get(x) for x in ("active", "particles", "chains")} for r in prev_rows],
             prev_runs, present), s1=s1v, s2={x: s2v[x] for x in ("load", "rows", "wind")})
    b = s3v["back"]
    rows_b = [r for r in b["rows"] if r.get("part") == BACK]
    eb, wb = chain_entries(scene_doc(b["path"]))
    diff_b = {"%s %s" % (kk[1], kk[2]): cmp_entries(e, eb.get(kk) or {}) for kk, e in e1.items()}
    vals_eq = bool(rows_b) and TL.canon(rows_b[0].get("values")) == TL.canon(s1v["values"])
    pairs_eq = TL.canon(sorted(map(sorted, b.get("pairs") or []))) == TL.canon(sorted(map(sorted, s1v["pairs"] or [])))
    wind_eq = TL.canon(b.get("wind")) == TL.canon(hair_wind_of(s1v))
    mism = [f for r in rows_b for f in (r.get("findings") or []) if "paintMismatch" in str(f)]
    runs_b = bool(rows_b) and all(r.get("active") and (r.get("particles") or 0) > 0 for r in rows_b)
    ok_b = runs_b and vals_eq and pairs_eq and wind_eq and not mism and not any(diff_b.values())
    R.add("IS4b", "PASS" if ok_b else "FAIL",
          "the last build's save read back by this player (S3): the back hair runs the new chain %s (%s); its values as S1's %s; its neighbours (hair.neighbors list) as S1's %s "
          "(rule %s); the wind as S1's %s (%s); paintMismatch findings %d; this player's save keeps S1's entries' members %s"
          % (runs_b, [{x: r.get(x) for x in ("active", "particles", "missing")} for r in rows_b], vals_eq, pairs_eq, b.get("rule"), wind_eq, b.get("wind"), len(mism),
             {x: v for x, v in diff_b.items() if v} or "all equal"))
    ef, wf = chain_entries(scene_doc(fixture_in))
    efp, wfp = chain_entries(scene_doc(s2v["fixturePath"]))
    eft, wft = chain_entries(scene_doc(s3v["fixture"]["path"]))
    efpt, wfpt = chain_entries(scene_doc(s3v["fixturePrev"]["path"]))

    def same_set(x, y):
        return [kk for kk, e in x.items() if TL.canon(e) != TL.canon(y.get(kk))]
    dp, dt_, dpt = same_set(ef, efp), same_set(ef, eft), same_set(ef, efpt)
    ok_c = bool(ef) and not dp and not dt_ and not dpt and TL.canon(wf) == TL.canon(wfp) == TL.canon(wft) == TL.canon(wfpt)
    R.add("IS4c", "PASS" if ok_c else "FAIL",
          "S's fixture scene_r6_chains.hs2nscene (%d chain entries, the wind %s; a copy in the run's folder): saved by the last build, entries differing %s, the wind equal %s; read "
          "and saved by this player, entries differing %s, the wind equal %s; the last build's save read and saved by this player, entries differing %s, the wind equal %s; this "
          "player's hair.status rows on the fixture %s"
          % (len(ef), wf, dp or "none", TL.canon(wf) == TL.canon(wfp), dt_ or "none", TL.canon(wf) == TL.canon(wft), dpt or "none", TL.canon(wf) == TL.canon(wfpt),
             [{x: r.get(x) for x in ("part", "ref", "active", "missing", "particles")} for r in s3v["fixture"]["rows"]]))
    o = s3v["old71"]
    rows_o = [r for r in o["rows"] if r.get("part") == BACK]
    eo, _ = chain_entries(scene_doc(o["path"]))
    e71, _ = chain_entries(scene_doc(s2v["path71"]))
    kept = [kk for kk, e in e71.items() if TL.canon((e.get("values") or {}).get("chainReach")) != TL.canon(((eo.get(kk) or {}).get("values") or {}).get("chainReach"))]
    runs_o = bool(rows_o) and all(r.get("active") and (r.get("particles") or 0) > 0 for r in rows_o)
    has_reach = any("chainReach" in (e.get("values") or {}) for e in e71.values())
    R.add("IS4d", "PASS" if runs_o and not kept and bool(e71) else "FAIL",
          "a 7.1-style file (S2: the last build's hair.use on BR-Chan's back hair %s, hair.set {chainReach: 0.3} %s) opened by this player: the new chain runs %s (%s); the 7.1 member "
          "chainReach kept on this player's save %s (in the 7.1 file %s); entries in the 7.1 file %d"
          % (bool(s2v["use71"].get("ok")), bool(s2v["set71"].get("ok")), runs_o, [{x: r.get(x) for x in ("active", "particles", "findings")} for r in rows_o],
             not kept, has_reach, len(e71)))


def hair_wind_of(s1v):
    """S1's wind as hair.status reports it (the scene's wind as stored, read after hair.wind)."""
    return s1v.get("statusWind")


# ---------------------------------------------------------------- the rehearsal (--rehearsal, port 18023): spec 19.9 steps 1-8

class Step:
    """One measured press: changed within the one-second rule PASS; later or never FAIL (to the lead); late while the machine is loaded WARN."""

    def __init__(self, C, sid, what):
        self.C, self.sid, self.what = C, sid, what

    def report(self, changed, secs, numbers, **data):
        judged, load = TL.quiet(self.C)
        if not changed:
            v, why = "FAIL", " - NOTHING CHANGED: to the lead"
        elif secs is not None and secs <= BAR["second"]:
            v, why = "PASS", ""
        elif not judged:
            v, why = "WARN", " - later than 1 s under load (%s)" % load
        else:
            v, why = "FAIL", " - LATER THAN THE ONE-SECOND RULE: to the lead"
        self.C.R.add(self.sid, v, "%s: %s (the change after %s s)%s" % (self.what, numbers, fmt(secs, 3), why), **data)
        return changed


def measure(C, act, read, differs, cap=3.0):
    """read() before, act(), then read() every frame until differs(before, now) or cap s: (changed, seconds, before, after)."""
    v0 = read()
    t0 = time.perf_counter()
    act()
    v = v0
    while time.perf_counter() - t0 < cap:
        v = read()
        if differs(v0, v):
            return True, time.perf_counter() - t0, v0, v
        C.frames(1)
    v = read()
    if differs(v0, v):
        return True, time.perf_counter() - t0, v0, v
    return False, None, v0, v


def row_of(C, k, part):
    rows = hair_rows(C, k, part).get("rows") or []
    return rows[0] if rows else {}


def swing(C, k, part, secs):
    """The tips' mean deviation from their animated positions over secs of real time (the probe's recorder at the frame's end)."""
    probe(C, "sample.arm", key=k, parts=[part], every=0.0, count=0, tipsOnly=True)
    rows = []
    end = time.time() + secs
    while time.time() < end:
        C.frames(2)
        rows += [r for r in probe(C, "sample.take").get("rows") or [] if r.get("kind") == "sample"]
    probe(C, "sample.take", stop=True)
    d = [(r["parts"].get(part) or {}).get("dev") for r in rows]
    d = [x for x in d if x is not None]
    return med(d), len(d)


def settled(C, name, n=5, tries=20):
    """The element's worldBound read equal twice n frames apart (at most tries reads): the layout holds; the last bound."""
    last = None
    for _ in range(tries):
        e = ui_q(C, name) or {}
        b = e.get("worldBound")
        if b is not None and b == last:
            return b
        last = b
        C.frames(n)
    return last


def over(C, b):
    """The toasts whose bounds overlap the bound b (x, y, w, h): their texts and bounds (a press there would land on them)."""
    q = C.call({"cmd": "ui.query", "name": "toast", "all": True}, check=False)
    out = []
    for x in q.get("elements") or []:
        t = x.get("worldBound") or []
        if len(t) == 4 and b and t[0] < b[0] + b[2] and b[0] < t[0] + t[2] and t[1] < b[1] + b[3] and b[1] < t[1] + t[3] and x.get("visible"):
            out.append({"text": x.get("text"), "bound": t})
    return out


def slider_to(C, name, frac):
    """A drag of a NumberSlider's track (its child named "slider" inside its bounds) from its current handle to frac of the track; the value read back."""
    settled(C, name)
    e = reveal(C, name)
    if e is None or not e.get("visible"):
        raise RuntimeError("the slider %s is not shown: %s" % (name, bad(e)))
    wb = e.get("worldBound") or [0, 0, 0, 0]
    q = C.call({"cmd": "ui.query", "name": "slider", "all": True}, check=False)
    tr = None
    for x in q.get("elements") or []:
        b = x.get("worldBound") or []
        if len(b) == 4 and b[0] >= wb[0] - 1 and b[0] + b[2] <= wb[0] + wb[2] + 1 and b[1] >= wb[1] - 1 and b[1] + b[3] <= wb[1] + wb[3] + 1:
            tr = b
            break
    if tr is None:
        raise RuntimeError("no slider track inside %s (%s)" % (name, wb))
    y = tr[1] + tr[3] / 2.0
    x0 = tr[0] + tr[2] * 0.5
    x1 = tr[0] + tr[2] * frac
    U.drag(C, (x0, y), (x1, y), 20)
    return tr


def rehearsal(C):
    C.call({"cmd": "scene.new"})
    C.frames(30)
    path = U.female_path(C)
    r = C.call({"cmd": "ui.action", "action": "add.female", "args": {"path": path}}, timeout=300)
    k = r.get("result")
    built = bool(k) and wait_for(C, lambda: C.call({"cmd": "cloth.parts", "key": k}, check=False).get("ok"), 120, 2)
    C.R.add("CR1a", "PASS" if built else "FAIL", "step 1: BR-Chan added through the UI path (ui.action add.female: the app's defaults) from scene.new: built %s (%s)" % (built, k))
    if not built:
        return
    make_rich(C, k)
    C.call(dict(ROW_DANCE, cmd="chara.anime", key=k, time=0.0, speed=1.0))
    C.frames(30)
    parts = chain_parts(C, k)
    C.R.add("CR1b", "INFO", "step 1: dressed as the chain-rich fixture (chara.edit.item: «Straight2» as her back hair, the pleated skirt; long hair and a skirt as the step "
            "asks); dance_00 played by chara.anime (the Anime list's route is not driven by this script); her parts with chains %s" % parts)
    # step 2: the State tab's section, the back hair's «New physics»
    try:
        t0 = time.perf_counter()
        open_state_section(C, k)
        rows_ui = [p for p in parts if ui_q(C, "chains-section-%s" % tag(p))]
        Step(C, "CR2a", "step 2: State tab -> «Hair physics» opened").report(len(rows_ui) == len(parts) and len(parts) > 0, time.perf_counter() - t0,
                                                                             "rows %s of the parts with chains %s" % (rows_ui, parts))
        secs = switch_new(C, k, BACK)
        st = ui_q(C, "chains-section-%s-status" % tag(BACK)) or {}
        Step(C, "CR2b", "step 2: the back hair's «New physics»").report(secs is not None, secs, "hair.status active within %s s; the status line «%s»" % (fmt(secs), st.get("text")))
        sw1, n1 = swing(C, k, BACK, 1.0)
        C.R.add("CR2s", "INFO", "step 2: the back hair's tips under the new physics in dance_00: mean deviation from their animated positions %s units over %d frames" % (fmt(sw1, 4), n1))
        show_panel(C, "chains.panel", "chains", "chains-panel")
        click(C, "chains-part-%s-name" % tag(BACK))
        for i in range(3):
            for want in (False, True):
                ch, s, v0, v1 = measure(C, lambda: click(C, "chains-compare"), lambda: row_of(C, k, BACK).get("active"), lambda x, y: x != y)
                Step(C, "CR2c%d%s" % (i + 1, "on" if not want else "off"), "step 2: «Compare with the game's swing» %s (press %d)" % ("on" if not want else "off", i + 1)).report(
                    ch and v1 == want, s, "hair.status active %s -> %s; «Showing the game's swing» shown %s" % (v0, v1, shown(C, "chains-compare-on")))
        # undo (and redo), then save and load (a load starts a new history, so the undo comes first)
        ch, s, v0, v1 = measure(C, lambda: C.call({"cmd": "ui.action", "action": "edit.undo"}), lambda: bool(hair_rows(C, k, BACK).get("rows")), lambda x, y: x != y)
        Step(C, "CR2d", "step 2: undo (edit.undo) of «New physics»").report(ch, s, "the back hair under the new physics %s -> %s" % (v0, v1))
        if not v1:
            ch, s, v0, v1 = measure(C, lambda: C.call({"cmd": "ui.action", "action": "edit.redo"}), lambda: bool(hair_rows(C, k, BACK).get("rows")), lambda x, y: x != y)
            C.R.add("CR2dr", "PASS" if v1 else "FAIL", "step 2: redo (edit.redo): the back hair under the new physics %s -> %s" % (v0, v1))
        sp = save_ui(C, "t74_chainrehearsal_step2")
        C.call({"cmd": "ui.action", "action": "file.open", "args": {"path": sp}}, check=False)
        C.frames(30)
        k2 = next((o.get("key") for o in (C.call({"cmd": "scene"}).get("objects") or []) if o.get("kind") == "chara"), k)
        wait_for(C, lambda: bool(hair_rows(C, k2, BACK).get("rows")), 30, 2)
        after_load = row_of(C, k2, BACK)
        Step(C, "CR2e", "step 2: saved and loaded through the File actions (file.saveAs, file.open)").report(
            bool(after_load.get("active")), 0.0, "the back hair's row after the load %s; modal %s" % ({x: after_load.get(x) for x in ("active", "particles", "chains")},
                                                                                               C.call({"cmd": "ui.state"}).get("modal")))
        k = k2
    except Exception as e:
        C.R.add("CR2x", "FAIL", "step 2: exception %s: %s - the later steps go on" % (type(e).__name__, str(e)[:240]))
    # step 3: the front hair, the skirt and a swinging accessory
    try:
        open_state_section(C, k)
        acc = [p for p in parts if p.startswith("acc:")]
        for sid, p in (("CR3a", FRONT), ("CR3b", BOTTOM), ("CR3c", acc[0] if acc else None)):
            if p is None or p not in parts:
                C.R.add(sid, "WARN", "step 3: no part %s with chains on her (parts %s)" % (p, parts))
                continue
            s = switch_new(C, k, p)
            Step(C, sid, "step 3: «New physics» on %s" % p).report(s is not None, s, "hair.status active within %s s" % fmt(s))
    except Exception as e:
        C.R.add("CR3x", "FAIL", "step 3: exception %s: %s - the later steps go on" % (type(e).__name__, str(e)[:240]))
    # step 4: the panel's values per kind
    try:
        kinds = [("back hair", BACK), ("front hair", FRONT), ("skirt", BOTTOM)] + ([("accessory", acc[0])] if acc else [])
        sliders = (("shape", "«Stiffness»", 0.75), ("angle", "«Movable angle»", 0.3), ("damping", "«Settling»", 0.6), ("inertia", "«Follows the body»", 0.7),
                   ("lateral", "«Keep together»", 0.8), ("radius", "«Thickness»", 0.4))
        show_panel(C, "chains.panel", "chains", "chains-panel")
        for kn, p in kinds:
            if p not in parts:
                continue
            click(C, "chains-part-%s-name" % tag(p))
            C.frames(3)
            before_sw, _ = swing(C, k, p, 0.6)
            for i, (name, label, frac) in enumerate(sliders):
                b0 = (ui_q(C, "chains-value-" + name) or {}).get("worldBound")
                tw = over(C, b0)
                ch, s, v0, v1 = measure(C, lambda n=name, f=frac: slider_to(C, "chains-value-" + n, f), lambda n=name: (row_of(C, k, p).get("values") or {}).get(n),
                                        lambda x, y: x != y)
                why = "" if ch else "; the slider's bounds before %s, after %s; toasts over it before the press %s, now %s" % (
                    b0, (ui_q(C, "chains-value-" + name) or {}).get("worldBound"), tw, over(C, b0))
                Step(C, "CR4%s%d" % (tag(p), i + 1), "step 4: %s on the %s" % (label, kn)).report(ch, s, "the value as it acts %s -> %s%s" % (v0, v1, why))
            after_sw, _ = swing(C, k, p, 1.0)
            vals = row_of(C, k, p).get("values") or {}
            C.R.add("CR4%sv" % tag(p), "INFO", "step 4: the numbers per kind - the %s: %s; the tips' mean deviation %s -> %s units (printed, not judged: one dancing character has no twin)"
                    % (kn, {n: vals.get(n) for n, _, _ in sliders}, fmt(before_sw, 4), fmt(after_sw, 4)))
        v_before = (row_of(C, k, BACK).get("values") or {}).get("shape")
        click(C, "chains-part-%s-name" % tag(BACK))
        slider_to(C, "chains-value-shape", 0.2)
        C.frames(5)
        v_drag = (row_of(C, k, BACK).get("values") or {}).get("shape")
        ch, s, v0, v1 = measure(C, lambda: C.call({"cmd": "ui.action", "action": "edit.undo"}), lambda: (row_of(C, k, BACK).get("values") or {}).get("shape"), lambda x, y: x != y)
        Step(C, "CR4u", "step 4: undo a drag of «Stiffness» on the back hair").report(ch and v1 == v_before, s, "%s -> %s by the drag, %s after the undo" % (v_before, v_drag, v1))
    except Exception as e:
        C.R.add("CR4x", "FAIL", "step 4: exception %s: %s - the later steps go on" % (type(e).__name__, str(e)[:240]))
    # step 5: the Scene panel's wind
    try:
        show_panel(C, None, "scene", "scene-wind")
        if not shown(C, "scene-wind-on"):
            click(C, "section-wind", ox=12, oy=10, frames=5)
        sw_off, _ = swing(C, k, BACK, 0.6)
        ch, s, v0, v1 = measure(C, lambda: click(C, "scene-wind-on"), lambda: (hair_rows(C).get("wind") or {}).get("speed"), lambda x, y: x != y)
        sw_on, _ = swing(C, k, BACK, 1.0)
        Step(C, "CR5a", "step 5: «Wind» on").report(ch and (v1 or 0) > 0, s, "the scene's wind speed %s -> %s; the back hair tips' mean deviation %s -> %s units" % (
            v0, v1, fmt(sw_off, 4), fmt(sw_on, 4)))
        for i, (name, frac) in enumerate((("speed", 0.6), ("direction", 0.8), ("gust", 0.7), ("turbulence", 0.6))):
            key = {"direction": "yaw"}.get(name, name)
            ch, s, v0, v1 = measure(C, lambda n=name, f=frac: slider_to(C, "scene-wind-" + n, f), lambda kk=key: (hair_rows(C).get("wind") or {}).get(kk), lambda x, y: x != y)
            Step(C, "CR5b%d" % (i + 1), "step 5: the wind's %s" % name).report(ch, s, "%s %s -> %s" % (key, v0, v1))
        ch, s, v0, v1 = measure(C, lambda: click(C, "scene-wind-map"), lambda: (hair_rows(C).get("wind") or {}).get("map"), lambda x, y: x != y)
        Step(C, "CR5c", "step 5: «Add the map's wind» (no map with wind in this scene: the switch's value is what changes)").report(ch, s, "map %s -> %s" % (v0, v1))
        w_set = hair_rows(C).get("wind")
        sp = save_ui(C, "t74_chainrehearsal_step5")
        C.call({"cmd": "ui.action", "action": "file.open", "args": {"path": sp}}, check=False)
        C.frames(30)
        k = next((o.get("key") for o in (C.call({"cmd": "scene"}).get("objects") or []) if o.get("kind") == "chara"), k)
        w_load = hair_rows(C).get("wind")
        Step(C, "CR5d", "step 5: saved and loaded").report(TL.canon(w_set) == TL.canon(w_load), 0.0, "the wind before %s, after the load %s" % (w_set, w_load))
    except Exception as e:
        C.R.add("CR5x", "FAIL", "step 5: exception %s: %s - the later steps go on" % (type(e).__name__, str(e)[:240]))
    # step 6: paint
    try:
        show_panel(C, "chains.panel", "chains", "chains-panel")
        for sid, part, mode, brush, where in (("CR6a", BACK, "paintShape", "harder", "tips"), ("CR6b", BACK, "paintShape", "softer", "roots"),
                                             ("CR6c", FRONT, "paintAngle", "harder", "tips")):
            if part not in parts:
                C.R.add(sid, "WARN", "step 6: no part %s" % part)
                continue
            twp = over(C, (ui_q(C, "chains-part-%s-name" % tag(part)) or {}).get("worldBound"))
            click(C, "chains-part-%s-name" % tag(part))
            t = probe(C, "ui.tool")
            mode_note = "toasts over the part's name before its press %s; the tool's mode %s before" % (twp, t.get("mode"))
            if not t.get("running") or t.get("mode") != mode:
                tw = over(C, (ui_q(C, "chains-mode-" + mode) or {}).get("worldBound"))
                click(C, "chains-mode-" + mode)
                C.frames(3)
                mode_note += ", %s after the press on «%s» (toasts over it before the press %s)" % (probe(C, "ui.tool").get("mode"), mode, tw)
            twb = over(C, (ui_q(C, "chains-brush-" + brush) or {}).get("worldBound"))
            click(C, "chains-brush-" + brush)
            mode_note += "; toasts over the brush «%s» before its press %s" % (brush, twb)
            pts = C.call({"cmd": "hair.state", "key": k, "part": part})["particles"]
            pick = pts[-3:] if where == "tips" else pts[1:3]
            flat = [v for p in pick for v in p]
            # the view as the owner turns it (IQ5c's view, which painted 45): at the picked points' mean, from behind her for the back hair, from the front for
            # the front hair, 10 units away, fov 30
            mid = [sum(p[i] for p in pick) / len(pick) for i in range(3)]
            yaw = ((C.call({"cmd": "obj.transform", "key": k}, check=False).get("rot") or [0.0, 0.0, 0.0])[1]) + (180.0 if part == FRONT else 0.0)
            C.call({"cmd": "camera.set", "target": mid, "rot": [10.0, yaw, 0.0], "dist": 10.0, "fov": 30.0}, check=False)
            C.frames(4)
            scr = probe(C, "ui.screen", points=flat)["points"]
            inview = [s_ for s_ in scr if s_.get("inView")]
            if len(inview) < 2:
                C.R.add(sid, "FAIL", "step 6: the %s of %s are not in the view (%s): no stroke" % (where, part, scr))
                continue
            t0v = probe(C, "ui.tool")
            ch, s, v0, v1 = measure(C, lambda: U.drag(C, (inview[0]["x"], inview[0]["y"]), (inview[-1]["x"], inview[-1]["y"]), 12),
                                    lambda: (lambda x: (x.get("strokes"), x.get("colourDigest")))(probe(C, "ui.tool")), lambda x, y: x != y)
            t1 = probe(C, "ui.tool")
            Step(C, sid, "step 6: «%s» %s on the %s of %s" % ("Paint stiffness" if mode == "paintShape" else "Paint movable angle", brush, where, part)).report(
                ch and (t1.get("lastPainted") or 0) > 0 and t1.get("mode") == mode, s, "strokes %s -> %s, painted %s, the overlay's colour digest %s -> %s, claimed %s, refused %s; the tool's mode %s; "
                "the history's top %s; %s" % (t0v.get("strokes"), t1.get("strokes"), t1.get("lastPainted"), t0v.get("colourDigest"), t1.get("colourDigest"), t1.get("claimed"),
                                              t1.get("refused"), t1.get("mode"), (C.call({"cmd": "history"}).get("undo") or [None])[0], mode_note))
        hist = C.call({"cmd": "history"})
        top = (hist.get("undo") or [None])[0]
        if top in ("Paint hair stiffness", "Paint movable angle"):
            # judged by the undo list's length (the strokes share their labels; the dry run 2 of 07:07), the top three labels printed
            ch, s, v0, v1 = measure(C, lambda: C.call({"cmd": "ui.action", "action": "edit.undo"}), lambda: len(C.call({"cmd": "history"}).get("undo") or []),
                                    lambda x, y: y == x - 1)
            Step(C, "CR6d", "step 6: undo a stroke").report(ch, s, "the undo list %s -> %s entries; its top three before %s, after %s" % (
                v0, v1, (hist.get("undo") or [])[:3], (C.call({"cmd": "history"}).get("undo") or [])[:3]))
        else:
            C.R.add("CR6d", "FAIL", "step 6: no stroke to undo (the history's top %s)" % top)
        tl_ = probe(C, "ui.tool")
        if tl_.get("running"):
            click(C, "chains-mode-" + tl_.get("mode"))     # a click on the running mode ends the tool
        sp = save_ui(C, "t74_chainrehearsal_step6")
        paint_in = [e for e in chain_entries(scene_doc(sp))[0].values() if e.get("paint")]
        C.call({"cmd": "ui.action", "action": "file.open", "args": {"path": sp}}, check=False)
        C.frames(30)
        k = next((o.get("key") for o in (C.call({"cmd": "scene"}).get("objects") or []) if o.get("kind") == "chara"), k)
        rows6 = hair_rows(C, k).get("rows") or []
        Step(C, "CR6e", "step 6: saved and loaded").report(bool(paint_in) and all(r.get("active") for r in rows6), 0.0, "entries with paint in the file %d; rows after the load %s" % (
            len(paint_in), [{x: r.get(x) for x in ("part", "active", "findings")} for r in rows6]))
    except Exception as e:
        C.R.add("CR6x", "FAIL", "step 6: exception %s: %s - the later steps go on" % (type(e).__name__, str(e)[:240]))
    # step 7: move while playing (transform.pos: no gizmo route is driven), a pose, a ragdoll and its release, the Timeline's restart
    try:
        c0 = row_of(C, k, BACK).get("carries") or 0
        ch, s, v0, v1 = measure(C, lambda: C.call({"cmd": "obj.transform", "key": k, "pos": [3.0, 0.0, 0.0]}), lambda: row_of(C, k, BACK).get("carries"), lambda x, y: x != y)
        Step(C, "CR7a", "step 7: moved 3 units while playing by transform.pos (obj.transform; the gizmo's drag is not driven by this script)").report(
            ch, s, "carries %s -> %s, the last carry %s" % (c0, v1, row_of(C, k, BACK).get("lastCarry")))
        poses = C.call({"cmd": "pose.list", "limit": 20}, check=False)
        plist = [x for x in poses.get("poses") or [] if x.get("sex") in (None, "female", "any", 1)] or (poses.get("poses") or [])
        if plist:
            p0 = plist[0].get("path")
            before = C.call({"cmd": "hair.state", "key": k, "part": BACK})["particles"]
            ch, s, v0, v1 = measure(C, lambda: C.call({"cmd": "pose.load", "key": k, "path": p0}, check=False), lambda: C.call({"cmd": "hair.state", "key": k, "part": BACK})["particles"],
                                    lambda x, y: max((math.dist(u, w) for u, w in zip(x, y)), default=0) > 0.05)
            Step(C, "CR7b", "step 7: a pose loaded (pose.load %s)" % p0).report(ch, s, "the back hair moved %s" % fmt(max((math.dist(u, w) for u, w in zip(before, v1)), default=0)))
        else:
            C.R.add("CR7b", "WARN", "step 7: no pose to load (pose.list %s)" % bad(poses))
        rg = C.call({"cmd": "ragdoll.build", "key": k}, check=False)
        kn = C.call({"cmd": "ragdoll.knock", "key": k}, check=False)
        C.frames(60)
        rel = C.call({"cmd": "ragdoll.release", "key": k}, check=False) if rg.get("ok") else {}
        C.frames(30)
        rr = row_of(C, k, BACK)
        C.R.add("CR7c", "PASS" if rg.get("ok") and rr.get("active") else "WARN", "step 7: a ragdoll run and released (ragdoll.build %s, ragdoll.knock %s, ragdoll.release %s): the back hair's row after it %s" % (
            rg.get("ok"), kn.get("ok"), rel.get("ok"), {x: rr.get(x) for x in ("active", "particles", "lastCarry")}))
        tl = C.call({"cmd": "timeline.play", "from": 0.0}, check=False)
        C.frames(30)
        C.R.add("CR7d", "INFO", "step 7: the Timeline restarted (timeline.play from 0: %s); the back hair's row %s" % (tl.get("ok"), {x: row_of(C, k, BACK).get(x) for x in ("active", "particles")}))
    except Exception as e:
        C.R.add("CR7x", "FAIL", "step 7: exception %s: %s - the later steps go on" % (type(e).__name__, str(e)[:240]))
    # step 8: the Drape panel drapes the top; does the hair rest on it
    try:
        g0 = row_of(C, k, BACK).get("garments")
        # she is selected first, as the owner clicks her (after step 6's load nothing is selected; the panel lists the selected character's garments)
        select(C, k)
        C.frames(5)
        show_panel(C, "drape.panel", "drape", "drape-make")
        idx = None
        seen = []
        for i in range(16):
            e = ui_q(C, "drape-garment-%d" % i)
            if e is None:
                break
            seen.append(e.get("text") or e.get("tooltip"))
            if TOP_RENDERER in (e.get("text") or "") or TOP_RENDERER in (e.get("tooltip") or ""):
                idx = i
                break
            if idx is None and "top" in ((e.get("text") or "") + " " + (e.get("tooltip") or "")).lower():
                idx = i            # a row named by the part (the renderer's name not shown): the first that names the top
        if idx is None:
            C.R.add("CR8", "FAIL", "step 8: the Drape panel lists no row of %s (its rows %s; the selection %s)" % (
                TOP_RENDERER, seen, C.call({"cmd": "selection"}, check=False).get("selected")))
            return
        tw8 = over(C, (ui_q(C, "drape-garment-%d" % idx) or {}).get("worldBound"))
        click(C, "drape-garment-%d" % idx)
        C.frames(3)
        tw8m = over(C, (ui_q(C, "drape-make") or {}).get("worldBound"))
        ch, s, v0, v1 = measure(C, lambda: click(C, "drape-make"), lambda: any(r.get("renderer") == TOP_RENDERER for r in C.call({"cmd": "cloth.status", "key": k}).get("rows") or []),
                                lambda x, y: x != y, cap=30.0)
        wait_for(C, lambda: not any(r.get("settling") for r in C.call({"cmd": "cloth.status", "key": k}).get("rows") or []), 120, 5)
        C.frames(30)
        st8 = C.call({"cmd": "hair.state", "key": k, "part": BACK})
        g1 = row_of(C, k, BACK).get("garments")
        C.R.add("CR8t", "INFO", "step 8: toasts over the garment's row before its press %s, over «Make cloth» before its press %s" % (tw8, tw8m))
        Step(C, "CR8", "step 8: the top draped through the Drape panel («Make cloth») while the hair is under the new physics").report(
            ch and (g1 or 0) >= 1, s, "the top cloth %s; the garments the back hair meets %s -> %s; points left inside a garment %d; the skinned body %s" % (
                v1, g0, g1, len(st8.get("insideGarment") or []), st8.get("body")))
    except Exception as e:
        C.R.add("CR8x", "FAIL", "step 8: exception %s: %s - the later steps go on" % (type(e).__name__, str(e)[:240]))


def show_panel(C, action, panel, element):
    """A panel shown as the View menu shows it (its action makes a lazy panel at its first show; a second call would collapse the shown tab, so the action
    runs only while the element is not shown), then shown and focused by ui.panel."""
    if not shown(C, element) and action:
        C.call({"cmd": "ui.action", "action": action}, check=False)
        C.frames(3)
    C.call({"cmd": "ui.panel", "panel": panel, "op": "show"}, check=False)
    C.frames(5)


def save_ui(C, name):
    """file.saveAs through the UI action; the saved file copied into the session's folder; its path."""
    r = C.call({"cmd": "ui.action", "action": "file.saveAs", "args": {"name": name}}, timeout=300)
    C.frames(10)
    p = r.get("result")
    if isinstance(p, dict):
        p = p.get("path")
    if not p or not os.path.isfile(str(p)):
        s = C.call({"cmd": "scene.save", "name": name, "overwrite": True, "thumb": "placeholder", "clock": CLOCK}, timeout=600)
        p = s["path"]
    dst = os.path.join(C.out, os.path.basename(str(p)))
    shutil.copyfile(p, dst)
    return dst


def run_r(C):
    frames_off(C)
    C.frames(30)
    guard(C, "CR", rehearsal)


# ---------------------------------------------------------------- reports and main

def write_reports(a, R, exit_code, started):
    n_pass, n_fail, n_warn = R.count("PASS"), R.count("FAIL"), R.count("WARN")
    summary = "SUMMARY: %d PASS, %d FAIL" % (n_pass, n_fail)
    warns = [x["id"] for x in R.items if x["verdict"] == "WARN"]
    lines = [summary, "WARN: %d%s" % (n_warn, (" (" + ", ".join(warns) + ")") if warns else ""),
             "chain_player_check %s%s; exe %s; exit code %d; %.0f s" % ("(--rehearsal) " if a.rehearsal else "", started, a.exe, exit_code, time.perf_counter() - T0)]
    for x in R.items:
        lines.append("%-7s %-4s  %s" % (x["id"], x["verdict"], x["text"]))
    lines.append(summary)
    with open(os.path.join(a.out, "chain_player_report.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(a.out, "chain_player_check.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"started": started, "exe": a.exe, "rehearsal": a.rehearsal, "exitCode": exit_code, "summary": summary, "checks": R.items}, f, ensure_ascii=False, indent=1,
                  default=lambda o: o.hex() if isinstance(o, (bytes, bytearray)) else str(o))


def main(argv):
    for s in (sys.stdout, sys.stderr):
        try:
            s.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError):
            pass
    ap = argparse.ArgumentParser(description="Phase 7.4's player rows: ChainCheck.player (default) and ChainRehearsal.player (--rehearsal). See the module's text.")
    ap.add_argument("--exe", required=True)
    ap.add_argument("--project", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--rehearsal", action="store_true", help="spec 19.9 steps 1-8 through ui.input (ChainRehearsal.player, port 18023)")
    ap.add_argument("--port", type=int, default=None, help="players' bridge port (18022; 18023 with --rehearsal)")
    ap.add_argument("--editor-port", type=int, default=18005)
    ap.add_argument("--timeout-min", type=float, default=None)
    ap.add_argument("--only", default="")
    ap.add_argument("--baseline-exe", default=None, help="the player before 7.4 (Builds\\AppPrev\\HS2Next.exe): IT1b, IS4")
    ap.add_argument("--no-editor", action="store_true")
    ap.add_argument("--pairs", type=int, default=1, help="IT1b: sessions of this build, each between two of the last build")
    ap.add_argument("--rounds", type=int, default=3)
    ap.add_argument("--measure-frames", type=int, default=400)
    ap.add_argument("--steps", type=int, default=600)
    ap.add_argument("--walk-frames", type=int, default=10)
    ap.add_argument("--surface-frames", type=int, default=120)
    ap.add_argument("--gfx", choices=["d3d11", "d3d12"], default=None)
    ap.add_argument("--min-free-gb", type=float, default=8)
    ap.add_argument("--ram-wait-min", type=float, default=10)
    ap.add_argument("--ready-timeout-min", type=float, default=12)
    ap.add_argument("--editor-ready-min", type=float, default=20)
    ap.add_argument("--quiet-cpu", type=float, default=15.0, help="the others' CPU %% over the minute before at or above which a time is not judged")
    ap.add_argument("--probe-dir", default=None, help="Tests\\ChainProbe (default under --project)")
    a = ap.parse_args(argv)
    a.exe, a.project, a.out = os.path.abspath(a.exe), os.path.abspath(a.project), os.path.abspath(a.out)
    a.port = a.port or (18023 if a.rehearsal else 18022)
    a.timeout_min = a.timeout_min or (60.0 if a.rehearsal else 180.0)
    a.probe_dir = os.path.abspath(a.probe_dir or os.path.join(a.project, "Tests", "ChainProbe"))
    if 17322 in (a.port, a.editor_port):
        print("port 17322 is the owner's app: never used", file=sys.stderr)
        return 2
    only = set(x.strip().upper() for x in a.only.split(",") if x.strip())
    a.want = lambda c: not only or c.upper() in only
    a.session_on = lambda letter, ids: not only or letter in only or bool(only & set(i.upper() for i in ids))
    a.counted_only = bool(only) and only <= {"IT1C"}     # IT1c runs only when named (it needs a development player)
    a.only_walks = set(x for x in only if x.startswith("IV1P") and x != "IV1P")
    os.makedirs(a.out, exist_ok=True)
    started = utc_now()
    R = Results()
    deadline = time.time() + a.timeout_min * 60
    exit_code = 0
    live = []
    stop_gate = threading.Event()
    gated = [False]
    ir = {}
    o_late = [0]
    TL.CPU.start()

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
        while not stop_gate.wait(30):
            try:
                games = running_games()
            except Exception:
                continue
            if games:
                gated[0] = True
                stop_all("aborted by the game gate (%s)" % ", ".join(games))
                return

    def gate_stop():
        nonlocal exit_code
        if gated[0] and exit_code == 0:
            R.add("GATE", "WARN", "the game gate fired while no session it stops was live; no further session started")
            exit_code = 3
        return gated[0]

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
        if gate_stop() or exit_code:
            return
        wait_ram()
        if gate_stop():
            return
        if time.time() >= deadline:
            R.add("SETUP" + letter, "FAIL", "session %s not started: past --timeout-min" % letter)
            exit_code = 2
            return
        C = Session(a, R, letter, port, exe)
        C.probe_ok = False
        live.append(C)
        if timing:
            TL.load_line(R, letter)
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
            elif kind != "E":       # the Editor's setup failing leaves IR4 unjudged (a FAIL line) but not the players' sessions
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
                if C.proc is not None:
                    TL.CPU.untrack(C.proc)
                try:
                    check_log(C)
                except Exception as e:
                    R.add("LOG" + letter, "WARN", "player.log not read: %s" % e)
            live.remove(C)

    def ir_body(C):
        def f(c):
            res = ir_session(c, ir["K1"]["names"] if c.letter == "E" and "K1" in ir else None)
            ir[c.letter] = res
            R.add("IR" + c.letter, "PASS" if res["moved"] > BAR["IR2moved"] else "FAIL", "session %s: %s" % (c.letter, ir_line(res)))
        guard(C, "IR" + C.letter, f)

    try:
        if not a.rehearsal:
            jp, jn, jd = TL.judge_selftest()
            R.add("IV1pJ", "PASS" if jp == jn else "FAIL", "the walks' judge self-test of the second clause (the lead's ruling of 2026-11-13; made-up data, no player): %d of %d - %s"
                  % (jp, jn, jd))
            if jp != jn:
                exit_code = 1
        gate_warning = game_processes()[1]
        if gate_warning:
            R.add("GATE", "WARN", gate_warning)
        games = running_games()
        if games:
            R.add("SETUP", "WARN", "the game gate: %s runs; no player row now" % ", ".join(games))
            exit_code = 3
        if a.rehearsal:
            if exit_code == 0:
                session("R", a.port, "U", run_r, timing=True)
        else:
            if a.session_on("K", ["IR2", "IR4"]):
                for letter in ("K1", "K2", "K3"):
                    session(letter, a.port, "AP", ir_body)
            if a.session_on("E", ["IR4"]) and not a.no_editor and "K1" in ir:
                session("E", a.editor_port, "E", ir_body)
            judge_ir(a, R, ir)
            if exit_code == 0 and a.session_on("O", ["IT1", "IT1B"]):
                o_code = 0
                if not a.baseline_exe:
                    R.add("IT1b", "WARN", "no last build (--baseline-exe): not compared")
                else:
                    prev, this = [], []
                    for i in range(a.pairs + 1):
                        if gate_stop():
                            break
                        wait_ram()
                        TL.load_line(R, "Op%d" % (i + 1))
                        rows, c = frames_of(a, R, os.path.abspath(a.baseline_exe), "p%d" % (i + 1), a.port, deadline, live, gated)
                        prev += rows
                        o_code = max(o_code, c)
                        if i < a.pairs:
                            wait_ram()
                            TL.load_line(R, "Oc%d" % (i + 1))
                            rows, c = frames_of(a, R, a.exe, "c%d" % (i + 1), a.port, deadline, live, gated)
                            this += rows
                            o_code = max(o_code, c)
                    if prev and this:
                        d = statistics.median(this) - statistics.median(prev)
                        judged, load = TL.quiet(types.SimpleNamespace(a=a))
                        load = machine(types.SimpleNamespace(a=a))
                        v = ("PASS" if d <= BAR["IT1b"] else "WARN") if judged else "WARN"
                        R.add("IT1b", v, "no chains, the frame (illusion.hs2#10, both targets 44 units away; Tests\\WetProbe's frames-only build; 7.1 EW2's form): this player %.3f ms (%s), "
                              "the last build %.3f ms (%s), alternating %d pair(s): %+.3f ms. Bar +0.05 ms; %s%s" % (statistics.median(this), this, statistics.median(prev), prev, a.pairs,
                                                                                                                d, load, "" if judged else " - under load, not judged"))
                    else:
                        R.add("IT1b", "FAIL", "not judged: frames of this build %s, of the last build %s" % (this, prev))
                    o_late[0] = o_code      # applied at the end, so the sessions after it still run (7.1's EW2 form)
            if exit_code == 0 and a.session_on("B", ["IT1", "IT1A", "IT1C", "IT2", "IT3", "IT4", "IT5", "IT6", "IT7", "IT8", "IT9", "IR5"]):
                session("B", a.port, "B", run_b, timing=True)
            if exit_code == 0 and (a.session_on("V", ["IV1P"]) or bool(a.only_walks)):
                session("V", a.port, "U", run_v)
            if exit_code == 0 and a.session_on("S", ["IS4"]):
                is4(a, R, session)
    except Exception as e:
        R.add("RUN", "FAIL", "%s: %s" % (type(e).__name__, e), traceback=traceback.format_exc(limit=8))
    finally:
        stop_gate.set()
        watchdog.cancel()
        TL.CPU.stop_it.set()
        gate_stop()
        if exit_code == 0 and o_late[0]:
            exit_code = o_late[0]
        if exit_code == 0 and R.count("FAIL"):
            exit_code = 1
        write_reports(a, R, exit_code, started)
        log("SUMMARY: %d PASS, %d FAIL, %d WARN -> exit %d; report %s" % (R.count("PASS"), R.count("FAIL"), R.count("WARN"), exit_code, os.path.join(a.out, "chain_player_report.txt")))
    return exit_code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
