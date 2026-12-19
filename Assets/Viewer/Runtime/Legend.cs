using System.Collections.Generic;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>The overlays' legend: each one's key, color, state and note.</summary>
    public sealed class Legend : MonoBehaviour
    {
        public const float RowHeight = PanelLayout.LegendRowHeight;

        public bool Visible { get; set; }

        /// <summary>One line per row: a long note is clipped at the box, never wrapped over the next row.</summary>
        public static GUIStyle RowStyle(GUIStyle from) => new GUIStyle(from) { wordWrap = false, clipping = TextClipping.Clip };

        public Rect Area { get; set; }
        public string Title { get; set; } = "";
        public readonly List<(string key, string name, Color color, bool on, string note)> Rows =
            new List<(string, string, Color, bool, string)>();

        private GUIStyle label;
        private Vector2 scroll;

        void OnGUI()
        {
            if (!Visible) return;
            label ??= RowStyle(new GUIStyle(GUI.skin.label) { fontSize = 12, richText = false });
            GUI.Box(Area, GUIContent.none);
            GUI.Label(new Rect(Area.x + 8, Area.y + 4, Area.width - 16, 20), Title, label);
            var view = new Rect(Area.x, Area.y + 24, Area.width, Area.height - 28);
            var fits = RowHeight * Rows.Count <= view.height;
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0, 0, view.width - (fits ? 0 : 16), RowHeight * Rows.Count));
            for (var i = 0; i < Rows.Count; ++i)
            {
                var (key, name, color, on, note) = Rows[i];
                var y = RowHeight * i;
                var tint = GUI.color;
                GUI.color = on ? color : new Color(color.r, color.g, color.b, 0.3f);
                GUI.DrawTexture(new Rect(8, y + 5, 14, 10), Texture2D.whiteTexture);
                GUI.color = tint;
                GUI.Label(new Rect(28, y, view.width - 52, RowHeight),
                    key == "" ? name : $"{key}  {name}  {(on ? "on" : "off")}{(string.IsNullOrEmpty(note) ? "" : "  (" + note + ")")}", label);
            }
            GUI.EndScrollView();
        }
    }
}
