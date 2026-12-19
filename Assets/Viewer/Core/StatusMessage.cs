using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MujocoViewer.Core
{
    /// <summary>The status line's message (a refusal, an error). It disappears after a while, and with a new session.</summary>
    public sealed class StatusMessage
    {
        readonly double holdS;
        string text = "";
        double setAt = double.NegativeInfinity;

        public StatusMessage(double holdS) => this.holdS = holdS;

        public void Set(string message, double wallNow)
        {
            text = message ?? "";
            setAt = wallNow;
        }

        public void Clear() => text = "";
        public string Text(double wallNow) => wallNow - setAt <= holdS ? text : "";

        /// <summary>
        /// The warnings in <paramref name="now"/> that are not in <paramref name="before"/>: the console gets each once.
        /// Numbers do not count, so a warning whose figures change ("nothing has come for 1.2 s") is one warning.
        /// </summary>
        public static IEnumerable<string> Added(IReadOnlyCollection<string> before, IReadOnlyCollection<string> now)
        {
            var known = new HashSet<string>();
            foreach (var w in before) known.Add(Key(w));
            foreach (var w in now)
                if (known.Add(Key(w))) yield return w;
        }

        static string Key(string warning) => Regex.Replace(warning, "[0-9]+(\\.[0-9]+)?", "#");
    }
}
