using System;
using System.Collections.Generic;

namespace MujocoViewer.Core
{
    /// <summary>The overlays, in the order of their keys 1 to 7.</summary>
    public enum Overlay
    {
        Route,
        Traveled,
        PlanPath,
        Ghosts,
        Sweep,
        Lidar,
        Prediction,
    }

    public enum Panel
    {
        Hud,
        Minimap,
        Telemetry,
        Console,
        Legend,
    }

    public enum Preset
    {
        Off,
        Demo,
        Diagnose,
    }

    /// <summary>Which overlays and panels are shown: a preset, and what was switched since.</summary>
    public sealed class OverlaySettings
    {
        readonly Dictionary<Overlay, bool> overlays = new Dictionary<Overlay, bool>();
        readonly Dictionary<Panel, bool> panels = new Dictionary<Panel, bool>();

        public OverlaySettings()
        {
            foreach (Panel p in Enum.GetValues(typeof(Panel))) panels[p] = false;
            Apply(Preset.Off);
        }

        public bool this[Overlay o] => overlays[o];
        public bool this[Panel p] => panels[p];
        public Preset Current { get; private set; }

        /// <summary>Something was switched since the preset.</summary>
        public bool Modified { get; private set; }

        public static Preset Next(Preset p) => p == Preset.Off ? Preset.Demo : p == Preset.Demo ? Preset.Diagnose : Preset.Off;

        public void Apply(Preset preset)
        {
            foreach (Overlay o in Enum.GetValues(typeof(Overlay)))
                overlays[o] = preset == Preset.Diagnose || o == Overlay.Route ||
                              (preset == Preset.Demo && (o == Overlay.Traveled || o == Overlay.Ghosts || o == Overlay.Sweep));
            panels[Panel.Hud] = preset != Preset.Demo;
            panels[Panel.Telemetry] = preset == Preset.Diagnose;
            panels[Panel.Console] = preset == Preset.Diagnose;
            panels[Panel.Legend] = preset == Preset.Diagnose;
            if (preset == Preset.Demo) panels[Panel.Minimap] = false;  // the other presets leave the minimap as it was
            Current = preset;
            Modified = false;
        }

        /// <summary>Shows or hides a panel without marking the preset modified: for the minimap, which most presets leave as it
        /// is.</summary>
        public void Set(Panel p, bool on)
        {
            if (panels[p] == on) return;
            panels[p] = on;
        }

        public void Toggle(Overlay o)
        {
            overlays[o] = !overlays[o];
            Modified = true;
        }

        public void Toggle(Panel p)
        {
            panels[p] = !panels[p];
            Modified = true;
        }
    }
}
