using System;
using System.Collections.Generic;
using System.Numerics;

namespace MujocoViewer.Core
{
    /// <summary>
    /// The lidar's points of the last <c>keepS</c> seconds, in the map frame. Each scan is thinned to its share of
    /// <c>maxPoints</c> when it comes; hits on the ground, the robot and its panel are left out; the buffers are reused.
    /// What a point hit: 0 site, 1 scenario obstacle, 2 worker or placed body, 3 ground, 4 robot, 5 panel, 6 other.
    /// </summary>
    public sealed class LidarCloud
    {
        static bool Hidden(int hit) => hit >= 3 && hit <= 5;

        sealed class Scan
        {
            public double TEnd;
            public readonly List<(Vector3 position, int hitClass)> Points = new List<(Vector3, int)>();
        }

        readonly double keepS;
        readonly int maxPoints;
        readonly List<Scan> scans = new List<Scan>();
        readonly Stack<Scan> free = new Stack<Scan>();

        public LidarCloud(double keepS = 0.5, int maxPoints = 20000)
        {
            this.keepS = keepS;
            this.maxPoints = maxPoints;
        }

        public int Count { get; private set; }
        public int Scans => scans.Count;

        /// <summary>Incremented on every change, so that a mesh is built again only when the cloud changed.</summary>
        public int Version { get; private set; }

        /// <summary>A Scan frame: block 0 the points (x, y, z each), block 1 what each hit.</summary>
        public void AddScan(Frame frame)
        {
            if (frame.Blocks.Length < 2) return;
            var xyz = frame.Blocks[0];
            var hitClass = frame.Blocks[1];
            var tEnd = (double?)frame.Header["t"] ?? 0.0;
            var tStart = (double?)frame.Header["t_start"] ?? tEnd;
            var n = Math.Min(xyz.Length / 3, hitClass.Length);
            var visible = 0;
            for (var i = 0; i < n; ++i)
                if (!Hidden((int)hitClass[i])) ++visible;
            var period = Math.Max(1e-3, tEnd - tStart);
            var budget = Math.Max(1, (int)(maxPoints * Math.Min(1.0, period / keepS)));
            var stride = Math.Max(1, (visible + budget - 1) / budget);
            var scan = free.Count > 0 ? free.Pop() : new Scan();
            scan.Points.Clear();
            scan.TEnd = tEnd;
            for (int i = 0, v = 0; i < n; ++i)
            {
                var hit = (int)hitClass[i];
                if (Hidden(hit)) continue;
                if (v++ % stride == 0) scan.Points.Add((new Vector3(xyz[3 * i], xyz[3 * i + 1], xyz[3 * i + 2]), hit));
            }
            scans.Add(scan);
            Count += scan.Points.Count;
            for (var k = scans.Count - 1; k >= 0; --k)
                if (scans[k].TEnd < tEnd - keepS) Drop(k);
            while (Count > maxPoints && scans.Count > 1) Drop(0);
            ++Version;
        }

        void Drop(int k)
        {
            Count -= scans[k].Points.Count;
            free.Push(scans[k]);
            scans.RemoveAt(k);
        }

        public IEnumerable<(Vector3 position, int hitClass)> Visible()
        {
            foreach (var scan in scans)
                foreach (var p in scan.Points) yield return p;
        }

        public void Clear()
        {
            while (scans.Count > 0) Drop(scans.Count - 1);
            ++Version;
        }
    }
}
