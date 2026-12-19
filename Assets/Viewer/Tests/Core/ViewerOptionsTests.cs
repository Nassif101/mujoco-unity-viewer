using System;
using MujocoViewer.Core;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class ViewerOptionsTests
    {
        static ViewerOptions Parse(params string[] args)
        {
            var all = new string[args.Length + 1];
            all[0] = "MujocoViewer";
            args.CopyTo(all, 1);
            return ViewerOptions.Parse(all);
        }

        [Test]
        public void Defaults()
        {
            var o = Parse();
            Assert.AreEqual(("localhost", 7700), (o.Host, o.Port));
            Assert.IsNull(o.Scenario);
            Assert.AreEqual((1, 1.0, "Balanced"), (o.Seed, o.Speed, o.Quality));
            Assert.IsNull(o.FrameTimes);
        }

        [Test]
        public void ReadsEveryOptionAndLeavesUnitysAlone()
        {
            var o = Parse("-screen-width", "1920", "-host", "robot.local", "-port", "7701", "-scenario", "showcase_nav", "-seed", "3",
                "-speed", "0.5", "-quality", "High Fidelity", "-frame-times", "f.csv", "-logFile", "log.txt");
            Assert.AreEqual(("robot.local", 7701, "showcase_nav", 3), (o.Host, o.Port, o.Scenario, o.Seed));
            Assert.AreEqual((0.5, "High Fidelity", "f.csv"), (o.Speed, o.Quality, o.FrameTimes));
        }

        [Test]
        public void AWrongValueNamesItsOption()
        {
            foreach (var args in new[]
                     {
                         new[] { "-port", "x" }, new[] { "-port", "0" }, new[] { "-port", "70000" }, new[] { "-port" }, new[] { "-seed", "1.5" },
                         new[] { "-seed", "-1" }, new[] { "-speed", "fast" }, new[] { "-speed", "0" }, new[] { "-speed", "NaN" }, new[] { "-scenario" },
                     })
                StringAssert.Contains(args[0], Assert.Throws<ArgumentException>(() => Parse(args)).Message, string.Join(" ", args));
        }
    }
}
