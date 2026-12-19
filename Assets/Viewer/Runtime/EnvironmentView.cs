using System.Collections.Generic;
using System.Linq;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>
    /// What the scenario adds to the site, as plain boxes: its obstacles (those the robot's map lacks in a color of their
    /// own), the workers, and the bodies placed during the run.
    /// </summary>
    public sealed class EnvironmentView : MonoBehaviour
    {
        public Material BoxMaterial;
        public Material UnmappedMaterial;
        public Material WorkerMaterial;

        private readonly Dictionary<string, (Transform t, Vector3 size)> movers = new Dictionary<string, (Transform, Vector3)>();
        private readonly Dictionary<string, (Transform t, Vector3 size)> bodies = new Dictionary<string, (Transform, Vector3)>();

        public void ApplySession(JObject hello)
        {
            for (var i = transform.childCount - 1; i >= 0; --i) DestroyImmediate(transform.GetChild(i).gameObject);
            movers.Clear();
            bodies.Clear();
            // an obstacle the site has already is drawn with the site
            var site = new HashSet<string>((hello["site_boxes"] as JArray ?? new JArray()).Select(b => (string)b["name"]));
            foreach (var b in hello["boxes"] as JArray ?? new JArray())
            {
                var name = (string)b["name"];
                if (site.Contains(name)) continue;
                var known = (bool?)b["known"] ?? true;
                var box = Box(name, Size(b["size"]), known ? BoxMaterial : UnmappedMaterial);
                box.SetPositionAndRotation(
                    MapPose.ToUnityPosition((double)b["center"][0], (double)b["center"][1], (double)b["center"][2]),
                    MapPose.ToUnityRotation((double)b["rpy"][0], (double)b["rpy"][1], (double)b["rpy"][2]));
            }
            AddHidden(hello["movers"], movers, WorkerMaterial);
            AddHidden(hello["reserved"], bodies, UnmappedMaterial);
        }

        public void ApplyState(ViewerState state)
        {
            foreach (var (name, x, y) in state.Movers)
                if (movers.TryGetValue(name, out var m)) Place(m.t, x, y, m.size.y / 2, 0.0);
            foreach (var (name, x, y, z, yaw) in state.Bodies)
                if (bodies.TryGetValue(name, out var b)) Place(b.t, x, y, z, yaw);
        }

        static void Place(Transform t, double x, double y, double z, double yaw)
        {
            t.gameObject.SetActive(true);
            t.SetPositionAndRotation(MapPose.ToUnityPosition(x, y, z), MapPose.ToUnityRotation(yaw));
        }

        // until a State says where they are
        void AddHidden(JToken list, Dictionary<string, (Transform, Vector3)> into, Material material)
        {
            foreach (var item in list as JArray ?? new JArray())
            {
                var name = (string)item["name"];
                var size = Size(item["size"]);
                var t = Box(name, size, material);
                t.gameObject.SetActive(false);
                into[name] = (t, size);
            }
        }

        // a size along x, y, z as a scale of Unity's axes
        static Vector3 Size(JToken s) => new Vector3((float)s[1], (float)s[2], (float)s[0]);

        Transform Box(string name, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(go.GetComponent<Collider>());  // display only
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }
    }
}
