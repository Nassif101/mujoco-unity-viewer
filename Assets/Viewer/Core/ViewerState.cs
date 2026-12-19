using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace MujocoViewer.Core
{
    /// <summary>One robot state from a State frame: block 0 (true base pose and arm joints) and block 2's base twist.</summary>
    public readonly struct RobotSample
    {
        public readonly double T, X, Y, Yaw, V, Omega;
        public readonly double[] Joints;

        public RobotSample(double t, double x, double y, double yaw, double v, double omega, double[] joints)
        {
            T = t; X = x; Y = y; Yaw = yaw; V = v; Omega = omega; Joints = joints;
        }
    }

    /// <summary>
    /// The viewer's picture of the session, made of the server's frames, apart from whether it runs and a destination that is
    /// not answered yet; used on the main thread. A run's Hello starts it anew. The robot is shown a little behind the newest State and interpolated, never extrapolated.
    /// </summary>
    public sealed class ViewerState
    {
        const int MaxStates = 256;  // 5 s at 50 Hz
        const double SpeedWindowS = 2.0;
        const double StaleAfterS = 0.5;
        const double OldPlanS = 1.0;

        readonly List<RobotSample> states = new List<RobotSample>();
        readonly List<double> stateWalls = new List<double>();  // each State's arrival wall time
        readonly List<JObject> stateHeaders = new List<JObject>();
        double lastDisplay = double.NegativeInfinity;
        double lastSampleWall = double.NaN;
        double rateSince = double.NegativeInfinity;  // States before this wall time ran at another speed
        double rateHint = double.NaN;                // the requested speed, used until the new rate is measured
        const double RateSettleS = 0.25;
        const double ClockGain = 2.0;      // 1/s: how fast the display clock is pulled toward newest - lag
        const double ClockSnapS = 0.5;     // further than this from its goal, the display clock jumps
        readonly Queue<(double wall, double sim)> speedSamples = new Queue<(double wall, double sim)>();
        readonly HashSet<string> capabilities = new HashSet<string>();
        readonly List<(string name, double x, double y)> movers = new List<(string, double, double)>();
        readonly List<(string name, double x, double y, double z, double yaw)> bodies =
            new List<(string, double, double, double, double)>();
        readonly List<(double x, double y, double yaw)> routePath = new List<(double, double, double)>();
        double lastStateWall = double.NegativeInfinity;
        bool running;
        double runSince = double.NegativeInfinity;
        bool awaitingResume;
        long routeGoalId;

        /// <summary>The scenarios the server has, from its own Hello.</summary>
        public IReadOnlyList<string> Scenarios { get; private set; } = Array.Empty<string>();

        /// <summary>The run's Hello, or null without a run.</summary>
        public JObject SessionHello { get; private set; }
        public JArray Boxes { get; private set; } = new JArray();
        public IReadOnlyList<(string name, double x, double y)> Movers => movers;
        public IReadOnlyList<(string name, double x, double y, double z, double yaw)> Bodies => bodies;
        public IReadOnlyList<(double x, double y, double yaw)> RoutePath => routePath;
        public long RouteId { get; private set; }

        /// <summary>Incremented on every change of the route.</summary>
        public int RouteVersion { get; private set; }
        public GoalMarkerModel Goal { get; } = new GoalMarkerModel();

        /// <summary>The medium planner's newest plan for the goal that is driven to, or null.</summary>
        public MediumPlan Plan { get; private set; }

        /// <summary>The MPC's newest plan, or null.</summary>
        public MpcPrediction Prediction { get; private set; }

        /// <summary>The run has the lidar on.</summary>
        public bool HasLidar { get; private set; }

        /// <summary>The newest State frame's header, or null.</summary>
        public JObject LastStateHeader { get; private set; }

        /// <summary>The newest State's simulation time, or NaN before the first.</summary>
        public double NewestStateT => states.Count > 0 ? states[states.Count - 1].T : double.NaN;

        /// <summary>The newest State says that the robot follows no route: the MPC then makes no plan.</summary>
        public bool Holding { get; private set; }

        /// <summary>Why the run is over (its controller failed), or null while there is one. Only a new run ends that.</summary>
        public string Ended { get; private set; }

        /// <summary>The prediction is out of date (false without one).</summary>
        public bool PredictionIsStale => Prediction != null && (NewestStateT - Prediction.T > OldPlanS || Holding);

        /// <summary>The medium plan is out of date (false without one).</summary>
        public bool PlanIsStale => Plan != null && NewestStateT - Plan.T > OldPlanS;

        /// <summary>The header of the newest State at or before <paramref name="simT"/>, or null: the telemetry of what is
        /// shown, which is a little behind what came last.</summary>
        public JObject StateHeaderAt(double simT)
        {
            for (var i = states.Count - 1; i >= 0; --i)
                if (states[i].T <= simT + 1e-9) return stateHeaders[i];
            return null;
        }

        /// <summary>The newest Event and Goal frames, for the console and the panels; the caller takes them out.</summary>
        public Queue<Frame> Events { get; } = new Queue<Frame>();

        /// <summary>Whether the session's controller says it can do or show this: "submit_goal", "route", "plans", ...</summary>
        public bool Has(string capability) => capabilities.Contains(capability);

        /// <summary>
        /// Whether the simulation runs, as far as the viewer knows: from its own commands; paused after every Hello (a
        /// run starts paused, and a client that leaves pauses it) and after a run has stopped.
        /// </summary>
        public bool Running => running;

        /// <summary>The run was there before the viewer connected: its Hello is not a new run's.</summary>
        public bool Resumed { get; private set; }

        /// <summary>The viewer asked for a new run: the next Hello is that run's, also right after connecting.</summary>
        public void NoteResetSent() => awaitingResume = false;

        /// <summary>
        /// The viewer asked for a new speed: the display clock uses it until <c>RateSettleS</c> of States have come at it, then
        /// their measured rate, which takes longer to follow.
        /// </summary>
        public void NoteSpeedChange(double speed, double wallNow)
        {
            rateSince = wallNow;
            rateHint = speed;
        }

        public void NoteRunning(bool isRunning, double wallNow)
        {
            running = isRunning;
            if (isRunning) runSince = wallNow;
        }

        /// <summary>Seconds without a State, counted from the later of the last State and the run request.</summary>
        public double SilentFor(double wallNow) => wallNow - Math.Max(lastStateWall, runSince);
        public bool IsStale(double wallNow) => running && SilentFor(wallNow) > StaleAfterS;

        public void Apply(Frame frame, double wallNow)
        {
            switch (frame.Type)
            {
                case FrameType.Hello:
                    running = false;
                    if (frame.Header["scenario"] != null)
                    {
                        StartSession(frame.Header);
                        Resumed = awaitingResume;
                        awaitingResume = false;
                    }
                    else  // the server's own, after connecting: a run it may have comes next
                    {
                        ClearSession();
                        Scenarios = frame.Header["scenarios"]?.ToObject<string[]>() ?? Array.Empty<string>();
                        awaitingResume = true;
                    }
                    break;
                case FrameType.State:
                    LastStateHeader = frame.Header;
                    Holding = frame.Header["controller"] is JObject c && ((bool?)c["holding"] ?? false);
                    ApplyState(frame, wallNow);
                    break;
                case FrameType.Goal:
                    Goal.ApplyGoalFrame(frame.Header);
                    DropWhatIsOfAnotherGoal();
                    if (((long?)frame.Header["goal_id"] ?? 0) != 0) Note(frame);  // a refused destination: its ack tells
                    break;
                case FrameType.Plans:
                    if (OfTheGoal(frame)) Plan = MediumPlan.FromFrame(frame);
                    break;
                case FrameType.Prediction:
                    Prediction = MpcPrediction.FromFrame(frame);
                    break;
                case FrameType.Route:
                    if (OfTheGoal(frame)) ApplyRoute(frame);
                    break;
                case FrameType.Event:
                    switch ((string)frame.Header["event"])
                    {
                        case "goal_ack":
                            Goal.ApplyAck(frame.Header);
                            DropWhatIsOfAnotherGoal();
                            break;
                        case "error": Goal.ApplyError((string)frame.Header["reason"]); break;
                        case "run_stopped":
                            running = false;
                            Ended = (string)frame.Header["reason"] ?? "";
                            break;
                    }
                    Note(frame);
                    break;
            }
        }

        void Note(Frame frame)
        {
            if (Events.Count >= 256) Events.Dequeue();
            Events.Enqueue(frame);
        }

        bool OfTheGoal(Frame frame) => Goal.HasActiveGoal && ((long?)frame.Header["goal_id"] ?? 0) == Goal.GoalId;

        // The route and the plan go with their goal, at once.
        void DropWhatIsOfAnotherGoal()
        {
            if (Plan != null && (Plan.GoalId != Goal.GoalId || !Goal.HasActiveGoal)) Plan = null;
            if (RouteId != 0 && (routeGoalId != Goal.GoalId || !Goal.HasActiveGoal)) ClearRoute();
        }

        void StartSession(JObject hello)
        {
            ClearSession();
            SessionHello = hello;
            HasLidar = (bool?)hello["lidar"] ?? false;
            if (hello["controller"] is JObject controller && controller["capabilities"] is JArray caps)
                foreach (var c in caps) capabilities.Add((string)c);
            Boxes = hello["boxes"] as JArray ?? new JArray();
        }

        void ClearSession()
        {
            SessionHello = null;
            Resumed = false;
            Plan = null;
            Prediction = null;
            LastStateHeader = null;
            Holding = false;
            Ended = null;
            HasLidar = false;
            capabilities.Clear();
            Boxes = new JArray();
            ClearStates();
            speedSamples.Clear();
            movers.Clear();
            bodies.Clear();
            ClearRoute();
            Goal.Clear();
            lastStateWall = double.NegativeInfinity;
        }

        void ClearStates()
        {
            states.Clear();
            stateWalls.Clear();
            stateHeaders.Clear();
            lastDisplay = double.NegativeInfinity;
            lastSampleWall = double.NaN;
        }

        void ClearRoute()
        {
            routePath.Clear();
            RouteId = 0;
            routeGoalId = 0;
            ++RouteVersion;
        }

        void ApplyState(Frame frame, double wallNow)
        {
            var t = (double)frame.Header["t"];
            if (frame.Blocks.Length > 0 && frame.Blocks[0].Length >= 9)
            {
                var b = frame.Blocks[0];
                var joints = new double[6];
                for (var j = 0; j < 6; ++j) joints[j] = b[3 + j];
                double v = 0, omega = 0;
                if (frame.Blocks.Length > 2 && frame.Blocks[2].Length >= 2)
                {
                    v = frame.Blocks[2][0];
                    omega = frame.Blocks[2][1];
                }
                if (states.Count > 0 && t < states[states.Count - 1].T) ClearStates();  // the clock restarted
                states.Add(new RobotSample(t, b[0], b[1], b[2], v, omega, joints));
                stateWalls.Add(wallNow);
                stateHeaders.Add(frame.Header);
                if (states.Count > MaxStates)
                {
                    states.RemoveAt(0);
                    stateWalls.RemoveAt(0);
                    stateHeaders.RemoveAt(0);
                }
            }
            lastStateWall = wallNow;
            speedSamples.Enqueue((wallNow, t));
            while (speedSamples.Count > 0 && speedSamples.Peek().wall < wallNow - SpeedWindowS) speedSamples.Dequeue();

            if (frame.Header["movers"] is JArray m)
            {
                movers.Clear();
                foreach (var r in m) movers.Add(((string)r[0], (double)r[1], (double)r[2]));
            }
            if (frame.Header["bodies"] is JArray bs)
            {
                bodies.Clear();
                foreach (var r in bs) bodies.Add(((string)r[0], (double)r[1], (double)r[2], (double)r[3], (double)r[4]));
            }
        }

        void ApplyRoute(Frame frame)
        {
            routePath.Clear();
            ++RouteVersion;
            var poses = frame.Blocks.Length > 0 ? frame.Blocks[0] : Array.Empty<float>();
            for (var i = 0; i + 2 < poses.Length; i += 3) routePath.Add((poses[i], poses[i + 1], poses[i + 2]));
            RouteId = (long?)frame.Header["route_id"] ?? 0;
            routeGoalId = (long?)frame.Header["goal_id"] ?? 0;
        }

        /// <summary>
        /// The robot at the display time, interpolated between the bracketing states. While running, the display
        /// time advances every frame with wall time at the rate the States arrived over the last two seconds, and is
        /// pulled toward <paramref name="lag"/> behind the newest State (it jumps there when more than 0.5 s off);
        /// paused, it is the newest State. Never past the newest State, never backwards.
        /// </summary>
        public bool TrySample(double lag, double wallNow, out RobotSample sample)
        {
            sample = default;
            if (states.Count == 0) return false;
            var newest = states.Count - 1;
            var oldest = newest;
            var windowStart = Math.Max(stateWalls[newest] - SpeedWindowS, rateSince);
            while (oldest > 0 && stateWalls[oldest - 1] >= windowStart) --oldest;
            var wallSpan = stateWalls[newest] - stateWalls[oldest];
            var rate = !double.IsNaN(rateHint) && Math.Max(wallNow, stateWalls[newest]) - rateSince < RateSettleS
                ? rateHint
                : wallSpan > 0 ? (states[newest].T - states[oldest].T) / wallSpan : 0.0;
            // The display clock runs at the rate the States come and is pulled gently toward newest - lag: States come
            // unevenly, and a clock set anew at each would jump and stop with them. Paused, the
            // newest State is shown as it is, so that a step shows at once.
            double target;
            var goal = states[newest].T - lag;
            if (!running) target = states[newest].T;
            else if (double.IsNegativeInfinity(lastDisplay) || double.IsNaN(lastSampleWall) ||
                     Math.Abs(goal - lastDisplay) > ClockSnapS)
                target = goal;
            else
            {
                var dt = Math.Max(0.0, wallNow - lastSampleWall);
                target = lastDisplay + rate * dt + ClockGain * (goal - lastDisplay) * Math.Min(dt, 0.25);
            }
            if (!double.IsNaN(lastSampleWall) && wallNow < lastSampleWall) target = lastDisplay;  // wall time went back
            target = Math.Min(states[newest].T, Math.Max(target, lastDisplay));
            lastDisplay = target;
            lastSampleWall = double.IsNaN(lastSampleWall) ? wallNow : Math.Max(lastSampleWall, wallNow);
            if (target <= states[0].T)
            {
                sample = states[0];
                return true;
            }
            for (var i = states.Count - 1; i > 0; --i)
            {
                var a = states[i - 1];
                var b = states[i];
                if (target < a.T) continue;
                var span = b.T - a.T;
                var s = span > 0 ? Math.Min(1.0, (target - a.T) / span) : 1.0;
                var joints = new double[6];
                for (var j = 0; j < 6; ++j) joints[j] = a.Joints[j] + s * Angle(b.Joints[j] - a.Joints[j]);
                sample = new RobotSample(target, a.X + s * (b.X - a.X), a.Y + s * (b.Y - a.Y),
                    Angle(a.Yaw + s * Angle(b.Yaw - a.Yaw)), a.V + s * (b.V - a.V), a.Omega + s * (b.Omega - a.Omega), joints);
                return true;
            }
            sample = states[states.Count - 1];
            return true;
        }

        /// <summary>Simulation time over wall time across the last two wall seconds of State frames.</summary>
        public double AchievedSpeed(double wallNow)
        {
            while (speedSamples.Count > 0 && speedSamples.Peek().wall < wallNow - SpeedWindowS) speedSamples.Dequeue();
            if (speedSamples.Count < 2) return 0.0;
            var first = speedSamples.Peek();
            (double wall, double sim) last = default;
            foreach (var s in speedSamples) last = s;
            var wall = last.wall - first.wall;
            return wall > 0 ? (last.sim - first.sim) / wall : 0.0;
        }

        static double Angle(double a) => Math.IEEERemainder(a, 2 * Math.PI);
    }
}
