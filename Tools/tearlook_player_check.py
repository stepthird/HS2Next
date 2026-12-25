"""
tearlook_player_check.py - the look of torn clothes in the built app player (Phase 7.3a; the rows TearLookCheck.player and, with --rehearsal,
TearLookRehearsal.player).

Starts the app player itself, several times, and checks over real HTTP from outside the process, in real frames. For QR1 / QR4 it also starts a headless
Unity Editor through Tools\\unity_batch.ps1 (BridgeServe: the app in play mode, Burst's JIT) with the test plugin built against the Editor's own assemblies;
for QW9 / QW2a and QS4 it starts the 73f player (--baseline-exe, Builds\\AppPrev). Python 3.14, standard library only, plus dotnet for the test plugin
Tests\\TearLookProbe. It reuses Tools\\undress_player_check.py's helpers by import, with their probe calls sent to this row's plugin (prefix tearlookplayer.).
Content: the clothed SFW visual targets of Tools\\targets.json and the owner's trial outfit (spec 17.8) on plain rows (Idle_00), judged by numbers; the mosaic
is never turned off; images stay in the player's memory (the probe counts pixels); no image is opened, shown or written.

Usage (the run_tests.ps1 rows call these forms):
    python -I Tools\\tearlook_player_check.py --exe <HS2Next.exe> --project <root> --out <dir> [--port 17950] [--editor-port 17959] [--timeout-min 150]
                                              [--baseline-exe <the 73f player>]                                                (TearLookCheck.player)
    python -I Tools\\tearlook_player_check.py --rehearsal --exe <HS2Next.exe> --project <root> --out <dir> [--port 17950] [--timeout-min 45]
                                                                                                                                (TearLookRehearsal.player)
    more options: --only <sessions or check ids> (E, K, O, B, P, U, S; or QR1, QR4, QW2, QW3, QW4, QW5, QW6, QW7, QW8, QW9, QW10, QG10, QV1P, QS4, QF7, QF8; a walk alone:
                  QV1P1 .. QV1P5, QV1P1P .. QV1P5P), --no-editor, --no-editor-probe, --editor-graphics, --measure-frames 400, --rounds 3, --gpu-rounds 7,
                  --gpu-frames 300, --gfx d3d11 | d3d12, --min-free-gb 8, --ram-wait-min 10, --ready-timeout-min 12, --editor-ready-min 20, --quiet-cpu 15,
                  --fixtures73f <dir>, --ow9-73f 843614, --probe-exe <the probe player with frame timing stats>,
                  --locate walk:moment,... (report only, with --only B)
    -I ignores PYTHONUTF8, so the script sets its own stdout/stderr to UTF-8.

Sessions (one process at a time; players on --port, the Editor on --editor-port; "-batchmode" players have a graphics device, the Editor runs -nographics
unless --editor-graphics, which needs the GPU lock held by the caller):
  K1-K3  -batchmode with the probe: from one state (scene.new, BR-Chan, physics and look off, Idle_00 at time 0 speed 0, floor none, her top o_top_h2main_2_t_a
         by cloth.use and baked), twice each: (QR4a) cloth.damage amount 0.85 seed 0x7A3D0C03 (QR2's heavy set and seed), saved: the tear log's SHA-256
         (section 5, LogSha's bytes), section 7, the `looks` entry's holes and values, the drape blob's SHA; channel 6 through the probe; undone.
         (QR1) cloth.cut line (FrontLine(0, 0.5, 8), seed 31) and cloth.cut hole r 0.15 seed 32 at her top's front particle: channel 6 (the row's stream and
         the mesh's UV6, SHA-256 of the float bytes) and the drape blob; undone. (QR4b) values tearable and tearRuns true (tearRuns is off by default), QR3's
         drag (UndressTest.S03Drag, 1 unit along her forward; radius 0.4, strength 0.8, stepsPer 4, relax false): the drape blob's SHA and its operations' flags
  E      a headless Editor (unity_batch -Method BridgeServe.Run -NoGraphics; the probe through -pluginsDir unless --no-editor-probe): the same, once each,
         with K1's points literally (the line, the hole's point, the drag's path)
  O1, OF, O2  windowed 1920 x 1080, -noUi, Tests\\WetProbe's frames-only build, the frame cap off: (QW9) illusion.hs2#10, both targets 44 units away, no look
         anywhere: the frame (app.perf medians, 7.3's OW1 form); (QW2a) then BR-Chan alone at Z6's view (camera.frame height 11.5, distance 6, yaw 180,
         pitch 0; paused): the frame time (app.perf medians, QW9's method). O1 / O2 the 73f player before and after B, OF this one
  B      windowed 1920 x 1080, -noUi, the probe, the frame cap off, no map, BR-Chan alone from scene.new before every check: QW3, QW4 with QW8, QW5, QW6,
         QW10 with QG10 (a ragdoll built with the floor at her feet), then QV1p (the five walks, both variants)
  P      (--probe-exe) windowed 1920 x 1080, -noUi, the probe, on the probe player of the same HEAD with frame timing stats on (Builds\\AppProbe73aT): QW2b, QW2c
  U      windowed 1920 x 1080 with the UI, the probe, the frame cap off, BR-Chan added by the UI's op (ui.action add.female: the app's defaults) and still;
         «Make cloth», «Heavy» and «Quick tear» through ui.input on the Drape panel: QW7; then (the owner's trial fix F1) from scene.new each: QF7 on her top,
         QF8 on the trial jacket (session R's form: the owner's content roots, BR-Chan dressed in the trial outfit by chara.edit.item, the probe for reads only)
  S      QS4: S1 this player (-batchmode + the probe) makes on BR-Chan's real top a damage set (cloth.damage 0.5 seed 7), small holes (cloth.holes), look
         values (cloth.look) and weak spots (StudioOps.UndressWeakSpots through the probe: no command paints them), saves; S2 the 73f player (-batchmode,
         no plugin) opens it, drags the top (DK1's cloth.drag), saves; S3 this player opens that file; S4 this player (-batchmode, no plugin) opens and saves
         each of T0's nine 73f files (thumb keep, their clock)
  R      (--rehearsal only) windowed with the UI, the owner's mods (the settings' content roots), the probe for reads only: QP11
Checks (spec 17.2 / 17.3 with the lead's rulings; terms set before any result; a time over its bar is WARN, never FAIL, except QW7f (the one-second
rule: over 1 s on a quiet machine is a FAIL to the lead); a time read while the other processes' CPU load over the minute before is above --quiet-cpu
(15 %) is a WARN "under load, not judged"; LOAD lines print it at every timing session):
  QR4    QR4a / QR4b over K1-K3 x 2: one log SHA, one section 7, one set of holes (QR4a); one drape SHA (QR4b); QR4K<n> each process's two equal; QR4j the Editor
         against K1 when bones.dump agrees on every input bone (7.1 EK4's rule): equal PASS, inputs differ or no Burst WARN, a difference WARN (named finding)
  QR1    channel 6 of the cut state and of the damage state equal over K1-K3 x 2 (the row's stream SHA; the mesh's UV6 front half equal to it); Present: the mesh
         differs from the source (torn, more vertices) and channel 6 holds vertices under the far value; QR1j the Editor against K1 (as QR4j; WARN not read when
         the Editor's probe did not load or had no graphics device)
  QW9    (O) no look anywhere: this player's frame against the 73f player's (median of O1 + O2): <= +0.05 ms
  QW2a   (O) the mark on no material against the 73f player at Z6's view: frame time (app.perf median) <= +0.05 ms
  QW2b   (P) at Z6's view: one small hole (r 0.05) on each of BR-Chan's worn clothes renderers at a point facing away from the view and at least 0.3 behind her
         hips' plane (out of the view's sight), against no hole (the entries undone, so no mark and no look copy): GPU (FrameTimingManager) median of
         --gpu-frames after 30, alternated rounds (--gpu-rounds, median of the rounds' differences) <= +0.05 ms; the clothes' share of the frame printed
  QW2c   (P) the same with 64 holes on each marked garment, none in view: <= +2.5 ms (the lead's ruling of 2026-11-13 after the first quiet read: the spec's
         0.11 ms estimate was wrong, a garment's pixel pays about 0.021 ns for each hole that garment holds; a guard against getting worse; named finding QN17);
         QW2c16 (INFO) a point at 16 holes a garment between them; each prints her clothes' px, ns a pixel for each hole of its garment and us a hole held per
         MP, QW2c the line through the points
  QW3a   (all sessions) the pipeline warm-up: player.log's "[app] pipeline: N ms" (Z6's WarmUp read), the median of this player's warm windowed starts
         (OF, B, U): <= 400 ms; QW3b (B) the first mark of the process (one small hole on her top, not cloth): the largest frame dt of the 12 frames from the
         first frame that ends with the mark on: <= 12 ms (Z6 P2's form); the recorder's counters of that frame, the one before and the next printed. QW3c
         (INFO, no bar) after it, warm: a first hole on a fresh BR-Chan whose cloth block is empty (the hole makes her cloth state) against one whose bottom was
         made cloth first, three alternated pairs: the mark frame's ms and the next dt, the medians' difference = the state's share (the lead's ask, 05:4x)
  QW4    (B) the look's derivation (ClothLook.Row.DeriveMs) against the instance's rebuild (ClothInstance.Rebuild() timed by the probe: the product keeps no
         rebuild timer): her top after a heavy set at «Bold»: <= 0.5 x the rebuild; at the widest values (frayWidth 0.3, ragged 0.15, edgeBand 0.05, frayHems):
         <= the rebuild; QW4L a load's derivation for a cut of about 100 splits (FrontLine(0, 0.6, 10) on her bottom): <= 5 ms; the heavy click's derivations
         per frame printed beside the frames' LateUpdate times
  QW5    (B) a shot's garment rays on one character (ClothShotHoles.LastShotMs with RayMs 100 so the whole shot runs in its frame; 15 fx.shoot through her
         chest, no ragdoll, a new frame each): the median <= 10 ms
  QW6    (B) the reveal of one character (ClothMasks.LastMs of the refresh after a hole on her top, settled first, with the masks at coverage, 7 holes undone
         and redone): the median <= 40 ms; the body's upper switch reveals more vertices with the hole than before it and the same count again after each
         undo, its state unchanged (Coverage.Upper.Revealed / State; game on her own top, which carries no game body mask); a shot's coalesced reveal
         printed (QN15)
  QW7    (U) «Quick tear» at 85 % through the panel on her top made cloth by «Make cloth»: the click to the entry <= 3 s (placeholder: the lead restates it);
         QW7f the first visible change (the drawn triangles or the operations) within 1 s (a FAIL when over on a quiet machine, the one timed FAIL); the
         click's stamps by part (R3's record) and the frames' longest printed
  QF7    (U; the owner's trial fix F1, the lead's rulings R1 / R2 of 2026-11-13; terms set before the first run) on BR-Chan's top through the panel: «Make cloth»,
         «Quick tear» at the default «Damage» 50 %: after its entry frayHems false and no hem vertex far from every tear holds a channel-6 distance under the
         far value (tearlookplayer.hemsfar; Present: one entry «Quick tear», operations > 0, far hem vertices > 0, «Damage» 0.5); QF7c the control: the switch
         «Fray the hems» through the panel -> frayHems true, HemsFrayed > 0, far hem vertices under the far value > 0; QF7m «Mend all tears» through the panel ->
         one entry «Mend tears», operations 0, small holes 0, frayHems false, no look row
  QF8    (U) the same on the trial jacket (BR-Chan dressed in the trial outfit; a missing mod: WARN "development input absent")
  QF11   (U, inside QF7; QF11t inside QF8; the owner's trial fix F3, the lead's rulings of 2026-11-14) after that «Quick tear» the edge band is 0: stored nowhere,
         the row's band 0, every marked material's _HS2TearRag.w 0; QF11c / QF11tc the control: the slider «Edge band» raised through the panel sets it (the
         same value > 0 stored, in the row and on the materials); then taken back by cloth.look so QF7c / QF7m read what they always read
  QW8    (B) memory: QW8a a look copy (her top, not cloth, one small hole) <= the source mesh's bytes + 16 B a vertex; QW8b the torn instance with channel 6
         (QW4L's cut: ClothInstance.Bytes + the stream's and UV6's bytes) <= 1.1 x 7.3's OW9 (843,614 B, UndressCheck.player of run 20261116-0146, commit b252ed1b)
  QW10   (B) a 3-second burst at 20 shots a second (the probe fires by real time) at the chest of her running ragdoll, studio.shotHoles on against off in three
         alternated pairs: the frames' p95 <= +1.5 ms; QW10p by parts (rays, block edit, the look's derivations, the reveals) against the lead's targets (print)
  QG10   (B) the on rounds: one skinned read a renderer a frame, no frame's garment rays over RayMs plus its longest test, every crossing's hole made (none
         dropped or refused, each shot at most ceil(n / 2) + 1 frames late), holes >= 30
  QV1p   (B) the walks of 12.2 in real frames, 20 moments each, images in memory, both variants (plain cloth.use; the panel's «Make cloth»): QV1p1 a frayed tear
         over the protected region, QV1p2 a hole with the heavy set's flapped hole, QV1p3 three heavy sets, QV1p4 shot holes (still, then a ragdoll), QV1p5 the
         taken-off top and a bake; each moment v / c / m (7.3's OV1p judge, 73f's seeds); per walk >= 17 of 20 judged with >= 10 v, markers 0, a control in every
         v moment; a short moment is a WARN line QV1p<n>S to the lead at once. QV1p3 and QV1p4 (the lead's ruling of 2026-11-13: their openings show the member
         in footprints under 150 px by design): >= 17 judged and >= 10 moments with a footprint over 0 px (least / median / largest printed), markers 0, (b) judged
         in the moments at 150 px if any, else information
  QS4    S1-S3: `looks`, HNCS section 7 and HNCG section 6 of the 73f save byte-equal to S1's; S3: the tears replay (cloth.tears operations, no
         cloth.tearMismatch), the groups and flags of 9.6 as S1's (the probe's log); Present: the 73f drag moved >= 1 and S1's weak spots
         painted (opOk, value > 0). QS4b S4: every zip entry of each 73f file saved again byte-equal, scene.json equal when nodes/*/chara/look is left out
         (the head look runs after a load; T0's README)
  QP11   (--rehearsal) spec 17.8 steps 1-6 once through ui.input and ui.state on the trial outfit (lines QP11.<step><x>): each press's visible change measured
         (a change within 1 s; the numbers moved: triangles, operations, holes, the look's pixels in memory); a step that changes nothing is a FAIL line (to the
         lead); one later than the one-second rule is a WARN; a missing mod is a WARN "development input absent"; step 3's shares printed, not judged;
         QP11.3g (restated by the lead after the trial fix F1): «Fine» on the skirt, then «Same look for all garments»: one entry, every clothes garment holds
         the skirt's nine copied values; QP11.3g2 the same button again makes no entry; then both entries undone for steps 4-6
  LOAD<s> the free RAM and the CPU load over the minute before, at the start of every timing session
Outputs:
  <out>\\tearlook_player_report.txt  first and last line "SUMMARY: N PASS, M FAIL", second line "WARN: K (ids)", then one line per check
  <out>\\tearlook_player_check.json  details of every check
  <out>\\<session>\\player.log, userdata\\
Exit code: 0 every check passed (WARN allowed), 1 a check failed, 2 setup error, 3 aborted by the game gate.
Ports: 17950 (players), 17959 (the Editor). Always 127.0.0.1, never localhost.
"""
import argparse
import collections
import ctypes
import hashlib
import json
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
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)        # python -I does not add the script's folder
from constraint_player_check import (Abort, Results, SetupError, free_gb, game_processes, guard, log, move_aside, port_listeners, running_games,  # noqa: E402
                                     target_rel, CREATE_NO_WINDOW, T0)
from wet_player_check import ROW_IDLE, frame_ms, kill, new_map, stop, two, utc_now  # noqa: E402
from wet_player_check import Session as WetSession, start as wet_start  # noqa: E402
from cloth_player_check import NOT_INPUTS, bone_diffs, bones_of, key_of, wait_ready, check_log, kill_editor, stop_editor  # noqa: E402
from drape_player_check import Session, bad, drag_request, med, pct  # noqa: E402
import undress_player_check as U  # noqa: E402


# ---------------------------------------------------------------- the walks' (b) term: the second clause (the lead's ruling of 2026-11-13, after a result)

def mosaic_covered(changed, on, blk):
    """A seeded px (or a px of their dilation) is covered when its colour changed between the pass off and on (clause 1), or when its colour with the pass on
    equals its block's mosaic colour and that block changed (clause 2): at least half of the block's px changed and all of them to one colour. Colours are the
    capture's half-float bits (RGBAHalf; the pass writes one value a block), compared exactly. Returns (covered, clause 1 / 2 / 0)."""
    if changed:
        return True, 1
    cols = (blk or {}).get("colours") or []
    if blk and (blk.get("changed") or 0) * 2 >= max(1, blk.get("px") or 0) and len(cols) == 1 and list(on or []) == list(cols[0]):
        return True, 2
    return False, 0


def judge_selftest():
    """The positive control of the corrected term on made-up data (no player): (i) a seeded px showing its changed block's single colour -> covered; (ii) a
    seeded px in a block of which nothing changed -> not covered; (iii) a seeded px whose colour differs from its changed block's colour -> not covered; (iv) a
    changed px -> covered. Returns (passed, of, detail)."""
    a, b = [15000, 15100, 13000, 15360], [15001, 15100, 13000, 15360]
    cases = (("(i) the block's colour in a changed block", mosaic_covered(False, a, {"px": 100, "changed": 99, "colours": [a]})[0], True),
             ("(ii) a block of which nothing changed", mosaic_covered(False, a, {"px": 100, "changed": 0, "colours": []})[0], False),
             ("(iii) another colour than its changed block's", mosaic_covered(False, b, {"px": 100, "changed": 99, "colours": [a]})[0], False),
             ("(iv) a changed px", mosaic_covered(True, b, None)[0], True))
    ok = [c for c in cases if c[1] == c[2]]
    return len(ok), len(cases), "; ".join("%s: %s (want %s)" % c for c in cases)


def judge_correct(row):
    """A moment's (b) counts by both clauses: the probe counts clause 1 and lists the px the pass left unchanged with their blocks; clause 2 is decided here.
    The counts of clause 1 stay beside (seededCovered1, seededDilatedCovered1); clause2 / clause2Dil are the px clause 2 counted."""
    s = row.get("seeds")
    if not isinstance(s, dict) or s.get("seededPx") is None or "seededUnchanged" not in s:
        return row
    blocks = s.get("blocks") or {}

    def blk(q):
        return blocks.get("%d,%d" % tuple(q["block"]))
    c2 = sum(1 for q in s.get("seededUnchanged") or [] if mosaic_covered(False, q.get("on"), blk(q))[1] == 2)
    d2 = sum(1 for q in s.get("dilatedUnchanged") or [] if mosaic_covered(False, q.get("on"), blk(q))[1] == 2)
    s["seededCovered1"], s["seededDilatedCovered1"] = s.get("seededCovered"), s.get("seededDilatedCovered")
    s["seededCovered"] = (s.get("seededCovered") or 0) + c2
    s["seededDilatedCovered"] = (s.get("seededDilatedCovered") or 0) + d2
    s["clause2"], s["clause2Dil"] = c2, d2
    return row


_moment_probe = U.moment


def _moment_judged(C, label, **kw):
    return judge_correct(_moment_probe(C, label, **kw))


U.moment = _moment_judged


def clause2_line(rows):
    """The walk's line's addition and whether it fails: the px clause 2 counted; more than 2 in one moment is a FAIL (then it is no coincidence of one px)."""
    per = [((r.get("seeds") or {}).get("clause2") or 0) for r in rows]
    dil = sum(((r.get("seeds") or {}).get("clause2Dil") or 0) for r in rows)
    most = max(per or [0])
    return ("; the second clause (the lead's ruling of 2026-11-13: a px showing its changed block's single mosaic colour counts covered): %d seeded px in %d moment(s), "
            "the most in one moment %d (bar 2), %d px of the dilation" % (sum(per), sum(1 for x in per if x), most, dil)), most > 2

BAR = {"QW9": 0.05, "QW2a": 0.05, "QW2b": 0.05, "QW2c": 2.5, "QW3a": 400.0, "QW3b": 12.0, "QW4bold": 0.5, "QW4wide": 1.0, "QW4load": 5.0, "QW5": 10.0,
       "QW6": 40.0, "QW7": 3.0, "QW7first": 1.0, "QW8vertex": 16.0, "QW8torn": 1.1, "QW10": 1.5, "second": 1.0}
CLOCK = "2026-11-12T00:00:00Z"            # T0's fixtures' save clock (their README); every save of this row uses it
TOP_PART, BOTTOM_PART, INNER_BOTTOM, INNER_TOP = "clothes:top", "clothes:bottom", "clothes:innerBottom", "clothes:innerTop"
TOP_RENDERER, BOTTOM_RENDERER = "o_top_h2main_2_t_a", "o_bot_h2mcon_a"
GUID = "stp3.test.tearlookplayerprobe"
PREFIX = "tearlookplayer."
PROBE_DIR, PROBE_PROJ = os.path.join("Tests", "TearLookProbe"), "TearLookPlayerProbe.csproj"
HEAVY, MEDIUM, SEED_HEAVY = 0.85, 0.5, 0x7A3D0C03     # QR2's heavy set and its seed (TearLookTest_Damage.cs DmSeedC)
QR1_LINE, QR1_LINE_SEED, QR1_HOLE_R, QR1_HOLE_SEED = (0.0, 0.5, 8), 31, 0.15, 32
CUT100 = (0.0, 0.6, 10)          # 7.3's OW8 / OW9 line: FrontLine(0, 0.6, 10) on her bottom (151 splits in the 73f player)
WIDEST = {"frayWidth": 0.3, "ragged": 0.15, "edgeBand": 0.05, "frayHems": True}   # spec 7.4's limits: R = 3 fray + 2 ragged + band = 1.25, DMax 1.30
SHOT_R = 0.05                    # a shot hole's radius at studio.shotHoleSize 5 mm (ClothShotHoles.Size = mm x 0.01)
Z6_VIEW = {"height": 11.5, "dist": 6.0, "yaw": 180.0, "pitch": 0.0}
QS4_DAMAGE, QS4_SEED = 0.5, 7    # C54's medium click (seed 7): 1 rip, 2 tears, 1 mesh hole, 6 small holes, frayed hems
QS4_LOOK = {"frayWidth": 0.06, "edgeTint": -0.2, "threads": 0.8}
QS4_FIXTURES = ("t73a_t0_f0_control", "t73a_t0_f1_quick", "t73a_t0_f1p_quick_make", "t73a_t0_f2_quick_grab", "t73a_t0_f3a_cut_line", "t73a_t0_f3b_cut_line_hole",
                "t73a_t0_f3c_cut_line_hole_tear", "t73a_t0_f4_stretch", "t73a_t0_fx_nocloth")
OW9_73F = 843614                 # 7.3's OW9 "native bytes torn" in the player (UndressCheck.player of run 20261116-0146, commit b252ed1b:
#                                  Spike\out\tests\20261116-0146\UndressCheck.player__undress_player_report.txt)
OV_MOMENTS, OV_FRAMES = U.OV_MOMENTS, U.OV_FRAMES       # 20 moments a walk, 8 stepped frames apart (7.3's player walks; spec 12.2: >= 17 of 20, >= 10 v)
QV2_SEEDS, QV3_SEED = tuple(range(7302, 7314)), 7303  # MosaicTest_TearLook.cs's heavy sets (QV2: the plain variant takes the first seed naming no place)
NO_FLAP_PLACE = "no place for a hole with flaps"          # cloth.damage's named warning (the lead's 21:58 ruling)


# ---------------------------------------------------------------- the machine's load (the minute before; our own processes counted apart)

class _FT(ctypes.Structure):
    _fields_ = [("lo", ctypes.c_ulong), ("hi", ctypes.c_ulong)]


def _ft(x):
    return (x.hi << 32) | x.lo


