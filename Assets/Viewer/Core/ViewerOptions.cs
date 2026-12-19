using System;
using System.Globalization;

namespace MujocoViewer.Core
{
    /// <summary>
    /// The viewer's command line: <c>-host</c> (localhost) and <c>-port</c> (7700) of the server; <c>-scenario NAME</c>,
    /// <c>-seed N</c> and <c>-speed S</c>: run this scenario after connecting; <c>-quality NAME</c>, one of the project's
    /// quality levels; <c>-frame-times FILE</c>, a CSV file with the wall time and the simulation time shown (s) of every
    /// frame drawn. What it does not know is left to Unity, which has options of its own.
    /// </summary>
    public sealed class ViewerOptions
    {
        public string Host { get; private set; } = "localhost";
        public int Port { get; private set; } = 7700;

        /// <summary>Null: the viewer chooses, and leaves a run it finds as it is.</summary>
        public string Scenario { get; private set; }
        public int Seed { get; private set; } = 1;
        public double Speed { get; private set; } = 1.0;
        public string Quality { get; private set; } = "Balanced";
        public string FrameTimes { get; private set; }

        /// <summary>Parses the arguments (the first is the program); throws ArgumentException naming the option.</summary>
        public static ViewerOptions Parse(string[] args)
        {
            var o = new ViewerOptions();
            for (var i = 1; i < args.Length; ++i)
            {
                var option = args[i];
                string Value() => ++i < args.Length ? args[i] : throw new ArgumentException($"{option} needs a value");
                switch (option)
                {
                    case "-host": o.Host = Value(); break;
                    case "-port":
                        o.Port = Integer(option, Value());
                        if (o.Port < 1 || o.Port > 65535) throw new ArgumentException($"-port: {o.Port} is not a port");
                        break;
                    case "-scenario": o.Scenario = Value(); break;
                    case "-seed":
                        o.Seed = Integer(option, Value());
                        if (o.Seed < 0) throw new ArgumentException("-seed must not be negative");
                        break;
                    case "-speed":
                        o.Speed = Number(option, Value());
                        if (!(o.Speed > 0.0)) throw new ArgumentException("-speed must be positive");
                        break;
                    case "-quality": o.Quality = Value(); break;
                    case "-frame-times": o.FrameTimes = Value(); break;
                }
            }
            return o;
        }

        static int Integer(string option, string s) =>
            int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)
                ? v : throw new ArgumentException($"{option}: '{s}' is not a whole number");

        static double Number(string option, string s) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !double.IsNaN(v) && !double.IsInfinity(v)
                ? v : throw new ArgumentException($"{option}: '{s}' is not a finite number");
    }
}
