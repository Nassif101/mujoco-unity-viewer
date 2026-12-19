using MujocoViewer.Core;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class GoalMarkerModelTests
    {
        static GoalMarkerModel Driving()
        {
            var m = new GoalMarkerModel();
            m.NoteSubmitted(1, 5.0, 6.0, 0.5);
            m.ApplyAck(Frames.Ack(1, "accepted", 4).Header);
            m.ApplyGoalFrame(Frames.Goal("route_accepted", 4, "tracking").Header);
            return m;
        }

        [Test]
        public void FollowsAGoalFromTheClickToItsEnd()
        {
            var m = new GoalMarkerModel();
            Assert.AreEqual(MarkerState.None, m.State);
            m.NoteSubmitted(1, 1.0, 2.0, 0.0);
            Assert.AreEqual(MarkerState.Pending, m.State);
            Assert.AreEqual((1.0, 2.0, 0.0), m.Target);
            m.ApplyAck(Frames.Ack(1, "accepted", 4).Header);
            Assert.AreEqual(MarkerState.Planning, m.State);
            Assert.AreEqual((1.0, 2.0, 0.0), m.Target);
            m.ApplyGoalFrame(Frames.Goal("accepted", 4, "planning").Header);
            m.ApplyGoalFrame(Frames.Goal("route_accepted", 4, "tracking").Header);
            Assert.AreEqual(MarkerState.Tracking, m.State);
            Assert.AreEqual((5.0, 6.0, 0.5), m.Target, "the server's word");
            m.ApplyGoalFrame(Frames.Goal("reached", 4, "reached").Header);
            Assert.AreEqual(MarkerState.Reached, m.State);
            Assert.IsFalse(m.HasActiveGoal);
        }

        [Test]
        public void ARefusedDestinationSaysWhyAndLeavesTheActiveGoal()
        {
            var m = new GoalMarkerModel();
            m.NoteSubmitted(1, 1.0, 2.0, 0.0);
            m.ApplyAck(Frames.Ack(1, "rejected", 0, "occupied").Header);
            Assert.AreEqual(MarkerState.Rejected, m.State);
            Assert.AreEqual("occupied", m.Reason);
            Assert.AreEqual((1.0, 2.0, 0.0), m.Target);

            m = Driving();
            m.NoteSubmitted(2, 9.0, 9.0, 0.0);
            Assert.AreEqual(MarkerState.Tracking, m.State, "still the goal that is driven to");
            Assert.AreEqual((9.0, 9.0, 0.0), m.PendingTarget);
            m.ApplyAck(Frames.Ack(2, "rejected", 0, "occupied").Header);
            Assert.AreEqual(MarkerState.Tracking, m.State);
            Assert.AreEqual((5.0, 6.0, 0.5), m.Target);
            Assert.IsNull(m.PendingTarget);
            Assert.AreEqual("driving there", m.Text, "the reason is the other destination's");
            m.ApplyGoalFrame(Frames.Goal("reached", 4, "reached", "destination reached").Header);
            Assert.AreEqual("reached", m.Text);
        }

        [Test]
        public void AReplacementTakesOverWithItsAnswer()
        {
            var m = Driving();
            m.NoteSubmitted(2, 9.0, 9.0, 0.0);
            m.ApplyAck(Frames.Ack(2, "accepted", 5).Header);
            Assert.AreEqual((9.0, 9.0, 0.0), m.Target);
            m.ApplyGoalFrame(Frames.Goal("superseded", 4, "superseded").Header);  // the old one's end, behind the answer
            Assert.AreEqual(MarkerState.Planning, m.State);
            Assert.AreEqual(5, m.GoalId);
        }

        [Test]
        public void AnAnswerToAnotherCommandChangesNothing()
        {
            var m = new GoalMarkerModel();
            m.NoteSubmitted(2, 1.0, 2.0, 0.0);
            m.ApplyAck(Frames.Ack(1, "rejected", 0, "x").Header);
            m.ApplyAck(Frames.Ack(2, "rejected", 0, "x", "cancel_goal").Header);
            Assert.AreEqual(MarkerState.Pending, m.State);
        }

        [Test]
        public void WhatHoldsTheRobotUpIsSaidUntilItDrivesOn()
        {
            var m = Driving();
            m.ApplyGoalFrame(Frames.Goal("blocked", 4, "tracking", "a worker stands in the way").Header);
            Assert.AreEqual("driving there: a worker stands in the way", m.Text);
            m.ApplyGoalFrame(Frames.Goal("route_accepted", 4, "tracking").Header);
            Assert.AreEqual("driving there", m.Text);
        }

        [Test]
        public void AFailureKeepsItsReason()
        {
            var m = Driving();
            m.ApplyGoalFrame(Frames.Goal("failed", 4, "failed", "no route").Header);
            Assert.AreEqual(MarkerState.Failed, m.State);
            Assert.AreEqual("failed: no route", m.Text);
            m.NoteSubmitted(3, 0.0, 0.0, 0.0);
            Assert.AreEqual("", m.Reason);
            Assert.AreEqual(MarkerState.Pending, m.State);
            foreach (var (state, expected) in new[] { ("timed_out", MarkerState.TimedOut), ("canceled", MarkerState.Canceled) })
            {
                m = Driving();
                m.ApplyGoalFrame(Frames.Goal(state, 4, state).Header);
                Assert.AreEqual(expected, m.State);
            }
        }
    }
}
