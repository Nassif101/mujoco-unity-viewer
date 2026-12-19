using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class ViewerCommandsTests
    {
        static void AssertJson(string expected, JObject actual) =>
            Assert.IsTrue(JToken.DeepEquals(JObject.Parse(expected), actual), $"expected {expected}, got {actual}");

        [Test]
        public void CommandsAreTheProtocols()
        {
            var c = new ViewerCommands();
            AssertJson("{\"cmd\":\"hello\",\"schema\":3}", c.Hello());
            AssertJson("{\"cmd\":\"reset\",\"scenario\":\"x\",\"seed\":7}", c.Reset("x", 7));
            AssertJson("{\"cmd\":\"run\",\"speed\":2.0}", c.Run(2.0));
            AssertJson("{\"cmd\":\"pause\"}", c.Pause());
            AssertJson("{\"cmd\":\"step\",\"n\":5}", c.Step(5));
            AssertJson("{\"cmd\":\"submit_goal\",\"target\":[1.0,2.0,0.5],\"client_request\":1}", c.SubmitGoal(1, 2, 0.5));
            AssertJson("{\"cmd\":\"cancel_goal\",\"client_request\":2}", c.CancelGoal());
            Assert.AreEqual(2, c.LastClientRequest);
        }

        [Test]
        public void TheSpeedLadderHasItsEnds()
        {
            Assert.AreEqual(2.0, SpeedLadder.Up(1.0));
            Assert.AreEqual(4.0, SpeedLadder.Up(4.0));
            Assert.AreEqual(1.0, SpeedLadder.Up(0.7));
            Assert.AreEqual(0.5, SpeedLadder.Down(1.0));
            Assert.AreEqual(0.25, SpeedLadder.Down(0.25));
        }
    }
}
