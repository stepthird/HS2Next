// Bridge tests: the log ring keeps equal message and stack strings once (7.4a, the ring's 16 MiB row).
// Memory of a full ring against the same entries each holding its own strings (what the ring held before), for three mixes
// of Unity-like lines; the strings leave the ring's table with their last entry; log.tail answers the input unchanged.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

namespace HS2Next.Bridge.Tests
{
    public static class LogRingSharing
    {
        const int Cap = 2000;

        /// <summary>A Unity-like stack trace of about 3,100 characters; <paramref name="k"/> makes it distinct. A new string at every call.</summary>
        static string Stack(int k)
        {
            var b = new StringBuilder(3200);
            for (int i = 0; i < 20; i++)
                b.Append("HS2Next.App.Plugins.PluginHost:Enable").Append(k).Append('_').Append(i)
                 .Append(" (System.String guid, HS2Next.App.Plugins.PluginRecord r) (at Assets/HS2Next/Runtime/App/Plugins/PluginHost.cs:")
                 .Append(100 + i).Append(")\n");
            return b.ToString();
        }

        /// <summary>A log message of about 90 characters; a new string at every call.</summary>
        static string Message(int k) => new StringBuilder().Append("[plugin stp3.test.history] enabled in ").Append(k).Append(" ms; the state came back from the scene's block").ToString();

        static LogEntryType TypeOf(int i) => i % 3 == 0 ? LogEntryType.Log : i % 3 == 1 ? LogEntryType.Warning : LogEntryType.Error;

        sealed class Mix
        {
            public string Name;
            public Func<int, int> MessageKey, StackKey;
        }

        static readonly Mix Repeat3 = new Mix { Name = "3 lines repeating", MessageKey = i => i % 3, StackKey = i => i % 3 };
        static readonly Mix Distinct = new Mix { Name = "2,000 distinct lines", MessageKey = i => 1000 + i, StackKey = i => 1000 + i };
        static readonly Mix Stacks3 = new Mix { Name = "distinct messages, 3 stacks", MessageKey = i => 1000 + i, StackKey = i => i % 3 };