class CpuWatch(threading.Thread):
    """GetSystemTimes every 2 s and the CPU times of the processes this script started (and its own): over a window, the machine's busy share and the
    share of everything else ("others": what the rule 'CPU under 15 % for the minute before' is about while our player runs)."""

    def __init__(self):
        super().__init__(daemon=True)
        self.samples = collections.deque(maxlen=200)       # (time, total, busy, ours) deltas since the previous sample
        self.handles = {}                                  # pid -> (handle, last cpu)
        self.lock = threading.Lock()
        self.stop_it = threading.Event()
        self.prev = None

    @staticmethod
    def _system():
        i, k, u = _FT(), _FT(), _FT()
        ctypes.windll.kernel32.GetSystemTimes(ctypes.byref(i), ctypes.byref(k), ctypes.byref(u))
        idle, kern, user = _ft(i), _ft(k), _ft(u)
        return kern + user, kern + user - idle              # kernel time includes idle

    @staticmethod
    def _proc(handle):
        c, e, k, u = _FT(), _FT(), _FT(), _FT()
        if not ctypes.windll.kernel32.GetProcessTimes(ctypes.c_void_p(handle), ctypes.byref(c), ctypes.byref(e), ctypes.byref(k), ctypes.byref(u)):
            return None
        return _ft(k) + _ft(u)

    def track(self, proc):
        h = getattr(proc, "_handle", None)
        if h:
            with self.lock:
                self.handles[proc.pid] = (int(h), self._proc(int(h)) or 0)

    def untrack(self, proc):
        with self.lock:
            self.handles.pop(getattr(proc, "pid", None), None)

    def _ours(self):
        own = self._proc(ctypes.windll.kernel32.GetCurrentProcess()) or 0
        d = 0
        with self.lock:
            for pid, (h, last) in list(self.handles.items()):
                v = self._proc(h)
                if v is not None:
                    d += max(0, v - last)
                    self.handles[pid] = (h, v)
        return own, d

    def run(self):
        while not self.stop_it.is_set():
            try:
                total, busy = self._system()
                own, d = self._ours()
                if self.prev is not None:
                    pt, pb, po = self.prev
                    self.samples.append((time.time(), total - pt, busy - pb, max(0, own - po) + d))
                self.prev = (total, busy, own)
            except Exception:
                pass
            self.stop_it.wait(2.0)

    def window(self, seconds=60.0):
        """(machine %, others %, seconds covered) over the last window."""
        now = time.time()
        s = [x for x in list(self.samples) if now - x[0] <= seconds]
        tot = sum(x[1] for x in s)
        if tot <= 0:
            return None, None, 0.0
        busy, ours = sum(x[2] for x in s), sum(x[3] for x in s)
        return 100.0 * busy / tot, 100.0 * max(0, busy - ours) / tot, (now - s[0][0] + 2.0) if s else 0.0

    def wait_history(self, seconds=58.0, cap=70.0):
        end = time.time() + cap
        while time.time() < end and self.window(seconds)[2] < seconds:
            time.sleep(1.0)


CPU = CpuWatch()


def load_line(R, letter):
    """LOAD<s>: the free RAM and the CPU load over the minute before the session starts (the machine's and the others' without this script's processes)."""
    CPU.wait_history()
    g = free_gb()
    m, o, cov = CPU.window()
    R.add("LOAD" + letter, "PASS", "at the start of session %s: free RAM %s GB; CPU over the %.0f s before: the machine %s %%, without this row's processes %s %%"
          % (letter, "?" if g is None else "%.1f" % g, cov, "?" if m is None else "%.1f" % m, "?" if o is None else "%.1f" % o), freeGb=g, cpu=m, cpuOthers=o)


def quiet(C):
    """(judged, text): the others' CPU over the minute before is at or under --quiet-cpu."""
    m, o, cov = CPU.window()
    if o is None:
        return True, "CPU not read"
    return o <= C.a.quiet_cpu, "CPU over the %.0f s before: others %.1f %%, the machine %.1f %%" % (cov, o, m)


def timed_verdict(C, present, ok):
    """FAIL without the Present term; a time under load is a WARN 'under load, not judged'; otherwise PASS within the bar, WARN over it."""
    judged, load = quiet(C)
    if not present:
        return "FAIL", load
    if not judged:
        return "WARN", "under load, not judged (%s)" % load
    return ("PASS" if ok else "WARN"), load


# ---------------------------------------------------------------- the probe: this row's plugin, and 7.3's helpers pointed at it

def probe(C, cmd, **args):
    return C.call(dict(args, cmd=PREFIX + cmd), timeout=300)


def rec_off(C):
    C.call({"cmd": PREFIX + "rec", "on": False}, check=False)


# 7.3's helpers (state, garment, pick, frontline, use, idle, ui_add, press, element, make_cloth, spot, screen, tool_mode, watched, walk_char, moment, ...)
# read through U.probe and U.rec_off: they run on this row's plugin, whose commands keep 7.3's names and arguments under the prefix tearlookplayer.
U.probe = probe
U.rec_off = rec_off
state, garment, pick, frontline, use, idle, still, wait_for, now, top_label = U.state, U.garment, U.pick, U.frontline, U.use, U.idle, U.still, U.wait_for, U.now, U.top_label
rec_take, ui_in, pt, key_ev, press, element, garment_row, panel_shown = U.rec_take, U.ui_in, U.pt, U.key_ev, U.press, U.element, U.garment_row, U.panel_shown


def rec_on(C, key="", part="", renderer="", look=False, gpu=False):
    return probe(C, "rec", on=True, key=key, part=part, renderer=renderer or "", look=look, gpu=gpu)


def look_of(C, k, part, renderer=None):
    return probe(C, "look", key=k, part=part, renderer=renderer or "")


def frames_off(C):
    probe(C, "frames", vsync=0, fps=-1)


def ms_of(ticks, freq):
    return ticks * 1000.0 / freq if freq else 0.0


def undo_n(C, n, label=None):
    """Undoes n entries (each must be label when given); returns the labels."""
    if n <= 0:
        return []
    r = C.call({"cmd": "undo", "n": n})
    labels = r.get("labels") or []
    if label and any(x != label for x in labels):
        C.call({"cmd": "redo", "n": len(labels)}, check=False)
        raise RuntimeError("undo expected %d x %s, found %s (redone)" % (n, label, labels))
    return labels


def redo_n(C, n, label=None):
    if n <= 0:
        return []
    r = C.call({"cmd": "redo", "n": n})
    labels = r.get("labels") or []
    if label and any(x != label for x in labels):
        raise RuntimeError("redo expected %d x %s, found %s" % (n, label, labels))
    return labels


def undo_top(C):
    lab = top_label(C)[0]
    if lab:
        U.undo(C, lab)
    return lab


def fresh_chara(C, physics=False):
    """scene.new and BR-Chan alone (physics and look off unless physics, Idle_00 at time 0 speed 0, floor none): the start of every B check."""
    C.call({"cmd": "scene.new"})
    k = key_of(C.call({"cmd": "chara.load", "path": target_rel(C, "female"), "sex": "female"}, timeout=300))
    C.call({"cmd": "chara.motion", "key": k, "physics": physics, "look": physics})
    C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=0.0))
    C.call({"cmd": "cloth.set", "scope": "scene", "values": {"floor": "none"}})
    C.frames(10)
    # (T's dry run dryB, 2026-11-13) a windowed player may still be building her when the first garment command comes ("is not built (unavailable)"): wait
    # until a garment command answers (cloth.holes' list on her top), at most 120 s
    if not wait_for(C, lambda: C.call({"cmd": "cloth.holes", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER}, check=False).get("ok"), 120, 2):
        raise RuntimeError("BR-Chan was not built within 120 s")
    C.key_a = k
    return k


def clothes_rows(C, k):
    """Her worn clothes renderers that can carry a small hole (cloth.parts: part clothes:*, a skinned renderer whose mesh can be read)."""
    return [(p["part"], p["renderer"]) for p in C.call({"cmd": "cloth.parts", "key": k})["parts"]
            if (p.get("part") or "").startswith("clothes:") and p.get("renderer") and p.get("readable")]


def bones(C, k, names):
    return probe(C, "bones", key=k, names=names)


def chest_line(C, k, back=2.0, front=6.0, off=(0.0, 0.0)):
    """A shot through her chest (cf_J_Spine02) from front units in front of her to back units behind her; off = (right, up) offsets."""
    b = bones(C, k, ["cf_J_Spine02"])
    c, f = b["cf_J_Spine02"], b["forward"]
    fl = (f[0] ** 2 + f[2] ** 2) ** 0.5 or 1.0
    fwd = [f[0] / fl, 0.0, f[2] / fl]
    right = [fwd[2], 0.0, -fwd[0]]
    p = [c[i] + right[i] * off[0] + (off[1] if i == 1 else 0.0) for i in range(3)]
    return [p[i] + fwd[i] * front for i in range(3)], [p[i] - fwd[i] * back for i in range(3)]


# ---------------------------------------------------------------- the test plugin and the players

def build_probe(a, out, managed=None):
    """Tests\\TearLookProbe against the player's own Managed folder (or the given one), into <out>\\plugins\\<guid>. Returns the plugins folder."""
    managed = managed or os.path.join(os.path.dirname(a.exe), "HS2Next_Data", "Managed")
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


def editor_managed(a, out):
    """The Editor's assemblies for the probe: the player's Managed folder with Library\\ScriptAssemblies copied over it (the Editor's compile of the tree)."""
    m = os.path.join(out, "editor_managed")
    os.makedirs(m, exist_ok=True)
    src = os.path.join(os.path.dirname(a.exe), "HS2Next_Data", "Managed")
    for name in os.listdir(src):
        if name.lower().endswith(".dll"):
            shutil.copyfile(os.path.join(src, name), os.path.join(m, name))
    sa = os.path.join(a.project, "Library", "ScriptAssemblies")
    for name in os.listdir(sa):
        if name.lower().endswith(".dll"):
            for i in range(5):
                try:
                    shutil.copyfile(os.path.join(sa, name), os.path.join(m, name))
                    break
                except OSError:
                    time.sleep(2.0)
            else:
                raise SetupError("could not copy %s from Library\\ScriptAssemblies over the player's Managed after 5 attempts" % name)
    return m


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
        plugins = build_probe(a, C.out, os.path.join(os.path.dirname(C.exe), "HS2Next_Data", "Managed"))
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
    CPU.track(C.proc)
    wait_ready(C, t0, min(deadline, t0 + a.ready_timeout_min * 60), logf, endpoint=ep)
    C.probe_ok = kind != "A" and bool(C.call({"cmd": PREFIX + "now"}, check=False).get("t"))


def start_editor(C, deadline):
    """A headless Editor serving the app (BridgeServe) through unity_batch, which takes the Unity lock and the free-RAM wait; the probe through -pluginsDir
    (built against the Editor's assemblies) unless --no-editor-probe; -nographics unless --editor-graphics."""
    a = C.a
    os.makedirs(C.out, exist_ok=True)
    busy = port_listeners(C.port)
    if busy:
        raise SetupError("port %d is already in use (PID %s)" % (C.port, ", ".join(map(str, sorted(busy)))))
    env = dict(os.environ)
    env["HS2NEXT_PRIVATE_OFF"] = "1"
    margs = "-serveMinutes,%d,-bridgePort,%d" % (int(a.editor_ready_min + 20), C.port)
    if a.editor_probe:
        env.pop("HS2NEXT_NO_PLUGINS", None)
        plugins = build_probe(a, C.out, editor_managed(a, C.out))
        margs += ",-pluginsDir," + plugins
    else:
        env["HS2NEXT_NO_PLUGINS"] = "1"
    console = os.path.join(C.out, "unity_batch.console.txt")
    args = ["pwsh", "-NoProfile", "-NonInteractive", "-File", os.path.join(C.project, "Tools", "unity_batch.ps1"), "-Method", "BridgeServe.Run", "-NoQuit"]
    if not a.editor_graphics:
        args.append("-NoGraphics")
    args += ["-SkipOfflineCompile", "-StallMin", "0", "-LogName", "t73a_tearlookcheck_editor", "-TimeoutMin", str(int(a.editor_ready_min + 25)), "-MethodArgs:" + margs]
    C.info["commandLine"] = args
    log("session E: starting a headless Editor: %s" % subprocess.list2cmdline(args))
    t0 = time.time()
    C.console = open(console, "w", encoding="utf-8")
    C.proc = subprocess.Popen(args, cwd=C.project, env=env, stdin=subprocess.DEVNULL, stdout=C.console, stderr=subprocess.STDOUT, creationflags=CREATE_NO_WINDOW)
    C.pid = C.proc.pid
    wait_ready(C, t0, min(deadline, t0 + a.editor_ready_min * 60), console)
    C.probe_ok = a.editor_probe and bool(C.call({"cmd": PREFIX + "now"}, check=False).get("t"))
    C.R.add("SETUPEP", "PASS" if C.probe_ok or not a.editor_probe else "WARN", "the Editor's probe %s (-pluginsDir; built against Library\\ScriptAssemblies over the player's "
            "Managed); graphics %s" % ("answers" if C.probe_ok else ("not asked (--no-editor-probe)" if not a.editor_probe else "DID NOT ANSWER: channel 6 is not read there"),
                                       "a device (--editor-graphics)" if a.editor_graphics else "none (-nographics)"))


def pipeline_ms(C):
    """player.log's "[app] pipeline: N ms" (the shader set's warm-up stage, Z6's WarmUp read), or None."""
    path = os.path.join(C.out, "player.log")
    try:
        with open(path, encoding="utf-8", errors="replace") as f:
            for line in f:
                m = re.match(r"\[app\] pipeline: (\d+) ms", line.strip())
                if m:
                    return int(m.group(1))
    except OSError:
        pass
    return None


# ---------------------------------------------------------------- the saved scene: cloth blocks, drape and definition blobs, looks

def sections_of(data, magic):
    """An HNCS (version 2) or HNCG blob's sections {id: payload}; HNCS version 1 holds the offsets only (id 1). HNCG skips its key."""
    if data[:4] != magic:
        raise RuntimeError("no %s blob" % magic.decode())
    version = struct.unpack_from("<H", data, 4)[0]
    if magic == b"HNCS":
        n = struct.unpack_from("<I", data, 8)[0]
        if version == 1:
            return version, n, {1: data[12:12 + 12 * n]}
        count = struct.unpack_from("<H", data, 6)[0]
        pos = 12
    else:
        count = struct.unpack_from("<H", data, 6)[0]
        klen = struct.unpack_from("<I", data, 8)[0]
        n = json.loads(data[12:12 + klen].decode("utf-8")).get("vertices")
        pos = 12 + klen
    secs = {}
    for _ in range(count):
        sid, length = struct.unpack_from("<HI", data, pos)
        secs[sid] = data[pos + 6:pos + 6 + length]
        pos += 6 + length
    return version, n, secs


def tags_of(p):
    """HNCS section 7 (the operations' groups and flags): [(group, flags)] or None."""
    if not p:
        return None
    ver, count = struct.unpack_from("<HI", p, 0)
    return [struct.unpack_from("<IB", p, 6 + 5 * i) for i in range(count)] if ver == 1 else {"version": ver}


def sha(b):
    return hashlib.sha256(b).hexdigest() if b is not None else None


def scene_cloth(path):
    """A saved scene's cloth: per character node its `looks` entries and per garment entry its drape and definition blobs, parsed; each blob's SHA-256
    checked against its name (res/<sha256>.bin)."""
    out = {"looks": [], "garments": []}
    with zipfile.ZipFile(path) as z:
        doc = json.loads(z.read("scene.json").decode("utf-8"))

        def blob(name):
            data = z.read(name)
            h = sha(data)
            if not name.endswith(h + ".bin"):
                raise RuntimeError("%s: the blob's SHA-256 is %s" % (name, h))
            return data, h

        def walk(o):
            if isinstance(o, dict):
                if isinstance(o.get("looks"), list):
                    out["looks"].extend(o["looks"])
                if "part" in o and "renderer" in o and ("drape" in o or "def" in o or "grabs" in o):
                    row = {"part": o["part"], "renderer": o["renderer"], "values": o.get("values"), "grabs": o.get("grabs") or []}
                    if o.get("drape"):
                        data, h = blob(o["drape"])
                        ver, n, secs = sections_of(data, b"HNCS")
                        row.update(drape=o["drape"], sha=h, version=ver, n=n, sections=secs, log=U.parse_log(secs[5]) if 5 in secs else None, tags=tags_of(secs.get(7)))
                    if o.get("def"):
                        data, h = blob(o["def"])
                        ver, n, secs = sections_of(data, b"HNCG")
                        row.update(def_name=o["def"], def_sha=h, def_sections=secs)
                    out["garments"].append(row)
                for v in o.values():
                    walk(v)
            elif isinstance(o, list):
                for v in o:
                    walk(v)
        walk(doc)
    return out


def garment_of(cl, renderer):
    r = [x for x in cl["garments"] if x["renderer"] == renderer]
    if len(r) != 1:
        raise RuntimeError("the saved scene names %d entries of %s (%s)" % (len(r), renderer, [x["renderer"] for x in cl["garments"]]))
    return r[0]


def looks_of(cl, renderer):
    r = [x for x in cl["looks"] if x.get("renderer") == renderer]
    return r[0] if r else None


def canon(o):
    return json.dumps(o, sort_keys=True, separators=(",", ":"), ensure_ascii=False)


def save_scene(C, name, thumb="placeholder"):
    s = C.call({"cmd": "scene.save", "name": name, "overwrite": True, "thumb": thumb, "clock": CLOCK}, timeout=600)
    return s["path"]


remove = U.remove


# ---------------------------------------------------------------- QR1, QR4: one state in three player processes and the Editor

def channel6(C, k, part, renderer):
    """Channel 6 through the probe (the row's stream and the mesh's UV6), or None without the probe."""
    if not C.probe_ok:
        return None
    lk = look_of(C, k, part, renderer)
    return {x: lk.get(x) for x in ("row", "mark", "streamSha", "uv6FrontSha", "uv6Sha", "near", "streamVertices", "copyVertices", "sourceVertices", "torn", "operations",
                                   "reach", "device", "derivations", "deriveMs")}


def qr_session(C, given):
    """QR4a (a heavy set), QR1 (a cut line and a hole: channel 6) and QR4b (a tearRuns drag) on her top from one state, each saved and undone; twice in a
    player, once in the Editor (with K1's points)."""
    k = U.or_scene(C)                 # scene.new, BR-Chan, physics and look off, Idle_00 at 0 speed 0, floor none (7.3's OR form)
    bns = bones_of(C, k)
    st = C.call({"cmd": "cloth.status"})
    use(C, k, TOP_PART, TOP_RENDERER)
    times = 1 if C.editor else 2
    runs = {"damage": [], "cut": [], "drag": []}
    for i in range(times):
        r = C.call({"cmd": "cloth.damage", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "amount": HEAVY, "seed": SEED_HEAVY}, timeout=900)
        settle(C, k)
        C.frames(5)
        c6 = channel6(C, k, TOP_PART, TOP_RENDERER)
        path = save_scene(C, "t73a_tearlookcheck_%s_damage_%d" % (C.letter.lower(), i))
        cl = scene_cloth(path)
        g, lk = garment_of(cl, TOP_RENDERER), looks_of(cl, TOP_RENDERER)
        remove(path)
        runs["damage"].append({"sha": g.get("sha"), "log": sha(g["sections"].get(5)) if g.get("sections") else None, "tags": sha(g["sections"].get(7)) if g.get("sections") else None,
                               "holes": canon((lk or {}).get("holes")), "values": canon((lk or {}).get("values")), "ops": len((g.get("log") or {}).get("operations") or []),
                               "smallHoles": len((lk or {}).get("holes") or []), "c6": c6, "reply": r})
        undo_top(C)
        settle(C, k)
        C.frames(3)
    line = given["line"] if given else frontline(C, k, TOP_PART, TOP_RENDERER, QR1_LINE)
    hole_at = given["holeAt"] if given else pick(C, k, TOP_PART, TOP_RENDERER, "front")["at"]
    for i in range(times):
        r1 = C.call({"cmd": "cloth.cut", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "kind": "line", "points": line, "seed": QR1_LINE_SEED}, timeout=600)
        r2 = C.call({"cmd": "cloth.cut", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "kind": "hole", "at": hole_at, "radius": QR1_HOLE_R, "seed": QR1_HOLE_SEED},
                    timeout=600)
        settle(C, k)
        C.frames(5)
        c6 = channel6(C, k, TOP_PART, TOP_RENDERER)
        path = save_scene(C, "t73a_tearlookcheck_%s_cut_%d" % (C.letter.lower(), i))
        g = garment_of(scene_cloth(path), TOP_RENDERER)
        remove(path)
        runs["cut"].append({"sha": g.get("sha"), "ops": len((g.get("log") or {}).get("operations") or []), "c6": c6, "added": [r1.get("added"), r2.get("added")]})
        undo_top(C)
        undo_top(C)
        settle(C, k)
        C.frames(3)
    C.call({"cmd": "cloth.set", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "values": {"tearable": True, "tearRuns": True}})
    C.frames(3)
    drag = given["drag"] if given else probe(C, "s03drag", key=k, part=TOP_PART, renderer=TOP_RENDERER, top=True, dist=1.0)
    for i in range(times):
        r = C.call({"cmd": "cloth.drag", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "at": drag["at"], "path": drag["path"], "radius": 0.4, "strength": 0.8,
                    "stepsPer": 4, "relax": False}, timeout=900)
        settle(C, k)
        C.frames(3)
        path = save_scene(C, "t73a_tearlookcheck_%s_drag_%d" % (C.letter.lower(), i))
        g = garment_of(scene_cloth(path), TOP_RENDERER)
        remove(path)
        runs["drag"].append({"sha": g.get("sha"), "ops": len((g.get("log") or {}).get("operations") or []), "tags": g.get("tags"), "moved": r.get("moved"), "reply": r})
        undo_top(C)
        settle(C, k)
        C.frames(3)
    return {"bones": bns, "burst": st.get("burst"), "runs": runs, "given": {"line": line, "holeAt": hole_at, "drag": {"at": drag["at"], "path": drag["path"]}},
            "probe": C.probe_ok, "device": (runs["cut"][0].get("c6") or {}).get("device")}


def qr_present(res):
    d, c, g = res["runs"]["damage"], res["runs"]["cut"], res["runs"]["drag"]
    dmg = all(x["ops"] >= 3 and x["smallHoles"] > 0 and x["log"] for x in d)
    drag = all(x["ops"] == 1 and isinstance(x["tags"], list) and len(x["tags"]) == 1 and (x["tags"][0][1] & 4) for x in g)
    cut = all(x["ops"] == 2 for x in c)
    return dmg, cut, drag


def c6_present(x):
    c6 = x.get("c6") or {}
    return bool(c6.get("streamSha")) and (c6.get("near") or 0) > 0 and c6.get("torn") is True and (c6.get("copyVertices") or 0) > (c6.get("sourceVertices") or 0) > 0


def c6_front_ok(x):
    c6 = x.get("c6") or {}
    return c6.get("uv6FrontSha") == c6.get("streamSha")


def qr_line(res):
    def d(x):
        c6 = x.get("c6") or {}
        return "log %s tags %s holes %s blob %s ops %d small holes %d c6 %s" % ((x["log"] or "-")[:16], (x["tags"] or "-")[:16], hashlib.sha256(x["holes"].encode()).hexdigest()[:12],
                                                                              (x["sha"] or "-")[:16], x["ops"], x["smallHoles"], (c6.get("streamSha") or "-")[:16])

    def c(x):
        c6 = x.get("c6") or {}
        return "blob %s ops %d c6 %s (UV6 front %s, near %s of %s, device %s)" % ((x["sha"] or "-")[:16], x["ops"], (c6.get("streamSha") or "-")[:16],
                                                                               "=" if c6_front_ok(x) else (c6.get("uv6FrontSha") or "-")[:16], c6.get("near"), c6.get("streamVertices"), c6.get("device"))

    def g(x):
        return "blob %s ops %d flags %s moved %s" % ((x["sha"] or "-")[:16], x["ops"], [t[1] for t in x["tags"]] if isinstance(x["tags"], list) else x["tags"], x["moved"])
    r = res["runs"]
    return "damage: %s; cut: %s; drag: %s" % (" | ".join(d(x) for x in r["damage"]), " | ".join(c(x) for x in r["cut"]), " | ".join(g(x) for x in r["drag"]))


