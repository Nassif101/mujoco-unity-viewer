using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class PlanTests
    {
        [Test]
        public void AMediumPlanDecodes()
        {
            var p = MediumPlan.FromFrame(Frames.Plan(4, 2.5, 7));
            Assert.AreEqual((7L, 4L, 2.5), (p.PlanId, p.GoalId, p.T));
            Assert.AreEqual(("ok", "left"), (p.Status, p.Homotopy));
            Assert.AreEqual(11, p.Samples.Count);
            Assert.AreEqual(9, p.Samples[0].Length);
            Assert.AreEqual(0.5, p.Samples[0][8], 1e-6);
            Assert.AreEqual(1.0, p.HorizonS, 1e-6);
            Assert.AreEqual(0.25, p.StateAt(0.25)[0], 1e-6);
            Assert.AreEqual(0.0, p.StateAt(-1.0)[0], 1e-6);
            Assert.AreEqual(1.0, p.StateAt(9.0)[0], 1e-6);
        }

        [Test]
        public void AnEmptyPlanHasNoStates()
        {
            var p = MediumPlan.FromFrame(Frames.Make(FrameType.Plans, new JObject()));
            Assert.AreEqual(0, p.Samples.Count);
            Assert.AreEqual(0.0, p.HorizonS);
            Assert.IsNull(p.StateAt(0.1));
            Assert.IsNull(MpcPrediction.FromFrame(Frames.Make(FrameType.Prediction, new JObject())).StateAt(0.1));
        }

        [Test]
        public void APredictionDecodes()
        {
            var p = MpcPrediction.FromFrame(Frames.Prediction(3.0));
            Assert.AreEqual((3.0, 0.2, 2), (p.T, p.StageDt, p.States.Count));
            Assert.IsFalse(p.Held);
            var half = p.StateAt(0.1);
            Assert.AreEqual(0.5, half[0], 1e-6);
            Assert.AreEqual(0.5, half[3], 1e-6);
            Assert.AreEqual(3.1416, System.Math.Abs(half[2]), 1e-3, "yaw the short way, over pi");
            Assert.AreEqual(1.0, p.StateAt(5.0)[0], 1e-6);
            Assert.AreEqual(0.0, p.StateAt(-5.0)[0], 1e-6);
        }

        [Test]
        public void OnlyADrivenPredictionIsNotHeld()
        {
            foreach (var (status, held) in new[] { ("ok", false), ("fallback", false), ("holding", true), ("failed", true), ("new", true), ("", true) })
                Assert.AreEqual(held, MpcPrediction.FromFrame(Frames.Prediction(1.0, status)).Held, status);
        }

        [Test]
        public void TheTraveledPathIsBoundedAndSpaced()
        {
            var path = new PathHistory(cap: 10, minSpacingM: 0.02);
            path.Add(0, 0);
            path.Add(0.01, 0);
            Assert.AreEqual(1, path.Points.Count);
            for (var k = 1; k < 30; ++k) path.Add(0.02 * k + 1e-9 * k, 0);
            Assert.AreEqual(10, path.Points.Count);
            Assert.AreEqual(0.58, path.Points[9].x, 1e-6);
        }
    }
}
