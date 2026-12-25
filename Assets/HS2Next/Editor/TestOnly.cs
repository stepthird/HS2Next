// TestOnly: the -only filter of a test class, which also knows the ids it was asked about (review T113#13). A class keeps
// its filter in a TestOnly instead of a string[]: its gates ask Contains(id) as before, and every id a gate asked about is
// noted; at the end the class FAILs on Unknown, the ids -only named that no gate of the run asked about (before, a mistyped id
// ran nothing, wrote "0 PASS, 0 FAIL" and exited 0). The set enumerates like the array it replaces (LINQ's Any / Where / Count
// keep working); an id read only through such an enumeration is not noted, so a gate reads it with Contains.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public sealed class TestOnly : IReadOnlyCollection<string>
{
    readonly string[] asked;
    readonly HashSet<string> seen;

    TestOnly(string[] ids, StringComparer comparer)
    {
        asked = ids;
        seen = new HashSet<string>(comparer);
        Comparer = comparer;
    }

    /// <summary>The comparison of ids (ordinal unless the class compares otherwise).</summary>
    public StringComparer Comparer { get; }

    /// <summary>A filter of these ids, or null for null (no -only: every group runs), as the arrays it replaces.</summary>
    public static TestOnly Of(IEnumerable<string> ids, StringComparer comparer = null) =>
        ids == null ? null : new TestOnly(ids.ToArray(), comparer ?? StringComparer.Ordinal);

    /// <summary>True when -only names <paramref name="id"/>; notes that a gate asked about it.</summary>
    public bool Contains(string id)
    {
        if (id != null) seen.Add(id);
        return asked.Contains(id, Comparer);
    }

    /// <summary>Notes ids a run knows without asking about them (a group that runs only when named, a sub-id of a group).</summary>
    public void Offer(params string[] ids)
    {
        foreach (var id in ids) if (id != null) seen.Add(id);
    }

    public int Count => asked.Length;
    public int Length => asked.Length;
    public string this[int i] => asked[i];
    public IEnumerator<string> GetEnumerator() => ((IEnumerable<string>)asked).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => asked.GetEnumerator();
    public override string ToString() => string.Join(",", asked);

    /// <summary>The ids -only named that no gate asked about, in their -only order.</summary>
    public IReadOnlyList<string> Unknown => asked.Where(x => !seen.Contains(x)).Distinct(Comparer).ToList();

    /// <summary>The FAIL line's detail: the unknown ids and how many ids the gates asked about.</summary>
    public string UnknownText => $"-only names {string.Join(", ", Unknown)}, which no group of this run has ({seen.Count} ids asked about)";

    /// <summary>The check's name in the reports.</summary>
    public const string CheckName = "-only names only groups of this run";

    /// <summary>The filter on made-up ids: a gate that asks about every id leaves none unknown, an id no gate asks about is
    /// unknown, Offer counts as asking, and no filter (null) lets everything run.</summary>
    public static bool SelfTest()
    {
        var t = Of(new[] { "A1", "B2", "Z9" });
        bool gates = t.Contains("A1") && !t.Contains("A2") && t.Contains("B2");
        bool unknown = t.Unknown.SequenceEqual(new[] { "Z9" });
        t.Offer("Z9");
        return gates && unknown && t.Unknown.Count == 0 && Of(null) == null && t.Count == 3 && t.Any(x => x == "B2");
    }
}
