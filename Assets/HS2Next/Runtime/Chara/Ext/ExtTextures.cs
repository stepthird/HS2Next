// Decoding of the image files embedded in card plugin data (KSOX/KCOX PNGs, MaterialEditor PNG/JPEG;
// 4) with a content-hash cache shared by all characters: identical bytes
// are decoded once and reference-counted (Acquire / Release). Textures are uploaded and then made non-readable
// (no CPU copy kept). Sizes can be read from the file header without decoding (TrySize). A header that claims more than
// MaxDecodeSide pixels a side is refused before anything is allocated, wherever the image came from. The wrap, filter and
// aniso a material needs (WithSampler): the first caller's settings go on the cached texture; another caller with other
// settings gets a second texture of the same image with its own, owned and released with the entry. That texture is a GPU
// copy of the cached one, not a second decode (one image is decoded once whatever settings draw it). Every texture of an
// entry carries the entry's name, so which of them a caller gets (an order of calls) is not visible in a texture's name.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HS2Next.Chara.Ext
{
    public static class ExtTextures
    {
        sealed class Entry
        {
            public Texture2D Tex;
            public int Refs;
            public long Bytes;
            /// <summary>What the texture was decoded from and how (a variant that cannot be copied decodes the same).</summary>
            public byte[] Source;
            public bool Linear, Mips;
            public string Name;
            /// <summary>True once <see cref="WithSampler"/> set the texture's settings; then they are these.</summary>
            public bool Claimed;
            public int Aniso;
            public FilterMode Filter;
            public TextureWrapMode Wrap;
            /// <summary>The textures of the same bytes with other settings, and their estimated GPU bytes; null when none.</summary>
            public Dictionary<(int, FilterMode, TextureWrapMode), (Texture2D Tex, long Bytes)> Variants;
        }
        static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>(StringComparer.Ordinal);
        static readonly Dictionary<Texture2D, Entry> byTex = new Dictionary<Texture2D, Entry>();

        /// <summary>Statistics since start (or <see cref="ResetStats"/>): decodes (a sampler variant counts only when it had to be
        /// decoded instead of copied), cache hits, failures, estimated GPU bytes alive / peak (variants included).
        /// <see cref="Live"/> counts the cache entries, not their variants.</summary>
        public static int Decoded, CacheHits, Failed;
        public static long DecodedBytes, LiveBytes, PeakBytes;
        public static int Live => cache.Count;

        public static void ResetStats() { Decoded = CacheHits = Failed = 0; DecodedBytes = 0; PeakBytes = LiveBytes; }

        /// <summary>The largest side a stored image decodes at, above every image on the install: a larger header is refused.</summary>
        public const int MaxDecodeSide = 16384;

        /// <summary>True when the image's header claims a side above <see cref="MaxDecodeSide"/>.</summary>
        public static bool TooLarge(byte[] b)
        {
            if (b == null || b.Length < 24) return false;
            if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47)
            {
                uint pw = ((uint)b[16] << 24) | ((uint)b[17] << 16) | ((uint)b[18] << 8) | b[19];
                uint ph = ((uint)b[20] << 24) | ((uint)b[21] << 16) | ((uint)b[22] << 8) | b[23];
                return pw > MaxDecodeSide || ph > MaxDecodeSide;
            }
            return TrySize(b, out int w, out int h) && (w > MaxDecodeSide || h > MaxDecodeSide);
        }

        /// <summary>Cache key: SHA-1 of the bytes plus the decode settings.</summary>
        public static string Key(byte[] bytes, bool linear, bool mips)
        {
            using (var sha = SHA1.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "") + (linear ? "L" : "S") + (mips ? "M" : "N");
        }

        /// <summary>Decodes (or reuses) an image. sRGB unless <paramref name="linear"/>. Returns null when the bytes are not a
        /// loadable PNG/JPEG. Every successful call must be paired with <see cref="Release"/> of the returned key.</summary>
        public static Texture2D Acquire(byte[] bytes, bool linear, bool mips, string name, out string key)
        {
            key = null;
            if (bytes == null || bytes.Length == 0) return null;
            if (TooLarge(bytes)) { Failed++; return null; }
            key = Key(bytes, linear, mips);
            cache.TryGetValue(key, out var e);
            if (e != null && e.Tex)
            {
                e.Refs++; CacheHits++;
                return e.Tex;
            }
            var tex = Decode(bytes, linear, mips, name);
            if (tex == null)
            {
                Failed++; key = null;
                return null;
            }
            long b = SizeOf(tex, mips);
            // An entry whose texture was destroyed from outside keeps its holders: the new texture takes its place (its variants
            // go, the next WithSampler sets its settings again).
            if (e != null)
            {
                if ((object)e.Tex != null) byTex.Remove(e.Tex);
                DropVariants(e);
                e.Claimed = false;
                LiveBytes += b - e.Bytes; e.Tex = tex; e.Bytes = b; e.Refs++;
            }
            else { e = cache[key] = new Entry { Tex = tex, Refs = 1, Bytes = b }; LiveBytes += b; }
            e.Source = bytes; e.Linear = linear; e.Mips = mips; e.Name = name;
            byTex[tex] = e;
            Decoded++; DecodedBytes += b;
            if (LiveBytes > PeakBytes) PeakBytes = LiveBytes;
            return tex;
        }

        // The bytes decoded into a new non-readable texture; null when they do not decode.
        static Texture2D Decode(byte[] bytes, bool linear, bool mips, string name)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mips, linear) { name = name };
            bool ok;
            try { ok = tex.LoadImage(bytes, true); }
            catch (Exception) { ok = false; }
            if (!ok || tex.width <= 2 && tex.height <= 2 && !LooksTiny(bytes))
            {
                Object.DestroyImmediate(tex);
                return null;
            }
            return tex;
        }

        static long SizeOf(Texture2D tex, bool mips)
        {
            long b = (long)tex.width * tex.height * 4;
            return mips ? b * 4 / 3 : b;
        }

        static void Apply(Texture2D tex, int aniso, FilterMode filter, TextureWrapMode wrap)
        {
            tex.anisoLevel = aniso;
            tex.filterMode = filter;
            tex.wrapMode = wrap;
        }

        /// <summary>
        /// The texture to draw <paramref name="tex"/> with the given wrap, filter and aniso. A texture of this cache: the first call
        /// sets them on it and returns it, a later call with the same settings returns it too, one with other settings returns a
        /// second texture of the same image with those settings and the same name (<see cref="Variant"/>; one per distinct
        /// settings, owned by the entry and released with it; the cached texture when none can be made). Any other texture gets
        /// the settings and is returned.
        /// </summary>
        public static Texture2D WithSampler(Texture2D tex, int aniso, FilterMode filter, TextureWrapMode wrap)
        {
            if (!tex) return tex;
            if (!byTex.TryGetValue(tex, out var e) || !ReferenceEquals(e.Tex, tex))
            {
                Apply(tex, aniso, filter, wrap);
                return tex;
            }
            if (!e.Claimed)
            {
                Apply(tex, aniso, filter, wrap);
                e.Claimed = true; e.Aniso = aniso; e.Filter = filter; e.Wrap = wrap;
                return tex;
            }
            if (e.Aniso == aniso && e.Filter == filter && e.Wrap == wrap) return tex;
            var k = (aniso, filter, wrap);
            long old = 0;
            if (e.Variants != null && e.Variants.TryGetValue(k, out var v))
            {
                if (v.Tex) return v.Tex;
                old = v.Bytes;   // destroyed from outside: made again below
            }
            var nv = Variant(e, out bool decoded);
            if (nv == null) return tex;
            Apply(nv, aniso, filter, wrap);
            long b = SizeOf(nv, e.Mips);
            if (e.Variants == null) e.Variants = new Dictionary<(int, FilterMode, TextureWrapMode), (Texture2D Tex, long Bytes)>();
            e.Variants[k] = (nv, b);
            LiveBytes += b - old;
            if (decoded) { Decoded++; DecodedBytes += b; }
            if (LiveBytes > PeakBytes) PeakBytes = LiveBytes;
            return nv;
        }

        /// <summary>
        /// A second texture of the entry's image, named like it, its sampler settings left to the caller. With a graphics device
        /// that copies textures: a texture of the cached one's size, format, mip count and colour space, made non-readable (no CPU
        /// copy kept) and filled by a GPU copy of every mip level of the cached texture. Without a graphics device: the same texture
        /// without the copy (the cached texture is not readable and holds no pixels there either). Only a device that cannot copy,
        /// or a copy that throws, decodes the bytes again (<paramref name="decoded"/> true). Null when nothing could be made.
        /// </summary>
        static Texture2D Variant(Entry e, out bool decoded)
        {
            decoded = false;
            var src = e.Tex;
            bool noDevice = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
            if (noDevice || (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) != 0)
            {
                Texture2D t = null;
                try
                {
                    t = new Texture2D(src.width, src.height, src.format, src.mipmapCount, e.Linear, true) { name = e.Name };
                    // uploaded and made non-readable before the copy: an Apply after it would overwrite it with the CPU buffer
                    t.Apply(false, true);
                    if (!noDevice) Graphics.CopyTexture(src, t);
                    return t;
                }
                catch (Exception)
                {
                    if (t) Object.DestroyImmediate(t);
                }
            }
            if (e.Source == null) return null;
            var d = Decode(e.Source, e.Linear, e.Mips, e.Name);
            decoded = d != null;
            return d;
        }

        static void DropVariants(Entry e)
        {
            if (e.Variants == null) return;
            foreach (var v in e.Variants.Values)
            {
                LiveBytes -= v.Bytes;
                if (v.Tex) Object.DestroyImmediate(v.Tex);
            }
            e.Variants = null;
        }

        /// <summary>Drops one reference; the texture and its sampler variants are destroyed when none is left.</summary>
        public static void Release(string key)
        {
            if (key == null || !cache.TryGetValue(key, out var e)) return;
            if (--e.Refs > 0) return;
            cache.Remove(key);
            if ((object)e.Tex != null) byTex.Remove(e.Tex);
            DropVariants(e);
            LiveBytes -= e.Bytes;
            if (e.Tex) Object.DestroyImmediate(e.Tex);
        }

        // LoadImage leaves a 2x2 texture (or an 8x8 "?" in some versions) when it fails without returning false;
        // a real 1..2 px image says so in its header.
        static bool LooksTiny(byte[] bytes) => TrySize(bytes, out int w, out int h) && w <= 2 && h <= 2;

        /// <summary>Width/height from a PNG IHDR or a JPEG SOFn header, without decoding.</summary>
        public static bool TrySize(byte[] b, out int w, out int h)
        {
            w = h = 0;
            if (b == null || b.Length < 24) return false;
            if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47)
            {
                w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
                h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
                return w > 0 && h > 0;
            }
            if (b[0] == 0xFF && b[1] == 0xD8)
            {
                int i = 2;
                while (i + 9 < b.Length)
                {
                    if (b[i] != 0xFF) { i++; continue; }
                    byte m = b[i + 1];
                    if (m == 0xD8 || m == 0x01 || (m >= 0xD0 && m <= 0xD7)) { i += 2; continue; }
                    int len = (b[i + 2] << 8) | b[i + 3];
                    bool sof = m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC;
                    if (sof)
                    {
                        h = (b[i + 5] << 8) | b[i + 6];
                        w = (b[i + 7] << 8) | b[i + 8];
                        return w > 0 && h > 0;
                    }
                    i += 2 + len;
                }
            }
            return false;
        }
    }
}
