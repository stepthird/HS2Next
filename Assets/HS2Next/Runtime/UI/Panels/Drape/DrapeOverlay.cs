// What the drape tool draws over the view, by IToolDraw: never in a capture. The brush ring (48 segments in the camera's plane), a cross at the pointer's point on the
// garment, the drag's target and the line from the grab's centre to it, a cross per frozen particle (Freeze) and per pinned particle (Pin, brighter the firmer it holds), a
// line per seam and button (Button: intact or broken); (7.3) the openings' rings (Slide), the stroke (Tear, Cut), the grabs' handles with a line to each target (Grab, and
// while the panel's «Grabs» list is open), a listed piece's outline; (7.3a) the «Mend» brush, a cross per weak-spot painted vertex («Weak spots»), the small
// holes' dots (while the panel's «Tear look» section is open). The view draws at most ViewLines lines a frame and a cross is three: the ring, the pointer's cross and the lines go
// first, then as many crosses as the rest of the frame's lines holds (about 1,350), the nearest to the pointer first; no cross is issued that the view would drop.
using System;
using HS2Next.Api.Unity;
using UnityEngine;

namespace HS2Next.UI.Panels
{
    public static class DrapeOverlay
    {
        public const int RingSegments = 48;
        /// <summary>The lines the view draws a frame at most (ToolHost's limit), and the lines of one cross.</summary>
        public const int ViewLines = 4096, CrossLines = 3;
        /// <summary>The crosses a frame issues at most after the ring and the pointer's cross (in Freeze and Pin, where no other line is drawn).</summary>
        public const int MaxCrosses = (ViewLines - RingSegments - CrossLines) / CrossLines;

        /// <summary>The crosses that fit in the frame's lines after <paramref name="linesUsed"/>.</summary>
        public static int CrossesAfter(int linesUsed) => Math.Max(0, (ViewLines - linesUsed) / CrossLines);
        /// <summary>A cross's arm against the distance from the eye: at the pointer, and per particle.</summary>
        public const float PointerArm = 0.003f, ParticleArm = 0.0045f;

        public static readonly Color Drag = new Color(1f, 0.6f, 0.1f), Freeze = new Color(1f, 0.2f, 0.8f), Pin = new Color(0.2f, 0.85f, 1f), Push = new Color(1f, 0.9f, 0.2f),
            Smooth = new Color(0.3f, 1f, 0.5f), Restore = new Color(1f, 0.35f, 0.25f), Button = new Color(0.95f, 0.95f, 0.95f), Intact = new Color(0.3f, 1f, 0.4f),
            Broken = new Color(1f, 0.3f, 0.2f);
        /// <summary>(7.3) The openings' rings (Slide), the stroke (Tear, Cut), the grabs' handles and their lines to the targets (Grab, and while the panel's
        /// «Grabs» list is open), a listed piece's outline.</summary>
        public static readonly Color Opening = new Color(0.95f, 0.75f, 0.3f), Stroke = new Color(1f, 0.3f, 0.3f), Grab = new Color(0.3f, 0.8f, 1f),
            Piece = new Color(1f, 1f, 0.4f);
        /// <summary>(7.3a) The «Mend» brush, the weak-spot paint (raised; lowered below the neutral value darker), the small holes' dots while the panel's «Tear
        /// look» section is open.</summary>
        public static readonly Color Mend = new Color(0.4f, 1f, 0.5f), WeakSpot = new Color(1f, 0.5f, 0.2f), WeakSpotLow = new Color(0.45f, 0.3f, 0.25f),
            HoleDot = new Color(1f, 0.9f, 0.3f);

        static readonly Vector2[] circle = MakeCircle();

