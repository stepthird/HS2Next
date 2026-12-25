// MaterialEditTest.full, the texture groups (package C): MT1-MT3, MT5-MT8. See MaterialEditTest.cs. Images are made here, a few pixels of
// one colour; nothing is shown or opened.
//   MT1  import: a PNG and a JPEG in; a WebP, a text file named .png, an animated PNG, a header of 8,193 pixels, 65 MiB and a body that does
//        not decode refused with bad_args on file, the store unchanged.
//   MT2  the same bytes on two targets: one res entry, one decode.
//   MT3  import, undo, save: the entry absent; redo, save: present; undo never leaves a name without its bytes.
//   MT5  an import from a folder with a marked name: no reply, history label, finding or saved file holds that name.
//   MT6  a document naming an image with a header of 60,000 pixels: nothing allocated, the finding, the app alive.
//   MT7  an item released: the decoded images go.
//   MT8  one decoded image on materials whose replaced textures differ in wrap, filter and aniso: each draws its own settings,
//        whichever applied first or last, materials with equal settings share one texture, every texture of the image has the
//        image's name; released, the image and its second texture go; decoded again and applied in the other order, every material
//        draws the same settings and names as before.
// MaterialEditTest.play, with a graphics device (registered in PlayMain, MaterialEditTest_Map.cs):
//   MT9  a second texture of one decoded image (ExtTextures.WithSampler with other settings) equals the decoded one pixel for pixel: a
//        16x16 image of four colours as PNG (RGBA32), JPEG (RGB24) and linear PNG; every mip level of both read back from the GPU, equal
//        within 1/255, the decoded one's level 0 equal to a CPU decode of the bytes; name, size, format, colour space and mip count equal;
//        the asked settings on the second texture, the first ones kept; one decode for both where the device copies textures; no error
//        logged while the second texture is made and read.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using HS2Next;
using HS2Next.Chara.Ext;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static MakerTestKit;

public static partial class MaterialEditTest
{
    static partial void FullTextures(McHost h)
    {
        if (Want("MT1")) Guard("MT1 import", () => Mt1(h));
        if (Want("MT2")) Guard("MT2 the same bytes twice", () => Mt2(h));
        if (Want("MT3")) Guard("MT3 import, undo, save", () => Mt3(h));
        if (Want("MT5")) Guard("MT5 no path anywhere", () => Mt5(h));
        if (Want("MT6")) Guard("MT6 a header of 60,000 pixels", () => Mt6(h));
        if (Want("MT7")) Guard("MT7 released", () => Mt7(h));
        if (Want("MT8")) Guard("MT8 one image, two samplers", Mt8);
    }

    /// <summary>A texture property the target's material offers, and the array it edits.</summary>
    sealed class MtSite
    {
        public string Key, Target, Material, Property;
        public Target Array;
    }

    // the first target with a texture property
    static MtSite MtPick(McHost h, string key, bool second = false)
    {
        string image = TestImage(h, Color.gray);
        bool skipped = false;
        foreach (var t in Targets(h, key))
        {
            var c = Cases(h, key, t, image).FirstOrDefault(x => x.Type == "texture");
            if (c == null) continue;
            if (second && !skipped) { skipped = true; continue; }
            return new MtSite { Key = key, Target = t.Name, Material = c.MaterialName, Property = c.Property.Substring(1), Array = t };
        }
        return null;
    }

    static JObject MtCall(McHost h, MtSite s, string file) =>
        h.Call(new { cmd = "chara.edit.materials.set", key = s.Key, target = s.Target, type = "texture", material = s.Material, property = s.Property, file });

    static byte[] MtImage(Color c, bool jpeg = false, int side = 8)
    {
        var t = new Texture2D(side, side, TextureFormat.RGBA32, false);
        var px = new Color[side * side];
        for (int i = 0; i < px.Length; i++) px[i] = c;
        t.SetPixels(px);
        t.Apply();
        var b = jpeg ? t.EncodeToJPG() : t.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(t);
        return b;
    }

    // a PNG's signature and header chunk claiming that size, with `tail` after them
    static byte[] MtPngHeader(int w, int h, byte[] tail = null)
    {
        var s = new MemoryStream();
        s.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, 0, 8);
        void Be(int v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
        Be(13);
        s.Write(Encoding.ASCII.GetBytes("IHDR"), 0, 4);
        Be(w);
        Be(h);
        s.Write(new byte[] { 8, 6, 0, 0, 0 }, 0, 5);
        Be(0);
        if (tail != null) s.Write(tail, 0, tail.Length);
        return s.ToArray();
    }

