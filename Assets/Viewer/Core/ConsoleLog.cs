using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace MujocoViewer.Core
{
    public enum Severity
    {
        Info,
        Warning,
        Error,
    }

    public sealed class ConsoleEntry
    {
        public Severity Severity;
        public string Subsystem;
        public double? SimT;
        public double Wall;
        public string Text;
        public int Count = 1;
    }

    /// <summary>
    /// The console's lines. A repeat of the newest one (same severity, subsystem and text) is counted in it; at most
    /// <c>cap</c> lines are kept, and at most <c>perFrame</c> added between two <see cref="BeginFrame"/>; what does not fit
    /// is counted in <see cref="Dropped"/>.
    /// </summary>
    public sealed class ConsoleLog
    {
        readonly int cap;
        readonly int perFrame;
        readonly List<ConsoleEntry> entries = new List<ConsoleEntry>();
        int addedThisFrame;

        public ConsoleLog(int cap = 2000, int perFrame = 200)
        {
            this.cap = cap;
            this.perFrame = perFrame;
        }

        public IReadOnlyList<ConsoleEntry> Entries => entries;
        public long Dropped { get; private set; }

        /// <summary>Incremented on every change, so the panel rebuilds its text only when the log changed.</summary>
        public int Version { get; private set; }

        public void BeginFrame() => addedThisFrame = 0;

        public bool Add(Severity severity, string subsystem, double? simT, double wall, string text)
        {
            if (addedThisFrame >= perFrame)
            {
                ++Dropped;
                return false;
            }
            ++addedThisFrame;
            ++Version;
            var last = entries.Count > 0 ? entries[entries.Count - 1] : null;
            if (last != null && last.Severity == severity && last.Subsystem == subsystem && last.Text == text)
            {
                ++last.Count;
                last.SimT = simT;
                last.Wall = wall;
                return true;
            }
            entries.Add(new ConsoleEntry { Severity = severity, Subsystem = subsystem, SimT = simT, Wall = wall, Text = text ?? "" });
            if (entries.Count > cap)
            {
                Dropped += entries.Count - cap;
                entries.RemoveRange(0, entries.Count - cap);
            }
            return true;
        }

        /// <param name="subsystems">The subsystems shown, or null for all.</param>
        /// <param name="search">A case-insensitive text filter, or null or empty for none.</param>
        public IEnumerable<ConsoleEntry> Filter(Severity minimum, ISet<string> subsystems, string search) =>
            entries.Where(e => e.Severity >= minimum && (subsystems == null || subsystems.Contains(e.Subsystem)) &&
                               (string.IsNullOrEmpty(search) || e.Text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));

        /// <summary>The rows in view of a scroll view with rows of one height: the first, and how many.</summary>
        public static (int first, int count) VisibleRange(int rows, float scrollY, float rowHeight, float viewHeight)
        {
            if (rows <= 0) return (0, 0);
            var inView = (int)Math.Ceiling(viewHeight / rowHeight) + 1;
            var first = Math.Max(0, Math.Min((int)Math.Floor(Math.Max(0f, scrollY) / rowHeight), rows - inView));
            return (first, Math.Min(inView, rows - first));
        }

        public static string Format(ConsoleEntry e)
        {
            var inv = CultureInfo.InvariantCulture;
            var t = e.SimT.HasValue ? "t " + e.SimT.Value.ToString("F2", inv) : "t -";
            var count = e.Count > 1 ? " x" + e.Count.ToString(inv) : "";
            return $"[{e.Severity.ToString().ToLowerInvariant()}] {e.Subsystem} {t} (wall {e.Wall.ToString("F2", inv)}) {e.Text}{count}";
        }

        public static void Export(TextWriter writer, IEnumerable<ConsoleEntry> visible)
        {
            foreach (var e in visible) writer.WriteLine(Format(e));
            writer.Flush();
        }

        /// <summary>An Event or Goal frame as a console line.</summary>
        public static (Severity severity, string subsystem, string text) FromFrame(Frame frame)
        {
            var h = frame.Header;
            var name = (string)h["event"] ?? "event";
            var reason = string.IsNullOrEmpty((string)h["reason"]) ? "" : ": " + (string)h["reason"];
            if (frame.Type == FrameType.Goal)
            {
                var bad = name == "failed" || name == "timed_out" || name == "blocked";
                return (bad ? Severity.Warning : Severity.Info, "goal", $"goal {(string)h["goal_id"]} {name.Replace('_', ' ')}{reason}");
            }
            switch (name)
            {
                case "contact":  // without the depth, which differs each time
                    return (Severity.Error, "simulation", $"contact of {(string)h["robot_geom"]} with {(string)h["other_geom"]}");
                case "error": return (Severity.Error, "session", "command refused" + reason);
                case "warning": return (Severity.Warning, "session", "warning" + reason);
                case "run_stopped": return (Severity.Error, "session", "the run is over" + reason);
                case "behind":  // without the speed it reached, which differs each time
                    var speed = ((double?)h["requested_speed"] ?? 0.0).ToString("0.##", CultureInfo.InvariantCulture);
                    return (Severity.Warning, "session", $"the server cannot keep up with {speed}x: the run is the same, only slower");
                case "dropped": return (Severity.Warning, "session", $"{(string)h["frames"]} frames left out: the viewer read too slowly");
                case "goal_ack":
                    var what = (string)h["command"] == "cancel_goal" ? "cancel" : "destination";
                    var done = (string)h["action"] == "accepted" || (string)h["action"] == "applied";
                    return (done ? Severity.Info : Severity.Warning, "goal", $"{what} {(done ? "accepted" : "refused")}{reason}");
                default: return (Severity.Info, "session", name.Replace('_', ' ') + reason);
            }
        }
    }
}