def judge_qr(a, R, qr):
    k = [qr[x] for x in ("K1", "K2", "K3") if x in qr]
    if len(k) == 3:
        dm = [x for e in k for x in e["runs"]["damage"]]
        cu = [x for e in k for x in e["runs"]["cut"]]
        dr = [x for e in k for x in e["runs"]["drag"]]
        pres = [qr_present(e) for e in k]
        p_dmg, p_cut, p_drag = all(p[0] for p in pres), all(p[1] for p in pres), all(p[2] for p in pres)
        logs, tags, holes = set(x["log"] for x in dm), set(x["tags"] for x in dm), set(x["holes"] for x in dm)
        blobs_d = set(x["sha"] for x in dm)
        ok4a = len(logs) == 1 and len(tags) == 1 and len(holes) == 1 and p_dmg
        drags = set(x["sha"] for x in dr)
        ok4b = len(drags) == 1 and p_drag
        R.add("QR4", "PASS" if ok4a and ok4b else "FAIL",
              "QR4a cloth.damage %.2f seed 0x%08X on BR-Chan's top in three player processes, twice in each: %d logs, %d distinct (%s); section 7 %d distinct; the small holes "
              "%d distinct; Present: >= 3 operations and small holes in every run (%s); the drape blobs %d distinct (information: the relaxed offsets) | QR4b the tearRuns drag "
              "(QR3's form): %d drapes, %d distinct (%s); Present: one operation with the running flag (4) in every run (%s)"
              % (HEAVY, SEED_HEAVY, len(dm), len(logs), ", ".join(sorted((s or "-")[:16] for s in logs)), len(tags), len(holes), p_dmg, len(blobs_d), len(dr), len(drags),
                 ", ".join(sorted((s or "-")[:16] for s in drags)), p_drag))
        rows = []
        ok1 = True
        for what, lst in (("the cut state", cu), ("the damage state", dm)):
            s = set((x.get("c6") or {}).get("streamSha") for x in lst)
            pres1 = all(c6_present(x) for x in lst)
            front = all(c6_front_ok(x) for x in lst)
            ok1 = ok1 and len(s) == 1 and None not in s and pres1 and front
            rows.append("%s: %d reads, %d distinct (%s), the mesh's UV6 front half = the stream in every read %s; Present: torn, more vertices than the source, vertices under the "
                        "far value (%s)" % (what, len(lst), len(s), ", ".join(sorted((x or "-")[:16] for x in s)), front, pres1))
        R.add("QR1", "PASS" if ok1 and p_cut else "FAIL", "channel 6 (rest xyz and the edge distance; SHA-256 of the row's float stream through the probe) in three -batchmode player "
              "processes (graphics device %s), twice in each: %s; the cut state's two operations in every run %s" % (k[0].get("device"), "; ".join(rows), p_cut))
    elif a.session_on("K", ["QR1", "QR4"]):
        R.add("QR4", "FAIL", "not judged: %d of the three player sessions gave their runs" % len(k))
        R.add("QR1", "FAIL", "not judged: %d of the three player sessions gave their runs" % len(k))
    if "E" in qr and "K1" in qr:
        e, p = qr["E"], qr["K1"]
        diffs, missing = bone_diffs(e["bones"], p["bones"])
        diffs = [(pth, dd) for pth, dd in diffs if pth.rsplit("/", 1)[-1] not in NOT_INPUTS]
        ed, pd = e["runs"]["damage"][0], p["runs"]["damage"][0]
        eg, pg = e["runs"]["drag"][0], p["runs"]["drag"][0]
        same4 = ed["log"] == pd["log"] and ed["tags"] == pd["tags"] and ed["holes"] == pd["holes"] and eg["sha"] == pg["sha"]
        txt = "the heavy set's log %s (Editor) / %s (player), holes %s, section 7 %s; the drag's drape %s / %s" % ((ed["log"] or "-")[:16], (pd["log"] or "-")[:16], ed["holes"] == pd["holes"],
                                                                                                          ed["tags"] == pd["tags"], (eg["sha"] or "-")[:16], (pg["sha"] or "-")[:16])
        ec = [(e["runs"][w][0].get("c6") or {}).get("streamSha") for w in ("cut", "damage")]
        pc = [(p["runs"][w][0].get("c6") or {}).get("streamSha") for w in ("cut", "damage")]
        ctxt = "channel 6 of the cut state %s / %s, of the damage state %s / %s" % ((ec[0] or "-")[:16], (pc[0] or "-")[:16], (ec[1] or "-")[:16], (pc[1] or "-")[:16])
        if diffs or missing:
            for cid, t in (("QR4j", txt), ("QR1j", ctxt)):
                R.add(cid, "WARN", "inputs differ: bones.dump of the Editor and of the player disagree on %d bones (%s)%s; %s are therefore not a JIT / AOT comparison"
                      % (len(diffs), ", ".join("%s %.3g" % (pth, d) for pth, d in diffs[:8]), ("; on one side only: %s" % missing[:8]) if missing else "", t))
        else:
            if not e.get("burst"):
                R.add("QR4j", "WARN", "the Editor's cloth.status.burst is %s: its runs are not Burst's JIT; %s" % (e.get("burst"), txt))
            else:
                R.add("QR4j", "PASS" if same4 else "WARN", ("the Editor's Burst JIT and the player's AOT code give the same sets (%s; %d bones equal; K1's points used in both)" if same4 else
                                                            "named finding: with the same inputs (%d bones equal) the Editor and the player differ: %s") % ((txt, len(e["bones"])) if same4 else (len(e["bones"]), txt)))
            if not e.get("probe") or None in ec:
                R.add("QR1j", "WARN", "not read in the Editor: its probe %s, its device %s (%s)" % ("answered" if e.get("probe") else "did not load", e.get("device"), ctxt))
            else:
                R.add("QR1j", "PASS" if ec == pc else "WARN", ("the Editor's channel 6 equals the player's (%s; the derivation is managed code: Mono JIT in both; the drape's kernel is "
                                                               "Burst JIT against AOT)" if ec == pc else "named finding: channel 6 differs with equal inputs: %s") % ctxt)
    elif a.session_on("E", ["QR1", "QR4"]) and not a.no_editor:
        R.add("QR4j", "FAIL", "not judged: the Editor's runs %s, K1's %s" % ("E" in qr, "K1" in qr))
        R.add("QR1j", "FAIL", "not judged: the Editor's runs %s, K1's %s" % ("E" in qr, "K1" in qr))
    elif a.no_editor:
        R.add("QR4j", "WARN", "not run (--no-editor)")


# ---------------------------------------------------------------- O1, OF, O2: no look anywhere against the 73f player (QW9, QW2a)

def o_frames(a, R, exe, label, port, deadline, live):
    """A windowed -noUi player with WetProbe's frames-only build (it builds against the 73f player too): QW9's frame (7.3's OW1 form) and QW2a's frame time at Z6's view.
    Registered in `live` so the watchdog and the game gate can kill it; a setup, map or abort failure is a SETUPO<label> WARN and returns None (judge_o: not
    judged), so the later sessions still run."""
    C = WetSession(a, R, "O" + label, port, exe)
    C.frames_only = True
    C.editor = False        # stop_all reads it
    live.append(C)
    try:
        wet_start(C, "B", deadline)
        CPU.track(C.proc)
        C.call({"cmd": "wetprobe.frames", "vsync": 0, "fps": -1})
        new_map(C, no=10)
        two(C)
        C.frames(60)
        frame = [frame_ms(C, a.measure_frames)[0] for _ in range(a.rounds)]
        C.call({"cmd": "delete", "key": C.key_b}, check=False)
        C.call({"cmd": "obj.transform", "key": C.key_a, "pos": [0, 0, 0]})
        C.call(dict(Z6_VIEW, cmd="camera.frame", key=C.key_a))
        C.call({"cmd": "scene.pause", "paused": True})
        C.frames(30)
        # QW2a (the lead's ruling of 2026-11-13 03:4x): neither build has frame timing stats, so the frame time at Z6's view by QW9's method (app.perf's median)
        z6 = [frame_ms(C, a.measure_frames)[0] for _ in range(a.rounds)]
        load_ = quiet(C)
        stop(C)
        return {"frame": frame, "z6": z6, "pipeline": pipeline_ms(C), "quiet": load_}
    except (SetupError, Abort, RuntimeError) as e:
        R.add("SETUPO" + label, "WARN", "session O%s not measured (QW9 / QW2a judged without it): %s: %s" % (label, type(e).__name__, e))
        return None
    finally:
        kill(C)
        if C.proc is not None:
            CPU.untrack(C.proc)
            try:
                check_log(C)
            except Exception as e:
                R.add("LOG" + C.letter, "WARN", "player.log not read: %s" % e)
        live.remove(C)


def judge_o(R, a, old1, this, old2):
    if not (this and old1 and old2):
        R.add("QW9", "FAIL" if a.baseline_exe else "WARN", "not judged: this %s, the 73f player before %s, after %s" % (bool(this), bool(old1), bool(old2)))
        return
    quiet_all = this["quiet"][0] and old1["quiet"][0] and old2["quiet"][0]
    before = statistics.median(old1["frame"] + old2["frame"])
    d = statistics.median(this["frame"]) - before
    v = ("PASS" if d <= BAR["QW9"] else "WARN") if quiet_all else "WARN"
    R.add("QW9", v, "%sno look anywhere, the frame (two targets 44 units away on illusion.hs2#10): this player %.3f ms (%s), the 73f player %.3f ms (before %s, after %s): %+.3f ms. "
          "Bar +0.05 ms; CPU: %s / %s / %s" % ("" if quiet_all else "under load, not judged: ", statistics.median(this["frame"]), this["frame"], before, old1["frame"], old2["frame"], d,
                                                old1["quiet"][1], this["quiet"][1], old2["quiet"][1]))
    g1, g0 = [x for x in this["z6"] if x], [x for x in old1["z6"] + old2["z6"] if x]
    if not g1 or not g0:
        R.add("QW2a", "WARN", "not read: no frame time at Z6's view (this %s, the 73f player %s)" % (this["z6"], old1["z6"] + old2["z6"]))
        return
    dg = statistics.median(g1) - statistics.median(g0)
    R.add("QW2a", ("PASS" if dg <= BAR["QW2a"] else "WARN") if quiet_all else "WARN",
          "%sthe mark on no material, BR-Chan alone at Z6's view (camera.frame height 11.5, distance 6, paused): no GPU timer (neither build has frame timing stats; the "
          "lead's ruling of 2026-11-13), the frame time at Z6's view instead (QW9's method: app.perf's median of %d frames a round, vsync off, %d rounds) this player %.4f ms %s, "
          "the 73f player %.4f ms (before %s, after %s): %+.4f ms. Bar +0.05 ms"
          % ("" if quiet_all else "under load, not judged: ", a.measure_frames, a.rounds, statistics.median(g1), this["z6"], statistics.median(g0), old1["z6"], old2["z6"], dg))


# ---------------------------------------------------------------- session B: the bars in the player

def settle(C, k, limit=120):
    """The character's cloth idle (the probe's state); without the probe some frames."""
    if getattr(C, "probe_ok", False):
        return idle(C, k, limit)
    C.frames(10)
    return True


def gpu_med(C, n=None):
    """The GPU time a frame (FrameTimingManager gpuFrameTime through the probe's recorder): the median over n frames after 30; with the timer off the frames'
    wall time instead (said in the line). Returns (ms, frames read, 'gpu' | 'frame')."""
    n = n or C.a.gpu_frames
    rec_on(C, gpu=True)
    try:
        C.frames(30)
        rec_take(C)
        C.frames(n)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    g = [x["gpu"] for x in rows if x.get("gpu")]
    if len(g) >= n // 2:
        return statistics.median(g), len(g), "gpu"
    f = [x["frame"] for x in rows if x.get("frame") is not None]
    return (statistics.median(f) if f else 0.0), len(f), "frame"


def clear_holes(C, k):
    n = 0
    for r in probe(C, "lookall", key=k)["rows"]:
        if r.get("holes"):
            C.call({"cmd": "cloth.holes", "key": k, "part": r["part"], "renderer": r["renderer"], "clear": True})
            n += 1
    C.frames(3)
    return n


def qw3b(C):
    """QW3b: the process's first mark (B's first check): one small hole on her top (not cloth) at a point away from the view; the recorder tracks the top's row."""
    k = fresh_chara(C)
    bp = probe(C, "backpoints", key=k, part=TOP_PART, renderer=TOP_RENDERER, n=1, margin=0.3)
    if not bp["points"]:
        raise RuntimeError("no point of her top away from the view: %s" % bad(bp))
    rec_on(C, k, TOP_PART, TOP_RENDERER, look=True)
    try:
        C.frames(5)
        C.call({"cmd": "cloth.holes", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "add": [{"at": bp["points"][0], "radius": SHOT_R}]})
        C.frames(40)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    first = next((i for i, x in enumerate(rows) if x.get("mark") == "on"), None)
    after = rows[first + 1:first + 13] if first is not None else []
    dts = [x["dt"] for x in after]
    worst = max(dts) if dts else None
    v, load = timed_verdict(C, first is not None and len(after) >= 12, worst is not None and worst <= BAR["QW3b"])
    C.R.add("QW3b", v, "the first mark of the process (one small hole r %.2f on BR-Chan's top, not cloth: its look copy made, the mark on its materials): the frame it showed in %s "
            "(its own %s ms, look copies made %s, channel-6 writes %s, mark writes %s); the next 12 frames' dt %s ms, the largest %s. Bar 12 ms; the frame's counters %s, the "
            "frame before %s, the next %s; %s"
            % (SHOT_R, rows[first]["f"] if first is not None else "never", rows[first]["frame"] if first is not None else "-", rows[first].get("copies") if first is not None else "-",
               rows[first].get("streams") if first is not None else "-", rows[first].get("marks") if first is not None else "-", dts, worst,
               frame_parts(rows[first] if first is not None else None), frame_parts(rows[first - 1] if first else None),
               frame_parts(rows[first + 1] if first is not None and first + 1 < len(rows) else None), load))
    qw3c(C)


def frame_parts(r):
    """The recorder's counters of one frame (the lead's ask of 2026-11-13 05:4x for QW3b): the frame's own ms and dt, ClothPart's Update / LateUpdate and its
    watch, the look's derivations (ms summed, rows derived), the look copies, channel-6 writes and mark writes made in it, the reveals, the masks' coverages and
    their refresh ms. No counter times the cloth state a first hole makes (84ccaa6a): QW3c reads it by a control."""
    if not r:
        return "-"
    keys = ("f", "frame", "dt", "upd", "late", "watch", "derive", "derived", "copies", "streams", "marks", "reveals", "coverages", "masksMs", "lookRows")
    return "{%s}" % ", ".join("%s %s" % (x, r.get(x)) for x in keys if x in r)


def first_hole_frame(C, k):
    """One small hole on her top (not cloth) at a point away from the view, recorded: (the row of the frame the mark came on, the next row) or (None, None)."""
    bp = probe(C, "backpoints", key=k, part=TOP_PART, renderer=TOP_RENDERER, n=1, margin=0.3)
    if not bp["points"]:
        raise RuntimeError("no point of her top away from the view: %s" % bad(bp))
    rec_on(C, k, TOP_PART, TOP_RENDERER, look=True)
    try:
        C.frames(5)
        C.call({"cmd": "cloth.holes", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "add": [{"at": bp["points"][0], "radius": SHOT_R}]})
        C.frames(20)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    first = next((i for i, x in enumerate(rows) if x.get("mark") == "on"), None)
    if first is None:
        return None, None
    return rows[first], (rows[first + 1] if first + 1 < len(rows) else None)


def qw3c(C):
    """QW3c (INFO, the lead's ask of 2026-11-13 05:4x; no bar): after QW3b in the same process (the mark's first use paid), a first small hole on her top on a
    fresh BR-Chan whose cloth block is empty (a: the hole makes her cloth state, 84ccaa6a, and the look copy and the mark) against one whose bottom was made
    cloth first (b: her state there before; the hole makes the look copy and the mark only), three alternated pairs: the mark frame's own ms and the next
    frame's dt; the median difference a - b is the state's share."""
    a, b = [], []
    for _ in range(3):
        for side in ("a", "b"):
            k = fresh_chara(C)
            if side == "b":
                use(C, k, BOTTOM_PART, BOTTOM_RENDERER)
                C.frames(10)
            r0, r1 = first_hole_frame(C, k)
            (a if side == "a" else b).append((r0.get("frame") if r0 else None, r1.get("dt") if r1 else None, frame_parts(r0)))
    fa = [x[0] for x in a if x[0] is not None]
    fb = [x[0] for x in b if x[0] is not None]
    da = [x[1] for x in a if x[1] is not None]
    db = [x[1] for x in b if x[1] is not None]
    _, load = timed_verdict(C, True, True)
    C.R.add("QW3c", "INFO", "a first small hole on a fresh BR-Chan's top after QW3b (warm): (a) her cloth block empty (the hole makes her cloth state): the mark frame %s ms "
            "(median %s), the next dt %s ms (median %s); (b) her bottom made cloth first (cloth.use + cloth.bake): the mark frame %s ms (median %s), the next dt %s ms "
            "(median %s); a - b by the medians: the frame %s ms, the dt %s ms; the counters (a) %s; (b) %s; %s"
            % (fa, statistics.median(fa) if fa else "-", da, statistics.median(da) if da else "-", fb, statistics.median(fb) if fb else "-", db,
               statistics.median(db) if db else "-", round(statistics.median(fa) - statistics.median(fb), 4) if fa and fb else "-",
               round(statistics.median(da) - statistics.median(db), 4) if da and db else "-", " | ".join(x[2] for x in a), " | ".join(x[2] for x in b), load))


def qw2(C):
    """QW2b / QW2c at Z6's view: holes out of the view's sight on each worn clothes renderer (b: one; c: 64 on each marked garment) against none (undone)."""
    k = fresh_chara(C)
    C.call(dict(Z6_VIEW, cmd="camera.frame", key=k))
    C.call({"cmd": "scene.pause", "paused": True})
    C.frames(30)
    cov = probe(C, "coverage", key=k)
    rows = clothes_rows(C, k)
    labels, per = [], []
    for part, r in rows:
        bp = probe(C, "backpoints", key=k, part=part, renderer=r, n=1, margin=0.3)
        if not bp["points"]:
            per.append("%s none (%s candidates)" % (r, bp.get("candidates")))
            continue
        C.call({"cmd": "cloth.holes", "key": k, "part": part, "renderer": r, "add": [{"at": bp["points"][0], "radius": SHOT_R}]})
        labels.append(top_label(C)[0])
        per.append("%s at %.2f behind" % (r, bp.get("leastDepth") or 0))
    C.frames(10)
    la = probe(C, "lookall", key=k)
    marked = [(x["part"], x["renderer"]) for x in la["rows"] if x.get("mark") == "on"]
    label = labels[0] if labels else None

    def rounds(n_entries):
        offs, ons, how = [], [], set()
        for _ in range(C.a.gpu_rounds):
            undo_n(C, n_entries, label)
            C.frames(5)
            g, _, h = gpu_med(C)
            offs.append(g)
            how.add(h)
            redo_n(C, n_entries, label)
            C.frames(5)
            g, _, h = gpu_med(C)
            ons.append(g)
            how.add(h)
        d = [y - x for x, y in zip(offs, ons)]
        return statistics.median(offs), statistics.median(ons), statistics.median(d), offs, ons, "/".join(sorted(how))
    nb = len(labels)
    o, n, d, offs, ons, how = rounds(nb)
    v, load = timed_verdict(C, nb > 0 and len(marked) > 0, d <= BAR["QW2b"])
    C.R.add("QW2b", v, "BR-Chan alone at Z6's view (camera.frame height 11.5, distance 6, yaw 180, pitch 0; paused; her clothes %s px of %s = %.1f %% of the frame, renderers %s): one small "
            "hole r %.2f on each of %d worn clothes renderers at a point facing away from the view and at least 0.3 behind her hips' plane (%s; marked %d: %s), against none (the %d «%s» "
            "entries undone: no mark, no look copy): %s %.4f ms against %.4f, %+.4f ms (median of %d alternated rounds' differences; none %s, holes %s). Bar +0.05 ms; %s"
            % (cov.get("px"), cov.get("of"), 100.0 * (cov.get("share") or 0), len(cov.get("renderers") or []), SHOT_R, nb, "; ".join(per), len(marked), [r for _, r in marked], nb, label,
               how, n, o, d, C.a.gpu_rounds, [round(x, 4) for x in offs], [round(x, 4) for x in ons], load))
    px = float(cov.get("px") or 0)
    pts_b = [(sum(x.get("holes") or 0 for x in la["rows"]), d)]
    # (the lead's ask of 2026-11-13 05:4x, INFO) a point at 16 holes on each marked garment between (b) and (c), the same view and rounds, so the line through
    # 0 / 16 / 64 can be read; the cost per hole per megapixel of her clothes printed at each point
    entries = nb
    for target in (16, 64):
        more = 0
        for part, r in marked:
            bp = probe(C, "backpoints", key=k, part=part, renderer=r, n=target, margin=0.3)
            pts = bp["points"][(1 if target == 16 else 16):target]
            if pts:
                C.call({"cmd": "cloth.holes", "key": k, "part": part, "renderer": r, "add": [{"at": p, "radius": SHOT_R} for p in pts]})
                more += 1
        C.frames(10)
        entries += more
        held = sum(x.get("holes") or 0 for x in probe(C, "lookall", key=k)["rows"])
        o, n, d, offs, ons, how = rounds(entries)
        per_mp = d / (held * px / 1e6) if held and px else float("nan")
        # (QN17) a garment's pixel pays for each hole that garment holds: ns a pixel a hole of the garment = d / (her clothes' px x the holes a garment)
        per_gh = d * 1e6 / (px * held / len(marked)) if held and px and marked else float("nan")
        pts_b.append((held, d))
        if target == 16:
            _, load = timed_verdict(C, True, True)
            C.R.add("QW2c16", "INFO", "the same view with up to 16 small holes on each of the %d marked garments (%d holes held), none in view, against none (%d entries undone): "
                    "%s %.4f ms against %.4f, %+.4f ms (median of %d rounds; none %s, holes %s); her clothes %d px = %.3f MP: %.4f ns a pixel for each hole of its garment, "
                    "%.3f us a hole held per MP; %s"
                    % (len(marked), held, entries, how, n, o, d, C.a.gpu_rounds, [round(x, 4) for x in offs], [round(x, 4) for x in ons], px, px / 1e6, per_gh,
                       per_mp * 1000.0, load))
            continue
        v, load = timed_verdict(C, more > 0, d <= BAR["QW2c"])
        num, den = sum(h * y for h, y in pts_b), sum(h * h for h, _ in pts_b)
        slope = num / den if den else float("nan")
        C.R.add("QW2c", v, "the same view with up to 64 small holes on each of the %d marked garments (%d holes held), none in view, against none (%d entries undone): %s %.4f ms "
                "against %.4f, %+.4f ms (median of %d rounds; none %s, holes %s); her clothes %d px = %.3f MP: %.4f ns a pixel for each hole of its garment, %.3f us a hole "
                "held per MP; the points (holes, ms) %s (16 a garment: QW2c16), the line through 0 by least squares %.3f us a hole. Bar +2.5 ms (the lead's ruling of "
                "2026-11-13 after the first quiet read, a guard against getting worse; the cost is linear in the holes a garment holds: named finding QN17); %s"
                % (len(marked), held, entries, how, n, o, d, C.a.gpu_rounds, [round(x, 4) for x in offs], [round(x, 4) for x in ons], px, px / 1e6, per_gh,
                   per_mp * 1000.0, [(h, round(y, 4)) for h, y in pts_b], slope * 1000.0, load))
    C.call({"cmd": "scene.pause", "paused": False}, check=False)