    static byte[] MtChunk(string type, int length)
    {
        var b = new byte[12 + length];
        b[3] = (byte)length;
        Encoding.ASCII.GetBytes(type).CopyTo(b, 4);
        return b;
    }

    static string MtFolder(string name)
    {
        string d = Path.Combine(HostDir, name);
        Directory.CreateDirectory(d);
        return d;
    }

    static Dictionary<string, byte[]> MtEntries(string path)
    {
        var d = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using (var ms = new MemoryStream(File.ReadAllBytes(path)))
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
            foreach (var e in zip.Entries)
                using (var s = e.Open())
                using (var o = new MemoryStream())
                {
                    s.CopyTo(o);
                    d[e.FullName] = o.ToArray();
                }
        return d;
    }

    static bool MtHolds(byte[] bytes, string text)
    {
        // UTF-8 and UTF-16: a file holds a name in either
        foreach (var needle in new[] { Encoding.UTF8.GetBytes(text), Encoding.Unicode.GetBytes(text) })
            for (int i = 0; i + needle.Length <= bytes.Length; i++)
            {
                int k = 0;
                while (k < needle.Length && bytes[i + k] == needle[k]) k++;
                if (k == needle.Length) return true;
            }
        return false;
    }

    // ---------------------------------------------------------------- MT1

    static void Mt1(McHost h)
    {
        string key = NewScene(h);
        var s = MtPick(h, key);
        if (!Check("MT1 a target with a texture property", s != null, "")) return;
        var res = h.Session.Model.File.Res;
        string dir = MtFolder("mt1");

        var png = MtImage(new Color(0.8f, 0.2f, 0.1f, 1f));
        var jpg = MtImage(new Color(0.1f, 0.2f, 0.8f, 1f), jpeg: true);
        foreach (var (name, bytes, ext) in new[] { ("mt1_a.png", png, "png"), ("mt1_b.jpg", jpg, "jpg"), ("mt1_c.jpeg", MtImage(new Color(0.1f, 0.8f, 0.2f, 1f), jpeg: true), "jpg") })
        {
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, bytes);
            int n0 = res.Count;
            var r = MtCall(h, s, path);
            Check("MT1 " + name + ": accepted", r.Value<bool?>("ok") == true, Short(r.ToString()));
            string want = ResStore.NameOf(bytes);
            var row = (r["items"] as JArray)?.OfType<JObject>().SingleOrDefault();
            Check("MT1 " + name + ": the item names its res entry", (string)row?["image"] == want && want.EndsWith("." + ext, StringComparison.Ordinal), row?.ToString());
            Check("MT1 " + name + ": one entry more, the bytes as read", res.Count == n0 + 1 && res.Get(want)?.SequenceEqual(bytes) == true, res.Count + "");
            var m = Named(h, key, s.Array, s.Material)[0];
            var tex = m.GetTexture("_" + s.Property);
            Check("MT1 " + name + ": on the material", tex && tex.width == 8 && tex.height == 8, tex ? tex.width + "x" + tex.height : "none");
            Check("MT1 " + name + ": no path in the reply", !r.ToString().Contains(dir.Replace("\\", "\\\\")) && !r.ToString().Contains(name), Short(r.ToString()));
        }

        // refused: the file's kind, its header, its length, its body
        string big = Path.Combine(dir, "mt1_big.png");
        using (var f = File.Create(big))
        {
            var head = MtPngHeader(16, 16);
            f.Write(head, 0, head.Length);
            f.SetLength((65L << 20));
        }
        string json = Json(s.Array.List(Stored(h, key)));
        var refused = new List<(string name, string path, string reason)>
        {
            ("a WebP", Write(dir, "mt1_webp.png", Encoding.ASCII.GetBytes("RIFF\x24\0\0\0WEBPVP8 \x18\0\0\0").Concat(new byte[32]).ToArray()), "neither a PNG"),
            ("a text file named .png", Write(dir, "mt1_text.png", Encoding.ASCII.GetBytes("this is no image at all, only text\n")), "neither a PNG"),
            ("an animated PNG", Write(dir, "mt1_apng.png", MtPngHeader(16, 16, MtChunk("acTL", 8).Concat(MtChunk("IDAT", 8)).ToArray())), "animated"),
            ("a header of 8,193 pixels", Write(dir, "mt1_side.png", MtPngHeader(8193, 16, new byte[64])), "8192"),
            ("a tall header of 8,193 pixels", Write(dir, "mt1_tall.png", MtPngHeader(16, 8193, new byte[64])), "8192"),
            ("65 MiB", big, "64 MiB"),
            ("a body that does not decode", Write(dir, "mt1_body.png", MtPngHeader(64, 64, Enumerable.Repeat((byte)0x5a, 256).ToArray())), "decoded"),
        };
        foreach (var (what, path, reason) in refused)
        {
            int n0 = res.Count;
            long bytes0 = res.TotalBytes;
            int history = HistoryCount(h);
            var r = MtCall(h, s, path);
            Check("MT1 " + what + ": bad_args on file", r.Value<string>("code") == "bad_args" && (string)r["detail"]?["arg"] == "file", Short(r.ToString()));
            Check("MT1 " + what + ": the reason", r.Value<string>("error")?.Contains(reason) == true, Short(r.ToString()));
            Check("MT1 " + what + ": no path in the reply", !r.ToString().Contains(Path.GetFileName(path)) && !r.ToString().Contains("mt1"), Short(r.ToString()));
            Check("MT1 " + what + ": the store unchanged, no entry, the array unchanged", res.Count == n0 && res.TotalBytes == bytes0 && HistoryCount(h) == history && Json(s.Array.List(Stored(h, key))) == json, "");
        }
        File.Delete(big);

