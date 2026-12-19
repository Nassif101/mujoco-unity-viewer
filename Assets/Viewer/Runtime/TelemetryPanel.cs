using System.Collections.Generic;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>The telemetry panel: the lines the viewer gives it.</summary>
    public sealed class TelemetryPanel : MonoBehaviour
    {
        const float RowHeight = 17f;

        public bool Visible { get; set; }

        public Rect Area { get; set; }
        public List<string> Lines { get; } = new List<string>();

        private GUIStyle label;
        private Vector2 scroll;

        void OnGUI()
        {
            if (!Visible) return;
            label ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 12, wordWrap = false, richText = false, margin = new RectOffset(4, 4, 0, 0), padding = new RectOffset(),
                fixedHeight = RowHeight, alignment = TextAnchor.MiddleLeft,
            };
            var area = Area;
            area.height = Mathf.Min(area.height, 16 + RowHeight * Lines.Count);
            GUILayout.BeginArea(area, GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var line in Lines) GUILayout.Label(line, label);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
