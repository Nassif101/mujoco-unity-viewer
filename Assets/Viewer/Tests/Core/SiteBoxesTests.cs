using System;
using System.Diagnostics;
using System.Linq;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class SiteBoxesTests
    {
        static JObject Box(double x, double y, double z, double sx, double sy, double sz, double roll = 0, double pitch = 0, double yaw = 0) =>
            new JObject
            {
                ["name"] = "b", ["center"] = new JArray(x, y, z), ["size"] = new JArray(sx, sy, sz), ["rpy"] = new JArray(roll, pitch, yaw),
            };

        static SiteBoxes Site(params JObject[] boxes) => SiteBoxes.FromHello(new JObject { ["site_boxes"] = new JArray(boxes.Cast<object>().ToArray()) });

        static bool Occupied(MapFrame m, double x, double y)
        {
            var (px, py) = m.WorldToPixel(x, y);
            return m.Pixels[(int)py * m.Width + (int)px] == 0;
        }

        [Test]
        public void ReadsEveryBoxWithItsTilt()
        {
            var b = Site(Box(1, 2, 3, 4, 5, 6, 0.1, 0.2, 0.3)).Boxes.Single();
            Assert.AreEqual((1.0, 2.0, 3.0, 4.0, 5.0, 6.0), (b.X, b.Y, b.Z, b.SizeX, b.SizeY, b.SizeZ));
            Assert.AreEqual((0.1, 0.2, 0.3), (b.Roll, b.Pitch, b.Yaw));
            // a positive pitch lowers the front
            var front = new SiteBox { SizeX = 2, SizeY = 0.1, SizeZ = 0.1, Pitch = 0.5 }.Corners().OrderByDescending(c => c.x).First();
            Assert.Less(front.z, -0.3);
            Assert.AreEqual(0, SiteBoxes.FromHello(null).Boxes.Count);
            Assert.AreEqual(0, SiteBoxes.FromHello(JObject.Parse("{\"site_boxes\":[{\"name\":\"x\"},5,{\"center\":[0,null,1],\"size\":[1,1,1]}]}")).Boxes.Count);
        }

        [Test]
        public void AMapMarksATurnedBoxWhereItStands()
        {
            var m = MapFrame.Of(Site(Box(3, 4, 0.5, 2, 1, 1, yaw: Math.PI / 2)));  // 1 m along x, 2 m along y
            Assert.AreEqual(0.05, m.Resolution);
            Assert.IsTrue(Occupied(m, 3.4, 4.9) && Occupied(m, 2.6, 3.1));
            Assert.IsFalse(Occupied(m, 3.6, 4) || Occupied(m, 3, 5.1));
            Assert.AreEqual(20 * 40, m.Pixels.Count(p => p == 0), 130, "about a pixel of margin");
            var turned = MapFrame.Of(Site(Box(0, 0, 0.5, 2, 2, 1, yaw: Math.PI / 4)));
            Assert.IsTrue(Occupied(turned, 1.3, 0));
            Assert.IsFalse(Occupied(turned, 0.9, 0.9));
            var left = MapFrame.Of(Site(Box(0, 0, 0.5, 2, 0.4, 1, yaw: Math.PI / 6)));  // counterclockwise: towards y
            Assert.IsTrue(Occupied(left, 0.78, 0.45));
            Assert.IsFalse(Occupied(left, 0.78, -0.45));
            var rolled = MapFrame.Of(Site(Box(0, 0, 1.0, 1, 1, 2, roll: 0.5)), maxHeight: 0.4);  // its low end towards y
            Assert.IsTrue(rolled.Pixels.Any(v => v == 0));
            Assert.Greater(new SiteBox { SizeX = 1, SizeY = 1, SizeZ = 2, Roll = 0.5 }.Corners().OrderBy(c => c.z).First().y, -0.1);
        }

        [Test]
        public void AThinWallStaysAWallWhereverItStands()
        {
            foreach (var extent in new[] { 20.0, 300.0 })
                for (var i = 0; i < 40; ++i)
                {
                    var x = 3 + 0.0137 * i;
                    var m = MapFrame.Of(Site(Box(x, 5, 1, 0.02, 10, 2), Box(extent, extent, 0.5, 1, 1, 1)));
                    for (var y = 0.5; y < 9.5; y += 0.5) Assert.IsTrue(Occupied(m, x, y), $"{extent} m, x {x}, y {y}");
                }
        }

        [Test]
        public void APointPickedOnTheMapIsThePlaceOnTheSite()
        {
            var m = MapFrame.Of(Site(Box(-120, 40, 0.5, 1, 1, 1), Box(90, -70, 0.5, 1, 1, 1)));
            var (px, py) = m.WorldToPixel(12.5, -3.25);
            var (x, y) = m.PixelToWorld(px, py);
            Assert.AreEqual(12.5, x, 1e-9);
            Assert.AreEqual(-3.25, y, 1e-9);
            Assert.That(px, Is.InRange(0, m.Width));
            Assert.That(py, Is.InRange(0, m.Height));
        }

        [Test]
        public void WhatIsOverheadOrFlatOnTheGroundLeavesTheMapFree()
        {
            var m = MapFrame.Of(Site(Box(0, 0, 2.5, 1, 1, 1), Box(3, 0, 0, 1, 1, 0.08), Box(6, 0, 1.0, 1, 1, 1)));
            Assert.IsFalse(Occupied(m, 0, 0), "its bottom is at 2 m");
            Assert.IsFalse(Occupied(m, 3, 0), "a plate of 4 cm");
            Assert.IsTrue(Occupied(m, 6, 0), "its bottom is at 0.5 m");
        }

        [Test]
        public void NoBoxesGiveAnEmptyTenMeterMap()
        {
            var m = MapFrame.Of(Site());
            Assert.AreEqual((200, 200), (m.Width, m.Height));
            Assert.AreEqual((-5.0, -5.0), (m.OriginX, m.OriginY));
            Assert.IsTrue(m.Pixels.All(p => p == 254));
        }

        [Test]
        public void TenThousandBoxesAreQuick()
        {
            var random = new Random(1);
            var site = Site(Enumerable.Range(0, 10000).Select(i => Box(200 * random.NextDouble(), 200 * random.NextDouble(), 0.5,
                2 * random.NextDouble(), random.NextDouble(), 1, yaw: 6 * random.NextDouble())).ToArray());
            var watch = Stopwatch.StartNew();
            var m = MapFrame.Of(site);
            Assert.Less(watch.Elapsed.TotalSeconds, 3.0);  // about 0.2 s; a shared machine may be slow
            Assert.LessOrEqual(Math.Max(m.Width, m.Height), 2000, "a large site has coarser pixels");
        }

        // The map the test bed ships for its site, and the one made of the same boxes
        [Test]
        public void TheBoxesOfTheKnownSiteGiveItsMap()
        {
            var own = MapFrame.Load(Frames.MapYaml);
            FrameCodec.TryDecode(Frames.Fixture("session.bin"), out _, out var first);
            FrameCodec.TryDecode(new ReadOnlySpan<byte>(Frames.Fixture("session.bin")).Slice(first), out var hello, out _);
            var made = MapFrame.Of(SiteBoxes.FromHello(hello.Header), maxHeight: 0.6);
            int same = 0, all = 0;
            for (var row = 10; row < own.Height - 10; row += 3)
                for (var col = 10; col < own.Width - 10; col += 3)
                {
                    var (x, y) = own.PixelToWorld(col + 0.5, row + 0.5);
                    var (px, py) = made.WorldToPixel(x, y);
                    if (px < 0 || py < 0 || px >= made.Width || py >= made.Height) continue;
                    ++all;
                    if (Occupied(made, x, y) == (own.Pixels[row * own.Width + col] == 0)) ++same;
                }
            Assert.Greater(all, 50000);
            Assert.Greater((double)same / all, 0.97);
        }
    }
}
