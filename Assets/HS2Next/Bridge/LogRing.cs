// Ring buffer behind `log.tail`: the Unity layer feeds it from
// Application.logMessageReceivedThreaded, so agents see errors without opening Player.log or the Editor log.
// Every entry gets a sequence number; `since` returns what came after a number a client saw before. Thread-safe.
// Equal message and stack strings are kept once (7.4a): Unity hands every line its own strings, and a full ring of a few
// repeating lines held about 16 MiB, one copy of a stack trace of several KiB per entry. Each kept text counts the entries
// that hold it and leaves the table with the last of them, so the table never holds more than the ring's entries.
using System;
using System.Collections.Generic;

namespace HS2Next.Bridge
{
    /// <summary>Unity's LogType values, by severity group.</summary>
    public enum LogEntryType { Log, Warning, Error, Exception, Assert }

    public sealed class LogEntry
    {
        public long Seq;
        public DateTime TimeUtc;
        public LogEntryType Type;
        public string Message;
        public string Stack;
    }

    public sealed class LogRing
    {
        /// <summary>Longest kept message and stack trace, characters (the rest is cut with "…").</summary>
        public const int MaxText = 8192;

        readonly object gate = new object();
        readonly LogEntry[] ring;
        readonly Dictionary<string, Shared> shared = new Dictionary<string, Shared>(StringComparer.Ordinal);
        long next = 1;
        int start, count;

        /// <summary>A text the ring keeps once, with the number of entries that hold it (message or stack).</summary>
        sealed class Shared
        {
            public string Text;
            public int Refs;
        }

        public LogRing(int capacity) { ring = new LogEntry[Math.Max(16, capacity)]; }

        public int Capacity => ring.Length;

        /// <summary>Sequence number of the newest entry (0 when empty).</summary>
        public long LastSeq { get { lock (gate) return next - 1; } }

        public void Add(LogEntryType type, string message, string stack = null)
        {
            var e = new LogEntry { TimeUtc = DateTime.UtcNow, Type = type };
            string m = Cut(message), st = string.IsNullOrEmpty(stack) ? null : Cut(stack);
            lock (gate)
            {
                e.Message = Hold(m);
                e.Stack = st == null ? null : Hold(st);
                e.Seq = next++;
                if (count < ring.Length) { ring[(start + count) % ring.Length] = e; count++; }
                else
                {
                    var old = ring[start];
                    Release(old.Message);
                    if (old.Stack != null) Release(old.Stack);
                    ring[start] = e;
                    start = (start + 1) % ring.Length;
                }
            }
        }

        static string Cut(string s) => s == null ? "" : s.Length <= MaxText ? s : s.Substring(0, MaxText) + "…";

        /// <summary>The kept instance of <paramref name="s"/> (the first one seen), counted once more. Under the gate.</summary>
        string Hold(string s)
        {
            if (shared.TryGetValue(s, out var h)) { h.Refs++; return h.Text; }
            shared.Add(s, new Shared { Text = s, Refs = 1 });
            return s;
        }

        /// <summary>One entry less holds <paramref name="s"/>; the last one takes it out of the table. Under the gate.</summary>
        void Release(string s)
        {
            if (shared.TryGetValue(s, out var h) && --h.Refs == 0) shared.Remove(s);
        }

        /// <summary>
        /// The newest <paramref name="n"/> entries with Seq &gt; <paramref name="since"/> whose severity is at least
        /// <paramref name="minLevel"/> (Log &lt; Warning &lt; Error; Exception and Assert count as Error), oldest first.
        /// <paramref name="gap"/>: entries after <paramref name="since"/> were already overwritten.
        /// </summary>
        public List<LogEntry> Tail(int n, LogEntryType minLevel, long since, out bool gap)
        {
            var result = new List<LogEntry>();
            lock (gate)
            {
                long oldest = count > 0 ? ring[start].Seq : next;
                gap = since >= 0 && since + 1 < oldest && next - 1 > since;
                for (int i = count - 1; i >= 0 && result.Count < n; i--)
                {
                    var e = ring[(start + i) % ring.Length];
                    if (e.Seq <= since) break;
                    if (Severity(e.Type) >= Severity(minLevel)) result.Add(e);
                }
            }
            result.Reverse();
            return result;
        }

        static int Severity(LogEntryType t) => t == LogEntryType.Log ? 0 : t == LogEntryType.Warning ? 1 : 2;
    }
}