        // the UI row's path: one edit with the file
        string good = Write(dir, "mt1_row.png", MtImage(new Color(0.3f, 0.3f, 0.6f, 1f)));
        var live0 = ExtTextures.Live;
        MaterialEditTarget.TryParse(key, s.Target, out var target, out _);
        var set = h.App.Ops.SetMaterial(target, MaterialEditRequest.Texture(s.Material, s.Property).WithFile(good), new ExecuteOptions { Source = CommandSource.User, Label = StudioOps.Labels.MaterialTexture });
        Check("MT1 an edit names the image, under the UI's label", set.Ok && TopLabel(h) == StudioOps.Labels.MaterialTexture, set.ToString());
        Check("MT1 the hold is released: the item's image took the place of the one it replaced", ExtTextures.Live == live0, ExtTextures.Live + " / " + live0);
        h.Ok(new { cmd = "chara.edit.materials.clear", key, target = s.Target, all = true }, "MT1 clear");
        Check("MT1 cleared: no reference is left behind", ExtTextures.Live == live0 - 1, ExtTextures.Live + " / " + live0);
    }

    static string Write(string dir, string name, byte[] bytes)
    {
        string p = Path.Combine(dir, name);
        File.WriteAllBytes(p, bytes);
        return p;
    }

    static int HistoryCount(McHost h) => (h.Call(new { cmd = "history" })["undo"] as JArray)?.Count ?? 0;
    static string TopLabel(McHost h) => (string)(h.Call(new { cmd = "history" })["undo"] as JArray)?.FirstOrDefault();

    // ---------------------------------------------------------------- MT2

    static void Mt2(McHost h)
    {
        string key = NewScene(h);
        var a = MtPick(h, key);
        var b = MtPick(h, key, second: true);
        if (!Check("MT2 two targets with a texture property", a != null && b != null, "")) return;
        var res = h.Session.Model.File.Res;
        var bytes = MtImage(new Color(0.5f, 0.1f, 0.5f, 1f));
        string path = Write(MtFolder("mt2"), "mt2.png", bytes), other = Write(MtFolder("mt2b"), "another_name.png", bytes);
        int n0 = res.Count, d0 = ExtTextures.Decoded;
        var r1 = MtCall(h, a, path);
        Check("MT2 the first target", r1.Value<bool?>("ok") == true, Short(r1.ToString()));
        Check("MT2 one decode", ExtTextures.Decoded == d0 + 1, (ExtTextures.Decoded - d0) + "");
        var r2 = MtCall(h, b, other);
        Check("MT2 the second target, by another file of the same bytes", r2.Value<bool?>("ok") == true, Short(r2.ToString()));
        Check("MT2 one res entry", res.Count == n0 + 1, (res.Count - n0) + "");
        Check("MT2 one decode for both", ExtTextures.Decoded == d0 + 1, (ExtTextures.Decoded - d0) + "");
        Check("MT2 both items name it", (string)r1["items"]?[0]?["image"] == (string)r2["items"]?[0]?["image"], "");
        foreach (var s in new[] { a, b }) h.Ok(new { cmd = "chara.edit.materials.clear", key, target = s.Target, all = true }, "MT2 clear");
    }

    // ---------------------------------------------------------------- MT3

    static void Mt3(McHost h)
    {
        string key = NewScene(h);
        var s = MtPick(h, key);
        if (!Check("MT3 a target with a texture property", s != null, "")) return;
        var bytes = MtImage(new Color(0.2f, 0.7f, 0.7f, 1f));
        string name = ResStore.NameOf(bytes);
        var r = MtCall(h, s, Write(MtFolder("mt3"), "mt3.png", bytes));
        Check("MT3 import", r.Value<bool?>("ok") == true, Short(r.ToString()));
        h.Ok(new { cmd = "undo" }, "MT3 undo");
        h.Rt.ApplyNow();
        var res = h.Session.Model.File.Res;
        Check("MT3 undo keeps the bytes in the store", res.Contains(name), "");
        var save = h.Ok(new { cmd = "scene.save", name = "mt3a", overwrite = true, thumb = "placeholder", clock = "2026-11-05T00:00:00Z" }, "MT3 save after undo");
        Check("MT3 the file lacks the image", !MtEntries((string)save["path"]).ContainsKey(name), "");
        Check("MT3 the store still holds it", res.Contains(name), "");
        h.Ok(new { cmd = "redo" }, "MT3 redo");
        h.Rt.ApplyNow();
        var items = h.Ok(new { cmd = "chara.edit.materials.items", key, target = s.Target }, "MT3 items after redo");
        Check("MT3 redo: the item applies, its name has its bytes", (string)items["targets"]?[0]?["items"]?[0]?["status"] == "applied", Short(items.ToString()));
        save = h.Ok(new { cmd = "scene.save", name = "mt3b", overwrite = true, thumb = "placeholder", clock = "2026-11-05T00:00:00Z" }, "MT3 save after redo");
        var entries = MtEntries((string)save["path"]);
        Check("MT3 the file holds the image", entries.TryGetValue(name, out var e) && e.SequenceEqual(bytes), "");
        h.Ok(new { cmd = "chara.edit.materials.clear", key, target = s.Target, all = true }, "MT3 clear");
    }

    // ---------------------------------------------------------------- MT5

    static void Mt5(McHost h)
    {
        const string mark = "MTFIVEMARKEDFOLDER";
        string key = NewScene(h);
        var s = MtPick(h, key);
        if (!Check("MT5 a target with a texture property", s != null, "")) return;
        string file = "picked_" + mark + ".png";
        var r = MtCall(h, s, Write(MtFolder(mark), file, MtImage(new Color(0.6f, 0.6f, 0.1f, 1f))));
        Check("MT5 import", r.Value<bool?>("ok") == true, Short(r.ToString()));
        Check("MT5 the reply", !r.ToString().Contains(mark), Short(r.ToString()));
        foreach (var q in new object[] { new { cmd = "history" }, new { cmd = "scene.doc", capture = false }, new { cmd = "chara.edit.materials.items", key }, new { cmd = "chara.edit.materials", key, part = "clothes" }, new { cmd = "chara.edit.materials", key, part = "face" } })
        {
            var a = h.Call(q);
            Check("MT5 " + a.Value<string>("cmd") + ": no mark", !a.ToString().Contains(mark), "");
        }
        Check("MT5 no finding holds it", h.Rt.Findings.All(f => (f.Message ?? "").IndexOf(mark, StringComparison.Ordinal) < 0), "");
        var files = new List<(string what, string path)>();
        files.Add(("scene", (string)h.Ok(new { cmd = "scene.save", name = "mt5", overwrite = true, thumb = "placeholder", clock = "2026-11-05T00:00:00Z" }, "MT5 scene.save")["path"]));
        files.Add(("character", (string)h.Ok(new { cmd = "chara.save", key, name = "mt5", overwrite = true }, "MT5 chara.save")["path"]));
        files.Add(("coordinate", (string)h.Ok(new { cmd = "coord.save", key, name = "mt5", overwrite = true }, "MT5 coord.save")["path"]));
        foreach (var (what, path) in files)
        {
            Check("MT5 " + what + ": the file's bytes", !MtHolds(File.ReadAllBytes(path), mark), "");
            int hits = 0, n = 0;
            foreach (var kv in MtEntries(path))
            {
                n++;
                if (kv.Key.Contains(mark) || MtHolds(kv.Value, mark)) hits++;
            }
            Check("MT5 " + what + ": 0 of " + n + " entries hold the mark", n > 0 && hits == 0, hits + "");
        }
        h.Ok(new { cmd = "chara.edit.materials.clear", key, target = s.Target, all = true }, "MT5 clear");
    }

    // ---------------------------------------------------------------- MT6

    static void Mt6(McHost h)
    {
        string key = NewScene(h);
        var s = MtPick(h, key);
        if (!Check("MT6 a target with a texture property", s != null, "")) return;
        // a file's image is not held to the import's limits: the store takes it, the guard before decoding answers
        string name = h.Session.Model.File.Res.Add(MtPngHeader(60000, 60000, new byte[64]));
        int failed = ExtTextures.Failed, live = ExtTextures.Live;
        var r = h.Call(new { cmd = "chara.edit.materials.set", key, target = s.Target, type = "texture", material = s.Material, property = s.Property, image = name });
        Check("MT6 the edit is stored", r.Value<bool?>("ok") == true, Short(r.ToString()));
        Check("MT6 the status says it", (string)r["items"]?[0]?["status"] == "undecodable", Short(r.ToString()));
        Check("MT6 nothing decoded, Failed + 1", ExtTextures.Failed > failed && ExtTextures.Live == live, (ExtTextures.Failed - failed) + ", live " + (ExtTextures.Live - live));
        var save = h.Ok(new { cmd = "scene.save", name = "mt6", overwrite = true, thumb = "placeholder", clock = "2026-11-05T00:00:00Z" }, "MT6 scene.save");
        h.Ok(new { cmd = "scene.new" }, "MT6 scene.new");
        failed = ExtTextures.Failed;
        h.Ok(new { cmd = "scene.load", path = (string)save["path"] }, "MT6 scene.load");
        h.Rt.ApplyNow();
        Check("MT6 the load: Failed + 1", ExtTextures.Failed > failed, (ExtTextures.Failed - failed) + "");
        Check("MT6 the finding", h.Rt.Findings.Any(f => f.Code == MaterialEditorApplier.TextureTooLargeKind), string.Join(", ", h.Rt.Findings.Select(f => f.Code).Distinct()));
        h.Ok(new { cmd = "ping" }, "MT6 the app answers");
        h.Ok(new { cmd = "chara.edit.materials.clear", key, target = s.Target, all = true }, "MT6 clear");
    }

    // ---------------------------------------------------------------- MT7

    static void Mt7(McHost h)
    {
        h.Ok(new { cmd = "scene.new" }, "MT7 scene.new");
        int live = ExtTextures.Live;
        var add = h.Ok(new { cmd = "item.add", no = 399 }, "MT7 item.add");
        string id = (string)add["added"]?[0]?["key"];
        h.Rt.ApplyNow();
        var slot = h.Ok(new { cmd = "item.materials", key = id, allProps = true }, "MT7 item.materials")["renderers"]?[0]?["slots"]?[0] as JObject;
        string texture = (slot?["props"] as JObject)?.Properties().FirstOrDefault(p => p.Name == "_MainTex" || p.Name == "_BaseMap")?.Name;
        if (!Check("MT7 the item has a texture property", texture != null, Short(slot?.ToString() ?? "no slot"))) return;
        string path = Write(MtFolder("mt7"), "mt7.png", MtImage(new Color(0.9f, 0.5f, 0.2f, 1f)));
        h.Ok(new { cmd = "item.materials.set", key = id, type = "texture", material = MeKey.Format((string)slot["material"]), property = texture.Substring(1), file = path }, "MT7 item.materials.set file");
        Check("MT7 the item holds its image", ExtTextures.Live == live + 1, (ExtTextures.Live - live) + "");
        h.Ok(new { cmd = "scene.new" }, "MT7 the item released");
        h.Rt.ApplyNow();
        Check("MT7 ExtTextures.Live back to the start", ExtTextures.Live == live, (ExtTextures.Live - live) + "");
    }

    // ---------------------------------------------------------------- MT8

    static string MtSampler(Texture t) => t ? t.wrapMode + "/" + t.filterMode + "/" + t.anisoLevel : "none";

    static void Mt8()
    {
        var bytes = MtImage(new Color(0.35f, 0.75f, 0.25f, 1f), side: 4);
        int live0 = ExtTextures.Live;
        long bytes0 = ExtTextures.LiveBytes;
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
        if (!Check("MT8 a shader with a texture", shader != null, "")) return;
        var made = new List<UnityEngine.Object>();
        string Prop(Material m) => m.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
        Material Mat(TextureWrapMode wrap, FilterMode filter, int aniso)
        {
            var old = new Texture2D(2, 2) { wrapMode = wrap, filterMode = filter, anisoLevel = aniso };
            var m = new Material(shader);
            made.Add(old);
            made.Add(m);
            m.SetTexture(Prop(m), old);
            return m;
        }
        string Drawn(Material m) { var t = m.GetTexture(Prop(m)); return t ? t.name + " " + MtSampler(t) : "none"; }
        string[] first = null;
        string k1 = null, k2 = null, k3 = null;
        try
        {
            var t1 = ExtTextures.Acquire(bytes, false, true, "mt8", out k1);
            var t2 = ExtTextures.Acquire(bytes, false, true, "mt8", out k2);
            if (!Check("MT8 one decoded texture for both holders", t1 && ReferenceEquals(t1, t2) && ExtTextures.Live == live0 + 1, (ExtTextures.Live - live0) + "")) return;
            var ma = Mat(TextureWrapMode.Repeat, FilterMode.Bilinear, 1);
            var mb = Mat(TextureWrapMode.Clamp, FilterMode.Point, 4);
            var mc = Mat(TextureWrapMode.Clamp, FilterMode.Point, 4);
            // A, then B and C, then A written again: each write takes the settings of what it replaces on that material
            MaterialWrites.SetTexture(ma, Prop(ma), t1, null);
            MaterialWrites.SetTexture(mb, Prop(mb), t2, null);
            MaterialWrites.SetTexture(mc, Prop(mc), t1, null);
            MaterialWrites.SetTexture(ma, Prop(ma), t1, null);
            var ta = ma.GetTexture(Prop(ma));
            var tb = mb.GetTexture(Prop(mb));
            var tc = mc.GetTexture(Prop(mc));
            Check("MT8 material A draws Repeat, Bilinear, aniso 1 (the texture it replaced)",
                  ta && ta.wrapMode == TextureWrapMode.Repeat && ta.filterMode == FilterMode.Bilinear && ta.anisoLevel == 1, MtSampler(ta));
            Check("MT8 materials B and C draw Clamp, Point, aniso 4 (the texture each replaced), one texture for both",
                  tb && tb.wrapMode == TextureWrapMode.Clamp && tb.filterMode == FilterMode.Point && tb.anisoLevel == 4 && ReferenceEquals(tb, tc),
                  MtSampler(tb) + " / " + MtSampler(tc));
            Check("MT8 two textures of the one image, one cache entry, both with the image's name", ta && tb && !ReferenceEquals(ta, tb)
                  && ta.width == tb.width && ta.height == tb.height && ta.name == "mt8" && tb.name == "mt8" && ExtTextures.Live == live0 + 1,
                  (ta ? ta.name : "none") + " / " + (tb ? tb.name : "none") + ", live " + (ExtTextures.Live - live0));
            first = new[] { Drawn(ma), Drawn(mb), Drawn(mc) };
        }
        finally
        {
            ExtTextures.Release(k1);
            ExtTextures.Release(k2);
            if (first == null) foreach (var o in made) if (o) UnityEngine.Object.DestroyImmediate(o);
        }
        Check("MT8 released: the image and its second texture go (Live and LiveBytes back to the start)",
              ExtTextures.Live == live0 && ExtTextures.LiveBytes == bytes0, "live " + (ExtTextures.Live - live0) + ", bytes " + (ExtTextures.LiveBytes - bytes0));
        try
        {
            if (first == null) return;
            // the same materials built again and written in the other order: what each draws does not depend on the order
            var t3 = ExtTextures.Acquire(bytes, false, true, "mt8", out k3);
            if (!Check("MT8 decoded again", t3, "")) return;
            var ma = Mat(TextureWrapMode.Repeat, FilterMode.Bilinear, 1);
            var mb = Mat(TextureWrapMode.Clamp, FilterMode.Point, 4);
            var mc = Mat(TextureWrapMode.Clamp, FilterMode.Point, 4);
            MaterialWrites.SetTexture(mc, Prop(mc), t3, null);
            MaterialWrites.SetTexture(mb, Prop(mb), t3, null);
            MaterialWrites.SetTexture(ma, Prop(ma), t3, null);
            var again = new[] { Drawn(ma), Drawn(mb), Drawn(mc) };
            Check("MT8 in the other order every material draws the same settings and names", again.SequenceEqual(first),
                  string.Join(", ", first) + " <> " + string.Join(", ", again));
        }
        finally
        {
            ExtTextures.Release(k3);
            foreach (var o in made) if (o) UnityEngine.Object.DestroyImmediate(o);
        }
        Check("MT8 released again: Live and LiveBytes back to the start",
              ExtTextures.Live == live0 && ExtTextures.LiveBytes == bytes0, "live " + (ExtTextures.Live - live0) + ", bytes " + (ExtTextures.LiveBytes - bytes0));
    }

    // ---------------------------------------------------------------- MT9

    // a side x side image, one colour per quadrant (PNG: one quadrant half transparent)
    static byte[] MtQuadrants(bool jpeg, int side = 16)
    {
        var q = new[] { new Color32(220, 40, 30, 255), new Color32(30, 200, 60, 255), new Color32(40, 50, 210, 255), new Color32(230, 210, 40, jpeg ? (byte)255 : (byte)128) };
        var t = new Texture2D(side, side, TextureFormat.RGBA32, false);
        var px = new Color32[side * side];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
                px[y * side + x] = q[(y < side / 2 ? 0 : 2) + (x < side / 2 ? 0 : 1)];
        t.SetPixels32(px);
        t.Apply();
        var b = jpeg ? t.EncodeToJPG(100) : t.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(t);
        return b;
    }

    // the raw bytes of one mip level as the GPU holds them; null when the read fails
    static byte[] MtLevel(Texture t, int level)
    {
        var rq = UnityEngine.Rendering.AsyncGPUReadback.Request(t, level);
        rq.WaitForCompletion();
        return rq.hasError ? null : rq.GetData<byte>().ToArray();
    }

    // the largest difference of two equally long byte arrays; -1 when either is missing or the lengths differ
    static int MtMaxDiff(byte[] a, byte[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return -1;
        int m = 0;
        for (int i = 0; i < a.Length; i++) m = Math.Max(m, Math.Abs(a[i] - b[i]));
        return m;
    }

    static string MtDesc(Texture2D t) =>
        t ? $"{t.name} {t.width}x{t.height} {t.format} {t.graphicsFormat} sRGB {t.isDataSRGB} mips {t.mipmapCount} readable {t.isReadable} {MtSampler(t)}" : "none";

    static IEnumerator Mt9()
    {
        var device = SystemInfo.graphicsDeviceType;
        var copy = SystemInfo.copyTextureSupport;
        Info($"MT9 graphics {device}, copyTextureSupport {copy}");
        if (!Check("MT9 a graphics device", device != UnityEngine.Rendering.GraphicsDeviceType.Null, device.ToString())) yield break;
        bool copies = (copy & UnityEngine.Rendering.CopyTextureSupport.Basic) != 0;
        foreach (var (what, jpeg, linear) in new[] { ("PNG", false, false), ("JPEG", true, false), ("linear PNG", false, true) })
            Mt9Case(what, MtQuadrants(jpeg), linear, copies);
    }

    static void Mt9Case(string what, byte[] bytes, bool linear, bool copies)
    {
        string p = "MT9 " + what + ": ";
        string name = "mt9_" + what.Replace(' ', '_');
        int live0 = ExtTextures.Live, d0 = ExtTextures.Decoded;
        long bytes0 = ExtTextures.LiveBytes;
        var logged = new List<string>();
        var warned = new List<string>();
        var gate = new object();
        void OnLog(string msg, string stack, LogType type)
        {
            lock (gate)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) logged.Add(type + ": " + msg);
                else if (type == LogType.Warning) warned.Add(msg);
            }
        }
        string key = null;
        Texture2D cpu = null;
        try
        {
            var src = ExtTextures.Acquire(bytes, linear, true, name, out key);
            if (!Check(p + "decoded", src && key != null, "")) return;
            Check(p + "one decode", ExtTextures.Decoded == d0 + 1, (ExtTextures.Decoded - d0) + "");
            Check(p + "the decoded texture has more than one mip level", src.mipmapCount > 1, MtDesc(src));
            // claimed with one setting; another setting makes the second texture
            var claimed = ExtTextures.WithSampler(src, 1, FilterMode.Bilinear, TextureWrapMode.Repeat);
            Check(p + "the first settings go on the decoded texture", ReferenceEquals(claimed, src), MtDesc(claimed));
            Texture2D v;
            byte[][] a, b;
            Application.logMessageReceivedThreaded += OnLog;
            try
            {
                v = ExtTextures.WithSampler(src, 4, FilterMode.Point, TextureWrapMode.Clamp);
                a = new byte[src ? src.mipmapCount : 0][];
                b = new byte[a.Length][];
                if (v && !ReferenceEquals(v, src) && v.mipmapCount == src.mipmapCount)
                    for (int l = 0; l < a.Length; l++)
                    {
                        a[l] = MtLevel(src, l);
                        b[l] = MtLevel(v, l);
                    }
            }
            finally { Application.logMessageReceivedThreaded -= OnLog; }
            Info(p + "decoded " + MtDesc(src) + (linear ? " (asked linear)" : " (asked sRGB)"));
            Info(p + "second  " + MtDesc(v));
            if (!Check(p + "a second texture", v && !ReferenceEquals(v, src), MtDesc(v))) return;
            Check(p + "name, size, format, colour space and mip count of the decoded one",
                  v.name == src.name && v.name == name && v.width == src.width && v.height == src.height && v.format == src.format
                  && v.graphicsFormat == src.graphicsFormat && v.isDataSRGB == src.isDataSRGB && v.mipmapCount == src.mipmapCount,
                  MtDesc(v) + " <> " + MtDesc(src));
            Check(p + "the second texture draws the asked settings", v.wrapMode == TextureWrapMode.Clamp && v.filterMode == FilterMode.Point && v.anisoLevel == 4, MtSampler(v));
            Check(p + "the decoded texture keeps its settings", src.wrapMode == TextureWrapMode.Repeat && src.filterMode == FilterMode.Bilinear && src.anisoLevel == 1, MtSampler(src));
            Check(p + "no CPU copy kept", !v.isReadable && !src.isReadable, v.isReadable + " / " + src.isReadable);
            int want = copies ? 1 : 2;
            Check(p + (copies ? "one decode for both textures (a GPU copy)" : "decoded again (the device copies no textures)"), ExtTextures.Decoded == d0 + want, (ExtTextures.Decoded - d0) + " of " + want);
            lock (gate)
            {
                Check(p + "no error logged while the second texture was made and read", logged.Count == 0, Short(string.Join(" | ", logged), 600));
                if (warned.Count > 0) Info(p + "warnings meanwhile: " + Short(string.Join(" | ", warned), 600));
            }

            // the decoded texture holds the image: its level 0 against a CPU decode of the same bytes
            cpu = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear);
            bool cpuOk = cpu.LoadImage(bytes, false);
            var want0 = cpuOk ? cpu.GetPixels32() : null;
            var raw0 = a.Length > 0 ? a[0] : null;
            int n = src.width * src.height, stride = raw0 != null && raw0.Length >= n * 4 ? 4 : 3, worst = -1;
            if (want0 != null && want0.Length == n && raw0 != null && raw0.Length >= n * stride)
            {
                worst = 0;
                // the raw bytes are in the texture's own channel order: ARGB32 (what LoadImage makes of a PNG) has alpha first
                bool alphaFirst = stride == 4 && src.format == TextureFormat.ARGB32;
                int rgb = alphaFirst ? 1 : 0, alpha = alphaFirst ? 0 : 3;
                for (int i = 0; i < n; i++)
                {
                    worst = Math.Max(worst, Math.Abs(raw0[stride * i + rgb] - want0[i].r));
                    worst = Math.Max(worst, Math.Abs(raw0[stride * i + rgb + 1] - want0[i].g));
                    worst = Math.Max(worst, Math.Abs(raw0[stride * i + rgb + 2] - want0[i].b));
                    if (stride == 4) worst = Math.Max(worst, Math.Abs(raw0[stride * i + alpha] - want0[i].a));
                }
            }
            string Px(int i) => raw0 != null && raw0.Length >= (i + 1) * stride ? string.Join(",", raw0.Skip(i * stride).Take(stride)) : "-";
            Info(p + $"level 0 read back, {stride} bytes a pixel, the four corners {Px(0)} {Px(src.width - 1)} {Px(n - src.width)} {Px(n - 1)}");
            Check(p + "the decoded texture's level 0 read back equals a CPU decode of the bytes (within 1/255)", worst >= 0 && worst <= 1,
                  worst < 0 ? "not read: " + (raw0?.Length ?? -1) + " bytes, CPU decode " + cpuOk : "largest difference " + worst);

            // the second texture against the decoded one, level by level
            var levels = new List<string>();
            bool same = a.Length == src.mipmapCount && a.Length > 1;
            for (int l = 0; l < a.Length; l++)
            {
                int d = MtMaxDiff(a[l], b[l]);
                levels.Add($"{l}:{(a[l] == null ? "unread" : b[l] == null ? "second unread" : d < 0 ? "length " + a[l].Length + "/" + b[l].Length : d.ToString())}");
                same &= d >= 0 && d <= 1;
            }
            Check(p + "every mip level of the second texture equals the decoded one's (within 1/255)", same, string.Join(" ", levels));
        }
        finally
        {
            if (cpu) UnityEngine.Object.DestroyImmediate(cpu);
            ExtTextures.Release(key);
        }
        Check(p + "released: Live and LiveBytes back to the start", ExtTextures.Live == live0 && ExtTextures.LiveBytes == bytes0,
              "live " + (ExtTextures.Live - live0) + ", bytes " + (ExtTextures.LiveBytes - bytes0));
    }
}
