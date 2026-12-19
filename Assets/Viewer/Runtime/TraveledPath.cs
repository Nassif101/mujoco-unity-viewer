using System.Collections.Generic;
using MujocoViewer.Core;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>The way the robot has come, as a line on the ground.</summary>
    public sealed class TraveledPath : MonoBehaviour
    {
        const float Height = 0.025f;

        public Material LineMaterial;

        private LineRenderer line;
        private MaterialPropertyBlock block;
        private readonly List<Vector3> points = new List<Vector3>();
        private int shownVersion = -1;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            line = ViewerLines.Create(transform, "TraveledPath", LineMaterial, 0.05f);
            ViewerLines.SetColor(line, ViewerPalette.Robot, block);
        }

        public void Present(PathHistory path, bool visible)
        {
            line.enabled = visible && path.Points.Count > 1;
            if (!line.enabled || path.Version == shownVersion) return;
            shownVersion = path.Version;
            points.Clear();
            foreach (var (x, y) in path.Points) points.Add(MapPose.ToUnityPosition(x, y, Height));
            line.positionCount = points.Count;
            line.SetPositions(points.ToArray());
        }
    }
}
