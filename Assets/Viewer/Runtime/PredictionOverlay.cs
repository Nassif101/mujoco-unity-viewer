using System.Collections.Generic;
using MujocoViewer.Core;
using UnityEngine;

namespace MujocoViewer
{
    /// <summary>
    /// The MPC's plan: the base's path on the ground and ghosts at 0.5, 1, 1.5 and 2 s; in another color when the robot holds
    /// instead of driving it, and gray when it is old.
    /// </summary>
    public sealed class PredictionOverlay : MonoBehaviour
    {
        const float LineHeight = 0.08f;  // above the medium plan's

        public static readonly double[] GhostTimes = { 0.5, 1.0, 1.5, 2.0 };

        public RobotView Robot;
        public Material LineMaterial;
        public Material GhostMaterial;

        private readonly List<GameObject> ghosts = new List<GameObject>();
        private readonly List<LineRenderer> outlines = new List<LineRenderer>();
        private readonly List<Material> ghostMaterials = new List<Material>();
        private LineRenderer pathLine;
        private MaterialPropertyBlock block;
        private Vector3[] baseOutline;
        private MpcPrediction shownPrediction;
        private bool shownStale;
        private bool shownVisible;

        public static Color ColorOf(bool held, bool stale) =>
            stale ? new Color(0.55f, 0.55f, 0.55f) : held ? ViewerPalette.Safety : ViewerPalette.Mpc;

        /// <summary>The states at <see cref="GhostTimes"/> within the prediction's horizon (none without one).</summary>
        public static List<double[]> GhostStates(MpcPrediction prediction)
        {
            var states = new List<double[]>();
            if (prediction == null || prediction.States.Count == 0) return states;
            var horizon = (prediction.States.Count - 1) * prediction.StageDt;
            foreach (var t in GhostTimes)
                if (t <= horizon + 1e-6) states.Add(prediction.StateAt(t));
            return states;
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            baseOutline = PlanOverlay.BaseOutline(Robot);
            pathLine = ViewerLines.Create(transform, "PredictionPath", LineMaterial, 0.05f);
            pathLine.enabled = false;
        }

        public void Present(MpcPrediction prediction, bool stale, bool visible)
        {
            visible = visible && prediction != null;
            if (ReferenceEquals(prediction, shownPrediction) && stale == shownStale && visible == shownVisible) return;
            shownPrediction = prediction;
            shownStale = stale;
            shownVisible = visible;

            pathLine.enabled = visible;
            var states = visible ? GhostStates(prediction) : new List<double[]>();
            for (var g = states.Count; g < ghosts.Count; ++g) ghosts[g].SetActive(false);
            if (!visible) return;

            var color = ColorOf(prediction.Held, stale);
            pathLine.positionCount = prediction.States.Count;
            for (var i = 0; i < prediction.States.Count; ++i)
                pathLine.SetPosition(i, MapPose.ToUnityPosition(prediction.States[i][0], prediction.States[i][1], LineHeight));
            ViewerLines.SetColor(pathLine, color, block);

            for (var g = 0; g < states.Count; ++g)
            {
                while (ghosts.Count <= g)
                {
                    var (ghost, material, outline) = PlanOverlay.MakeGhost(Robot, transform, "PredictionGhost" + ghosts.Count,
                        GhostMaterial, LineMaterial, baseOutline);
                    ghosts.Add(ghost);
                    ghostMaterials.Add(material);
                    outlines.Add(outline);
                }
                ghosts[g].SetActive(true);
                ghosts[g].GetComponent<RobotView>().Apply(states[g]);
                var fade = 1f - 0.5f * g / GhostTimes.Length;  // nearer ghosts are stronger
                var c = new Color(color.r, color.g, color.b, (stale ? 0.18f : 0.35f) * fade);
                ghostMaterials[g].SetColor("_UnlitColor", c);
                ghostMaterials[g].SetColor("_Color", c);
                ViewerLines.SetColor(outlines[g], c, block);
            }
        }

        void OnDestroy()
        {
            foreach (var m in ghostMaterials) Destroy(m);
        }
    }
}
