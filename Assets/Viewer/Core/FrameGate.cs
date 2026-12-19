using System;
using System.Collections.Generic;

namespace MujocoViewer.Core
{
    /// <summary>
    /// Holds plans, predictions, goals and events until the shown time has reached theirs: the robot is shown a little
    /// behind the newest State, and what is planned for it must not run ahead. The stream's order is kept: States, Scans and
    /// Hellos pass at once (a Hello drops what is held, which is of the run before); everything else waits in one queue, a
    /// plan for its own time, the rest for the last State's before it. The end of a run is passed on at once, after all
    /// that is held: no State comes after it to wait for.
    /// </summary>
    public sealed class FrameGate
    {
        readonly Queue<(double t, Frame frame)> held = new Queue<(double, Frame)>();
        double lastStateT = double.NegativeInfinity;

        public void Offer(Frame frame, Action<Frame> apply)
        {
            switch (frame.Type)
            {
                case FrameType.Hello:
                    held.Clear();
                    lastStateT = double.NegativeInfinity;
                    apply(frame);
                    return;
                case FrameType.State:
                    lastStateT = (double?)frame.Header["t"] ?? lastStateT;
                    apply(frame);
                    return;
                case FrameType.Scan:
                    apply(frame);
                    return;
            }
            if (frame.Type == FrameType.Event && (string)frame.Header["event"] == "run_stopped")
            {
                Release(double.PositiveInfinity, apply);
                apply(frame);
                return;
            }
            var t = frame.Type == FrameType.Plans || frame.Type == FrameType.Prediction
                ? Math.Min((double?)frame.Header["t"] ?? lastStateT, lastStateT) : lastStateT;
            if (held.Count == 0 && double.IsNegativeInfinity(t)) apply(frame);  // before any State there is nothing to wait for
            else held.Enqueue((t, frame));
        }

        public void Release(double shownT, Action<Frame> apply)
        {
            while (held.Count > 0 && held.Peek().t <= shownT + 1e-9) apply(held.Dequeue().frame);
        }
    }
}
