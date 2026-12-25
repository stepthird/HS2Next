// A garment definition's weak spots, Unity-free (14.4): `HNCG` section 6, one byte per source render vertex (0-255; ClothDefinition.WeakSpots),
// painted by the tool's «Weak spots» mode and read by the damage's places. A triangle's weight is 2 x the mean of its three corners' bytes / 255 (0 at 0, 1 near 128, 2 at
// 255); a garment with no section weighs 1 everywhere; one painted all 0 takes no damage. The first stroke on a garment starts every vertex at Neutral (128, a weight of 1.004)
// and raises or lowers the touched ones by its amounts. Saved with «Save as the garment's definition», applied with cloth.def.apply as the definition's other sections; a
// section painted for another vertex count is kept and not used (ClothDefinition.WeakSpotsFor, cloth.defMismatch).
using System;
using System.Collections.Generic;

namespace HS2Next.Scenes.Cloth
{
    /// <summary>(7.3a) The weak spots of a garment definition: the weights the damage reads and the paint that writes them.</summary>
    public static class ClothWeakSpots
    {
        /// <summary>The byte a garment's first stroke starts every vertex at (a weight of 2 x 128 / 255 = 1.004).</summary>
        public const byte Neutral = 128;

        /// <summary>The weight of the triangle of corners <paramref name="a"/>, <paramref name="b"/>, <paramref name="c"/>: 2 x their bytes' mean / 255 (double); 1 when
        /// <paramref name="spots"/> is null (not painted). A corner outside the bytes counts as Neutral.</summary>
        public static double TriangleWeight(byte[] spots, int a, int b, int c)
        {
            if (spots == null) return 1.0;
            int B(int v) => v >= 0 && v < spots.Length ? spots[v] : Neutral;
            return 2.0 * (B(a) + B(b) + B(c)) / (3.0 * 255.0);
        }

        /// <summary>The weights of a triangle list (3 corners a triangle, as a submesh's indices): one per triangle (1 everywhere when <paramref name="spots"/> is null).</summary>
        public static double[] TriangleWeights(byte[] spots, IReadOnlyList<int> corners)
        {
            if (corners == null) throw new ArgumentNullException(nameof(corners));
            var w = new double[corners.Count / 3];
            for (int t = 0; t < w.Length; t++) w[t] = TriangleWeight(spots, corners[3 * t], corners[3 * t + 1], corners[3 * t + 2]);
            return w;
        }

        /// <summary>True when <paramref name="spots"/> are painted and every byte is 0: the garment takes no damage (the status line «No weak spots: {0} takes no damage»).</summary>
        public static bool TakesNoDamage(byte[] spots)
        {
            if (spots == null) return false;
            foreach (byte b in spots) if (b != 0) return false;
            return true;
        }

        /// <summary>A fresh section of <paramref name="vertices"/> bytes at <see cref="Neutral"/>.</summary>
        public static byte[] Fresh(int vertices)
        {
            if (vertices < 0) throw new ArgumentOutOfRangeException(nameof(vertices));
            var s = new byte[vertices];
            for (int i = 0; i < s.Length; i++) s[i] = Neutral;
            return s;
        }

        /// <summary>
        /// One stroke of the «Weak spots» mode on definition <paramref name="d"/>: each of <paramref name="vertices"/> (source render vertices; others are skipped) raised
        /// (<paramref name="raise"/>) or lowered by round(amount x 255) of its <paramref name="amounts"/> (0-1: the brush's strength and falloff there), held in 0-255. A
        /// definition with no section, or one painted for another vertex count than its key's, starts from <see cref="Fresh"/>. Returns how many bytes changed (the section is
        /// made even when none did, so a stroke always leaves the garment painted).
        /// </summary>
        public static int Paint(ClothDefinition d, IReadOnlyList<int> vertices, IReadOnlyList<float> amounts, bool raise)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            if (amounts == null || amounts.Count != vertices.Count) throw new ArgumentException("one amount per vertex");
            int n = d.Key.Vertices;
            var s = d.WeakSpots != null && d.WeakSpots.Length == n ? d.WeakSpots : Fresh(n);
            int changed = 0;
            for (int i = 0; i < vertices.Count; i++)
            {
                int v = vertices[i];
                if (v < 0 || v >= n) continue;
                float a = amounts[i];
                if (!(a > 0f)) continue;
                int delta = (int)Math.Round(Math.Min(1.0, a) * 255.0, MidpointRounding.AwayFromZero);
                int x = s[v] + (raise ? delta : -delta);
                byte nb = (byte)Math.Max(0, Math.Min(255, x));
                if (nb != s[v]) { s[v] = nb; changed++; }
            }
            d.WeakSpots = s;
            return changed;
        }

        /// <summary>Takes the section away (every weight 1 again); true when there was one.</summary>
        public static bool Clear(ClothDefinition d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            bool had = d.WeakSpots != null;
            d.WeakSpots = null;
            return had;
        }
    }
}
