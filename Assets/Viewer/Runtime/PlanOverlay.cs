using System.Collections.Generic;
using System.Linq;
using MujocoViewer.Core;
using UnityEngine;
using Num = System.Numerics;

namespace MujocoViewer
{
    /// <summary>
    /// The medium planner's plan: the base's path on the ground, ghosts of the arm and the panel at evenly spaced times, and
    /// the sweep of the panel. A hidden copy of the robot, posed at each state, gives the panel's corners. It is built again
    /// only when the plan or what is shown of it changes.
    /// </summary>
    public sealed class PlanOverlay : MonoBehaviour
    {
        const float LineHeight = 0.05f;

        public RobotView Robot;
        public Material LineMaterial;
        public Material GhostMaterial;

        [SerializeField] private int ghostCount = 6;

        private RobotView probe;
        private readonly List<GameObject> ghosts = new List<GameObject>();
        private readonly List<LineRenderer> outlines = new List<LineRenderer>();
        private readonly List<Material> ghostMaterials = new List<Material>();
        private LineRenderer planLine;
        private MeshFilter sweepFilter;
        private MeshRenderer sweepRenderer;
        private Mesh sweepMesh;
        private Material sweepMaterial;
        private MaterialPropertyBlock block;
        private Vector3[] baseOutline;
        private (long plan, bool stale, bool path, bool ghosts, bool sweep) shown = (-1, false, false, false, false);

        /// <summary>The panel's sweep as it is shown (map frame); empty when hidden.</summary>
        public IReadOnlyList<Num.Vector3[]> SweepRings { get; private set; } = new List<Num.Vector3[]>();

        /// <summary>The panel's four corners (map frame) with <paramref name="probe"/> posed at a planned state. The panel is a
        /// scaled box: its thin side is found from its size.</summary>
        public static Num.Vector3[] PanelCorners(RobotView probe, double[] state)
        {
            probe.Apply(state);
            var panel = probe.Panel;
            var bounds = panel.GetComponent<MeshFilter>().sharedMesh.bounds;
            var scale = panel.lossyScale;
            var size = Vector3.Scale(bounds.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            int a = thin == 0 ? 1 : 0, b = thin == 2 ? 1 : 2;
            var corners = new Num.Vector3[4];
            var signs = new[] { (1f, 1f), (-1f, 1f), (-1f, -1f), (1f, -1f) };
            for (var k = 0; k < 4; ++k)
            {
                var local = bounds.center;
                local[a] += signs[k].Item1 * bounds.extents[a];
                local[b] += signs[k].Item2 * bounds.extents[b];
                var w = panel.TransformPoint(local);
                corners[k] = new Num.Vector3(w.z, -w.x, w.y);  // into the map frame
            }
            return corners;
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            probe = Copy(Robot, transform, "PlanProbe");
            foreach (var r in probe.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            baseOutline = BaseOutline(Robot);
            planLine = ViewerLines.Create(transform, "PlanPath", LineMaterial, 0.06f);
            var sweep = new GameObject("PanelSweep");
            sweep.transform.SetParent(transform, false);
            sweepFilter = sweep.AddComponent<MeshFilter>();
            sweepRenderer = sweep.AddComponent<MeshRenderer>();
            sweepMesh = new Mesh { name = "PanelSweep", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            sweepFilter.sharedMesh = sweepMesh;
            sweepMaterial = new Material(GhostMaterial);
            SetColor(sweepMaterial, ViewerPalette.WithAlpha(ViewerPalette.Medium, 0.22f));
            sweepRenderer.sharedMaterial = sweepMaterial;
            sweepRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sweepRenderer.receiveShadows = false;
        }

        internal static RobotView Copy(RobotView robot, Transform parent, string name)
        {
            var copy = Instantiate(robot.gameObject, parent);
            copy.name = name;
            copy.SetActive(true);
            return copy.GetComponent<RobotView>();
        }

        /// <summary>A copy of <paramref name="robot"/> with its arm and panel translucent and its base as an outline.</summary>
        internal static (GameObject ghost, Material material, LineRenderer outline) MakeGhost(RobotView robot,
            Transform parent, string name, Material ghostMaterial, Material lineMaterial, Vector3[] baseOutline)
        {
            var copy = Copy(robot, parent, name);
            var arm = ArmRoot(copy);
            var material = new Material(ghostMaterial);
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                if (arm == null || !r.transform.IsChildOf(arm))
                {
                    r.enabled = false;  // the base is drawn as an outline
                    continue;
                }
                r.sharedMaterials = Enumerable.Repeat(material, r.sharedMaterials.Length).ToArray();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            var outline = ViewerLines.Create(copy.transform, "BaseOutline", lineMaterial, 0.03f, loop: true);
            outline.useWorldSpace = false;  // follows the ghost; positions in the robot's local frame
            outline.alignment = LineAlignment.View;
            outline.transform.localRotation = Quaternion.identity;
            outline.positionCount = baseOutline.Length;
            outline.SetPositions(baseOutline);
            return (copy.gameObject, material, outline);
        }

        /// <summary>The states the ghosts show: <paramref name="count"/> evenly spaced times, the plan's end last. Of two
        /// that would stand on the same spot, the later one is kept.</summary>
        public static List<double[]> GhostStates(MediumPlan plan, int count)
        {
            var kept = new List<double[]>();
            if (plan == null || plan.Samples.Count == 0) return kept;
            for (var g = 1; g <= count; ++g)
            {
                var s = plan.StateAt(g * plan.HorizonS / count);
                if (kept.Count > 0 && Near(kept[kept.Count - 1], s)) kept.RemoveAt(kept.Count - 1);
                kept.Add(s);
            }
            return kept;
        }

        // within 0.05 m and 0.05 rad
        static bool Near(double[] a, double[] b)
        {
            if (System.Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1])) > 0.05) return false;
            if (System.Math.Abs(System.Math.IEEERemainder(a[2] - b[2], 2 * System.Math.PI)) > 0.05) return false;
            for (var j = 3; j < 9; ++j)
                if (System.Math.Abs(a[j] - b[j]) > 0.05) return false;
            return true;
        }

