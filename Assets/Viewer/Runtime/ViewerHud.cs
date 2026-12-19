using System;
using System.Collections.Generic;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>The status line, the warnings and messages below it, and the list of scenarios to choose from.</summary>
    public sealed class ViewerHud : MonoBehaviour
    {
        public string Status { get; set; } = "";
        public string Warning { get; set; } = "";
        public string Message { get; set; } = "";
        public bool PickerOpen { get; set; }

        /// <summary>Shows the status lines; the list of scenarios has its own switch.</summary>
        public bool Visible { get; set; } = true;
        public IReadOnlyList<string> Scenarios { get; set; } = Array.Empty<string>();

        /// <summary>The scenario clicked in the picker since the last read, or null.</summary>
        public string PickedScenario { get; set; }

        private GUIStyle line, warning;
        private Vector2 scroll;

        void OnGUI()
        {
            line ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = 14, richText = false, wordWrap = true };
            warning ??= new GUIStyle(line) { normal = { textColor = new Color(1f, 0.35f, 0.3f) } };
            if (Visible)
            {
                GUILayout.BeginArea(new Rect(8, 8, Screen.width - 16, 120));
                GUILayout.Label(Status, line);
                if (!string.IsNullOrEmpty(Warning)) GUILayout.Label(Warning, warning);
                if (!string.IsNullOrEmpty(Message)) GUILayout.Label(Message, line);
                GUILayout.EndArea();
            }

            if (!PickerOpen) return;
            var height = Math.Min(Screen.height - 160, 60 + 26 * Math.Max(1, Scenarios.Count));
            GUILayout.BeginArea(new Rect((Screen.width - 360) / 2f, 136, 360, height), GUI.skin.window);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label(Scenarios.Count == 0 ? "The server has listed no scenarios." : "Choose a scenario (it starts paused):");
            foreach (var s in Scenarios)
                if (GUILayout.Button(s))
                {
                    PickedScenario = s;
                    PickerOpen = false;
                }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
