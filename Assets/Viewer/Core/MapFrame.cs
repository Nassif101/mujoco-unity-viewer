using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace MujocoViewer.Core
{
    /// <summary>
    /// The map the minimap draws and destinations are picked on: a map_server YAML file and its PGM image. Pixel coordinates
    /// are continuous from the image's top left corner, so row 0 is at the map's largest y.
    /// </summary>
    public sealed class MapFrame
    {
        const int MaxPixels = 2000;  // on the longer side of a map made of boxes

        public double Resolution { get; private set; }
        public double OriginX { get; private set; }
        public double OriginY { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }

        /// <summary>The PGM's values, row-major from the top row (0 occupied, 254 free, 205 unknown).</summary>
        public byte[] Pixels { get; private set; }

        public static MapFrame Load(string yamlPath)
        {
            var m = new MapFrame();
            var dir = Path.GetDirectoryName(Path.GetFullPath(yamlPath));
            string image = null;
            foreach (var raw in File.ReadAllLines(yamlPath))
            {
                var line = raw.Split('#')[0].Trim();
                var colon = line.IndexOf(':');
                if (colon < 0) continue;
                var key = line.Substring(0, colon).Trim();
                var value = line.Substring(colon + 1).Trim();
                if (key == "image") image = value.Trim('"', '\'');
                else if (key == "resolution") m.Resolution = Number(value);
                else if (key == "origin")
                {
                    var parts = value.Trim('[', ']').Split(',');
                    m.OriginX = Number(parts[0]);
                    m.OriginY = Number(parts[1]);
                }
            }
            if (image == null || m.Resolution <= 0) throw new InvalidDataException(yamlPath + ": no image or resolution");
            m.ReadPgm(File.ReadAllBytes(Path.Combine(dir, image)));
            return m;
        }

        /// <summary>
        /// The site's boxes from above: occupied where one stands in the robot's height, between 0.05 m and
        /// <paramref name="maxHeight"/>, at least a pixel wide. 0.05 m a pixel, or more for a site of more than 100 m.
        /// </summary>
        public static MapFrame Of(SiteBoxes site, double maxHeight = 1.5)
        {
            var (minX, minY, maxX, maxY) = site.Extent(1.0);
            var m = new MapFrame { OriginX = minX, OriginY = minY, Resolution = Math.Max(0.05, Math.Max(maxX - minX, maxY - minY) / MaxPixels) };
            m.Width = Math.Max(1, (int)Math.Ceiling((maxX - minX) / m.Resolution));
            m.Height = Math.Max(1, (int)Math.Ceiling((maxY - minY) / m.Resolution));
            m.Pixels = new byte[m.Width * m.Height];
            for (var i = 0; i < m.Pixels.Length; ++i) m.Pixels[i] = 254;
            foreach (var box in site.Boxes)
            {
                var corners = box.Corners();
                if (corners.Max(c => c.z) < 0.05 || corners.Min(c => c.z) > maxHeight) continue;
                m.Fill(corners);
            }
            return m;
        }

        // Every pixel whose center lies under the corners' convex hull (in a row, the hull's span is that of the lines between
        // any two corners), and every one that such a line runs through: a thin wall stays a wall.
        void Fill((double x, double y, double z)[] corners)
        {
            var p = corners.Select(c => WorldToPixel(c.x, c.y)).ToArray();
            for (var row = Math.Max(0, (int)Math.Floor(p.Min(c => c.py))); row < Height && row <= p.Max(c => c.py); ++row)
            {
                double from = double.PositiveInfinity, to = double.NegativeInfinity, y = row + 0.5;
                for (var i = 0; i < p.Length; ++i)
                    for (var k = i + 1; k < p.Length; ++k)
                    {
                        var (a, b) = (p[i], p[k]);
                        if ((a.py - y) * (b.py - y) > 0 || a.py == b.py) continue;
                        var x = a.px + (y - a.py) / (b.py - a.py) * (b.px - a.px);
                        from = Math.Min(from, x);
                        to = Math.Max(to, x);
                    }
                for (var col = Math.Max(0, (int)Math.Ceiling(from - 0.5)); col < Width && col + 0.5 <= to; ++col) Pixels[row * Width + col] = 0;
            }
            for (var i = 0; i < p.Length; ++i)
                for (var k = i + 1; k < p.Length; ++k)
                {
                    double dx = p[k].px - p[i].px, dy = p[k].py - p[i].py;
                    var steps = (int)Math.Min(4 * MaxPixels, Math.Ceiling(2 * Math.Max(Math.Abs(dx), Math.Abs(dy))) + 1);
                    for (var s = 0; s <= steps; ++s)
                    {
                        int col = (int)Math.Floor(p[i].px + dx * s / steps), row = (int)Math.Floor(p[i].py + dy * s / steps);
                        if (col >= 0 && row >= 0 && col < Width && row < Height) Pixels[row * Width + col] = 0;
                    }
                }
        }

        public (double x, double y) PixelToWorld(double px, double py) =>
            (OriginX + px * Resolution, OriginY + (Height - py) * Resolution);

        public (double px, double py) WorldToPixel(double x, double y) =>
            ((x - OriginX) / Resolution, Height - (y - OriginY) / Resolution);

        void ReadPgm(byte[] data)
        {
            var at = 0;
            if (Token(data, ref at) != "P5") throw new InvalidDataException("the map image is not a binary PGM (P5)");
            Width = int.Parse(Token(data, ref at), CultureInfo.InvariantCulture);
            Height = int.Parse(Token(data, ref at), CultureInfo.InvariantCulture);
            var max = int.Parse(Token(data, ref at), CultureInfo.InvariantCulture);
            if (max > 255) throw new InvalidDataException("16-bit PGM maps are not supported");
            ++at;  // the single whitespace before the raster
            if (data.Length - at < Width * Height) throw new InvalidDataException("the map image is truncated");
            Pixels = new byte[Width * Height];
            Array.Copy(data, at, Pixels, 0, Pixels.Length);
        }

        static string Token(byte[] data, ref int at)
        {
            for (;;)
            {
                while (at < data.Length && char.IsWhiteSpace((char)data[at])) ++at;
                if (at < data.Length && data[at] == '#')
                {
                    while (at < data.Length && data[at] != '\n') ++at;
                    continue;
                }
                break;
            }
            var start = at;
            while (at < data.Length && !char.IsWhiteSpace((char)data[at])) ++at;
            return Encoding.ASCII.GetString(data, start, at - start);
        }

        static double Number(string s) => double.Parse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>The minimap's press-drag-release gesture as a goal pose.</summary>
    public static class MinimapGesture
    {
        /// <summary>
        /// The press sets the position; a drag of at least <paramref name="minDragM"/> sets the heading toward the
        /// release, and a shorter one keeps the heading from the robot to the point (0 on the robot).
        /// </summary>
        public static (double x, double y, double yaw) Target((double x, double y) press, (double x, double y) release,
            (double x, double y) robot, double minDragM = 0.3)
        {
            double dx = release.x - press.x, dy = release.y - press.y;
            if (dx * dx + dy * dy >= minDragM * minDragM) return (press.x, press.y, Math.Atan2(dy, dx));
            dx = press.x - robot.x;
            dy = press.y - robot.y;
            return (press.x, press.y, dx == 0 && dy == 0 ? 0.0 : Math.Atan2(dy, dx));
        }
    }
}
