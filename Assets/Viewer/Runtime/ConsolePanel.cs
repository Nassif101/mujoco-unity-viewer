using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MujocoViewer.Core;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>
    /// The console at the bottom: what the session and the viewer reported, by severity and subsystem, with a text search;
    /// copied to the clipboard or written to a file.
    /// </summary>
    public sealed class ConsolePanel : MonoBehaviour
    {
        public const string SearchControl = "ConsoleSearch";
        static readonly string[] Subsystems = { "goal", "session", "viewer", "simulation" };

        public bool Visible { get; set; }

        public Rect Area { get; set; }

        const float RowHeight = 17f;
        private (int first, int count) range;
        public ConsoleLog Log { get; set; }

        /// <summary>Called with what became of an export.</summary>
        public Action<string> Exported { get; set; }

        private Severity minimum = Severity.Info;
        private readonly HashSet<string> shown = new HashSet<string>(Subsystems);
        private string search = "";
        private bool autoscroll = true;
        private Vector2 scroll;
        private List<ConsoleEntry> filtered = new List<ConsoleEntry>();
        private (int version, Severity minimum, int subsystems, string search) cached = (-1, Severity.Info, 0, null);
        private GUIStyle line, error, warning;
        private bool hadFocus;

        /// <summary>The search field gives the keyboard back on Escape or Return, or a click outside the console: the viewer's
        /// keys do nothing while it has it.</summary>
        public static bool ReleasesFocus(EventType type, KeyCode key, bool insideArea) =>
            (type == EventType.KeyDown && (key == KeyCode.Escape || key == KeyCode.Return || key == KeyCode.KeypadEnter)) ||
            (type == EventType.MouseDown && !insideArea);

        void OnGUI()
        {
            if (!Visible || Log == null)
            {
                if (hadFocus) GUIUtility.keyboardControl = 0;  // hidden: give the keyboard back
                hadFocus = false;
                return;
            }
            var ev = Event.current;
            hadFocus = GUI.GetNameOfFocusedControl() == SearchControl;
            if (hadFocus && ReleasesFocus(ev.type, ev.keyCode, Area.Contains(ev.mousePosition)))
            {
                GUI.FocusControl(null);
                GUIUtility.keyboardControl = 0;
                hadFocus = false;
                if (ev.type == EventType.KeyDown) ev.Use();
            }
            line ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 12, wordWrap = false, richText = false, margin = new RectOffset(4, 4, 0, 0), padding = new RectOffset(),
                alignment = TextAnchor.MiddleLeft,
            };
            warning ??= new GUIStyle(line) { normal = { textColor = new Color(1f, 0.8f, 0.3f) } };
            error ??= new GUIStyle(line) { normal = { textColor = new Color(1f, 0.4f, 0.35f) } };
            GUILayout.BeginArea(Area, GUI.skin.box);

            GUILayout.BeginHorizontal();
            foreach (Severity s in Enum.GetValues(typeof(Severity)))
                if (GUILayout.Toggle(minimum == s, s.ToString(), GUI.skin.button, GUILayout.Width(70))) minimum = s;
            GUILayout.Space(8);
            foreach (var sub in Subsystems)
            {
                var on = GUILayout.Toggle(shown.Contains(sub), sub, GUI.skin.button, GUILayout.Width(78));
                if (on) shown.Add(sub);
                else shown.Remove(sub);
            }
            GUILayout.Space(8);
            GUI.SetNextControlName(SearchControl);
            search = GUILayout.TextField(search ?? "", GUILayout.Width(180));
            autoscroll = GUILayout.Toggle(autoscroll, "autoscroll", GUILayout.Width(90));
            if (GUILayout.Button("Copy", GUILayout.Width(50))) GUIUtility.systemCopyBuffer = string.Join("\n", filtered.Select(ConsoleLog.Format));
            if (GUILayout.Button("Export", GUILayout.Width(60))) Export();
            GUILayout.EndHorizontal();
            Refilter();
            GUILayout.Label($"{filtered.Count} shown of {Log.Entries.Count} entries, {Log.Dropped} dropped", line);
            // only the rows in view are laid out; the range is fixed at Layout, so that every event of a frame sees the same
            if (Event.current.type == EventType.Layout)
            {
                if (autoscroll) scroll.y = Mathf.Max(0f, filtered.Count * RowHeight - (Area.height - 70f));
                range = ConsoleLog.VisibleRange(filtered.Count, scroll.y, RowHeight, Area.height - 70f);
            }
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Space(range.first * RowHeight);
            for (var i = range.first; i < range.first + range.count && i < filtered.Count; ++i)
            {
                var e = filtered[i];
                GUILayout.Label(ConsoleLog.Format(e), e.Severity == Severity.Error ? error : e.Severity == Severity.Warning ? warning : line,
                    GUILayout.Height(RowHeight));
            }
            GUILayout.Space(Mathf.Max(0, filtered.Count - range.first - range.count) * RowHeight);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Refilter()
        {
            var mask = 0;
            for (var i = 0; i < Subsystems.Length; ++i)
                if (shown.Contains(Subsystems[i])) mask |= 1 << i;
            var key = (Log.Version, minimum, mask, search);
            if (key == cached) return;
            cached = key;
            filtered = Log.Filter(minimum, new HashSet<string>(shown), search).ToList();
        }

        void Export()
        {
            try
            {
                var path = Path.Combine(Application.persistentDataPath, $"console-{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}.txt");
                using (var w = new StreamWriter(path, false)) ConsoleLog.Export(w, filtered);
                Exported?.Invoke("console written to " + path);
            }
            catch (Exception e)
            {
                Exported?.Invoke("the console could not be written: " + e.Message);
            }
        }
    }
}
