using System.Linq;
using System.Numerics;
using MujocoViewer.Core;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class LidarCloudTests
    {
        static float[] Hits(int n, float hit = 0f) => Enumerable.Repeat(hit, n).ToArray();

        [Test]
        public void PointsStandWhereTheFrameHasThem()
        {
            var cloud = new LidarCloud();
            cloud.AddScan(Frames.Scan(1.0, 1.1, 0f, 1f, 2f));
            var points = cloud.Visible().ToList();
            CollectionAssert.AreEqual(new[] { (new Vector3(0, 0, 1), 0), (new Vector3(1, 0, 1), 1), (new Vector3(2, 0, 1), 2) }, points);
        }

        [Test]
        public void KeepsHalfASecondAndAtMostTwentyThousandPoints()
        {
            var cloud = new LidarCloud();
            cloud.AddScan(Frames.Scan(1.0, 1.1, Hits(10)));
            cloud.AddScan(Frames.Scan(1.3, 1.4, Hits(10)));
            cloud.AddScan(Frames.Scan(1.6, 1.7, Hits(10)));  // 1.1 < 1.7 - 0.5: the first goes
            Assert.AreEqual(20, cloud.Visible().Count());
            var big = new LidarCloud();
            for (var k = 0; k < 8; ++k) big.AddScan(Frames.Scan(2.0 + 0.1 * k, 2.1 + 0.1 * k, Hits(20000)));
            Assert.LessOrEqual(big.Count, 20000);
            Assert.GreaterOrEqual(big.Scans, 5, "every scan thinned, none of the half second dropped");
            Assert.Greater(big.Count, 15000);
        }

        [Test]
        public void HitsOnTheGroundAndOnTheRobotItselfAreLeftOut()
        {
            var cloud = new LidarCloud();
            cloud.AddScan(Frames.Scan(1.0, 1.1, 0f, 3f, 4f, 5f, 6f));
            CollectionAssert.AreEqual(new[] { 0, 6 }, cloud.Visible().Select(p => p.hitClass));
        }

        [Test]
        public void ClearsAndCountsItsVersions()
        {
            var cloud = new LidarCloud();
            cloud.AddScan(Frames.Scan(1.0, 1.1, Hits(4)));
            var version = cloud.Version;
            cloud.Clear();
            Assert.AreEqual(0, cloud.Count);
            Assert.AreNotEqual(version, cloud.Version);
            cloud.AddScan(Frames.Make(FrameType.Scan, new Newtonsoft.Json.Linq.JObject()));
            Assert.AreEqual(0, cloud.Count, "a scan without points");
        }
    }
}
