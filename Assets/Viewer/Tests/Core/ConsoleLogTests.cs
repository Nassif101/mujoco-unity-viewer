using System.Collections.Generic;
using System.IO;
using System.Linq;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class ConsoleLogTests
    {
        [Test]
        public void ConsoleCollapsesRepeats()
        {
            var log = new ConsoleLog();
            for (var k = 0; k < 3; ++k) log.Add(Severity.Error, "simulation", 1.0 + k, 10.0 + k, "contact arm|wall");
            Assert.AreEqual(1, log.Entries.Count);
            Assert.AreEqual(3, log.Entries[0].Count);
            Assert.AreEqual(3.0, log.Entries[0].SimT);  // the latest occurrence's times
            log.Add(Severity.Error, "simulation", 4.0, 13.0, "contact panel|door");
            Assert.AreEqual(2, log.Entries.Count);
        }

        [Test]
        public void ConsoleIsBoundedAndCountsDrops()
        {
            var log = new ConsoleLog(cap: 2000, perFrame: 10000);
            for (var k = 0; k < 2500; ++k) log.Add(Severity.Info, "goal", k, k, "m" + k);
            Assert.AreEqual(2000, log.Entries.Count);
            Assert.AreEqual(500, log.Dropped);
            Assert.AreEqual("m500", log.Entries[0].Text);
        }

        [Test]
        public void ConsoleKeepsItsFrameBudget()
        {
            var log = new ConsoleLog(perFrame: 200);
            log.BeginFrame();
            for (var k = 0; k < 200; ++k) Assert.IsTrue(log.Add(Severity.Info, "viewer", null, k, "m" + k));
            Assert.IsFalse(log.Add(Severity.Info, "viewer", null, 200, "m200"));
            Assert.AreEqual(1, log.Dropped);
            log.BeginFrame();
            Assert.IsTrue(log.Add(Severity.Info, "viewer", null, 201, "m201"));
        }

        [Test]
        public void ConsoleFiltersBySeverityAndSubsystemAndSearch()
        {
            var log = new ConsoleLog();
            log.Add(Severity.Info, "goal", 1, 1, "goal_accepted 4");
            log.Add(Severity.Warning, "session", 2, 2, "behind");
            log.Add(Severity.Error, "simulation", 3, 3, "contact panel|door");
            Assert.AreEqual(2, log.Filter(Severity.Warning, null, null).Count());
            Assert.AreEqual(1, log.Filter(Severity.Info, new HashSet<string> { "goal" }, null).Count());
            Assert.AreEqual("contact panel|door", log.Filter(Severity.Info, null, "PANEL").Single().Text);
        }

        [Test]
        public void ConsoleExportsVisibleEntries()
        {
            var log = new ConsoleLog();
            log.Add(Severity.Warning, "session", 2.5, 100.0, "behind");
            log.Add(Severity.Warning, "session", 2.6, 100.1, "behind");
            var w = new StringWriter();
            ConsoleLog.Export(w, log.Filter(Severity.Info, null, null));
            StringAssert.Contains("warning", w.ToString());
            StringAssert.Contains("session", w.ToString());
            StringAssert.Contains("behind", w.ToString());
            StringAssert.Contains("x2", w.ToString());
        }

        static (Severity, string, string) Line(Frame f) => ConsoleLog.FromFrame(f);

        static Frame Event(string json) => Frames.Make(FrameType.Event, JObject.Parse(json));

        // A contact that goes on has another depth each time: it is one line all the same.
        [Test]
        public void RepeatedContactsWithDifferentDepthsCollapse()
        {
            var log = new ConsoleLog();
            foreach (var depth in new[] { "0.001", "0.0023", "0.0007" })
            {
                var (severity, subsystem, text) = ConsoleLog.FromFrame(Event(
                    "{\"event\":\"contact\",\"t\":1,\"robot_geom\":\"robot/panel\",\"other_geom\":\"site/door\",\"depth\":" + depth + "}"));
                log.Add(severity, subsystem, 1.0, 1.0, text);
            }
            Assert.AreEqual(1, log.Entries.Count);
            Assert.AreEqual(3, log.Entries[0].Count);
            Assert.AreEqual("contact of robot/panel with site/door", log.Entries[0].Text);
        }

        [Test]
        public void FramesBecomeLines()
        {
            Assert.AreEqual((Severity.Info, "goal", "goal 4 route accepted"), Line(Frames.Goal("route_accepted", 4, "tracking")));
            Assert.AreEqual((Severity.Warning, "goal", "goal 4 failed: no route"), Line(Frames.Goal("failed", 4, "failed", "no route")));
            Assert.AreEqual((Severity.Warning, "goal", "goal 4 blocked: a worker"), Line(Frames.Goal("blocked", 4, "tracking", "a worker")));
            Assert.AreEqual((Severity.Info, "goal", "destination accepted"), Line(Frames.Ack(1, "accepted", 4)));
            Assert.AreEqual((Severity.Warning, "goal", "destination refused: occupied"), Line(Frames.Ack(1, "rejected", 0, "occupied")));
            Assert.AreEqual((Severity.Warning, "goal", "cancel refused: no goal"), Line(Frames.Ack(1, "rejected", 0, "no goal", "cancel_goal")));
            Assert.AreEqual((Severity.Error, "session", "command refused: no"), Line(Event("{\"event\":\"error\",\"reason\":\"no\"}")));
            Assert.AreEqual((Severity.Warning, "session", "warning: no log"), Line(Event("{\"event\":\"warning\",\"reason\":\"no log\"}")));
            Assert.AreEqual((Severity.Error, "session", "the run is over: lost"), Line(Event("{\"event\":\"run_stopped\",\"t\":1,\"reason\":\"lost\"}")));
            Assert.AreEqual((Severity.Warning, "session", "the server cannot keep up with 1x: the run is the same, only slower"), Line(Event("{\"event\":\"behind\",\"achieved_speed\":0.8512,\"requested_speed\":1.0}")));
            Assert.AreEqual((Severity.Warning, "session", "3 frames left out: the viewer read too slowly"), Line(Event("{\"event\":\"dropped\",\"t\":1,\"frames\":3}")));
            Assert.AreEqual((Severity.Info, "session", "something new"), Line(Event("{\"event\":\"something_new\",\"t\":1}")));
        }

        [Test]
        public void OnlyTheRowsInViewAreDrawn()
        {
            Assert.AreEqual((0, 0), ConsoleLog.VisibleRange(0, 0f, 20f, 100f));
            Assert.AreEqual((0, 6), ConsoleLog.VisibleRange(2000, 0f, 20f, 100f));
            Assert.AreEqual((500, 6), ConsoleLog.VisibleRange(2000, 10000f, 20f, 100f));
            Assert.AreEqual((1994, 6), ConsoleLog.VisibleRange(2000, 1e9f, 20f, 100f));
            Assert.AreEqual((0, 3), ConsoleLog.VisibleRange(3, 50f, 20f, 100f));
        }
    }
}
