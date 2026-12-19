using System;
using System.Collections.Generic;

namespace MujocoViewer.Core
{
    /// <summary>The MPC's plan (a Prediction frame): the robot's motion over its horizon, a state every stage.</summary>
    public sealed class MpcPrediction
    {
        /// <summary>The simulation time of the first state.</summary>
        public double T { get; private set; }
        public string Status { get; private set; } = "";
        public double StageDt { get; private set; }

        /// <summary>9 values each: x, y, yaw and the six joints.</summary>
        public IReadOnlyList<double[]> States { get; private set; }

        /// <summary>The plan is not driven: the robot holds or brakes instead.</summary>
        public bool Held => !Driven(Status);

        /// <summary>A status this viewer does not know counts as a hold.</summary>
        static bool Driven(string status) => status == "ok" || status == "fallback";

        public static MpcPrediction FromFrame(Frame frame)
        {
            var h = frame.Header;
            var dt = (double?)h["stage_dt"] ?? 0.0;
            return new MpcPrediction
            {
                T = (double?)h["t"] ?? 0.0,
                Status = (string)h["status"] ?? "",
                StageDt = dt > 0.0 ? dt : 0.1,
                States = PlanState.Rows(frame, 9),
            };
        }

        /// <summary>The state <paramref name="tau"/> s after <see cref="T"/>, interpolated between stages and held at the
        /// ends; null without states.</summary>
        public double[] StateAt(double tau)
        {
            if (States.Count == 0) return null;
            var s = Math.Max(0.0, tau / StageDt);
            var k = (int)Math.Floor(Math.Min(s, States.Count - 1));
            return k >= States.Count - 1 ? (double[])States[States.Count - 1].Clone() : PlanState.Lerp(States[k], States[k + 1], s - k);
        }
    }

    /// <summary>Planned states of 9 values: x, y, yaw, q0..q5.</summary>
    static class PlanState
    {
        /// <summary>The linear blend, with yaw the short way.</summary>
        public static double[] Lerp(double[] a, double[] b, double f)
        {
            var r = new double[a.Length];
            for (var k = 0; k < r.Length; ++k) r[k] = a[k] + f * (b[k] - a[k]);
            r[2] = a[2] + f * Math.IEEERemainder(b[2] - a[2], 2 * Math.PI);
            return r;
        }

        /// <summary>Block 0 in rows of <paramref name="width"/>; an incomplete last row is ignored.</summary>
        public static List<double[]> Rows(Frame frame, int width)
        {
            var rows = new List<double[]>();
            if (frame.Blocks.Length == 0) return rows;
            var b = frame.Blocks[0];
            for (var i = 0; i + width <= b.Length; i += width)
            {
                var row = new double[width];
                for (var k = 0; k < width; ++k) row[k] = b[i + k];
                rows.Add(row);
            }
            return rows;
        }
    }
}
