using MujocoViewer.Core;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class RunChoiceTests
    {
        static readonly string[] Server = { "first", "showcase_nav", "other" };

        // Connected from wall time `at` on; the run that is asked for 1.1 s later, paused or not.
        static (string, int)? Starts(RunChoice c, bool hasRun, string[] scenarios, double at = 10.0)
        {
            Assert.IsNull(c.Due(false, false, scenarios, at - 1.0));
            Assert.IsNull(c.Due(true, hasRun, scenarios, at), "the server may still send a run");
            Assert.IsNull(c.Due(true, hasRun, scenarios, at + 0.9));
            var due = c.Due(true, hasRun, scenarios, at + 1.1);
            if (due is var (scenario, seed)) Assert.IsTrue(c.Ask(scenario, seed, c.RunThen));
            Assert.IsNull(c.Due(true, hasRun, scenarios, at + 2.0), "it is on its way");
            return due;
        }

        [Test]
        public void AServerWithoutARunGetsTheDefaultOne()
        {
            var c = new RunChoice(null, 3);
            Assert.AreEqual(("showcase_nav", 3), Starts(c, false, Server));
            Assert.IsTrue(c.NoteRun("showcase_nav", 3), "and it runs");
            Assert.AreEqual(("a", 1), Starts(new RunChoice(null, 1), false, new[] { "a", "b" }), "a server with scenarios of its own");
            Assert.IsNull(Starts(new RunChoice(null, 1), false, new string[0]));
        }

        [Test]
        public void ItStartsOneRunForAConnection()
        {
            var c = new RunChoice(null, 1);
            Starts(c, false, Server);
            c.NoteFailure();
            Assert.IsNull(c.Due(true, false, Server, 20.0), "whatever became of it");
            c = new RunChoice(null, 1);
            Assert.IsNull(Starts(c, true, Server), "a run that is there is left alone");
            Assert.IsNull(c.Due(true, false, Server, 20.0));
        }

        [Test]
        public void TheScenarioItWasAskedForAtItsStartIsStartedOnce()
        {
            var c = new RunChoice("other", 4);
            Assert.IsTrue(c.Pending);
            Assert.IsFalse(c.NoteRun("first", 1), "the server has another run");
            Assert.AreEqual(("other", 4), Starts(c, true, Server));
            Assert.IsTrue(c.NoteRun("other", 4));
            Assert.IsNull(Starts(c, true, Server, 100.0), "connected again: the run that is there stays");
            Assert.AreEqual(("nowhere", 1), Starts(new RunChoice("nowhere", 1), false, Server), "the server says that it does not exist");
        }

        [Test]
        public void ARestartedServerGetsTheRunThatWasShown()
        {
            var c = new RunChoice(null, 1);
            c.Ask("other", 7, run: false);
            c.NoteRun("other", 7);
            Assert.AreEqual(("other", 7), Starts(c, false, Server));
            Assert.IsTrue(c.RunThen, "it runs, however the one before was started");
            c.NoteRun("other", 7);
            Assert.AreEqual(("showcase_nav", 7), Starts(c, false, new[] { "showcase_nav" }, 100.0), "another server, without that scenario");
        }

        [Test]
        public void ToRunOrPauseMeansTheRunToCome()
        {
            var c = new RunChoice(null, 1);
            Assert.IsTrue(c.Ask("other", 2, run: false));
            Assert.IsTrue(c.Pending);
            c.RunOrPauseThen();
            Assert.IsTrue(c.NoteRun("other", 2), "run it now");
            Assert.IsFalse(c.Pending);
            c.Ask("other", 2, run: true);
            c.RunOrPauseThen();
            Assert.IsFalse(c.NoteRun("other", 2), "paused again before it came");
            Assert.IsFalse(c.NoteRun("other", 2), "a run that was not asked for");
        }

        [Test]
        public void ARunAskedForWhileAnotherIsOnItsWayWaitsForTheAnswer()
        {
            var c = new RunChoice(null, 1);
            Assert.IsNull(Starts(c, true, Server));
            Assert.IsTrue(c.Ask("other", 2, run: false));
            Assert.IsFalse(c.Ask("first", 1, run: false));
            Assert.IsFalse(c.Ask("other", 2, run: true), "only the newest one is kept");
            Assert.IsNull(c.Due(true, true, Server, 20.0));
            Assert.IsFalse(c.NoteRun("other", 2), "the first one's answer");
            Assert.IsTrue(c.Pending);
            Assert.AreEqual(("other", 2), c.Due(true, true, Server, 20.1));
            Assert.IsTrue(c.Ask("other", 2, c.RunThen));
            Assert.IsTrue(c.NoteRun("other", 2));
            Assert.IsNull(c.Due(true, true, Server, 20.2));

            c.Ask("broken", 1, run: true);
            c.Ask("first", 1, run: true);
            c.NoteFailure();
            Assert.AreEqual(("first", 1), c.Due(true, true, Server, 20.3), "also when the first one fails");
        }

        [Test]
        public void ARunFromBeforeIsNotTheOneOnItsWay()
        {
            var c = new RunChoice(null, 1);
            c.Ask("other", 2, run: true);
            Assert.IsFalse(c.NoteRun("first", 1), "the server told of it before it read the reset");
            Assert.IsTrue(c.Pending);
            Assert.IsTrue(c.NoteRun("other", 2));
        }

        [Test]
        public void ARunThatFailsLeavesTheOneThatIsShown()
        {
            var c = new RunChoice(null, 1);
            c.NoteRun("other", 2);
            c.Ask("broken", 1, run: true);
            Assert.IsTrue(c.NoteFailure());
            Assert.IsFalse(c.NoteFailure(), "an error that answers something else");
            Assert.IsFalse(c.Pending);
            Assert.AreEqual(("other", 2), (c.Scenario, c.Seed));
        }

        [Test]
        public void AResetThatWasLostWithTheConnectionIsSentAgain()
        {
            var c = new RunChoice("other", 4);
            Assert.IsNull(c.Due(false, false, Server, 1.0));
            Assert.AreEqual(("other", 4), Starts(c, false, Server));
            Assert.AreEqual(("other", 4), Starts(c, false, Server, 20.0), "the server was restarted before the run was there");
            Assert.IsFalse(c.Ask("first", 1, run: false));
            Assert.AreEqual(("first", 1), Starts(c, false, Server, 30.0), "the newest one");
            Assert.IsFalse(c.RunThen);

            c.NoteConnection();  // lost and back again between two frames: only the server's Hello tells
            Assert.IsNull(c.Due(true, false, Server, 40.0));
            Assert.AreEqual(("first", 1), c.Due(true, false, Server, 41.1));
            c.Ask("first", 1, c.RunThen);
            Assert.IsFalse(c.NoteRun("first", 1));
            Assert.IsFalse(c.Pending);
        }

        [Test]
        public void AScenarioPickedRightAfterConnectingIsNotOverridden()
        {
            var c = new RunChoice("other", 4);
            c.Due(true, false, Server, 10.0);
            Assert.IsTrue(c.Ask("first", 1, run: false));
            Assert.IsNull(c.Due(true, false, Server, 11.5));
            c.NoteRun("first", 1);
            Assert.IsNull(c.Due(true, true, Server, 13.0));
        }
    }
}
