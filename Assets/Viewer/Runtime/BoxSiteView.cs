using System.Collections.Generic;
using MujocoViewer.Core;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>A site the viewer has no art for: its boxes as plain ones on a plain ground, all of them in one mesh.</summary>
    public sealed class BoxSiteView : MonoBehaviour
    {
        public Material BoxMaterial;
        public Material GroundMaterial;

        private Mesh mesh;

        /// <summary>How many boxes are shown.</summary>
        public int Count { get; private set; }

        /// <summary>Replaces the boxes shown; null shows nothing.</summary>
        public void Show(SiteBoxes site)
        {
            Clear();
            if (site == null) return;
            Count = site.Boxes.Count;
            var vertices = new List<Vector3>(24 * Count + 4);
            var normals = new List<Vector3>(24 * Count + 4);
            var triangles = new List<int>(36 * Count);
            foreach (var b in site.Boxes) Add(b, vertices, normals, triangles);
            var (minX, minY, maxX, maxY) = site.Extent(20.0);
            var first = vertices.Count;
            foreach (var (x, y) in new[] { (minX, minY), (maxX, minY), (maxX, maxY), (minX, maxY) })
            {
                vertices.Add(MapPose.ToUnityPosition(x, y, -0.005));  // below z = 0: it does not flicker with a box that starts there
                normals.Add(Vector3.up);
            }
            mesh = new Mesh { name = "SiteBoxes", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(triangles, 0);
            mesh.SetTriangles(new[] { first, first + 2, first + 1, first, first + 3, first + 2 }, 1);
            var go = new GameObject("SiteBoxes");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { BoxMaterial, GroundMaterial };
        }

        static void Add(SiteBox b, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            var at = MapPose.ToUnityPosition(b.X, b.Y, b.Z);
            var turn = MapPose.ToUnityRotation(b.Roll, b.Pitch, b.Yaw);
            var half = new Vector3((float)b.SizeY, (float)b.SizeZ, (float)b.SizeX) / 2f;
            for (var axis = 0; axis < 3; ++axis)
                for (var side = -1; side <= 1; side += 2)
                {
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[axis] = side;
                    u[(axis + 1) % 3] = 1f;
                    v[(axis + 2) % 3] = side;  // u, v, n turn the same way on both sides
                    var first = vertices.Count;
                    foreach (var (i, k) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    {
                        vertices.Add(at + turn * Vector3.Scale(n + i * u + k * v, half));
                        normals.Add(turn * n);
                    }
                    foreach (var t in new[] { 0, 1, 2, 0, 2, 3 }) triangles.Add(first + t);
                }
        }

        void Clear()
        {
            Count = 0;
            for (var i = transform.childCount - 1; i >= 0; --i) DestroyImmediate(transform.GetChild(i).gameObject);
            if (mesh != null) DestroyImmediate(mesh);
            mesh = null;
        }

        void OnDestroy() => Clear();
    }
}
