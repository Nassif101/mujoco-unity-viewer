using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MujocoViewer.Core
{
    /// <summary>A box of the site: its center and size (m) and its roll, pitch and yaw (rad), R = Rz Ry Rx.</summary>
    public sealed class SiteBox
    {
        public string Name = "";
        public double X, Y, Z, SizeX, SizeY, SizeZ, Roll, Pitch, Yaw;

        /// <summary>The corners in the map frame.</summary>
        public (double x, double y, double z)[] Corners()
        {
            double cr = Math.Cos(Roll), sr = Math.Sin(Roll), cp = Math.Cos(Pitch), sp = Math.Sin(Pitch), cy = Math.Cos(Yaw), sy = Math.Sin(Yaw);
            var corners = new (double, double, double)[8];
            for (var i = 0; i < 8; ++i)
            {
                double x = (i & 1) == 0 ? -SizeX / 2 : SizeX / 2, y = (i & 2) == 0 ? -SizeY / 2 : SizeY / 2, z = (i & 4) == 0 ? -SizeZ / 2 : SizeZ / 2;
                (y, z) = (y * cr - z * sr, y * sr + z * cr);
                (x, z) = (x * cp + z * sp, -x * sp + z * cp);
                (x, y) = (x * cy - y * sy, x * sy + y * cy);
                corners[i] = (X + x, Y + y, Z + z);
            }
            return corners;
        }
    }

    /// <summary>The site as a run's Hello gives it, for a viewer without the site's art.</summary>
    public sealed class SiteBoxes
    {
        public IReadOnlyList<SiteBox> Boxes { get; private set; } = Array.Empty<SiteBox>();

        /// <summary>The Hello's <c>site_boxes</c>; missing or malformed boxes are skipped.</summary>
        public static SiteBoxes FromHello(JObject hello) => new SiteBoxes
        {
            Boxes = (hello?["site_boxes"] as JArray ?? new JArray()).Select(Read).Where(b => b != null).ToList(),
        };

        static SiteBox Read(JToken b)
        {
            double[] Three(string key) =>
                b[key] is JArray a && a.All(v => v.Type == JTokenType.Integer || v.Type == JTokenType.Float)
                    ? a.Select(v => (double)v).ToArray() : Array.Empty<double>();
            if (!(b is JObject)) return null;
            double[] c = Three("center"), s = Three("size"), r = Three("rpy");
            if (c.Length != 3 || s.Length != 3) return null;
            if (r.Length != 3) r = new double[3];
            return new SiteBox
            {
                Name = b["name"]?.ToString() ?? "", X = c[0], Y = c[1], Z = c[2], SizeX = s[0], SizeY = s[1], SizeZ = s[2],
                Roll = r[0], Pitch = r[1], Yaw = r[2],
            };
        }

        /// <summary>The boxes' extent on the ground with <paramref name="margin"/> around it; without boxes, a 10 m square around the origin.</summary>
        public (double minX, double minY, double maxX, double maxY) Extent(double margin)
        {
            if (Boxes.Count == 0) return (-5, -5, 5, 5);
            double minX = double.PositiveInfinity, minY = minX, maxX = double.NegativeInfinity, maxY = maxX;
            foreach (var (x, y, _) in Boxes.SelectMany(b => b.Corners()))
            {
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
            return (minX - margin, minY - margin, maxX + margin, maxY + margin);
        }
    }
}