def qw4_8(C):
    """QW8a (a look copy), QW4 (derivations against rebuilds at «Bold» and at the widest values), QW4L and QW8b (a cut of about 100 splits saved and loaded)."""
    k = fresh_chara(C)
    b0 = probe(C, "bytes", key=k, part=TOP_PART, renderer=TOP_RENDERER)
    bp = probe(C, "backpoints", key=k, part=TOP_PART, renderer=TOP_RENDERER, n=1, margin=0.3)
    C.call({"cmd": "cloth.holes", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "add": [{"at": bp["points"][0], "radius": SHOT_R}]})
    C.frames(5)
    b1 = probe(C, "bytes", key=k, part=TOP_PART, renderer=TOP_RENDERER)
    src, verts = (b0.get("drawn") or {}).get("total"), (b0.get("drawn") or {}).get("vertices") or 0
    lc = b1.get("lookCopy") or {}
    allow = (src or 0) + BAR["QW8vertex"] * verts
    present = bool(lc) and src and b1.get("drawnName") is not None
    C.R.add("QW8a", "FAIL" if not present else ("PASS" if (lc.get("total") or 0) <= allow else "WARN"),
            "a look copy (BR-Chan's top, not cloth, one small hole): the copy's bytes %s (vertex buffers %s, indices %s, weights %s, bind poses %s, of them channel 6 %s; the profiler %s) "
            "against the source mesh's %s (%d vertices; the profiler %s) + 16 B a vertex = %d B. Bar the source + 16 B a vertex"
            % (lc.get("total"), lc.get("vertexBuffers"), lc.get("indices"), lc.get("weights"), lc.get("bindposes"), lc.get("uv6"), lc.get("profiler"), src, verts,
               (b0.get("drawn") or {}).get("profiler"), allow))
    # QW4 at «Bold»: a heavy set on her top (cloth.use), the derivations per frame; then a rebuild timed and the derivation after it
    k = fresh_chara(C)
    use(C, k, TOP_PART, TOP_RENDERER)
    rec_on(C, k, TOP_PART, TOP_RENDERER, look=True)
    try:
        r = C.call({"cmd": "cloth.damage", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "amount": HEAVY, "seed": SEED_HEAVY}, timeout=900)
        idle(C, k)
        C.frames(5)
        rows = rec_take(C)["rows"]
    finally:
        rec_off(C)
    per = [(x["derive"], x["late"]) for x in rows if x.get("derived")]

    def rebuild_then_derive():
        rb = probe(C, "rebuild", key=k, part=TOP_PART, renderer=TOP_RENDERER, n=3)
        C.frames(3)
        lk = look_of(C, k, TOP_PART, TOP_RENDERER)
        return rb, lk
    rb, lk = rebuild_then_derive()
    derived = (lk.get("derivations") or 0) > rb["derivationsBefore"]
    v, load = timed_verdict(C, derived and per, (lk.get("deriveMs") or 0) <= BAR["QW4bold"] * rb["least"])
    C.R.add("QW4", v, "BR-Chan's top after a heavy set (cloth.damage %.2f, %s operations) at «Bold» (reach %s): ClothInstance.Rebuild() %s ms (the least of %s; the probe's Stopwatch: the "
            "product keeps no rebuild timer), the derivation of the rebuilt copy %s ms (ClothLook.Row.DeriveMs; derivations %s -> %s) = %.2f x the rebuild. Bar <= 0.5 x; the click's "
            "derivations (ms, the same frame's LateUpdate ms): %s; %s"
            % (HEAVY, rb.get("operations"), lk.get("reach"), rb["least"], rb["rebuilds"], lk.get("deriveMs"), rb["derivationsBefore"], lk.get("derivations"),
               (lk.get("deriveMs") or 0) / max(1e-9, rb["least"]), [(round(a_, 2), round(b_, 2)) for a_, b_ in per][:24], load), reply=r)
    C.call({"cmd": "cloth.look", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "values": WIDEST})
    idle(C, k)
    C.frames(5)
    rb, lk = rebuild_then_derive()
    derived = (lk.get("derivations") or 0) > rb["derivationsBefore"]
    v, load = timed_verdict(C, derived, (lk.get("deriveMs") or 0) <= BAR["QW4wide"] * rb["least"])
    C.R.add("QW4w", v, "the same top at the widest values %s (reach %s, the vertices reached %s): the rebuild %s ms (the least of %s), the derivation %s ms = %.2f x. Bar <= the rebuild; %s"
            % (WIDEST, lk.get("reach"), lk.get("near"), rb["least"], rb["rebuilds"], lk.get("deriveMs"), (lk.get("deriveMs") or 0) / max(1e-9, rb["least"]), load))
    # QW4L and QW8b: her bottom cut by 7.3's ~100-split line, saved and loaded
    k = fresh_chara(C)
    use(C, k, BOTTOM_PART, BOTTOM_RENDERER)
    line = frontline(C, k, BOTTOM_PART, BOTTOM_RENDERER, CUT100)
    r = C.call({"cmd": "cloth.cut", "key": k, "part": BOTTOM_PART, "renderer": BOTTOM_RENDERER, "kind": "line", "points": line}, timeout=600)
    idle(C, k)
    C.frames(5)
    bt = probe(C, "bytes", key=k, part=BOTTOM_PART, renderer=BOTTOM_RENDERER)
    path = save_scene(C, "t73a_tearlookcheck_qw4l")
    g = garment_of(scene_cloth(path), BOTTOM_RENDERER)
    splits = sum(o["splits"] for o in (g.get("log") or {}).get("operations") or [])
    cp = bt.get("copy") or {}
    torn = (bt.get("instance") or 0) + (bt.get("stream") or 0) + (cp.get("uv6") or 0) + (bt.get("edges") or 0)
    C.R.add("QW8b", "FAIL" if not bt.get("torn") else ("PASS" if torn <= BAR["QW8torn"] * C.a.ow9_73f else "WARN"),
            "the torn instance with channel 6 (BR-Chan's bottom, FrontLine(0, 0.6, 10), %d splits, added %s): ClothInstance.Bytes %s (7.3's OW9 measure) + the stream %s + UV6 in the copy %s + "
            "the tear edges %s = %d B against 1.1 x 7.3's OW9 %d B = %d B (the drawn copy by its streams %s B, the profiler %s)"
            % (splits, bt.get("added"), bt.get("instance"), bt.get("stream"), cp.get("uv6"), bt.get("edges"), torn, C.a.ow9_73f, int(BAR["QW8torn"] * C.a.ow9_73f), cp.get("total"), cp.get("profiler")))
    C.call({"cmd": "scene.load", "path": path}, timeout=600)
    built = wait_for(C, lambda: garment(C, k, BOTTOM_PART, BOTTOM_RENDERER).get("torn") is True, 60, 2)
    C.frames(5)
    lk = look_of(C, k, BOTTOM_PART, BOTTOM_RENDERER) if built else {}
    remove(path)
    v, load = timed_verdict(C, built and splits >= 90 and (lk.get("derivations") or 0) >= 1, (lk.get("deriveMs") or 99) <= BAR["QW4load"])
    C.R.add("QW4L", v, "a load's derivation of the same cut (%d splits; saved, scene.load; torn after it %s): %s ms (derivations %s, reach %s, vertices under the far value %s). Bar 5 ms; %s"
            % (splits, built, lk.get("deriveMs"), lk.get("derivations"), lk.get("reach"), lk.get("near"), load), reply=r)


