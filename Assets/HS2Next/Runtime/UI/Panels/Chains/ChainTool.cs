// The hair physics paint tool (18.1), begun by the panel's «Paint stiffness» or «Paint movable angle» (a second click on the running mode
// ends it). It lets through what it does not claim, so the camera, a click and the shortcuts go on as without it. It paints the panel's character's chosen part, whose
// new physics runs: a left press is claimed only when the pointer's ray passes within the brush's radius of the part's chain polylines (the closest approach to them is
// the brush's centre); otherwise the press goes on to the camera. A stroke (press to release) is one entry «Paint hair stiffness» or «Paint movable angle»:
//   Stiffer / Softer       the shape multiplier +/- 10 per cent of each particle the brush reaches, once per stroke (from its value when the brush first reaches it)
//   Narrower / Wider       the movable angle -/+ 10 degrees likewise (an unpainted particle starts from its mapped angle)
//   Set                    the panel's «Value» on each particle the brush reaches
//   Erase                  the painted value goes (unpainted)
// The brush follows the pointer and the swinging chains: every frame of a stroke the particles within the radius of the brush's centre are taken. The values act at
// once (the swing changes within the frame). Esc or the right button during a stroke takes it back (no entry); Esc with no stroke ends the tool. [ and ] scale the
// size (0.8 and 1.25) with no press held; no letter key is taken and Ctrl+Z / Ctrl+Y stay the app's.
// What Draw shows never reaches a capture: the part's chains as lines and a cross per particle coloured by its painted value of the mode's channel (white
// unpainted; warm = stiffer or narrower, cool = softer or wider), and the brush ring at the brush's centre.
using System;
using System.Collections.Generic;
using HS2Next.Api.Unity;
using HS2Next.Save;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Binding;
using HS2Next.UI.Core;
using UnityEngine;

namespace HS2Next.UI.Panels
{
    /// <summary>The values the panel keeps for the paint tool while the app runs: not saved, not settings.</summary>
    public static class ChainsToolValues
    {
        /// <summary>The brush's radius (units), the brush («harder», «softer», «set», «erase») and «Set»'s values per channel.</summary>
        public static float Radius = ChainsCalls.Radius;
        public static string Brush = ChainsCalls.BrushHarder;
        public static float SetShape = ChainsCalls.SetShape, SetAngle = ChainsCalls.SetAngle;
        /// <summary>Raised on every change (the panel shows them again).</summary>
        public static int Version { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Radius = ChainsCalls.Radius;
            Brush = ChainsCalls.BrushHarder;
            SetShape = ChainsCalls.SetShape;
            SetAngle = ChainsCalls.SetAngle;
            Version++;
        }

        public static void SetRadius(float r)
        {
            Radius = Mathf.Clamp(r, ChainsCalls.RadiusMin, ChainsCalls.RadiusMax);
            Version++;
        }

        public static void SetBrush(string b)
        {
            if (Array.IndexOf(ChainsCalls.Brushes, b) < 0) return;
            Brush = b;
            Version++;
        }

        public static void SetValue(string channel, float v)
        {
            if (channel == ClothPaintedChain.AngleName) SetAngle = Mathf.Clamp(v, ClothPaintedChain.MinAngle, ClothPaintedChain.MaxAngle);
            else SetShape = Mathf.Clamp(v, ClothPaintedChain.MinShape, ClothPaintedChain.MaxShape);
            Version++;
        }

        /// <summary>«Set»'s value of a channel.</summary>
        public static float ValueOf(string channel) => channel == ClothPaintedChain.AngleName ? SetAngle : SetShape;
    }

    public sealed class ChainTool : ViewportTool
    {
        /// <summary>The hint key of the status line while the tool runs.</summary>
        public const string HintKey = "chains.hint.paint";
        /// <summary>[ and ]: the size times these.</summary>
        public const float SizeDown = 0.8f, SizeUp = 1.25f;
        /// <summary>The lines the view draws a frame at most, and the lines of one cross.</summary>
        const int ViewLines = DrapeOverlay.ViewLines, CrossLines = DrapeOverlay.CrossLines;

        readonly UiContext ctx;
        readonly Func<string> nodeOf, partOf;
        readonly Action<ChainTool> ended;
        readonly Action tick;

        // the stroke
        UiEdit edit;
        string strokeNode, strokePart;
        Ray lastRay;
        bool pressing, ticking;
        readonly HashSet<long> touched = new HashSet<long>();
        readonly List<ChainInstance.PaintTarget> fresh = new List<ChainInstance.PaintTarget>();
        int strokePainted;
        static int strokes;

        // the pointer's brush centre (hover and press)
        bool brushOn;
        Vector3 brushAt;
        Vector3[] pos = new Vector3[0];

