using System;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class ViewerStateTests
    {
        [Test]
        public void ARunsHelloSaysWhatItCanShow()
        {
            var s = Frames.InRun();
            Assert.IsTrue(s.Has("submit_goal"));
            Assert.IsFalse(s.Has("teleport"));
            Assert.IsTrue(s.HasLidar);
            Assert.AreEqual(1, s.Boxes.Count);
            s.Apply(Frames.ServerHello(), 0.1);  // after connecting again: the old run may be gone
            Assert.IsNull(s.SessionHello);
            Assert.IsFalse(s.Has("submit_goal"));
            Assert.IsFalse(s.HasLidar);
            CollectionAssert.AreEqual(new[] { "a", "b" }, s.Scenarios);
        }

        [Test]
        public void ANewSessionHelloForgetsTheOldSession()
        {
            foreach (var hello in new[] { Frames.RunHello(), Frames.ServerHello() })
            {
                var s = Frames.InRun();
                s.Apply(Frames.State(1.0, 0f), 0.0);
                s.Apply(Frames.Goal("accepted", 4, "planning"), 0.0);
                s.Apply(Frames.Route(4, 8), 0.0);
                s.Apply(Frames.Plan(4, 1.0), 0.0);
                s.Apply(Frames.Prediction(1.0), 0.0);
                Assert.AreEqual(2, s.RoutePath.Count);
                Assert.AreEqual(1, s.Movers.Count);
                Assert.IsNotNull(s.Plan);
                Assert.IsNotNull(s.Prediction);
                s.Apply(hello, 1.0);
                Assert.AreEqual(0, s.RoutePath.Count);
                Assert.AreEqual(0, s.RouteId);
                Assert.AreEqual(MarkerState.None, s.Goal.State);
                Assert.AreEqual(0, s.Goal.GoalId);
                Assert.IsFalse(s.TrySample(0.04, 1.0, out _));
                Assert.AreEqual(0, s.Movers.Count);
                Assert.AreEqual(0, s.Bodies.Count);
                Assert.IsNull(s.Plan);
                Assert.IsNull(s.Prediction);
                Assert.IsNull(s.LastStateHeader);
            }
        }

        [Test]
        public void ControllerValuesComeFromTheStatesControllerObject()
        {
            var s = Frames.InRun();
            s.Apply(Frames.State(1.0, 0f), 0.0);
            Assert.IsFalse(s.Holding, "a controller that says nothing");
            s.Apply(Frames.State(1.02, 0f, controller: new JObject { ["status"] = "holding", ["holding"] = true }), 0.0);
            Assert.IsTrue(s.Holding);
            s.Apply(Frames.State(1.04, 0f, controller: new JObject { ["status"] = "ok", ["holding"] = false }), 0.0);
            Assert.IsFalse(s.Holding);
            Assert.AreEqual("ok", (string)s.LastStateHeader["controller"]["status"]);
            Assert.AreEqual("holding", (string)s.StateHeaderAt(1.03)["controller"]["status"], "what belongs to the state shown");
            Assert.IsNull(s.StateHeaderAt(0.5));
        }

        [Test]
        public void TheRouteAndThePlanAreTheActiveGoalsOnly()
        {
            var s = Frames.InRun();
            s.Apply(Frames.Route(4, 8), 0.0);
            s.Apply(Frames.Plan(4, 1.0), 0.0);
            Assert.AreEqual(0, s.RoutePath.Count, "no goal yet");
            Assert.IsNull(s.Plan);
            s.Apply(Frames.Goal("accepted", 4, "planning"), 0.0);
            s.Apply(Frames.Route(4, 8), 0.0);
            s.Apply(Frames.Plan(4, 1.0), 0.0);
            Assert.AreEqual(8, s.RouteId);
            Assert.AreEqual((1.0, 2.0, 0.5), (s.RoutePath[1].x, s.RoutePath[1].y, Math.Round(s.RoutePath[1].yaw, 6)));
            Assert.AreEqual(1, s.Plan.PlanId);
            s.Apply(Frames.Goal("rejected", 0, null), 0.0);  // another destination, refused
            Assert.AreEqual(8, s.RouteId);
            Assert.IsNotNull(s.Plan);
            s.Apply(Frames.Goal("accepted", 5, "planning"), 0.0);  // a new goal: the old one's go at once
            Assert.AreEqual(0, s.RoutePath.Count);
            Assert.IsNull(s.Plan);
            s.Apply(Frames.Route(4, 8), 0.0);  // late
            s.Apply(Frames.Plan(4, 1.1, 2), 0.0);
            Assert.AreEqual(0, s.RoutePath.Count);
            Assert.IsNull(s.Plan);
            s.Apply(Frames.Route(5, 9), 0.0);
            s.Apply(Frames.Plan(5, 1.2, 3), 0.0);
            s.Apply(Frames.Goal("reached", 5, "reached"), 0.0);
            Assert.AreEqual(0, s.RoutePath.Count);
            Assert.IsNull(s.Plan);
        }

        [Test]
        public void ADestinationCountsAsAcceptedOnlyAfterItsAck()
        {
            var s = Frames.InRun();
            s.Goal.NoteSubmitted(1, 5.0, 6.0, 0.5);
            Assert.AreEqual(MarkerState.Pending, s.Goal.State);
            s.Apply(Frames.State(1.0, 0f), 0.0);
            s.Apply(Frames.Ack(9, "accepted", 3), 0.0);  // the answer to something else
            Assert.AreEqual(MarkerState.Pending, s.Goal.State);
            s.Apply(Frames.Ack(1, "accepted", 4), 0.0);
            Assert.AreEqual(MarkerState.Planning, s.Goal.State);
            Assert.AreEqual(4, s.Goal.GoalId);
            s.Goal.NoteSubmitted(2, 9.0, 9.0, 0.0);
            s.Apply(Frames.Make(FrameType.Event, new JObject { ["event"] = "error", ["reason"] = "no run" }), 0.0);
            Assert.IsNull(s.Goal.PendingTarget, "an error answers it too");
            Assert.AreEqual(MarkerState.Planning, s.Goal.State, "the goal that is driven to stays");
        }

        [Test]
        public void AnOldPlanOrPredictionIsStale()
        {
            var s = Frames.InRun();
            Assert.IsFalse(s.PlanIsStale || s.PredictionIsStale, "none is not stale");
            s.Apply(Frames.Goal("accepted", 4, "planning"), 0.0);
            s.Apply(Frames.Plan(4, 1.0), 0.0);
            s.Apply(Frames.Prediction(1.0), 0.0);
            s.Apply(Frames.State(1.9, 0f), 0.0);
            Assert.IsFalse(s.PlanIsStale || s.PredictionIsStale);
            s.Apply(Frames.State(1.92, 0f, controller: new JObject { ["holding"] = true }), 0.0);
            Assert.IsTrue(s.PredictionIsStale, "the robot holds: the MPC makes no plan");
            Assert.IsFalse(s.PlanIsStale);
            s.Apply(Frames.State(2.1, 0f), 0.0);
            Assert.IsTrue(s.PlanIsStale && s.PredictionIsStale);
        }

        [Test]
        public void SampleInterpolatesAtLag()
        {
            var s = new ViewerState();
            s.NoteRunning(true, 0.0);  // a running stream is shown at the lag; a paused one at its newest State
            s.Apply(Frames.State(1.00, 0f), 0.0);
            s.Apply(Frames.State(1.02, 1f, 0f, 0.4f), 0.0);
            s.Apply(Frames.State(1.06, 3f), 0.0);
            Assert.IsTrue(s.TrySample(0.04, 0.0, out var sample));
            Assert.AreEqual(1.02, sample.T, 1e-9);
            Assert.AreEqual(1.0, sample.X, 1e-6);
            Assert.AreEqual(0.4, sample.V, 1e-6);
            Assert.AreEqual(6, sample.Joints.Length);
            Assert.AreEqual(0.6, sample.Joints[5], 1e-6);

            var w = new ViewerState();  // yaw interpolates the short way across +-pi
            w.NoteRunning(true, 0.0);
            w.Apply(Frames.State(0.00, 0f, 3.1f), 0.0);
            w.Apply(Frames.State(0.02, 0f, -3.1f), 0.0);
            w.Apply(Frames.State(0.05, 0f, -3.1f), 0.0);
            Assert.IsTrue(w.TrySample(0.04, 0.0, out var across));
            Assert.AreEqual(0.01, across.T, 1e-9);
            Assert.AreEqual(0.0, Math.Abs(Math.IEEERemainder(across.Yaw - Math.PI, 2 * Math.PI)), 1e-3);
        }

        [Test]
        public void SampleAdvancesBetweenStatesWithWallTime()
        {
            var s = new ViewerState();
            s.NoteRunning(true, 10.0);
            for (var k = 0; k <= 5; ++k) s.Apply(Frames.State(1.0 + 0.02 * k, k), 10.0 + 0.08 * k);  // 0.25x: 20 ms per 80 ms
            Assert.IsTrue(s.TrySample(0.04, 10.40, out var a));
            Assert.AreEqual(1.06, a.T, 1e-6);
            Assert.IsTrue(s.TrySample(0.04, 10.44, out var b));
            Assert.AreEqual(1.07, b.T, 1e-6);
            Assert.AreEqual(3.5, b.X, 1e-4);  // halfway between the States at 1.06 and 1.08
            Assert.IsTrue(s.TrySample(0.04, 20.0, out var late));
            Assert.AreEqual(1.10, late.T, 1e-6);  // the newest State: no extrapolation
            Assert.IsTrue(s.TrySample(0.04, 10.45, out var back));
            Assert.AreEqual(1.10, back.T, 1e-6);  // the display time never runs backwards
        }

        // States come every 20 ms on average but 8 to 40 ms apart. At 60 frames a second each must still show about
        // 16.7 ms more of the simulation, or the robot stutters.
        [Test]
        public void UnevenArrivalsGiveAnEvenAdvancePerFrame()
        {
            var s = new ViewerState();
            s.NoteRunning(true, 0.0);
            var gaps = new[] { 0.008, 0.032, 0.020, 0.012, 0.028, 0.040, 0.010, 0.010 };
            double arrival = 0.0, simT = 0.0;
            var k = 0;
            var last = double.NaN;
            for (var frame = 0; frame < 300; ++frame)
            {
                var wall = frame / 60.0;
                while (arrival <= wall)
                {
                    s.Apply(Frames.State(simT, (float)simT), arrival);
                    simT += 0.02;
                    arrival += gaps[k++ % gaps.Length];
                }
                Assert.IsTrue(s.TrySample(0.1, wall, out var sample));
                if (frame >= 60 && !double.IsNaN(last))  // after a second to settle
                {
                    var advance = (sample.T - last) * 1000;
                    Assert.That(advance, Is.InRange(13.0, 20.5), $"frame {frame}: {advance:F1} ms");
                }
                last = sample.T;
            }
        }

        [Test]
        public void ASpeedChangeDoesNotFreezeTheDisplay()
        {
            var s = new ViewerState();
            s.NoteRunning(true, 0.0);
            var gaps = new[] { 0.008, 0.032, 0.020, 0.012, 0.028, 0.040, 0.010, 0.010 };
            double arrival = 0.0, simT = 0.0, change = 3.0;
            var k = 0;
            var last = double.NaN;
            var noted = false;
            for (var frame = 0; frame < 420; ++frame)  // at 60 frames a second, 4x for 3 s, then 1x
            {
                var wall = frame / 60.0;
                if (!noted && wall >= change)
                {
                    s.NoteSpeedChange(1.0, wall);
                    noted = true;
                }
                while (arrival <= wall)
                {
                    s.Apply(Frames.State(simT, (float)simT), arrival);
                    simT += 0.02;
                    arrival += arrival < change ? 0.005 : gaps[k++ % gaps.Length];
                }
                Assert.IsTrue(s.TrySample(0.1, wall, out var sample));
                if (wall >= change + 0.25 && !double.IsNaN(last))
                {
                    var advance = (sample.T - last) * 1000;
                    Assert.That(advance, Is.InRange(8.0, 25.0), $"t {wall:F2} s: {advance:F1} ms");
                }
                last = sample.T;
            }
        }

        [Test]
        public void TheClockStartsAnewWithTheRunAndJumpsOverAGap()
        {
            var s = new ViewerState();
            s.NoteRunning(true, 0.0);
            for (var k = 0; k <= 50; ++k) s.Apply(Frames.State(5.0 + 0.02 * k, k), 0.02 * k);
            Assert.IsTrue(s.TrySample(0.1, 1.0, out var before));
            Assert.AreEqual(5.9, before.T, 0.05);
            s.Apply(Frames.State(9.0, 9f), 1.02);  // frames were left out
            Assert.IsTrue(s.TrySample(0.1, 1.03, out var after));
            Assert.AreEqual(8.9, after.T, 1e-6);
            s.Apply(Frames.State(0.0, 0f), 1.04);  // another run
            Assert.IsTrue(s.TrySample(0.1, 1.05, out var anew));
            Assert.AreEqual(0.0, anew.T, 1e-9);
        }

        [Test]
        public void PausedShowsTheNewestState()
        {
            var s = new ViewerState();
            s.Apply(Frames.State(1.00, 0f), 0.0);
            s.Apply(Frames.State(1.02, 1f), 0.0);
            Assert.IsTrue(s.TrySample(0.1, 0.5, out var sample));
            Assert.AreEqual(1.02, sample.T, 1e-9);
            s.Apply(Frames.State(1.04, 2f), 0.6);  // a step
            Assert.IsTrue(s.TrySample(0.1, 0.61, out sample));
            Assert.AreEqual(1.04, sample.T, 1e-9);
        }

        [Test]
        public void AStateOlderThanTheLimitIsStale()
        {
            var s = new ViewerState();
            s.Apply(Frames.State(1.0, 0f), 10.0);
            s.NoteRunning(true, 10.0);
            Assert.IsFalse(s.IsStale(10.4));
            Assert.IsTrue(s.IsStale(10.6));
            s.NoteRunning(false, 10.6);
            Assert.IsFalse(s.IsStale(20.0), "paused: nothing is due");
            s.NoteRunning(true, 30.0);
            Assert.IsFalse(s.IsStale(30.4), "counted from the request to run");
            Assert.IsTrue(s.IsStale(30.6));
            Assert.AreEqual(0.6, s.SilentFor(30.6), 1e-9);
        }

        [Test]
        public void HellosAndAStoppedRunEndTheRunning()
        {
            var s = new ViewerState();
            var stopped = Frames.Make(FrameType.Event, new JObject { ["event"] = "run_stopped", ["reason"] = "x" });
            foreach (var f in new[] { Frames.ServerHello(), Frames.RunHello(), stopped })
            {
                s.NoteRunning(true, 0.0);
                s.Apply(f, 0.1);
                Assert.IsFalse(s.Running, f.Type.ToString());
                Assert.IsFalse(s.IsStale(9.0));
            }
            Assert.AreEqual("x", s.Ended);
            s.Apply(Frames.RunHello(), 1.0);
            Assert.IsNull(s.Ended, "a new run");
        }

        [Test]
        public void ARunFoundAfterConnectingIsAResumedOne()
        {
            var s = new ViewerState();
            s.Apply(Frames.ServerHello(), 0.0);
            s.Apply(Frames.RunHello(), 0.0);
            Assert.IsTrue(s.Resumed);
            s.Apply(Frames.RunHello(), 0.0);
            Assert.IsFalse(s.Resumed, "a reset's");
            s.Apply(Frames.ServerHello(), 0.0);
            s.NoteResetSent();  // the server had no run: the first Hello is the new one's
            s.Apply(Frames.RunHello(), 0.0);
            Assert.IsFalse(s.Resumed);
        }

        [Test]
        public void MoversBodiesAndAchievedSpeed()
        {
            var s = new ViewerState();
            for (var k = 0; k <= 100; ++k) s.Apply(Frames.State(k * 0.02, 0f), 10.0 + k * 0.01);  // 2 s of simulation in 1 s
            Assert.AreEqual(("worker", 1.0, 2.0), s.Movers[0]);
            Assert.AreEqual(("reserved/0", 3.0, 4.0, 0.9, 0.5), s.Bodies[0]);
            Assert.AreEqual(2.0, s.AchievedSpeed(11.0), 1e-6);
        }

        [Test]
        public void AFrameOfAnUnknownTypeIsLeftAlone()
        {
            var s = Frames.InRun();
            s.Apply(Frames.Make((FrameType)99, new JObject()), 0.0);
            Assert.IsNotNull(s.SessionHello);
            Assert.AreEqual(0, s.Events.Count);
        }

        [Test]
        public void EveryNewRouteIsAnother()
        {
            var s = Frames.InRun();
            s.Apply(Frames.Goal("accepted", 1, "planning"), 0.0);
            s.Apply(Frames.Route(1, 1), 0.0);
            var version = s.RouteVersion;
            s.Apply(Frames.RunHello(), 0.0);
            s.Apply(Frames.Goal("accepted", 1, "planning"), 0.0);
            s.Apply(Frames.Route(1, 1), 0.0);
            Assert.AreNotEqual(version, s.RouteVersion, "also with the same numbers");
        }
    }
}
