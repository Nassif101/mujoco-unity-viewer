using System.Collections.Generic;
using System.Linq;

namespace MujocoViewer.Core
{
    /// <summary>One plan of the medium planner (a Plans frame): the robot's motion over the next seconds.</summary>
    public sealed class MediumPlan
    {
        const int Width = 10;  // t, x, y, yaw, q0..q5

        double[] times;

        public long PlanId { get; private set; }
        public long GoalId { get; private set; }
        public string Status { get; private set; } = "";
        public string Homotopy { get; private set; } = "";

        /// <summary>The simulation time the plan starts at.</summary>
        public double T { get; private set; }

        /// <summary>Its states every 0.1 s, 9 values each: x, y, yaw and the six joints.</summary>
        public IReadOnlyList<double[]> Samples { get; private set; }

        /// <summary>The last state's time from the plan's start (s).</summary>
        public double HorizonS => times.Length > 0 ? times[times.Length - 1] : 0.0;

        /// <summary>The planned state <paramref name="tau"/> s after the start, held at the ends; null without states.</summary>
        public double[] StateAt(double tau)
        {
            if (Samples.Count == 0) return null;
            for (var i = 0; i < times.Length; ++i)
            {
                if (tau > times[i]) continue;
                if (i == 0) return (double[])Samples[0].Clone();
                var span = times[i] - times[i - 1];
                return PlanState.Lerp(Samples[i - 1], Samples[i], span > 0.0 ? (tau - times[i - 1]) / span : 1.0);
            }
            return (double[])Samples[Samples.Count - 1].Clone();
        }

        public static MediumPlan FromFrame(Frame frame)
        {
            var h = frame.Header;
            var rows = PlanState.Rows(frame, Width);
            return new MediumPlan
            {
                PlanId = (long?)h["plan_id"] ?? 0,
                GoalId = (long?)h["goal_id"] ?? 0,
                Status = (string)h["status"] ?? "",
                Homotopy = (string)h["homotopy"] ?? "",
                T = (double?)h["t"] ?? 0.0,
                times = rows.Select(r => r[0]).ToArray(),
                Samples = rows.Select(r => r.Skip(1).ToArray()).ToList(),
            };
        }
    }
}
