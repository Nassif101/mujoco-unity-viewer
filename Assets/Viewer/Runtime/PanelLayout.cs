using UnityEngine;

namespace MujocoViewer
{
    /// <summary>
    /// Where the panels go, so that they never overlap: the minimap at the top right, the console at the bottom left of it, the
    /// telemetry and the legend side by side below the status line and above the console.
    /// </summary>
    public static class PanelLayout
    {
        const float Top = 140f, Gap = 8f, TelemetryWidth = 440f, LegendWidth = 440f;

        public static Rect Minimap(float w, float h, int mapWidth, int mapHeight)
        {
            var width = Mathf.Min(w * 0.28f, 640f);
            var height = width * mapHeight / mapWidth;
            var room = h - 136f - 60f;
            if (height > room)
            {
                height = Mathf.Max(80f, room);
                width = height * mapWidth / mapHeight;
            }
            return new Rect(w - width - 16, 136, width + 8, height + 52);
        }

        /// <param name="rightLimit">The minimap's left edge while it is open, else the screen width.</param>
        public static Rect Console(float w, float h, float rightLimit)
        {
            var height = Mathf.Min(320f, h / 3f);
            return new Rect(Gap, h - height - Gap, Mathf.Max(200f, rightLimit - 2 * Gap), height);
        }

        /// <summary>The telemetry and the legend fit side by side left of <paramref name="rightLimit"/>.</summary>
        static bool SideBySide(float rightLimit) => rightLimit - Gap >= Gap + TelemetryWidth + Gap + LegendWidth;

        /// <param name="bottomLimit">The console's top while it is open, else the screen height.</param>
        /// <param name="rightLimit">The minimap's left edge while it is open, else the screen width.</param>
        public static Rect Telemetry(float w, float h, float bottomLimit, float rightLimit)
        {
            var room = Mathf.Max(60f, bottomLimit - Top - Gap);
            return SideBySide(rightLimit)
                ? new Rect(Gap, Top, TelemetryWidth, room)
                : new Rect(Gap, Top, Mathf.Min(TelemetryWidth, rightLimit - 2 * Gap), Mathf.Max(40f, room * 0.6f - Gap));
        }

        public const float LegendRowHeight = 20f;

        public static float LegendHeight(int rows) => 28f + LegendRowHeight * rows;

        /// <summary>The pointer, measured from the bottom left, is over one of the <paramref name="areas"/>, measured from the top
        /// left of a screen <paramref name="screenHeight"/> high.</summary>
        public static bool PointerOver(Vector2 pointer, float screenHeight, params Rect[] areas)
        {
            var gui = new Vector2(pointer.x, screenHeight - pointer.y);
            foreach (var a in areas)
                if (a.width > 0f && a.height > 0f && a.Contains(gui)) return true;
            return false;
        }

        /// <summary>Beside the telemetry where it fits, else below it.</summary>
        public static Rect Legend(float w, float h, int rows, float bottomLimit, float rightLimit)
        {
            var wanted = LegendHeight(rows);
            var room = Mathf.Max(60f, bottomLimit - Top - Gap);
            if (SideBySide(rightLimit)) return new Rect(Gap + TelemetryWidth + Gap, Top, LegendWidth, Mathf.Min(wanted, room));
            var top = Top + room * 0.6f;
            return new Rect(Gap, top, Mathf.Min(LegendWidth, rightLimit - 2 * Gap), Mathf.Max(20f, Mathf.Min(wanted, bottomLimit - top - Gap)));
        }
    }
}
