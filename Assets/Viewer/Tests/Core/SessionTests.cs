using System;
using System.Collections.Generic;
using System.Linq;
using MujocoViewer.Core;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    /// <summary>
    /// What a client received from a live session of wholebody-motion-planner: the first seconds after a destination, in a
    /// scenario with a pallet the robot's map lacks.
    /// </summary>
    public sealed class SessionTests
    {
        static List<Frame> Recorded()
        {
            var bytes = Frames.Fixture("session.bin");
            var frames = new List<Frame>();
            for (var at = 0; at < bytes.Length;)
            {
                Assert.IsTrue(FrameCodec.TryDecode(new ReadOnlySpan<byte>(bytes, at, bytes.Length - at), out var f, out var used));
                frames.Add(f);
                at += used;
            }
            return frames;
        }

        [Test]
        public void TheRecordedSessionDecodesFrameByFrame()
        {
            var types = Recorded().Select(f => f.Type).ToList();
            CollectionAssert.IsSubsetOf(new[]
            {
                FrameType.Hello, FrameType.Event, FrameType.State, FrameType.Scan, FrameType.Goal, FrameType.Route,
                FrameType.Plans, FrameType.Prediction,
            }, types);
            Assert.AreEqual(2, types.Count(t => t == FrameType.Hello), "the server's and the run's");
        }

        [Test]
        public void TheRecordedSessionGivesARouteAGoalAndAPlan()
        {
            var s = new ViewerState();
            var cloud = new LidarCloud();
            var sawScenarios = false;
            foreach (var f in Recorded())
            {
                if (f.Type == FrameType.Hello && f.Header["scenarios"] != null) sawScenarios = true;
                if (f.Type == FrameType.Event && (string)f.Header["event"] == "goal_ack")
                    s.Goal.NoteSubmitted((long)f.Header["client_request"], 0, 0, 0);
                s.Apply(f, 0.0);
                if (f.Type == FrameType.Scan) cloud.AddScan(f);
            }
            Assert.IsTrue(sawScenarios);
            Assert.AreEqual("v2_unknown_pallet_nav", (string)s.SessionHello["scenario"]);
            Assert.IsTrue(s.Goal.HasActiveGoal);
            Assert.AreEqual(MarkerState.Tracking, s.Goal.State);
            foreach (var c in new[] { "submit_goal", "cancel_goal", "route", "plans", "prediction" }) Assert.IsTrue(s.Has(c), c);
            Assert.Greater(s.RoutePath.Count, 10);
            Assert.Greater(s.Plan.Samples.Count, 10);
            Assert.IsFalse(s.PlanIsStale);
            Assert.Greater(s.Prediction.States.Count, 10);
            Assert.IsFalse(s.PredictionIsStale);
            Assert.Greater(cloud.Count, 1000);
            Assert.IsTrue(s.TrySample(0.0, 0.0, out var p));
            var start = s.SessionHello["start"];
            Assert.Less(Math.Abs(p.X - (double)start[0]) + Math.Abs(p.Y - (double)start[1]), 2.0);
            // the points are around the robot, in the map frame
            var near = cloud.Visible().Count(q => Math.Abs(q.position.X - p.X) < 15 && Math.Abs(q.position.Y - p.Y) < 15);
            Assert.Greater(near, cloud.Count / 2);
            Assert.AreEqual(604, ((Newtonsoft.Json.Linq.JArray)s.SessionHello["site_boxes"]).Count);
            StringAssert.Contains("MPC", string.Join("\n", TelemetryText.Lines(s.LastStateHeader)));
        }
    }
}
