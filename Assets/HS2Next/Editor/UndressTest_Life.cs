// UndressTest: the lifecycle of spec 14.2 (OL1-OL8), each path on an instance that holds a slide, a tear and a grab (BR-Chan's bottom: its waist band slid
// down 1 unit, a hole of radius 0.2 on its front, a grab of its back to an item standing where it grabs), in both variants (the lead's 05:47: the fixture's
// plain use at the origin, and the panel's «Make cloth» with her root at (0, 10, 0)). BR-Chan with physics and look off, still at Idle_00.
//   OL1  the slot's clothes state half, then off, then on: a held drag is cancelled (no entry); the block keeps the tear log and the grab while she wears it
//        half or off; worn again the instance has its tear log, its vertices, its grab and its shape (present: the states were 1 and 2)
//   OL2  the grab's target deleted while an automatic follow on it runs: the follow cancelled (no «Grab follows», the shape back), the grab inert (cloth.grabs:
//        target missing); the undo of the delete revives it (the item named again) and starts no follow (present: the follow's session existed)
//   OL3  a rebuild (chara.change to the same card) with a held drag: cancelled; the tear log replays on the new source (the same vertices, the shape bit for
//        bit), the grab re-made (present: the character was rebuilt)
//   OL4  the part swapped with a held drag: cancelled; the entry inactive with its tear log in its drape; the undo of the swap gives the torn garment back
//   OL5  the scene saved and imported: the imported character's garment holds the same drape (its tear log), its grab remapped to the imported item, its
//        instance torn as the original (present: a character and an item imported)
//   OL6  the character duplicated: the copy's garment holds the same drape (the blob shared by name) and is torn as the original; its grab keeps the
//        item, which was not copied (present: a copy made)
//   OL7  the scene saved and loaded: the log replays at the first built frame (the same drape, vertices, operations, the grab), no follow at the load
//   OL8  -nographics: the row runs without a graphics device; the slide, the hole and the grab ran; cloth.takeoff's stage D answers no item with "the item
//        needs the graphics device", the slot off in one entry «Take off» (present: the device type is Null)
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>What a garment holds now: its block entry (drape, grabs) and its instance (tear operations, added vertices, copy, grabs in the solve).</summary>
    sealed class LifeState
    {
        public string Drape = "-";
        public int Rows = -1, Ops = -1, Added = -1, Vertices = -1, Grabs = -1;
        public ulong Mesh;
        public bool Exists, Sleeping;
        public override string ToString() =>
            $"drape {Drape}, block grabs {Rows}; instance {(Exists ? $"ops {Ops}, added {Added}, copy vertices {Vertices}, grabs {Grabs}, mesh {Mesh:x16}, sleeping {Sleeping}" : "none")}";
        public bool SameTorn(LifeState o) => o != null && Exists && o.Exists && Drape == o.Drape && Rows == o.Rows && Ops == o.Ops && Added == o.Added && Vertices == o.Vertices && Grabs == o.Grabs;
    }

    static LifeState LifeOf(Host h, string k, ClothGarmentKey key)
    {
        var s = new LifeState();
        var node = h.Rt.Model.Find(k);
        if (!(node?.State is CharaNodeState cn) || cn.Cloth == null) return s;
        var e = cn.Cloth.Find(key);
        s.Drape = e?.Drape ?? "-";
        s.Rows = e?.Grabs?.Count ?? 0;
        var i = h.Part.CharaState(k)?.Instances.FirstOrDefault(x => x.Key.Equals(key));
        s.Exists = i != null && i.Sim != null;
        if (!s.Exists) return s;
        s.Ops = i.TearOperations;
        s.Added = i.AddedVertices;
        s.Vertices = i.Copy ? i.Copy.vertexCount : -1;
        s.Grabs = i.GrabCount;
        s.Mesh = i.Copy ? MeshHash(i.Copy) : 0;
        s.Sleeping = i.Sleeping;
        return s;
    }

    /// <summary>The fixture of the OL rows.</summary>
    sealed class LifeScene
    {
        public Host H;
        public string Br, Item, Grab;
        public ClothGarmentKey Key;
        public LifeState S0;
        public Vector3 GrabAt, PressAt;
        public bool Ok;
    }

    /// <summary>BR-Chan's bottom slid, holed and grabbed (see the head of this file); Ok false (its checks failed) when a step did nothing.</summary>
    static LifeScene LifeSetup(bool panel)
    {
        var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
        var L = new LifeScene { H = h, Br = br, Key = key };
        try
        {
            if (Inst(h, br, key) == null) { Check("OL fixture: the bottom as cloth", false, "no instance"); return L; }
            Info($"variant: {VariantText(panel)}");
            var main = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
            if (!Check("OL fixture: the main band (present)", main != null, "none")) return L;
            var so = ExecuteOptions.From(CommandSource.User);
            so.Label = StudioOps.Labels.ClothSlide;
            var slide = WaitRun(h, h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Slide, Opening = main.Index, By = 1f, Relax = true }, so));
            var x = Here(h, br, key);
            var (fwd, right) = Axes(h, br);
            var kept = KeptParticles(h, br, key);
            var cen = Vector3.zero;
            int nk = 0;
            for (int i = 0; i < x.Length; i++) if (kept[i]) { cen += x[i]; nk++; }
            cen /= Math.Max(1, nk);
            int front = -1, back = -1, side = -1;
            float bf = float.NegativeInfinity, bb = float.PositiveInfinity, bs = float.NegativeInfinity;
            for (int i = 0; i < x.Length; i++)
            {
                if (!kept[i] || Math.Abs(x[i].y - cen.y) > 0.3f) continue;
                float f = Vector3.Dot(x[i], fwd), r = Vector3.Dot(x[i], right);
                if (f > bf) { bf = f; front = i; }
                if (f < bb) { bb = f; back = i; }
                if (r > bs) { bs = r; side = i; }
            }
            if (!Check("OL fixture: front, back and side particles (present)", front >= 0 && back >= 0 && side >= 0, $"{front} {back} {side}")) return L;
            var hole = TearRun(h, br, key, new DrapeBegin { Mode = DrapeModes.Hole, At = x[front], Points = new List<Vector3> { x[front] }, Radius = 0.2f, Seed = 11 }, StudioOps.Labels.ClothHole);
            x = Here(h, br, key);
            var inst = Inst(h, br, key);
            int g = NearestKeptFree(inst, x, x[Math.Min(back, x.Length - 1)]);
            L.GrabAt = x[g];
            L.PressAt = x[NearestKeptFree(inst, x, x[Math.Min(side, x.Length - 1)])];
            L.Item = Key(h.Ok(new { cmd = "item.add", no = 399, undo = false }, "item.add"));
            h.Ok(new { cmd = "obj.transform", key = L.Item, pos = Arr(L.GrabAt), undo = false }, "the item at her back");
            h.Frames(3);
            L.Grab = GrabOf(h.Ok(new { cmd = "cloth.grab", key = br, part = "clothes:bottom", renderer = key.Renderer, at = Arr(L.GrabAt), to = new { key = L.Item, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab to the item"));
            For(h, 0.5);
            h.Rt.ApplyNow();
            h.Frames(2);
            L.S0 = LifeOf(h, br, key);
            Info($"OL fixture: slide {slide.ErrorCode ?? "ok"} moved {F(slide.Session?.Moved ?? 0, 3)}; hole {hole.ErrorCode ?? "ok"} removed {hole.Session?.Removed}, added {hole.Session?.Added}; grab {L.Grab} to item {L.Item}; {L.S0}");
            L.Ok = Check("OL fixture: the garment holds a slide, a tear and a grab (present: moved > 0.5, one tear operation with added vertices, one grab in the block and the solve)",
                         slide.ErrorCode == null && (slide.Session?.Moved ?? 0) > 0.5f && hole.ErrorCode == null && L.S0.Ops == 1 && L.S0.Added > 0 && L.S0.Rows == 1 && L.S0.Grabs == 1 && L.Grab != null,
                         L.S0.ToString());
            return L;
        }
        catch
        {
            // the caller never gets the scene when the setup throws: dispose its host here
            h.Dispose();
            L.H = null;
            throw;
        }
    }

    /// <summary>An interactive drag pressed at <paramref name="at"/> and moved a little over a few frames (7.2's DL rows); the run (not done).</summary>
    static DrapeRun LifePress(Host h, string br, ClothGarmentKey key, Vector3 at)
    {
        var run = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 0.8f, At = at, NearField = true }, new ExecuteOptions { Source = CommandSource.User, Label = StudioOps.Labels.ClothDrag });
        h.Until(() => run.Done || (h.Part.SessionOf(br) != null && h.Part.SessionOf(br).Stage != ClothPart.WaitStage && h.Part.SessionOf(br).Steps > 0), 30);
        for (int i = 1; i <= 5 && !run.Done; i++) { h.Part.SessionMove(br, at + new Vector3(0f, 0f, 0.05f * i)); h.Frames(1); }
        return run;
    }

    static bool LifeCancelled(DrapeRun r) => r != null && r.Done && r.ErrorCode == ClothPart.Unavailable && (r.Error ?? "").StartsWith("cancelled:", StringComparison.Ordinal) && r.Session?.Cancelled == true;
    static string LifeRun(DrapeRun r) => r == null ? "no run" : $"done {r.Done}, {r.ErrorCode ?? "ok"} \"{r.Error}\", cancelled {r.Session?.Cancelled}";
    static int Labelled(Host h, string label) => h.Session.Commands.UndoList.Count(e => e.Label == label);

    /// <summary>Runs <paramref name="body"/> on the fixture in both variants under group <paramref name="id"/>.</summary>
    static void LifeGroup(string id, string title, Action<LifeScene, string> body)
    {
        Group(id, title, () =>
        {
            foreach (bool panel in Variants)
            {
                var L = LifeSetup(panel);
                try { if (L.Ok) body(L, Vt(panel)); }
                finally { ClothPart.SessionStepProbe = null; L.H?.Dispose(); }
            }
        });
    }

    static void Headless_H_Life()
    {
        LifeGroup("OL1", "the slot's clothes state half, then off, then on: a held drag cancelled; the tear log and the grab kept; worn again the same torn instance and shape", (L, vt) =>
        {
            var h = L.H;
            string br = L.Br;
            int drags = Labelled(h, StudioOps.Labels.ClothDrag);
            var run = LifePress(h, br, L.Key, L.PressAt);
            bool held = !run.Done && h.Part.SessionOf(br) != null;
            h.Ok(new { cmd = "chara.clothes", key = br, states = new Dictionary<string, int> { ["bottom"] = 1 } }, "bottom half");
            h.Rt.ApplyNow();
            h.Frames(2);
            int sHalf = ClothesStates(h, br)[1];
            var half = LifeOf(h, br, L.Key);
            bool cancelled = LifeCancelled(run);
            h.Ok(new { cmd = "chara.clothes", key = br, states = new Dictionary<string, int> { ["bottom"] = 2 } }, "bottom off");
            h.Rt.ApplyNow();
            h.Frames(2);
            int sOff = ClothesStates(h, br)[1];
            var off = LifeOf(h, br, L.Key);
            var rowOff = GrabRow(h, br, L.Grab);
            h.Ok(new { cmd = "chara.clothes", key = br, states = new Dictionary<string, int> { ["bottom"] = 0 } }, "bottom on");
            h.Rt.ApplyNow();
            h.Frames(3);
            var on = LifeOf(h, br, L.Key);
            Info($"OL1{vt}: held {held}; run {LifeRun(run)}; half (state {sHalf}): {half}; off (state {sOff}): {off}; cloth.grabs while off: {(rowOff == null ? "none" : rowOff.Target?.Kind)}; on: {on}");
            Check($"OL1{vt}: present: the drag was held and the states were half and off", held && sHalf == 1 && sOff == 2, $"held {held}, states {sHalf} / {sOff}");
            Check($"OL1{vt}: the held drag cancelled, no entry «Drag»; half and off the block keeps the drape (its tear log) and the grab; on again the instance has its operations, vertices, grab and shape bit for bit",
                  cancelled && Labelled(h, StudioOps.Labels.ClothDrag) == drags && half.Drape == L.S0.Drape && off.Drape == L.S0.Drape && half.Rows == 1 && off.Rows == 1 && rowOff != null &&
                  L.S0.SameTorn(on) && on.Mesh == L.S0.Mesh && !on.Sleeping,
                  $"cancelled {cancelled}; before {L.S0}; on {on}");
        });

        LifeGroup("OL2", "the grab's target deleted while its automatic follow runs: the follow cancelled at once (no entry, the copy as before the follow), the grab inert (target missing); the undo of the delete revives it and starts no follow", (L, vt) =>
        {
            var h = L.H;
            string br = L.Br;
            int b0 = Begun(h, br), e0 = Entries(h);
            h.Ok(new { cmd = "obj.transform", key = L.Item, pos = Arr(L.GrabAt + new Vector3(0f, 0f, -0.3f)), undo = false }, "the item moved (frames pumped)");
            h.Until(() => h.Part.SessionOf(br)?.Mode == DrapeModes.Follow && h.Part.SessionOf(br).Automatic, 5);
            var auto = h.Part.SessionOf(br);
            bool following = auto?.Mode == DrapeModes.Follow && auto.Automatic;
            h.Ok(new { cmd = "delete", key = L.Item }, "the item deleted");
            // the lead's 10:53 (2): the session printed frame by frame after the delete until it ends (10 s of real time at most)
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int frame = 0, ended = -1;
            string lastLine = null;
            var trace = new List<string>();
            while (sw.Elapsed.TotalSeconds < 10)
            {
                var si0 = h.Part.SessionOf(br);
                string line = si0 == null ? "none" : $"{si0.Mode} automatic {si0.Automatic} steps {si0.Steps} stage {si0.Stage ?? "-"}";
                if (line != lastLine) trace.Add($"frame {frame} ({F(sw.Elapsed.TotalSeconds, 3)} s): {line}");
                lastLine = line;
                if (si0 == null) { ended = frame; break; }
                h.App.Frame(Dt);
                frame++;
                System.Threading.Thread.Sleep(1);
            }
            h.Rt.ApplyNow();
            h.Frames(2);
            var si = h.Part.SessionOf(br);
            var gone = GrabRow(h, br, L.Grab);
            var afterDelete = LifeOf(h, br, L.Key);
            int follows = h.Session.Commands.UndoList.Take(Math.Max(0, Entries(h) - e0)).Count(x => x.Label == FollowLabel);
            int b1 = Begun(h, br);
            var u = h.Session.Commands.Undo();
            h.Rt.ApplyNow();
            For(h, 1.5);
            var back = GrabRow(h, br, L.Grab);
            int afterUndo = Begun(h, br) - b1;
            Info($"OL2{vt}: the automatic follow {(following ? "ran, steps " + auto.Steps : "none")} (follows begun {b1 - b0}); after the delete: {string.Join("; ", trace)}; ended at frame {ended}; then session {(si == null ? "none" : si.Mode)}, cloth.grabs target {gone?.Target?.Kind ?? "none"} reach {(gone?.Reach.HasValue == true ? F(gone.Reach.Value, 4) : "null")}, {afterDelete}; «Grab follows» entries {follows}; undo {u.Code ?? "ok"}: target {back?.Target?.Kind ?? "none"} {back?.Target?.NodeId}, follows begun after it {afterUndo}");
            Check($"OL2{vt}: present: the automatic follow's session existed when the target was deleted", following);
            Check($"OL2{vt}: the follow cancelled at once (ended within 2 frames, no «Grab follows», the drape and the copy as before the follow), the grab inert (target missing, no reach); the undo revives it (the item named) and starts no follow",
                  ended >= 0 && ended <= 2 && si == null && follows == 0 && afterDelete.Drape == L.S0.Drape && afterDelete.Mesh == L.S0.Mesh && gone?.Target?.Kind == "missing" && gone.Reach == null &&
                  u.Ok && back?.Target?.Kind == "item" && back.Target.NodeId == L.Item && afterUndo == 0,
                  $"ended at frame {ended}, session {(si == null ? "none" : si.Mode)}, follows {follows}, drape {(afterDelete.Drape == L.S0.Drape)}, mesh {(afterDelete.Mesh == L.S0.Mesh)}, target {gone?.Target?.Kind} -> {back?.Target?.Kind}, follows after the undo {afterUndo}");
        });

        LifeGroup("OL3", "a rebuild (chara.change to the same card) with a held drag: cancelled; the tear log replays on the new source (vertices, shape), the grab re-made", (L, vt) =>
        {
            var h = L.H;
            string br = L.Br;
            var r0 = h.Rt.FindChara(br);
            var root0 = r0 != null ? r0.Root : null;
            int drags = Labelled(h, StudioOps.Labels.ClothDrag);
            var run = LifePress(h, br, L.Key, L.PressAt);
            bool held = !run.Done && h.Part.SessionOf(br) != null;
            h.Ok(new { cmd = "chara.change", key = br, path = femaleRel, sex = "female" }, "chara.change to the same card");
            h.Ok(new { cmd = "chara.motion", key = br, physics = false, look = false }, "physics and look off after the change");
            h.Rt.ApplyNow();
            h.Frames(3);
            h.Until(() => Inst(h, br, L.Key)?.Sim != null && h.Part.Busy(br) == ClothBusy.None, 30);
            h.Rt.ApplyNow();
            h.Frames(2);
            var r1 = h.Rt.FindChara(br);
            bool rebuilt = r1 != null && !ReferenceEquals(r1.Root, root0);
            var after = LifeOf(h, br, L.Key);
            var row = GrabRow(h, br, L.Grab);
            Info($"OL3{vt}: held {held}; run {LifeRun(run)}; rebuilt (a new root) {rebuilt}; {after}; cloth.grabs {row?.Target?.Kind} reach {(row?.Reach.HasValue == true ? F(row.Reach.Value, 4) : "null")}");
            Check($"OL3{vt}: present: the drag was held and the character rebuilt", held && rebuilt, $"held {held}, rebuilt {rebuilt}");
            Check($"OL3{vt}: cancelled, no entry «Drag»; the tear log replayed on the new source (operations, added vertices, copy vertices, the shape bit for bit), the grab re-made in the solve",
                  LifeCancelled(run) && Labelled(h, StudioOps.Labels.ClothDrag) == drags && L.S0.SameTorn(after) && after.Mesh == L.S0.Mesh && row?.Target?.Kind == "item",
                  $"cancelled {LifeCancelled(run)}; before {L.S0}; after {after}");
        });

        LifeGroup("OL4", "the part swapped with a held drag: cancelled; the entry inactive with its tear log in its drape; the undo of the swap gives the torn garment back", (L, vt) =>
        {
            var h = L.H;
            string br = L.Br;
            const string path = "coord.clothes.bottom.item";
            var list = h.Call(new { cmd = "chara.edit.list", key = br, path, limit = 60, current = true });
            var rows = (list["rows"] as JArray) ?? (list["result"]?["rows"] as JArray) ?? new JArray();
            string other = rows.Where(r => r.Value<bool?>("current") != true).Select(r => (string)r["ref"]).FirstOrDefault(r => r != null && r.StartsWith("illusion.hs2#", StringComparison.Ordinal));
            if (!Check($"OL4{vt}: another bottom of the base game (setup)", other != null, Short(h.LastText))) return;
            int drags = Labelled(h, StudioOps.Labels.ClothDrag);
            var run = LifePress(h, br, L.Key, L.PressAt);
            bool held = !run.Done && h.Part.SessionOf(br) != null;
            var op = h.Ops.ChangeItem(new[] { br }, "appearance." + path, other, ExecuteOptions.From(CommandSource.User));
            h.Rt.ApplyNow();
            h.Frames(3);
            var swapped = LifeOf(h, br, L.Key);
            var d = DrapeOf(h, br, L.Key);
            int logged = d?.Tear?.Operations.Count ?? -1;
            var u = h.Session.Commands.Undo();
            h.Rt.ApplyNow();
            h.Frames(3);
            h.Until(() => Inst(h, br, L.Key)?.Sim != null && h.Part.Busy(br) == ClothBusy.None, 30);
            h.Rt.ApplyNow();
            h.Frames(2);
            var back = LifeOf(h, br, L.Key);
            Info($"OL4{vt}: held {held}; swap to {other}: {(op?.Ok == true ? "ok" : op?.Code + " " + op?.Message)}; run {LifeRun(run)}; swapped: {swapped}, the drape's log {logged} operations; undo {u.Code ?? "ok"}: {back}");
            Check($"OL4{vt}: present: the drag was held and the part swapped", held && op?.Ok == true, $"held {held}, swap {op?.Code}");
            Check($"OL4{vt}: cancelled, no entry «Drag»; no instance of the swapped-out garment, its entry keeps the drape with its tear log; the undo gives the torn instance back (operations, vertices, grab, shape)",
                  LifeCancelled(run) && Labelled(h, StudioOps.Labels.ClothDrag) == drags && !swapped.Exists && swapped.Drape == L.S0.Drape && logged == L.S0.Ops && u.Ok && L.S0.SameTorn(back) && back.Mesh == L.S0.Mesh,
                  $"cancelled {LifeCancelled(run)}, swapped {swapped}, log {logged}; back {back}");
        });

        LifeGroup("OL5", "the scene saved and imported: the imported garment holds the same drape (its tear log), its grab remapped to the imported item, its instance torn as the original", (L, vt) =>
        {
            var h = L.H;
            string br = L.Br;
            string path = (string)h.Ok(new { cmd = "scene.save", name = "undress_ol5", overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "scene.save")["path"];
            var imp = h.Ok(new { cmd = "scene.import", path }, "scene.import");
            var added = ((imp["added"] as JArray) ?? (imp["result"]?["added"] as JArray) ?? new JArray()).Select(t => (string)t).ToList();
            h.Rt.ApplyNow();
            h.Frames(3);
            string chara = added.FirstOrDefault(a => h.Rt.FindChara(a) != null);
            string item = added.FirstOrDefault(a => h.Rt.FindItem(a) != null);
            if (!Check($"OL5{vt}: present: a character and an item imported", chara != null && item != null, $"added [{string.Join(", ", added)}]; findings {Short(imp["findings"]?.ToString())}")) return;
            h.Ok(new { cmd = "chara.motion", key = chara, physics = false, look = false }, "physics and look off on the imported character");
            h.Until(() => Inst(h, chara, L.Key)?.Sim != null && h.Part.Busy(chara) == ClothBusy.None, 30);
            h.Rt.ApplyNow();
            h.Frames(2);
            var mine = LifeOf(h, chara, L.Key);
            var e = BlockOf(h, chara).Find(L.Key);
            var to = e?.Grabs?.FirstOrDefault()?.To;
            var row = h.Part.Grabs(chara)?.FirstOrDefault();
            var orig = LifeOf(h, br, L.Key);
            Info($"OL5{vt}: imported character {chara}, item {item}; its garment {mine}; its grab's target {(to == null ? "none" : to.Key)} ({row?.Target?.Kind} {row?.Target?.NodeId}); the original {orig}");
            Check($"OL5{vt}: the imported garment holds the same drape and is torn as the original (operations, added, copy vertices, one grab); its grab names the imported item",
                  mine.Exists && mine.Drape == L.S0.Drape && mine.Ops == L.S0.Ops && mine.Added == L.S0.Added && mine.Vertices == L.S0.Vertices && mine.Rows == 1 && mine.Grabs == 1 && to?.Key == item && row?.Target?.Kind == "item" && row.Target.NodeId == item && orig.SameTorn(L.S0),
                  $"imported {mine}; to {to?.Key} (item {item}); original {orig}");
        });

        LifeGroup("OL6", "the character duplicated: the copy's garment holds the same drape (the blob shared by name), torn as the original; its grab keeps the item that was not copied", (L, vt) =>
        {
            var h = L.H;
            string br = L.Br;
            var op = h.Ops.Duplicate(new[] { br }, ExecuteOptions.From(CommandSource.User));
            h.Rt.ApplyNow();
            h.Frames(3);
            string copy = op?.NewIds?.FirstOrDefault(a => h.Rt.FindChara(a) != null);
            if (!Check($"OL6{vt}: present: a copy made", op?.Ok == true && copy != null, $"{op?.Code} {op?.Message}; new ids [{string.Join(", ", op?.NewIds ?? new List<string>())}]")) return;
            h.Ok(new { cmd = "chara.motion", key = copy, physics = false, look = false }, "physics and look off on the copy");
            h.Until(() => Inst(h, copy, L.Key)?.Sim != null && h.Part.Busy(copy) == ClothBusy.None, 30);
            h.Rt.ApplyNow();
            h.Frames(2);
            var mine = LifeOf(h, copy, L.Key);
            var to = BlockOf(h, copy).Find(L.Key)?.Grabs?.FirstOrDefault()?.To;
            var row = h.Part.Grabs(copy)?.FirstOrDefault();
            var orig = LifeOf(h, br, L.Key);
            Info($"OL6{vt}: copy {copy}: {mine}; its grab's target {(to == null ? "none" : to.Key)} ({row?.Target?.Kind} {row?.Target?.NodeId}); the original {orig}");
            Check($"OL6{vt}: the copy's garment holds the same drape and is torn as the original; its grab still names the item (not copied)",
                  mine.Exists && mine.Drape == L.S0.Drape && mine.Ops == L.S0.Ops && mine.Added == L.S0.Added && mine.Vertices == L.S0.Vertices && mine.Rows == 1 && to?.Key == L.Item && row?.Target?.Kind == "item" && orig.SameTorn(L.S0),
                  $"copy {mine}; to {to?.Key} (item {L.Item}); original {orig}");
        });

        LifeGroup("OL7", "the scene saved and loaded: the tear log replays at the first built frame (drape, vertices, operations, the grab); no follow at the load", (L, vt) =>
        {
            var h = L.H;
            string br = L.Br;
            string path = (string)h.Ok(new { cmd = "scene.save", name = "undress_ol7", overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "scene.save")["path"];
            h.Ok(new { cmd = "scene.new" }, "scene.new");
            h.Frames(2);
            bool cleared = h.Rt.FindChara(br) == null;
            h.Ok(new { cmd = "scene.load", path }, "scene.load");
            int frames = h.Until(() => Inst(h, br, L.Key)?.Sim != null, 30);
            var first = LifeOf(h, br, L.Key);
            For(h, 2.0);
            var cs = h.Part.CharaState(br);
            int begun = cs?.FollowsBegun ?? -1;
            bool follow = h.Session.Commands.UndoList.Any(x => x.Label == FollowLabel) || h.Part.SessionOf(br)?.Mode == DrapeModes.Follow;
            var row = GrabRow(h, br, L.Grab);
            Info($"OL7{vt}: cleared by scene.new {cleared}; built after {frames} frames: {first}; follows begun {begun}, a follow {follow}; cloth.grabs {row?.Target?.Kind}");
            Check($"OL7{vt}: present: scene.new left no character, the load built her", cleared && first.Exists, $"cleared {cleared}, built {first.Exists}");
            Check($"OL7{vt}: at the first built frame the garment is torn as saved (drape, operations, added, copy vertices, the grab); no follow at the load",
                  first.Drape == L.S0.Drape && first.Ops == L.S0.Ops && first.Added == L.S0.Added && first.Vertices == L.S0.Vertices && first.Rows == 1 && first.Grabs == 1 && begun == 0 && !follow && row?.Target?.Kind == "item",
                  $"before {L.S0}; loaded {first}; follows {begun}");
        });

        LifeGroup("OL8", "-nographics: the row runs without a device; slide, hole and grab ran; cloth.takeoff's stage D answers no item (the graphics device), the slot off in one entry", (L, vt) =>
        {
            var h = L.H;
            string br = L.Br;
            var dev = SystemInfo.graphicsDeviceType;
            int e0 = Entries(h);
            var res = h.Ops.UndressTakeOff(br, "clothes:bottom", null, true, null, -1, false, null, ExecuteOptions.From(CommandSource.User));
            TakeOffRun run = res.Value as TakeOffRun;
            if (run != null) h.Until(() => run.Done, 180);
            h.Rt.ApplyNow();
            h.Frames(2);
            var made = run?.Result?.StageD?.Value as TakeOffMade;
            var labels = h.Session.Commands.UndoList.Take(Math.Max(0, Entries(h) - e0)).Select(x => x.Label).ToList();
            int state = ClothesStates(h, br)[1];
            Info($"OL8{vt}: device {dev}; take-off {(res.Ok ? "started" : res.Code + " " + res.Message)}, run {run?.ErrorCode ?? "ok"} {run?.Error}; steps {run?.Result?.SlideSteps} / {run?.Result?.LiftSteps} / {run?.Result?.FallSteps}, forced {run?.Result?.Forced}; item {made?.Item ?? "null"}, unavailable \"{made?.Unavailable}\"; state {state}; entries [{string.Join(", ", labels)}]");
            Check($"OL8{vt}: present: no graphics device (Null) and the fixture's slide, hole and grab ran", dev == UnityEngine.Rendering.GraphicsDeviceType.Null && L.S0.Ops == 1 && L.S0.Grabs == 1, dev.ToString());
            Check($"OL8{vt}: the take-off ends; its stage D makes no item and says the item needs the graphics device; the slot off; one entry «Take off»",
                  res.Ok && run != null && run.Done && run.ErrorCode == null && made != null && made.Item == null && (made.Unavailable ?? "").Contains("graphics device") && state == 2 && labels.Count == 1 && labels[0] == StudioOps.Labels.ClothTakeOff,
                  $"run {run?.ErrorCode} {run?.Error}, item {made?.Item}, \"{made?.Unavailable}\", state {state}, entries [{string.Join(", ", labels)}]");
        });
    }
}
