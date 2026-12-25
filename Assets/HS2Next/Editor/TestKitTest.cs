// TestKitTest: checks of the test kit and of process state the other rows rely on (Phase 7.4a M2; headless, a HeadlessBatch
// member or alone):
//   TK1  TestOnly (the -only filter of the test classes, review T113#13): on made-up ids, a gate that asks about every id leaves
//        none unknown, an id no gate asks about is unknown, Offer counts as asking, no filter lets everything run; and a class's
//        end check FAILs on the unknown ids it is given.
//   TK2  the statics the app sets from its settings at every start (AppSettings.Finish and KinematicsSettings.ApplyToRuntime:
//        the map options, the cloth part's frame budgets and steps, the look's refresh, the shots' ray budget, the IK options)
//        start at the values the default settings give them (MapOptions.AudioLink started true while the
//        settings' default is false). The values now (a fresh process, or a batch member after the hygiene put them back) are
//        compared with the values AppSettings.Defaults() writes, then put back. The list is read against the source: every static
//        Finish and ApplyToRuntime assign is on it, and every entry resolves to a static of the product. Self-test: a static set
//        away from its default before the comparison is reported.
// Run: Tools/unity_batch.ps1 -Method TestKitTest.Run -NoGraphics [-MethodArgs @('-only','TK2')]. Report:
// Spike/out/testkit/testkit_report.txt, first line "SUMMARY: N PASS, M FAIL"; exit 1 on a FAIL. Numbers and names only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HS2Next.App;
using HS2Next.Content;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class TestKitTest
{
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "testkit");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "testkit_report.txt");

    /// <summary>The statics AppSettings.Finish and KinematicsSettings.ApplyToRuntime assign, by their full names.</summary>
    static readonly string[] SettingsStatics =
    {
        "HS2Next.Scenes.Runtime.MapOptions.AudioLink", "HS2Next.Scenes.Runtime.MapOptions.MaxMirrors", "HS2Next.Scenes.Runtime.MapOptions.AudioLinkEditor",
        "HS2Next.Scenes.Runtime.ClothPart.SettleFrameMs", "HS2Next.Scenes.Runtime.ClothPart.ToolFrameMs", "HS2Next.Scenes.Runtime.ClothPart.ToolRelaxSteps",
        "HS2Next.Scenes.Runtime.ClothPart.CoverReach", "HS2Next.Scenes.Runtime.ClothPart.TakeOffSteps", "HS2Next.Scenes.Runtime.ClothPart.FollowQuietMs",
        "HS2Next.Scenes.Runtime.ClothLook.RefreshMs", "HS2Next.Scenes.Runtime.ClothShotHoles.RayMs",
        "HS2Next.Motion.Ik.IkOptions.Exclusive", "HS2Next.Motion.Ik.IkOptions.RotationLimits", "HS2Next.Motion.Ik.IkOptions.LimitMinInterior",
        "HS2Next.Motion.Ik.IkOptions.MissingTargetsFirstFrame",
    };

    const string SettingsSource = "Assets/HS2Next/Runtime/App/AppSettings.cs";

    static StringBuilder rep;
    static int passes, fails;
    static string current = "";
    static readonly Dictionary<string, (int pass, int fail)> perGroup = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
    static TestOnly only;

    static string Arg(string name)
    {
        var a = TestArgs.Get();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    static void Info(string s) => rep.AppendLine("   " + s);

    static bool Check(string name, bool ok, string detail = "")
    {
        rep.AppendLine($"{(ok ? "PASS" : "FAIL")}  [{current}] {name}{(string.IsNullOrEmpty(detail) ? "" : "  " + detail)}");
        if (ok) passes++; else fails++;
        perGroup.TryGetValue(current, out var v);
        perGroup[current] = ok ? (v.pass + 1, v.fail) : (v.pass, v.fail + 1);
        return ok;
    }

    static void Group(string id, string title, Action a)
    {
        if (!(only == null || only.Contains(id))) return;
        current = id;
        rep.AppendLine();
        rep.AppendLine($"== {id} {title}");
        try { a(); }
        catch (Exception e) { Check("exception", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
    }

    public static void Run()
    {
        rep = new StringBuilder(); passes = fails = 0; perGroup.Clear(); current = "";
        var o = Arg("-only");
        only = TestOnly.Of(o == null ? null : o.Split(',', '+').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        var sw = Stopwatch.StartNew();
        Directory.CreateDirectory(OutDir);
        rep.AppendLine($"TestKitTest (Unity {Application.unityVersion})");
        Group("TK1", "TestOnly: the -only filter that knows its unknown ids", Tk1);
        Group("TK2", "the statics set from the settings start at the default settings' values", Tk2);
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        var sum = new StringBuilder();
        sum.AppendLine($"SUMMARY: {passes} PASS, {fails} FAIL ({sw.Elapsed.TotalSeconds:F0} s)");
        foreach (var kv in perGroup.OrderBy(k => k.Key, StringComparer.Ordinal)) sum.AppendLine($"  {kv.Key}: {kv.Value.pass} pass, {kv.Value.fail} fail");
        rep.Insert(0, sum.ToString());
        File.WriteAllText(Report, rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"TESTKIT TEST DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    // ------------------------------------------------------------ TK1

    static void Tk1()
    {
        Check("TestOnly.SelfTest on made-up ids", TestOnly.SelfTest());
        // a class's gate and end check, on a made-up run with a mistyped id
        var f = TestOnly.Of(new[] { "WR4", "WR4x" });
        var ran = new List<string>();
        foreach (var id in new[] { "WR1", "WR4", "WR4r" })
            if (f == null || f.Contains(id)) ran.Add(id);
        Check("a made-up run: only the named group ran, the mistyped id is the one unknown", ran.SequenceEqual(new[] { "WR4" }) && f.Unknown.SequenceEqual(new[] { "WR4x" }),
            f.UnknownText);
        Check("no -only: a null filter (every group runs)", TestOnly.Of(null) == null);
    }

    // ------------------------------------------------------------ TK2

    sealed class Slot
    {
        public string Name;
        public FieldInfo Field;
        public PropertyInfo Property;
        public object Get() => Field != null ? Field.GetValue(null) : Property.GetValue(null);
        public void Set(object v) { if (Field != null) Field.SetValue(null, v); else Property.SetValue(null, v); }
    }

    static Slot Resolve(string full)
    {
        int dot = full.LastIndexOf('.');
        string typeName = full.Substring(0, dot), member = full.Substring(dot + 1);
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName, false)).FirstOrDefault(t => t != null);
        if (type == null) return null;
        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var fi = type.GetField(member, F);
        if (fi != null && !fi.IsLiteral && !fi.IsInitOnly) return new Slot { Name = full, Field = fi };
        var pi = type.GetProperty(member, F);
        if (pi != null && pi.CanRead && pi.CanWrite) return new Slot { Name = full, Property = pi };
        return null;
    }

    static string Text(object v) => v is float f ? f.ToString("R", CultureInfo.InvariantCulture) : v is double d ? d.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(v, CultureInfo.InvariantCulture);

    /// <summary>The statics a method of the settings source assigns (lines "HS2Next.X.Y.Z = ..." in its body).</summary>
    static List<string> AssignedIn(string source, string signature)
    {
        int at = source.IndexOf(signature, StringComparison.Ordinal);
        if (at < 0) return null;
        int open = source.IndexOf('{', at), depth = 0, end = open;
        for (int i = open; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}' && --depth == 0) { end = i; break; }
        }
        var body = source.Substring(open, end - open);
        return Regex.Matches(body, @"(?m)^\s*(HS2Next(?:\.\w+)+)\s*=(?!=)").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
    }

    static void Tk2()
    {
        // the list against the source
        string src = File.ReadAllText(Path.Combine(ContentSettings.ProjectRoot, SettingsSource));
        var finish = AssignedIn(src, "void Finish()");
        var kin = AssignedIn(src, "public void ApplyToRuntime()");
        bool kinCalled = Regex.IsMatch(src, @"Kinematics\.ApplyToRuntime\(\);");
        var assigned = (finish ?? new List<string>()).Concat(kinCalled ? kin ?? new List<string>() : new List<string>()).Distinct().ToList();
        var missing = assigned.Where(x => !SettingsStatics.Contains(x)).ToList();
        var stale = SettingsStatics.Where(x => !assigned.Contains(x)).ToList();
        Check("the list holds every static AppSettings.Finish and KinematicsSettings.ApplyToRuntime assign, and only those",
            finish != null && kin != null && kinCalled && missing.Count == 0 && stale.Count == 0 && assigned.Count == SettingsStatics.Length,
            $"{assigned.Count} assigned in the source ({finish?.Count} in Finish, {kin?.Count} in ApplyToRuntime, called {kinCalled}); not listed: {(missing.Count == 0 ? "none" : string.Join(", ", missing))}; listed, not assigned: {(stale.Count == 0 ? "none" : string.Join(", ", stale))}");
        var slots = SettingsStatics.Select(Resolve).ToList();
        var unresolved = SettingsStatics.Where((x, i) => slots[i] == null).ToList();
        if (!Check("every listed static resolves to a settable static of the product", unresolved.Count == 0, unresolved.Count == 0 ? $"{slots.Count} statics" : string.Join(", ", unresolved)))
            return;

        var start = slots.Select(s => s.Get()).ToList();
        try
        {
            // what the default settings write (no file, no command line)
            AppSettings.Defaults(new string[0]);
            var defaults = slots.Select(s => s.Get()).ToList();
            var differ = new List<string>();
            for (int i = 0; i < slots.Count; i++)
            {
                Info($"{slots[i].Name}: starts {Text(start[i])}, the defaults give {Text(defaults[i])}");
                if (!Equals(start[i], defaults[i])) differ.Add($"{slots[i].Name} starts {Text(start[i])}, the defaults give {Text(defaults[i])}");
            }
            Check("every static starts at the value the default settings give it", differ.Count == 0, differ.Count == 0 ? $"{slots.Count} statics" : string.Join("; ", differ));

            // self-test: a static moved away from its default before the comparison is reported
            var probe = slots.First(s => s.Name.EndsWith(".MaxMirrors", StringComparison.Ordinal));
            probe.Set((int)probe.Get() + 1);
            object moved = probe.Get();
            AppSettings.Defaults(new string[0]);
            object back = probe.Get();
            Check("self-test: MaxMirrors moved to " + Text(moved) + " before the defaults reads as a difference", !Equals(moved, back), $"after the defaults {Text(back)}");
        }
        finally
        {
            for (int i = 0; i < slots.Count; i++) slots[i].Set(start[i]);
        }
        var after = slots.Select(s => s.Get()).ToList();
        Check("the statics are put back as they were", after.SequenceEqual(start));
    }
}
