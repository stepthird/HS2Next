// The scene's wind as rows (18.1, 18.2): the switch «Wind», speed (m/s), direction, up and down, gusts, gust interval, turbulence,
// swirl size (cm), «Add the map's wind», and «The wind is off.» while it does not blow. The Scene panel's section «Wind» and the hair physics panel's «Wind» are the
// same view with another name prefix. The switch on sets the speed to 3 m/s (30 units/s), or to the last speed above 0 this session; off sets it to 0; one entry
// «Wind» either way. A slider's drag is one entry «Wind». Every write goes through StudioOps (hair.wind's operation, not timed). The rows read the scene's block four
// times a second while they are on a panel and shown.
// Element names: <prefix> (the root), <prefix>-on, -speed, -direction, -pitch, -gust, -gustPeriod, -turbulence, -scale, -map, -off.
using System.Collections.Generic;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.UI.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    public sealed class ChainsWindView : VisualElement
    {
        /// <summary>m/s per unit/s (1 unit = 10 cm) and cm per unit.</summary>
        public const double SpeedScale = 0.1, SizeScale = 10;
        const long RefreshMs = 250;

        // the last speed above 0 the switch turned off, while the app runs
        static float lastSpeed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => lastSpeed = 0f;

        readonly UiContext ctx;
        readonly string prefix;
        readonly Toggle on, map;
        readonly Label off;
        readonly List<(ChainsNumberRow row, System.Func<ClothWindValues, float> get)> rows = new List<(ChainsNumberRow, System.Func<ClothWindValues, float>)>();
        IVisualElementScheduledItem ticking;

        /// <summary>Reads of the scene's wind so far (tests).</summary>
        public int Reads { get; private set; }
        public Toggle Switch => on;

        public ChainsWindView(UiContext ctx, string prefix)
        {
            this.ctx = ctx;
            this.prefix = prefix;
            name = prefix;
            DrapeUiModule.Style(this);
            on = new Toggle { name = prefix + "-on" };
            Loc.Bind(on, "chains.wind.on", (e, s) => ((Toggle)e).label = s);
            on.RegisterValueChangedCallback(e => { if (e.target == on) SwitchTo(e.newValue); });
            Add(on);
            Number(ClothValues.WindSpeed, "speed", "chains.wind.speed", 0, ClothValues.MaxWindSpeed, SceneClothWind.DefaultSpeed, SpeedScale, "0.#", v => v.Speed);
            Number(ClothValues.WindYaw, "direction", "chains.wind.direction", ClothValues.MinWindYaw, ClothValues.MaxWindYaw, SceneClothWind.DefaultYaw, 1, "0", v => v.Yaw, -180, 180);
            Number(ClothValues.WindPitch, "pitch", "chains.wind.pitch", ClothValues.MinWindPitch, ClothValues.MaxWindPitch, SceneClothWind.DefaultPitch, 1, "0", v => v.Pitch);
            Number(ClothValues.WindGust, "gust", "chains.wind.gust", 0, ClothValues.MaxWindGust, SceneClothWind.DefaultGust, 1, "0.00", v => v.Gust);
            Number(ClothValues.WindGustPeriod, "gustPeriod", "chains.wind.gustPeriod", ClothValues.MinWindGustPeriod, ClothValues.MaxWindGustPeriod, SceneClothWind.DefaultGustPeriod, 1,
                "0.#", v => v.GustPeriod);
            Number(ClothValues.WindTurbulence, "turbulence", "chains.wind.turbulence", 0, ClothValues.MaxWindTurbulence, SceneClothWind.DefaultTurbulence, 1, "0.00", v => v.Turbulence);
            Number(ClothValues.WindScale, "scale", "chains.wind.scale", ClothValues.MinWindScale, ClothValues.MaxWindScale, SceneClothWind.DefaultScale, SizeScale, "0", v => v.Scale);
            map = new Toggle { name = prefix + "-map" };
            Loc.Bind(map, "chains.wind.map", (e, s) => ((Toggle)e).label = s);
            map.RegisterValueChangedCallback(e => { if (e.target == map) { ctx.ShowResult(ChainsCalls.SetWind(ctx, ClothValues.WindMap, new JValue(e.newValue))); Read(); } });
            Add(map);
            off = Loc.Label("chains.wind.offNote");
            off.name = prefix + "-off";
            off.AddToClassList("hs-drape__status");
            Add(off);
            RegisterCallback<AttachToPanelEvent>(_ => Listen(true));
            RegisterCallback<DetachFromPanelEvent>(_ => Listen(false));
        }

        void Number(string value, string tag, string labelKey, double min, double max, double def, double scale, string format, System.Func<ClothWindValues, float> get,
            double? sliderMin = null, double? sliderMax = null)
        {
            var r = new ChainsNumberRow(ctx, prefix + "-" + tag, value, labelKey, min, max, def, scale, format, OpLabels.HairWind,
                (n, v, k) => ChainsCalls.SetWind(ctx, n, v, k), Read, sliderMin, sliderMax);
            rows.Add((r, get));
            Add(r);
        }

        /// <summary>The switch: on = 3 m/s or the last speed above 0, off = 0; one entry «Wind».</summary>
        public void SwitchTo(bool blow)
        {
            var now = ChainsCalls.Wind(ctx);
            if (!blow && now.Speed > 0f) lastSpeed = now.Speed;
            float speed = blow ? (lastSpeed > 0f ? lastSpeed : ClothValues.WindSwitchSpeed) : 0f;
            ctx.ShowResult(ChainsCalls.SetWind(ctx, ClothValues.WindSpeed, new JValue(speed)));
            Read();
        }

        void Listen(bool attach)
        {
            ticking?.Pause();
            if (!attach) return;
            Read();
            if (ticking == null) ticking = schedule.Execute(Tick).Every(RefreshMs);
            else ticking.Resume();
        }

        void Tick()
        {
            if (!ShownNow()) return;
            Read();
        }

        bool ShownNow()
        {
            if (panel == null) return false;
            for (VisualElement x = this; x != null; x = x.hierarchy.parent)
                if (x.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>Shows the scene's wind as it acts.</summary>
        public void Read()
        {
            if (ctx.Ops == null) return;
            Reads++;
            var w = ChainsCalls.Wind(ctx);
            on.SetValueWithoutNotify(w.On);
            map.SetValueWithoutNotify(w.Map);
            foreach (var (row, get) in rows) row.Show(get(w));
            var d = w.On ? DisplayStyle.None : DisplayStyle.Flex;
            if (off.style.display != d) off.style.display = d;
        }
    }
}
