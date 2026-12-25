// Unity-free tests of the zip index (Runtime/IO/ZipIndex.cs: the central directory read in one piece), plain Mono:
// Tools/mono_tests.ps1 -Suite content -Groups ZipIndex. Generated zips (stored and deflated entries, names in several
// scripts, an empty entry, a directory entry, a ZIP64 directory of 70,000 entries) against System.IO.Compression's reader:
// the same names, methods, sizes and contents; data offsets agree with the local headers; reading an entry first (before
// its data offset was asked) and asking afterwards agree. ReadAll refuses (InvalidDataException) a short stored read, inflation
// to fewer or more bytes than declared, a method other than stored / deflate and a size deflate cannot give.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using HS2Next.IO;

namespace HS2Next.Content.Tests
{
    using HS2Next.Save.Tests;

    public static class ZipIndexTests
    {
        public static void Run(TestRunner t)
        {
            string dir = Path.Combine(t.TempDir, "zipindex");
            Directory.CreateDirectory(dir);
            var rnd = new Random(52);

            // a mixed zip
            string mixed = Path.Combine(dir, "mixed.zip");
            var contents = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            using (var z = ZipFile.Open(mixed, ZipArchiveMode.Create))
            {
                string[] names = { "manifest.xml", "abdata/chara/x/part.unity3d", "abdata/list/characustom/a_b.csv", "abdata/日本語/名前.png",
                                   "abdata/empty.bin", "abdata/dir/", "abdata/big/stored.unity3d", "abdata/Upper/Case.PNG" };
                foreach (var n in names)
                {
                    bool stored = n.EndsWith(".unity3d", StringComparison.Ordinal);
                    var e = z.CreateEntry(n, stored ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
                    if (n.EndsWith("/", StringComparison.Ordinal)) continue;
                    int len = n.Contains("empty") ? 0 : n.Contains("big") ? 300000 : 1000 + rnd.Next(5000);
                    var b = new byte[len];
                    for (int i = 0; i < len; i++) b[i] = (byte)(i % 7 == 0 ? rnd.Next(256) : 'a' + i % 13);
                    using (var s = e.Open()) s.Write(b, 0, b.Length);
                    contents[n] = b;
                }
            }
            Compare(t, mixed, contents, "mixed");

            // a ZIP64 directory (more than 65,535 entries)
            string many = Path.Combine(dir, "many.zip");
            var small = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            using (var z = ZipFile.Open(many, ZipArchiveMode.Create))
                for (int i = 0; i < 70000; i++)
                {
                    string n = "abdata/f/" + i.ToString("D6") + ".txt";
                    var e = z.CreateEntry(n, i % 2 == 0 ? CompressionLevel.NoCompression : CompressionLevel.Fastest);
                    var b = Encoding.ASCII.GetBytes("entry " + i);
                    using (var s = e.Open()) s.Write(b, 0, b.Length);
                    if (i % 997 == 0 || i == 69999) small[n] = b;
                }
            Compare(t, many, small, "zip64", 70000);

            // refusals: copies of a small zip whose central directory record of one entry is patched
            string clean = Path.Combine(dir, "refuse.zip");
            var plain = new byte[3000];
            var text = new byte[5000];
            for (int i = 0; i < plain.Length; i++) plain[i] = (byte)rnd.Next(256);
            for (int i = 0; i < text.Length; i++) text[i] = (byte)('a' + i % 13);
            using (var z = ZipFile.Open(clean, ZipArchiveMode.Create))
            {
                using (var s = z.CreateEntry("stored.bin", CompressionLevel.NoCompression).Open()) s.Write(plain, 0, plain.Length);
                using (var s = z.CreateEntry("deflated.txt", CompressionLevel.Optimal).Open()) s.Write(text, 0, text.Length);
            }
            var zip = File.ReadAllBytes(clean);
            var ci = new ZipIndex(clean);
            long storedEnd = zip.Length - ci.Entries["stored.bin"].DataOffset + 10;
            Refused(t, dir, Patch(zip, "stored.bin", 0, storedEnd, storedEnd), "stored.bin", "a stored entry declaring more bytes than the file holds (a short read)");
            Refused(t, dir, Patch(zip, "deflated.txt", null, null, text.Length - 1), "deflated.txt", "a deflated entry that inflates past its declared size");
            Refused(t, dir, Patch(zip, "deflated.txt", null, null, text.Length + 1), "deflated.txt", "a deflated entry that inflates to fewer bytes than declared");
            Refused(t, dir, Patch(zip, "deflated.txt", 12, null, null), "deflated.txt", "an entry of another compression method (12)");
            Refused(t, dir, Patch(zip, "deflated.txt", null, null, 0x7FFFFFF0), "deflated.txt", "a deflated entry declaring more than deflate can give");
            Compare(t, clean, new Dictionary<string, byte[]>(StringComparer.Ordinal) { ["stored.bin"] = plain, ["deflated.txt"] = text }, "refusals' unpatched zip");
        }

        // a copy of the zip with the central directory record of <name> patched (null: the field kept)
        static byte[] Patch(byte[] zip, string name, int? method, long? csize, long? usize)
        {
            var b = (byte[])zip.Clone();
            var nb = Encoding.UTF8.GetBytes(name);
            for (int p = 0; p + 46 <= b.Length; p++)
            {
                if (b[p] != 0x50 || b[p + 1] != 0x4b || b[p + 2] != 1 || b[p + 3] != 2) continue;
                int nlen = b[p + 28] | b[p + 29] << 8;
                if (nlen != nb.Length || p + 46 + nlen > b.Length || !b.Skip(p + 46).Take(nlen).SequenceEqual(nb)) continue;
                if (method.HasValue) { b[p + 10] = (byte)method.Value; b[p + 11] = (byte)(method.Value >> 8); }
                if (csize.HasValue) Put32(b, p + 20, csize.Value);
                if (usize.HasValue) Put32(b, p + 24, usize.Value);
                return b;
            }
            throw new InvalidOperationException("no central directory record for " + name);
        }

        static void Put32(byte[] b, int o, long v)
        {
            for (int i = 0; i < 4; i++) b[o + i] = (byte)(v >> (8 * i));
        }

        static void Refused(TestRunner t, string dir, byte[] zip, string entry, string what)
        {
            string file = Path.Combine(dir, "refuse_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".zip");
            File.WriteAllBytes(file, zip);
            var idx = new ZipIndex(file);
            t.Throws<InvalidDataException>(() => idx.ReadAll(idx.Entries[entry]), "zipindex refusals: " + what + ": InvalidDataException");
        }

        static void Compare(TestRunner t, string file, Dictionary<string, byte[]> contents, string label, int expectCount = -1)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var idx = new ZipIndex(file);
            double ms = sw.Elapsed.TotalMilliseconds;
            using (var z = ZipFile.OpenRead(file))
            {
                var refs = z.Entries.ToList();
                t.Equal(refs.Count, idx.Entries.Count, $"zipindex {label}: entry count as the framework's reader ({ms:F0} ms)");
                if (expectCount >= 0) t.Equal(expectCount, idx.Entries.Count, $"zipindex {label}: {expectCount} entries (a ZIP64 directory)");
                int bad = 0;
                foreach (var r in refs)
                {
                    if (!idx.Entries.TryGetValue(r.FullName.Replace('\\', '/'), out var e)) { bad++; continue; }
                    if (e.Size != r.Length || e.CompressedSize != r.CompressedLength || e.Name != r.FullName) bad++;
                }
                t.Equal(0, bad, $"zipindex {label}: names, sizes and compressed sizes equal the framework's reader");
            }
            int wrong = 0, offsets = 0;
            bool first = true;
            foreach (var kv in contents)
            {
                var e = idx.Entries[kv.Key];
                byte[] got;
                long off;
                if (first) { got = idx.ReadAll(e); off = e.DataOffset; }   // read before the offset was asked
                else { off = e.DataOffset; got = idx.ReadAll(e); }
                first = false;
                if (!got.SequenceEqual(kv.Value)) wrong++;
                // the data offset points behind the local header of this entry
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read))
                {
                    var lh = new byte[30];
                    fs.Position = e.LocalHeaderOffset;
                    fs.Read(lh, 0, 30);
                    bool sig = lh[0] == 0x50 && lh[1] == 0x4b && lh[2] == 3 && lh[3] == 4;
                    long expect = e.LocalHeaderOffset + 30 + (lh[26] | lh[27] << 8) + (lh[28] | lh[29] << 8);
                    if (sig && off == expect) offsets++;
                }
            }
            t.Equal(0, wrong, $"zipindex {label}: {contents.Count} entries read back equal (stored and deflated)");
            t.Equal(contents.Count, offsets, $"zipindex {label}: data offsets behind each local header");
        }
    }
}
