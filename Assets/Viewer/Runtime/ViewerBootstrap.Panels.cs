using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using MujocoViewer.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MujocoViewer
{
    /// <summary>What the overlays, the panels and the status line show.</summary>
    public sealed partial class ViewerBootstrap
    {
        private readonly StatusMessage message = new StatusMessage(5.0);
        private List<string> lastWarnings = new List<string>();
        private string optionsError;
        private bool inUnityLog;
        private float fps;
        private List<(double wall, double shown)> frameTimes;

        void UpdateOverlays()
        {
            planOverlay.Present(state.Plan, state.PlanIsStale, overlays[Overlay.PlanPath], overlays[Overlay.Ghosts], overlays[Overlay.Sweep]);
            prediction.Present(state.Prediction, state.PredictionIsStale, overlays[Overlay.Prediction]);
            traveled.Present(traveledPath, overlays[Overlay.Traveled]);
            route.Present(state, overlays[Overlay.Route]);
            goals.Present(state.Goal);
            lidar.Present(overlays[Overlay.Lidar]);
            legend.Visible = overlays[Panel.Legend];
            if (legend.Visible) BuildLegend();
        }

        void BuildLegend()
        {
            legend.Title = $"Preset {overlays.Current}{(overlays.Modified ? " (changed)" : "")}: P next preset, 1-7 overlays, L legend";
            legend.Rows.Clear();
            void Row(int key, string name, Color color, Overlay o, string note) =>
                legend.Rows.Add((key.ToString(), name, color, overlays[o], note));
            void Sub(string name, Color color) => legend.Rows.Add(("", "    " + name, color, true, ""));

            var plans = !state.Has("plans") ? "not sent" : state.Plan == null ? "none" : state.PlanIsStale ? "old" : "";
            Row(1, "Route", ViewerPalette.Route, Overlay.Route, state.RouteId == 0 ? "none" : "");
            Row(2, "Traveled path", ViewerPalette.Robot, Overlay.Traveled, "");
            Row(3, "Medium plan, path", ViewerPalette.Medium, Overlay.PlanPath, plans);
            Row(4, "Medium plan, ghosts", ViewerPalette.WithAlpha(ViewerPalette.Medium, 0.6f), Overlay.Ghosts, plans);
            Row(5, "Medium plan, sweep of the panel", ViewerPalette.WithAlpha(ViewerPalette.Medium, 0.35f), Overlay.Sweep, plans);
            Row(6, "Lidar points", LidarOverlay.ColorOf(1), Overlay.Lidar, state.HasLidar ? "" : "the lidar is off");
            if (overlays[Overlay.Lidar] && state.HasLidar)
                foreach (var (hit, name) in new[] { (0, "site"), (1, "scenario obstacle"), (2, "worker, placed body"), (6, "other") })
                    Sub("on " + name, LidarOverlay.ColorOf(hit));
            var p = state.Prediction;
            Row(7, "MPC plan", PredictionOverlay.ColorOf(false, false), Overlay.Prediction,
                p == null ? "none" : state.PredictionIsStale ? "old" : p.Held ? $"not driven: {p.Status}" : "");
            if (overlays[Overlay.Prediction]) Sub("not driven: the robot holds or brakes", PredictionOverlay.ColorOf(true, false));
            Sub("a plan older than 1 s", PredictionOverlay.ColorOf(false, true));
        }

        void BuildTelemetry(double wall)
        {
            string Number(double v, string format) =>
                double.IsNaN(v) || double.IsInfinity(v) ? TelemetryText.None : v.ToString(format, CultureInfo.InvariantCulture);
            var lines = telemetry.Lines;
            lines.Clear();
            lines.AddRange(TelemetryText.Lines(state.StateHeaderAt(shownT) ?? state.LastStateHeader));
            var plan = state.Plan;
            lines.Add(plan == null ? "Medium plan " + TelemetryText.None
                : $"Medium plan {plan.PlanId}: {plan.Status}, {plan.Homotopy}, {Number(plan.HorizonS, "0.0")} s long, {Number(state.NewestStateT - plan.T, "0.0")} s old");
            var p = state.Prediction;
            lines.Add(p == null ? "MPC plan " + TelemetryText.None
                : $"MPC plan: {p.Status}{(p.Held ? ", not driven" : "")}, {Number(state.NewestStateT - p.T, "0.0")} s old");
            var g = state.Goal;
            lines.Add($"Goal {(g.GoalId == 0 ? TelemetryText.None : g.GoalId.ToString())}: {g.Text}");
            lines.Add("Viewer");
            lines.Add($"  stream {Number(state.SilentFor(wall), "0.00")} s old, {client.Dropped} frames dropped, {client.Malformed} malformed");
            lines.Add($"  {Number(fps, "0")} frames per second{(QualitySettings.vSyncCount == 2 ? " (every second refresh)" : "")}");
        }

        void UpdatePanels(double wall)
        {
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.1f);
            float w = Screen.width, h = Screen.height;
            var mapArea = overlays[Panel.Minimap] && map != null ? PanelLayout.Minimap(w, h, map.Width, map.Height) : default;
            var right = mapArea.width > 0 ? mapArea.xMin : w;
            consolePanel.Visible = overlays[Panel.Console];
            consolePanel.Area = PanelLayout.Console(w, h, right);
            var bottom = consolePanel.Visible ? consolePanel.Area.yMin : h;
            telemetry.Visible = overlays[Panel.Telemetry];
            telemetry.Area = PanelLayout.Telemetry(w, h, bottom, right);
            legend.Area = PanelLayout.Legend(w, h, legend.Rows.Count, bottom, right);
            robotCamera.InputBlocked = freeCamera.InputBlocked = Mouse.current != null && PanelLayout.PointerOver(Mouse.current.position.ReadValue(), h, mapArea,
                consolePanel.Visible ? consolePanel.Area : default, telemetry.Visible ? telemetry.Area : default,
                legend.Visible ? legend.Area : default);
            if (telemetry.Visible) BuildTelemetry(wall);

            hud.Visible = overlays[Panel.Hud];
            hud.Scenarios = state.Scenarios;
            var hello = state.SessionHello;
            hud.Status = $"{client.Status} {options.Host}:{options.Port} | " +
                (hello == null ? "no run" : $"{(string)hello["scenario"]}, seed {(string)hello["seed"]}") +
                $" | t {(double.IsNaN(shownT) ? "-" : shownT.ToString("F2", CultureInfo.InvariantCulture))} s | " +
                (choice.Pending && client.Status != ConnectionStatus.SchemaMismatch ? choice.RunThen ? "starting" : "starting, paused"
                    : state.Ended != null ? "the run is over"
                    : state.Running ? FormattableString.Invariant($"{state.AchievedSpeed(wall):0.00}x of {speed:0.##}x")
                    : FormattableString.Invariant($"paused ({speed:0.##}x)")) + $" | {view} camera";
            var warnings = new List<string>();
            if (client.Status == ConnectionStatus.SchemaMismatch) warnings.Add("the server speaks another version of the protocol");
            if (state.IsStale(wall)) warnings.Add(FormattableString.Invariant($"old picture: nothing has come for {state.SilentFor(wall):0.0} s"));
            if (state.Ended != null) warnings.Add($"the run is over; press F1 to start another: {state.Ended}");
            if (siteNotice != null && hello != null) warnings.Add(siteNotice);
            if (optionsError != null) warnings.Add("command line: " + optionsError);
            hud.Warning = string.Join(" | ", warnings);
            foreach (var warning in StatusMessage.Added(lastWarnings, warnings)) Note(Severity.Warning, "viewer", warning);
            lastWarnings = warnings;
            hud.Message = message.Text(wall);
        }

        /// <summary>A message of the viewer's own: in the status line for a while, and in the console.</summary>
        void Say(string text)
        {
            message.Set(text, Time.realtimeSinceStartupAsDouble);
            Note(Severity.Warning, "viewer", text);
        }

        void Note(Severity severity, string subsystem, string text) =>
            Console.Add(severity, subsystem, double.IsNaN(shownT) ? (double?)null : shownT, Time.realtimeSinceStartupAsDouble, text);

        void OnUnityLog(string text, string stackTrace, LogType type)
        {
            if (inUnityLog || type == LogType.Log) return;
            inUnityLog = true;  // the console's own warnings do not come back
            Note(type == LogType.Warning ? Severity.Warning : Severity.Error, "viewer", "Unity: " + text.Split('\n')[0]);
            inUnityLog = false;
        }

        // One line per picture: the wall time and the simulation time shown.
        void WriteFrameTimes()
        {
            if (frameTimes == null) return;
            try
            {
                using var w = new StreamWriter(options.FrameTimes, false);
                w.WriteLine($"# {Screen.width}x{Screen.height}, {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
                w.WriteLine("wall_s,shown_s");
                var inv = CultureInfo.InvariantCulture;
                foreach (var (wall, shown) in frameTimes)
                    w.WriteLine(wall.ToString("F5", inv) + "," + (double.IsNaN(shown) ? "" : shown.ToString("F5", inv)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("the frame times could not be written: " + e.Message);
            }
            frameTimes = null;
        }
    }
}
