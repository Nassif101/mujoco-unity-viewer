using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MujocoViewer.Core
{
    /// <summary>The telemetry panel's lines from a State frame's header; "—" for what was not received.</summary>
    public static class TelemetryText
    {
        public const string None = "—";

        public static string Of(JToken v) => v == null || v.Type == JTokenType.Null ? None
            : v.Type == JTokenType.Float ? ((double)v).ToString("0.###", CultureInfo.InvariantCulture)
            : v.Type == JTokenType.String ? (string)v
            : v.Type == JTokenType.Boolean ? ((bool)v ? "yes" : "no") : v.ToString(Formatting.None);

        public static List<string> Lines(JObject state)
        {
            var c = state?["controller"] as JObject;
            return new List<string>
            {
                "Robot",
                $"  contacts {Of(state?["contacts"])}   closest {Of(state?["min_clearance_m"])} m",
                "Planner",
                $"  MPC {Of(c?["status"])}   follows a medium plan: {Of(c?["following"])}",
                $"  medium plans {Of(c?["medium_plans"])}   stopped by the stop check {Of(c?["stop_holds"])}",
                $"  scans {Of(c?["scans"])}   perceived boxes {Of(c?["perceived_boxes"])}",
            };
        }
    }
}
