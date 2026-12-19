using System.Collections.Generic;
using System.Linq;

namespace MujocoViewer.Core
{
    /// <summary>
    /// The run that is shown, and the one that is to come. One reset is on its way at a time, because its answer, the run's
    /// Hello or an error, does not say which reset it answers: a run asked for meanwhile waits, and only the newest one is
    /// kept. Until the run is there, to run or to pause means that run, and a reset that was lost with the connection is sent
    /// again on the next one. By itself the viewer starts at most one run for a connection: the one it was asked for at its
    /// start; else, on a server without a run, the one it showed before, or the default.
    /// </summary>
    public sealed class RunChoice
    {
        public const string Default = "showcase_nav";
        const double WaitS = 1.0;  // a server with a run has sent its Hello by then

        double connectedAt = double.NaN;
        bool settled;                          // nothing more to start by itself on this connection
        (string scenario, int seed)? sent;     // the reset on its way
        (string scenario, int seed)? waiting;  // asked for, not sent yet

        public RunChoice(string scenario, int seed)
        {
            Seed = seed;
            if (scenario != null) waiting = (scenario, seed);
            RunThen = true;
        }

        /// <summary>The run that is shown, or was last; no scenario before the first one.</summary>
        public string Scenario { get; private set; }
        public int Seed { get; private set; }

        /// <summary>A run was asked for and has not come yet.</summary>
        public bool Pending => sent != null || waiting != null;

        /// <summary>The run to come is to run as soon as it is there; else it stays paused.</summary>
        public bool RunThen { get; private set; }

        /// <summary>Asks for a run: true when its reset is to be sent now, false when it waits for its turn.</summary>
        public bool Ask(string scenario, int seed, bool run)
        {
            RunThen = run;
            waiting = (scenario, seed);
            if (sent != null) return false;
            (sent, waiting) = (waiting, null);
            return true;
        }

        /// <summary>Run or pause, asked for while the run is still to come.</summary>
        public void RunOrPauseThen() => RunThen = !RunThen;

        /// <summary>A run's Hello has come: true when that run is to run now.</summary>
        public bool NoteRun(string scenario, int seed)
        {
            (Scenario, Seed) = (scenario, seed);
            if (sent != (scenario, seed)) return false;  // the server had it before it read the reset
            sent = null;
            return waiting == null && RunThen;
        }

        /// <summary>The server answered with an error: true when it refused the run on its way.</summary>
        public bool NoteFailure()
        {
            var refused = sent != null;
            sent = null;
            return refused;
        }

        /// <summary>There is no connection, or a new one.</summary>
        public void NoteConnection()
        {
            (sent, waiting) = (null, waiting ?? sent);
            (connectedAt, settled) = (double.NaN, false);
        }

        /// <summary>Call it every frame: the run to ask for now, if any; it is to run when <see cref="RunThen"/> says so.</summary>
        public (string scenario, int seed)? Due(bool connected, bool hasRun, IReadOnlyList<string> scenarios, double wallNow)
        {
            if (!connected)
            {
                NoteConnection();
                return null;
            }
            if (double.IsNaN(connectedAt)) connectedAt = wallNow;
            if (sent != null || wallNow - connectedAt < WaitS) return null;
            if (waiting == null && !settled && !hasRun && scenarios.Count > 0)
            {
                waiting = (scenarios.Contains(Scenario) ? Scenario : scenarios.Contains(Default) ? Default : scenarios[0], Seed);
                RunThen = true;
            }
            settled = true;
            return waiting;
        }
    }
}