        /// <summary>The rectangle of the base on the ground, in the robot's frame, from what is drawn of it.</summary>
        internal static Vector3[] BaseOutline(RobotView robot)
        {
            var arm = ArmRoot(robot);
            var b = new Bounds();
            var any = false;
            var inv = robot.transform.worldToLocalMatrix;
            foreach (var r in robot.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (arm != null && r.transform.IsChildOf(arm)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                foreach (var c in Corners(mf.sharedMesh.bounds))
                {
                    var p = inv.MultiplyPoint3x4(r.transform.TransformPoint(c));
                    if (!any) b = new Bounds(p, Vector3.zero);
                    else b.Encapsulate(p);
                    any = true;
                }
            }
            if (!any) b = new Bounds(Vector3.zero, new Vector3(1f, 0f, 1.4f));
            return new[]
            {
                new Vector3(b.min.x, LineHeight, b.min.z), new Vector3(b.max.x, LineHeight, b.min.z),
                new Vector3(b.max.x, LineHeight, b.max.z), new Vector3(b.min.x, LineHeight, b.max.z),
            };
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (var i = 0; i < 8; ++i)
                yield return new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i < 4 ? b.min.z : b.max.z);
        }

        /// <summary>The arm's first link: everything below it is arm and panel.</summary>
        static Transform ArmRoot(RobotView robot) =>
            robot.Arm[0].transform;

        GameObject Ghost(int i)
        {
            while (ghosts.Count <= i)
            {
                var (ghost, material, outline) = MakeGhost(Robot, transform, "PlanGhost" + ghosts.Count, GhostMaterial, LineMaterial, baseOutline);
                ghostMaterials.Add(material);
                outlines.Add(outline);
                ghosts.Add(ghost);
            }
            return ghosts[i];
        }