def qw5(C):
    k = fresh_chara(C)
    s0 = probe(C, "shots.set", rayMs=100.0)
    ms, tests = [], []
    try:
        for i in range(15):
            fr, to = chest_line(C, k, off=(0.02 * (i % 5 - 2), 0.02 * (i // 5 - 1)))
            C.call({"cmd": "fx.shoot", "from": fr, "target": to})
            C.frames(2)
            s = probe(C, "shots")
            ms.append(s.get("lastShotMs") or 0.0)
            tests.append(s.get("lastShotTests") or 0)
    finally:
        probe(C, "shots.set", rayMs=s0["rayMsBefore"])
    m = statistics.median(ms)
    v, load = timed_verdict(C, min(tests) >= 1, m <= BAR["QW5"])
    C.R.add("QW5", v, "a shot's garment rays on one character (15 fx.shoot through BR-Chan's chest, no ragdoll, a new frame each; ClothShotHoles.RayMs 100 for the check so a shot's tests all "
            "run in its frame; LastShotMs): median %.3f ms, max %.3f, first %.3f; renderers tested a shot %d-%d. Bar 10 ms; %s" % (m, max(ms), ms[0], min(tests), max(tests), load))


def qw6(C):
    k = fresh_chara(C)
    use(C, k, TOP_PART, TOP_RENDERER)
    # the top draped before the hole (cloth.settle's end stores the drape): coverage applies only to a source garment with a drape (
    # 10.2), so without it the base would be the undraped switch (no coverage computed, 0 revealed) and an undo of the hole would go back to it
    st = C.call({"cmd": "cloth.settle", "key": k, "parts": [TOP_PART], "wait": True}, timeout=1200)
    settled = [x for x in st.get("instances") or [] if x.get("renderer") == TOP_RENDERER]
    rm = C.call({"cmd": "cloth.masks", "key": k, "upper": "coverage", "lower": "coverage", "bra": "coverage"}, timeout=120)
    asked = (rm.get("masks") or {}).get("upper")
    C.frames(10)
    p = pick(C, k, TOP_PART, TOP_RENDERER, "front")
    # the body's upper switch before the hole: 7.2's coverage of the draped top (ClothMasks.Coverage.Upper; every body vertex not within reach of the top is
    # revealed, so > 0). Its state: coverage when the top supplies a game body mask, game when it carries none (
    # "no game texture" exit, the vertices counted, no texture made); ClothMasks.LookRevealed (the game columns) is printed only
    base = probe(C, "masks", key=k)

    def reveal(act):
        m0 = probe(C, "masks", key=k)
        act()
        ok = wait_for(C, lambda: probe(C, "masks", key=k)["lookCoverages"] > m0["lookCoverages"], 5, 2)
        m1 = probe(C, "masks", key=k)
        return (m1.get("lastMs") if ok else None), m1
    on, off, rev_on, rev_off, st_on, st_off, tx_on = [], [], [], [], [], [], []
    t, m = reveal(lambda: C.call({"cmd": "cloth.cut", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "kind": "hole", "at": p["at"], "radius": 0.2, "seed": 11}, timeout=600))
    on.append(t)
    rev_on.append(m.get("upperRevealed"))
    st_on.append(m.get("upperState"))
    tx_on.append(m.get("upperTexels"))
    label = top_label(C)[0]
    for _ in range(7):
        t, _m = reveal(lambda: U.undo(C, label))
        off.append(t)
        rev_off.append(_m.get("upperRevealed"))
        st_off.append(_m.get("upperState"))
        t, m = reveal(lambda: U.redo(C, label))
        on.append(t)
        rev_on.append(m.get("upperRevealed"))
        st_on.append(m.get("upperState"))
        tx_on.append(m.get("upperTexels"))
    got = [x for x in on if x is not None]
    b_rev, b_st = base.get("upperRevealed"), base.get("upperState")
    # the hole reveals (QL8's rule): the switch asked at coverage on a settled top; the draped coverage computed before the hole (> 0 revealed); after each
    # hole made or redone more vertices revealed than before it, after each undo the count before it again; the switch's state the same before, with the hole
    # and undone (game or coverage by the top's game mask, never unavailable with the device)
    states = [b_st] + st_on + st_off
    revealed = (asked == "coverage" and bool(settled) and b_rev is not None and b_rev > 0 and b_st in ("game", "coverage") and all(s == b_st for s in states)
                and all(r is not None and r > b_rev for r in rev_on) and all(r == b_rev for r in rev_off))
    # the shot's coalesced reveal (QN15: about 12.5 ms in the Editor, at most once a second in a burst)
    m0 = probe(C, "masks", key=k)
    fr, to = chest_line(C, k)
    C.call({"cmd": "fx.shoot", "from": fr, "target": to})
    end = time.time() + 1.5
    while time.time() < end:
        C.frames(3)
    ms_ = probe(C, "masks", key=k)
    md = statistics.median(got) if got else None
    v, load = timed_verdict(C, len(got) >= 6 and revealed, md is not None and md <= BAR["QW6"])
    C.R.add("QW6", v, "the reveal of one character (BR-Chan, her top cloth settled (%s), the masks asked at coverage (upper %s); ClothMasks.LastMs of the refresh that ran the look's "
            "coverage): a hole r 0.2 at her top's front made and redone 7 times: %s ms (median %s), undone: %s; the body's upper switch revealed vertices (Coverage.Upper.Revealed, "
            "each > before the hole, each undone = before): before %s (state %s, texels %s), with the hole %s (states %s, texels %s), undone %s (states %s); the game columns' "
            "LookRevealed %s; a shot's coalesced reveal: coverages %s -> %s, the last refresh %s ms. Bar 40 ms; %s"
            % ("settled %s, %s steps" % (settled[0].get("settled"), settled[0].get("steps")) if settled else "no settle reply", asked,
               [round(x, 2) if x is not None else None for x in on], round(md, 2) if md is not None else None, [round(x, 2) if x is not None else None for x in off],
               b_rev, b_st, base.get("upperTexels"), rev_on, sorted(set(st_on), key=str), sorted(set(tx_on), key=str), rev_off, sorted(set(st_off), key=str),
               m.get("lookRevealed"), m0.get("lookCoverages"), ms_.get("lookCoverages"), ms_.get("lastMs"), load))


def burst_run(C, k, on):
    """One 3-second burst at 20 shots a second on her ragdoll built again and knocked down, the holes cleared first; the frames recorded with the look and the GPU."""
    clear_holes(C, k)
    C.call({"cmd": "ragdoll.release", "key": k}, check=False)
    C.frames(3)
    C.call({"cmd": "ragdoll.build", "key": k, "mapFloor": False})
    C.frames(5)
    C.call({"cmd": "ragdoll.knock", "key": k}, check=False)
    probe(C, "shots.set", on=on, rayMs=1.0)
    probe(C, "shots.reset")
    rec_on(C, k, look=True, gpu=True)
    try:
        C.frames(5)
        rec_take(C)
        b = probe(C, "burst", key=k, seconds=3.0, rate=20.0)
        wait_for(C, lambda: probe(C, "burst.take")["done"], 12, 5)
        end = time.time() + 1.2           # the carried tests and the coalesced reveal land after the burst
        while time.time() < end:
            C.frames(5)
        tk = rec_take(C)
    finally:
        rec_off(C)
    bt, sh = probe(C, "burst.take"), probe(C, "shots")
    freq = tk["frequency"]
    t_end = b["t0"] + int(3.0 * freq)
    rows = [x for x in tk["rows"] if b["t0"] <= x["t"] <= t_end]
    fr = [x["frame"] for x in rows]
    return {"rows": rows, "all": tk["rows"], "frames": fr, "p50": pct(fr, 50), "p95": pct(fr, 95), "max": max(fr or [0]), "fired": bt["fired"], "missed": bt["missed"], "shots": sh,
            "freq": freq, "burstError": bt.get("burstError")}


def qw10(C):
    k = fresh_chara(C)
    C.call({"cmd": "ragdoll.build", "key": k, "mapFloor": False})
    C.frames(10)
    pairs = []
    try:
        for _ in range(3):
            off = burst_run(C, k, False)
            onr = burst_run(C, k, True)
            pairs.append((off, onr, quiet(C)))
    finally:
        probe(C, "shots.set", on=True, rayMs=1.0)
    d = [y["p95"] - x["p95"] for x, y, _ in pairs]
    first_on = pairs[0][1]
    sh = first_on["shots"]
    v, load = timed_verdict(C, all(y["fired"] >= 50 for _, y, _ in pairs) and (sh.get("holesMade") or 0) >= 30, statistics.median(d) <= BAR["QW10"])
    C.R.add("QW10", v, "a 3-second burst at 20 shots a second (fired by real time at the frames' start) at the chest of BR-Chan's ragdoll, built again and knocked down before each run, "
            "the holes cleared: studio.shotHoles on against off in 3 alternated pairs, the frames' p95 %s ms on against %s off: %s, median %+.3f ms (p50 on %s / off %s, max on %s); shots "
            "fired %s (missed %s); holes made %s; burst errors %s. Bar +1.5 ms; %s"
            % ([round(y["p95"], 3) for _, y, _ in pairs], [round(x["p95"], 3) for x, _, _ in pairs], [round(z, 3) for z in d], statistics.median(d),
               [round(y["p50"], 3) for _, y, _ in pairs], [round(x["p50"], 3) for x, _, _ in pairs], [round(y["max"], 2) for _, y, _ in pairs], [y["fired"] for _, y, _ in pairs],
               [y["missed"] for _, y, _ in pairs], [y["shots"].get("holesMade") for _, y, _ in pairs],
               [e for x, y, _ in pairs for e in (x["burstError"], y["burstError"]) if e] or "none", load))
    # QG10 on the first on run (the shot-hole part's records; the lead's 20:05 rulings: none dropped, ceil(n / 2) + 1 frames late at most)
    frames = sh.get("frames") or []
    over = [f for f in frames if f["ms"] > sh["rayMs"] + f["longestTest"] + 1e-6]
    seen = sh.get("shotsSeen") or []
    late = [s for s in seen if s["mostLate"] > (s["candidates"] + 1) // 2 + 1]
    C.R.add("QG10", "PASS" if sh.get("mostReadsInFrame") == 1 else "FAIL", "the burst's first on run: one skinned read a renderer a frame (the most reads of one renderer in one frame %s; "
            "shared reads %s)" % (sh.get("mostReadsInFrame"), sh.get("sharedReads")))
    C.R.add("QG10b", "PASS" if not over and frames else "FAIL", "no frame's garment rays over cloth.shotRayMs (%.1f ms) plus its longest test: %d of %d frames over (ms p50 %s, max %s, the longest test %s)"
            % (sh["rayMs"], len(over), len(frames), pct([f["ms"] for f in frames], 50), max([f["ms"] for f in frames] or [0]), max([f["longestTest"] for f in frames] or [0])))
    ok = ((sh.get("holesMade") or 0) >= 30 and sh.get("holesMade") == sh.get("crossings") and sh.get("dropped") == 0 and sh.get("refused") == 0 and not late and seen
          and sh.get("waiting") == 0 and sh.get("pendingHoles") == 0)
    C.R.add("QG10c", "PASS" if ok else "FAIL", "every crossing's hole made, none dropped or refused, each shot at most ceil(n / 2) + 1 frames late (n %s; present: holes %s >= 30): made %s of %s "
            "crossings, dropped %s, refused %s, waiting %s, pending %s, shots over the bound %d of %d; tests by frames late %s"
            % ("%d-%d" % (min(s["candidates"] for s in seen), max(s["candidates"] for s in seen)) if seen else "-", sh.get("holesMade"), sh.get("holesMade"), sh.get("crossings"),
               sh.get("dropped"), sh.get("refused"), sh.get("waiting"), sh.get("pendingHoles"), len(late), len(seen), sh.get("lateTests")))
    # QW10p: by parts against the lead's targets (print): a later hit <= rays + 0.5 ms, a first hit on a renderer <= rays + 3 ms, no part but the rays (and a reveal at
    # most once a second) over 1 ms in more than a few frames
    for i, (off, onr, q) in enumerate(pairs):
        base = pct(off["frames"], 50)
        hits = [x for x in onr["rows"] if x.get("shots") or (x.get("rays") or 0) > 0]
        first = [x for x in hits if (x.get("copies") or 0) > 0]
        later = [x for x in hits if not (x.get("copies") or 0)]
        f_over = [x for x in first if x["frame"] - base > (x.get("rays") or 0) + 3.0]
        l_over = [x for x in later if x["frame"] - base > (x.get("rays") or 0) + 0.5]
        heavy = {nm: sum(1 for x in onr["all"] if (x.get(fld) or 0) > 1.0) for nm, fld in (("block edit", "edit"), ("derivations", "derive"), ("reveal", "masksMs"))}
        reveals = sum(x.get("reveals") or 0 for x in onr["all"])
        C.R.add("QW10p", "INFO", "pair %d (%s): the off run's frame p50 %.3f ms; hit frames %d (first hits on a renderer %d, over rays + 3 ms: %d; later hits %d, over rays + 0.5 ms: %d); parts in the "
                "on run: rays p50 %s ms, block edit p50 %s, derivations p50 %s, frames with a part over 1 ms: %s; reveals %d over %.1f s (the coalescing: at most one a second); look copies "
                "%d, channel-6 writes %d, mark writes %d" % (i + 1, q[1], base, len(hits), len(first), len(f_over), len(later), len(l_over),
                                                            pct([x.get("rays") or 0 for x in hits], 50), pct([x.get("edit") or 0 for x in hits], 50),
                                                            pct([x.get("derive") or 0 for x in onr["all"] if x.get("derived")], 50), heavy, reveals,
                                                            ms_of(onr["all"][-1]["t"] - onr["all"][0]["t"], onr["freq"]) / 1000.0 if onr["all"] else 0.0,
                                                            sum(x.get("copies") or 0 for x in onr["all"]), sum(x.get("streams") or 0 for x in onr["all"]),
                                                            sum(x.get("marks") or 0 for x in onr["all"])))


# ---------------------------------------------------------------- QV1p: the walks of 12.2 in the player's real frames (MosaicTest_TearLook.cs's fixtures)

def idle_moments(C, k, rows, label="idle"):
    """The rest of a walk's moments while the idle row plays (the scene paused, OV_FRAMES stepped frames between moments)."""
    C.call({"cmd": "scene.pause", "paused": True})
    try:
        C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=1.0))
        i = 0
        while len(rows) < OV_MOMENTS:
            i += 1
            C.call({"cmd": "scene.step", "n": OV_FRAMES}, timeout=120)
            rows.append(U.moment(C, "%s +%d frames" % (label, i * OV_FRAMES)))
    finally:
        C.call({"cmd": "scene.pause", "paused": False}, check=False)


def look_moments(C, k, part, r, rows):
    """The look's own moments (QV1, QV2): the look off, on again, «Fray width» 8 mm; the row's mark at each."""
    C.call({"cmd": "cloth.look", "key": k, "part": part, "renderer": r, "on": False})
    C.frames(2)
    m1 = look_of(C, k, part, r).get("mark")
    rows.append(U.moment(C, "the look off"))
    C.call({"cmd": "cloth.look", "key": k, "part": part, "renderer": r, "on": True})
    C.frames(2)
    m2 = look_of(C, k, part, r).get("mark")
    rows.append(U.moment(C, "the look on"))
    C.call({"cmd": "cloth.look", "key": k, "part": part, "renderer": r, "values": {"frayWidth": 0.08}})
    C.frames(2)
    fw = (look_of(C, k, part, r).get("values") or {}).get("FrayWidth")
    rows.append(U.moment(C, "«Fray width» 8 mm"))
    ok = m1 == "off" and m2 == "on" and fw is not None and abs(fw - 0.08) < 1e-6
    return ok, "look off: mark %s; look on: mark %s; «Fray width» 8 mm: the row's %s" % (m1, m2, fw)


def end_walk(C, k):
    probe(C, "walk.end")
    C.call({"cmd": "delete", "key": k}, check=False)
    C.frames(5)


def holes_of(C, k, part, r):
    return len(C.call({"cmd": "cloth.holes", "key": k, "part": part, "renderer": r}, check=False).get("holes") or [])


def qv_w1(C, panel=False):
    """QV1: a frayed tear over a protected region: cloth.tear across the masked bottom's front at the member's region (kinds 3-7 off), the look's moments, idle."""
    k, keys, _ = U.walk_char(C, True, list(range(3, 8)), [BOTTOM_PART], panel)
    rows = []
    try:
        part, r = keys[0]
        rows.append(U.moment(C, "before"))
        p = pick(C, k, part, r, "region")
        sl = probe(C, "surfaceline", key=k, part=part, renderer=r, at=p["at"], half=0.4, count=6)["points"]
        t = C.call({"cmd": "cloth.tear", "key": k, "part": part, "renderer": r, "points": sl}, timeout=600, check=False)
        rows.append(U.moment(C, "the tear"))
        C.frames(OV_FRAMES)
        rows.append(U.moment(C, "after the relax"))
        ops = garment(C, k, part, r).get("operations") or 0
        mark0 = look_of(C, k, part, r).get("mark")
        lk_ok, lk = look_moments(C, k, part, r, rows)
        idle_moments(C, k, rows)
    finally:
        end_walk(C, k)
    return rows, bool(t.get("ok", True)) and ops >= 1 and mark0 == "on" and lk_ok, "the tear over the region (%.3f from its centre): operations %d, mark %s; %s" % (
        p.get("distance") or -1, ops, mark0, lk)


def qv_w2(C, panel=False):
    """QV2: cloth.cut hole r 0.5 over the region, the look's moments, then a heavy set on the same garment; idle. Present (as MosaicTest_TearLook.cs QV2):
    the panel's variant (seed QV2_SEEDS[0]) a flapped hole in the log; the plain one the named line "no place for a hole with flaps" and a mesh hole, with
    the first of QV2_SEEDS whose set names it (where the set's tears fall decides it; the walks of the seeds before it are dropped unjudged)."""
    seeds = QV2_SEEDS[:1] if panel else QV2_SEEDS
    tried = []
    for si, seed in enumerate(seeds):
        k, keys, _ = U.walk_char(C, True, list(range(3, 8)), [BOTTOM_PART], panel)
        rows = []
        try:
            part, r = keys[0]
            rows.append(U.moment(C, "before"))
            p = pick(C, k, part, r, "region")
            h = C.call({"cmd": "cloth.cut", "key": k, "part": part, "renderer": r, "kind": "hole", "at": p["at"], "radius": 0.5}, timeout=600, check=False)
            rows.append(U.moment(C, "the hole"))
            C.frames(OV_FRAMES)
            rows.append(U.moment(C, "after the relax"))
            lk_ok, lk = look_moments(C, k, part, r, rows)
            d = C.call({"cmd": "cloth.damage", "key": k, "part": part, "renderer": r, "amount": HEAVY, "seed": seed}, timeout=900, check=False)
            named = NO_FLAP_PLACE in json.dumps(d)
            tried.append("%d %s" % (seed, "no place" if named else "a place"))
            if not panel and si + 1 < len(seeds) and not named and d.get("ok", True) is not False and (h.get("removed") or 0) > 0:
                continue
            rows.append(U.moment(C, "the heavy set"))
            C.frames(OV_FRAMES)
            rows.append(U.moment(C, "after the heavy set's relax"))
            log_ = probe(C, "tearlog", key=k, part=part, renderer=r)
            flapped = sum(1 for o in log_["operations"] if (o.get("Flags") or 0) & 2)
            idle_moments(C, k, rows)
        finally:
            end_walk(C, k)
        break
    # presence by variant: the panel's variant a flapped hole; the plain one (no place for flaps on the masked sports pants) the named line and a mesh hole
    click_ok = flapped >= 1 if panel else (named and (d.get("holes") or 0) >= 1)
    ok = (h.get("removed") or 0) > 0 and d.get("ok", True) is not False and lk_ok and click_ok
    return rows, ok, "the hole removed %s (%.3f from the region's centre); the heavy set (seed %d; tried %s): %s (rips %s, tears %s, holes %s, pieces %s), flapped operations %d of %d, the no-place line %s; %s" % (
        h.get("removed"), p.get("distance") or -1, seed, ", ".join(tried), "ok" if d.get("ok", True) is not False else d.get("code"), d.get("rips"), d.get("tears"), d.get("holes"),
        d.get("pieces"), flapped, len(log_["operations"]), named, lk)


def qv_w3(C, panel=False):
    """QV3: cloth.damage 0.85 on the masked top, bottom and inner bottom (kinds 4-7 off), a moment a click; idle. Present: three sets, pieces >= 1."""
    k, keys, _ = U.walk_char(C, True, [4, 5, 6, 7], [TOP_PART, BOTTOM_PART, INNER_BOTTOM], panel)
    rows, lines, made, pieces = [], [], 0, 0
    try:
        rows.append(U.moment(C, "before"))
        for i, (part, r) in enumerate(keys):
            d = C.call({"cmd": "cloth.damage", "key": k, "part": part, "renderer": r, "amount": HEAVY, "seed": QV3_SEED + i}, timeout=900, check=False)
            rows.append(U.moment(C, "the heavy set on " + part))
            if d.get("ok", True) is not False and (garment(C, k, part, r).get("operations") or 0) > 0:
                made += 1
            pieces += d.get("pieces") or 0
            lines.append("%s %s: %s, rips %s, tears %s, holes %s, pieces %s, small holes %s, open %s" % (part, r, d.get("code") or "ok", d.get("rips"), d.get("tears"), d.get("holes"),
                                                                                                    d.get("pieces"), d.get("smallHoles"), d.get("open")))
        idle_moments(C, k, rows)
    finally:
        end_walk(C, k)
    return rows, made == 3 and len(keys) == 3 and pieces >= 1, "; ".join(lines) + "; pieces %d" % pieces


def qv_w4(C, panel=False):
    """QV4: four fx.shoot through the masked bottom's front still, the coalesced refresh, a ragdoll built, four more, the refresh, then frames."""
    k, keys, _ = U.walk_char(C, True, list(range(3, 8)), [BOTTOM_PART], panel)
    rows, shots = [], 0
    try:
        part, r = keys[0]
        c = pick(C, k, part, r, "region")["centre"]
        f = bones(C, k, [])["forward"]
        fl = (f[0] ** 2 + f[2] ** 2) ** 0.5 or 1.0
        fwd = [f[0] / fl, 0.0, f[2] / fl]
        right = [fwd[2], 0.0, -fwd[0]]
        rows.append(U.moment(C, "before"))

        def shoot(s, when):
            nonlocal shots
            off = [right[i] * 0.06 * (s - 1.5) + (0.04 * (s % 2) if i == 1 else 0.0) for i in range(3)]
            res = C.call({"cmd": "fx.shoot", "from": [c[i] + off[i] + fwd[i] * 6.0 for i in range(3)], "target": [c[i] + off[i] - fwd[i] * 2.0 for i in range(3)]}, check=False)
            shots += 1 if res.get("ok", True) is not False else 0
            C.frames(1)
            rows.append(U.moment(C, "%s shot %d" % (when, s + 1)))

        def wait_refresh():
            end = time.time() + 0.4
            while time.time() < end:
                C.frames(2)
        for s in range(4):
            shoot(s, "still")
        wait_refresh()
        rows.append(U.moment(C, "after the coalesced refresh (still)"))
        still_h = holes_of(C, k, part, r)
        rb = C.call({"cmd": "ragdoll.build", "key": k, "mapFloor": False}, check=False)
        C.frames(4)
        for s in range(4):
            shoot(s, "ragdoll")
        wait_refresh()
        rows.append(U.moment(C, "after the coalesced refresh (ragdoll)"))
        all_h = holes_of(C, k, part, r)
        i = 0
        while len(rows) < OV_MOMENTS:
            i += 1
            C.frames(OV_FRAMES)
            rows.append(U.moment(C, "frames +%d" % (i * OV_FRAMES)))
    finally:
        C.call({"cmd": "ragdoll.release", "key": k}, check=False)
        end_walk(C, k)
    built = rb.get("ok", True) is not False
    return rows, shots == 8 and still_h >= 4 and all_h >= 8 and built, "%d of 8 shots answered, small holes on the bottom %d still and %d after the ragdoll's (the ragdoll %s)" % (
        shots, still_h, all_h, "built" if built else "NOT built")


def tear_and_hole(C, k, part, r):
    """TearLookTest.TearAndHole in the player: a vertical stroke of 8 points over 0.8 on the garment's back (cloth.tear), then cloth.cut hole r 0.2 at FrontLine(-0.2, 0.3, 3)'s particle."""
    b = pick(C, k, part, r, "back")
    sl = probe(C, "surfaceline", key=k, part=part, renderer=r, at=b["at"], dir=[0.0, 1.0, 0.0], half=0.4, count=8)["points"]
    t = C.call({"cmd": "cloth.tear", "key": k, "part": part, "renderer": r, "points": sl}, timeout=600, check=False)
    fl = probe(C, "frontline", key=k, part=part, renderer=r, dy=-0.2, half=0.3, count=3)
    at = pick(C, k, part, r, "index", index=fl["front"])["at"]
    h = C.call({"cmd": "cloth.cut", "key": k, "part": part, "renderer": r, "kind": "hole", "at": at, "radius": 0.2}, timeout=600, check=False)
    return t.get("ok", True) is not False and h.get("ok", True) is not False, "tear %s, hole %s" % (t.get("code") or "ok", h.get("code") or "ok")


QV5_ASIDE = 3.0          # units to her right for the bake's item (the lead's 23:4x ruling: at her own place it covered the member, QPR6)


def right_of(rot):
    """The right vector (+x) of a node with Unity's Euler angles in degrees (Z, then X, then Y): Ry Rx Rz (1, 0, 0)."""
    import math
    x, y, z = (math.radians(float(a)) for a in (list(rot) + [0, 0, 0])[:3])
    v = (math.cos(z), math.sin(z) * math.cos(x), math.sin(z) * math.sin(x))
    return [math.cos(y) * v[0] + math.sin(y) * v[2], v[1], -math.sin(y) * v[0] + math.cos(y) * v[2]]


def qv_w5(C, panel=False):
    """QV5 (the Editor walk's final fixture, the lead's rulings of 22:54 and 23:4x): the masked top and bottom torn and holed (kinds 3-7 off: the inner bottom
    off), the top taken off with its item, a bake.make of the frayed bottom WITHOUT hide (hide hides the whole character), then her bottom off by state
    (chara.clothes bottom 2) and the bake's item QV5_ASIDE units to her right ("the items on the floor beside her"); the idle row plays. Present: no item holds
    a mosaic member, both carry the mark, her set keeps its size."""
    k, keys, su = U.walk_char(C, True, list(range(3, 8)), [TOP_PART, BOTTOM_PART], panel)
    rows, items, lines = [], [], []
    try:
        e1 = tear_and_hole(C, k, *keys[0])
        e2 = tear_and_hole(C, k, *keys[1])
        t = C.call({"cmd": "cloth.takeoff", "key": k, "part": TOP_PART, "item": True}, timeout=600, check=False)
        mk = C.call({"cmd": "bake.make", "key": k, "parts": ["clothes1"], "hide": False, "store": False, "name": "qv5"}, timeout=600, check=False)
        baked = (mk.get("items") or (mk.get("result") or {}).get("items") or [None])[0]
        C.frames(2)
        off = C.call({"cmd": "chara.clothes", "key": k, "states": {"bottom": 2}, "next": False}, check=False)
        C.frames(2)
        moved = "no item"
        if baked:
            objs = {o.get("key"): o for o in (C.call({"cmd": "scene"}).get("objects") or [])}
            it, ch = objs.get(baked), objs.get(k)
            if it and ch and it.get("pos") is not None:
                rx = right_of(ch.get("rot") or [0, 0, 0])
                to = [float(it["pos"][i]) + rx[i] * QV5_ASIDE for i in range(3)]
                mv = C.call({"cmd": "obj.transform", "key": baked, "pos": to}, check=False)
                moved = "%s -> %s (%s)" % ([round(float(x), 3) for x in it["pos"]], [round(x, 3) for x in to], "ok" if mv.get("ok") else bad(mv))
            else:
                moved = "the item or her node is not in the scene's objects"
            C.frames(2)
        lines.append("her bottom off by state after the bake: %s; the bake's item %s units to her right: %s" % (
            "ok" if off.get("ok") else bad(off), QV5_ASIDE, moved))
        hits, marked = 0, []
        for item in (t.get("item"), baked):
            if not item:
                marked.append(0)
                continue
            items.append(item)
            hits += len(probe(C, "walk.members", item=item, key=k)["members"])
            marked.append(probe(C, "itemmarked", item=item)["marked"])
        size1 = probe(C, "walk.members", item=items[0], key=k)["setSize"] if items else -1
        lines.append("tears %s / %s; the take-off's item %s (%s marked), the bake's item %s (%s marked); mosaic members in them %d; the set %s -> %s" % (
            e1[1], e2[1], t.get("item"), marked[0], baked, marked[1], hits, su.get("members"), size1))
        C.call({"cmd": "scene.pause", "paused": True})
        C.call(dict(ROW_IDLE, cmd="chara.anime", key=k, time=0.0, speed=1.0))
        for i in range(OV_MOMENTS):
            if i > 0:
                C.call({"cmd": "scene.step", "n": OV_FRAMES}, timeout=120)
            rows.append(U.moment(C, "idle +%d frames" % (i * OV_FRAMES)))
    finally:
        C.call({"cmd": "scene.pause", "paused": False}, check=False)
        end_walk(C, k)
    ok = e1[0] and e2[0] and t.get("item") and baked and hits == 0 and all(m > 0 for m in marked) and su.get("members", 0) > 0 and size1 == su.get("members")
    return rows, bool(ok), "; ".join(lines)


SMALL_WALKS = (3, 4)      # QV1p3 (heavy damage sets) and QV1p4 (shot holes): openings that show the member in footprints under 150 px by design


def judge_small_walk(C, cid, rows, present_ok, present_txt):
    """QV1p3 / QV1p4 by the lead's ruling of 2026-11-13 (before the dry run; the Editor's QV3 / QV4 form of 23:44): the moments' lines and (a) as 7.3's judge
    (U.judge_walk) but the presence: at least OV_JUDGED of OV_MOMENTS judged and at least OV_VISIBLE moments with the member's footprint over 0 px (v or m), the
    footprints' least / median / largest printed; markers 0 and a control in every v moment unchanged; (b) by the judge's own seeds only in the v moments
    (footprint >= 150 px) when there are any, else printed as information."""
    n = cid[4:]
    for r in rows:
        s = U.seeds_of(r)
        C.R.add("V1p%sm" % n, "INFO", "m%02d %s: kind %s, view %s, footprint %s px (most at half size %s), markers %s%s%s" % (
            r.get("i", -1), r.get("label"), r.get("kind"), r.get("view"), r.get("footprint"), r.get("most"), r.get("markers"),
            ", control %s; (b) ran %s, seeds %s of %s blocks with a member px, seeded px %s of which covered %s, their dilation %s px of which covered %s, "
            "%s blocks, %s mixed" % (r.get("control"), r.get("ran"), s.get("seeds"), s.get("memberBlocks"), s.get("seededPx"), s.get("seededCovered"),
                                     s.get("seededDilated"), s.get("seededDilatedCovered"), r.get("blocks"), r.get("mixed")) if r.get("kind") == "v" else "",
            (" (%s)" % r["why"]) if r.get("why") else ""))
    judged = [r for r in rows if r.get("kind") in ("v", "c", "m")]
    v = [r for r in judged if r["kind"] == "v"]
    kinds = {x: sum(1 for r in judged if r["kind"] == x) for x in ("v", "c", "m")}
    fps = sorted(int(r.get("footprint") or 0) for r in judged)
    seen = [x for x in fps if x > 0]
    markers = sum(r.get("markers") or 0 for r in judged)
    no_ctrl = sum(1 for r in v if not r.get("control"))
    no_seeds = [r for r in v if r.get("ran") and (U.seeds_of(r).get("error") or U.seeds_of(r).get("seeds") is None)]
    fp_bad = [r for r in v if r.get("ran") and r not in no_seeds and (U.seeds_of(r).get("seededCovered") or 0) < (U.seeds_of(r).get("seededPx") or 0)]
    short = [r for r in v if r.get("ran") and r not in no_seeds and r not in fp_bad
             and (U.seeds_of(r).get("seededDilatedCovered") or 0) < (U.seeds_of(r).get("seededDilated") or 0)]
    seeding = [r for r in v if (U.seeds_of(r).get("seeds") or 0) > 0]
    blocks_bad = [r for r in v if r.get("ran") and r not in no_seeds and (((U.seeds_of(r).get("seeds") or 0) > 0) != ((r.get("blocks") or 0) > 0))]
    b_judged = len(v) > 0
    b_ok = (not b_judged) or (all(r.get("ran") for r in v) and not no_seeds and not blocks_bad and sum(r.get("mixed", 0) for r in v) == 0 and len(seeding) > 0
                              and not fp_bad)
    a_ok = len(rows) == U.OV_MOMENTS and len(judged) >= U.OV_JUDGED and len(seen) >= U.OV_VISIBLE and markers == 0 and no_ctrl == 0
    if short:
        C.R.add(cid + "S", "WARN", "walk %s: %d moment(s) whose seeded pixels' dilation the wide pass leaves partly uncovered (the margin only): %s - to the lead "
                "at once with this run and the moment" % (n, len(short), "; ".join("m%02d %s" % (r.get("i", -1), r.get("label")) for r in short)))
    med = fps[len(fps) // 2] if fps else 0
    C.R.add(cid, "PASS" if a_ok and b_ok and present_ok else "FAIL",
            "walk %s in the player (%d moments, images in memory; the small-opening form, the lead's ruling of 2026-11-13): judged %d (%d v + %d c + %d m; bar %d), "
            "moments with the member's footprint over 0 px %d (bar %d; footprints least %s / median %s / largest %s px), marker pixels %d, v moments without the "
            "control %d; (b) %s; Present: %s (%s)"
            % (n, len(rows), len(judged), kinds["v"], kinds["c"], kinds["m"], U.OV_JUDGED, len(seen), U.OV_VISIBLE, fps[0] if fps else None, med,
               fps[-1] if fps else None, markers, no_ctrl,
               ("judged in the %d v moments: ran %d, seeding %d, every seeded px covered in %d (FAIL otherwise: %s), blocks against seeds wrong in %d, no seed "
                "count in %d, %d mixed cells" % (len(v), sum(1 for r in v if r.get("ran")), len(seeding), sum(1 for r in v if r.get("ran")) - len(fp_bad) - len(no_seeds),
                                                 ", ".join("m%02d" % r.get("i", -1) for r in fp_bad) or "none", len(blocks_bad), len(no_seeds), sum(r.get("mixed", 0) for r in v)))
               if b_judged else "no moment at 150 px: information only (the whole visible footprint's cover printed per moment)", present_ok, present_txt))


def qv1p(C):
    C.call({"cmd": "scene.new"})
    C.frames(10)
    walks = []
    for n, fn in ((1, qv_w1), (2, qv_w2), (3, qv_w3), (4, qv_w4), (5, qv_w5)):
        walks.append(("QV1p%d" % n, fn, False))
        walks.append(("QV1p%dp" % n, fn, True))
    for cid, fn, panel in walks:
        if C.a.only_walks and cid.upper() not in C.a.only_walks:
            continue
        try:
            rows, ok, txt = fn(C, panel)
            judge = judge_small_walk if int(cid[4]) in SMALL_WALKS else U.judge_walk
            judge(C, cid, rows, ok, "walk %s %s: %s" % (cid[4:], "the panel's «Make cloth»" if panel else "plain cloth.use", txt))
            add, bad2 = clause2_line(rows)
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


# ---------------------------------------------------------------- (report only) the locate of walk moments, the lead's ruling of 2026-11-13 03:4x

class LocateDone(Exception):
    pass


def locate_fmt(tag, row):
    loc = row.get("locate") or {}
    s = row.get("seeds") or {}
    out = "%s: kind %s, view %s, footprint %s, markers %s, control %s; seeded px %s of which covered %s; frames %s -> %s; uncovered %s" % (
        tag, row.get("kind"), row.get("view"), row.get("footprint"), row.get("markers"), row.get("control"), s.get("seededPx"), s.get("seededCovered"),
        row.get("frame"), row.get("frameEnd"), loc.get("uncovered"))
    for x in loc.get("px") or []:
        out += ("; px (%s, %s): off %s, on %s, block %s (%s px, %s changed, mosaic colours %s), on is a block colour %s, the look draws there %s (mark off: %s), the look's "
                "nearest px %s px away, a garment in front %s (garments hidden: %s), member footprint %s" % (
                    x.get("x"), x.get("y"), x.get("off"), x.get("on"), x.get("block"), x.get("blockPx"), x.get("blockChanged"), x.get("blockColours"), x.get("onIsBlockColour"),
                    x.get("lookAtPx"), x.get("lookOffColour"), x.get("lookDistPx"), x.get("garmentInFront"), x.get("noGarmentsColour"), x.get("memberFootprint")))
    if loc.get("garmentsHidden") is not None:
        out += "; marked materials %s, garments hidden for the second capture %s" % (loc.get("markedMaterials"), loc.get("garmentsHidden"))
    return out


def locate_seq(C, cid, idx, label):
    """The moment read three times more in the same state: as read; the look off (cloth.look on false on every worn garment whose mark is on, put back after);
    the animation stopped (chara.anime speed 0 and three stepped frames)."""
    base = probe(C, "walk.moment", label=label + " (locate)", locate=True)
    C.R.add("QV1pL", "INFO", "%s m%02d %s: %s" % (cid, idx, label, locate_fmt("as read", base)))
    keys = [o.get("key") for o in (C.call({"cmd": "scene"}).get("objects") or []) if o.get("kind") == "chara"]
    offs = []
    for k in keys:
        for pp in C.call({"cmd": "cloth.parts", "key": k}, check=False).get("parts") or []:
            if not pp.get("renderer"):
                continue
            r = C.call({"cmd": "cloth.look", "key": k, "part": pp["part"], "renderer": pp["renderer"]}, check=False)
            if r.get("ok") and r.get("on") and r.get("mark") == "on":
                C.call({"cmd": "cloth.look", "key": k, "part": pp["part"], "renderer": pp["renderer"], "on": False}, check=False)
                offs.append((k, pp["part"], pp["renderer"]))
    C.frames(2)
    a_row = probe(C, "walk.moment", label=label + " (look off)", locate=True)
    C.R.add("QV1pL", "INFO", "%s m%02d control A, the look off on %s: %s" % (cid, idx, [x[2] for x in offs], locate_fmt("look off", a_row)))
    for k, part, rnd in offs:
        C.call({"cmd": "cloth.look", "key": k, "part": part, "renderer": rnd, "on": True}, check=False)
    C.frames(2)
    for k in keys:
        C.call({"cmd": "chara.anime", "key": k, "speed": 0.0}, check=False)
    C.call({"cmd": "scene.step", "n": 3}, timeout=120, check=False)
    b_row = probe(C, "walk.moment", label=label + " (speed 0)", locate=True)
    C.R.add("QV1pL", "INFO", "%s m%02d control B, the animation stopped for 3 stepped frames: %s" % (cid, idx, locate_fmt("speed 0", b_row)))


def run_locate(C):
    """--locate QV1p1p:17,QV1p3:14,...: each walk from its start (scene.new; the walk's own seeds) to the named moment, located there, then ended."""
    walks = {1: qv_w1, 2: qv_w2, 3: qv_w3, 4: qv_w4, 5: qv_w5}
    for t in [x.strip() for x in C.a.locate.split(",") if x.strip()]:
        cid, idx = t.split(":")
        idx = int(idx)
        n, panel = int(cid[4]), cid[5:] == "p"
        C.call({"cmd": "scene.new"})
        C.frames(10)
        orig = U.moment
        done = {"v": False}

        def wrapped(C2, label, _orig=orig, _cid=cid, _idx=idx, _done=done):
            row = _orig(C2, label)
            if row.get("i") == _idx and not _done["v"]:
                _done["v"] = True
                C2.R.add("QV1pL", "INFO", "%s m%02d %s: the walk's own read: %s" % (_cid, _idx, label, locate_fmt("walk", row)))
                locate_seq(C2, _cid, _idx, label)
                raise LocateDone()
            return row
        U.moment = wrapped
        try:
            walks[n](C, panel)
            C.R.add("QV1pL", "WARN", "%s: the walk ended before its moment %d" % (cid, idx))
        except LocateDone:
            pass
        except Exception as e:
            C.R.add("QV1pL", "WARN", "%s m%02d: the locate did not run: %s: %s" % (cid, idx, type(e).__name__, str(e)[:300]), traceback=traceback.format_exc(limit=6))
            C.alive()
        finally:
            U.moment = orig


def run_b(C):
    frames_off(C)
    C.frames(60)
    if C.a.locate:
        return run_locate(C)
    # QW2 (b, c) runs in session P on the probe player with frame timing stats (the lead's ruling of 2026-11-13 03:4x), not here
    steps = (("QW3", qw3b), ("QW4", qw4_8), ("QW5", qw5), ("QW6", qw6), ("QW10", qw10), ("QV1P", qv1p))
    for cid, fn in steps:
        if C.a.want(cid) or C.a.want("B") or (cid == "QW4" and C.a.want("QW8")) or (cid == "QW10" and C.a.want("QG10")) or (cid == "QV1P" and C.a.only_walks):
            guard(C, cid, fn)


def run_p(C):
    """Session P (the lead's ruling of 2026-11-13 03:4x): QW2b / QW2c on the probe player of the same HEAD with frame timing stats on (--probe-exe), the GPU timer
    (FrameTimingManager through the probe's recorder) inside one player."""
    frames_off(C)
    C.frames(60)
    guard(C, "QW2", qw2)


# ---------------------------------------------------------------- session U: QW7 through the panel

def qw7(C):
    C.call({"cmd": "scene.new"})
    C.frames(30)
    k = U.ui_add(C)
    probe(C, "ui.setup", key=k)
    C.frames(10)
    made, _ = U.make_cloth(C, k, TOP_PART, TOP_RENDERER)
    if not made:
        raise RuntimeError("«Make cloth» on her top did not end")
    press(C, "drape-garment-%d" % garment_row(C, TOP_PART, TOP_RENDERER))
    C.frames(3)
    press(C, "drape-damage-heavy")
    C.frames(5)
    dmg = probe(C, "ui.panel").get("damage")
    idle(C, k, 30)
    still(C, k)
    wait_for(C, lambda: (lambda e: e.get("found") and e.get("visible") and e.get("enabled"))(element(C, "drape-quick-tear")), 5, 3)
    g0, s0 = garment(C, k, TOP_PART, TOP_RENDERER), state(C, k)
    probe(C, "quick", clear=True)
    rec_on(C, k, TOP_PART, TOP_RENDERER, look=True)
    try:
        t0, e = press(C, "drape-quick-tear")
        wait_for(C, lambda: (lambda s: s["undos"] >= s0["undos"] + 1 and s["busy"] == "None" and s["session"] is None)(state(C, k)), 30, 3)
        C.frames(5)
        tk = rec_take(C)
    finally:
        rec_off(C)
    q = probe(C, "quick")
    rows, freq = tk["rows"], tk["frequency"]
    g1, s1 = garment(C, k, TOP_PART, TOP_RENDERER), state(C, k)
    after = [x for x in rows if x["t"] >= t0]
    first = next((x for x in after if (x.get("tris") is not None and x["tris"] != g0.get("copyTriangles")) or (x.get("ops") or 0) > (g0.get("operations") or 0)), None)
    entry = next((x for x in after if (x.get("undos") or 0) >= s0["undos"] + 1), None)
    t_first = ms_of(first["t"] - t0, freq) / 1000.0 if first else None
    t_entry = ms_of(entry["t"] - t0, freq) / 1000.0 if entry else None
    span = [x for x in after if entry is None or x["t"] <= entry["t"]]
    qd = q.get("quick") or {}
    stamps = sorted(((n_, v_) for n_, v_ in qd.items() if n_.endswith("Ts") and isinstance(v_, int) and v_), key=lambda x: x[1])
    way = "; ".join("%s +%.1f ms" % (n_, ms_of(v_ - t0, freq)) for n_, v_ in stamps)
    ops = (g1.get("operations") or 0) - (g0.get("operations") or 0)
    present = entry is not None and ops > 0 and s1["top"] == "Quick tear" and abs((dmg or 0) - HEAVY) < 1e-6
    frames = [x["frame"] for x in span]
    v, load = timed_verdict(C, present, t_entry is not None and t_entry <= BAR["QW7"])
    C.R.add("QW7", v, "«Quick tear» at 85 %% through the panel (drape-damage-heavy: «Damage» %s; '%s' = drape-quick-tear) on BR-Chan's top made cloth by «Make cloth» (added by the UI's op): the click "
            "to the entry «%s» %s s (bar 3 s, a placeholder the lead restates); operations +%d (rips %s, tears %s, holes %s, pieces %s, small holes %s, open %s); the click's %d frames: "
            "median %.2f ms, p95 %.2f, the longest %.2f; the record's stamps from the click: %s; %s"
            % (dmg, e.get("text"), s1["top"], "%.3f" % t_entry if t_entry is not None else "never", ops, qd.get("Rips"), qd.get("Tears"), qd.get("Holes"), qd.get("Pieces"),
               qd.get("SmallHoles"), qd.get("Open"), len(frames), med(frames), pct(frames, 95), max(frames or [0]), way or "no record", load), quick=q)
    judged, _ = quiet(C)
    over = t_first is None or t_first > BAR["QW7first"]
    C.R.add("QW7f", ("FAIL" if over else "PASS") if judged and present else ("WARN" if present else "FAIL"),
            "the first visible change of that click (the drawn triangles or the operations moved) %s s after it. Bar 1 s (the one-second rule: over on a quiet machine is a FAIL to the "
            "lead)%s" % ("%.3f" % t_first if t_first is not None else "never", "" if judged else "; under load, not judged (%s)" % load))


def hemsfar(C, k, part, renderer):
    return probe(C, "hemsfar", key=k, part=part, renderer=renderer)


def hems_text(h):
    return "operations %s, small holes %s, frayHems %s, row %s (mark %s, %s marked), HemsFrayed %s; hem vertices %s, far from every tear %s, of them under the far value %s%s" % (
        h.get("operations"), h.get("holes"), h.get("frayHems"), h.get("row"), h.get("mark"), h.get("marked"), h.get("hemsFrayed"), h.get("hemVerts"), h.get("far"),
        h.get("farUnder"), (" (" + h["why"] + ")") if h.get("why") else "")


def band_text(h):
    return "edgeBand %s (stored %s), the row's band %s, marked materials %s with _HS2TearRag.w %s" % (
        h.get("edgeBand"), h.get("edgeBandStored"), h.get("rowBand"), h.get("ragMarked"), h.get("ragW"))


def band_is(h, want, stored):
    w = h.get("ragW") or []
    return (h.get("edgeBand") is not None and abs(h["edgeBand"] - want) < 1e-7 and h.get("edgeBandStored") is stored and h.get("rowBand") is not None
            and abs(h["rowBand"] - want) < 1e-7 and (h.get("ragMarked") or 0) > 0 and len(w) > 0 and all(abs(x - want) < 1e-7 for x in w))


def qf11(C, k, part, r, what, trial, present, h1):
    """QF11 (the owner's trial fix F3, the lead's rulings of 2026-11-14; terms set before the first run): after «Quick tear» at the defaults through the panel the
    garment's edge band is 0 (stored nowhere, the row's band 0, every marked material's _HS2TearRag.w 0). Control: the slider «Edge band» raised through the
    panel sets it (stored, the row and the materials carry the same value > 0). The band is then taken back by cloth.look (null) so F1's rows after it read
    the state they always read."""
    cid = "QF11t" if trial else "QF11"
    C.R.add(cid, "PASS" if present and band_is(h1, 0.0, False) else "FAIL",
            "after «Quick tear» through the panel at the defaults on %s: the edge band 0, stored nowhere, the row's band 0, every marked material's _HS2TearRag.w 0 "
            "(Present: QF7's / QF8's click): %s" % (what, band_text(h1)))
    slider_drag(C, "drape-look-edgeBand", 40)
    C.frames(5)
    idle(C, k, 30)
    C.frames(5)
    h2 = hemsfar(C, k, part, r)
    b = h2.get("edgeBand") or 0.0
    C.R.add(cid + "c", "PASS" if b > 0 and band_is(h2, b, True) else "FAIL",
            "the control: the slider «Edge band» raised through the panel sets the band (stored, the row and the marked materials carry the same value > 0): entry «%s»; %s"
            % (state(C, k)["top"], band_text(h2)))
    C.call({"cmd": "cloth.look", "key": k, "part": part, "renderer": r, "values": {"edgeBand": None}})
    C.frames(5)
    idle(C, k, 30)
    C.frames(5)
    h3 = hemsfar(C, k, part, r)
    if not band_is(h3, 0.0, False):
        raise RuntimeError("QF11: the band was not taken back: " + band_text(h3))


def qf_ui(C, trial):
    """QF7 (BR-Chan's top) / QF8 (the trial jacket in session R's form) - the owner's trial fix F1 through the panel: «Make cloth», «Quick tear» at the default
    «Damage» 50 % (frayHems stays false, no far hem frays), the switch «Fray the hems» (the control), «Mend all tears» (no tear look left)."""
    cid = "QF8" if trial else "QF7"
    C.call({"cmd": "scene.new"})
    C.frames(30)
    k = U.ui_add(C)
    part, r, what = TOP_PART, TOP_RENDERER, "BR-Chan's top"
    if trial:
        missing = []
        for path, guid, no, w in U.TRIAL:
            ref = U.trial_ref(C, k, path, guid, no)
            if ref is None:
                missing.append("%s (%s#%d)" % (w, guid, no))
                continue
            C.call({"cmd": "chara.edit.item", "key": k, "path": path, "ref": ref}, timeout=300, check=False)
        if missing:
            C.R.add(cid, "WARN", "development input absent: %s is not in the catalogue; QF8 not run" % "; ".join(missing))
            return
        C.frames(10)
        wait_for(C, lambda: C.call({"cmd": "cloth.parts", "key": k}, check=False).get("ok"), 120, 5)
        still(C, k)
        tops = [p for p in C.call({"cmd": "cloth.parts", "key": k})["parts"] if p.get("part") == TOP_PART and p.get("readable")]
        r = next((p["renderer"] for p in tops if p["renderer"].endswith("_a")), None) or max(tops, key=lambda p: p.get("vertices") or 0)["renderer"]
        what = "the trial jacket " + r
    probe(C, "ui.setup", key=k)
    C.frames(10)
    made, _ = U.make_cloth(C, k, part, r)
    if not made:
        raise RuntimeError("«Make cloth» on %s did not end" % what)
    press(C, "drape-garment-%d" % garment_row(C, part, r))
    C.frames(3)
    dmg = probe(C, "ui.panel").get("damage")
    idle(C, k, 30)
    still(C, k)

    def entry_done(s0):
        return lambda: (lambda s: s["undos"] >= s0["undos"] + 1 and s["busy"] == "None" and s["session"] is None)(state(C, k))

    s0 = state(C, k)
    press(C, "drape-quick-tear")
    wait_for(C, entry_done(s0), 45, 3)
    C.frames(5)
    s1, h1 = state(C, k), hemsfar(C, k, part, r)
    present = s1["undos"] == s0["undos"] + 1 and s1["top"] == "Quick tear" and (h1.get("operations") or 0) > 0 and (h1.get("far") or 0) > 0 and abs((dmg or 0) - MEDIUM) < 1e-6
    C.R.add(cid, "PASS" if present and h1.get("frayHems") is False and h1.get("farUnder") == 0 else "FAIL",
            "«Quick tear» through the panel at the default «Damage» (%s) on %s («Make cloth» through the panel): frayHems false after its entry and 0 far hem vertices under "
            "the far value (Present: one entry «Quick tear», operations > 0, far hem vertices > 0): entries +%d «%s»; %s" % (dmg, what, s1["undos"] - s0["undos"], s1["top"], hems_text(h1)))
    qf11(C, k, part, r, what, trial, present, h1)
    # the control: the switch «Fray the hems» through the panel
    press(C, "drape-look-frayHems")
    C.frames(5)
    idle(C, k, 30)
    C.frames(5)
    h2 = hemsfar(C, k, part, r)
    C.R.add(cid + "c", "PASS" if h2.get("frayHems") is True and (h2.get("hemsFrayed") or 0) > 0 and (h2.get("farUnder") or 0) > 0 else "FAIL",
            "the control: the switch «Fray the hems» through the panel frays the far hems (frayHems true, HemsFrayed > 0, far hem vertices under the far value > 0): "
            "entry «%s»; %s" % (state(C, k)["top"], hems_text(h2)))
    # «Mend all tears» through the panel
    en = element(C, "drape-mend-tears").get("enabled")
    s2 = state(C, k)
    press(C, "drape-mend-tears")
    wait_for(C, entry_done(s2), 30, 3)
    C.frames(5)
    s3, h3 = state(C, k), hemsfar(C, k, part, r)
    C.R.add(cid + "m", "PASS" if s3["undos"] == s2["undos"] + 1 and s3["top"] == "Mend tears" and h3.get("row") is False and h3.get("operations") == 0 and h3.get("holes") == 0
            and h3.get("frayHems") is False else "FAIL",
            "«Mend all tears» through the panel (enabled %s) leaves no tear look: one entry «Mend tears», operations 0, small holes 0, frayHems false, no look row: "
            "entries +%d «%s»; %s" % (en, s3["undos"] - s2["undos"], s3["top"], hems_text(h3)))


def run_u(C):
    frames_off(C)
    C.frames(60)
    if C.a.want("QW7") or C.a.want("U"):
        guard(C, "QW7", qw7)
    if C.a.want("QF7") or C.a.want("U"):
        guard(C, "QF7", lambda c: qf_ui(c, False))
    if C.a.want("QF8") or C.a.want("U"):
        guard(C, "QF8", lambda c: qf_ui(c, True))


# ---------------------------------------------------------------- S: QS4, both orders with the 73f player

def raw_member(text, key):
    """The raw text of the first value of "key" in a JSON text (strings and nesting respected), or None: what "byte-equal" compares."""
    i = text.find('"%s"' % key)
    if i < 0:
        return None
    j = text.index(":", i + len(key) + 2) + 1
    while text[j] in " \t\r\n":
        j += 1
    depth, s, esc, start = 0, False, False, j
    for p in range(j, len(text)):
        ch = text[p]
        if s:
            if esc:
                esc = False
            elif ch == "\\":
                esc = True
            elif ch == '"':
                s = False
            continue
        if ch == '"':
            s = True
        elif ch in "[{":
            depth += 1
        elif ch in "]}":
            depth -= 1
            if depth == 0:
                return text[start:p + 1]
        elif ch == "," and depth == 0:
            return text[start:p]
    return None


def scene_text(path):
    with zipfile.ZipFile(path) as z:
        return z.read("scene.json").decode("utf-8")


def qs4_file(path, renderer):
    cl = scene_cloth(path)
    g = garment_of(cl, renderer)
    secs, dsecs = g.get("sections") or {}, g.get("def_sections") or {}
    return {"looksRaw": raw_member(scene_text(path), "looks"), "looks": canon(cl["looks"]), "s5": secs.get(5), "s6": secs.get(6), "s7": secs.get(7), "s1": secs.get(1),
            "d6": dsecs.get(6), "tags": g.get("tags"), "ops": len((g.get("log") or {}).get("operations") or []), "drape": g.get("drape"), "def": g.get("def_name")}


def groups_of(log_):
    return [(o.get("Group"), o.get("Flags")) for o in log_.get("operations") or []]


def qs4(a, R, deadline, session):
    """S1 this player makes a damage set, small holes, look values and weak spots on her real top and saves; S2 the 73f player opens it, drags the top, saves;
    S3 this player opens that file; S4 this player opens and saves each of T0's 73f files."""
    box = {}
    shared = os.path.join(a.out, "qs4")
    os.makedirs(shared, exist_ok=True)

    def s1(C):
        k = U.or_scene(C)
        use(C, k, TOP_PART, TOP_RENDERER)
        d = C.call({"cmd": "cloth.damage", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "amount": QS4_DAMAGE, "seed": QS4_SEED}, timeout=900)
        idle(C, k)
        pts = [pick(C, k, TOP_PART, TOP_RENDERER, rule)["at"] for rule in ("front", "back", "bandfront")]
        h = C.call({"cmd": "cloth.holes", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "add": [{"at": p, "radius": SHOT_R, "seed": 100 + i} for i, p in enumerate(pts)]})
        lk = C.call({"cmd": "cloth.look", "key": k, "part": TOP_PART, "renderer": TOP_RENDERER, "values": QS4_LOOK})
        b = pick(C, k, TOP_PART, TOP_RENDERER, "back")["at"]
        sl = probe(C, "surfaceline", key=k, part=TOP_PART, renderer=TOP_RENDERER, at=b, dir=[0.0, 1.0, 0.0], half=0.3, count=6)["points"]
        ws = probe(C, "weakspots", key=k, part=TOP_PART, renderer=TOP_RENDERER, points=[v for p in sl for v in p], radius=0.3, strength=1.0, **{"raise": True})
        idle(C, k)
        C.frames(5)
        log_ = probe(C, "tearlog", key=k, part=TOP_PART, renderer=TOP_RENDERER)
        tears = [x for x in C.call({"cmd": "cloth.tears", "key": k})["rows"] if x.get("renderer") == TOP_RENDERER]
        path = save_scene(C, "t73a_tearlookcheck_qs4_73a")
        dst = os.path.join(shared, "qs4_73a.hs2nscene")
        shutil.copyfile(path, dst)
        box["k"] = k
        box["s1"] = {"damage": d, "holes": len(h.get("holes") or []), "look": lk.get("values"), "weak": ws, "log": log_, "tears": tears, "path": dst, "file": qs4_file(dst, TOP_RENDERER)}

    def s2(C):
        r = C.call({"cmd": "scene.load", "path": box["s1"]["path"]}, timeout=600)
        k = box["k"]
        C.frames(10)
        dr = C.call(drag_request(k), timeout=900)
        path = save_scene(C, "t73a_tearlookcheck_qs4_73f")
        dst = os.path.join(shared, "qs4_73f.hs2nscene")
        shutil.copyfile(path, dst)
        box["s2"] = {"load": {x: r.get(x) for x in ("findings", "newerFormat", "missingRequiredExt", "built", "failed")}, "drag": dr, "path": dst, "file": qs4_file(dst, TOP_RENDERER)}

    def s3(C):
        r = C.call({"cmd": "scene.load", "path": box["s2"]["path"]}, timeout=600)
        k = box["k"]
        wait_for(C, lambda: garment(C, k, TOP_PART, TOP_RENDERER).get("built") is True, 60, 2)
        C.frames(5)
        g = garment(C, k, TOP_PART, TOP_RENDERER)
        tears = [x for x in C.call({"cmd": "cloth.tears", "key": k})["rows"] if x.get("renderer") == TOP_RENDERER]
        status = [x for x in C.call({"cmd": "cloth.status", "key": k})["rows"] if x.get("renderer") == TOP_RENDERER]
        log_ = probe(C, "tearlog", key=k, part=TOP_PART, renderer=TOP_RENDERER)
        lk = look_of(C, k, TOP_PART, TOP_RENDERER)
        path = save_scene(C, "t73a_tearlookcheck_qs4_73a_again")
        dst = os.path.join(shared, "qs4_73a_again.hs2nscene")
        shutil.copyfile(path, dst)
        box["s3"] = {"load": {x: r.get(x) for x in ("findings", "built", "failed")}, "garment": g, "tears": tears, "status": status, "log": log_, "look": lk, "file": qs4_file(dst, TOP_RENDERER)}

    def s4(C):
        rows = []
        src_dir = a.fixtures73f
        for name in QS4_FIXTURES:
            src = os.path.join(src_dir, name + ".hs2nscene")
            if not os.path.isfile(src):
                rows.append({"name": name, "missing": True})
                continue
            local = os.path.join(shared, "in_" + name + ".hs2nscene")
            shutil.copyfile(src, local)
            r = C.call({"cmd": "scene.load", "path": local}, timeout=600)
            C.frames(20)
            path = save_scene(C, "t73a_tearlookcheck_qs4b_" + name, thumb="keep")
            out = os.path.join(shared, "out_" + name + ".hs2nscene")
            shutil.copyfile(path, out)
            rows.append(dict(compare_fixture(src, out), name=name, findings=r.get("findings")))
            C.call({"cmd": "scene.new"})
            C.frames(5)
        box["s4"] = rows

    if not a.baseline_exe:
        R.add("QS4", "WARN", "not run: no 73f player (--baseline-exe)")
    else:
        session("S1", a.port, "AP", lambda C: guard(C, "QS4s1", s1))
        if "s1" in box:
            session("S2", a.port, "A", lambda C: guard(C, "QS4s2", s2), exe=os.path.abspath(a.baseline_exe))
        if "s2" in box:
            session("S3", a.port, "AP", lambda C: guard(C, "QS4s3", s3))
        if "s3" not in box:
            R.add("QS4", "FAIL", "not judged: the sessions gave %s" % sorted(x for x in box if x.startswith("s")))
        else:
            f1, f2, f3 = box["s1"]["file"], box["s2"]["file"], box["s3"]["file"]
            moved = box["s2"]["drag"].get("moved") or 0.0
            looks_eq = f1["looksRaw"] is not None and f1["looksRaw"] == f2["looksRaw"]
            s7_eq = f1["s7"] is not None and f1["s7"] == f2["s7"]
            d6_eq = f1["d6"] is not None and f1["d6"] == f2["d6"]
            ops1 = len(box["s1"]["log"]["operations"])
            ops3 = box["s3"]["tears"][0].get("operations") if box["s3"]["tears"] else None
            findings = [f for x in box["s3"]["status"] for f in (x.get("findings") or [])] + list(box["s3"]["garment"].get("findings") or [])
            mismatch = [f for f in findings if "tearMismatch" in str(f)]
            groups_eq = groups_of(box["s1"]["log"]) == groups_of(box["s3"]["log"]) and box["s1"]["log"].get("groupCount") == box["s3"]["log"].get("groupCount")
            again = f3["looksRaw"] == f1["looksRaw"] and f3["s7"] == f1["s7"] and f3["d6"] == f1["d6"]
            weak = box["s1"]["weak"] or {}
            weak_ok = weak.get("opOk") is True and (weak.get("value") or 0) > 0
            ok = looks_eq and s7_eq and d6_eq and moved >= 1.0 and ops3 == ops1 and not mismatch and groups_eq and box["s3"]["garment"].get("torn") is True and weak_ok
            R.add("QS4", "PASS" if ok else "FAIL",
                  "a 7.3a file (S1: on BR-Chan's real top cloth.damage %.1f seed %d (%s operations in %s group(s)), %d small holes, look values %s, weak spots painted %s%s (Present > 0)) opened by the 73f "
                  "player (S2: findings %s), dragged by DK1's cloth.drag (moved %.3f; Present >= 1) and saved: `looks` byte-equal %s (raw text of the member; parsed equal %s), HNCS section 7 "
                  "byte-equal %s, HNCG section 6 byte-equal %s (sections 5 %s, 1 %s against S1); opened by this player (S3): cloth.tears operations %s of %d, findings %s (tearMismatch %d), "
                  "torn %s, the groups and flags of 9.6 as S1's %s (%s), the look's row %s with %s holes; S3's own save keeps the three as S1's %s. Compared: the blobs' sections in Python"
                  % (QS4_DAMAGE, QS4_SEED, ops1, box["s1"]["log"].get("groupCount"), box["s1"]["holes"], box["s1"]["look"], weak.get("value"),
                     "" if weak.get("opOk") else " (refused: %s %s)" % (weak.get("opCode"), weak.get("opError")),
                     box["s2"]["load"].get("findings"), moved, looks_eq, f1["looks"] == f2["looks"], s7_eq, d6_eq, "equal" if f1["s5"] == f2["s5"] else "rewritten",
                     "equal" if f1["s1"] == f2["s1"] else "rewritten", ops3, ops1, findings[:6], len(mismatch), box["s3"]["garment"].get("torn"), groups_eq,
                     groups_of(box["s3"]["log"])[:12], box["s3"]["look"].get("mark"), box["s3"]["look"].get("holes"), again),
                  s1=box["s1"], s2=box["s2"]["load"], s3={x: box["s3"][x] for x in ("load", "garment", "tears")})
    session("S4", a.port, "A", lambda C: guard(C, "QS4s4", s4))
    rows = box.get("s4") or []
    if not rows:
        R.add("QS4b", "FAIL", "not judged: S4 gave no rows")
        return
    missing = [r["name"] for r in rows if r.get("missing")]
    if missing:
        R.add("QS4bdev", "WARN", "development input absent: %d of T0's 73f files not in %s (%s)" % (len(missing), a.fixtures73f, ", ".join(missing)))
    read = [r for r in rows if not r.get("missing")]
    bad_ = [r for r in read if not r["equal"]]
    R.add("QS4b", "PASS" if read and not bad_ else "FAIL",
          "T0's 73f files opened and saved by this player (thumb keep, their clock): %d read; every zip entry but scene.json byte-equal and scene.json equal without nodes/*/chara/look "
          "in %d of %d (%s); scene.json byte-equal as a whole in %d (the head look runs after a load: T0's README); Present: cloth entries %d, drapes %d, a definition %d"
          % (len(read), len(read) - len(bad_), len(read), "; ".join("%s: %s" % (r["name"], r["why"]) for r in bad_) or "all", sum(1 for r in read if r["sceneRaw"]),
             sum(r["cloth"] for r in read), sum(r["drapes"] for r in read), sum(r["defs"] for r in read)), rows=rows)


def drop_look(doc):
    for n in doc.get("nodes") or []:
        ch = n.get("chara") if isinstance(n, dict) else None
        if isinstance(ch, dict):
            ch.pop("look", None)
    return doc


def compare_fixture(src, out):
    """A 73f file against this player's save of it: the bytes before the zip (the kept thumbnail), the entries' names in order, every entry but scene.json
    byte-equal, scene.json equal without nodes/*/chara/look."""
    a_, b_ = open(src, "rb").read(), open(out, "rb").read()

    def prefix(d):
        i = d.find(b"IEND")
        return d[:i + 8] if d[:8] == b"\x89PNG\r\n\x1a\n" and i > 0 else b""
    why = []
    if prefix(a_) != prefix(b_):
        why.append("the thumbnail's bytes differ")
    with zipfile.ZipFile(src) as za, zipfile.ZipFile(out) as zb:
        na, nb = za.namelist(), zb.namelist()
        if na != nb:
            why.append("entries %s -> %s" % (sorted(set(na) ^ set(nb))[:6], "order" if set(na) == set(nb) else "set"))
        for n in na:
            if n == "scene.json" or n not in nb:
                continue
            if za.read(n) != zb.read(n):
                why.append(n + " differs")
        ta, tb = za.read("scene.json"), zb.read("scene.json") if "scene.json" in nb else b""
        da, db = json.loads(ta.decode("utf-8")), json.loads(tb.decode("utf-8")) if tb else {}
        if canon(drop_look(da)) != canon(drop_look(db)):
            why.append("scene.json differs beyond the head look")
        cl = scene_cloth(src)
    return {"equal": not why, "why": "; ".join(why) or "equal", "sceneRaw": ta == tb, "cloth": len(cl["garments"]), "drapes": sum(1 for g in cl["garments"] if g.get("drape")),
            "defs": sum(1 for g in cl["garments"] if g.get("def_name"))}


# ---------------------------------------------------------------- the rehearsal: QP11 (spec 17.8 steps 1-6 through ui.input)

Step = U.Step


def watch(C, k, part, renderer, act, done, cap):
    """The recorder armed on the garment with the look (ops, drawn triangles, holes, marked materials per frame), act() (returns the press's clock), frames until
    done() or cap seconds (at least 1 s), the rows taken."""
    rec_on(C, k, part, renderer, look=True)
    try:
        t0 = act()
        end, one = time.time() + cap, time.time() + 1.0
        while time.time() < end and (time.time() < one or not done()):
            C.frames(3)
        tk = rec_take(C)
    finally:
        rec_off(C)
    return t0, tk["rows"], tk["frequency"]


def changed_at(rows, t0, freq, keys=("ops", "tris", "holes", "marked")):
    """Seconds from t0 to the first recorder row whose garment differs from the first row at or after t0 in one of keys (None: never)."""
    after = [x for x in rows if x["t"] >= t0]
    if not after:
        return None, {}
    base = {kk: after[0].get(kk) for kk in keys}
    for x in after[1:]:
        if any(x.get(kk) != base[kk] for kk in keys):
            return ms_of(x["t"] - t0, freq) / 1000.0, {kk: (base[kk], x.get(kk)) for kk in keys if x.get(kk) != base[kk]}
    return None, {}


def snap(C, k, part, renderer):
    g = garment(C, k, part, renderer)
    return {"ops": g.get("operations") or 0, "tris": g.get("copyTriangles"), "holes": g.get("holes") or 0, "mark": g.get("mark"), "built": g.get("built")}


def busy_done(C, k):
    return lambda: (lambda s: s["busy"] == "None" and s["session"] is None)(state(C, k))


def cut_after(C, k, part, renderer, wait=0.3):
    end = time.time() + wait
    while time.time() < end:
        C.frames(2)
    return probe(C, "cutpx", key=k, part=part, renderer=renderer)


def quick_click(C, k, part, renderer, sid, what):
    """«Quick tear» through the panel: its visible change (the operations or the drawn mesh) within 1 s; the record's counts."""
    s0 = state(C, k)
    probe(C, "quick", clear=True)
    g0 = snap(C, k, part, renderer)
    t0, rows, freq = watch(C, k, part, renderer, lambda: press(C, "drape-quick-tear")[0],
                           lambda: (lambda s: s["undos"] >= s0["undos"] + 1 and s["busy"] == "None" and s["session"] is None)(state(C, k)), 30)
    tm, moved = changed_at(rows, t0, freq)
    g1, s1 = snap(C, k, part, renderer), state(C, k)
    q = (probe(C, "quick").get("quick") or {})
    cp = probe(C, "cutpx", key=k, part=part, renderer=renderer)
    Step(C, sid, what).report(g1["ops"] > g0["ops"], tm is not None and tm <= BAR["second"],
                              "the first change at %s s (%s); operations %d -> %d, small holes %d -> %d, the entry «%s» (+%d); the click: rips %s, tears %s, holes %s, pieces %s, small holes %s, "
                              "frayed hems %s, open %s; the look's pixels %s (noise %s, marked %s)" % ("%.3f" % tm if tm is not None else "never", moved, g0["ops"], g1["ops"], g0["holes"],
                                                                                                       g1["holes"], s1["top"], s1["undos"] - s0["undos"], q.get("Rips"), q.get("Tears"),
                                                                                                       q.get("Holes"), q.get("Pieces"), q.get("SmallHoles"), q.get("FrayHems"), q.get("Open"),
                                                                                                       cp.get("cutPx"), cp.get("noise"), cp.get("marked")))
    return g1, q


def press_watch(C, k, part, renderer, sid, what, name, child="", keys=("ops", "tris", "holes", "marked"), want=None):
    """A press with its change measured (the recorder's garment rows), want(g0, g1) the step's own test of what changed."""
    g0 = snap(C, k, part, renderer)
    t0, rows, freq = watch(C, k, part, renderer, lambda: press(C, name, child)[0], busy_done(C, k), 10)
    tm, moved = changed_at(rows, t0, freq, keys)
    g1 = snap(C, k, part, renderer)
    ok = want(g0, g1) if want else tm is not None
    Step(C, sid, what).report(ok, tm is not None and tm <= BAR["second"], "the first change at %s s (%s); operations %d -> %d, small holes %d -> %d, the mark %s -> %s; the entry «%s»" % (
        "%.3f" % tm if tm is not None else "never", moved, g0["ops"], g1["ops"], g0["holes"], g1["holes"], g0["mark"], g1["mark"], state(C, k)["top"]))
    return g0, g1


def look_press(C, k, part, renderer, sid, what, act):
    """A press of the «Tear look» section: the row's values and the look's pixels before and after (read 0.3 s and 1 s after the press: the one-second rule)."""
    v0 = look_of(C, k, part, renderer).get("values") or {}
    c0 = probe(C, "cutpx", key=k, part=part, renderer=renderer)
    act()
    c1 = cut_after(C, k, part, renderer, 0.3)
    c2 = c1 if abs((c1.get("cutPx") or 0) - (c0.get("cutPx") or 0)) > max(c0.get("noise") or 0, c1.get("noise") or 0) else cut_after(C, k, part, renderer, 0.7)
    v1 = look_of(C, k, part, renderer).get("values") or {}
    vch = {x: (v0.get(x), v1.get(x)) for x in v1 if v0.get(x) != v1.get(x)}
    noise = max(c0.get("noise") or 0, c1.get("noise") or 0, c2.get("noise") or 0)
    in_time = abs((c1.get("cutPx") or 0) - (c0.get("cutPx") or 0)) > noise
    seen = abs((c2.get("cutPx") or 0) - (c0.get("cutPx") or 0)) > noise
    Step(C, sid, what).report(bool(vch) or seen, in_time, "values changed %s; the look's pixels %s -> %s at 0.3 s -> %s by 1 s (noise %s, marked %s -> %s)" % (
        vch, c0.get("cutPx"), c1.get("cutPx"), c2.get("cutPx"), noise, c0.get("marked"), c2.get("marked")))
    return vch, c2


def press_el(C, name, child=""):
    """A click on an element of any panel (7.3's press first brings the Drape panel forward, which would hide the Ragdoll or the Chara to Item panel)."""
    probe(C, "ui.el", name=name, child=child, reveal=True)
    C.frames(3)
    e = probe(C, "ui.el", name=name, child=child, reveal=False)
    if not e.get("found") or not e.get("visible"):
        raise RuntimeError("the element %s%s is not shown: %s" % (name, ("/" + child) if child else "", bad(e)))
    t0, _ = now(C)
    ui_in(C, [pt(e["x"], e["y"], "click")])
    return t0, e


def show_panel(C, panel):
    """(T's dry run dryR, 2026-11-13) A panel opened as the View menu opens it (ui.action <panel>.panel: the module makes the panel at its first show; ui.panel
    alone found no Ragdoll panel), then shown and focused."""
    C.call({"cmd": "ui.action", "action": panel + ".panel"}, check=False)
    C.frames(3)
    C.call({"cmd": "ui.panel", "panel": panel, "op": "show"}, check=False)
    C.frames(5)


def slider_drag(C, name, dx):
    """A slow drag of a NumberSlider's handle (its child "slider" when it has one) by dx panel px."""
    e = element(C, name, "slider")
    if not e.get("found") or not e.get("visible"):
        e = element(C, name)
    if not e.get("found") or not e.get("visible"):
        raise RuntimeError("the slider %s is not shown: %s" % (name, bad(e)))
    t0, _ = now(C)
    U.drag(C, (e["x"], e["y"]), (e["x"] + dx, e["y"]), 20)
    return t0, e


def best_view(C, k, part, r, dist):
    """(T2's route after the locate diagR, 2026-11-13) The view where ui.spot meets the garment soonest: of the yaws 180 / 90 / 270 / 0 at dist, the one whose
    first met candidate comes earliest (from the front the trial's long jacket covers its short skirt: 1 of about 218 candidates met it). Returns the yaw and
    each yaw's (found, tried); the view is left at that yaw."""
    seen = []
    for yaw in (180.0, 90.0, 270.0, 0.0):
        probe(C, "ui.view", key=k, yaw=yaw, dist=dist)
        C.frames(5)
        s = probe(C, "ui.spot", key=k, part=part, renderer=r)
        seen.append((yaw, bool(s.get("found")), s.get("tried")))
    ok = [x for x in seen if x[1]]
    yaw = min(ok, key=lambda x: x[2] or 0)[0] if ok else 180.0
    probe(C, "ui.view", key=k, yaw=yaw, dist=dist)
    C.frames(5)
    return yaw, seen


# (F2's route fix, the lead's rulings of 2026-11-14 after F2's measurement: in 104 rounds every stroke through a ui.mendspot point that mended nothing had its
# down point off the garment - the drape tool takes a stroke for the garment its press's pick meets - or came 0.16 s after a scan frame of 2.3 s, which
# restarts the stillness watch so the tool refuses the press with «pause»; every press the tool claimed on the garment mended) QP11.4a's stroke: the down point
# MEND_DOWN and the up point MEND_UP from ui.mendspot's point; every candidate of a view scanned, in slices of MEND_SLICE with a frame between (no frame near
# 1 s); MEND_SETTLE s of real time with frames running between the scan's end and the press; the probe's radius stays 0.2 (the tool's size is 0.4). No
# fallback spot: no point in either view is a counted FAIL with both scans.
MEND_DOWN, MEND_UP, MEND_SLICE, MEND_SETTLE = (-40.0, 0.0), (40.0, 0.0), 100, 0.6


def mend_spot(C, k, part, renderer):
    """QP11.4a's route: of the views from the front (yaw 180), else from behind (0), the first ui.mendspot point where the «Mend» brush of radius 0.2 touches
    a tear and the stroke's down point (point + MEND_DOWN) lies in the view on the garment by the view's own pick (the drape tool's rule), its up point in the
    view; every candidate of a view, in slices with a frame between; then MEND_SETTLE s of frames. Returns (the point or None, the scans per view: candidates
    tried, points touching a tear, how many of them the down check rejected, the per-slice counts and times); the view is left at the point's yaw (or at the
    last one tried)."""
    ms, scans = None, []
    for yaw in (180.0, 0.0):
        probe(C, "ui.view", key=k, yaw=yaw)
        C.frames(10)
        start, sl, t0 = -1, [], time.perf_counter()
        while True:
            w0 = time.perf_counter()
            m = probe(C, "ui.mendspot", key=k, part=part, renderer=renderer, radius=0.2, cap=MEND_SLICE, start=start, down=list(MEND_DOWN), up=list(MEND_UP))
            sl.append({"tried": m.get("tried") or 0, "touching": m.get("touching") or 0, "rejected": m.get("downOff") or 0,
                       "ms": round((time.perf_counter() - w0) * 1000.0, 1)})
            if m.get("found"):
                ms = dict(m, yaw=yaw, tried=sum(x["tried"] for x in sl))
                break
            start = m.get("next")
            if start is None or start < 0:
                break
            C.frames(1)
        scans.append({"yaw": yaw, "found": ms is not None, "tried": sum(x["tried"] for x in sl), "touching": sum(x["touching"] for x in sl),
                      "rejected": sum(x["rejected"] for x in sl), "slices": len(sl), "ms": round((time.perf_counter() - t0) * 1000.0, 1),
                      "longestSliceMs": max(x["ms"] for x in sl), "perSlice": [(x["tried"], x["touching"], x["rejected"]) for x in sl]})
        if ms:
            break
    end = time.time() + MEND_SETTLE
    while time.time() < end:
        C.frames(2)
    return ms, scans


def mend_scans_text(scans):
    return "; ".join("yaw %d: %s after %d candidates in %d slices (%.0f ms, the longest slice %.0f ms), %d touching a tear, %d of them rejected by the down "
                     "check; per slice (tried, touching, rejected) %s" % (x["yaw"], "found" if x["found"] else "none", x["tried"], x["slices"], x["ms"],
                                                                          x["longestSliceMs"], x["touching"], x["rejected"], x["perSlice"]) for x in scans)


def rehearsal(C):
    C.call({"cmd": "scene.new"})
    C.frames(30)
    k = U.ui_add(C)
    worn, missing = 0, []
    for path, guid, no, what in U.TRIAL:
        ref = U.trial_ref(C, k, path, guid, no)
        if ref is None:
            missing.append("%s (%s#%d)" % (what, guid, no))
            continue
        r = C.call({"cmd": "chara.edit.item", "key": k, "path": path, "ref": ref}, timeout=300, check=False)
        worn += 1 if r.get("ok") else 0
    if missing:
        C.R.add("QP11dev", "WARN", "development input absent: %s is not in the catalogue; not worn" % "; ".join(missing))
    C.frames(10)
    still(C, k)
    parts = C.call({"cmd": "cloth.parts", "key": k})["parts"]
    skirt = max([p for p in parts if p.get("part") == BOTTOM_PART and p.get("readable")], key=lambda p: p.get("vertices") or 0)["renderer"]
    tops = [p for p in parts if p.get("part") == TOP_PART and p.get("readable")]
    top = next((p["renderer"] for p in tops if p["renderer"].endswith("_a")), None) or max(tops, key=lambda p: p.get("vertices") or 0)["renderer"]
    C.R.add("QP11set", "PASS", "BR-Chan added by the UI's op with the defaults, %d of %d trial items worn; the jacket %s, the skirt %s" % (worn, len(U.TRIAL), top, skirt))
    probe(C, "ui.setup", key=k)
    C.frames(10)
    ui_state = C.call({"cmd": "ui.state"})
    drape_shown = any(p.get("id") == "drape" and p.get("visible") for p in ui_state.get("panels") or [])
    Step(C, "QP11.1v", "View → Drape: the Drape panel shown (ui.state)").report(drape_shown, True, "panels %s" % [p.get("id") for p in ui_state.get("panels") or [] if p.get("visible")])
    # ---- step 1: the jacket: «Make cloth», «Quick tear» at 50 % twice, «Mend the last tear», undo, redo
    press(C, "drape-garment-%d" % garment_row(C, TOP_PART, top))
    C.frames(3)
    t0, _ = press(C, "drape-make")
    t_built = None
    end = time.time() + 30
    while time.time() < end:
        if garment(C, k, TOP_PART, top).get("built"):
            t_built = (now(C)[0] - t0) / float(now(C)[1])
            break
        C.frames(2)
    made = wait_for(C, lambda: (lambda s, p: s["field"] == "ready" and s["busy"] == "None" and p.get("makeDone") is not False)(state(C, k), probe(C, "ui.panel")), 120, 5)
    still(C, k)
    Step(C, "QP11.1a", "«Make cloth» on the jacket: the cloth instance").report(t_built is not None, t_built is not None and t_built <= BAR["second"],
                                                                               "the instance after %s s, the flaps' removal and the field ready %s" % ("%.2f" % t_built if t_built is not None else "never", made))
    dmg = probe(C, "ui.panel").get("damage")
    C.R.add("QP11.1d0", "PASS" if dmg is not None and abs(dmg - MEDIUM) < 1e-6 else "WARN", "«Damage» as the panel shows it before the first click: %s (the default 50 %%)" % dmg)
    g1, _ = quick_click(C, k, TOP_PART, top, "QP11.1b", "«Quick tear» at 50 %: tears, a hole and small holes appear, frayed")
    still(C, k)
    g2, _ = quick_click(C, k, TOP_PART, top, "QP11.1c", "«Quick tear» again: more")
    still(C, k)
    press_watch(C, k, TOP_PART, top, "QP11.1e", "«Mend the last tear»: the second click goes away as a whole", "drape-mend-last",
                want=lambda a0, a1: a1["ops"] == g1["ops"] and a1["holes"] == g1["holes"])
    u0, u1, uhow = U.undo_key(C, k)
    C.frames(5)
    gu = snap(C, k, TOP_PART, top)
    r0, r1, rhow = U.redo_key(C, k)
    C.frames(5)
    gr = snap(C, k, TOP_PART, top)
    Step(C, "QP11.1f", "undo and redo (keys): the second click back, then gone again").report(gu["ops"] == g2["ops"] and gr["ops"] == g1["ops"], True,
                                                                                            "undo by %s: operations %d (the second click's %d); redo by %s: %d (the first's %d)" % (
                                                                                                uhow, gu["ops"], g2["ops"], rhow, gr["ops"], g1["ops"]))
    # ---- step 2: «Tear look»: «Fine», «Bold», the sliders, «Show the frayed look»
    probe(C, "ui.view", key=k, dist=30.0)
    C.frames(10)
    look_press(C, k, TOP_PART, top, "QP11.2a", "«Fine»: the look's values and pixels change", lambda: press(C, "drape-look-fine"))
    look_press(C, k, TOP_PART, top, "QP11.2b", "«Bold»: back", lambda: press(C, "drape-look-bold"))
    near = []
    for dist in (30.0, 8.0):
        probe(C, "ui.view", key=k, dist=dist)
        C.frames(10)
        near.append(probe(C, "cutpx", key=k, part=TOP_PART, renderer=top))
    C.R.add("QP11.2c", "INFO", "«Bold» at a full-length view (distance 30): the look's pixels %s; in a close-up (distance 8): %s" % (near[0].get("cutPx"), near[1].get("cutPx")))
    probe(C, "ui.view", key=k, dist=30.0)
    C.frames(10)
    # (trial fix F3, the lead's ruling of 2026-11-14: «Edge band» is 0 by default, so its drag goes right; it went left from the old default 1.5 mm)
    for name in ("frayWidth", "threads", "threadPitch", "threadLength", "ragged", "raggedSize", "edgeTint", "edgeBand"):
        look_press(C, k, TOP_PART, top, "QP11.2s_" + name, "a slow drag of «%s»'s slider: the value and the look's pixels change" % name,
                   lambda n=name: slider_drag(C, "drape-look-" + n, -40 if n in ("ragged", "raggedSize") else 40))
    look_press(C, k, TOP_PART, top, "QP11.2r", "«Bold» again after the sliders", lambda: press(C, "drape-look-bold"))
    look_press(C, k, TOP_PART, top, "QP11.2d", "«Show the frayed look» off: the look's pixels go", lambda: press(C, "drape-look-on"))
    look_press(C, k, TOP_PART, top, "QP11.2e", "«Show the frayed look» on: they come back", lambda: press(C, "drape-look-on"))
    # ---- step 3: the skirt at 85 % and 100 %, «Mend the last tear», «Same look for all garments»
    probe(C, "ui.view", key=k, bone="cf_J_Hips", dist=20.0)
    C.frames(10)
    press(C, "drape-garment-%d" % garment_row(C, BOTTOM_PART, skirt))
    C.frames(3)
    made_s, _ = U.make_cloth(C, k, BOTTOM_PART, skirt)
    Step(C, "QP11.3a", "«Make cloth» on the skirt").report(made_s, True, "made %s" % made_s)
    press(C, "drape-damage-heavy")
    C.frames(5)
    d85 = probe(C, "ui.panel").get("damage")
    Step(C, "QP11.3b", "«Damage» 85 %").report(d85 is not None and abs(d85 - HEAVY) < 1e-6, True, "the panel's «Damage» %s" % d85)
    still(C, k)
    _, q85 = quick_click(C, k, BOTTOM_PART, skirt, "QP11.3c", "«Quick tear» at 85 %: rips from the hem, a hole with flaps, pieces torn away")
    C.R.add("QP11.3c_share", "INFO", "the open share at 85 %%: %s (about a fifth wanted; printed, not judged here), pieces %s" % (q85.get("Open"), q85.get("Pieces")))
    still(C, k)
    U.undo_key(C, k)
    C.frames(5)
    e = element(C, "drape-damage", "slider")
    if not e.get("found"):
        e = element(C, "drape-damage")
    U.drag(C, (e["x"], e["y"]), (e["x"] + max(400.0, e.get("w") or 0), e["y"]), 20)     # past the slider's end: it holds at 100 %
    C.frames(5)
    d100 = probe(C, "ui.panel").get("damage")
    Step(C, "QP11.3d", "undo, then «Damage» to 100 % (the slider dragged to its end)").report(d100 is not None and abs(d100 - 1.0) < 1e-6, True, "the panel's «Damage» %s" % d100)
    still(C, k)
    gq, q100 = quick_click(C, k, BOTTOM_PART, skirt, "QP11.3e", "«Quick tear» at 100 %")
    C.R.add("QP11.3e_share", "INFO", "the open share at 100 %%: %s (about a third wanted; printed, not judged here), pieces %s" % (q100.get("Open"), q100.get("Pieces")))
    still(C, k)
    press_watch(C, k, BOTTOM_PART, skirt, "QP11.3f", "«Mend the last tear» brings the pieces back", "drape-mend-last", want=lambda a0, a1: a1["ops"] < a0["ops"])
    # (the lead's ruling of 2026-11-13 after the trial fix F1, a restated line set before its first result: the old 3g passed only because the clicks had set
    # «Fray the hems» on the jacket, and never showed that the copy carries a value the user chose) 3g: «Fine» on the chosen garment of step 3 (the skirt)
    # through the panel, then «Same look for all garments of {her}»: exactly one entry «Tear look», and every clothes garment of hers the copy reaches holds the
    # skirt's nine copied values (cloth.look's values compared). 3g2 (control): the same button again makes no entry (equal values: nothing to do).
    nine = ("frayWidth", "threads", "threadPitch", "threadLength", "ragged", "raggedSize", "edgeTint", "edgeBand", "frayHems")

    def look_values(part, r):
        x = C.call({"cmd": "cloth.look", "key": k, "part": part, "renderer": r}, check=False)
        return {n: (x.get("values") or {}).get(n) for n in nine} if x.get("ok") else None

    clothes = [(p["part"], p["renderer"]) for p in C.call({"cmd": "cloth.parts", "key": k})["parts"]
               if (p.get("part") or "").startswith("clothes:") and p.get("renderer") and (p["part"], p["renderer"]) != (BOTTOM_PART, skirt)]
    vs0, sf0 = look_values(BOTTOM_PART, skirt), state(C, k)
    press(C, "drape-look-fine")
    C.frames(5)
    vs, s0 = look_values(BOTTOM_PART, skirt), state(C, k)
    press(C, "drape-look-same")
    C.frames(5)
    s1 = state(C, k)
    got = {"%s %s" % pr: look_values(*pr) for pr in clothes}
    differ = sorted(n for n, v in got.items() if v != vs)
    Step(C, "QP11.3g", "«Fine» on the skirt, then «Same look for all garments of {her}»: one entry «Tear look», every clothes garment holds the skirt's copied values").report(
        vs is not None and vs != vs0 and s0["undos"] == sf0["undos"] + 1 and len(got) > 0 and s1["undos"] == s0["undos"] + 1 and s1["top"] == "Tear look" and not differ, True,
        "«Fine»: entries +%d, the skirt's values %s -> %s; the copy: entries +%d «%s»; %d clothes garments read, differing from the skirt's: %s" % (
            s0["undos"] - sf0["undos"], vs0, vs, s1["undos"] - s0["undos"], s1["top"], len(got), {n: got[n] for n in differ} if differ else "none"))
    press(C, "drape-look-same")
    C.frames(5)
    s2 = state(C, k)
    C.R.add("QP11.3g2", "PASS" if s2["undos"] == s1["undos"] and s2["top"] == s1["top"] else "FAIL",
            "(control) «Same look for all garments of {her}» again with equal values makes no entry: entries +%d «%s»" % (s2["undos"] - s1["undos"], s2["top"]))
    # back to the state the later steps started from in the row of record, apart from R1's frayHems: the two entries undone (every garment at «Bold» again)
    undo_n(C, 2, "Tear look")
    C.frames(5)
    # ---- step 4: «Mend» over a tear of the skirt; «Weak spots» on the jacket's elbows, then «Quick tear» on it
    press(C, "drape-damage-medium")
    C.frames(3)
    still(C, k)
    quick_click(C, k, BOTTOM_PART, skirt, "QP11.4s", "(setup of step 4) «Quick tear» at 50 % on the skirt: tears to mend")
    still(C, k)
    U.tool_mode(C, "mend")
    # (T's dry run dryR, a route) the stroke goes through a view point where the brush touches a tear (the probe asks the brush's own rule, TouchedOps, at
    # radius 0.2), from the front and else from behind, as the owner paints over a tear he sees; the old front spot met no tear. (F2's route fix) the stroke
    # begins on the skirt (mend_spot: its down point by the view's own pick) and comes MEND_SETTLE s after the scan; no such point: a FAIL, no fallback spot
    ms, scans = mend_spot(C, k, BOTTOM_PART, skirt)
    if not ms:
        C.R.add("QP11.4a", "FAIL", "«Mend» mode: a stroke over a tear of the skirt: no stroke start on the garment (no view point where the brush of radius 0.2 "
                "touches a tear with the stroke's down point on the skirt by the view's pick, from the front or from behind; no stroke made) - to the lead; "
                "the scans: %s" % mend_scans_text(scans))
    else:
        g0 = snap(C, k, BOTTOM_PART, skirt)
        t0, rows, freq = watch(C, k, BOTTOM_PART, skirt, lambda: (now(C)[0], U.drag(C, (ms["x"] + MEND_DOWN[0], ms["y"] + MEND_DOWN[1]),
                                                                                        (ms["x"] + MEND_UP[0], ms["y"] + MEND_UP[1]), 20))[0], busy_done(C, k), 10)
        tm, mv = changed_at(rows, t0, freq)
        g1 = snap(C, k, BOTTOM_PART, skirt)
        Step(C, "QP11.4a", "«Mend» mode: a stroke over a tear of the skirt: the tear under it closes").report(
            g1["ops"] < g0["ops"], tm is not None and tm <= BAR["second"] + 0.5,
            "operations %d -> %d, small holes %d -> %d; the first change %s s after the press (the stroke takes about half a second); the stroke's point %s; "
            "its down point %s, the view's pick there %s (%s); the scans: %s %s" % (
                g0["ops"], g1["ops"], g0["holes"], g1["holes"], "%.3f" % tm if tm is not None else "never",
                {x: ms.get(x) for x in ("x", "y", "yaw", "ops", "particle", "tried")}, [round(v, 1) for v in ms.get("down") or []], ms.get("downPick"),
                ms.get("downPart"), mend_scans_text(scans), mv))
    probe(C, "ui.view", key=k, yaw=180.0)
    C.frames(5)
    U.tool_mode(C, "off")
    press(C, "drape-garment-%d" % garment_row(C, TOP_PART, top))
    C.frames(3)
    U.tool_mode(C, "weakSpots")
    probe(C, "ui.view", key=k, dist=22.0)
    C.frames(10)
    el = bones(C, k, ["cf_J_ArmLow01_L", "cf_J_ArmLow01_R"])
    # (T's dry run dryR, a route) the elbows' screen points through ui.spot: a view point on the jacket near each elbow that the view's pick meets (the bones'
    # own projection fell outside the view's element in the dry run)
    pts = []
    for b in ("cf_J_ArmLow01_L", "cf_J_ArmLow01_R"):
        try:
            sp_e = U.spot(C, k, TOP_PART, top, near=el[b], within=0.35)
            pts.append((sp_e["x"], sp_e["y"], True) if sp_e.get("found") else (0.0, 0.0, False))
        except RuntimeError:
            pts.append((0.0, 0.0, False))
    w0 = garment(C, k, TOP_PART, top).get("weakPainted") or 0
    for x, y, inview in pts:
        if inview:
            U.drag(C, (x - 15, y - 10), (x + 15, y + 10), 12)
            C.frames(3)
    w1 = garment(C, k, TOP_PART, top).get("weakPainted") or 0
    Step(C, "QP11.4b", "«Weak spots» mode: the jacket's elbows painted").report(w1 > w0, True, "the definition's painted vertices %d -> %d (elbows on the screen, found %s)" % (
        w0, w1, [(round(x), round(y), v) for x, y, v in pts]))
    U.tool_mode(C, "off")
    still(C, k)
    quick_click(C, k, TOP_PART, top, "QP11.4c", "«Quick tear» on the jacket after the weak spots: new tears (they should gather at the elbows: the owner's eye)")
    # ---- step 5: the Ragdoll panel: build, «Shoot» the jacket and the skirt; the switch off: no new holes
    show_panel(C, "ragdoll")
    s0 = state(C, k)
    t0, _ = press_el(C, "ragdoll-make")
    ok_b = wait_for(C, lambda: state(C, k).get("ragdoll") is True, 3, 2)
    Step(C, "QP11.5a", "the Ragdoll panel: «Build» her ragdoll").report(ok_b, ok_b, "a body %s (entries +%d)" % (state(C, k).get("ragdoll"), state(C, k)["undos"] - s0["undos"]))
    press_el(C, "ragdoll-shoot")
    C.frames(3)
    probe(C, "ui.view", key=k, dist=24.0)
    C.frames(5)
    shots, views = {}, {}
    for part, r in ((TOP_PART, top), (BOTTOM_PART, skirt)):
        if part == BOTTOM_PART:
            views[r] = best_view(C, k, part, r, 24.0)
        h0 = look_of(C, k, part, r).get("holes") or 0
        t_hole = None
        for i in range(3):
            try:
                sp = U.spot(C, k, part, r)
            except RuntimeError:
                break
            t_click = time.time()
            ui_in(C, [pt(sp["x"], sp["y"], "down"), pt(sp["x"], sp["y"], "up")], 2)
            while time.time() < t_click + 1.0:
                if (look_of(C, k, part, r).get("holes") or 0) > h0 and t_hole is None:
                    t_hole = time.time() - t_click
                    break
                C.frames(2)
            C.frames(10)
        h1 = look_of(C, k, part, r).get("holes") or 0
        shots[r] = (h0, h1, t_hole)
    Step(C, "QP11.5b", "«Shoot» the jacket and the skirt while she falls: small holes appear on both").report(
        all(v[1] > v[0] for v in shots.values()), all(v[2] is not None and v[2] <= BAR["second"] for v in shots.values()),
        "; ".join("%s small holes %d -> %d, the first %s s after its click" % (r, v[0], v[1], "%.2f" % v[2] if v[2] is not None else "never") for r, v in shots.items())
        + "; the skirt's clicks from yaw %s (each yaw's found / tried: %s)" % tuple(views.get(skirt) or (None, None)))
    press_el(C, "ragdoll-shot-holes")
    C.frames(3)
    h0 = look_of(C, k, TOP_PART, top).get("holes") or 0
    for i in range(2):
        try:
            sp = U.spot(C, k, TOP_PART, top)
            ui_in(C, [pt(sp["x"], sp["y"], "down"), pt(sp["x"], sp["y"], "up")], 2)
        except RuntimeError:
            pass
        C.frames(30)
    h1 = look_of(C, k, TOP_PART, top).get("holes") or 0
    sw = probe(C, "ui.el", name="ragdoll-shot-holes", reveal=False)
    Step(C, "QP11.5c", "«Shots make holes in clothes» off, shoot again: no new holes").report(h1 == h0 and sw.get("value") is False, True,
                                                                                          "the switch %s; the jacket's small holes %d -> %d" % (sw.get("value"), h0, h1))
    press_el(C, "ragdoll-shot-holes")          # the owner's option back on
    press_el(C, "ragdoll-mode-off")
    C.frames(5)
    # ---- step 6: the torn jacket taken off keeps its look; Chara to Item keeps the look
    show_panel(C, "drape")
    panel_shown(C)
    C.call({"cmd": "ragdoll.release", "key": k}, check=False)       # the body let go before the take-off (the owner stands her up)
    C.frames(10)
    still(C, k)
    press(C, "drape-garment-%d" % garment_row(C, TOP_PART, top))
    C.frames(3)
    s0 = state(C, k)
    press(C, "drape-takeoff")
    wait_for(C, lambda: (lambda s: not s["takingOff"] and s["busy"] == "None")(state(C, k)), 60, 5)
    s1 = state(C, k)
    new_items = [x for x in s1["items"] if x not in s0["items"]]
    mk = probe(C, "itemmarked", item=new_items[0]) if new_items else {}
    Step(C, "QP11.6a", "«Take off» the torn jacket: the item on the floor keeps its tears and fray").report(
        len(new_items) == 1 and (mk.get("marked") or 0) > 0 and (mk.get("meshesWithChannel6") or 0) > 0, True,
        "items +%s; the item's marked materials %s, meshes with channel 6 %s; entry «%s»" % (new_items, mk.get("marked"), mk.get("meshesWithChannel6"), s1["top"]))
    show_panel(C, "bake")
    # (T2's route after diagR) the take-off selected its item: she is selected (as the owner clicks her) and «Use selected» makes her the panel's target
    C.call({"cmd": "select", "key": k})
    C.frames(3)
    press_el(C, "bake-use-selected")
    C.frames(3)
    s0 = state(C, k)
    press_el(C, "bake-make")
    wait_for(C, lambda: len(state(C, k)["items"]) > len(s0["items"]), 60, 5)
    C.frames(5)
    s1 = state(C, k)
    baked = [x for x in s1["items"] if x not in s0["items"]]
    mb = probe(C, "itemmarked", item=baked[0]) if baked else {}
    Step(C, "QP11.6b", "Chara to Item («Make an item»): the item keeps the look").report(len(baked) >= 1 and (mb.get("marked") or 0) > 0, True,
                                                                                         "items +%s; marked materials %s, meshes with channel 6 %s" % (baked, mb.get("marked"), mb.get("meshesWithChannel6")))
    fails = [x["id"] for x in C.R.items if x["id"].startswith("QP11.") and x["verdict"] == "FAIL"]
    C.R.add("QP11", "FAIL" if fails else "PASS", "spec 17.8 steps 1-6 once through ui.input on the trial outfit: %d presses measured, nothing changed at %s (each to the lead)" % (
        sum(1 for x in C.R.items if x["id"].startswith("QP11.")), fails or "none"))


def run_r(C):
    frames_off(C)
    try:
        rehearsal(C)
    except Abort:
        raise
    except Exception as e:
        C.R.add("QP11", "FAIL", "the rehearsal stopped: %s: %s" % (type(e).__name__, str(e)[:300]), traceback=traceback.format_exc(limit=8))
        C.alive()


# ---------------------------------------------------------------- reports and main

def write_reports(a, R, exit_code, started):
    n_pass, n_fail, n_warn = R.count("PASS"), R.count("FAIL"), R.count("WARN")
    summary = "SUMMARY: %d PASS, %d FAIL" % (n_pass, n_fail)
    warns = [x["id"] for x in R.items if x["verdict"] == "WARN"]
    lines = [summary, "WARN: %d%s" % (n_warn, (" (" + ", ".join(warns) + ")") if warns else ""),
             "tearlook_player_check %s%s; exe %s; exit code %d; %.0f s" % ("(--rehearsal) " if a.rehearsal else "", started, a.exe, exit_code, time.perf_counter() - T0)]
    for x in R.items:
        lines.append("%-7s %-4s  %s" % (x["id"], x["verdict"], x["text"]))
    lines.append(summary)
    with open(os.path.join(a.out, "tearlook_player_report.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    with open(os.path.join(a.out, "tearlook_player_check.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"started": started, "exe": a.exe, "rehearsal": a.rehearsal, "exitCode": exit_code, "summary": summary, "checks": R.items}, f, ensure_ascii=False, indent=1,
                  default=lambda o: o.hex() if isinstance(o, (bytes, bytearray)) else str(o))


def main(argv):
    for s in (sys.stdout, sys.stderr):
        try:
            s.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError):
            pass
    ap = argparse.ArgumentParser(description="Phase 7.3a's player rows: TearLookCheck.player (default) and TearLookRehearsal.player (--rehearsal). See the module's text.")
    ap.add_argument("--exe", required=True)
    ap.add_argument("--project", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--rehearsal", action="store_true", help="QP11: spec 17.8 steps 1-6 through ui.input on the trial outfit (TearLookRehearsal.player)")
    ap.add_argument("--port", type=int, default=17950)
    ap.add_argument("--editor-port", type=int, default=17959)
    ap.add_argument("--timeout-min", type=float, default=150)
    ap.add_argument("--only", default="")
    ap.add_argument("--probe-exe", default=None, help="QW2b / QW2c: a probe player of the same HEAD with frame timing stats on (Builds\\AppProbe73aT\\HS2Next.exe)")
    ap.add_argument("--locate", default="", help="(report only, with --only B) walk:moment,... e.g. QV1p1p:17: the walk run again to that moment and the moment located")
    ap.add_argument("--baseline-exe", default=None, help="the 73f player (Builds\\AppPrev\\HS2Next.exe): QW9, QW2a, QS4")
    ap.add_argument("--no-editor", action="store_true")
    ap.add_argument("--no-editor-probe", dest="editor_probe", action="store_false", help="the Editor session without the probe (QR1j not read)")
    ap.add_argument("--editor-graphics", action="store_true", help="the Editor session with a graphics device (the caller holds the GPU lock)")
    ap.add_argument("--measure-frames", type=int, default=400)
    ap.add_argument("--rounds", type=int, default=3)
    ap.add_argument("--gpu-rounds", type=int, default=7)
    ap.add_argument("--gpu-frames", type=int, default=300)
    ap.add_argument("--gfx", choices=["d3d11", "d3d12"], default=None)
    ap.add_argument("--min-free-gb", type=float, default=8)
    ap.add_argument("--ram-wait-min", type=float, default=10)
    ap.add_argument("--ready-timeout-min", type=float, default=12)
    ap.add_argument("--editor-ready-min", type=float, default=20)
    ap.add_argument("--quiet-cpu", type=float, default=15.0, help="the others' CPU %% over the minute before above which a time is not judged")
    ap.add_argument("--fixtures73f", default=None, help="T0's 73f files (default <project>\\Cache\\fixtures73a)")
    ap.add_argument("--ow9-73f", type=int, default=OW9_73F, help="7.3's OW9 torn bytes in the player (QW8b's base)")
    a = ap.parse_args(argv)
    a.exe, a.project, a.out = os.path.abspath(a.exe), os.path.abspath(a.project), os.path.abspath(a.out)
    a.fixtures73f = os.path.abspath(a.fixtures73f or os.path.join(a.project, "Cache", "fixtures73a"))
    only = set(x.strip().upper() for x in a.only.split(",") if x.strip())
    a.want = lambda c: not only or c.upper() in only
    a.session_on = lambda letter, ids: not only or letter in only or bool(only & set(i.upper() for i in ids))
    a.only_walks = set(x for x in only if x.startswith("QV1P") and x != "QV1P")      # QV1P1, QV1P1P, ... pick walks; none named: every walk
    os.makedirs(a.out, exist_ok=True)
    started = utc_now()
    R = Results()
    deadline = time.time() + a.timeout_min * 60
    exit_code = 0
    live = []
    stop_gate = threading.Event()
    gated = [False]
    qr = {}
    pipes = {}
    CPU.start()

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
        """True once the game gate has fired: no further session starts and the exit code is 3 unless an earlier error set it, also when the hit came while no session was live."""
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
            load_line(R, letter)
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
            elif kind != "E":       # the Editor's setup failing leaves QR4j / QR1j unjudged (a FAIL line) but not the players' sessions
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
                    CPU.untrack(C.proc)
                try:
                    check_log(C)
                except Exception as e:
                    R.add("LOG" + letter, "WARN", "player.log not read: %s" % e)
                if kind in ("B", "U", "R") and exe is None:
                    pipes[letter] = pipeline_ms(C)
            live.remove(C)

    def qr_body(C):
        def f(c):
            res = qr_session(c, qr["K1"]["given"] if c.letter != "K1" and "K1" in qr else None)
            qr[c.letter] = res
            pres = qr_present(res)
            if not c.editor:
                same = (len(set(x["log"] for x in res["runs"]["damage"])) == 1 and len(set(x["holes"] for x in res["runs"]["damage"])) == 1
                        and len(set(x["sha"] for x in res["runs"]["drag"])) == 1 and len(set((x.get("c6") or {}).get("streamSha") for x in res["runs"]["cut"])) == 1)
                R.add("QR4" + c.letter, "PASS" if same and all(pres) else "FAIL", "session %s (cloth.status.burst %s, device %s): the same sets twice in one process: %s; bones read %d"
                      % (c.letter, res["burst"], res["device"], qr_line(res), len(res["bones"])), runs=res["runs"])
            else:
                R.add("QR4E", "PASS" if all(pres) else "FAIL", "session E (the Editor, cloth.status.burst %s, probe %s, device %s; K1's points): %s; bones read %d"
                      % (res["burst"], res["probe"], res["device"], qr_line(res), len(res["bones"])), runs=res["runs"])
        guard(C, "QR4" + C.letter, f)

    try:
        if not a.rehearsal:
            jp, jn, jd = judge_selftest()
            R.add("QV1pJ", "PASS" if jp == jn else "FAIL", "the walks' judge self-test of the second clause (the lead's ruling of 2026-11-13; made-up data, no player): %d of %d - %s"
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
                session("R", a.port, "R", run_r, timing=True)
        else:
            if a.session_on("K", ["QR1", "QR4"]):
                for letter in ("K1", "K2", "K3"):
                    session(letter, a.port, "AP", qr_body)
            if a.session_on("E", ["QR1", "QR4"]) and not a.no_editor and "K1" in qr:
                session("E", a.editor_port, "E", qr_body)
            judge_qr(a, R, qr)
            o1 = o2 = this = None
            if not gate_stop() and exit_code == 0 and a.baseline_exe and a.session_on("O", ["QW9", "QW2"]):
                wait_ram()
                if not gate_stop():
                    load_line(R, "O1")
                    o1 = o_frames(a, R, os.path.abspath(a.baseline_exe), "1", a.port, deadline, live)
            if not gate_stop() and exit_code == 0 and a.session_on("O", ["QW9", "QW2"]):
                wait_ram()
                if not gate_stop():
                    load_line(R, "OF")
                    this = o_frames(a, R, a.exe, "F", a.port, deadline, live)
                    pipes["OF"] = (this or {}).get("pipeline")
            if exit_code == 0 and (a.session_on("B", ["QW3", "QW4", "QW5", "QW6", "QW8", "QW10", "QG10", "QV1P"]) or bool(a.only_walks)):
                session("B", a.port, "B", run_b, timing=True)
            if exit_code == 0 and not a.locate and a.session_on("P", ["QW2"]):
                if a.probe_exe:
                    session("P", a.port, "B", run_p, exe=os.path.abspath(a.probe_exe), timing=True)
                else:
                    R.add("QW2", "WARN", "QW2b / QW2c not read: no probe player with frame timing stats (--probe-exe; Builds\\App has the setting off)")
            if not gate_stop() and exit_code == 0 and a.baseline_exe and a.session_on("O", ["QW9", "QW2"]):
                wait_ram()
                if not gate_stop():
                    load_line(R, "O2")
                    o2 = o_frames(a, R, os.path.abspath(a.baseline_exe), "2", a.port, deadline, live)
                    judge_o(R, a, o1, this, o2)
            elif exit_code == 0 and a.session_on("O", ["QW9", "QW2"]):
                R.add("QW9", "WARN", "no 73f player (--baseline-exe): this player's frame with no look %s, not compared" % ((this or {}).get("frame")))
            if exit_code == 0 and a.session_on("U", ["QW7", "QF7", "QF8"]):
                session("U", a.port, "U", run_u, timing=True)
            if exit_code == 0 and a.session_on("S", ["QS4"]):
                qs4(a, R, deadline, session)
            if a.session_on("B", ["QW3"]):
                warm = [pipes[x] for x in ("OF", "B", "U") if pipes.get(x) is not None]
                if len(warm) >= 3:
                    m = statistics.median(warm)
                    R.add("QW3a", "PASS" if m <= BAR["QW3a"] else "WARN", "the pipeline warm-up (player.log's \"[app] pipeline: N ms\", Z6's WarmUp read) of this player's warm windowed starts "
                          "OF / B / U: %s ms, the median %d ms; every session's: %s. Bar 400 ms" % (warm, m, {x: v for x, v in pipes.items()}))
                else:
                    R.add("QW3a", "WARN", "not judged: %d warm windowed starts read (%s); three are needed (OF, B, U)" % (len(warm), pipes))
    except Exception as e:
        R.add("RUN", "FAIL", "%s: %s" % (type(e).__name__, e), traceback=traceback.format_exc(limit=8))
    finally:
        stop_gate.set()
        watchdog.cancel()
        CPU.stop_it.set()
        gate_stop()
        if exit_code == 0 and R.count("FAIL"):
            exit_code = 1
        write_reports(a, R, exit_code, started)
        log("SUMMARY: %d PASS, %d FAIL, %d WARN -> exit %d; report %s" % (R.count("PASS"), R.count("FAIL"), R.count("WARN"), exit_code, os.path.join(a.out, "tearlook_player_report.txt")))
    return exit_code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
