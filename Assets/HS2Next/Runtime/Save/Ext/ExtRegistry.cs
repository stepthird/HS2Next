// Registry of ext block handlers: one handler per namespace,
// compared ignoring case; reserved (hs2.*, hs2next.*, illusion.*) and malformed namespaces are
// rejected, except that Core may register hs2next.* and (2.3) hs2.* other than hs2.kkex through RegisterCore. A plugin gets a view that
// only accepts its own GUID and <guid>.* (ForOwner). Every call into a handler goes through the
// dispatcher's fault isolation; the registry counts faults and marks a handler faulted after 10. The view records its owner
// with each handler it registers; a plugin host can be told of each fault of those handlers (to count them for the
// plugin), and lists and removes them by that recorded owner when the plugin unloads (NamespacesOf, UnregisterOwner), so
// a plugin whose GUID is nested under another's (com.foo and com.foo.bar) keeps its own handlers.
using System;
using System.Collections.Generic;
using HS2Next.Api.Save;

namespace HS2Next.Save
{
    public sealed class ExtRegistry : IExtRegistry
    {
        /// <summary>Faults after which a handler is no longer called.</summary>
        public const int MaxFaults = 10;

        /// <summary>The application-wide registry (containers use it unless the load/save options name another).</summary>
        public static readonly ExtRegistry Default = new ExtRegistry();

        /// <summary>Log sink for handler faults, once per (namespace, hook); the scene runtime sets it to a Unity warning; null = findings only (Mono runs).</summary>
        public static Action<string> Log;

        sealed class Entry
        {
            public IExtBlockHandler Handler;
            /// <summary>The namespace as registered (the handler's spelling).</summary>
            public string Ns;
            /// <summary>The GUID of the owner view that registered it; null for Register / RegisterCore.</summary>
            public string Owner;
            /// <summary>Told of every fault (namespace, hook, exception); from the owner view; null = none.</summary>
            public Action<string, string, Exception> OnFault;
            public int Faults;
            public readonly HashSet<string> Logged = new HashSet<string>(StringComparer.Ordinal);
        }

        readonly SortedDictionary<string, Entry> byNs = new SortedDictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        public void Register(IExtBlockHandler handler) => Add(handler, false, null, null);

        /// <summary>Registration for Core features: also accepts <c>hs2next.*</c> and (2.3, the core node block <c>hs2.pose</c>,
        /// 7) <c>hs2.*</c>; never <c>hs2.kkex</c> (core data, never dispatched) or <c>illusion.*</c>.</summary>
        public void RegisterCore(IExtBlockHandler handler) => Add(handler, true, null, null);

        public bool Unregister(string ns) => ns != null && byNs.Remove(ns);

        /// <summary>A view for one plugin: only <paramref name="ownerGuid"/> and <c>&lt;ownerGuid&gt;.*</c> may be registered or unregistered.</summary>
        public IExtRegistry ForOwner(string ownerGuid) => new OwnerView(this, ownerGuid, null, null);

        /// <summary>
        /// As <see cref="ForOwner(string)"/>; <paramref name="onFault"/> is told of every fault of a handler registered
        /// through the view (namespace, hook, exception), after the registry counted it. A throw from it is ignored.
        /// </summary>
        public IExtRegistry ForOwner(string ownerGuid, Action<string, string, Exception> onFault) => new OwnerView(this, ownerGuid, onFault, null);

        /// <summary>
        /// As <see cref="ForOwner(string, Action{string, string, Exception})"/>; <paramref name="otherOwner"/> names, for a
        /// namespace, another installed plugin it belongs to (one whose GUID is nested under <paramref name="ownerGuid"/>),
        /// or null: the view refuses to register such a namespace (ArgumentException). Null = no such check.
        /// </summary>
        public IExtRegistry ForOwner(string ownerGuid, Action<string, string, Exception> onFault, Func<string, string> otherOwner) =>
            new OwnerView(this, ownerGuid, onFault, otherOwner);

        /// <summary>The namespaces registered through <paramref name="ownerGuid"/>'s view (owners compared ignoring case),
        /// in ordinal order of their spelling.</summary>
        public List<string> NamespacesOf(string ownerGuid)
        {
            var l = new List<string>();
            if (string.IsNullOrEmpty(ownerGuid)) return l;
            foreach (var e in byNs.Values)
                if (e.Owner != null && string.Equals(e.Owner, ownerGuid, StringComparison.OrdinalIgnoreCase)) l.Add(e.Ns);
            l.Sort(string.CompareOrdinal);
            return l;
        }

        /// <summary>Removes every handler registered through <paramref name="ownerGuid"/>'s view (a plugin's unload); returns how many.
        /// Blocks such a handler read stay in the loaded documents and are written back as they are.</summary>
        public int UnregisterOwner(string ownerGuid)
        {
            int n = 0;
            foreach (var ns in NamespacesOf(ownerGuid))
                if (byNs.Remove(ns)) n++;
            return n;
        }