        /// <summary>Draws or hides the plan overlays; rebuilds only when the plan, its staleness or the toggles change.</summary>
        public void Present(MediumPlan plan, bool stale, bool showPath, bool showGhosts, bool showSweep)
        {
            var key = (plan?.PlanId ?? -1, stale, showPath && plan != null, showGhosts && plan != null, showSweep && plan != null);
            if (key == shown) return;
            shown = key;
            var samples = plan?.Samples ?? (IReadOnlyList<double[]>)new List<double[]>();

            planLine.enabled = key.Item3;
            if (key.Item3)
            {
                planLine.positionCount = samples.Count;
                for (var i = 0; i < samples.Count; ++i)
                    planLine.SetPosition(i, MapPose.ToUnityPosition(samples[i][0], samples[i][1], LineHeight));
                ViewerLines.SetColor(planLine, PlanColor(plan.Status, stale), block);
            }

            var states = key.Item4 ? GhostStates(plan, ghostCount) : new List<double[]>();
            var drawn = states.Count;
            for (var g = 0; g < Mathf.Max(drawn, ghosts.Count); ++g)
            {
                if (g >= drawn)
                {
                    ghosts[g].SetActive(false);
                    continue;
                }
                var ghost = Ghost(g);
                ghost.SetActive(true);
                ghost.GetComponent<RobotView>().Apply(states[g]);
                var fade = 1f - 0.6f * g / Mathf.Max(1, drawn);  // nearer ghosts are stronger
                var color = stale ? new Color(0.6f, 0.6f, 0.6f, 0.18f * fade) : ViewerPalette.WithAlpha(ViewerPalette.Medium, 0.35f * fade);
                SetColor(ghostMaterials[g], color);
                ViewerLines.SetColor(outlines[g], color, block);
            }

            sweepRenderer.enabled = key.Item5;
            if (key.Item5)
            {
                SweepRings = PanelSweep.Rings(plan.Samples, s => PanelCorners(probe, s));
                BuildSweep(SweepRings);
                SetColor(sweepMaterial, stale ? new Color(0.6f, 0.6f, 0.6f, 0.12f) : ViewerPalette.WithAlpha(ViewerPalette.Medium, 0.22f));
            }
            else SweepRings = new List<Num.Vector3[]>();
        }

        static Color PlanColor(string status, bool stale) =>
            stale ? new Color(0.55f, 0.55f, 0.55f)
            : status == "ok" ? ViewerPalette.Medium
            : new Color(1f, 0.35f, 0.3f);  // not feasible

        /// <summary>A two-sided band through the four corner tracks: one quad per panel edge between rings.</summary>
        void BuildSweep(IReadOnlyList<Num.Vector3[]> rings)
        {
            sweepMesh.Clear();
            if (rings.Count < 2) return;
            var vertices = new Vector3[rings.Count * 4];
            for (var i = 0; i < rings.Count; ++i)
                for (var k = 0; k < 4; ++k)
                {
                    var p = rings[i][k];
                    vertices[i * 4 + k] = MapPose.ToUnityPosition(p.X, p.Y, p.Z);
                }
            var triangles = new int[(rings.Count - 1) * 4 * 12];
            var t = 0;
            for (var i = 0; i + 1 < rings.Count; ++i)
                for (var k = 0; k < 4; ++k)
                {
                    int a = i * 4 + k, b = i * 4 + (k + 1) % 4, c = a + 4, d = b + 4;
                    foreach (var v in new[] { a, b, d, a, d, c, a, d, b, a, c, d }) triangles[t++] = v;  // both faces
                }
            sweepMesh.vertices = vertices;
            sweepMesh.triangles = triangles;
            sweepMesh.RecalculateBounds();
        }

        static void SetColor(Material m, Color c)
        {
            m.SetColor("_UnlitColor", c);
            m.SetColor("_Color", c);
        }

        void OnDestroy()
        {
            foreach (var m in ghostMaterials) Destroy(m);
            if (sweepMaterial != null) Destroy(sweepMaterial);
            if (sweepMesh != null) Destroy(sweepMesh);
        }
    }
}