        static Vector2[] MakeCircle()
        {
            var c = new Vector2[RingSegments + 1];
            for (int i = 0; i <= RingSegments; i++)
            {
                float a = i * 2f * Mathf.PI / RingSegments;
                c[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return c;
        }

        /// <summary>The colour of a tool mode (DrapeTool's names); white for none.</summary>
        public static Color ColourOf(string mode)
        {
            switch (mode)
            {
                case DrapeTool.ModeDrag: return Drag;
                case DrapeTool.ModeFreeze: return Freeze;
                case DrapeTool.ModePin: return Pin;
                case DrapeTool.ModePush: return Push;
                case DrapeTool.ModeSmooth: return Smooth;
                case DrapeTool.ModeRestore: return Restore;
                case DrapeTool.ModeSlide: return Opening;
                case DrapeTool.ModeTear: case DrapeTool.ModeCut: return Stroke;
                case DrapeTool.ModeGrab: return Grab;
                case DrapeTool.ModeMend: return Mend;
                case DrapeTool.ModeWeakSpots: return WeakSpot;
                default: return Button;
            }
        }

        /// <summary>The colour of a pin's cross by its multiplier (0-255, 100 = 1.0; 0 = pinned): brighter the firmer it holds.</summary>
        public static Color PinColour(byte m)
        {
            float k = 1f - Mathf.Min((int)m, 100) / 100f * 0.65f;
            return new Color(Pin.r * k, Pin.g * k, Pin.b * k, 1f);
        }

        /// <summary>The brush ring: <see cref="RingSegments"/> lines in the plane of <paramref name="right"/> and <paramref name="up"/>. Lines issued.</summary>
        public static int Ring(IToolDraw d, Vector3 centre, Vector3 right, Vector3 up, float radius, Color c)
        {
            var last = centre + (right * circle[0].x + up * circle[0].y) * radius;
            for (int i = 1; i <= RingSegments; i++)
            {
                var next = centre + (right * circle[i].x + up * circle[i].y) * radius;
                d.Line(last, next, c);
                last = next;
            }
            return RingSegments;
        }

        /// <summary>
        /// (7.3) A polyline through <paramref name="count"/> points of <paramref name="points"/> picked by <paramref name="index"/> (closed: back to the first),
        /// at most <paramref name="limit"/> lines. Lines issued.
        /// </summary>
        public static int Polyline(IToolDraw d, Vector3[] points, int count, Func<int, int> index, bool closed, Color c, int limit)
        {
            if (points == null || count < 2 || limit <= 0) return 0;
            int lines = 0, n = closed ? count : count - 1;
            for (int k = 0; k < n && lines < limit; k++)
            {
                int a = index(k), b = index((k + 1) % count);
                if (a < 0 || b < 0 || a >= points.Length || b >= points.Length) continue;
                d.Line(points[a], points[b], c);
                lines++;
            }
            return lines;
        }

        /// <summary>A cross at <paramref name="p"/> whose arm is <paramref name="arm"/> times its distance from <paramref name="eye"/>.</summary>
        public static void Cross(IToolDraw d, Vector3 p, Vector3 eye, float arm, Color c) => d.Marker(p, Mathf.Max(1e-5f, arm * Vector3.Distance(eye, p)), c);

        // the order of one frame's crosses: reused
        static float[] keys = new float[0];
        static int[] order = new int[0];

        /// <summary>
        /// A cross per particle that <paramref name="shown"/> takes, the nearest to <paramref name="near"/> first, at most <paramref name="limit"/>; each in the colour
        /// <paramref name="colour"/> gives it. The crosses issued.
        /// </summary>
        public static int Crosses(IToolDraw d, Vector3[] positions, int count, Func<int, bool> shown, Func<int, Color> colour, Vector3 near, Vector3 eye, int limit = MaxCrosses)
        {
            if (positions == null || count <= 0 || limit <= 0) return 0;
            count = Math.Min(count, positions.Length);
            if (keys.Length < count)
            {
                keys = new float[count];
                order = new int[count];
            }
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                if (!shown(i)) continue;
                keys[n] = (positions[i] - near).sqrMagnitude;
                order[n] = i;
                n++;
            }
            if (n == 0) return 0;
            if (n > 1) Array.Sort(keys, order, 0, n);
            int drawn = Math.Min(n, limit);
            for (int k = 0; k < drawn; k++)
            {
                int i = order[k];
                Cross(d, positions[i], eye, ParticleArm, colour(i));
            }
            return drawn;
        }
    }
}
