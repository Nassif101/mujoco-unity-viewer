using System.Collections.Generic;
using MujocoViewer.Core;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>
    /// The minimap: the site from above with the map over it, the robot, the route, the plan and the destination. A press sets a
    /// destination, a drag its heading; what is pressed goes to <see cref="Gestures"/>.
    /// </summary>
    public sealed class Minimap : MonoBehaviour
    {
        static readonly Color RouteColor = new Color(0.3f, 0.95f, 0.95f);  // light: the scene's dark gray is not seen on the map

        const float OccupancyOpacity = 0.4f;
        const int WarmUpRenders = 16;

        public bool Open { get; set; }
        public bool GoalsEnabled { get; set; }

        /// <summary>Why no destination can be set.</summary>
        public string Note { get; set; } = "";

        /// <summary>Why there is no map.</summary>
        public string Missing { get; set; } = "";

        public (double x, double y, double yaw)? Robot { get; set; }
        public GoalMarkerModel Goal { get; set; }
        public IReadOnlyList<(double x, double y, double yaw)> Route { get; set; }

        /// <summary>The medium plan's states, or null.</summary>
        public IReadOnlyList<double[]> PlanSamples { get; set; }

        /// <summary>The destinations chosen since the last read: where the button was pressed and where released (m).</summary>
        public readonly List<((double x, double y) press, (double x, double y) release)> Gestures =
            new List<((double, double), (double, double))>();

        private MapFrame map;
        private Texture2D occupancy;
        private RenderTexture topDown;
        private Rect mapRect;
        private (double x, double y)? press, drag;
        private GUIStyle label, warning;

        /// <summary>The map to draw and pick on; null: none.</summary>
        public void Initialize(MapFrame frame)
        {
            Release();
            map = frame;
            if (map == null) return;
            occupancy = new Texture2D(map.Width, map.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var pixels = new Color32[map.Width * map.Height];
            for (var row = 0; row < map.Height; ++row)  // the texture's row 0 is the bottom; the map's is the top
            for (var col = 0; col < map.Width; ++col)
            {
                var v = map.Pixels[(map.Height - 1 - row) * map.Width + col];
                pixels[row * map.Width + col] = v < 100 ? new Color32(0, 0, 0, 255)
                    : v < 250 ? new Color32(90, 90, 90, 160) : new Color32(0, 0, 0, 0);
            }
            occupancy.SetPixels32(pixels);
            occupancy.Apply(false, true);
        }

        /// <summary>Takes the picture of the scene from above, over the map's extent.</summary>
        public void RenderTopDown()
        {
            if (map == null) return;
            var go = new GameObject("MinimapCamera");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = (float)(map.Height * map.Resolution / 2);
                cam.aspect = map.Width / (float)map.Height;
                cam.nearClipPlane = 0.5f;
                cam.farClipPlane = 200f;
                var center = MapPose.ToUnityPosition(map.OriginX + map.Width * map.Resolution / 2,
                    map.OriginY + map.Height * map.Resolution / 2, 80f);
                // looking down; image up is map +y (Unity -x), image right is map +x (Unity +z)
                cam.transform.SetPositionAndRotation(center, Quaternion.Euler(90f, -90f, 0f));
                ReleasePicture();
                topDown = new RenderTexture(map.Width, map.Height, 24, RenderTextureFormat.ARGB32) { name = "MinimapTopDown" };
                topDown.Create();
                // a new camera has no exposure or temporal history yet: its first pictures are dark and blurred
                cam.targetTexture = topDown;
                for (var k = 0; k < WarmUpRenders; ++k) cam.Render();
                cam.targetTexture = null;
            }
            finally
            {
                Destroy(go);
            }
        }

        void OnGUI()
        {
            if (!Open || map == null) press = null;
            if (!Open) return;
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            warning ??= new GUIStyle(label) { normal = { textColor = new Color(1f, 0.4f, 0.35f) } };
            if (map == null)  // say why
            {
                var box = new Rect(Screen.width - 376, 136, 360, 64);
                GUI.Box(box, GUIContent.none);
                GUI.Label(new Rect(box.x + 8, box.y + 6, box.width - 16, box.height - 12), "No minimap: " + Missing, warning);
                return;
            }
            var panel = PanelLayout.Minimap(Screen.width, Screen.height, map.Width, map.Height);
            var width = panel.width - 8;
            var height = panel.height - 52;
            GUI.Box(panel, GUIContent.none);
            mapRect = new Rect(panel.x + 4, panel.y + 4, width, height);
            HandleMouse(Event.current);
            if (Event.current.type == EventType.Repaint) Draw();
            var text = new Rect(panel.x + 6, mapRect.yMax + 4, width - 4, 44);
            if (!GoalsEnabled) GUI.Label(text, "No destinations: " + Note, warning);
            else GUI.Label(text, GoalLine(), Goal != null && Goal.State == MarkerState.Rejected ? warning : label);
        }

        string GoalLine()
        {
            if (Goal == null || Goal.State == MarkerState.None) return "Click to set a destination; drag to set its heading.";
            return "Destination: " + Goal.Text;
        }

        void HandleMouse(Event e)
        {
            var over = mapRect.Contains(e.mousePosition);
            if (!GoalsEnabled || e.button != 0) return;
            switch (e.type)
            {
                case EventType.MouseDown when !over:
                    press = null;  // a release that never came
                    break;
                case EventType.MouseDown:
                    press = drag = ToWorld(e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseDrag when press.HasValue:
                    drag = ToWorld(e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseUp when press.HasValue:
                    Gestures.Add((press.Value, ToWorld(e.mousePosition)));  // also off the panel: it only sets the heading
                    press = drag = null;
                    e.Use();
                    break;
            }
        }

        void Draw()
        {
            if (topDown != null) GUI.DrawTexture(mapRect, topDown, ScaleMode.StretchToFill, false);
            else GUI.DrawTexture(mapRect, Texture2D.grayTexture);
            var tint = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, OccupancyOpacity);
            GUI.DrawTexture(mapRect, occupancy, ScaleMode.StretchToFill, true);
            GUI.color = tint;

            if (Route != null)
                for (var i = 1; i < Route.Count; ++i)
                    Line(ToGui(Route[i - 1].x, Route[i - 1].y), ToGui(Route[i].x, Route[i].y), RouteColor, 2f);
            if (PlanSamples != null)
                for (var i = 1; i < PlanSamples.Count; ++i)
                    Line(ToGui(PlanSamples[i - 1][0], PlanSamples[i - 1][1]), ToGui(PlanSamples[i][0], PlanSamples[i][1]),
                        ViewerPalette.Medium, 2f);
            if (Goal?.Target is { } g && Goal.State != MarkerState.None)
                Pose(g.x, g.y, g.yaw, GoalPresenter.ColorOf(Goal.State), 8f);
            if (Robot is { } r) Pose(r.x, r.y, r.yaw, ViewerPalette.Payload, 10f);
            if (press is { } p && drag is { } d)
            {
                var robot = Robot.HasValue ? (Robot.Value.x, Robot.Value.y) : p;
                var t = MinimapGesture.Target(p, d, robot);
                Pose(t.x, t.y, t.yaw, Color.white, 8f);
            }
        }

        void Pose(double x, double y, double yaw, Color color, float size)
        {
            var at = ToGui(x, y);
            var tip = at + new Vector2(Mathf.Cos((float)yaw), -Mathf.Sin((float)yaw)) * size * 1.8f;  // GUI y is down
            Line(at, tip, color, 2f);
            Dot(at, size, color);
        }

        static void Dot(Vector2 at, float size, Color color)
        {
            var tint = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(at.x - size / 2, at.y - size / 2, size, size), Texture2D.whiteTexture);
            GUI.color = tint;
        }

        static void Line(Vector2 a, Vector2 b, Color color, float width)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-4f) return;
            var matrix = GUI.matrix;
            var tint = GUI.color;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width / 2, d.magnitude, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = tint;
        }

        Vector2 ToGui(double x, double y)
        {
            var (px, py) = map.WorldToPixel(x, y);
            return new Vector2(mapRect.x + (float)(px / map.Width) * mapRect.width,
                mapRect.y + (float)(py / map.Height) * mapRect.height);
        }

        (double x, double y) ToWorld(Vector2 gui) =>
            map.PixelToWorld((gui.x - mapRect.x) / mapRect.width * map.Width, (gui.y - mapRect.y) / mapRect.height * map.Height);

        void Release()
        {
            ReleasePicture();
            if (occupancy != null) Destroy(occupancy);
        }

        void ReleasePicture()
        {
            if (topDown == null) return;
            topDown.Release();
            Destroy(topDown);
        }

        void OnDestroy() => Release();
    }
}
