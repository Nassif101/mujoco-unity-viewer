using Newtonsoft.Json.Linq;

namespace MujocoViewer.Core
{
    public enum MarkerState
    {
        None,
        Pending,
        Planning,
        Tracking,
        Rejected,
        Superseded,
        Reached,
        Failed,
        TimedOut,
        Canceled,
    }

    /// <summary>
    /// What the goal marker shows. A click is only <see cref="MarkerState.Pending"/> until the server has answered; from
    /// then on the marker follows the server's Goal frames. So a replacement shows only once it has taken the old goal's place,
    /// and a refused one leaves the goal that is driven to on the screen.
    /// </summary>
    public sealed class GoalMarkerModel
    {
        long pendingRequest = -1;
        (double x, double y, double yaw)? pendingTarget;
        MarkerState goalState = MarkerState.None;
        (double x, double y, double yaw)? goalTarget;

        /// <summary>Why the shown destination was refused or failed, or what holds the robot up.</summary>
        public string Reason { get; private set; } = "";

        /// <summary>The newest goal the server has reported; 0 before the first.</summary>
        public long GoalId { get; private set; }

        /// <summary>That goal is being planned for or driven to.</summary>
        public bool HasActiveGoal => Active(goalState);

        /// <summary>The destination the server has not answered yet, if any.</summary>
        public (double x, double y, double yaw)? PendingTarget => pendingTarget;

        public MarkerState State =>
            HasActiveGoal ? goalState : pendingTarget.HasValue ? MarkerState.Pending : goalState;

        public (double x, double y, double yaw)? Target =>
            HasActiveGoal ? goalTarget : pendingTarget ?? goalTarget;

        /// <summary>The state in words.</summary>
        public string Text
        {
            get
            {
                var text = State switch
                {
                    MarkerState.None => "none",
                    MarkerState.Pending => "waiting for the server's answer",
                    MarkerState.Planning => "planning the route",
                    MarkerState.Tracking => "driving there",
                    MarkerState.Rejected => "refused",
                    MarkerState.TimedOut => "timed out",
                    MarkerState.Superseded => "replaced",
                    _ => State.ToString().ToLowerInvariant(),
                };
                return string.IsNullOrEmpty(Reason) ? text : text + ": " + Reason;
            }
        }

        static bool Active(MarkerState s) => s == MarkerState.Planning || s == MarkerState.Tracking;

        public void NoteSubmitted(long clientRequest, double x, double y, double yaw)
        {
            pendingRequest = clientRequest;
            pendingTarget = (x, y, yaw);
            Reason = "";
        }

        /// <summary>Applies a <c>goal_ack</c> event. Only the answer to the pending destination matters; an accepted one has
        /// its Goal frame right behind it.</summary>
        public void ApplyAck(JObject ack)
        {
            if ((string)ack["command"] != "submit_goal") return;
            if (!pendingTarget.HasValue || (long?)ack["client_request"] != pendingRequest) return;
            if ((string)ack["action"] == "accepted") AcceptPending((long?)ack["goal_id"] ?? 0);
            else RefusePending((string)ack["reason"]);
        }

        /// <summary>The server could not do a command: the pending destination is not on its way.</summary>
        public void ApplyError(string reason)
        {
            if (pendingTarget.HasValue) RefusePending(reason);
        }

        public void ApplyGoalFrame(JObject header)
        {
            var id = (long?)header["goal_id"] ?? 0;
            if (id == 0 || id < GoalId) return;  // a refused destination (its ack tells), or an older goal's late end
            GoalId = id;
            goalState = Parse((string)header["state"]);
            if (header["target"] is JArray t && t.Count == 3) goalTarget = ((double)t[0], (double)t[1], (double)t[2]);
            var tells = goalState == MarkerState.Failed || goalState == MarkerState.TimedOut || (string)header["event"] == "blocked";
            Reason = tells ? (string)header["reason"] ?? "" : "";
        }

        void AcceptPending(long id)
        {
            if (id >= GoalId)
            {
                GoalId = id;
                goalState = MarkerState.Planning;
                goalTarget = pendingTarget;
            }
            pendingTarget = null;
        }

        void RefusePending(string reason)
        {
            if (!HasActiveGoal)  // else the goal that is driven to stays, without the other one's reason
            {
                Reason = reason ?? "";
                goalState = MarkerState.Rejected;
                goalTarget = pendingTarget;
            }
            pendingTarget = null;
        }

        public void Clear()
        {
            pendingRequest = -1;
            pendingTarget = null;
            GoalId = 0;
            goalState = MarkerState.None;
            goalTarget = null;
            Reason = "";
        }

        static MarkerState Parse(string state)
        {
            switch (state)
            {
                case "planning": return MarkerState.Planning;
                case "tracking": return MarkerState.Tracking;
                case "reached": return MarkerState.Reached;
                case "failed": return MarkerState.Failed;
                case "timed_out": return MarkerState.TimedOut;
                case "superseded": return MarkerState.Superseded;
                case "canceled": return MarkerState.Canceled;
                default: return MarkerState.None;
            }
        }
    }
}
