using System.Collections.Generic;
using MujocoViewer.Core;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>The route as a line on the ground, while its goal is driven to.</summary>
    public sealed class RoutePresenter : MonoBehaviour
    {
        const float Height = 0.03f;

        public Material LineMaterial;

        private LineRenderer line;
        private MaterialPropertyBlock block;  // created in Awake: not during deserialization
        private readonly List<Vector3> points = new List<Vector3>();
        private int shownVersion = -1;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            line = ViewerLines.Create(transform, "RouteLine", LineMaterial, 0.07f);
            ViewerLines.SetColor(line, ViewerPalette.Route, block);
        }

        public void Present(ViewerState state, bool visible)
        {
            line.enabled = visible;
            if (!visible) return;
            var path = state.RoutePath;
            if (state.RouteVersion == shownVersion) return;
            shownVersion = state.RouteVersion;
            points.Clear();
            foreach (var (x, y, _) in path) points.Add(MapPose.ToUnityPosition(x, y, Height));
            line.positionCount = points.Count;
            line.SetPositions(points.ToArray());
        }
    }
}
