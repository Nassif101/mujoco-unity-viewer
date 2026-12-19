using System.Collections.Generic;
using MujocoViewer.Core;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>The lidar's points as small squares that face the camera, colored by what they hit.</summary>
    public sealed class LidarOverlay : MonoBehaviour
    {
        // site, scenario obstacle, worker or placed body, ground, robot, panel (these three are not shown), other
        static readonly Color[] Colors =
        {
            ViewerPalette.Map, ViewerPalette.Unmapped, ViewerPalette.Worker, Color.white, Color.white, Color.white, Color.white,
        };

        public Material LineMaterial;
        public float PointSize = 0.03f;

        private readonly LidarCloud cloud = new LidarCloud(maxPoints: 10000);
        private Mesh mesh;
        private MeshRenderer meshRenderer;
        private Material[] materials;
        private int shownVersion = -1;
        private Vector3 shownForward;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int>[] triangles = new List<int>[Colors.Length];

        public static Color ColorOf(int hit) => Colors[Mathf.Clamp(hit, 0, Colors.Length - 1)];

        public LidarCloud Cloud => cloud;

        void Awake()
        {
            var go = new GameObject("LidarPoints");
            go.transform.SetParent(transform, false);
            mesh = new Mesh { name = "LidarPoints", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            materials = new Material[Colors.Length];
            for (var c = 0; c < Colors.Length; ++c)
            {
                materials[c] = new Material(LineMaterial);
                materials[c].SetColor("_UnlitColor", Colors[c]);
                triangles[c] = new List<int>();
            }
            meshRenderer.sharedMaterials = materials;
        }

        /// <summary>Shows the cloud, or forgets it: hidden, the overlay does no work, and the next scans fill it again.</summary>
        public void Present(bool visible)
        {
            meshRenderer.enabled = visible;
            if (!visible)
            {
                if (cloud.Count > 0) cloud.Clear();
                return;
            }
            var eye = Camera.main != null ? Camera.main.transform : transform;
            if (cloud.Version == shownVersion && Vector3.Angle(shownForward, eye.forward) < 10f) return;
            shownVersion = cloud.Version;
            shownForward = eye.forward;
            Build(eye.right * PointSize, eye.up * PointSize);
        }

        void Build(Vector3 right, Vector3 up)
        {
            vertices.Clear();
            foreach (var list in triangles) list.Clear();
            foreach (var (p, hit) in cloud.Visible())
            {
                var at = MapPose.ToUnityPosition(p.X, p.Y, p.Z);
                var b = vertices.Count;
                vertices.Add(at - right - up);
                vertices.Add(at + right - up);
                vertices.Add(at + right + up);
                vertices.Add(at - right + up);
                var t = triangles[Mathf.Clamp(hit, 0, Colors.Length - 1)];
                t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
                t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);  // both faces: seen from anywhere
            }
            mesh.Clear(true);
            mesh.SetVertices(vertices);
            mesh.subMeshCount = Colors.Length;
            for (var c = 0; c < Colors.Length; ++c) mesh.SetTriangles(triangles[c], c, false);
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (materials != null) foreach (var m in materials) Destroy(m);
            if (mesh != null) Destroy(mesh);
        }
    }
}
