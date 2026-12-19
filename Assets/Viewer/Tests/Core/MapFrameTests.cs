using System.IO;
using MujocoViewer.Core;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class MapFrameTests
    {
        [Test]
        public void PixelWorldRoundTripAtCorners()
        {
            var m = MapFrame.Load(Frames.MapYaml);
            Assert.AreEqual((1000, 800), (m.Width, m.Height));
            Assert.AreEqual(0.05, m.Resolution, 1e-12);
            Assert.AreEqual((-25.0, -20.0), (m.OriginX, m.OriginY));
            Assert.AreEqual(m.Width * m.Height, m.Pixels.Length);
            foreach (var (px, py) in new[] { (0.0, 0.0), ((double)m.Width, (double)m.Height) })
            {
                var w = m.PixelToWorld(px, py);
                var p = m.WorldToPixel(w.x, w.y);
                Assert.AreEqual(px, p.px, 1e-9);
                Assert.AreEqual(py, p.py, 1e-9);
            }
            Assert.AreEqual((-25.0, 20.0), m.PixelToWorld(0, 0), "row 0 is at the map's largest y");
            var cell = m.PixelToWorld(0.5, m.Height - 0.5);
            Assert.AreEqual(-24.975, cell.x, 1e-9);
            Assert.AreEqual(-19.975, cell.y, 1e-9);
        }

        [Test]
        public void AnInvalidMapFileIsNamedInTheError()
        {
            var yaml = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".yaml");
            File.WriteAllText(yaml, "resolution: 0.05\n");
            var e = Assert.Throws<InvalidDataException>(() => MapFrame.Load(yaml));
            StringAssert.Contains(yaml, e.Message);
            File.Delete(yaml);
        }

        [Test]
        public void AGestureSetsThePlaceAndTheHeading()
        {
            Assert.AreEqual((1.0, 1.0, 0.0), MinimapGesture.Target((1, 1), (2, 1), (0, 0)));
            var (x, y, yaw) = MinimapGesture.Target((1, 1), (1.1, 1), (1, 0));  // too short a drag: away from the robot
            Assert.AreEqual((1.0, 1.0), (x, y));
            Assert.AreEqual(System.Math.PI / 2, yaw, 1e-9);
            Assert.AreEqual((1.0, 1.0, 0.0), MinimapGesture.Target((1, 1), (1, 1), (1, 1)));
        }
    }
}
