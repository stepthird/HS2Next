// The Unity realization of one scene session: a plain class that follows the
// session's events, records what is dirty, and does the work in its apply phase. It owns one root GameObject:
//
//   HS2Next Scene        runtime root (never in a map scene)
//     Nodes              parent of root holders; children hang under their parent's attach transform
//     Graveyard          inactive; deleted holders kept for undo
//     View               Package C's SceneViewCamera
//
//   Apply()      structural pass (bury removed holders, revive / build / reparent in model pre-order, evict), then
//                changed field paths → kind appliers, then transforms, then visibility, then the registered parts
//   LateApply()  world-scale enforcement of attached nodes, then the parts (camera follow, view)
//   Tick(dt)     with ManualStepping BeginFrame(dt); Apply; with ManualStepping every built character's
//                CharaMotion.Step(Clock.FrameDt) in pre-order, then every built item's motion (StepItems,
//                12); LateApply
//   RealizeAll() clears the realization and schedules every node (the Loaded handler)
//
// Scene clock and global pause (Phase 3.6): one SceneClock (Clock) is the time of every
// scene consumer. BeginFrame(rawDt) starts a clock frame (FrameDt = 0 while paused); the Apply that follows ticks the parts
// that implement ISceneTickPart once with FrameDt; scene characters read FrameDt through CharaMotion.DeltaSource, items
// and map scripts are stepped with it. SetPaused switches the pause (never Time.timeScale); Step(n, dt) runs n frames of
// dt while paused, synchronously, in the frame order (Apply, tick parts, characters, items, map scripts, LateApply). New
// and load reset the clock (running, time 0; the pause is not saved).
//
// Runtime overrides (Phase 6.2): Overrides is the scene's override layer (Runtime/Scene/Overrides),
// applied by OverrideApplication (Runtime/Scene/Runtime/Overrides): ApplyTransform shows a node's winning transform slots
// instead of the model's, the end of Apply (and of each step's tick) loads the animation rows slots asked for and re-binds
// FK bone slots, a character build re-applies its slots, and the layer drops every slot when the scene is cleared and a
// node's slots when it is forgotten. Without a slot every path is the one before.
//
// The motion pass (Phase 6.5): while a pass is set (IMotionPass, SetPass) it steps the characters, and the items it
// reads through, in the order it wants, on every path that steps characters (StepCharacters); StepItems then skips what it stepped. Without one
// every path is the one before. PostStage is what plugins run after all motion, before LateApply.
//
// Play mode and the player add SceneRuntimeDriver (Update, order -5000: BeginFrame, Apply), ItemMotionDriver (LateUpdate,
// order 1050: the items after CharaMotion 1000) and SceneRuntimeLateDriver (LateUpdate, order 1100) to the root; Editor
// batch tests call Apply / Tick by hand. The constructor registers the item motion handlers (ItemMotion.Register). Event
// handlers never call the bus.
using System;
using System.Collections.Generic;
using HS2Next.Save;
using HS2Next.Scenes.Overrides;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HS2Next.Scenes.Runtime
{
    public sealed class SceneRuntime : IDisposable
    {
        public const string RootName = "HS2Next Scene";

        readonly Dictionary<string, NodeRealization> reals = new Dictionary<string, NodeRealization>(StringComparer.Ordinal);
        readonly List<ISceneRuntimePart> parts = new List<ISceneRuntimePart>();
        readonly Dictionary<ISceneRuntimePart, Action> partDisposers = new Dictionary<ISceneRuntimePart, Action>();
        Dictionary<string, HashSet<string>> dirtyPaths = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        readonly HashSet<string> transformDirty = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> visibilityDirty = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> nameDirty = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> isolate;   // view.isolate: the isolated node ids (null = off); view only, never stored
        readonly HashSet<string> builtThisApply = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
        readonly List<CharaRealization> pendingBuilt = new List<CharaRealization>();
        // characters changed while paused whose physics settle once no drag is open (after 1.1.0)
        readonly List<CharaRealization> pendingSettle = new List<CharaRealization>();
        readonly HashSet<string> partFaults = new HashSet<string>(StringComparer.Ordinal);
        bool structureDirty, scaleListDirty, applying, disposed, hasDrivers;

        public SceneRuntime(SceneSession session, RuntimeServices services, Transform parent = null, bool? addDrivers = null)
        {
            Session = session ?? throw new ArgumentNullException(nameof(session));
            Services = services ?? throw new ArgumentNullException(nameof(services));
            Root = new GameObject(RootName);
            if (parent) Root.transform.SetParent(parent, false);
            NodesRoot = Child(Root.transform, "Nodes");
            GraveyardRoot = Child(Root.transform, "Graveyard");
            GraveyardRoot.gameObject.SetActive(false);
            ViewRoot = Child(Root.transform, "View");
            Graveyard = new Graveyard(GraveyardRoot);
            Scale = new ScaleEnforcer(this);
            Ops = new SceneOps(this);
            Capture = new SaveCapture(this);
            // the override layer follows the session before this runtime does: a clear drops every slot first
            OverrideApp = new OverrideApplication(this);
            Overrides = new OverrideLayer(OverrideApp);
            Overrides.Attach(session.Events);
            ItemMotion.Register();
            hasDrivers = addDrivers ?? Application.isPlaying;
            if (hasDrivers)
            {
                Root.AddComponent<SceneRuntimeDriver>().Runtime = this;
                Root.AddComponent<ItemMotionDriver>().Runtime = this;
                Root.AddComponent<SceneRuntimeLateDriver>().Runtime = this;
            }
            if (SceneEvents.Log == null) SceneEvents.Log = m => Debug.LogWarning(m);
            if (ExtRegistry.Log == null) ExtRegistry.Log = m => Debug.LogWarning(m);
            SceneShaderTime.Source = Clock;   // the latest runtime's clock drives the shader time (one app runtime)
            var ev = session.Events;
            ev.Changed += OnChanged;
            ev.Cleared += OnCleared;
            ev.Loaded += OnLoaded;
            ev.NodeForgotten += OnForgotten;
            ev.Saving += OnSaving;
            if (session.Model.Count > 0) RealizeAll();
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        public SceneSession Session { get; }
        public RuntimeServices Services { get; }
        public SceneRuntimeSettings Settings => Services.Settings;
        public SceneModel Model => Session.Model;
        public SceneFindings Findings => Session.Findings;

        /// <summary>The runtime root ("HS2Next Scene").</summary>
        public GameObject Root { get; }
        public Transform NodesRoot { get; }
        public Transform GraveyardRoot { get; }
        /// <summary>Parent of the view camera (Package C).</summary>
        public Transform ViewRoot { get; }
        public Graveyard Graveyard { get; }
        public ScaleEnforcer Scale { get; }
        /// <summary>Operations that need Unity around a bus operation.</summary>
        public SceneOps Ops { get; }
        /// <summary>Runtime-owned values written into the model before save, duplicate and delete.</summary>
        public SaveCapture Capture { get; }
        /// <summary>The runtime override layer: values laid over the model for display, never saved (Phase 6.2).</summary>
        public OverrideLayer Overrides { get; }
        /// <summary>The Unity application of <see cref="Overrides"/>.</summary>
        public OverrideApplication OverrideApp { get; }
        public bool IsDisposed => disposed;

        /// <summary>Raised once per character build or rebuild after its children were attached (the 5.1 plugin event).</summary>
        public event Action<CharaRealization> CharaBuilt;

        /// <summary>Counters of the last <see cref="Apply"/> (tests, diagnostics).</summary>
        public int LastBuilt { get; private set; }
        public int LastRevived { get; private set; }
        public int LastBuried { get; private set; }
        public int LastEvicted { get; private set; }

        // ------------------------------------------------------------ scene clock (Phase 3.6)

        /// <summary>The scene clock: every scene time consumer takes its delta from <see cref="SceneClock.FrameDt"/>.</summary>
        public SceneClock Clock { get; } = new SceneClock();
        bool tickPending, stepping;
        Func<float> frameDtSource;

        /// <summary>The delta source of the scene's characters (CharaMotion.DeltaSource): the clock's FrameDt.</summary>
        public Func<float> FrameDtSource => frameDtSource ??= () => Clock.FrameDt;
        /// <summary>The global pause (not saved; new / load reset it).</summary>
        public bool Paused => Clock.Paused;
        /// <summary>True while <see cref="Step"/> runs its frames.</summary>
        public bool Stepping => stepping;
        /// <summary>Steps run since the clock was last reset (scene.pause / scene.step replies).</summary>
        public long StepsTaken => Clock.Steps;
        /// <summary>The dt the map scripts take in LateApply: the clock's FrameDt, 0 inside a step (the step steps them).</summary>
        public float LateScriptDt => stepping ? 0f : Clock.FrameDt;
        /// <summary>The longest step call: n ≤ 10,000 (as chara.motion step).</summary>
        public const int MaxSteps = 10000;

        /// <summary>Raised after the global pause changed (the new value).</summary>
        public event Action<bool> PausedChanged;
        /// <summary>Raised after a <see cref="Step"/> call (n, dt).</summary>
        public event Action<int, float> Stepped;

        /// <summary>
        /// Begins a clock frame (once per player frame, before its Apply: the play-mode driver; Tick with ManualStepping): the
        /// clock's FrameDt becomes <paramref name="rawDt"/> (0 while paused) and the next Apply ticks the tick parts once.
        /// </summary>
        public void BeginFrame(float rawDt)
        {
            if (disposed) return;
            Clock.BeginFrame(rawDt);
            tickPending = true;
        }

        /// <summary>Switches the global pause (Time.timeScale is never touched). False when nothing changed.</summary>
        public bool SetPaused(bool paused)
        {
            if (disposed || Clock.Paused == paused) return false;
            Clock.Paused = paused;
            for (int i = 0; i < parts.Count; i++)
                if (parts[i] is IScenePauseListener l)
                {
                    var p = parts[i];
                    try { l.PausedChanged(paused); }
                    catch (Exception e)
                    {
                        if (partFaults.Add(p.GetType().Name + ".PausedChanged|" + e.GetType().Name))
                            Debug.LogWarning("scene runtime: part " + p.GetType().Name + ".PausedChanged threw: " + e);
                    }
                }
            RaisePausedChanged(paused);
            return true;
        }

        void RaisePausedChanged(bool paused)
        {
            var h = PausedChanged;
            if (h == null) return;
            foreach (Action<bool> d in h.GetInvocationList())
            {
                try { d(paused); }
                catch (Exception e) { Debug.LogWarning("scene runtime: PausedChanged handler threw: " + e); }
            }
        }

        /// <summary>
        /// Runs <paramref name="n"/> frames of <paramref name="dt"/> while paused, synchronously, in the frame order: Apply, the
        /// tick parts, every built character (all with ManualStepping, else those with AutoStep) in pre-order, the items, the
        /// map scripts (not with ManualStepping, as a Tick), LateApply. Refused (false) while running, for n outside
        /// 1…<see cref="MaxSteps"/> or dt outside (0, 1].
        /// </summary>
        public bool Step(int n, float dt)
        {
            if (disposed || !Clock.Paused || stepping || n < 1 || n > MaxSteps || !(dt > 0f) || dt > 1f) return false;
            stepping = true;
            try { Clock.Step(n, dt, StepOnce); }
            finally { stepping = false; }
            var h = Stepped;
            if (h != null)
                foreach (Action<int, float> d in h.GetInvocationList())
                {
                    try { d(n, dt); }
                    catch (Exception e) { Debug.LogWarning("scene runtime: Stepped handler threw: " + e); }
                }
            return true;
        }

        void StepOnce(float dt)
        {
            Apply();
            QuietTick = true;
            try { TickParts(dt); }
            finally { QuietTick = false; }
            OverrideApp.AfterApply();   // the animation rows a tick part's slots asked for load before the step's motion
            bool manual = Settings.ManualStepping;
            StepCharacters(dt, manual);
            StepItems(dt);
            RunPost(dt);
            if (!manual) GetPart<MapRealization>()?.StepScripts(dt);
            LateApply();
        }

        void TickParts(float dt)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (!(parts[i] is ISceneTickPart t)) continue;
                var p = parts[i];
                try { t.Tick(dt); }
                catch (Exception e)
                {
                    if (partFaults.Add(p.GetType().Name + ".Tick|" + e.GetType().Name))
                        Debug.LogWarning("scene runtime: part " + p.GetType().Name + ".Tick threw: " + e);
                }
            }
        }

        /// <summary>New / load: the clock back to running at time 0 (the pause is runtime state, R20).</summary>
        void ResetClock()
        {
            bool was = Clock.Paused;
            if (was) SetPaused(false);
            Clock.Reset();
            tickPending = false;
        }

        // ------------------------------------------------------------ parts

        public IReadOnlyList<ISceneRuntimePart> Parts => parts;

        /// <summary>
        /// Registers a part (called after the node work in Apply / LateApply, in registration order). <paramref name="onDispose"/>
        /// (or the part's own <see cref="IDisposable.Dispose"/>) runs when the runtime is disposed, after every part's Clear, in
        /// reverse registration order: for objects or global state a part owns outside the runtime root.
        /// </summary>
        public void AddPart(ISceneRuntimePart p, Action onDispose = null)
        {
            if (p == null || parts.Contains(p)) return;
            parts.Add(p);
            if (onDispose != null) partDisposers[p] = onDispose;
            p.Attach(this);
        }

        /// <summary>Unregisters a part; the caller owns it afterwards (nothing is cleared or disposed).</summary>
        public bool RemovePart(ISceneRuntimePart p)
        {
            partDisposers.Remove(p);
            return parts.Remove(p);
        }

        /// <summary>
        /// Adds the scene-wide parts of 2.2 in their required order: MapRealization, SceneViewCamera,
        /// SceneCharaLight (the light follows the view camera, so it comes after it). The camera and the light are disposed
        /// with the runtime (the light also when it sits under an adopted app camera). Returns this runtime.
        /// </summary>
        public SceneRuntime AddStandardParts()
        {
            if (GetPart<MapRealization>() == null) AddPart(new MapRealization());
            if (GetPart<SceneViewCamera>() == null)
            {
                var cam = new SceneViewCamera();
                AddPart(cam, cam.Destroy);
            }
            if (GetPart<SceneCharaLight>() == null)
            {
                var light = new SceneCharaLight();
                AddPart(light, light.Destroy);
            }
            // Phase 3.3 parts, one line each, in this order:
            if (GetPart<StudioLights>() == null) { var sl = new StudioLights(); AddPart(sl, sl.Destroy); }
            if (GetPart<SceneEffects>() == null) { var fx = new SceneEffects(); AddPart(fx, fx.Dispose); }
            if (GetPart<SceneSky>() == null) { var sky = new SceneSky(); AddPart(sky, sky.Dispose); }   // with AmbientProbe (package S)
            if (GetPart<SceneSound>() == null) AddPart(new SceneSound());
            // Phase 3.6 tick parts, one line each: K's freeze of the Unity-time consumers;
            // package R adds its RoutePlayback line right below (shared-file rule)
            if (GetPart<SceneTimeFreeze>() == null) AddPart(new SceneTimeFreeze());
            if (GetPart<RoutePlayback>() == null) { var rp = new RoutePlayback(); AddPart(rp, rp.Dispose); }   // Phase 3.6 package R: route playback
            if (GetPart<RuntimeUpkeep>() == null) AddPart(new RuntimeUpkeep());   // the settle stamp, the catalog's eviction and UnloadUnusedAssets, frame times (Phase 5.2)
            if (GetPart<SceneImages>() == null) { var im = new SceneImages(); AddPart(im, im.Dispose); }   // Phase 3.6 package C (after SceneViewCamera)
            if (GetPart<TimelinePlayback>() == null) { var tp = new TimelinePlayback(); AddPart(tp, tp.Dispose); }   // Phase 6.2 package P: Timeline playback (after the standard parts)
            if (GetPart<ScriptPlayback>() == null) { var sp = new ScriptPlayback(); AddPart(sp, sp.Dispose); }   // Phase 6.9: scene scripts (a play's state, the pause after a recorded pass)
            if (GetPart<ScriptedMoves>() == null) AddPart(new ScriptedMoves());   // Phase 6.9: the moves of obj.moveTo
            if (GetPart<ScriptedFollow>() == null) AddPart(new ScriptedFollow());   // Phase 6.9: the camera follow
            if (GetPart<ScriptedDof>() == null) AddPart(new ScriptedDof());   // Phase 6.9: the depth of field of the dof command
            if (GetPart<WetPart>() == null) { var wp = new WetPart(); AddPart(wp, wp.Dispose); }   // Phase 6.6: stains, drops and puddles
            if (GetPart<RagdollPart>() == null) { var rg = new RagdollPart(); AddPart(rg, rg.Dispose); }   // Phase 6.7: the physics world of the bodies
            if (GetPart<ClothPart>() == null) { var cl = new ClothPart(); AddPart(cl, cl.Dispose); }   // Phase 7.1: cloth and hair physics (nothing without a cloth block)
            if (GetPart<ConstraintPart>() == null) AddPart(new ConstraintPart());   // Phase 6.5 package E: the constraints (last: its Apply sees what every other part did)
            return this;
        }

        /// <summary>
        /// The runtime an application uses: <see cref="AddStandardParts"/> added, drivers in play mode and the player, and the
        /// HS2 card importer registered (cards added to the scene are imported at once).
        /// <paramref name="importer"/> is the registration's handle: its owner disposes it with the runtime (AppCore.Dispose).
        /// AppCore's start and its test host both build their runtime here.
        /// </summary>
        public static SceneRuntime CreateDefault(SceneSession session, RuntimeServices services, out IDisposable importer, Transform parent = null, bool? addDrivers = null)
        {
            importer = ImportSetup.Register(services);
            return new SceneRuntime(session, services, parent, addDrivers).AddStandardParts();
        }

        public T GetPart<T>() where T : class, ISceneRuntimePart
        {
            foreach (var p in parts) if (p is T t) return t;
            return null;
        }

        void ForParts(Action<ISceneRuntimePart> a, string what)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                try { a(p); }
                catch (Exception e)
                {
                    if (partFaults.Add(p.GetType().Name + "." + what + "|" + e.GetType().Name))
                        Debug.LogWarning("scene runtime: part " + p.GetType().Name + "." + what + " threw: " + e);
                }
            }
        }

        // ------------------------------------------------------------ lookup

        /// <summary>The realization of a node (in the model or buried in the graveyard), or null.</summary>
        public NodeRealization Find(string id) => id != null && reals.TryGetValue(id, out var r) ? r : null;
        public CharaRealization FindChara(string id) => Find(id) as CharaRealization;
        public ItemRealization FindItem(string id) => Find(id) as ItemRealization;
        public IEnumerable<NodeRealization> Realizations => reals.Values;
        public int RealizationCount => reals.Count;

        /// <summary>The holder transform of a realized node, or null.</summary>
        public Transform HolderOf(string id) => Find(id)?.Holder;

        // ------------------------------------------------------------ view isolate

        /// <summary>True while view.isolate is on.</summary>
        public bool Isolating => isolate != null;

        /// <summary>view.isolate: only the given nodes and what lies under them are drawn (the own renderers of the other
        /// characters and items get forceRenderingOff through the node visibility writer); null or empty ends it. View
        /// state, not stored; written at once. Only the flag is rewritten (no particle or CharacterVisible change).</summary>
        public void SetIsolate(IEnumerable<string> keep)
        {
            isolate = keep == null ? null : new HashSet<string>(keep, StringComparer.Ordinal);
            if (isolate != null && isolate.Count == 0) isolate = null;
            foreach (var n in Model.PreOrder())
                if (reals.TryGetValue(n.Id, out var r) && r.HasHolder && r.Node == n && (r.Kind == NodeKind.Chara || r.Kind == NodeKind.Item))
                    VisibilityApplier.SetOwn(r.Holder, r.ShownInView(n.EffectiveVisible));
        }

        /// <summary>True when isolate is off or the node or one of its ancestors is isolated (null node: true).</summary>
        public bool IsolateShows(TreeNode n)
        {
            if (isolate == null || n == null) return true;
            for (var p = n; p != null; p = p.Parent) if (isolate.Contains(p.Id)) return true;
            return false;
        }

        /// <summary>The own renderers that isolate keeps from drawing (visible characters and items outside the isolated
        /// subtrees).</summary>
        public int IsolateHiddenCount()
        {
            if (isolate == null) return 0;
            int count = 0;
            foreach (var n in Model.PreOrder())
            {
                if (!n.EffectiveVisible || IsolateShows(n)) continue;
                if (!reals.TryGetValue(n.Id, out var r) || !r.HasHolder || r.Node != n || (r.Kind != NodeKind.Chara && r.Kind != NodeKind.Item)) continue;
                foreach (var rd in VisibilityApplier.OwnRenderers(r.Holder)) if (rd && rd.forceRenderingOff) count++;
            }
            return count;
        }

        /// <summary>Built characters of the model in pre-order.</summary>
        public IEnumerable<CharaRealization> Charas()
        {
            foreach (var n in Model.PreOrder())
                if (reals.TryGetValue(n.Id, out var r) && r is CharaRealization c) yield return c;
        }

        /// <summary>Built items of the model in pre-order (outside the graveyard).</summary>
        public IEnumerable<ItemRealization> Items()
        {
            foreach (var n in Model.PreOrder())
                if (reals.TryGetValue(n.Id, out var r) && r is ItemRealization it && it.Node == n && it.State == RealizationState.Built && !it.InGraveyard) yield return it;
        }

        /// <summary>True when the realization's node is the node of that id in the model.</summary>
        public bool IsInModel(NodeRealization r) => r != null && r.Node != null && r.Node.InModel && Model.Find(r.NodeId) == r.Node;

        /// <summary>
        /// The transform a child of <paramref name="parentId"/> at <paramref name="point"/> hangs under (null parent = the
        /// Nodes root); the fallbacks apply. Used by MoveKeepWorld.
        /// </summary>
        public Transform AttachTransformFor(string parentId, string point)
        {
            if (parentId == null) return NodesRoot;
            var pr = Find(parentId);
            if (pr == null || !pr.HasHolder) return NodesRoot;
            return pr.ChildAttach(point, out _) ?? pr.Holder;
        }

        // ------------------------------------------------------------ findings

        public void Report(FindingSeverity s, string code, string nodeId, string message) => Findings.Add(s, code, nodeId, message);

        /// <summary>Reports (code, node) once until the realization is cleared.</summary>
        public void ReportOnce(FindingSeverity s, string code, string nodeId, string message)
        {
            if (reported.Add(code + "|" + nodeId)) Findings.Add(s, code, nodeId, message);
        }

        /// <summary>Reports (code, node, key) once until the realization is cleared: one finding per value.</summary>
        public void ReportOnce(FindingSeverity s, string code, string nodeId, string key, string message)
        {
            if (reported.Add(code + "|" + nodeId + "|" + key)) Findings.Add(s, code, nodeId, message);
        }

        // ------------------------------------------------------------ events

        void OnChanged(SceneChangeBatch b)
        {
            if (disposed) return;
            ForParts(p => p.OnChanged(b), "OnChanged");
            bool capture = b.Origin == ChangeOrigin.Capture;
            foreach (var c in b.Changes)
            {
                switch (c.Kind)
                {
                    case SceneChangeKind.NodeAdded:
                    case SceneChangeKind.NodeRemoved:
                        structureDirty = true;
                        break;
                    case SceneChangeKind.NodeMoved:
                        structureDirty = true;
                        transformDirty.Add(c.NodeId);
                        visibilityDirty.Add(c.NodeId);
                        break;
                    case SceneChangeKind.NodeChanged:
                        if (capture || c.Path == null) break;   // captured values come from Unity: nothing to apply back
                        NodeChanged(c.NodeId, c.Path);
                        break;
                    case SceneChangeKind.AppearanceChanged:
                        if (capture) break;   // representation change only (import cache)
                        Dirty(c.NodeId, "appearance");
                        break;
                }
            }
            Overrides.NotifyModelChanged(b);   // the owners of the channels this batch touched (the Timeline's suspension)
        }

        void NodeChanged(string id, string path)
        {
            if (FieldPath.Overlaps(path, "transform"))
            {
                transformDirty.Add(id);
                if (FieldPath.Overlaps(path, "transform.inheritScale")) scaleListDirty = true;
            }
            if (FieldPath.Overlaps(path, "visible")) visibilityDirty.Add(id);
            if (FieldPath.Overlaps(path, "name")) nameDirty.Add(id);
            if (FieldPath.IsPrefixOf("ui", path) || FieldPath.IsPrefixOf("transform", path) || FieldPath.IsPrefixOf("visible", path) || FieldPath.IsPrefixOf("name", path)) return;
            Dirty(id, path);
        }

        void Dirty(string id, string path)
        {
            if (!dirtyPaths.TryGetValue(id, out var set)) dirtyPaths[id] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(path);
        }

        void OnCleared()
        {
            if (disposed) return;
            ResetClock();
            ClearRealization();
            Services.Cards.Clear();
        }

        void OnLoaded(SceneLoadedArgs a)
        {
            if (disposed) return;
            ResetClock();
            RealizeAll();
        }

        void OnForgotten(string id)
        {
            if (disposed) return;
            Services.Cards.Unreference(id);
            if (!reals.TryGetValue(id, out var r) || IsInModel(r)) return;
            var e = Graveyard.TakeTop(r);
            if (e != null) { DestroyEntry(e); return; }
            DestroyHolderTree(r);
            reals.Remove(id);
        }

        void OnSaving()
        {
            if (disposed) return;
            try
            {
                Apply();
                Capture.CaptureAll();
            }
            catch (Exception e) { Debug.LogWarning("scene runtime: capture before save failed: " + e); }
        }

        // ------------------------------------------------------------ realize all / clear

        /// <summary>Clears the previous realization and schedules every node and the scene parts.</summary>
        public void RealizeAll()
        {
            ClearRealization();
            structureDirty = true;
            scaleListDirty = true;
            ForParts(p => p.OnLoadedRealized(), "OnLoadedRealized");
        }

        void ClearRealization()
        {
            foreach (var r in reals.Values)
                try { r.ReleaseContent(); } catch (Exception e) { Debug.LogWarning("scene runtime: release failed: " + e.Message); }
            for (int i = NodesRoot.childCount - 1; i >= 0; i--) UnityObjects.Destroy(NodesRoot.GetChild(i).gameObject);
            for (int i = GraveyardRoot.childCount - 1; i >= 0; i--) UnityObjects.Destroy(GraveyardRoot.GetChild(i).gameObject);
            // holders parked at the runtime root by an interrupted rebuild
            for (int i = Root.transform.childCount - 1; i >= 0; i--)
            {
                var c = Root.transform.GetChild(i);
                if (c.GetComponent<SceneNodeHolder>() != null) UnityObjects.Destroy(c.gameObject);
            }
            reals.Clear();
            dirtyPaths.Clear();
            transformDirty.Clear();
            visibilityDirty.Clear();
            nameDirty.Clear();
            pendingBuilt.Clear();
            pendingSettle.Clear();
            OverrideApp.Clear();
            reported.Clear();
            Graveyard.Clear();
            Scale.Clear();
            structureDirty = false;
            ForParts(p => p.Clear(), "Clear");
        }

        // ------------------------------------------------------------ apply

        /// <summary>Processes pending work. Cheap when nothing is dirty.</summary>
        public void Apply()
        {
            if (disposed || applying) return;
            applying = true;
            try
            {
                builtThisApply.Clear();
                LastBuilt = LastRevived = LastBuried = LastEvicted = 0;
                if (structureDirty) Reconcile();
                if (dirtyPaths.Count > 0) ApplyDirtyPaths();
                CharaEditFlush.Run(this);   // Phase 4.0 package C: the Maker edit flush, model pre-order
                if (transformDirty.Count > 0) ApplyTransforms();
                if (visibilityDirty.Count > 0) ApplyVisibilityDirty();
                if (nameDirty.Count > 0) ApplyNames();
                if (scaleListDirty)
                {
                    scaleListDirty = false;
                    Scale.Rebuild(Model.PreOrder(), reals);
                }
                RaiseCharaBuilt();
                OverrideApp.Revived();   // channels changed or released while their node was buried show at the revive
                if (pendingSettle.Count > 0) RequestSettles();
            }
            finally { applying = false; }
            ForParts(p => p.Apply(), "Apply");
            // the frame's tick (once per clock frame; a step ticks its parts itself)
            if (tickPending && !stepping)
            {
                tickPending = false;
                TickParts(Clock.FrameDt);
            }
            if (!stepping) OverrideApp.AfterApply();   // animation rows asked for by slots, FK bone slots re-bound (a step does it after its tick)
        }

        /// <summary><see cref="Apply"/> for callers that read realized state right after a command (bridge handlers).</summary>
        public void ApplyNow() => Apply();

        /// <summary>World-scale enforcement, then the parts.</summary>
        public void LateApply()
        {
            if (disposed) return;
            Scale.Enforce();
            ForParts(p => p.LateApply(), "LateApply");
        }

        /// <summary>
        /// Batch helper: with ManualStepping begin a clock frame of <paramref name="dt"/> (<see cref="BeginFrame"/>); Apply (the
        /// tick parts with the clock's FrameDt); with ManualStepping step every built character by FrameDt in pre-order, then
        /// every built item (<see cref="StepItems"/>); LateApply. Not paused, FrameDt = dt (the 2.2 behaviour); paused, the
        /// stages run with dt 0 (edits applied, nothing advances).
        /// </summary>
        public void Tick(float dt)
        {
            bool manual = Settings.ManualStepping;
            if (manual) BeginFrame(dt);
            Apply();
            if (manual)
            {
                float fdt = Clock.FrameDt;
                StepCharacters(fdt, true);
                StepItems(fdt);
                RunPost(fdt);
            }
            LateApply();
        }

        /// <summary>
        /// Steps the motion (animation, item FK, dynamic bones) of every built item outside the graveyard in model pre-order (a
        /// parent item before its children), after the characters. Called by ItemMotionDriver,
        /// by <see cref="Tick"/> with ManualStepping and by test hosts' frames. Items without motion are skipped.
        /// </summary>
        public void StepItems(float dt)
        {
            if (disposed) return;
            var pre = Model.PreOrder();
            for (int k = 0; k < pre.Count; k++)
            {
                var n = pre[k];
                if (!reals.TryGetValue(n.Id, out var r) || !(r is ItemRealization it) || it.Node != n) continue;
                if (it.State != RealizationState.Built || !(it.Motion is ItemMotion m) || it.InGraveyard) continue;
                if (Pass != null && m.LastPass == PassStamp) continue;   // the pass stepped it in this frame
                try { m.Step(dt); }
                catch (Exception e)
                {
                    if (partFaults.Add("item.step|" + n.Id + "|" + e.GetType().Name))
                        Debug.LogWarning("scene runtime: stepping item " + n.Id + " threw: " + e);
                }
            }
        }

        // ------------------------------------------------------------ the motion pass (Phase 6.5)

        /// <summary>The pass that steps the characters while one is active; null otherwise, and then every character steps itself.</summary>
        public IMotionPass Pass { get; private set; }
        /// <summary>The number of the last walk of the pass (an item the walk stepped carries it).</summary>
        public long PassStamp { get; private set; }
        /// <summary>What each walk took beside the steps of its characters and items, in microseconds: the pass's own cost, the units between the steps included. Null before a first walk.</summary>
        public TimelinePerfWindow PassWalk { get; private set; }
        long stepTicks;

        /// <summary>
        /// Installs a pass, or takes it away with null: every built character is Scheduled or steps itself again from the next LateUpdate,
        /// and <see cref="MotionPassDriver"/> exists exactly while a pass does, on a runtime with drivers.
        /// </summary>
        public void SetPass(IMotionPass pass)
        {
            if (disposed) return;
            bool on = pass != null;
            bool had = Pass != null;
            Pass = pass;
            if (on == had) return;
            foreach (var r in reals.Values)
                if (r is CharaRealization c && c.Motion) c.Motion.Scheduled = on;
            if (!hasDrivers) return;
            if (on) Root.AddComponent<MotionPassDriver>().Runtime = this;
            else
            {
                var d = Root.GetComponent<MotionPassDriver>();
                if (d) Object.DestroyImmediate(d);
            }
        }

        /// <summary>One walk of the active pass; a throw is logged once and never stops the frame.</summary>
        public void RunPass(float? dt, bool all)
        {
            var p = Pass;
            if (p == null) return;
            PassStamp++;
            stepTicks = 0;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try { p.Run(dt, all); }
            catch (Exception e)
            {
                if (partFaults.Add("pass|" + e.GetType().Name))
                    Debug.LogWarning("scene runtime: the motion pass threw: " + e);
            }
            long ticks = System.Diagnostics.Stopwatch.GetTimestamp() - t0 - stepTicks;
            (PassWalk ??= new TimelinePerfWindow()).Add(ticks * 1e6 / System.Diagnostics.Stopwatch.Frequency);
        }

        /// <summary>
        /// One character's step inside a pass, under the guards of every other path that steps it: built, with a motion, out of the
        /// graveyard, active (a direct step would reach what LateUpdate never does), and with <paramref name="all"/> false AutoStep on.
        /// False when it did not step.
        /// </summary>
        public bool StepInPass(CharaRealization c, float? dt, bool all)
        {
            if (c == null || c.State != RealizationState.Built || !c.Motion || c.InGraveyard || !c.Motion.isActiveAndEnabled) return false;
            if (!all && !c.Motion.AutoStep) return false;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (dt.HasValue) c.Motion.Step(dt.Value); else c.Motion.StepAuto();
            stepTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            return true;
        }

        /// <summary>
        /// One item's step inside a pass, with the guards of <see cref="StepItems"/>; <see cref="StepItems"/> then skips it. <paramref name="dt"/> null: the clock's
        /// FrameDt, what the item takes in a real frame. False when it has no motion to step.
        /// </summary>
        public bool StepItemInPass(ItemRealization it, float? dt)
        {
            if (it == null || it.State != RealizationState.Built || !(it.Motion is ItemMotion m) || it.InGraveyard) return false;
            m.LastPass = PassStamp;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            m.Step(dt ?? Clock.FrameDt);
            stepTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            return true;
        }

        /// <summary>
        /// True while the evaluator of a pass writes a slot: a transform it applies asks no settle, since a character whose time stands would run a settle in
        /// every frame behind a moving source. The evaluator asks for one when the motion ends.
        /// </summary>
        internal bool QuietTransforms;

        /// <summary>
        /// True while a scene step (<see cref="Step"/>) runs its tick parts (Timeline, obj.moveTo): the slots they write ask no
        /// settle, since the step gives the characters time and their physics follow as when running.
        /// </summary>
        internal bool QuietTick;

        /// <summary>A node's content was built or rebuilt, or a flush re-resolved a character's parts: what names its bones looks again in this Apply.</summary>
        public event Action<NodeRealization> ContentChanged;

        void RaiseContentChanged(NodeRealization r)
        {
            var h = ContentChanged;
            if (h == null) return;
            foreach (Action<NodeRealization> d in h.GetInvocationList())
            {
                try { d(r); }
                catch (Exception e) { Debug.LogWarning("scene runtime: ContentChanged handler threw: " + e); }
            }
        }

        /// <summary>A flush re-resolved a character's parts (its parts' bones may be others now).</summary>
        internal void NoteReresolved(CharaRealization c)
        {
            OverrideApp.Reresolved();
            RaiseContentChanged(c);
        }

        // ------------------------------------------------------------ the scene post stage (Phase 6.5)

        Action<float> postStage;

        /// <summary>
        /// What runs once per frame and per step after every character and item moved, before LateApply; null when nothing wants it. <see cref="ScenePostDriver"/>
        /// exists exactly while this is set, on a runtime with drivers.
        /// </summary>
        public Action<float> PostStage
        {
            get => postStage;
            set
            {
                if (disposed) { postStage = null; return; }
                bool had = postStage != null;
                postStage = value;
                bool on = postStage != null;
                if (on == had || !hasDrivers) return;
                if (on) Root.AddComponent<ScenePostDriver>().Runtime = this;
                else
                {
                    var d = Root.GetComponent<ScenePostDriver>();
                    if (d) Object.DestroyImmediate(d);
                }
            }
        }

        /// <summary>Runs the post stage of a frame or of a step; a null check when nothing wants it.</summary>
        public void RunPost(float dt) => postStage?.Invoke(dt);

        /// <summary>
        /// The characters' part of a frame or of a step: the pass while one is active, else every built character in pre-order.
        /// <paramref name="dt"/> null: each character's own delta. <paramref name="all"/> false: only those with AutoStep.
        /// </summary>
        public void StepCharacters(float? dt, bool all)
        {
            if (Pass != null) { RunPass(dt, all); return; }
            foreach (var c in Charas())
                if (c.State == RealizationState.Built && c.Motion && !c.InGraveyard && (all || c.Motion.AutoStep))
                {
                    if (dt.HasValue) c.Motion.Step(dt.Value); else c.Motion.StepAuto();
                }
        }

        /// <summary>Switches manual stepping for every built character (CharaMotion.AutoStep = !manual).</summary>
        public void SetManualStepping(bool manual)
        {
            Settings.ManualStepping = manual;
            foreach (var r in reals.Values)
                if (r is CharaRealization c && c.Motion) c.Motion.AutoStep = !manual;
        }

        /// <summary>Writes the runtime-owned values of every character and item into the model.</summary>
        public void CaptureNow()
        {
            Apply();
            Capture.CaptureAll();
        }

        // ------------------------------------------------------------ structural pass

        void Reconcile()
        {
            structureDirty = false;
            scaleListDirty = true;
            var model = Model;

            // 1. holders of nodes that left the model go to the graveyard (top-most of each removed subtree)
            List<NodeRealization> removed = null;
            foreach (var r in reals.Values) if (!IsInModel(r)) (removed ??= new List<NodeRealization>()).Add(r);
            if (removed != null)
            {
                var removedSet = new HashSet<NodeRealization>(removed);
                foreach (var r in removed)
                {
                    if (!r.HasHolder) { reals.Remove(r.NodeId); continue; }
                    if (r.InGraveyard) continue;
                    bool top = true;
                    for (var p = r.Holder.parent; p && p != NodesRoot && p != Root.transform; p = p.parent)
                    {
                        var h = p.GetComponent<SceneNodeHolder>();
                        if (h != null && h.NodeId != null && reals.TryGetValue(h.NodeId, out var pr) && pr.Holder == p && removedSet.Contains(pr)) { top = false; break; }
                    }
                    if (!top) continue;
                    Graveyard.Bury(r, reals);
                    LastBuried++;
                }
            }

            // 2. model pre-order: build new nodes, revive buried ones, move holders whose attach transform changed
            var notBuilt = new HashSet<string>(StringComparer.Ordinal);
            foreach (var n in model.PreOrder())
            {
                string id = n.Id;
                reals.TryGetValue(id, out var r);
                bool skip = n.Kind == NodeKind.Opaque || (n.Parent != null && notBuilt.Contains(n.Parent.Id));
                if (skip)
                {
                    notBuilt.Add(id);
                    if (r != null && (!(r is NotBuiltRealization) || r.Node != n)) { DestroyRealization(r); r = null; }
                    if (r == null) reals[id] = new NotBuiltRealization(this, n);
                    if (n.Kind == NodeKind.Opaque && (n.Parent == null || !notBuilt.Contains(n.Parent.Id)))
                        ReportOnce(FindingSeverity.Info, "scene.unknownKindSubtree", id, "node kind \"" + n.Doc.Kind + "\" is not known: it and its subtree are not built");
                    continue;
                }
                if (r != null && (r.Node != n || r is NotBuiltRealization || !r.HasHolder)) { DestroyRealization(r); r = null; }
                if (r == null) { BuildNode(n); continue; }
                bool buried = r.InGraveyard;
                if (buried)
                {
                    BeforeRevive(r);
                    Graveyard.TakeTop(r);
                    RequeueDeferred(r);
                }
                var expected = AttachParentFor(n);
                if (r.Holder.parent != expected)
                {
                    r.Holder.SetParent(expected, false);
                    transformDirty.Add(id);
                    visibilityDirty.Add(id);
                    r.OnReparented();
                }
                if (buried)
                {
                    AfterRevive(r);
                    transformDirty.Add(id);
                    visibilityDirty.Add(id);
                    LastRevived++;
                }
            }

            // 3. graveyard limits
            foreach (var e in Graveyard.TakeOverLimit(Settings.GraveyardMaxCharas, Settings.GraveyardMaxNodes))
            {
                DestroyEntry(e);
                LastEvicted++;
            }
        }

        /// <summary>
        /// A buried subtree is about to be re-activated (undo of delete, redo of add): its characters' dynamic-bone chain bones get
        /// their rest pose back first (DynamicBoneChain.ResetBeforeUpdate), because re-activating the holder re-enables the Animator,
        /// which binds the current local values of the bones it drives as its defaults; bones left at the last physics write-back
        /// would become the chain's rest pose (verified by UiOpsTest O12).
        /// The characters' neck fix angles and eye rotations are saved here and loaded back by <see cref="AfterRevive"/>, since the
        /// re-activation resets every motion stage (CharaMotion.OnEnable; UiOpsTest O13).
        /// </summary>
        void BeforeRevive(NodeRealization top)
        {
            if (!top.HasHolder) return;
            foreach (var h in top.Holder.GetComponentsInChildren<SceneNodeHolder>(true))
                if (h.NodeId != null && reals.TryGetValue(h.NodeId, out var m) && m.Holder == h.transform && m is CharaRealization c)
                    c.BeforeRevive();
        }

        /// <summary>A buried subtree was re-activated: its characters get the look saved by <see cref="BeforeRevive"/> back.</summary>
        void AfterRevive(NodeRealization top)
        {
            if (!top.HasHolder) return;
            foreach (var h in top.Holder.GetComponentsInChildren<SceneNodeHolder>(true))
                if (h.NodeId != null && reals.TryGetValue(h.NodeId, out var m) && m.Holder == h.transform && m is CharaRealization c)
                    c.AfterRevive();
        }

        /// <summary>
        /// A buried subtree was revived: the dirty paths its members received while out of the model (a field change undone
        /// together with the add, <c>scene.undo {n:2}</c>) are queued again, so this Apply's ApplyDirtyPaths shows the model's
        /// values (correctness never depends on the graveyard). Every member of the revived top, as BeforeRevive walks them:
        /// the descendants are no longer in the graveyard once the top is taken out.
        /// </summary>
        void RequeueDeferred(NodeRealization top)
        {
            if (!top.HasHolder) return;
            foreach (var h in top.Holder.GetComponentsInChildren<SceneNodeHolder>(true))
                if (h.NodeId != null && reals.TryGetValue(h.NodeId, out var m) && m.Holder == h.transform && m.DeferredPaths != null)
                {
                    foreach (var p in m.DeferredPaths) Dirty(m.NodeId, p);
                    m.DeferredPaths = null;
                }
        }

        void DestroyRealization(NodeRealization r)
        {
            if (r.HasHolder)
            {
                Graveyard.TakeTop(r);
                DestroyHolderTree(r);
            }
            if (reals.TryGetValue(r.NodeId, out var cur) && cur == r) reals.Remove(r.NodeId);
        }

        void DestroyEntry(Graveyard.Entry e)
        {
            var top = e.Top;
            DestroyHolderTree(top);
            if (reals.TryGetValue(top.NodeId, out var cur) && cur == top) reals.Remove(top.NodeId);
        }

        /// <summary>
        /// Destroys the holder of <paramref name="r"/> together with every holder under it. Each realization whose holder lies
        /// under it gets its own DestroyHolder first (deepest first: its ReleaseContent runs once, its holder reference is
        /// cleared). Those out of the model leave <c>reals</c>; those still in the model keep their entry without a holder and
        /// the next structural pass rebuilds them (Reconcile step 2). <paramref name="r"/> itself is released by its
        /// DestroyHolder; the caller removes it from <c>reals</c>.
        /// </summary>
        void DestroyHolderTree(NodeRealization r)
        {
            if (!r.HasHolder) return;
            var holders = r.Holder.GetComponentsInChildren<SceneNodeHolder>(true);
            for (int i = holders.Length - 1; i >= 0; i--)   // pre-order reversed: every member before its ancestors
            {
                var h = holders[i];
                if (!h || h.NodeId == null || !reals.TryGetValue(h.NodeId, out var m) || m == r || m.Holder != h.transform) continue;
                try { m.DestroyHolder(); } catch (Exception ex) { Debug.LogWarning("scene runtime: release failed: " + ex.Message); }
                if (IsInModel(m)) structureDirty = true;
                else reals.Remove(m.NodeId);
            }
            r.DestroyHolder();
        }

        NodeRealization Create(TreeNode n)
        {
            switch (n.Kind)
            {
                case NodeKind.Chara: return new CharaRealization(this, n);
                case NodeKind.Item: return new ItemRealization(this, n);
                case NodeKind.Light: return new LightRealization(this, n);
                case NodeKind.Folder: return new FolderRealization(this, n);
                case NodeKind.Camera: return new CameraRealization(this, n);
                case NodeKind.Route: return new RouteRealization(this, n);
                default: return new NotBuiltRealization(this, n);
            }
        }

        NodeRealization BuildNode(TreeNode n)
        {
            var r = Create(n);
            reals[n.Id] = r;
            r.CreateHolder(AttachParentFor(n));
            ApplyTransform(r);
            BuildContentGuarded(r);
            r.ApplyVisibility(n.EffectiveVisible);
            builtThisApply.Add(n.Id);
            LastBuilt++;
            return r;
        }

        void BuildContentGuarded(NodeRealization r)
        {
            try { r.BuildContent(); }
            catch (Exception e)
            {
                r.State = RealizationState.Failed;
                r.Detail = e.GetType().Name + ": " + e.Message;
                string code = r.Kind == NodeKind.Chara ? "chara.buildFailed" : r.Kind == NodeKind.Item ? "item.loadFailed" : r.Kind == NodeKind.Light ? "light.loadFailed" : "scene.realizeFailed";
                Report(FindingSeverity.Error, code, r.NodeId, "realization threw: " + r.Detail);
                Debug.LogException(e);
            }
            RaiseContentChanged(r);
        }

        /// <summary>The holder parent of a node: its parent's attach transform (fallbacks reported), or the Nodes root.</summary>
        Transform AttachParentFor(TreeNode n)
        {
            if (n.Parent == null) return NodesRoot;
            if (!reals.TryGetValue(n.Parent.Id, out var pr) || !pr.HasHolder) return NodesRoot;
            var t = pr.ChildAttach(n.Point, out var note);
            if (!note.IsEmpty) ReportOnce(note.Severity, note.Code, n.Id, note.Message);
            return t ? t : pr.Holder;
        }

        /// <summary>Rebuild protocol: park the children, rebuild the content, re-attach.</summary>
        internal void RebuildContent(NodeRealization r)
        {
            if (!r.HasHolder) return;
            var kids = r.Node.Children;
            foreach (var k in kids)
                if (reals.TryGetValue(k.Id, out var kr) && kr.HasHolder) kr.Holder.SetParent(Root.transform, true);
            try { r.ReleaseContent(); } catch (Exception e) { Debug.LogWarning("scene runtime: release failed: " + e.Message); }
            r.DestroyContent();
            r.State = RealizationState.Pending;
            r.Detail = null;
            BuildContentGuarded(r);
            r.ApplyVisibility(r.Node.EffectiveVisible);
            foreach (var k in kids)
                if (reals.TryGetValue(k.Id, out var kr) && kr.HasHolder)
                {
                    kr.Holder.SetParent(AttachParentFor(k), false);
                    transformDirty.Add(k.Id);
                    visibilityDirty.Add(k.Id);
                }
            scaleListDirty = true;
        }

        internal void QueueCharaBuilt(CharaRealization c)
        {
            if (!pendingBuilt.Contains(c)) pendingBuilt.Add(c);
        }

        /// <summary>A character changed while paused (CharaRealization.WantSettle): its motion settles once no drag is open.</summary>
        internal void QueueSettle(CharaRealization c)
        {
            if (c != null && !pendingSettle.Contains(c)) pendingSettle.Add(c);
        }

        /// <summary>Characters waiting for a settle (tests).</summary>
        public int PendingSettles => pendingSettle.Count;

        // During a drag (an open bus transaction) the requests wait: the drag's frames carry the chains as they are and the
        // physics settle once, after the commit (the next Apply without an open transaction).
        void RequestSettles()
        {
            if (Session?.Commands?.ActiveTransaction != null) return;
            foreach (var c in pendingSettle)
                if (c.State == RealizationState.Built && c.Motion && !c.InGraveyard && IsInModel(c)) c.Motion.RequestSettle();
            pendingSettle.Clear();
        }

        void RaiseCharaBuilt()
        {
            if (pendingBuilt.Count == 0) return;
            var l = pendingBuilt.ToArray();
            pendingBuilt.Clear();
            foreach (var c in l) OverrideApp.CharaBuilt(c);   // the character's slots apply again on the new body
            var h = CharaBuilt;
            if (h == null) return;
            foreach (var c in l)
                foreach (Action<CharaRealization> d in h.GetInvocationList())
                {
                    try { d(c); }
                    catch (Exception e) { Debug.LogWarning("scene runtime: CharaBuilt handler threw: " + e); }
                }
        }

        // ------------------------------------------------------------ dirty paths, transforms, visibility, names

        void ApplyDirtyPaths()
        {
            var batch = dirtyPaths;
            dirtyPaths = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var kv in batch)
            {
                if (builtThisApply.Contains(kv.Key)) continue;
                if (!reals.TryGetValue(kv.Key, out var r) || !r.HasHolder) continue;
                // a node out of the model (buried) keeps its paths: they are queued again when its holder is revived
                if (!IsInModel(r)) { (r.DeferredPaths ??= new HashSet<string>(StringComparer.Ordinal)).UnionWith(kv.Value); continue; }
                try { r.ApplyChanges(kv.Value); }
                catch (Exception e)
                {
                    Report(FindingSeverity.Error, "scene.realizeFailed", r.NodeId, "applying " + string.Join(", ", kv.Value) + " threw: " + e.GetType().Name + ": " + e.Message);
                    Debug.LogException(e);
                }
            }
        }

        void ApplyTransforms()
        {
            foreach (var n in Model.PreOrder())
            {
                if (transformDirty.Count == 0) break;
                if (!transformDirty.Remove(n.Id)) continue;
                if (reals.TryGetValue(n.Id, out var r) && r.HasHolder) ApplyTransform(r);
            }
            transformDirty.Clear();
        }

        /// <summary>pos, rot and scale of the holder from the model, or from the node's winning override slots.</summary>
        internal void ApplyTransform(NodeRealization r)
        {
            var h = r.Holder;
            var t = r.Node.Doc.Transform;
            if (!h || t == null) return;
            if (Overrides.HasNode(r.NodeId))
            {
                var p = Overrides.WinnerOf(r.NodeId, OverrideChannel.TransformPos);
                var q = Overrides.WinnerOf(r.NodeId, OverrideChannel.TransformRot);
                h.localPosition = p != null ? new Vector3((float)p[0], (float)p[1], (float)p[2]) : UnityObjects.V(t.Pos);
                h.localRotation = q != null ? new Quaternion((float)q[0], (float)q[1], (float)q[2], (float)q[3]) : Quaternion.Euler(UnityObjects.V(t.Rot));
            }
            else
            {
                h.localPosition = UnityObjects.V(t.Pos);
                h.localRotation = Quaternion.Euler(UnityObjects.V(t.Rot));
            }
            Scale.Apply(r);
            if (r is CharaRealization c) c.OnTransformApplied();
        }

        void ApplyVisibilityDirty()
        {
            var done = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in visibilityDirty)
            {
                var n = Model.Find(id);
                if (n == null) continue;
                foreach (var m in Model.Subtree(n))
                {
                    if (!done.Add(m.Id)) continue;
                    if (reals.TryGetValue(m.Id, out var r) && r.HasHolder && r.Node == m) r.ApplyVisibility(m.EffectiveVisible);
                }
            }
            visibilityDirty.Clear();
        }

        void ApplyNames()
        {
            foreach (var id in nameDirty)
                if (reals.TryGetValue(id, out var r) && r.HasHolder) r.HolderObject.name = r.HolderName();
            nameDirty.Clear();
        }

        // ------------------------------------------------------------ dispose

        public void Dispose()
        {
            if (disposed) return;
            var ev = Session.Events;
            ev.Changed -= OnChanged;
            ev.Cleared -= OnCleared;
            ev.Loaded -= OnLoaded;
            ev.NodeForgotten -= OnForgotten;
            ev.Saving -= OnSaving;
            Overrides.Detach();
            Overrides.ReleaseEverything();
            ClearRealization();
            if (SceneShaderTime.Source == Clock) SceneShaderTime.Source = null;
            disposed = true;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                try
                {
                    if (partDisposers.TryGetValue(p, out var d)) d();
                    else if (p is IDisposable disposable) disposable.Dispose();
                }
                catch (Exception e) { Debug.LogWarning("scene runtime: disposing part " + p.GetType().Name + " threw: " + e); }
            }
            partDisposers.Clear();
            postStage = null;   // its driver component goes with the root
            if (Root) Object.DestroyImmediate(Root);
        }
    }
}
