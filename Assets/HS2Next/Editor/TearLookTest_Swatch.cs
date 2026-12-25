// The swatch bench of Phase 7.3a (package G): the tear look's numbers measured on a flat sheet
// alone in an orthographic frame, drawn by the garment replacement shaders with the mark, and the mark's one cut-out in every pass.
// Edit mode, graphics device. Run: Tools/unity_batch.ps1 -Method TearLookSwatch.Run -MethodArgs '-syncShaders'[, '-only', 'QL1,QF2']
// [, '-report', <path>] [, '-images', <folder>] [, '-probe', '<form-1 shader>,<form-2 shader>' with '+' for spaces]. Report Spike/out/tearlook/swatch_report.txt
// ("SUMMARY: N PASS, M FAIL" first and last). The sheet is a flat grid in the rest space of its own mesh (x, y, z = 0), UVs at 10
// units per UV, with the look stream (rest position, edge distance) in channel 6 from exact distances to the tear (a straight lip, a
// hole, a slit); the camera looks at its front along +z, lit by one directional light along the same axis. Images are written only
// with -images, rule: the sheet alone in the frame on a flat background, a synthetic woven texture, never a character.
//   QL0 (with -probe) which form the engine allows: material values of undeclared UnityPerMaterial members (form 1: SetVector,
//       SetVectorArray) or of hidden properties and a hole texture (form 2) reach the colour pass of a camera render and every pass drawn
//       through a renderer list with the SRP Batcher on (and off, as information), and the shader stays SRP-Batcher compatible
//   QL1 one cut-out: on the swatch, every five-pass garment shader's colour, depth-only, depth-normal and motion-vector passes drawn
//       alone (renderer lists, SRP Batcher on) cut the same pixels (0 px differ); look off: no pixel cut by the look
//   QL2 a blended shader (AIT Clothes Alpha True) cuts the same pixels as the opaque AIT Clothes True, and its shadow caster clips them
//   QL3 the swatch's shadow (URP's main-light shadow map on a receiver behind it): lit where the colour pass cut, within one shadow
//       texel; the shadow caster drawn alone from the camera cuts the colour pass's pixels exactly
//   QL4 _CameraDepthTexture holds the wall's depth at the pixels the look cut
//   QLE the look's names are not a material edit's: a material op naming the mark or a look property is refused with "the tear look is
//       set by cloth.look" and changes nothing; a hand-made edit item naming the mark is skipped when the appearance is applied
//   QL9 (form 2 only) the hidden properties exist on the 21 and the film; ModShaderTest's and the 6.4 editor's lists skip _HS2Tear
//   QF1-QF7 the look's numbers (fringe coverage, ragged edge, band, fuzz, far threads, small hole, a full-length view);
//       QF6S a pixel between a tear's edge and a small hole takes the nearer source by normalized distance (the hole scale): none differs
//       outside 2 x 2 quads that hold both sources, at most 0.01 % inside them ('-qf6sprint' names each differing pixel)
//   QF10 (the owner's trial fix F3) at the presets' defaults (edge band 0) no kept pixel near a tear is darker than the untorn cloth; control: a band set to the
//       old defaults is drawn at its width
//   API (information for the runtime) what the material API does with the mark and the undeclared values: copies, keyword lists
//   ID  (with -idprobe <prefix>, before the set enters the tree) today's 21 shaders against copies of the new programs named
//       <prefix>/<name without HS2Next/>: mark off, and mark on with every pixel far from a tear and 16 holes far away, on the swatch:
//       the camera's colour (float and 8 bit) and every pass drawn alone
//   IDT (with -idtorn <prefix>, the hole scale's landing) a marked garment with tears and no small hole draws the pixels of cd841ad2:
//       one garment shader per family include against copies of cd841ad2's programs named <prefix>/<name without HS2Next/>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HS2Next;
using HS2Next.App;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using HS2Next.Scenes.Cloth;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;
using Object = UnityEngine.Object;

public static class TearLookSwatch
{
    /// <summary>The 21 garment shaders that carry the mark and the wet film.</summary>
    public static readonly string[] MarkedShaders =
    {
        "HS2Next/AIT Clothes True", "HS2Next/AIT Clothes", "HS2Next/AIT Clothes Alpha", "HS2Next/AIT Clothes Alpha True",
        "HS2Next/AIT Clothes Alpha True BackCull", "HS2Next/Compatible/GDC/Clothes True Cutoff",
        "HS2Next/Compatible/Hanmen/Clothes True Replica Opaque", "HS2Next/Compatible/Hanmen/Clothes True Cutoff",
        "HS2Next/Compatible/Hanmen/Clothes True Cutoff (v2 copy)", "HS2Next/Compatible/Hanmen/Clothes Cutoff v0.9",
        "HS2Next/Compatible/Hanmen/Clothes True Pantyhose", "HS2Next/Compatible/Hanmen/Clothes True Transparent",
        "HS2Next/Compatible/Hanmen/Clothes True Alpha (v2 copy)", "HS2Next/Compatible/hooh/ClotheReplicaOpaque",
        "HS2Next/Compatible/hooh/ClotheReplicaOpaque (GlossMetalMap copy)", "HS2Next/Compatible/hooh/ClotheReplicaAlpha",
        "HS2Next/Compatible/hooh/ClotheReplicaAlphaCullOff", "HS2Next/Compatible/hooh/ClotheReplicaAlphaCullOff (29-property copy)",
        "HS2Next/Compatible/hooh/Clothing/RMA/Opqaue", "HS2Next/Compatible/hooh/Clothing/RMA/Transparent",
        "HS2Next/Compatible/hooh/Clothing/RMA/MaskedTransparent",
    };
    public const string FilmShader = "HS2Next/Hidden/WetFilm";
    public const string Keyword = "_HS2_TEAR";
    public const int MaxHoles = 64;

    static readonly int FrayId = Shader.PropertyToID("_HS2TearFray"), RagId = Shader.PropertyToID("_HS2TearRag");
    static readonly int MiscId = Shader.PropertyToID("_HS2TearMisc"), HolesId = Shader.PropertyToID("_HS2TearHoles");
    static readonly int HoleTexId = Shader.PropertyToID("_HS2TearHoleTex");

    /// <summary>The look values in rest-space units (1 unit = 10 cm), with the renderer's look seed.</summary>
    public struct LookValues
    {
        public float FrayWidth, ThreadPitch, Threads, ThreadLength, Ragged, RaggedSize, EdgeTint, EdgeBand;
        public int Seed;

        // the presets as S's model holds them (HS2Next.Scenes.Cloth.ClothValues: the defaults are «Bold»)
        public static LookValues Bold => new LookValues
        {
            FrayWidth = ClothValues.DefaultFrayWidth, Threads = ClothValues.DefaultThreads, ThreadPitch = ClothValues.DefaultThreadPitch,
            ThreadLength = ClothValues.DefaultThreadLength, Ragged = ClothValues.DefaultRagged, RaggedSize = ClothValues.DefaultRaggedSize,
            EdgeTint = ClothValues.DefaultEdgeTint, EdgeBand = ClothValues.DefaultEdgeBand, Seed = 4242,
        };

        public static LookValues Fine => new LookValues
        {
            FrayWidth = ClothValues.FineFrayWidth, Threads = ClothValues.FineThreads, ThreadPitch = ClothValues.FineThreadPitch,
            ThreadLength = ClothValues.FineThreadLength, Ragged = ClothValues.FineRagged, RaggedSize = ClothValues.FineRaggedSize,
            EdgeTint = ClothValues.FineEdgeTint, EdgeBand = ClothValues.FineEdgeBand, Seed = 4242,
        };

        public Vector4 Fray => new Vector4(FrayWidth, ThreadPitch, Threads, ThreadLength);
        public Vector4 Rag => new Vector4(Ragged, RaggedSize, EdgeTint, EdgeBand);
        public float SeedOffset => Seed * 0.000731f;
        public float Reach => 3 * FrayWidth + 2 * Ragged + EdgeBand;
        public override string ToString() =>
            $"fray {FrayWidth:0.###} pitch {ThreadPitch:0.####} threads {Threads:0.##} length {ThreadLength:0.##} ragged {Ragged:0.###} size {RaggedSize:0.###} tint {EdgeTint:0.##} band {EdgeBand:0.####} seed {Seed}";
    }

    // ------------------------------------------------------------------------------------------------ report

    static readonly StringBuilder sb = new StringBuilder();
    static int pass, fail;
    static readonly List<Object> trash = new List<Object>();
    static string imagesDir;

    static void Check(string id, bool ok, string detail)
    {
        if (ok) pass++; else fail++;
        string line = $"{(ok ? "PASS" : "FAIL")} {id}: {detail}";
        sb.AppendLine(line);
        Debug.Log("TEARLOOK SWATCH " + line);
    }

    static void Info(string line) { sb.AppendLine("     " + line); Debug.Log("TEARLOOK SWATCH " + line); }

    static T Keep<T>(T o) where T : Object { trash.Add(o); return o; }

    static void Cleanup()
    {
        foreach (var o in trash) if (o) Object.DestroyImmediate(o);
        trash.Clear();
    }

