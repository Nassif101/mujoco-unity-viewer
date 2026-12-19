using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;

namespace MujocoViewer.Core.Tests
{
    /// <summary>The server's frames, as the tests need them.</summary>
    internal static class Frames
    {
        static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path);

        public static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(Here(), "Fixtures", name));
        public static string MapYaml => Path.Combine(Here(), "..", "..", "..", "StreamingAssets", "Viewer", "construction_site_v2.yaml");

        public static Frame Make(FrameType type, JObject header, params float[][] blocks) =>
            new Frame { Type = type, Header = header, Blocks = blocks };

        public static Frame ServerHello() => Make(FrameType.Hello,
            new JObject { ["schema"] = 3, ["server"] = "mujoco-site-testbed", ["scenarios"] = new JArray("a", "b") });

        public static Frame RunHello(string scenario = "v2_open_yard_nav") => Make(FrameType.Hello, new JObject
        {
            ["schema"] = 3, ["scenario"] = scenario, ["seed"] = 1, ["lidar"] = true, ["start"] = new JArray(1.0, 2.0, 0.0),
            ["boxes"] = new JArray(new JObject { ["name"] = "crate" }),
            ["controller"] = new JObject { ["name"] = "planner", ["capabilities"] = new JArray("submit_goal", "cancel_goal") },
        });

        public static Frame State(double t, float x, float yaw = 0f, float v = 0f, JObject controller = null)
        {
            var header = new JObject
            {
                ["t"] = t, ["contacts"] = 0,
                ["movers"] = new JArray { new JArray("worker", 1.0, 2.0) },  // an initializer nests; the constructor would flatten
                ["bodies"] = new JArray { new JArray("reserved/0", 3.0, 4.0, 0.9, 0.5) },
            };
            if (controller != null) header["controller"] = controller;
            return Make(FrameType.State, header, new[] { x, 0f, yaw, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f }, new float[9],
                new[] { v, 0.05f, 0f, 0f, 0f, 0f, 0f, 0f });
        }

        public static Frame Goal(string evt, long id, string state, string reason = "") => Make(FrameType.Goal, new JObject
        {
            ["t"] = 1.0, ["event"] = evt, ["goal_id"] = id, ["state"] = state, ["reason"] = reason,
            ["target"] = new JArray(5.0, 6.0, 0.5), ["route_id"] = 0,
        });

        public static Frame Ack(long request, string action, long id = 0, string reason = "", string command = "submit_goal") =>
            Make(FrameType.Event, new JObject
            {
                ["event"] = "goal_ack", ["command"] = command, ["client_request"] = request, ["action"] = action,
                ["goal_id"] = id, ["reason"] = reason,
            });

        public static Frame Route(long goalId, long routeId) => Make(FrameType.Route,
            new JObject { ["t"] = 1.0, ["goal_id"] = goalId, ["route_id"] = routeId }, new[] { 0f, 0f, 0f, 1f, 2f, 0.5f });

        /// <summary>A medium plan along x at 1 m/s: 1 s, a state every 0.1 s.</summary>
        public static Frame Plan(long goalId, double t, long planId = 1)
        {
            var rows = new List<float>();
            for (var k = 0; k <= 10; ++k)
                rows.AddRange(new[] { 0.1f * k, 0.1f * k, 0f, 0f, 0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f });
            return Make(FrameType.Plans, new JObject
            {
                ["t"] = t, ["plan_id"] = planId, ["goal_id"] = goalId, ["route_id"] = 1, ["status"] = "ok", ["homotopy"] = "left",
            }, rows.ToArray());
        }

        public static Frame Prediction(double t, string status = "ok") => Make(FrameType.Prediction,
            new JObject { ["t"] = t, ["status"] = status, ["stage_dt"] = 0.2 },
            new[] { 0f, 0f, 3f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0f, -3f, 1f, 0f, 0f, 0f, 0f, 0f });

        /// <summary>A scan of points one behind the other along x, at height 1, with what each hit.</summary>
        public static Frame Scan(double tStart, double tEnd, params float[] hits) => Make(FrameType.Scan,
            new JObject { ["t"] = tEnd, ["t_start"] = tStart, ["scan"] = 1, ["rays"] = hits.Length },
            hits.SelectMany((h, i) => new float[] { i, 0f, 1f }).ToArray(), hits, new float[hits.Length]);

        public static ViewerState InRun()
        {
            var s = new ViewerState();
            s.Apply(RunHello(), 0.0);
            return s;
        }
    }
}
