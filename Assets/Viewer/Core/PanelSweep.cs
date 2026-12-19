using System;
using System.Collections.Generic;
using System.Numerics;

namespace MujocoViewer.Core
{
    /// <summary>
    /// The panel's planned sweep: rings of the panel's four corners along the medium plan. Between two samples the base
    /// (x, y, yaw the short way) and the joints are interpolated linearly, in substeps until no corner moves more than
    /// <c>maxCornerStepM</c> from one ring to the next. Not a collision envelope: the plan between its samples is not
    /// linear, and the robot follows it with an error.
    /// </summary>
    public static class PanelSweep
    {
        const int MaxRefinements = 6;

        /// <param name="samples">Plan samples, 9 values each: x, y, yaw, q0..q5 (map frame).</param>
        /// <param name="panelCorners">The panel's four corners in the map frame at a sample's configuration.</param>
        public static IReadOnlyList<Vector3[]> Rings(IReadOnlyList<double[]> samples, Func<double[], Vector3[]> panelCorners,
            double maxCornerStepM = 0.05, int maxRings = 2000)
        {
            var rings = new List<Vector3[]>();
            if (samples == null || samples.Count == 0) return rings;
            rings.Add(panelCorners(samples[0]));
            for (var i = 1; i < samples.Count && rings.Count < maxRings; ++i)
            {
                var a = samples[i - 1];
                var b = samples[i];
                var start = rings[rings.Count - 1];
                var end = panelCorners(b);
                var n = (int)Math.Max(1.0, Math.Min(maxRings, Math.Ceiling(MaxDistance(start, end) / maxCornerStepM)));
                List<Vector3[]> segment = null;
                for (var refine = 0; refine <= MaxRefinements; ++refine)
                {
                    segment = new List<Vector3[]>(n);
                    var prev = start;
                    var worst = 0.0;
                    for (var k = 1; k <= n; ++k)
                    {
                        var ring = k == n ? end : panelCorners(PlanState.Lerp(a, b, (double)k / n));
                        worst = Math.Max(worst, MaxDistance(prev, ring));
                        segment.Add(ring);
                        prev = ring;
                    }
                    // a turn moves corners along arcs, longer than the end-to-end chord: refine until the steps hold
                    if (worst <= maxCornerStepM + 1e-9 || rings.Count + 2 * n > maxRings) break;
                    n *= 2;
                }
                foreach (var ring in segment)
                {
                    if (rings.Count >= maxRings) break;
                    rings.Add(ring);
                }
            }
            return rings;
        }

        static double MaxDistance(Vector3[] p, Vector3[] q)
        {
            var max = 0.0;
            for (var k = 0; k < p.Length; ++k) max = Math.Max(max, Vector3.Distance(p[k], q[k]));
            return max;
        }
    }
}
