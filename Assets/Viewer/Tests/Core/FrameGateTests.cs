using System.Collections.Generic;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class FrameGateTests
    {
        [Test]
        public void APlanWaitsForItsTimeAndKeepsTheOrder()
        {
            var gate = new FrameGate();
            var got = new List<FrameType>();
            void Apply(Frame f) => got.Add(f.Type);
            gate.Offer(Frames.State(1.0, 0f), Apply);
            gate.Offer(Frames.Plan(4, 1.0), Apply);
            gate.Offer(Frames.Scan(0.9, 1.0, 0f), Apply);
            gate.Offer(Frames.State(1.1, 0f), Apply);
            gate.Offer(Frames.Goal("reached", 4, "reached"), Apply);
            CollectionAssert.AreEqual(new[] { FrameType.State, FrameType.Scan, FrameType.State }, got);
            gate.Release(0.99, Apply);
            Assert.AreEqual(3, got.Count);
            gate.Release(1.0, Apply);
            Assert.AreEqual(FrameType.Plans, got[3]);
            Assert.AreEqual(4, got.Count, "the goal's end is of 1.1");
            gate.Release(1.1, Apply);
            Assert.AreEqual(FrameType.Goal, got[4]);
        }

        // The shown time never reaches a State that no other follows.
        [Test]
        public void TheEndOfARunIsToldAtOnceAfterWhatIsHeld()
        {
            var gate = new FrameGate();
            var got = new List<FrameType>();
            void Apply(Frame f) => got.Add(f.Type);
            gate.Offer(Frames.State(1.0, 0f), Apply);
            gate.Offer(Frames.Goal("failed", 4, "failed"), Apply);
            gate.Offer(Frames.Make(FrameType.Event, new JObject { ["event"] = "run_stopped", ["reason"] = "x" }), Apply);
            CollectionAssert.AreEqual(new[] { FrameType.State, FrameType.Goal, FrameType.Event }, got);
        }

        [Test]
        public void AHelloDropsWhatIsHeldAndWhatComesBeforeAnyStatePasses()
        {
            var gate = new FrameGate();
            var got = new List<FrameType>();
            void Apply(Frame f) => got.Add(f.Type);
            gate.Offer(Frames.Goal("accepted", 1, "planning"), Apply);
            Assert.AreEqual(1, got.Count);
            gate.Offer(Frames.State(5.0, 0f), Apply);
            gate.Offer(Frames.Plan(1, 5.0), Apply);
            gate.Offer(Frames.RunHello(), Apply);
            gate.Release(100.0, Apply);
            CollectionAssert.AreEqual(new[] { FrameType.Goal, FrameType.State, FrameType.Hello }, got);
        }
    }
}