        public ChainTool(UiContext ctx, string mode, Func<string> node, Func<string> part, Action<ChainTool> ended = null)
        {
            this.ctx = ctx;
            Mode = Array.IndexOf(ChainsCalls.Modes, mode) >= 0 ? mode : ChainsCalls.ModeShape;
            nodeOf = node;
            partOf = part;
            this.ended = ended;
            tick = Tick;
        }

        /// <summary>The mode the tool runs in (ChainsCalls.ModeShape or ModeAngle).</summary>
        public string Mode { get; }
        /// <summary>The paint channel of the mode (shape, angle).</summary>
        public string Channel => ChainsCalls.ChannelOf(Mode);

        // ------------------------------------------------------------ what tests and the panel read

        /// <summary>The brush now («harder», «softer», «set», «erase»).</summary>
        public string Brush => ChainsToolValues.Brush;
        /// <summary>A stroke runs (claimed, not cancelled).</summary>
        public bool Pressing => pressing;
        /// <summary>Strokes committed, and the particles the last committed stroke painted.</summary>
        public int Strokes { get; private set; }
        public int LastPainted { get; private set; } = -1;
        /// <summary>The particles the running stroke has painted so far.</summary>
        public int StrokePainted => strokePainted;
        /// <summary>Presses claimed and not claimed (the ray passed no chain within the radius).</summary>
        public int Claimed { get; private set; }
        public int Refused { get; private set; }
        /// <summary>What the last Draw issued: crosses (one per particle), lines (the chains' segments and the ring), and the sum of the crosses' colours (r + 2 g + 3 b).</summary>
        public int DrawnDots { get; private set; }
        public int DrawnLines { get; private set; }
        public double ColourDigest { get; private set; }
        /// <summary>The brush's centre now, and whether the pointer reaches a chain.</summary>
        public bool BrushOn => brushOn;
        public Vector3 BrushAt => brushAt;

        Camera Cam => ctx.Viewport != null ? ctx.Viewport.ViewCamera : null;

        ChainInstance Instance(string node, string part) => ChainsCalls.Instance(ctx, node, part);

        // ------------------------------------------------------------ life

        public override void Started() { }

        public override void Ended(ToolEnd reason)
        {
            CancelStroke();
            brushOn = false;
            ended?.Invoke(this);
        }

        // ------------------------------------------------------------ the pointer

        public override bool PointerDown(in ToolPointer p)
        {
            if (p.Button != 0) return false;
            string node = nodeOf(), part = partOf();
            var ch = Instance(node, part);
            if (ch == null || !ch.Active || !ch.BrushPoint(p.Ray, ChainsToolValues.Radius, out var at))
            {
                Refused++;
                return false;
            }
            var e = ctx.BeginEdit(ChainsCalls.LabelOf(Mode), "ui.chains.paint/" + node + "/" + part + "/" + ++strokes);
            if (!e.IsOpen) { Refused++; return false; }
            edit = e;
            strokeNode = node;
            strokePart = part;
            touched.Clear();
            strokePainted = 0;
            pressing = true;
            lastRay = p.Ray;
            brushOn = true;
            brushAt = at;
            Claimed++;
            Step(ch, at);
            if (!ticking) { PanelTicker.Add(tick); ticking = true; }
            return true;
        }

        public override void PointerMove(in ToolPointer p)
        {
            if (!pressing)
            {
                // the hover: where the brush would paint
                var ch0 = Instance(nodeOf(), partOf());
                brushOn = ch0 != null && ch0.Active && ch0.BrushPoint(p.Ray, ChainsToolValues.Radius, out brushAt);
                return;
            }
            if ((p.Buttons & 2) != 0) { CancelStroke(); return; }   // the right button during the stroke takes it back
            lastRay = p.Ray;
            var ch = Instance(strokeNode, strokePart);
            if (ch == null) { CancelStroke(); return; }
            if (ch.BrushPoint(p.Ray, ChainsToolValues.Radius, out var at)) { brushOn = true; brushAt = at; Step(ch, at); }
        }

        public override void PointerUp(in ToolPointer p)
        {
            if (!pressing) return;
            if ((p.Buttons & 2) != 0) { CancelStroke(); return; }
            StopTick();
            pressing = false;
            var e = edit;
            edit = null;
            if (e != null && e.IsOpen) ctx.ShowResult(e.Commit());
            Strokes++;
            LastPainted = strokePainted;
        }

        public override void PointerCancel() => CancelStroke();

        // every frame of a stroke: the chains swing under a still pointer, and the brush takes what comes within its radius
        void Tick()
        {
            if (!pressing) { StopTick(); return; }
            if (edit == null || !edit.IsOpen) { pressing = false; StopTick(); return; }   // an undo or Esc took the stroke's edit
            var ch = Instance(strokeNode, strokePart);
            if (ch == null) { CancelStroke(); return; }
            if (ch.BrushPoint(lastRay, ChainsToolValues.Radius, out var at)) { brushOn = true; brushAt = at; Step(ch, at); }
        }