        void Add(IExtBlockHandler handler, bool core, string owner, Action<string, string, Exception> onFault)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            string ns = handler.Namespace;
            if (!ExtNamespaces.IsValid(ns)) throw new ArgumentException("malformed ext namespace: \"" + ns + "\"");
            bool coreOk = core && (ns.StartsWith("hs2next.", StringComparison.OrdinalIgnoreCase)
                || ns.StartsWith("hs2.", StringComparison.OrdinalIgnoreCase) && !string.Equals(ns, ExtNamespaces.Kkex, StringComparison.OrdinalIgnoreCase));
            if (ExtNamespaces.IsReserved(ns) && !coreOk) throw new ArgumentException("reserved ext namespace: " + ns);
            if (owner != null && !ExtNamespaces.IsOwnedBy(ns, owner)) throw new ArgumentException("namespace " + ns + " does not belong to " + owner);
            if (byNs.ContainsKey(ns)) throw new ArgumentException("ext namespace already registered (ignoring case): " + ns);
            if ((handler.Scopes & (ExtScope.Chara | ExtScope.Coord | ExtScope.Scene | ExtScope.Node)) == 0)
                throw new ArgumentException("handler " + ns + " declares no scope");
            byNs[ns] = new Entry { Handler = handler, Ns = ns, Owner = owner, OnFault = onFault };
        }

        /// <summary>Removes the handler of <paramref name="ns"/> only when it was registered through <paramref name="owner"/>'s
        /// view (owners compared ignoring case).</summary>
        internal bool UnregisterOwned(string ns, string owner) =>
            ns != null && byNs.TryGetValue(ns, out var e) && string.Equals(e.Owner, owner, StringComparison.OrdinalIgnoreCase) && byNs.Remove(ns);

        /// <summary>The handler of a namespace (case-insensitive), or null.</summary>
        public IExtBlockHandler Get(string ns) => ns != null && byNs.TryGetValue(ns, out var e) ? e.Handler : null;

        /// <summary>The spelling a namespace was registered under (case-insensitive lookup), or null.</summary>
        internal string SpellingOf(string ns) => ns != null && byNs.TryGetValue(ns, out var e) ? e.Ns : null;

        /// <summary>Registered handlers in namespace ordinal order (exact spelling).</summary>
        public List<IExtBlockHandler> Handlers
        {
            get
            {
                var l = new List<IExtBlockHandler>();
                foreach (var kv in Registered()) l.Add(kv.Value);
                return l;
            }
        }

        /// <summary>The registered (namespace, handler) pairs in ordinal order of the namespace as registered. The dispatcher
        /// uses this spelling and never calls the handler's <c>Namespace</c> getter again.</summary>
        internal List<KeyValuePair<string, IExtBlockHandler>> Registered()
        {
            var l = new List<KeyValuePair<string, IExtBlockHandler>>(byNs.Count);
            foreach (var e in byNs.Values) l.Add(new KeyValuePair<string, IExtBlockHandler>(e.Ns, e.Handler));
            l.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            return l;
        }

        public bool IsFaulted(string ns) => byNs.TryGetValue(ns, out var e) && e.Faults >= MaxFaults;

        public int FaultCount(string ns) => byNs.TryGetValue(ns, out var e) ? e.Faults : 0;

        /// <summary>Counts a fault; logs once per (namespace, hook); returns true when the handler just became faulted.</summary>
        internal bool Fault(string ns, string hook, Exception ex)
        {
            if (!byNs.TryGetValue(ns, out var e)) return false;
            e.Faults++;
            if (e.Logged.Add(hook)) Log?.Invoke("ext handler " + ns + " threw in " + hook + ": " + ex);
            if (e.OnFault != null)
            {
                try { e.OnFault(ns, hook, ex); }
                catch (Exception) { }
            }
            return e.Faults == MaxFaults;
        }

        sealed class OwnerView : IExtRegistry
        {
            readonly ExtRegistry reg;
            readonly string owner;
            readonly Action<string, string, Exception> onFault;
            readonly Func<string, string> otherOwner;

            public OwnerView(ExtRegistry reg, string owner, Action<string, string, Exception> onFault, Func<string, string> otherOwner)
            {
                if (!ExtNamespaces.IsValid(owner)) throw new ArgumentException("malformed plugin GUID: " + owner);
                this.reg = reg;
                this.owner = owner;
                this.onFault = onFault;
                this.otherOwner = otherOwner;
            }

            public void Register(IExtBlockHandler handler)
            {
                string other = handler?.Namespace != null ? otherOwner?.Invoke(handler.Namespace) : null;
                if (other != null) throw new ArgumentException("namespace " + handler.Namespace + " belongs to the plugin " + other);
                reg.Add(handler, false, owner, onFault);
            }

            public bool Unregister(string ns) => ns != null && ExtNamespaces.IsOwnedBy(ns, owner) && reg.UnregisterOwned(ns, owner);
        }
    }
}
