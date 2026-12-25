// FileNameTests (7.4a): the file-safe names of the save flows (FileNames.Safe, behind InspectorFlows.Safe). Names that were
// valid before keep their result (compared with the rule of 1.4, copied below); Windows device names (with or without an
// extension) and names too long for a folder entry are repaired.
using System;
using System.IO;
using System.Linq;

namespace HS2Next.UI.Core.Tests
{
    using HS2Next.Save.Tests;
    using HS2Next.UI.Core;

    public static class FileNameTests
    {
        /// <summary>The rule of 1.4 (InspectorFlows.Safe before 7.4a): the reference for names that were valid.</summary>
        static string Before(string name, string fallback)
        {
            if (name == null) name = "";
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Trim();
            return name.Length == 0 ? fallback : name;
        }

        static readonly string Emoji = "\U0001F600";

        public static void Run(TestRunner t)
        {
            // names valid before: the same result as before
            var valid = new[]
            {
                "Alice", "MI_Ch_ara", "日本語の名前", "名前 with spaces", "a.b.c", "my.pose.v2", "CONSOLE", "CONNIE", "con-x", "Con Air",
                "COM10", "LPT10", "COMA", "NULL", "nullable.pose", "AUXILIARY", "PRN2", "x.CON", "2026_1124_1300_00", "a/b\\c",
                "  padded  ", "tab\tname", Emoji + " emoji", "name..", "...", ".hidden", "CON:", "_CON", "COM 1", new string('a', 240),
                "COM0", "LPT0.pose",
            };
            int same = 0;
            foreach (var n in valid)
            {
                string want = Before(n, "chara"), got = FileNames.Safe(n, "chara");
                if (got == want) same++;
                else t.Check(false, "valid name «" + Show(n) + "» keeps its result «" + Show(want) + "» (got «" + Show(got) + "»)");
            }
            t.Equal(valid.Length, same, valid.Length + " names valid before keep their result");
            t.Equal("chara", FileNames.Safe(null, "chara"), "null -> the fallback");
            t.Equal(null, FileNames.Safe("", null), "empty -> the fallback (null)");
            t.Equal("pose", FileNames.Safe("   ", "pose"), "blank -> the fallback");

            // device names (with or without an extension) and too long names: repaired
            string a300 = new string('a', 300), longPair = "a" + string.Concat(Enumerable.Repeat(Emoji, 130));
            var bad = new (string input, string want)[]
            {
                ("CON", "CON_"), ("con", "con_"), ("Nul", "Nul_"), ("  NUL  ", "NUL_"), ("PRN.txt", "PRN_.txt"),
                ("AUX.tar.gz", "AUX_.tar.gz"), ("COM1", "COM1_"), ("com9", "com9_"), ("LPT1", "LPT1_"), ("LPT9.x", "LPT9_.x"),
                ("COM¹", "COM¹_"), ("lpt³.pose", "lpt³_.pose"), ("CON .txt", "CON_ .txt"), ("aux  .x", "aux_  .x"),
                ("CON.", "CON_."),
                (a300, new string('a', FileNames.MaxLength)),
                (new string('あ', 250), new string('あ', FileNames.MaxLength)),
                (longPair, "a" + string.Concat(Enumerable.Repeat(Emoji, 119))),
                (new string('x', 239) + "  " + new string('y', 20), new string('x', 239)),
                ("CON." + new string('b', 300), "CON_." + new string('b', FileNames.MaxLength - 5)),
            };
            foreach (var (input, want) in bad)
                t.Equal(want, FileNames.Safe(input, "chara"), "«" + Show(input) + "» -> «" + Show(want) + "»");

            // every result: no device name before its first dot, at most MaxLength characters, no broken surrogate pair
            int ok = 0, all = 0;
            foreach (var n in valid.Concat(bad.Select(b => b.input)))
            {
                string r = FileNames.Safe(n, "chara");
                all++;
                if (r.Length <= FileNames.MaxLength && !FileNames.IsDeviceName(r) && !char.IsHighSurrogate(r[r.Length - 1])) ok++;
                else t.Check(false, "«" + Show(n) + "» -> «" + Show(r) + "» is a device name, too long or ends inside a pair");
            }
            t.Equal(all, ok, all + " results are no device name, at most " + FileNames.MaxLength + " characters, whole pairs");
            t.Check(FileNames.IsDeviceName("con.hs2nchara") && FileNames.IsDeviceName("COM²") && !FileNames.IsDeviceName("CONSOLE") && !FileNames.IsDeviceName("COM0"),
                "IsDeviceName: con.hs2nchara and COM² are device names, CONSOLE and COM0 are not");
        }

        static string Show(string s) => s == null ? "null" : s.Length > 40 ? s.Substring(0, 20) + "…(" + s.Length + ")" : s.Replace("\t", "\\t");
    }
}