        static long Heap()
        {
            for (int k = 0; k < 3; k++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
            return GC.GetTotalMemory(true);
        }

        /// <summary>
        /// Runs <paramref name="f"/> on a thread of its own. Mono's collectors scan stacks conservatively: a dead frame's slot
        /// that still named an earlier build kept it alive in later readings on one thread. A finished thread's stack is gone.
        /// </summary>
        static long OnThread(Func<long> f)
        {
            long v = 0;
            var th = new System.Threading.Thread(() => v = f());
            th.Start();
            th.Join();
            return v;
        }

        /// <summary>Managed bytes the object built by <paramref name="build"/> keeps alive: the median of three builds.</summary>
        static long Retained(Func<object> build)
        {
            var l = new List<long>();
            for (int k = 0; k < 3; k++)
            {
                long a = OnThread(Heap);
                long b = OnThread(() => { var keep = build(); long h = Heap(); GC.KeepAlive(keep); return h; });
                l.Add(b - a);
            }
            l.Sort();
            return l[1];
        }

        static void Fill(LogRing r, Mix m, int n, int from = 0)
        {
            for (int i = from; i < from + n; i++) r.Add(TypeOf(i), Message(m.MessageKey(i)), Stack(m.StackKey(i)));
        }

        /// <summary>The same entries, each holding its own strings: what the ring held before it shared them.</summary>
        static object Reference(Mix m)
        {
            var a = new LogEntry[Cap];
            for (int i = 0; i < Cap; i++)
                a[i] = new LogEntry { Seq = i + 1, TimeUtc = DateTime.UtcNow, Type = TypeOf(i), Message = Message(m.MessageKey(i)), Stack = Stack(m.StackKey(i)) };
            return a;
        }

        sealed class SameInstance : IEqualityComparer<string>
        {
            public bool Equals(string a, string b) => ReferenceEquals(a, b);
            public int GetHashCode(string s) => RuntimeHelpers.GetHashCode(s);
        }

        /// <summary>Distinct string instances among the ring's entries (messages and stacks).</summary>
        static int Instances(LogRing r)
        {
            var set = new HashSet<string>(new SameInstance());
            foreach (var e in r.Tail(r.Capacity, LogEntryType.Log, 0, out _)) { set.Add(e.Message); if (e.Stack != null) set.Add(e.Stack); }
            return set.Count;
        }

        /// <summary>Every entry of the ring equals the input of lines <paramref name="from"/>.. (message, stack, type, seq).</summary>
        static int Mismatches(LogRing r, Mix m, int from)
        {
            int bad = 0, i = from;
            foreach (var e in r.Tail(r.Capacity, LogEntryType.Log, 0, out _))
            {
                if (!string.Equals(e.Message, Message(m.MessageKey(i)), StringComparison.Ordinal)
                    || !string.Equals(e.Stack, Stack(m.StackKey(i)), StringComparison.Ordinal)
                    || e.Type != TypeOf(i) || e.Seq != i + 1) bad++;
                i++;
            }
            return bad;
        }

        public static void Run(BridgeChecks t)
        {
            // the memory of a full ring, three mixes (bars set before the first measurement)
            var bars = new Dictionary<Mix, double> { [Repeat3] = 0.10, [Stacks3] = 0.10, [Distinct] = 1.05 };
            foreach (var m in new[] { Repeat3, Stacks3, Distinct })
            {
                long reference = Retained(() => Reference(m));
                long ring = Retained(() => { var r = new LogRing(Cap); Fill(r, m, Cap); return r; });
                double ratio = reference > 0 ? ring / (double)reference : double.NaN;
                t.Info($"log ring full of {Cap} entries, {m.Name}: {ring / 1024.0:F0} KiB; the same entries each with its own strings: {reference / 1024.0:F0} KiB; ratio {ratio:F3} (bar {bars[m]:F2})");
                t.Check(reference > 1000000 && ratio <= bars[m], $"log ring, {m.Name}: a full ring keeps at most {bars[m]:P0} of the unshared entries' memory ({ring} of {reference} B)");
            }

            // equal strings are one instance; the entries answer their input
            var r3 = new LogRing(Cap);
            Fill(r3, Repeat3, Cap);
            t.Equal(6, Instances(r3), "log ring, 3 lines repeating: the 2,000 entries hold 3 messages and 3 stacks");
            t.Equal(0, Mismatches(r3, Repeat3, 0), "log ring, 3 lines repeating: every entry answers its message, stack, type and seq");

            // the table follows the ring: after 2,000 distinct lines are replaced by the 3 repeating ones, nothing of them is held
            long reference3 = Retained(() => Reference(Repeat3));
            long cycled = Retained(() => { var r = new LogRing(Cap); Fill(r, Distinct, Cap); Fill(r, Repeat3, Cap, Cap); return r; });
            t.Info($"log ring after 2,000 distinct lines and 2,000 repeating ones: {cycled / 1024.0:F0} KiB ({cycled / (double)reference3:F3} of the unshared entries)");
            t.Check(reference3 > 1000000 && cycled <= 0.10 * reference3, $"log ring: a replaced line's strings leave with it ({cycled} of {reference3} B)");
            var rc = new LogRing(Cap);
            Fill(rc, Distinct, Cap);
            Fill(rc, Stacks3, Cap, Cap);
            t.Equal(0, Mismatches(rc, Stacks3, Cap), "log ring after a full turn: every entry answers its input");
            t.Equal(Cap + 3, Instances(rc), "log ring after a full turn: 2,000 messages and 3 stacks");

            // log.tail with stacks answers the input unchanged; the reply's hash without the times is printed (compared across builds)
            using (var s = Kit.NewServer(o => o.LogCapacity = Cap, start: false))
            {
                Fill(s.Log, Stacks3, Cap + 500);
                var r = Kit.Exec(s, "{\"cmd\":\"log.tail\",\"n\":1000,\"stack\":true}");
                var entries = r?["entries"] as JArray;
                int bad = 0;
                if (entries != null)
                    for (int k = 0; k < entries.Count; k++)
                    {
                        int i = Cap + 500 - entries.Count + k;
                        if ((string)entries[k]["message"] != Message(Stacks3.MessageKey(i)) || (string)entries[k]["stack"] != Stack(Stacks3.StackKey(i))
                            || (long)entries[k]["seq"] != i + 1) bad++;
                        ((JObject)entries[k]).Remove("time");
                    }
                t.Check(entries != null && entries.Count == 1000 && bad == 0, "log.tail {stack: true}: 1,000 entries answer their input (" + bad + " differ)");
                var reply = new JObject { ["entries"] = entries, ["last"] = r?["last"], ["gap"] = r?["gap"], ["capacity"] = r?["capacity"] };
                string text = reply.ToString(Newtonsoft.Json.Formatting.None);
                string hash;
                using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 16);
                t.Info($"log.tail {{n: 1000, stack: true}} reply without the times: {text.Length} characters, sha256 {hash}");
            }
        }
    }
}