    static string Arg(string name, string def)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
    }

    static string F(double v, string f = "0.####") => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);

    public static void Run()
    {
        sb.Clear(); pass = fail = 0; lipReads = lipCrowded = 0;
        string report = Arg("-report", Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "tearlook", "swatch_report.txt"));
        Directory.CreateDirectory(Path.GetDirectoryName(report));
        imagesDir = Arg("-images", null);
        var only = Arg("-only", null)?.Split(',', ';', '+').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        bool Want(string id) => only == null || only.Contains(id);
        string probe = Arg("-probe", null);
        string idProbe = Arg("-idprobe", null);
        string idTorn = Arg("-idtorn", null);
        qf6sPrint = Environment.GetCommandLineArgs().Contains("-qf6sprint");
        sb.AppendLine($"tear look swatch bench {DateTime.Now:yyyy-MM-dd HH:mm:ss}, Unity {Application.unityVersion}, device {SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsDeviceName}");
        // an empty scene first: NewScene unloads unused assets, a pipeline asset loaded before it among them
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var prevDefault = GraphicsSettings.defaultRenderPipeline;
        var prevQuality = QualitySettings.renderPipeline;
        bool prevAsync = ShaderUtil.allowAsyncCompilation;
        var prod = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AppPipeline.EditorAssetPath);
        bool prevBatcher = GraphicsSettings.useScriptableRenderPipelineBatching;
        float prevShadowDist = prod ? prod.shadowDistance : 0;
        int prevCascades = prod ? prod.shadowCascadeCount : 1;
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            if (!prod || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Check("run", false, $"device {SystemInfo.graphicsDeviceType}, production pipeline asset {(prod ? "loaded" : "NOT LOADED")}");
            else
            {
                GraphicsSettings.defaultRenderPipeline = prod; QualitySettings.renderPipeline = prod;
                sb.AppendLine($"pipeline {AppPipeline.EditorAssetPath}: SRP Batcher {prod.useSRPBatcher}, HDR {prod.supportsHDR}, shadows distance {prod.shadowDistance} cascades {prod.shadowCascadeCount} resolution {prod.mainLightShadowmapResolution}");
                if (probe != null && Want("QL0")) Group("QL0", () => QL0(prod, probe.Split(',').Select(s => s.Trim().Replace('+', ' ')).ToArray()));
                if (idProbe != null && Want("ID")) Group("ID", () => Identity(idProbe, Arg("-idreverse", null) != null || Environment.GetCommandLineArgs().Contains("-idreverse")));
                if (idTorn != null && Want("IDT")) Group("IDT", () => TornIdentity(idTorn));
                if (Want("API")) Group("API", MaterialApi);
                if (Want("QL1")) Group("QL1", QL1);
                if (Want("QL2")) Group("QL2", QL2);
                if (Want("QL3")) Group("QL3", () => QL3(prod));
                if (Want("QL4")) Group("QL4", QL4);
                if (Want("QL9")) Group("QL9", QL9);
                if (Want("QLE")) Group("QLE", LookEdits);
                if (Want("QF1")) Group("QF1", QF1);
                if (Want("QF2")) Group("QF2", QF2);
                if (Want("QF3")) Group("QF3", QF3);
                if (Want("QF4")) Group("QF4", QF4);
                if (Want("QF5")) Group("QF5", QF5);
                if (Want("QF6")) { Group("QF6", QF6); Group("QF6S", QF6Seam); }
                if (Want("QF7")) Group("QF7", QF7);
                if (Want("QF10")) Group("QF10", QF10);
                if (imagesDir != null && Want("IMG")) Group("IMG", Images);
                if (lipReads > 0) Check("QF harness: every lip was read alone (one renderer in the swatch layer)", lipCrowded == 0, $"{lipReads} lips, {lipCrowded} crowded");
            }
        }
        catch (Exception e) { Check("run", false, "exception " + e); }
        finally
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            probePass = null; probeCamera = null;
            Cleanup();
            GraphicsSettings.useScriptableRenderPipelineBatching = prevBatcher;
            if (prod) { prod.shadowDistance = prevShadowDist; prod.shadowCascadeCount = prevCascades; }
            GraphicsSettings.defaultRenderPipeline = prevDefault; QualitySettings.renderPipeline = prevQuality;
            ShaderUtil.allowAsyncCompilation = prevAsync;
        }
        string summary = $"SUMMARY: {pass} PASS, {fail} FAIL";
        File.WriteAllText(report, summary + "\n" + sb + summary + "\n");
        Debug.Log("TEARLOOK SWATCH DONE " + summary);
        if (Application.isBatchMode) EditorApplication.Exit(fail == 0 && pass > 0 ? 0 : 1);
    }

    static void Group(string id, Action a)
    {
        sb.AppendLine($"---- {id}");
        try { a(); }
        catch (Exception e) { Check(id, false, "exception " + e); }
        finally { Cleanup(); }
    }

    // ------------------------------------------------------------------------------------------------ the sheet

    /// <summary>A flat grid over [x0, x1] x [y0, y1] (z = 0) with cells of about `cell` units, UVs at 10 units per UV, the look stream
    /// (x, y, 0, dist(x, y)) in channel 6; a triangle whose three corners have dist below `removeBelow` is left out (a hole's inside).</summary>
    static Mesh Sheet(float x0, float x1, float y0, float y1, float cell, Func<float, float, float> dist, float removeBelow = float.NegativeInfinity)
    {
        int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / cell - 1e-4f)), ny = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / cell - 1e-4f));
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var look = new List<Vector4>(); var d = new List<float>();
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = Mathf.Lerp(x0, x1, (float)i / nx), y = Mathf.Lerp(y0, y1, (float)j / ny);
                float dd = dist(x, y);
                v.Add(new Vector3(x, y, 0)); uv.Add(new Vector2(x * 0.1f, y * 0.1f)); look.Add(new Vector4(x, y, 0, dd)); d.Add(dd);
            }
        var t = new List<int>();
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, e = c + 1;
                if (!(d[a] < removeBelow && d[c] < removeBelow && d[b] < removeBelow)) { t.Add(a); t.Add(c); t.Add(b); }
                if (!(d[b] < removeBelow && d[c] < removeBelow && d[e] < removeBelow)) { t.Add(b); t.Add(c); t.Add(e); }
            }
        var m = Keep(new Mesh { name = "tearlook.sheet", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
        m.SetVertices(v);
        m.SetNormals(Enumerable.Repeat(new Vector3(0, 0, -1), v.Count).ToList());
        m.SetTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), v.Count).ToList());
        m.SetUVs(0, uv);
        m.SetUVs(6, look);
        m.SetTriangles(t, 0);
        m.bounds = new Bounds(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0), new Vector3(x1 - x0 + 0.2f, y1 - y0 + 0.2f, 0.2f));
        return m;
    }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-12f));
        return (p - (a + ab * t)).magnitude;
    }

    // ------------------------------------------------------------------------------------------------ textures (synthetic only)

    static Texture2D Weave(int s = 512)
    {
        var tex = Keep(new Texture2D(s, s, TextureFormat.RGBA32, true, false) { name = "tearlook.weave", wrapMode = TextureWrapMode.Repeat });
        var px = new Color32[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool warp = ((x / 2 + y / 6) & 1) == 0;   // a coarse twill
                float k = warp ? 0.86f : 0.74f;
                px[y * s + x] = new Color32((byte)(70 * k), (byte)(95 * k), (byte)(160 * k), 255);
            }
        tex.SetPixels32(px); tex.Apply(true, false);
        return tex;
    }

    static Texture2D Flat(Color c, bool linear = false)
    {
        var t = Keep(new Texture2D(4, 4, TextureFormat.RGBA32, false, linear) { name = "tearlook.flat", wrapMode = TextureWrapMode.Repeat });
        t.SetPixels(Enumerable.Repeat(c, 16).ToArray()); t.Apply();
        return t;
    }

    static Texture2D white;
    static Texture2D White => white ? white : (white = Flat(Color.white));

    // ------------------------------------------------------------------------------------------------ materials and the mark

    public static bool FormTwo(Shader sh) => sh && sh.FindPropertyIndex("_HS2TearHoleTex") >= 0;

    /// <summary>A material of the shader with the sheet's texture and values that leave the family's own alpha opaque.</summary>
    static Material NewMaterial(Shader sh, Texture tex)
    {
        var m = Keep(new Material(sh) { name = "tearlook." + sh.name });
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        foreach (var n in new[] { "_CutoutMap", "_AlphaMask", "_AlphaMask2", "_OcclusionMap" })
            if (m.HasProperty(n)) m.SetTexture(n, White);
        if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor"); c.a = 1; m.SetColor("_BaseColor", c); }
        foreach (var n in new[] { "_Color1", "_Color3", "_Color4", "_Color5" })
            if (m.HasProperty(n)) { var c = m.GetColor(n); c.a = 1; m.SetColor(n, c); }
        if (m.HasProperty("_AlphaEx")) m.SetFloat("_AlphaEx", 1);
        if (m.HasProperty("_AlphaMaster")) m.SetFloat("_AlphaMaster", 1);
        return m;
    }

    /// <summary>Sets the mark and the look's values on a material (form 1: vectors and the hole array; form 2: hidden properties and a
    /// 64 x 1 hole texture).</summary>
    static void SetLook(Material m, bool on, LookValues v, IList<Vector4> holes = null)
    {
        holes = holes ?? Array.Empty<Vector4>();
        var kw = new LocalKeyword(m.shader, Keyword);
        if (kw.isValid) m.SetKeyword(kw, on);
        m.SetVector(FrayId, v.Fray);
        m.SetVector(RagId, v.Rag);
        m.SetVector(MiscId, new Vector4(v.SeedOffset, Mathf.Min(holes.Count, MaxHoles), 0, 0));
        if (FormTwo(m.shader))
        {
            var t = Keep(new Texture2D(MaxHoles, 1, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "tearlook.holes" });
            var px = new Color[MaxHoles];
            for (int k = 0; k < MaxHoles; k++) px[k] = k < holes.Count ? new Color(holes[k].x, holes[k].y, holes[k].z, holes[k].w) : Color.clear;
            t.SetPixels(px); t.Apply(false, false);
            m.SetTexture(HoleTexId, t);
        }
        else
        {
            var a = new Vector4[MaxHoles];
            for (int k = 0; k < MaxHoles && k < holes.Count; k++) a[k] = holes[k];
            m.SetVectorArray(HolesId, a);
        }
    }

    static bool HasMark(Shader sh, out string why)
    {
        var kw = new LocalKeyword(sh, Keyword);
        why = !kw.isValid ? "the keyword is not declared" : !kw.isDynamic ? "the keyword is not a dynamic branch" : "";
        return kw.isValid && kw.isDynamic;
    }

    // ------------------------------------------------------------------------------------------------ the rig and the camera

    const int Layer = 30;
    static readonly Vector3 Origin = new Vector3(0, 500, 0);
    static readonly Color Backstop = new Color(0.25f, 0.5f, 0.75f, 1f);
    static readonly Color BackstopLinear = Backstop.linear;   // what the Unlit backstop writes into a linear float target

    static bool IsBackstop(Color c) =>
        Mathf.Abs(c.r - BackstopLinear.r) < 2e-3f && Mathf.Abs(c.g - BackstopLinear.g) < 2e-3f && Mathf.Abs(c.b - BackstopLinear.b) < 2e-3f;

    sealed class Rig
    {
        public GameObject Root; public Camera Cam; public Light Sun; public MeshFilter Filter; public MeshRenderer Renderer;
        public GameObject Wall; public Material WallMat; public Mesh Quad;
        public RenderTexture Target; public int W, H; public float PxPerUnit; public Vector2 Centre;
    }

    static Mesh QuadMesh()
    {
        var m = Keep(new Mesh { name = "tearlook.quad" });
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
        m.normals = Enumerable.Repeat(new Vector3(0, 0, -1), 4).ToArray();
        m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 0), new Vector2(1, 1) };
        m.triangles = new[] { 0, 1, 2, 2, 1, 3 };
        return m;
    }

    static Rig NewRig(int w, int h, bool shadows = false)
    {
        var g = new Rig { Root = Keep(new GameObject("tearlook.swatch")), W = w, H = h };
        g.Root.transform.position = Origin;
        var s = new GameObject("sheet") { layer = Layer };
        s.transform.SetParent(g.Root.transform, false);
        g.Filter = s.AddComponent<MeshFilter>();
        g.Renderer = s.AddComponent<MeshRenderer>();
        g.Renderer.shadowCastingMode = ShadowCastingMode.Off; g.Renderer.receiveShadows = false;
        g.Renderer.lightProbeUsage = LightProbeUsage.Off; g.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        g.Renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
        var co = new GameObject("camera");
        co.transform.SetParent(g.Root.transform, false);
        co.transform.localPosition = new Vector3(0, 0, -5); co.transform.localRotation = Quaternion.identity;
        g.Cam = co.AddComponent<Camera>();
        g.Cam.enabled = false; g.Cam.orthographic = true; g.Cam.nearClipPlane = 0.1f; g.Cam.farClipPlane = 20f;
        g.Cam.cullingMask = 1 << Layer; g.Cam.clearFlags = CameraClearFlags.SolidColor; g.Cam.backgroundColor = Color.clear;
        g.Cam.allowMSAA = false; g.Cam.allowHDR = true;
        var cd = g.Cam.GetUniversalAdditionalCameraData();
        cd.renderPostProcessing = false; cd.antialiasing = AntialiasingMode.None; cd.renderShadows = shadows;
        cd.requiresDepthOption = CameraOverrideOption.On;
        var lo = new GameObject("light");
        lo.transform.SetParent(g.Root.transform, false);
        lo.transform.localRotation = Quaternion.identity;   // along +z: the camera's axis (frontal light; a shadow lands straight behind)
        g.Sun = lo.AddComponent<Light>();
        g.Sun.type = LightType.Directional; g.Sun.intensity = 1.0f; g.Sun.color = Color.white;
        g.Sun.shadows = shadows ? LightShadows.Hard : LightShadows.None; g.Sun.shadowBias = 0; g.Sun.shadowNormalBias = 0;
        g.Sun.cullingMask = 1 << Layer;
        g.Quad = QuadMesh();
        g.WallMat = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        g.WallMat.SetColor("_BaseColor", Backstop);
        g.Target = Keep(new RenderTexture(new RenderTextureDescriptor(w, h, GraphicsFormat.R32G32B32A32_SFloat, GraphicsFormat.D32_SFloat_S8_UInt)));
        g.Target.Create();
        g.Cam.targetTexture = g.Target;
        return g;
    }

    static void View(Rig g, float pxPerUnit, Vector2 centre)
    {
        g.PxPerUnit = pxPerUnit; g.Centre = centre;
        g.Cam.orthographicSize = g.H / (2f * pxPerUnit);
        g.Cam.aspect = (float)g.W / g.H;
        g.Cam.transform.localPosition = new Vector3(centre.x, centre.y, -5);
    }

    /// <summary>The sheet-space point at the centre of pixel (i, j) (j counted from the bottom, as ReadPixels stores rows).</summary>
    static Vector2 PixelPoint(Rig g, int i, int j) =>
        new Vector2(g.Centre.x + (i + 0.5f - g.W * 0.5f) / g.PxPerUnit, g.Centre.y + (j + 0.5f - g.H * 0.5f) / g.PxPerUnit);

    static Color[] ReadTarget(RenderTexture rt)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false, true);
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
        RenderTexture.active = prev;
        var px = t.GetPixels();
        Object.DestroyImmediate(t);
        return px;
    }

    /// <summary>The camera's own render (the frame's colour pass through URP, SRP Batcher as the asset says); twice, as the probes do.</summary>
    static Color[] RenderCamera(Rig g)
    {
        g.Cam.Render(); g.Cam.Render();
        return ReadTarget(g.Target);
    }

    static bool Covered(Color c) => c.r != 0 || c.g != 0 || c.b != 0;

    // ------------------------------------------------------------------------------------------------ passes drawn alone (renderer lists)

    static PassProbe probePass;
    static Camera probeCamera;

    static void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
    {
        if (probePass == null || cam != probeCamera) return;
        var cd = cam.GetUniversalAdditionalCameraData();
        cd.scriptableRenderer.EnqueuePass(probePass);
    }

    /// <summary>Draws the renderers of one layer with one LightMode through a renderer list (the SRP Batcher's path) into its own
    /// colour and depth targets, cleared to (1, 1, 1, 0) and far, with a backstop quad behind the sheet: the backstop's colour shows
    /// where the pass wrote no depth (or, for a blended colour pass drawn over it, where it drew nothing). Optionally copies the camera's
    /// depth texture into a float target (QL4).</summary>
    sealed class PassProbe : ScriptableRenderPass
    {
        public string Tag = "UniversalForward";
        public bool BackstopFirst;
        public int Mask = 1 << Layer;
        public RTHandle Color, Depth, CameraDepthCopy;
        public Mesh Quad; public Matrix4x4 QuadMatrix; public Material QuadMat;
        public bool Recorded;
        CopyDepthPass copyDepth;

        sealed class Data
        {
            public RendererListHandle List; public Mesh Quad; public Matrix4x4 M; public Material Mat; public bool First;
        }

        public PassProbe() { renderPassEvent = RenderPassEvent.AfterRenderingTransparents; }

        public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
        {
            var cam = frame.Get<UniversalCameraData>();
            var rd = frame.Get<UniversalRenderingData>();
            var ld = frame.Get<UniversalLightData>();
            var res = frame.Get<UniversalResourceData>();
            if (CameraDepthCopy != null)
            {
                if (copyDepth == null) copyDepth = new CopyDepthPass(RenderPassEvent.AfterRenderingTransparents, Shader.Find("Hidden/Universal Render Pipeline/CopyDepth"));
                if (res.cameraDepthTexture.IsValid()) copyDepth.Render(rg, frame, rg.ImportTexture(CameraDepthCopy), res.cameraDepthTexture, false, "TearLook camera depth copy");
            }
            if (Color == null) { Recorded = true; return; }
            var ds = RenderingUtils.CreateDrawingSettings(new ShaderTagId(Tag), rd, cam, ld, SortingCriteria.CommonOpaque);
            ds.perObjectData |= PerObjectData.MotionVectors;
            var fs = new FilteringSettings(RenderQueueRange.all, Mask);
            var color = rg.ImportTexture(Color);
            var depth = rg.ImportTexture(Depth);
            using (var b = rg.AddRasterRenderPass<Data>("TearLook pass probe " + Tag, out var d))
            {
                d.List = rg.CreateRendererList(new RendererListParams(rd.cullResults, ds, fs));
                d.Quad = Quad; d.M = QuadMatrix; d.Mat = QuadMat; d.First = BackstopFirst;
                b.UseRendererList(d.List);
                b.SetRenderAttachment(color, 0, AccessFlags.Write);
                b.SetRenderAttachmentDepth(depth, AccessFlags.Write);
                b.AllowPassCulling(false);
                b.AllowGlobalStateModification(true);
                b.UseAllGlobalTextures(true);
                b.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                {
                    ctx.cmd.ClearRenderTarget(true, true, new Color(1, 1, 1, 0));
                    if (d.First) ctx.cmd.DrawMesh(d.Quad, d.M, d.Mat, 0, 0);
                    ctx.cmd.DrawRendererList(d.List);
                    if (!d.First) ctx.cmd.DrawMesh(d.Quad, d.M, d.Mat, 0, 0);
                });
            }
            Recorded = true;
        }

        /// <summary>Frees the depth copy pass's material.</summary>
        public void Dispose() { copyDepth?.Dispose(); copyDepth = null; }
    }

    sealed class ProbeTargets
    {
        public RenderTexture Color, Depth, CamDepth;
        public RTHandle HColor, HDepth, HCamDepth;
        public void Release()
        {
            HColor?.Release(); HDepth?.Release(); HCamDepth?.Release();
            if (Color) Object.DestroyImmediate(Color);
            if (Depth) Object.DestroyImmediate(Depth);
            if (CamDepth) Object.DestroyImmediate(CamDepth);
        }
    }

    static ProbeTargets NewProbeTargets(int w, int h, bool camDepth = false)
    {
        var t = new ProbeTargets
        {
            Color = new RenderTexture(new RenderTextureDescriptor(w, h, GraphicsFormat.R32G32B32A32_SFloat, GraphicsFormat.None)),
            Depth = new RenderTexture(new RenderTextureDescriptor(w, h, GraphicsFormat.None, GraphicsFormat.D32_SFloat)),
        };
        t.Color.Create(); t.Depth.Create();
        t.HColor = RTHandles.Alloc(t.Color); t.HDepth = RTHandles.Alloc(t.Depth);
        if (camDepth)
        {
            t.CamDepth = new RenderTexture(new RenderTextureDescriptor(w, h, GraphicsFormat.R32_SFloat, GraphicsFormat.None));
            t.CamDepth.Create();
            t.HCamDepth = RTHandles.Alloc(t.CamDepth);
        }
        return t;
    }

    /// <summary>Draws the sheet's pass `tag` alone and returns the cut mask (true where the backstop shows), or null when the probe did
    /// not record (the renderer did not run it).</summary>
    static bool[] DrawPass(Rig g, ProbeTargets t, string tag, bool blendedColour)
    {
        probePass = new PassProbe
        {
            Tag = tag, BackstopFirst = blendedColour, Color = t.HColor, Depth = t.HDepth, Quad = g.Quad, QuadMat = g.WallMat,
            QuadMatrix = g.Root.transform.localToWorldMatrix * Matrix4x4.TRS(new Vector3(g.Centre.x, g.Centre.y, 1f), Quaternion.identity,
                new Vector3(g.W / g.PxPerUnit * 1.5f, g.H / g.PxPerUnit * 1.5f, 1)),
        };
        probeCamera = g.Cam;
        try
        {
            g.Cam.Render(); g.Cam.Render();
            if (!probePass.Recorded) return null;
        }
        finally { probePass = null; probeCamera = null; }
        var px = ReadTarget(t.Color);
        var cut = new bool[px.Length];
        for (int k = 0; k < px.Length; k++) cut[k] = IsBackstop(px[k]);
        return cut;
    }

    static int Count(bool[] m) { int n = 0; foreach (var b in m) if (b) n++; return n; }
    static int Diff(bool[] a, bool[] b) { int n = 0; for (int k = 0; k < a.Length; k++) if (a[k] != b[k]) n++; return n; }

    // blended (ZWrite Off or a transparent queue): the colour pass is drawn over the backstop; the queue says it for all 21
    static bool IsBlended(Shader sh) => sh.renderQueue > 2500;

    static bool HasPass(Shader sh, string lightMode)
    {
        for (int p = 0; p < sh.passCount; p++)
            if (sh.FindPassTagValue(p, new ShaderTagId("LightMode")).name == lightMode) return true;
        var m = new Material(sh);   // a pass of a built-in type (ShadowCaster, MotionVectors) keeps no LightMode value: by its name
        try { return m.FindPass(lightMode) >= 0; } finally { Object.DestroyImmediate(m); }
    }

    static readonly string[] PassTags = { "UniversalForward", "DepthOnly", "DepthNormals", "MotionVectors", "ShadowCaster" };

    // ------------------------------------------------------------------------------------------------ QL0: which form

    static string BatcherCode(Shader sh)
    {
        try
        {
            var mi = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var why = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityIssueReason", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (mi == null) return "unknown (no ShaderUtil.GetSRPBatcherCompatibilityCode)";
            int code = (int)mi.Invoke(null, new object[] { sh, 0 });
            string reason = code == 0 || why == null ? "" : " " + why.Invoke(null, new object[] { sh, 0, code });
            return code == 0 ? "compatible" : $"code {code}{reason}";
        }
        catch (Exception e) { return "unknown (" + e.GetType().Name + ": " + e.Message + ")"; }
    }

    /// <summary>The cut a material makes in each pass: the strip test (fray width W, threads 0, raggedness 0 on a lip along y = 0:
    /// cut where |y| < W) and the hole test (small holes 0 and 63 of a full array).</summary>
    static Dictionary<string, (int strip, int strip2, int hole0, int hole63, int update, int updateHole)> FormProbe(Rig g, ProbeTargets t, Shader sh, Texture tex, bool camera)
    {
        var res = new Dictionary<string, (int, int, int, int, int, int)>();
        var stripMesh = Sheet(-1f, 1f, -1f, 1f, 0.13f, (x, y) => Mathf.Abs(y));
        var farMesh = Sheet(-1f, 1f, -1f, 1f, 0.5f, (x, y) => 1f);
        LookValues Strip(float w) => new LookValues { FrayWidth = w, ThreadPitch = 0.02f, Threads = 0, ThreadLength = 0.7f, Ragged = 0, RaggedSize = 0.25f, EdgeTint = 0, EdgeBand = 0, Seed = 1 };
        var holes = Enumerable.Range(0, MaxHoles).Select(k => new Vector4(100 + k, 100, 100, 0.001f)).ToArray();
        holes[0] = new Vector4(0.5f, 0.5f, 0, 0.12f); holes[63] = new Vector4(-0.5f, -0.5f, 0, 0.2f);
        var holeValues = new LookValues { FrayWidth = 0, ThreadPitch = 0.02f, Threads = 0, ThreadLength = 0.7f, Ragged = 0, RaggedSize = 0.25f, EdgeTint = 0, EdgeBand = 0, Seed = 1 };
        var tags = camera ? new[] { "camera" } : PassTags.Where(p => HasPass(sh, p)).ToArray();
        foreach (var tag in tags)
        {
            int[] strips = new int[2];
            for (int s = 0; s < 2; s++)
            {
                var m = NewMaterial(sh, tex); SetLook(m, true, Strip(s == 0 ? 0.1f : 0.25f));
                g.Filter.sharedMesh = stripMesh; g.Renderer.sharedMaterial = m;
                var cut = tag == "camera" ? RenderCamera(g).Select(c => !Covered(c)).ToArray() : DrawPass(g, t, tag, tag == "UniversalForward" && IsBlended(sh));
                strips[s] = cut == null ? -1 : ColumnRun(g, cut, g.W / 2);
            }
            var mh = NewMaterial(sh, tex); SetLook(mh, true, holeValues, holes);
            g.Filter.sharedMesh = farMesh; g.Renderer.sharedMaterial = mh;
            var hcut = tag == "camera" ? RenderCamera(g).Select(c => !Covered(c)).ToArray() : DrawPass(g, t, tag, tag == "UniversalForward" && IsBlended(sh));
            int h0 = hcut == null ? -1 : CountInDisc(g, hcut, new Vector2(0.5f, 0.5f), 0.3f), h63 = hcut == null ? -1 : CountInDisc(g, hcut, new Vector2(-0.5f, -0.5f), 0.35f);
            // values changed on a material already drawn (the runtime moves sliders on live material copies): the strip from 0.1 to
            // 0.25, hole 0 from radius 0.12 to 0.18
            var mu = NewMaterial(sh, tex); SetLook(mu, true, Strip(0.1f));
            g.Filter.sharedMesh = stripMesh; g.Renderer.sharedMaterial = mu;
            if (tag == "camera") RenderCamera(g); else DrawPass(g, t, tag, tag == "UniversalForward" && IsBlended(sh));
            SetLook(mu, true, Strip(0.25f));
            var ucut = tag == "camera" ? RenderCamera(g).Select(c => !Covered(c)).ToArray() : DrawPass(g, t, tag, tag == "UniversalForward" && IsBlended(sh));
            int upd = ucut == null ? -1 : ColumnRun(g, ucut, g.W / 2);
            var holes2 = (Vector4[])holes.Clone(); holes2[0] = new Vector4(0.5f, 0.5f, 0, 0.18f);
            SetLook(mh, true, holeValues, holes2);
            g.Filter.sharedMesh = farMesh; g.Renderer.sharedMaterial = mh;
            var uh = tag == "camera" ? RenderCamera(g).Select(c => !Covered(c)).ToArray() : DrawPass(g, t, tag, tag == "UniversalForward" && IsBlended(sh));
            int uh0 = uh == null ? -1 : CountInDisc(g, uh, new Vector2(0.5f, 0.5f), 0.3f);
            res[tag] = (strips[0], strips[1], h0, h63, upd, uh0);
        }
        return res;
    }

    /// <summary>The number of cut pixels in column i (the strip's width in pixels at the centre column).</summary>
    static int ColumnRun(Rig g, bool[] cut, int i)
    {
        int n = 0;
        for (int j = 0; j < g.H; j++) if (cut[j * g.W + i] && Mathf.Abs(PixelPoint(g, i, j).y) < 0.9f) n++;
        return n;
    }

    static int CountInDisc(Rig g, bool[] cut, Vector2 c, float r)
    {
        int n = 0;
        for (int j = 0; j < g.H; j++)
            for (int i = 0; i < g.W; i++)
                if (cut[j * g.W + i] && (PixelPoint(g, i, j) - c).sqrMagnitude <= r * r) n++;
        return n;
    }

    static void QL0(UniversalRenderPipelineAsset prod, string[] shaders)
    {
        var tex = Weave();
        const int W = 512, H = 512; const float ppu = 200f;   // 2.56 x 2.56 units at 200 px a unit (2 px a mm)
        var g = NewRig(W, H);
        View(g, ppu, Vector2.zero);
        var t = NewProbeTargets(W, H);
        try
        {
            double strip1 = 2 * 0.1 * ppu, strip2 = 2 * 0.25 * ppu, hole0 = Math.PI * 0.12 * 0.12 * ppu * ppu, hole63 = Math.PI * 0.2 * 0.2 * ppu * ppu, hole0b = Math.PI * 0.18 * 0.18 * ppu * ppu;
            Info($"expected: strip {F(strip1, "0")} px and {F(strip2, "0")} px wide at the centre column; holes 0 / 63: {F(hole0, "0")} / {F(hole63, "0")} px; after the update: strip {F(strip2, "0")} px, hole 0 {F(hole0b, "0")} px");
            var verdict = new Dictionary<string, bool>();
            foreach (var name in shaders)
            {
                var sh = Shader.Find(name);
                if (!sh) { Check("QL0 " + name, false, "shader not found"); continue; }
                bool mark = HasMark(sh, out var why);
                Info($"{name}: supported {sh.isSupported}, passes {sh.passCount}, form {(FormTwo(sh) ? 2 : 1)}, mark {(mark ? "declared, dynamic" : why)}, SRP Batcher before its first draw: {BatcherCode(sh)}");
                bool allOn = true;
                foreach (bool batcher in new[] { true, false })
                {
                    GraphicsSettings.useScriptableRenderPipelineBatching = batcher;
                    var rows = new List<string>();
                    bool ok = true;
                    foreach (var camera in new[] { true, false })
                        foreach (var kv in FormProbe(g, t, sh, tex, camera))
                        {
                            var (s1, s2, h0, h63, u, uh) = kv.Value;
                            bool good = Math.Abs(s1 - strip1) <= 2 && Math.Abs(s2 - strip2) <= 2 && Math.Abs(h0 - hole0) <= 0.05 * hole0 && Math.Abs(h63 - hole63) <= 0.05 * hole63
                                        && Math.Abs(u - strip2) <= 2 && Math.Abs(uh - hole0b) <= 0.05 * hole0b;
                            ok &= good;
                            rows.Add($"{kv.Key} strip {s1}/{s2} holes {h0}/{h63} update {u}/{uh}{(good ? "" : " (MISS)")}");
                        }
                    Info($"  SRP Batcher {(batcher ? "on " : "off")}: " + string.Join("; ", rows));
                    if (batcher) allOn = ok;
                }
                GraphicsSettings.useScriptableRenderPipelineBatching = true;
                string code = BatcherCode(sh);
                Info($"  SRP Batcher after the draws: {code}");
                verdict[name] = allOn && mark && code == "compatible";
                Check("QL0 " + name, true, $"report: values reach every pass with the SRP Batcher on: {allOn}; SRP-Batcher compatible: {code}; mark: {mark}");
            }
            // the identity of the unmarked path against today's shader on the same sheet (information; the acceptance reads S1 / S2)
            var today = Shader.Find("HS2Next/AIT Clothes True");
            if (today)
            {
                var far = Sheet(-1f, 1f, -1f, 1f, 0.13f, (x, y) => 1f);
                g.Filter.sharedMesh = far;
                g.Renderer.sharedMaterial = NewMaterial(today, tex);
                var a0 = RenderCamera(g);
                foreach (var name in shaders)
                {
                    var sh = Shader.Find(name);
                    if (!sh) continue;
                    var m = NewMaterial(sh, tex); SetLook(m, false, LookValues.Bold);
                    g.Renderer.sharedMaterial = m;
                    var a1 = RenderCamera(g);
                    var m2 = NewMaterial(sh, tex); SetLook(m2, true, LookValues.Bold);
                    g.Renderer.sharedMaterial = m2;
                    var a2 = RenderCamera(g);
                    int d1 = 0, d2 = 0, cov = 0;
                    for (int k = 0; k < a0.Length; k++) { if (a0[k] != a1[k]) d1++; if (a0[k] != a2[k]) d2++; if (Covered(a0[k])) cov++; }
                    Info($"identity (float target, camera render): {name} mark off vs today's AIT Clothes True: {d1} px differ; mark on, every pixel far: {d2} px; covered {cov} px");
                }
            }
            var form1Verdicts = verdict.Where(kv => !FormTwo(Shader.Find(kv.Key))).Select(kv => kv.Value).ToList();
            if (form1Verdicts.Count == 0) Info("QL0 reading: form 1 not measured (no form-1 shader among the probed shaders)");
            else Info($"QL0 reading: form 1 {(form1Verdicts.All(v => v) ? "HOLDS" : "DOES NOT HOLD")} over {form1Verdicts.Count} form-1 shader(s) (values of undeclared UnityPerMaterial members reach every pass with the SRP Batcher on and the shader is SRP-Batcher compatible)");
        }
        finally { t.Release(); GraphicsSettings.useScriptableRenderPipelineBatching = true; }
    }

    // ------------------------------------------------------------------------------------------------ API (information)

    static void MaterialApi()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        if (!sh) { Check("API", false, "shader not found"); return; }
        bool mark = HasMark(sh, out var why);
        Info($"AIT Clothes True: the mark {(mark ? "declared, dynamic" : why)}; form {(FormTwo(sh) ? 2 : 1)}; SRP Batcher {BatcherCode(sh)}");
        var holes = new[] { new Vector4(0.1f, 0.2f, 0.3f, 0.04f), new Vector4(-0.1f, 0.2f, 0, 0.05f) };
        var m = NewMaterial(sh, White); SetLook(m, true, LookValues.Bold, holes);
        string Vals(Material x)
        {
            var kw = new LocalKeyword(x.shader, Keyword);
            string arr;
            try { var a = new List<Vector4>(); x.GetVectorArray(HolesId, a); arr = a.Count == 0 ? "none" : $"{a.Count} entries, [1] = {a[Math.Min(1, a.Count - 1)]}"; }
            catch (Exception e) { arr = "throws " + e.GetType().Name; }
            return $"keyword {(kw.isValid && x.IsKeywordEnabled(kw))}, shaderKeywords [{string.Join(" ", x.shaderKeywords)}], Fray {x.GetVector(FrayId)}, Misc {x.GetVector(MiscId)}, holes {arr}";
        }
        Info("set on the material: " + Vals(m));
        var copy = Keep(new Material(m));
        Info("new Material(material): " + Vals(copy));
        var cp = Keep(new Material(sh)); cp.CopyPropertiesFromMaterial(m);
        Info("CopyPropertiesFromMaterial: " + Vals(cp));
        var cm = Keep(new Material(sh)); cm.CopyMatchingPropertiesFromMaterial(m);
        Info("CopyMatchingPropertiesFromMaterial: " + Vals(cm));
        var rk = Keep(new Material(sh)); rk.shaderKeywords = m.shaderKeywords;
        Info("new Material(shader) + shaderKeywords = the marked material's: " + Vals(rk));
        try { m.SetVectorArray(HolesId, new Vector4[8]); var a = new List<Vector4>(); m.GetVectorArray(HolesId, a); Info($"SetVectorArray with 8 entries after 64: reads back {a.Count} entries"); }
        catch (Exception e) { Info("SetVectorArray with 8 entries after 64 throws " + e.GetType().Name); }
        Check("API (information)", true, "see the lines above");
    }

    // ------------------------------------------------------------------------------------------------ ID: the unmarked path

    static int Bytes8(Color[] a, Color[] b)
    {
        int n = 0;
        byte Q(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(v)) * 255), 0, 255);
        for (int k = 0; k < a.Length; k++)
            if (Q(a[k].r) != Q(b[k].r) || Q(a[k].g) != Q(b[k].g) || Q(a[k].b) != Q(b[k].b)) n++;
        return n;
    }

    static int Floats(Color[] a, Color[] b, out float max)
    {
        int n = 0; max = 0;
        for (int k = 0; k < a.Length; k++)
        {
            float d = Mathf.Max(Mathf.Max(Mathf.Abs(a[k].r - b[k].r), Mathf.Abs(a[k].g - b[k].g)), Mathf.Max(Mathf.Abs(a[k].b - b[k].b), Mathf.Abs(a[k].a - b[k].a)));
            if (d > 0) { n++; max = Mathf.Max(max, d); }
        }
        return n;
    }

    static Color[] DrawPassColour(Rig g, ProbeTargets t, string tag, bool blended)
    {
        return DrawPass(g, t, tag, blended) == null ? null : ReadTarget(t.Color);
    }

    /// <summary>The shaders outside the 21 that share a family include (they compile today's code: no `HS2_TEAR_LOOK`).</summary>
    public static readonly string[] SharingShaders =
    {
        "HS2Next/AIT Item", "HS2Next/AIT Item Meka studio", "HS2Next/AIT Item studio", "HS2Next/Compatible/Hanmen/Item Cutoff (v0.9 copies)",
        "HS2Next/Compatible/Hanmen/Item Transparent", "HS2Next/Compatible/Disolve GDC", "HS2Next/Compatible/hooh/StudioItemStandard",
        "HS2Next/Compatible/hooh/Accessory/RMA/Cutout", "HS2Next/Compatible/hooh/Accessory/RMA/Opqaue",
    };

    static string PropList(Shader sh) =>
        string.Join(";", Enumerable.Range(0, sh.GetPropertyCount()).Select(i => sh.GetPropertyName(i) + ":" + sh.GetPropertyType(i) + ":" + (int)sh.GetPropertyFlags(i)));

    /// <summary>Today's programs against the new ones on the swatch. Not reversed: the product shaders are today's and the probe copies
    /// (prefix) carry the new code. Reversed (-idreverse, with the set in the tree): the product shaders carry the new code and the probe
    /// copies are today's; the shaders outside the 21 that share a family include are compared too (QL outside: no tear property, no
    /// mark, today's property list, today's pixels).</summary>
    static void Identity(string prefix, bool reverse)
    {
        var tex = Weave();
        const int W = 512, H = 512; const float ppu = 240f;
        var g = NewRig(W, H);
        View(g, ppu, Vector2.zero);
        var t = NewProbeTargets(W, H);
        g.Filter.sharedMesh = Sheet(-1f, 1f, -1f, 1f, 0.13f, (x, y) => 1f);
        var far = Enumerable.Range(0, 16).Select(k => new Vector4(50 + k, 50, 50, 0.02f)).ToArray();
        try
        {
            Info(reverse ? $"today's programs = the copies {prefix}/..., the new ones = the product shaders" : $"today's programs = the product shaders, the new ones = the copies {prefix}/...");
            foreach (var name in reverse ? MarkedShaders.Concat(SharingShaders) : MarkedShaders)
            {
                var product = Shader.Find(name);
                var copy = Shader.Find(prefix + name.Substring("HS2Next".Length));
                var today = reverse ? copy : product;
                var probe = reverse ? product : copy;
                if (!today || !probe) { Check("ID " + name, false, $"today's {(bool)today}, the new {(bool)probe}"); continue; }
                bool outside = !MarkedShaders.Contains(name);
                if (outside)
                {
                    var tearProps = Enumerable.Range(0, probe.GetPropertyCount()).Select(probe.GetPropertyName).Where(TearLookNames.IsProperty).ToList();
                    bool kw = new LocalKeyword(probe, Keyword).isValid;
                    bool sameList = PropList(probe) == PropList(today);
                    Check("QL outside the 21: " + name, tearProps.Count == 0 && !kw && sameList && probe.passCount == today.passCount,
                        $"tear properties {tearProps.Count}, the mark declared {kw}, property list equal to today's {sameList} ({probe.GetPropertyCount()} properties), passes {probe.passCount} / {today.passCount}");
                }
                bool blended = IsBlended(today);
                var m0 = NewMaterial(today, tex);
                var m1 = NewMaterial(probe, tex); SetLook(m1, false, LookValues.Bold, far);
                var m2 = NewMaterial(probe, tex); SetLook(m2, true, LookValues.Bold, far);
                g.Renderer.sharedMaterial = m0; var a0 = RenderCamera(g);
                g.Renderer.sharedMaterial = m1; var a1 = RenderCamera(g);
                g.Renderer.sharedMaterial = m2; var a2 = RenderCamera(g);
                g.Renderer.sharedMaterial = m0; var a3 = RenderCamera(g);
                int cov = a0.Count(Covered);
                int f1 = Floats(a0, a1, out var x1), f2 = Floats(a0, a2, out var x2), f3 = Floats(a0, a3, out _);
                int b1 = Bytes8(a0, a1), b2 = Bytes8(a0, a2);
                var passes = new List<string>(); int passBad = 0;
                foreach (var tag in PassTags.Where(p => HasPass(today, p)))
                {
                    bool bl = blended && tag == "UniversalForward";
                    g.Renderer.sharedMaterial = m0; var c0 = DrawPassColour(g, t, tag, bl);
                    g.Renderer.sharedMaterial = m1; var c1 = DrawPassColour(g, t, tag, bl);
                    g.Renderer.sharedMaterial = m2; var c2 = DrawPassColour(g, t, tag, bl);
                    if (c0 == null || c1 == null || c2 == null) { passes.Add(tag + " not drawn"); passBad++; continue; }
                    int p1 = Floats(c0, c1, out var y1), p2 = Floats(c0, c2, out var y2);
                    int q1 = tag == "UniversalForward" ? Bytes8(c0, c1) : p1, q2 = tag == "UniversalForward" ? Bytes8(c0, c2) : p2;
                    if (q1 != 0 || q2 != 0) passBad++;
                    passes.Add($"{tag} {p1}/{p2}" + (p1 + p2 > 0 ? $" (max {y1:G3}/{y2:G3}; 8 bit {q1}/{q2})" : ""));
                }
                // outside the 21 the program is today's: float-exact in the camera and in every pass
                if (outside) { passBad += passes.Count(x => !x.EndsWith(" 0/0")); b1 += f1; b2 += f2; }
                // the SRP Batcher's verdict after the draws, today's against the new (the shaders stay as compatible as they were)
                string bt = BatcherCode(today), bn = BatcherCode(probe);
                Check("ID " + name, b1 == 0 && b2 == 0 && f3 == 0 && cov > 1000 && passBad == 0 && bt == bn,
                    $"[8 bit decides; float differences are information, SPEC 7.6] SRP Batcher today {bt}, new {bn}; covered {cov} px; camera colour, float: off {f1} px{(f1 > 0 ? $" (max {x1:G3})" : "")}, on far {f2} px{(f2 > 0 ? $" (max {x2:G3})" : "")}, repeat {f3}; 8 bit: off {b1}, on far {b2}; passes alone, float px off/on-far: {string.Join(", ", passes)}");
            }
        }
        finally { t.Release(); }
    }

    // ------------------------------------------------------------------------------------------------ the torn swatch

    static readonly Vector2[] Slit = { new Vector2(-0.75f, 0.35f), new Vector2(-0.3f, 0.1f), new Vector2(0.15f, -0.05f), new Vector2(0.35f, -0.4f) };
    static readonly Vector2 HoleC = new Vector2(0.45f, 0.5f);
    const float HoleR = 0.2f;

    /// <summary>The distance to the swatch's tears: the slit's polyline, the hole's rim (negative inside) and the bottom lip y = -1.</summary>
    static float TornDistance(float x, float y)
    {
        var p = new Vector2(x, y);
        float d = Mathf.Min(1f, y + 1f);
        for (int i = 0; i + 1 < Slit.Length; i++) d = Mathf.Min(d, SegDist(p, Slit[i], Slit[i + 1]));
        d = Mathf.Min(d, (p - HoleC).magnitude - HoleR);
        return Mathf.Min(d, 1f);
    }

    static Mesh TornSheet() => Sheet(-1f, 1f, -1f, 1f, 0.02f, TornDistance, 0f);

    static readonly Vector4[] SwatchHoles =
    {
        new Vector4(-0.55f, -0.6f, 0, 0.05f), new Vector4(-0.3f, -0.7f, 0, 0.03f), new Vector4(0.6f, -0.3f, 0, 0.05f), new Vector4(0.75f, 0.0f, 0, 0.025f),
    };

    // ------------------------------------------------------------------------------------------------ QL1, QL2: one cut-out

    static void QL1()
    {
        var tex = Weave();
        const int W = 768, H = 768; const float ppu = 360f;
        var g = NewRig(W, H);
        View(g, ppu, Vector2.zero);
        var t = NewProbeTargets(W, H);
        var mesh = TornSheet();
        g.Filter.sharedMesh = mesh;
        try
        {
            foreach (var name in MarkedShaders)
            {
                var sh = Shader.Find(name);
                if (!sh) { Check("QL1 " + name, false, "shader not found"); continue; }
                if (!HasMark(sh, out var why)) { Check("QL1 " + name, false, why); continue; }
                if (IsBlended(sh)) continue;   // the nine blended shaders: QL2
                var off = NewMaterial(sh, tex); SetLook(off, false, LookValues.Bold, SwatchHoles);
                var on = NewMaterial(sh, tex); SetLook(on, true, LookValues.Bold, SwatchHoles);
                var cuts = new Dictionary<string, bool[]>();
                var offCuts = new Dictionary<string, bool[]>();
                foreach (var tag in PassTags.Where(p => HasPass(sh, p)))
                {
                    g.Renderer.sharedMaterial = on; cuts[tag] = DrawPass(g, t, tag, false);
                    g.Renderer.sharedMaterial = off; offCuts[tag] = DrawPass(g, t, tag, false);
                }
                var fl = cuts["UniversalForward"]; var flOff = offCuts["UniversalForward"];
                if (fl == null || flOff == null) { Check("QL1 " + name, false, "the probe did not run"); continue; }
                int look = 0; for (int k = 0; k < fl.Length; k++) if (fl[k] && !flOff[k]) look++;
                var parts = new List<string>(); bool same = true;
                foreach (var tag in new[] { "DepthOnly", "DepthNormals", "MotionVectors" })
                {
                    if (!cuts.TryGetValue(tag, out var c) || c == null) { parts.Add(tag + " missing"); same = false; continue; }
                    int d = Diff(fl, c); same &= d == 0; parts.Add($"{tag} {d} px differ");
                }
                string sc = cuts.TryGetValue("ShadowCaster", out var scCut) && scCut != null ? $"; ShadowCaster drawn from the camera {Diff(fl, scCut)} px differ (QL3's)" : "";
                Check("QL1 " + name, same && look >= 1000,
                    $"cut px {Count(fl)} (by the look {look}, look off {Count(flOff)}); vs the colour pass: {string.Join(", ", parts)}{sc}");
            }
        }
        finally { t.Release(); }
    }

    static void QL2()
    {
        var tex = Weave();
        const int W = 768, H = 768; const float ppu = 360f;
        var g = NewRig(W, H);
        View(g, ppu, Vector2.zero);
        var t = NewProbeTargets(W, H);
        g.Filter.sharedMesh = TornSheet();
        try
        {
            var opaque = Shader.Find("HS2Next/AIT Clothes True");
            var blended = Shader.Find("HS2Next/AIT Clothes Alpha True");
            if (!opaque || !blended) { Check("QL2", false, "shaders not found"); return; }
            var mo = NewMaterial(opaque, tex); SetLook(mo, true, LookValues.Bold, SwatchHoles);
            var mb = NewMaterial(blended, tex); SetLook(mb, true, LookValues.Bold, SwatchHoles);
            var mbOff = NewMaterial(blended, tex); SetLook(mbOff, false, LookValues.Bold, SwatchHoles);
            g.Renderer.sharedMaterial = mo; var co = DrawPass(g, t, "UniversalForward", false);
            g.Renderer.sharedMaterial = mb; var cb = DrawPass(g, t, "UniversalForward", true);
            var sb2 = DrawPass(g, t, "ShadowCaster", false);
            g.Renderer.sharedMaterial = mbOff; var cbOff = DrawPass(g, t, "UniversalForward", true);
            if (co == null || cb == null || sb2 == null || cbOff == null) { Check("QL2", false, "the probe did not run"); return; }
            int look = 0; for (int k = 0; k < cb.Length; k++) if (cb[k] && !cbOff[k]) look++;
            Check("QL2 AIT Clothes Alpha True vs AIT Clothes True, colour pass", Diff(co, cb) == 0 && look >= 1000, $"{Diff(co, cb)} px differ; cut px {Count(cb)} (by the look {look})");
            Check("QL2 AIT Clothes Alpha True's shadow caster clips them", Diff(cb, sb2) == 0, $"{Diff(cb, sb2)} px differ between its colour and its shadow caster (drawn from the camera)");
            // every blended shader of the 21 (render queue > 2500): its passes, each drawn alone, against its colour pass and the opaque's
            foreach (var name in MarkedShaders)
            {
                var sh = Shader.Find(name);
                if (!sh || !IsBlended(sh)) continue;
                var m = NewMaterial(sh, tex); SetLook(m, true, LookValues.Bold, SwatchHoles);
                g.Renderer.sharedMaterial = m;
                var c = DrawPass(g, t, "UniversalForward", true);
                var present = PassTags.Where(pt => HasPass(sh, pt)).ToList();
                var parts = new List<string>(); bool ok = c != null && Diff(co, c) == 0;
                foreach (var pt in present.Where(pt => pt != "UniversalForward"))
                {
                    var x = DrawPass(g, t, pt, false);
                    int d = x == null ? -1 : Diff(c, x);
                    ok &= d == 0;
                    parts.Add($"{pt} {d} px differ");
                }
                Check($"QL2 {name} (passes {string.Join(", ", present)}): each pass alone cuts the colour pass's pixels",
                    ok, $"colour cut {(c == null ? -1 : Count(c))} px, vs the opaque colour pass {(c == null ? -1 : Diff(co, c))} px differ; {string.Join(", ", parts)}");
            }
        }
        finally { t.Release(); }
    }

    // ------------------------------------------------------------------------------------------------ QL3: the shadow map

    static void QL3(UniversalRenderPipelineAsset prod)
    {
        var tex = Weave();
        const int W = 768, H = 768; const float ppu = 360f;
        prod.shadowDistance = 6f; prod.shadowCascadeCount = 1;
        var g = NewRig(W, H, true);
        View(g, ppu, Vector2.zero);
        var t = NewProbeTargets(W, H);
        var mesh = TornSheet();
        g.Filter.sharedMesh = mesh;
        // the receiver: a URP/Lit plane 0.5 units behind the sheet
        var recv = Keep(new GameObject("receiver") { layer = Layer });
        recv.transform.SetParent(g.Root.transform, false);
        recv.transform.localPosition = new Vector3(0, 0, 0.5f); recv.transform.localScale = new Vector3(4, 4, 1);
        recv.AddComponent<MeshFilter>().sharedMesh = g.Quad;
        var rr = recv.AddComponent<MeshRenderer>();
        var lit = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
        lit.SetColor("_BaseColor", Color.white); lit.SetFloat("_Smoothness", 0);
        rr.sharedMaterial = lit; rr.receiveShadows = true; rr.shadowCastingMode = ShadowCastingMode.Off;
        try
        {
            var sh = Shader.Find("HS2Next/AIT Clothes True");
            var on = NewMaterial(sh, tex); SetLook(on, true, LookValues.Bold, SwatchHoles);
            var off = NewMaterial(sh, tex); SetLook(off, false, LookValues.Bold, SwatchHoles);
            // the colour pass's cut, the receiver hidden
            rr.enabled = false;
            g.Renderer.sharedMaterial = on; var fl = DrawPass(g, t, "UniversalForward", false); var sc = DrawPass(g, t, "ShadowCaster", false);
            g.Renderer.sharedMaterial = off; var flOff = DrawPass(g, t, "UniversalForward", false);
            // the shadow on the receiver: the sheet casts only
            rr.enabled = true; g.Renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            g.Renderer.sharedMaterial = on; var litOn = RenderCamera(g);
            g.Renderer.sharedMaterial = off; var litOff = RenderCamera(g);
            g.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (fl == null || sc == null || flOff == null) { Check("QL3", false, "the probe did not run"); return; }
            // lit = brighter than the shadowed receiver's level: the receiver's own luminance split at its midpoint
            float[] lum = litOn.Select(c => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b).ToArray();
            float[] lumOff = litOff.Select(c => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b).ToArray();
            var sorted = lumOff.OrderBy(v => v).ToArray();
            float lo = sorted[sorted.Length / 20], hi = sorted[sorted.Length - 1 - sorted.Length / 20];
            float mid = 0.5f * (hi + lo);
            Info($"receiver luminance: shadowed about {lo:0.####}, lit about {hi:0.####}");
            var sun = lum.Select(v => v > mid).ToArray(); var sunOff = lumOff.Select(v => v > mid).ToArray();
            // the sheet's footprint (look off): pixels shadowed with the look off; the look's cut inside it
            var inside = sunOff.Select(s => !s).ToArray();
            int texelPx = Mathf.CeilToInt(2f * prod.shadowDistance / prod.mainLightShadowmapResolution * ppu);
            int cutOn = 0, litWhereCut = 0, falseLit = 0, missed = 0, offCut = 0;
            var lookCut = new bool[fl.Length];
            for (int k = 0; k < fl.Length; k++) { lookCut[k] = fl[k] && !flOff[k]; if (inside[k] && sun[k]) cutOn++; if (inside[k] && sunOff[k]) offCut++; }
            var near = Dilate(g, lookCut, texelPx + 1);
            var sunIn = new bool[fl.Length];
            for (int k = 0; k < fl.Length; k++) sunIn[k] = inside[k] && sun[k];
            var nearSun = Dilate(g, sunIn, texelPx + 1);
            for (int k = 0; k < fl.Length; k++)
            {
                if (sunIn[k] && !near[k]) falseLit++;
                if (lookCut[k] && !nearSun[k] && inside[k]) missed++;
                if (sunIn[k] && lookCut[k]) litWhereCut++;
            }
            Info($"shadow map: distance {prod.shadowDistance}, resolution {prod.mainLightShadowmapResolution}, one cascade; texel about {texelPx} px at {ppu} px a unit (upper bound from the distance)");
            Check("QL3 the receiver is lit where the colour pass cut (within one texel)", cutOn > 500 && falseLit == 0 && missed <= Count(lookCut) / 50,
                $"lit px inside the sheet {cutOn} (look off {offCut}); lit px farther than a texel from the look's cut {falseLit}; look-cut px farther than a texel from a lit px {missed} of {Count(lookCut)}");
            Check("QL3 the shadow caster drawn alone cuts the colour pass's pixels", Diff(fl, sc) == 0, $"{Diff(fl, sc)} px differ (cut px {Count(fl)})");
        }
        finally { t.Release(); }
    }

    static bool[] Dilate(Rig g, bool[] m, int r)
    {
        var o = new bool[m.Length];
        for (int j = 0; j < g.H; j++)
            for (int i = 0; i < g.W; i++)
            {
                if (!m[j * g.W + i]) continue;
                for (int dj = -r; dj <= r; dj++)
                    for (int di = -r; di <= r; di++)
                    {
                        int x = i + di, y = j + dj;
                        if (x >= 0 && y >= 0 && x < g.W && y < g.H) o[y * g.W + x] = true;
                    }
            }
        return o;
    }

    // ------------------------------------------------------------------------------------------------ QL4: the camera's depth texture

    static void QL4()
    {
        var tex = Weave();
        const int W = 768, H = 768; const float ppu = 360f;
        var g = NewRig(W, H);
        View(g, ppu, Vector2.zero);
        var t = NewProbeTargets(W, H, true);
        g.Filter.sharedMesh = TornSheet();
        var wall = Keep(new GameObject("wall") { layer = Layer });
        wall.transform.SetParent(g.Root.transform, false);
        wall.transform.localPosition = new Vector3(0, 0, 1f); wall.transform.localScale = new Vector3(4, 4, 1);
        wall.AddComponent<MeshFilter>().sharedMesh = g.Quad;
        wall.AddComponent<MeshRenderer>().sharedMaterial = g.WallMat;
        try
        {
            var sh = Shader.Find("HS2Next/AIT Clothes True");
            var on = NewMaterial(sh, tex); SetLook(on, true, LookValues.Bold, SwatchHoles);
            var off = NewMaterial(sh, tex); SetLook(off, false, LookValues.Bold, SwatchHoles);
            float[] Depth(Material m, out Color[] col)
            {
                g.Renderer.sharedMaterial = m;
                probePass = new PassProbe { CameraDepthCopy = t.HCamDepth };
                probeCamera = g.Cam;
                try { col = RenderCamera(g); } finally { probePass?.Dispose(); probePass = null; probeCamera = null; }
                return ReadTarget(t.CamDepth).Select(c => c.r).ToArray();
            }
            var dOn = Depth(on, out var cOn); var dOff = Depth(off, out var cOff);
            bool IsWall(Color c) => IsBackstop(c);
            // the wall's depth: the most common depth where the camera sees only the wall with the look off
            var wallDepths = dOff.Where((d, k) => IsWall(cOff[k])).ToArray();
            if (wallDepths.Length == 0) { Check("QL4", false, "the wall is not seen"); return; }
            float wd = wallDepths.GroupBy(d => d).OrderByDescending(x => x.Count()).First().Key;
            // orientation of the copy against the camera's colour: pick the one that agrees
            int agreeDirect = 0, agreeFlip = 0;
            for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
            {
                bool w = IsWall(cOff[j * W + i]);
                if (w == (dOff[j * W + i] == wd)) agreeDirect++;
                if (w == (dOff[(H - 1 - j) * W + i] == wd)) agreeFlip++;
            }
            bool flip = agreeFlip > agreeDirect;
            int cut = 0, wallAtCut = 0, sheetAtKept = 0, kept = 0;
            for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
            {
                int k = j * W + i, kd = (flip ? H - 1 - j : j) * W + i;
                bool lookCut = IsWall(cOn[k]) && !IsWall(cOff[k]);
                if (lookCut) { cut++; if (Mathf.Abs(dOn[kd] - wd) <= 1e-6f) wallAtCut++; }
                else if (!IsWall(cOn[k])) { kept++; if (Mathf.Abs(dOn[kd] - wd) > 1e-6f) sheetAtKept++; }
            }
            Info($"wall depth {wd:R} ({wallDepths.Length} px), copy {(flip ? "flipped" : "direct")} against the colour ({agreeDirect} / {agreeFlip} px agree)");
            Check("QL4 _CameraDepthTexture holds the wall's depth at the pixels the look cut", cut > 0 && wallAtCut == cut && sheetAtKept == kept,
                $"look-cut px {cut}: wall depth at {wallAtCut}; kept sheet px {kept}: the sheet's depth at {sheetAtKept}");
        }
        finally { t.Release(); }
    }

    // ------------------------------------------------------------------------------------------------ QL9 (form 2 only)

    static void QL9()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        if (!sh || !FormTwo(sh)) { Info("form 1 is in use: QL9 does not apply"); Check("QL9", true, "not applicable (form 1)"); return; }
        var missing = MarkedShaders.Concat(new[] { FilmShader }).Where(n => { var s = Shader.Find(n); return !s || s.FindPropertyIndex("_HS2TearFray") < 0 || !FormTwo(s); }).ToArray();
        Check("QL9 the hidden properties exist on the 21 and the film", missing.Length == 0, missing.Length == 0 ? "22 shaders" : "missing on " + string.Join(", ", missing));
    }

    // ------------------------------------------------------------------------------------------------ QLE: no material edit stores the look

    static void LookEdits()
    {
        var h = MaterialEditTest.NewHost();
        try
        {
            string key = MaterialEditTest.LoadTarget(h);
            var ctx = MaterialEditTest.Ctx(h, key);
            int kind = -1; Material m = null;
            for (int k = 0; k < 8 && m == null; k++)
            {
                if (!ctx.Clothes[k]) continue;
                foreach (var r in ctx.Clothes[k].GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var x in r.sharedMaterials)
                        if (x && x.shader && HasMark(x.shader, out _)) { m = x; kind = k; break; }
                    if (m) break;
                }
            }
            if (!m) { Check("QLE", false, "no garment of the target draws one of the 21"); return; }
            string mat = HS2Next.Chara.Ext.MaterialEditorApplier.Fmt(m.name);
            var t = MaterialEditTest.ClothesTarget(kind);
            var kw = new LocalKeyword(m.shader, Keyword);
            m.SetKeyword(kw, true);   // the mark as the cloth runtime sets it
            int before = t.List(MaterialEditTest.Stored(h, key))?.Count ?? 0;
            var opts = new ExecuteOptions { Source = CommandSource.User, Label = "Material edit" };
            var r1 = h.App.Ops.SetMaterial(MaterialEditTarget.Clothes(key, kind), MaterialEditRequest.Keyword(mat, Keyword.Substring(1), false), opts);
            var r2 = h.App.Ops.SetMaterial(MaterialEditTarget.Clothes(key, kind), MaterialEditRequest.Float(mat, "HS2TearFray", 1f), opts);
            string img = MaterialEditTest.TestImage(h, new Color(0.5f, 0.5f, 0.5f, 1f));   // an 8 x 8 grey (synthetic)
            var r3 = h.App.Ops.SetMaterial(MaterialEditTarget.Clothes(key, kind), MaterialEditRequest.Texture(mat, "HS2TearHoleTex").WithImage(img), opts);
            h.Rt.ApplyNow();
            int after = t.List(MaterialEditTest.Stored(h, key))?.Count ?? 0;
            bool said = !r1.Ok && (r1.Message ?? "").Contains("the tear look is set by cloth.look") && !r2.Ok && (r2.Message ?? "").Contains("the tear look is set by cloth.look")
                        && !r3.Ok && (r3.Message ?? "").Contains("the tear look is set by cloth.look");
            Check($"QLE the material op refuses the mark and a look property on {m.shader.name} ({mat})", said && after == before && m && m.IsKeywordEnabled(kw),
                $"keyword: {r1.Code} \"{r1.Message}\"; property _HS2TearFray: {r2.Code} \"{r2.Message}\"; texture _HS2TearHoleTex with an image: {r3.Code} \"{r3.Message}\"; the edit list {before} -> {after}; the mark still on {(m && m.IsKeywordEnabled(kw))}");
            // a hand-made item naming the mark, written into the appearance array (as a file could hold it) and applied
            var list = new List<MaterialOverride>(t.List(MaterialEditTest.Stored(h, key)) ?? new List<MaterialOverride>())
            {
                new MeKeyword { Material = mat, Property = Keyword.Substring(1), Value = true, Original = false },
            };
            MaterialEditTest.SetArray(h, key, t, list, "QLE a hand-made item naming the mark");
            h.Rt.ApplyNow();
            var ctx2 = MaterialEditTest.Ctx(h, key);
            Material now = null;
            foreach (var r in ctx2.Clothes[kind] ? ctx2.Clothes[kind].GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>())
                foreach (var x in r.sharedMaterials) if (x && HS2Next.Chara.Ext.MaterialEditorApplier.Fmt(x.name) == mat) now = x;
            bool stored = t.List(MaterialEditTest.Stored(h, key))?.OfType<MeKeyword>().Any(x => x.Property == Keyword.Substring(1)) == true;
            bool rebuilt = now != m;
            bool markNow = now && now.IsKeywordEnabled(new LocalKeyword(now.shader, Keyword));
            Check("QLE a hand-made edit item naming the mark is skipped when applied", now && stored && (rebuilt ? !markNow : markNow),
                $"item stored {stored}; the material {(rebuilt ? "rebuilt (a new copy: the item would have set the mark)" : "the same copy (the cloth runtime's mark stays)")}; the mark now {markNow}");
        }
        finally { h.Dispose(); }
    }

    // ------------------------------------------------------------------------------------------------ the look's numbers (QF)

    /// <summary>A straight lip along y = 0 (the sheet over y >= 0, d = y), cut and lit pixels per tile of a camera moving along x.</summary>
    static int lipReads, lipCrowded;

    sealed class LipShot
    {
        public int W, H; public float Ppu; public List<Color[]> Tiles = new List<Color[]>(); public List<Vector2> Centres = new List<Vector2>();
    }

    static LipShot Lip(Shader sh, Texture tex, bool on, LookValues v, float ppu, int tiles, int w = 1024, int h = 1024, float lipRow = 32, Vector2 shift = default, bool baseWhite = false)
    {
        float tileW = w / ppu, viewH = h / ppu;
        float x0 = -0.5f, x1 = x0 + tiles * tileW + 1f, yTop = Mathf.Max(4 * v.Reach + 0.2f, viewH);
        var mesh = Sheet(x0, x1, 0f, yTop, Mathf.Max(0.13f, (x1 - x0) / 2000f), (x, y) => y);
        var g = NewRig(w, h);
        g.Filter.sharedMesh = mesh;
        var m = NewMaterial(sh, tex); SetLook(m, on, v);
        if (baseWhite && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        g.Renderer.sharedMaterial = m;
        var shot = new LipShot { W = w, H = h, Ppu = ppu };
        lipReads++;
        int alive = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r && r.enabled && r.gameObject.activeInHierarchy && r.gameObject.layer == Layer);
        if (alive != 1) { lipCrowded++; Info($"lip harness: {alive} renderers alive in the swatch layer (the rig's own sheet only expected)"); }
        for (int k = 0; k < tiles; k++)
        {
            // the lip at a pixel boundary lipRow rows above the bottom (plus a shift in pixels)
            var c = new Vector2(k * tileW + w * 0.5f / ppu + shift.x / ppu, (h * 0.5f - lipRow) / ppu + shift.y / ppu);
            View(g, ppu, c);
            shot.Tiles.Add(RenderCamera(g)); shot.Centres.Add(c);
        }
        // the rig goes before the next lip: every rig sits at the same place, and a live sheet would draw into the next one's frame
        g.Cam.targetTexture = null;
        Object.DestroyImmediate(g.Root);
        return shot;
    }

    static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

    /// <summary>Pixels of a lip shot with their distance y from the lip (pixel centres), column ids running over the tiles.</summary>
    static IEnumerable<(int col, float y, Color c)> LipPixels(LipShot s)
    {
        for (int k = 0; k < s.Tiles.Count; k++)
        {
            var px = s.Tiles[k]; var c = s.Centres[k];
            for (int j = 0; j < s.H; j++)
            {
                float y = c.y + (j + 0.5f - s.H * 0.5f) / s.Ppu;
                for (int i = 0; i < s.W; i++) yield return (k * s.W + i, y, px[j * s.W + i]);
            }
        }
    }

    static double Smoothstep(double a, double b, double x) { double t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }

    /// <summary>SPEC 7.3 step 8's printed cover, without the tapered ends (information beside the closed form since the lead's ruling).</summary>
    static double CoverSpec(LookValues v, double e) => v.Threads * 0.55 * Math.Max(0, Math.Min(1, e / Math.Max(v.FrayWidth * v.ThreadLength, 1e-6)));

    /// <summary>The cover of HS2TearCover (step 8 = step 7's expectation, the lead's ruling of 2026-11-12): threads x 0.55 x the mean width
    /// factor lerp(0.3, 1, saturate(tip / 0.35 fray)) over the loose ends uniform in [0, fray x spread).</summary>
    static double Cover(LookValues v, double e)
    {
        double x = e / Math.Max(v.FrayWidth, 1e-6), L = v.ThreadLength;
        if (L < 1e-3) return v.Threads * 0.55 * (0.3 + 0.7 * Math.Max(0, Math.Min(1, x / 0.35)));
        double G(double t) => t <= 0.35 ? 0.3 * t + t * t : t - 0.1225;
        return v.Threads * 0.55 * (G(x) - G(x - Math.Min(x, L))) / L;
    }

    static void QF1()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        var tex = Weave();
        foreach (var preset in new[] { ("Bold", LookValues.Bold), ("Fine", LookValues.Fine) })
        {
            var v = preset.Item2; v.Ragged = 0;   // a straight solid edge: e = the distance from the lip
            const float ppu = 800f;
            var on = Lip(sh, tex, true, v, ppu, 8);
            var off = Lip(sh, tex, false, v, ppu, 1);
            var bins = new double[10]; var kept = new double[10]; var expect = new double[10]; var taper = new double[10];
            foreach (var (col, y, c) in LipPixels(on))
            {
                if (y <= 0 || y >= v.FrayWidth) continue;
                double r = y / v.FrayWidth; int b = (int)Math.Round(r * 10);
                if (b < 1 || b > 9) continue;
                bins[b]++; if (Covered(c)) kept[b]++; expect[b] += Cover(v, y); taper[b] += CoverSpec(v, y);
            }
            var offKept = new double[10]; var offN = new double[10];
            foreach (var (col, y, c) in LipPixels(off))
            {
                if (y <= 0 || y >= v.FrayWidth) continue;
                int b = (int)Math.Round(y / v.FrayWidth * 10);
                if (b < 1 || b > 9) continue;
                offN[b]++; if (Covered(c)) offKept[b]++;
            }
            var rows = new List<string>(); bool ok = true, offOk = true;
            for (int b = 1; b <= 9; b++)
            {
                double share = kept[b] / Math.Max(1, bins[b]), ex = expect[b] / Math.Max(1, bins[b]), tp = taper[b] / Math.Max(1, bins[b]);
                ok &= Math.Abs(share - ex) <= 0.08 && bins[b] > 0;
                offOk &= offN[b] > 0 && offKept[b] == offN[b];
                rows.Add($"{b / 10.0:0.0}: {F(share, "0.000")} (bar {F(ex, "0.000")}, the spec's untapered {F(tp, "0.000")}, n {bins[b]})");
            }
            Check($"QF1 {preset.Item1} fringe coverage by edge distance (8 px a mm, raggedness 0; bins of e / fray width)", ok && offOk,
                string.Join("; ", rows) + $"; look off: every bin 1.0 {offOk}");
        }
    }

    /// <summary>The fBm of HS2NextTearLook.hlsl on the CPU (float arithmetic as the shader's), for the noise's own deviation.</summary>
    static uint3x Pcg3d(uint x, uint y, uint z)
    {
        unchecked
        {
            x = x * 1664525u + 1013904223u; y = y * 1664525u + 1013904223u; z = z * 1664525u + 1013904223u;
            x += y * z; y += z * x; z += x * y;
            x ^= x >> 16; y ^= y >> 16; z ^= z >> 16;
            x += y * z; y += z * x; z += x * y;
            return new uint3x(x, y, z);
        }
    }

    struct uint3x { public uint X, Y, Z; public uint3x(uint x, uint y, uint z) { X = x; Y = y; Z = z; } }

    static float Lattice(int i, int j, int k) => (Pcg3d(unchecked((uint)i), unchecked((uint)j), unchecked((uint)k)).X >> 8) * (1f / 16777216f);

    static float Fade(float f) => f * f * f * (f * (f * 6 - 15) + 10);

    static float ValueNoise(float x, float y, float z)
    {
        float fx = Mathf.Floor(x), fy = Mathf.Floor(y), fz = Mathf.Floor(z);
        int i = (int)fx, j = (int)fy, k = (int)fz;
        float ux = Fade(x - fx), uy = Fade(y - fy), uz = Fade(z - fz);
        float a = Mathf.Lerp(Mathf.Lerp(Lattice(i, j, k), Lattice(i + 1, j, k), ux), Mathf.Lerp(Lattice(i, j + 1, k), Lattice(i + 1, j + 1, k), ux), uy);
        float b = Mathf.Lerp(Mathf.Lerp(Lattice(i, j, k + 1), Lattice(i + 1, j, k + 1), ux), Mathf.Lerp(Lattice(i, j + 1, k + 1), Lattice(i + 1, j + 1, k + 1), ux), uy);
        return Mathf.Lerp(a, b, uz) * 2 - 1;
    }

    public static float Fbm(float x, float y, float z)
    {
        float s = 0, a = 0.5f;
        for (int k = 0; k < 3; k++) { s += a * ValueNoise(x, y, z); x = x * 2.17f + 17.3f; y = y * 2.17f + 5.1f; z = z * 2.17f + 11.7f; a *= 0.5f; }
        return s / 0.875f;
    }

    static double StdDev(IEnumerable<double> xs) { var a = xs.ToArray(); double m = a.Average(); return Math.Sqrt(a.Sum(v => (v - m) * (v - m)) / Math.Max(1, a.Length - 1)); }

    /// <summary>Per column of a lip shot, the solid edge: the distance from the lip of the first kept pixel above the last cut one
    /// (columns with no cut pixel give 0), in pixels; and the count of cut pixels above the lip.</summary>
    static (double[] edge, double[] zone) SolidEdge(LipShot s, double maxPx)
    {
        int cols = s.Tiles.Count * s.W;
        var edge = new double[cols]; var zone = new double[cols];
        foreach (var (col, y, c) in LipPixels(s))
        {
            if (y <= 0) continue;
            double py = y * s.Ppu;
            if (py > maxPx) continue;
            if (!Covered(c)) { zone[col]++; edge[col] = Math.Max(edge[col], py + 0.5); }
        }
        return (edge, zone);
    }

    static void QF2()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        var tex = Weave();
        // the noise's own deviation over 10^6 samples: in the swatch's plane (z = 0, as its edge samples it) and in 3D
        var rng = new System.Random(73);
        double s1 = 0, s2 = 0, t1 = 0, t2 = 0; const int N = 1000000;
        var bold = LookValues.Bold;
        for (int k = 0; k < N; k++)
        {
            float x = (float)(rng.NextDouble() * 200 - 100), y = (float)(rng.NextDouble() * 200 - 100), z = (float)(rng.NextDouble() * 200 - 100);
            double a = Fbm(x + bold.SeedOffset, y + bold.SeedOffset, bold.SeedOffset), b = Fbm(x, y, z);
            s1 += a; s2 += a * a; t1 += b; t2 += b * b;
        }
        double sigmaPlane = Math.Sqrt(s2 / N - (s1 / N) * (s1 / N)), sigma3d = Math.Sqrt(t2 / N - (t1 / N) * (t1 / N));
        Info($"the noise's own deviation over 10^6 samples: in the sheet's plane (z = 0, seed {bold.Seed}) {F(sigmaPlane, "0.0000")}, in 3D {F(sigma3d, "0.0000")}");
        foreach (var preset in new[] { ("Bold", LookValues.Bold), ("Fine", LookValues.Fine) })
        {
            var v = preset.Item2; v.Threads = 0;   // the fringe fully cut: the visible boundary is the solid edge
            const float ppu = 800f;
            var on = Lip(sh, tex, true, v, ppu, 8);
            var (edge, _) = SolidEdge(on, (v.FrayWidth + 2.5 * v.Ragged + 0.05) * ppu);
            var off = edge.Select(e => e - v.FrayWidth * ppu).ToArray();
            double std = StdDev(off), want = v.Ragged * sigmaPlane * ppu;
            // the spectrum: Welch periodogram over segments of 2 units, Hann window
            var (peakP, peakFP) = SpectrumPeaks(off, ppu, 2f);
            var v0 = v; v0.Ragged = 0;
            var flat = Lip(sh, tex, true, v0, ppu, 1);
            var (edge0, _) = SolidEdge(flat, (v.FrayWidth + 0.05) * ppu);
            double std0 = StdDev(edge0);
            Check($"QF2 {preset.Item1} the ragged edge's deviation (8 px a mm, threads 0, {edge.Length} columns over {F(edge.Length / ppu, "0.##")} units)",
                Math.Abs(std - want) <= 0.3 * want && std0 < 1,
                $"std {F(std, "0.00")} px, bar raggedness x sigma_n = {F(want, "0.00")} px +- 30 %; raggedness 0: std {F(std0, "0.00")} px (bar < 1)");
            Info($"QF2 {preset.Item1} at seed {v.Seed}: the offset's autocorrelation half length {F(AcfHalf(off, ppu) / v.RaggedSize, "0.000")} x ragged size; " +
                 $"periodogram peak at {F(peakP, "0.###")} units, f x P(f) peak at {F(peakFP, "0.###")} units (information)");
            // the feature size (the lead's rulings of 2026-11-12): the product's autocorrelation half length and std per seed against the noise
            // model's at the same seed and the same pixels (a flat sheet's statistics depend on the seed's plane offset), for the model's first
            // eight seeds 1 + 97 k; the mean over them against [0.33, 0.60] x ragged size as information; control: ragged size doubled at the
            // same seeds, each against the model, and the ratio of the two means of the ACF half length in 1.6-2.4 (one seed's ratio is a
            // draw of the noise: 1.51-2.80 over 42 seeds in the model at «Bold», 2.80 at seed 1)
            var rows = new List<string>(); var rows2 = new List<string>(); bool ok = true, ok2 = true; double sum = 0, sumA = 0, sumA2 = 0;
            for (int k = 0; k < 8; k++)
            {
                for (int d = 0; d < 2; d++)
                {
                    var vs = v; vs.Seed = 1 + 97 * k; if (d == 1) vs.RaggedSize = 2 * v.RaggedSize;
                    var shot = Lip(sh, tex, true, vs, ppu, 8);
                    double maxPx = (vs.FrayWidth + 2.5 * vs.Ragged + 0.05) * ppu;
                    var pe = SolidEdge(shot, maxPx).edge.Select(e => e - vs.FrayWidth * ppu).ToArray();
                    var me = ModelEdge(shot, vs, maxPx).Select(e => e - vs.FrayWidth * ppu).ToArray();
                    double ap = AcfHalf(pe, ppu), am = AcfHalf(me, ppu), sp = StdDev(pe), sm = StdDev(me);
                    bool good = Math.Abs(ap - am) <= 0.03 * vs.RaggedSize && Math.Abs(sp - sm) <= 0.05 * sm;
                    string row = $"seed {vs.Seed}: ACF {F(ap / vs.RaggedSize, "0.000")} / model {F(am / vs.RaggedSize, "0.000")}, std {F(sp, "0.00")} / {F(sm, "0.00")} px{(good ? "" : " (MISS)")}";
                    if (d == 0) { ok &= good; sum += ap / vs.RaggedSize; sumA += ap; rows.Add(row); }
                    else { ok2 &= good; sumA2 += ap; rows2.Add(row); }
                }
            }
            double ratio = sumA2 / Math.Max(sumA, 1e-9);
            Check($"QF2 {preset.Item1} the ragged edge's feature size against the model per seed (ACF half length within 0.03 x ragged size, std within 5 %)",
                ok, $"{string.Join("; ", rows)}; mean ACF {F(sum / 8, "0.000")} x ragged size ([0.33, 0.60], information)");
            Check($"QF2 {preset.Item1} control: ragged size doubled at the same seeds, each against the model, and the ratio of the mean ACF half lengths",
                ok2 && ratio >= 1.6 && ratio <= 2.4, $"{string.Join("; ", rows2)}; ratio of the means {F(ratio, "0.00")} x (bar 1.6-2.4)");
        }
    }

    /// <summary>The solid edge of a lip shot as the noise model gives it (the shader's fBm on the CPU, float arithmetic): per pixel column
    /// of the shot, the top of the cut region (threads 0: cut where y - raggedness (1 + n) is below the fray width), in pixels from the lip.</summary>
    static double[] ModelEdge(LipShot s, LookValues v, double maxPx)
    {
        var edge = new double[s.Tiles.Count * s.W];
        float off = v.SeedOffset, size = v.RaggedSize;
        for (int k = 0; k < s.Tiles.Count; k++)
        {
            var c = s.Centres[k];
            for (int i = 0; i < s.W; i++)
            {
                float x = c.x + (i + 0.5f - s.W * 0.5f) / s.Ppu;
                for (int j = s.H - 1; j >= 0; j--)
                {
                    float y = c.y + (j + 0.5f - s.H * 0.5f) / s.Ppu;
                    double py = y * s.Ppu;
                    if (y <= 0 || py > maxPx) continue;
                    float e = y - v.Ragged * (1 + Fbm(x / size + off, y / size + off, off));
                    if (e < v.FrayWidth) { edge[k * s.W + i] = py + 0.5; break; }
                }
            }
        }
        return edge;
    }

    /// <summary>The lag (units) where the autocorrelation of a signal sampled at ppu a unit first falls below 0.5.</summary>
    static double AcfHalf(double[] x, float ppu)
    {
        double mean = x.Average(); var a = x.Select(v => v - mean).ToArray();
        double c0 = a.Sum(v => v * v);
        if (c0 <= 0) return 0;
        for (int lag = 1; lag < a.Length / 2; lag++)
        {
            double c = 0;
            for (int i = 0; i + lag < a.Length; i++) c += a[i] * a[i + lag];
            if (c / c0 < 0.5) return lag / ppu;
        }
        return a.Length / 2 / ppu;
    }

    /// <summary>The wavelengths (units) of the peaks of P(f) and of f P(f) of a signal sampled at ppu a unit, Welch over segments.</summary>
    static (double peakP, double peakFP) SpectrumPeaks(double[] x, float ppu, float segUnits)
    {
        int n = Mathf.Max(16, Mathf.RoundToInt(segUnits * ppu));
        int segs = x.Length / n;
        var p = new double[n / 2 + 1];
        var w = Enumerable.Range(0, n).Select(i => 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1))).ToArray();
        for (int s = 0; s < segs; s++)
        {
            var seg = x.Skip(s * n).Take(n).ToArray(); double mean = seg.Average();
            for (int f = 1; f <= n / 2; f++)
            {
                double re = 0, im = 0;
                for (int i = 0; i < n; i++) { double a = (seg[i] - mean) * w[i], ph = 2 * Math.PI * f * i / n; re += a * Math.Cos(ph); im -= a * Math.Sin(ph); }
                p[f] += re * re + im * im;
            }
        }
        int best = 1, bestF = 1;
        for (int f = 1; f <= n / 2; f++) { if (p[f] > p[best]) best = f; if (f * p[f] > bestF * p[bestF]) bestF = f; }
        return (segUnits / best, segUnits / bestF);
    }

    static void QF3()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        var tex = Flat(new Color(0.6f, 0.6f, 0.6f, 1));
        foreach (var preset in new[] { ("Bold", LookValues.Bold), ("Fine", LookValues.Fine) })
        {
            var v = preset.Item2; v.Ragged = 0; v.EdgeTint = 0; v.Threads = 0;
            // (the owner's trial fix F3, the lead's ruling R3 of 2026-11-14) the presets' edge band is 0 now: the row sets the old defaults itself (Bold 1.5 mm, Fine
            // 0.4 mm), so it stays the control that a band set by the slider is still drawn at its width
            v.EdgeBand = preset.Item1 == "Bold" ? 0.015f : 0.004f;
            const float ppu = 800f;
            double Width(LookValues lv)
            {
                var s = Lip(sh, tex, true, lv, ppu, 2);
                var solid = LipPixels(s).Where(q => q.y > lv.FrayWidth + lv.EdgeBand + 0.02f && Covered(q.c)).Select(q => (double)Lum(q.c)).ToArray();
                double level = solid.Length > 0 ? solid.OrderBy(a => a).ElementAt(solid.Length / 2) : 0;
                var per = new double[s.Tiles.Count * s.W];
                foreach (var (col, y, c) in LipPixels(s)) if (y > 0 && Covered(c) && Lum(c) < 0.7 * level) per[col]++;
                return per.Average();
            }
            double wpx = Width(v), want = v.EdgeBand * ppu;
            var v0 = v; v0.EdgeBand = 0;
            double w0 = Width(v0);
            Check($"QF3 {preset.Item1} the band's width (8 px a mm, raggedness 0, edge colour 0)", Math.Abs(wpx - want) <= 1.5 && w0 == 0,
                $"{F(wpx, "0.00")} px, bar edge band x 800 = {F(want, "0.0")} px +- 1.5; band 0: {F(w0, "0.00")} px");
        }
    }

    /// <summary>A lip at <paramref name="v"/> drawn with the look on and off (same values, flat linear albedo, _BaseColor white): the read's noise (the largest
    /// |ratio - 1| of a channel over kept pixels beyond R + 4 px), and over the kept pixels within the reach: how many are darker than the untorn colour in any
    /// channel by more than max(noise, 1e-5), the smallest channel ratio, the mean per-column width of the pixels at a luminance ratio under 0.7 and the mean
    /// luminance ratio of the band zone (the model's e in [fray, fray + band): e = y - ragged (1 + fBm), as ModelEdge).</summary>
    struct BandRead { public double Noise, MinC, Width, BandMean; public int Kept, Dark, NFar, NBand; }

    static BandRead BandOf(Shader sh, Texture tex, LookValues v, float ppu)
    {
        var on = Lip(sh, tex, true, v, ppu, 2, baseWhite: true);
        var off = Lip(sh, tex, false, v, ppu, 2, baseWhite: true);
        float R = v.Reach, so = v.SeedOffset, size = Mathf.Max(v.RaggedSize, 1e-6f);
        int W = on.W, H = on.H;
        var b = new BandRead { MinC = double.MaxValue };
        for (int t = 0; t < on.Tiles.Count; t++)
            for (int j = 0; j < H; j++)
            {
                float y = on.Centres[t].y + (j + 0.5f - H * 0.5f) / ppu;
                if (y <= R + 4f / ppu) continue;
                for (int i = 0; i < W; i++)
                {
                    Color p = on.Tiles[t][j * W + i], q = off.Tiles[t][j * W + i];
                    if (!Covered(p) || !Covered(q)) continue;
                    b.NFar++;
                    b.Noise = Math.Max(b.Noise, Math.Max(Math.Abs(p.r / q.r - 1), Math.Max(Math.Abs(p.g / q.g - 1), Math.Abs(p.b / q.b - 1))));
                }
            }
        double thr = Math.Max(b.Noise, 1e-5), bandSum = 0;
        var perCol = new double[on.Tiles.Count * W];
        for (int t = 0; t < on.Tiles.Count; t++)
            for (int j = 0; j < H; j++)
            {
                float y = on.Centres[t].y + (j + 0.5f - H * 0.5f) / ppu;
                if (y <= 0 || y > R) continue;
                for (int i = 0; i < W; i++)
                {
                    Color p = on.Tiles[t][j * W + i], q = off.Tiles[t][j * W + i];
                    if (!Covered(p) || !Covered(q)) continue;
                    b.Kept++;
                    double rl = Lum(p) / Lum(q), rc = Math.Min(p.r / q.r, Math.Min(p.g / q.g, p.b / q.b));
                    b.MinC = Math.Min(b.MinC, rc);
                    if (rc < 1 - thr) b.Dark++;
                    if (rl < 0.7) perCol[t * W + i]++;
                    float x = on.Centres[t].x + (i + 0.5f - W * 0.5f) / ppu;
                    double e = y - v.Ragged * (1 + Fbm(x / size + so, y / size + so, so));
                    if (e >= v.FrayWidth && e < v.FrayWidth + v.EdgeBand) { bandSum += rl; b.NBand++; }
                }
            }
        b.Width = perCol.Average();
        b.BandMean = b.NBand > 0 ? bandSum / b.NBand : double.NaN;
        return b;
    }

    /// <summary>QF10 (the owner's trial fix F3, the lead's rulings of 2026-11-14; terms set before the first result): at the defaults of «Bold» and of «Fine», on a white
    /// and a light blue albedo (linear 1, 1, 1 and 0.42, 0.69, 0.79), 8 px a mm: no kept pixel within the reach is darker than the untorn colour in any channel
    /// beyond the read's noise (noise <= 1e-4). Control in the same line: the old defaults' band (Bold 0.015, Fine 0.004) gives a band of edge band x ppu +- 1.5 px
    /// at a mean luminance ratio of 0.40-0.55 with darker pixels counted.</summary>
    static void QF10()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        const float ppu = 800f;
        foreach (var al in new[] { ("white", new Color(1f, 1f, 1f, 1f)), ("light blue", new Color(0.42f, 0.69f, 0.79f, 1f)) })
        {
            var tex = Flat(al.Item2, true);
            foreach (var preset in new[] { ("Bold", LookValues.Bold, 0.015f), ("Fine", LookValues.Fine, 0.004f) })
            {
                var v = preset.Item2;
                var d = BandOf(sh, tex, v, ppu);
                var vc = v; vc.EdgeBand = preset.Item3;
                var c = BandOf(sh, tex, vc, ppu);
                double want = vc.EdgeBand * ppu;
                bool ok = v.EdgeBand == 0 && d.NFar > 0 && d.Kept > 0 && d.Noise <= 1e-4 && d.Dark == 0;
                bool ctl = c.Dark > 0 && Math.Abs(c.Width - want) <= 1.5 && c.BandMean >= 0.40 && c.BandMean <= 0.55;
                Check($"QF10 {preset.Item1} {al.Item1}: at the defaults no kept pixel within the reach is darker than the untorn colour (8 px a mm; control: edge band {F(vc.EdgeBand)} draws its band)",
                    ok && ctl,
                    $"defaults (edge band {F(v.EdgeBand)}): kept {d.Kept}, darker {d.Dark}, smallest channel ratio {F(d.MinC, "0.0000")}, noise {d.Noise:E2} over {d.NFar} px; " +
                    $"control: darker {c.Dark}, band width {F(c.Width, "0.00")} px (bar {F(want, "0.0")} +- 1.5), band zone's mean luminance ratio {F(c.BandMean, "0.0000")} (bar 0.40-0.55), smallest {F(c.MinC, "0.0000")}");
            }
        }
    }

    static void QF4()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        const float grey = 0.6f;
        var tex = Flat(new Color(grey, grey, grey, 1), true);   // linear: the albedo is 0.6 with _BaseColor white
        foreach (var preset in new[] { ("Bold", LookValues.Bold), ("Fine", LookValues.Fine) })
        {
            var v = preset.Item2; v.Ragged = 0; v.EdgeBand = 0; v.Threads = 0;
            const float ppu = 800f;
            (double ratio, double wf) Ratio(LookValues lv)
            {
                var s = Lip(sh, tex, true, lv, ppu, 2, baseWhite: true);
                double near = 0, nn = 0, far = 0, nf = 0, w = 0;
                foreach (var (col, y, c) in LipPixels(s))
                {
                    if (!Covered(c)) continue;
                    if (y >= lv.FrayWidth && y <= 1.5 * lv.FrayWidth) { near += Lum(c); nn++; w += 1 - Smoothstep(lv.FrayWidth, 3 * lv.FrayWidth, y); }
                    else if (y > 3.2 * lv.FrayWidth && y < 4 * lv.FrayWidth) { far += Lum(c); nf++; }
                }
                return (near / Math.Max(1, nn) / Math.Max(1e-9, far / Math.Max(1, nf)), w / Math.Max(1, nn));
            }
            var (r, wf) = Ratio(v);
            // the albedo: _MainTex (linear 0.6) x _BaseColor (white) of AIT Clothes True; step 9 on a grey: light = 1.09 L + 0.12
            double L = grey, t = v.EdgeTint;
            double Change(double w) => t >= 0 ? 1 + t * w * ((1.09 * L + 0.12) / L - 1) : 1 + 0.7 * t * w;
            var v0 = v; v0.EdgeTint = 0;
            var (r0, _) = Ratio(v0);
            Check($"QF4 {preset.Item1} the fuzz (luminance at e in [fray, 1.5 fray] over e > 3 fray; 8 px a mm, raggedness 0, band 0)",
                Math.Abs(r - Change(wf)) <= 0.03 && Math.Abs(r0 - 1) <= 0.01,
                $"{F(r, "0.0000")}, bar 1 + the step-9 change at the measured mean w_f {F(wf, "0.000")}: {F(Change(wf), "0.0000")} +- 0.03 (at w_f 0.85: {F(Change(0.85), "0.0000")}); edge colour 0: {F(r0, "0.0000")}");
        }
    }

    static void QF5()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        var tex = Weave();
        // judged at the default preset «Bold» (the lead's ruling of 2026-11-12); «Fine» (its fringe two rows high at this scale) is printed
        foreach (var preset in new[] { ("Bold", LookValues.Bold), ("Fine", LookValues.Fine) })
        {
            var v = preset.Item2; v.Ragged = 0;
            bool judged = preset.Item1 == "Bold";
            double Share(LipShot s, out double expect)
            {
                double k = 0, n = 0, ex = 0;
                foreach (var (col, y, c) in LipPixels(s))
                {
                    if (y <= 0 || y >= v.FrayWidth) continue;
                    n++; if (Covered(c)) k++; ex += Cover(v, y);
                }
                expect = ex / Math.Max(1, n);
                return k / Math.Max(1, n);
            }
            var shares = new List<double>(); double expect0 = 0;
            var moves = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(2, 0), new Vector2(0, 2), new Vector2(3, 1), new Vector2(1, 3) };
            foreach (var mv in moves)
            {
                var s = Lip(sh, tex, true, v, 60f, 1, 1024, 512, 32, mv);
                shares.Add(Share(s, out var ex)); if (mv == Vector2.zero) expect0 = ex;
            }
            double mean = shares.Average(), std = StdDev(shares);
            var close = Lip(sh, tex, true, v, 800f, 4);
            double exact = Share(close, out var exClose);
            double pitchPx = v.ThreadPitch * 60;
            string a1 = $"{F(shares[0], "0.000")}, expected {F(expect0, "0.000")} +- 0.05";
            string a2 = $"shares {string.Join(", ", shares.Select(x => F(x, "0.000")))}: std {F(std, "0.0000")} (bar <= 0.03)";
            string a3 = $"exact {F(exact, "0.000")} (its expected cover {F(exClose, "0.000")}) vs far mean {F(mean, "0.000")} (bar +- 0.05)";
            if (judged)
            {
                Check($"QF5 {preset.Item1} far threads (0.6 px a mm, pitch {F(pitchPx, "0.00")} px: the dithered path): the fringe's kept share against the expected cover",
                    Math.Abs(shares[0] - expect0) <= 0.05, a1);
                Check($"QF5 {preset.Item1} far threads under eight 1-px camera moves", std <= 0.03, a2);
                Check($"QF5 {preset.Item1} the exact path at 8 px a mm reads the same mean", Math.Abs(exact - mean) <= 0.05, a3);
            }
            else Info($"QF5 {preset.Item1} (a named finding: a fringe thinner than the 4 x 4 dither's period shimmers with the row phase; pitch {F(pitchPx, "0.00")} px): {a1}; {a2}; {a3}");
        }
    }

    /// <summary>A small hole's scale (the lead's ruling of 2026-11-12, "small holes stay small"): S's pure function, the one source the
    /// reveal reads too (min(1, r / (2 raggedness + fray width)), 1 when that sum is 0, 0 for r <= 0).</summary>
    static double HoleScale(double r, LookValues v) => ClothLookValues.HoleScale(r, v.Ragged, v.FrayWidth);

    static double Sq(double x) => x * x;

    static void QF6()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        var tex = Weave();
        const int W = 1024, H = 1024; const float ppu = 800f;
        var g = NewRig(W, H);
        View(g, ppu, Vector2.zero);
        g.Filter.sharedMesh = Sheet(-1f, 1f, -1f, 1f, 0.5f, (x, y) => 1f);
        foreach (var preset in new[] { ("Bold", LookValues.Bold), ("Fine", LookValues.Fine) })
        {
            var v = preset.Item2;
            // r = 5 mm, and one hole large enough that its scale is 1 with and without the fray (r >= 2 raggedness + fray width: the old reading)
            float big = preset.Item1 == "Bold" ? 0.3f : 0.1f;
            foreach (float r in new[] { 0.05f, big })
            {
                int Cut(LookValues lv, bool hole)
                {
                    var m = NewMaterial(sh, tex); SetLook(m, true, lv, hole ? new[] { new Vector4(0, 0, 0, r) } : null);
                    g.Renderer.sharedMaterial = m;
                    return RenderCamera(g).Count(c => !Covered(c));
                }
                var noFray = v; noFray.FrayWidth = 0;
                var bare = v; bare.Threads = 0;
                int area = Cut(noFray, true), none = Cut(noFray, false), withFray = Cut(bare, true);
                double sg = HoleScale(r, noFray), sgF = HoleScale(r, v);
                double want = Math.PI * Sq(r + sg * v.Ragged) * ppu * ppu;
                double wantF = Math.PI * Sq(r + sgF * (v.Ragged + v.FrayWidth)) * ppu * ppu, old = Math.PI * Sq(r + v.Ragged) * ppu * ppu;
                Check($"QF6 {preset.Item1} a small hole of radius {r} (8 px a mm, fray width 0: hole scale {F(sg, "0.###")})", Math.Abs(area - want) <= 0.15 * want && none == 0,
                    $"{area} px, bar pi (r + sigma x raggedness)^2 = {F(want, "0")} px +- 15 %; no hole: {none} px; information: {preset.Item1}'s fray with threads 0 " +
                    $"(hole scale {F(sgF, "0.###")}) {withFray} px against pi (r + sigma (raggedness + fray))^2 = {F(wantF, "0")} px; the bar before the hole scale, pi (r + raggedness)^2 = {F(old, "0")} px");
            }
        }
    }

    static bool qf6sPrint;

    /// <summary>QF6S (the lead's rulings of 2026-11-12): a straight tear edge (the sheet over y >= 0, d = y) and a 5 mm hole 3 cm from it at
    /// «Bold» (hole scale 1/6); the drawing of both against the nearer source's own drawing (the edge alone: no small hole; the hole alone:
    /// the same sheet with d far), nearer by normalized distance at the pixel's rest point (S's HoleDistance; the edge's e* = y). A pixel
    /// differs when it is not the nearer source's at 8 bit, or (a tie within 1e-4 of both) when it is neither source's. The bar: 0 px
    /// differ outside 2 x 2 quads whose lanes take both sources; inside them at most 0.01 % of the pixels compared (fxc places the
    /// derivative instructions after the reach test and the e &lt; 0 / e &gt;= fray returns, so on a quad across the switching line a lane's
    /// derivative may come from lanes on another path); the composite drawn twice is the same. -qf6sprint names every differing pixel.</summary>
    static void QF6Seam()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        var tex = Weave();
        const int W = 768, H = 768; const float ppu = 800f;
        var v = LookValues.Bold;
        const float r = 0.05f; var c = new Vector2(0f, 0.3f);
        double sg = HoleScale(r, v), reach = v.Reach;
        var g = NewRig(W, H);
        View(g, ppu, c);
        var edgeMesh = Sheet(-1f, 1f, 0f, 1.5f, 0.05f, (x, y) => y);
        var farMesh = Sheet(-1f, 1f, 0f, 1.5f, 0.05f, (x, y) => 4f);
        var hole = new[] { new Vector4(c.x, c.y, 0, r) };
        int alive = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(x => x && x.enabled && x.gameObject.activeInHierarchy && x.gameObject.layer == Layer);
        Color[] Draw(Mesh mesh, Vector4[] holes)
        {
            g.Filter.sharedMesh = mesh;
            var m = NewMaterial(sh, tex); SetLook(m, true, v, holes);
            g.Renderer.sharedMaterial = m;
            return RenderCamera(g);
        }
        var both = Draw(edgeMesh, hole); var edgeOnly = Draw(edgeMesh, null); var holeOnly = Draw(farMesh, hole);
        var both2 = Draw(edgeMesh, hole);
        int repeat = Floats(both, both2, out _);
        byte Q(float x) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(x)) * 255), 0, 255);
        bool Same(Color x, Color y) => Q(x.r) == Q(y.r) && Q(x.g) == Q(y.g) && Q(x.b) == Q(y.b);
        string C8(Color x) => $"({Q(x.r)}, {Q(x.g)}, {Q(x.b)})";
        string CF(Color x) => $"({x.r:G7}, {x.g:G7}, {x.b:G7}, {x.a:G3})";
        // a pixel's source by normalized distance at its rest point: 'H' the hole, 'E' the edge, 'T' a tie within 1e-4, '-' off the sheet
        char Src(int ii, int jj)
        {
            if (ii < 0 || jj < 0 || ii >= W || jj >= H) return ' ';
            var q = PixelPoint(g, ii, jj);
            if (q.y < 0) return '-';
            double a1 = q.y, b1 = ClothLookValues.HoleDistance((q - c).magnitude, r, v.Ragged, v.FrayWidth);
            return Math.Abs(a1 - b1) < 1e-4 ? 'T' : b1 < a1 ? 'H' : 'E';
        }
        // the 2 x 2 quad of a pixel: even columns and even rows (H is even, so the pairs of rows are the same counted from either side)
        string Quad(int ii, int jj, out bool mixed)
        {
            int i0 = ii & ~1, j0 = jj & ~1;
            var lanes = new[] { Src(i0, j0 + 1), Src(i0 + 1, j0 + 1), Src(i0, j0), Src(i0 + 1, j0) };
            int nh = lanes.Count(x => x == 'H'), ne = lanes.Count(x => x == 'E'), nt = lanes.Count(x => x == 'T');
            mixed = nh > 0 && ne > 0 || nt > 0 && (nh > 0 || ne > 0 || nt > 1);
            return $"{lanes[0]}{lanes[1]}/{lanes[2]}{lanes[3]} (columns {i0}-{i0 + 1}, rows {j0 + 1} over {j0} from the bottom)";
        }
        int compared = 0, overlap = 0, fromHole = 0, fromEdge = 0, ties = 0, holeCut = 0, edgeCut = 0;
        int differOut = 0, differIn = 0, orphan = 0, floatDiffer = 0;
        var named = new List<string>();
        for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                var p = PixelPoint(g, i, j);
                if (p.y < 0) continue;
                compared++;
                int k = j * W + i;
                double eE = p.y, eH = ClothLookValues.HoleDistance((p - c).magnitude, r, v.Ragged, v.FrayWidth);
                if (eE <= reach && eH <= reach) overlap++;
                bool sameE = Same(both[k], edgeOnly[k]), sameH = Same(both[k], holeOnly[k]);
                bool tie = Math.Abs(eE - eH) < 1e-4, holeNearer = eH < eE;
                if (tie) ties++;
                else
                {
                    if (holeNearer && eH <= reach) { fromHole++; if (!Covered(holeOnly[k])) holeCut++; }
                    if (!holeNearer && eE <= reach) { fromEdge++; if (!Covered(edgeOnly[k])) edgeCut++; }
                    if (holeNearer ? both[k] != holeOnly[k] : both[k] != edgeOnly[k]) floatDiffer++;
                }
                bool neither = !sameE && !sameH;
                if (neither) orphan++;
                bool differ = tie ? neither : holeNearer ? !sameH : !sameE;
                if (!differ) continue;
                string quad = Quad(i, j, out bool mixed);
                if (mixed) differIn++; else differOut++;
                named.Add($"pixel ({i}, {j} from the bottom) at ({p.x:G7}, {p.y:G7}): e* edge {eE:G7} (scale 1), hole {eH:G7} (scale {sg:G6}){(tie ? ", a tie" : "")}; " +
                          $"both {C8(both[k])} {CF(both[k])}, edge alone {C8(edgeOnly[k])} {CF(edgeOnly[k])}, hole alone {C8(holeOnly[k])} {CF(holeOnly[k])}; " +
                          $"{(neither ? "drawn by neither source" : "the other source's")}; its quad's lanes {quad}: {(mixed ? "both sources" : "ONE source")}");
            }
        g.Cam.targetTexture = null;
        Object.DestroyImmediate(g.Root);
        double limit = 1e-4 * compared;
        Check("QF6S Bold a pixel between a tear's edge and a small hole takes the nearer source by normalized distance: 0 px differ outside quads that hold both sources, at most 0.01 % inside them",
            differOut == 0 && differIn <= limit && repeat == 0 && fromHole > 1000 && fromEdge > 1000 && overlap > 1000 && alive == 1,
            $"5 mm hole 3 cm from the edge, hole scale {F(sg, "0.###")}: {compared} px compared, {overlap} within the reach of both; nearer the hole {fromHole} px ({holeCut} cut), " +
            $"nearer the edge {fromEdge} px ({edgeCut} cut), ties within 1e-4 {ties} px; differ at 8 bit: outside quads holding both sources {differOut} px (bar 0), " +
            $"inside them {differIn} px (bar {F(limit, "0.#")}); of these drawn by neither source {orphan} px; float differences from the nearer source {floatDiffer} px (information); " +
            $"the composite drawn twice: {repeat} px differ (bar 0); renderers alive in the swatch layer {alive}{(qf6sPrint ? "" : "; -qf6sprint names each pixel")}");
        if (qf6sPrint) foreach (var line in named) Info("QF6S " + line);
    }

    /// <summary>The cd841ad2 copies' shaders for IDT: one marked garment shader per family include.</summary>
    static readonly string[] TornIdShaders =
    {
        "HS2Next/AIT Clothes True", "HS2Next/Compatible/Hanmen/Clothes Cutoff v0.9", "HS2Next/Compatible/GDC/Clothes True Cutoff",
        "HS2Next/Compatible/hooh/ClotheReplicaOpaque", "HS2Next/Compatible/hooh/Clothing/RMA/Opqaue",
    };

    /// <summary>IDT (the lead's ruling of 2026-11-12 for the hole scale): a marked garment with tears and no small hole draws the pixels of
    /// cd841ad2: the torn swatch at «Bold» and «Fine», whole (2.4 px a mm), the slit close (8 px a mm) and far (0.6 px a mm), the product
    /// shaders against the copies of cd841ad2's programs (prefix), the camera's colour at 8 bit (float differences are information).</summary>
    static void TornIdentity(string prefix)
    {
        var tex = Weave();
        var mesh = TornSheet();
        var views = new[] { (512, 240f, Vector2.zero), (512, 800f, new Vector2(-0.3f, 0.1f)), (256, 60f, Vector2.zero) };
        var rows = new List<string>(); bool ok = true; long covered = 0, cutByLook = 0;
        foreach (var name in TornIdShaders)
        {
            var now = Shader.Find(name);
            var old = Shader.Find(prefix + name.Substring("HS2Next".Length));
            if (!now || !old) { ok = false; rows.Add($"{name}: product {(bool)now}, cd841ad2 copy {(bool)old}"); continue; }
            int b = 0, f = 0; float fmax = 0;
            foreach (var preset in new[] { LookValues.Bold, LookValues.Fine })
                foreach (var (size, ppu, centre) in views)
                {
                    var g = NewRig(size, size);
                    View(g, ppu, centre);
                    g.Filter.sharedMesh = mesh;
                    var m0 = NewMaterial(old, tex); SetLook(m0, true, preset); g.Renderer.sharedMaterial = m0; var a0 = RenderCamera(g);
                    var m1 = NewMaterial(now, tex); SetLook(m1, true, preset); g.Renderer.sharedMaterial = m1; var a1 = RenderCamera(g);
                    var m2 = NewMaterial(now, tex); SetLook(m2, false, preset); g.Renderer.sharedMaterial = m2; var a2 = RenderCamera(g);
                    b += Bytes8(a0, a1); f += Floats(a0, a1, out var mx); fmax = Mathf.Max(fmax, mx);
                    covered += a1.Count(Covered);
                    for (int k = 0; k < a1.Length; k++) if (Covered(a2[k]) && !Covered(a1[k])) cutByLook++;
                    g.Cam.targetTexture = null;
                    Object.DestroyImmediate(g.Root);
                }
            ok &= b == 0;
            rows.Add($"{name.Substring("HS2Next/".Length)}: 8 bit {b} px, float {f} px{(f > 0 ? $" (max {fmax:G3})" : "")}");
        }
        Check("IDT marked, torn, no small hole: the new programs against cd841ad2's (Bold and Fine; the swatch whole, the slit close, far)",
            ok && cutByLook > 10000, $"{string.Join("; ", rows)}; over the frames covered {covered} px, cut by the look {cutByLook} px");
    }

    static void QF7()
    {
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        var tex = Weave();
        const float ppu = 60f;   // 0.6 px a mm
        foreach (var preset in new[] { ("Bold", LookValues.Bold), ("Fine", LookValues.Fine) })
        {
            var v = preset.Item2;
            var on = Lip(sh, tex, true, v, ppu, 4, 1024, 256, 32);
            var off = Lip(sh, tex, false, v, ppu, 1, 1024, 256, 32);
            double maxPx = (v.Reach + 0.05) * ppu + 2;
            var (edge, zone) = SolidEdge(on, maxPx);
            var (edge0, zone0) = SolidEdge(off, maxPx);
            double std = StdDev(edge), mz = zone.Average(), me = edge.Average(), std0 = StdDev(edge0), mz0 = zone0.Average();
            bool bold = preset.Item1 == "Bold";
            string detail = $"solid edge offset std {F(std, "0.00")} px (mean {F(me, "0.00")} px), fringe zone (cut px a column) {F(mz, "0.00")} px; look off: std {F(std0, "0.00")} px, zone {F(mz0, "0.00")} px";
            if (bold) Check("QF7 Bold reads at a full-length view (0.6 px a mm): std >= 1.5 px and zone >= 4 px", std >= 1.5 && mz >= 4 && std0 < 0.5 && mz0 == 0, detail);
            else Info("QF7 Fine (reported): " + detail);
        }
        // the table for the lead's ruling of «Bold»: per candidate the full-length view (0.6 px a mm: the solid edge's std, the fringe zone) and
        // the close view (8 px a mm, threads 0: QF2's std and the autocorrelation half length over the ragged size)
        var cands = new List<(string name, LookValues v)> { ("Bold", LookValues.Bold) };
        foreach (float rg in new[] { 0.08f, 0.10f, 0.12f }) { var c = LookValues.Bold; c.Ragged = rg; cands.Add(($"Bold at raggedness {rg * 100:0} mm", c)); }
        { var c = LookValues.Bold; c.Ragged = 0.10f; c.RaggedSize = 0.30f; cands.Add(("Bold at raggedness 10 mm, ragged size 30 mm", c)); }
        { var c = LookValues.Bold; c.Ragged = 0.10f; c.FrayWidth = 0.08f; cands.Add(("Bold at raggedness 10 mm, fray width 8 mm", c)); }
        cands.Add(("Fine", LookValues.Fine));
        Info("QF7 table | full-length view (0.6 px a mm): std px, zone px | close view (8 px a mm, threads 0): std px, ACF half length / ragged size");
        foreach (var (cname, cv) in cands)
        {
            var s = Lip(sh, tex, true, cv, ppu, 4, 1024, 256, 32);
            var (e, z) = SolidEdge(s, (cv.Reach + 0.05) * ppu + 2);
            var c8 = cv; c8.Threads = 0;
            var s8 = Lip(sh, tex, true, c8, 800f, 8);
            var (e8, _) = SolidEdge(s8, (c8.FrayWidth + 2.5 * c8.Ragged + 0.05) * 800f);
            var off8 = e8.Select(x => x - c8.FrayWidth * 800f).ToArray();
            Info($"QF7 table | {cname} ({cv}) | {F(StdDev(e), "0.00")} px, {F(z.Average(), "0.00")} px | {F(StdDev(off8), "0.00")} px, {F(AcfHalf(off8, 800f) / cv.RaggedSize, "0.000")}");
        }
    }

    // ------------------------------------------------------------------------------------------------ images

    static void Images()
    {
        Directory.CreateDirectory(imagesDir);
        var tex = Weave();
        var sh = Shader.Find("HS2Next/AIT Clothes True");
        const int W = 1024, H = 1024;
        var g = NewRig(W, H);
        g.Filter.sharedMesh = TornSheet();
        var notes = new StringBuilder();
        foreach (var preset in new[] { ("bold", LookValues.Bold), ("fine", LookValues.Fine) })
        {
            var m = NewMaterial(sh, tex); SetLook(m, true, preset.Item2, SwatchHoles);
            g.Renderer.sharedMaterial = m;
            foreach (var (view, centre, ppu) in new[] { ("whole", Vector2.zero, 480f), ("hole", HoleC, 1600f), ("slit", new Vector2(-0.1f, 0.06f), 2400f), ("full_length", Vector2.zero, 60f) })
            {
                View(g, ppu, centre);
                var px = RenderCamera(g);
                var file = Path.Combine(imagesDir, $"swatch_{preset.Item1}_{view}.png");
                WritePng(px, W, H, file);
                notes.AppendLine($"{Path.GetFileName(file)}: {preset.Item1} ({preset.Item2}), {ppu / 100f:0.##} px a mm, centre {centre}");
            }
        }
        File.WriteAllText(Path.Combine(imagesDir, "swatch_images.txt"), notes.ToString());
        Check("IMG swatch images", true, $"{notes.ToString().Split('\n').Length - 1} images in {imagesDir}");
    }

    static void WritePng(Color[] px, int w, int h, string path)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        var c32 = new Color32[px.Length];
        for (int k = 0; k < px.Length; k++)
        {
            var c = px[k];
            c32[k] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(c.r)) * 255), 0, 255),
                                 (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(c.g)) * 255), 0, 255),
                                 (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(c.b)) * 255), 0, 255), 255);
        }
        t.SetPixels32(c32); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }
}