        void StopTick()
        {
            if (!ticking) return;
            PanelTicker.Remove(tick);
            ticking = false;
        }

        void CancelStroke()
        {
            StopTick();
            bool was = pressing;
            pressing = false;
            var e = edit;
            edit = null;
            if (was && e != null && e.IsOpen) e.Cancel();
        }

        // the particles within the radius of the brush's centre that this stroke has not reached yet: painted now (each once a stroke)
        void Step(ChainInstance ch, Vector3 at)
        {
            if (edit == null || !edit.IsOpen) return;
            fresh.Clear();
            foreach (var t in ch.ParticlesNear(at, ChainsToolValues.Radius))
                if (touched.Add(((long)t.Chain << 32) | (uint)t.Index)) fresh.Add(t);
            if (fresh.Count == 0) return;
            string channel = Channel, brush = ChainsToolValues.Brush, op;
            float value;
            bool angle = channel == ClothPaintedChain.AngleName;
            switch (brush)
            {
                case ChainsCalls.BrushSet: op = ChainsCalls.OpSet; value = ChainsToolValues.ValueOf(channel); break;
                case ChainsCalls.BrushErase: op = ChainsCalls.OpErase; value = 0f; break;
                case ChainsCalls.BrushSofter: op = ChainsCalls.OpAdd; value = angle ? ChainsCalls.AngleStep : -ChainsCalls.ShapeStep; break;   // wider / softer
                default: op = ChainsCalls.OpAdd; value = angle ? -ChainsCalls.AngleStep : ChainsCalls.ShapeStep; break;   // narrower / stiffer
            }
            var r = ChainsCalls.Paint(ctx, strokeNode, strokePart, fresh, channel, op, value);
            if (r != null && r.Ok && r.Value is int n) strokePainted += n;
            else if (r != null && !r.Ok) ctx.ShowResult(r);
        }

        // ------------------------------------------------------------ keys

        public override bool Key(string key, ToolMods mods)
        {
            if (pressing || mods != ToolMods.None) return false;
            string label = KeyNames.Display(key, ctx.Keys.Layout);
            int dir = label == "[" ? -1 : label == "]" ? 1 : 0;
            if (dir == 0) return false;
            ChainsToolValues.SetRadius(ChainsToolValues.Radius * (dir < 0 ? SizeDown : SizeUp));
            return true;
        }

        // ------------------------------------------------------------ the view

        public override void Draw(IToolDraw d)
        {
            DrawnDots = DrawnLines = 0;
            ColourDigest = 0;
            var cam = Cam;
            if (!cam) return;
            var t = cam.transform;
            var eye = t.position;
            string node = pressing ? strokeNode : nodeOf(), part = pressing ? strokePart : partOf();
            var ch = Instance(node, part);
            if (ch == null) return;
            int n = ch.Particles;
            if (n <= 0) return;
            if (pos.Length < n) pos = new Vector3[n];
            n = Math.Min(ch.ReadPositions(pos), Math.Min(n, ch.BoneCount));
            var e = ChainsCalls.ActiveEntry(ctx, node, ch);
            string channel = Channel;
            bool angle = channel == ClothPaintedChain.AngleName;
            var lineColour = new Color(0.75f, 0.75f, 0.8f, 1f);
            int room = ViewLines - (brushOn ? DrapeOverlay.RingSegments : 0);
            for (int k = 0; k < n && DrawnLines < room; k++)
            {
                int j = ch.ParentOf(k);
                if (j < 0 || j >= n) continue;
                d.Line(pos[j], pos[k], lineColour);
                DrawnLines++;
            }
            for (int k = 0; k < n && DrawnLines + CrossLines <= room; k++)
            {
                if (ch.IsRoot(k)) continue;   // a chain's root is never painted
                int ci = ch.ChainOf(k);
                string root = ci >= 0 && ci < ch.Chains.Count ? ch.Chains[ci].RootName : null;
                int v = ChainsCalls.PaintedValue(e, root, ch.LocalIndex(k), channel, out bool painted);
                float mapped = angle ? ch.MappedAngle(k) : ClothPaintedChain.UnpaintedShape;
                var c = ChainsCalls.PaintColour(channel, painted, v, mapped);
                DrapeOverlay.Cross(d, pos[k], eye, DrapeOverlay.ParticleArm, c);
                DrawnDots++;
                DrawnLines += CrossLines;
                ColourDigest += c.r + 2.0 * c.g + 3.0 * c.b;
            }
            if (brushOn) DrawnLines += DrapeOverlay.Ring(d, brushAt, t.right, t.up, ChainsToolValues.Radius, DrapeOverlay.Button);
        }
    }
}
