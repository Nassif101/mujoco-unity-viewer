using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MujocoViewer
{
    /// <summary>
    /// The viewer: takes the frames from the stream once per picture, shows what they say, and turns keys and clicks into
    /// commands. It shows what the server has sent, and a destination that is not answered yet. Command line: <see cref="ViewerOptions"/>.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed partial class ViewerBootstrap : MonoBehaviour
    {
        const double DisplayLagS = 0.1;  // the robot is shown this far behind the stream: States come unevenly
        const int MaxFramesPerUpdate = 1024;

        [SerializeField] private RobotView robot;
        [SerializeField] private EnvironmentView environment;
        [SerializeField] private ViewerSite site;
        [SerializeField] private BoxSiteView boxSite;
        [SerializeField] private OrbitCamera robotCamera;
        [SerializeField] private FreeCamera freeCamera;
        [SerializeField] private ViewerHud hud;
        [SerializeField] private ViewerInput input;
        [SerializeField] private Minimap minimap;
        [SerializeField] private GoalPresenter goals;
        [SerializeField] private RoutePresenter route;
        [SerializeField] private PlanOverlay planOverlay;
        [SerializeField] private TraveledPath traveled;
        [SerializeField] private LidarOverlay lidar;
        [SerializeField] private PredictionOverlay prediction;
        [SerializeField] private Legend legend;
        [SerializeField] private TelemetryPanel telemetry;
        [SerializeField] private ConsolePanel consolePanel;

        private readonly ViewerState state = new ViewerState();
        private readonly ViewerCommands commands = new ViewerCommands();
        private readonly OverlaySettings overlays = new OverlaySettings();
        private readonly PathHistory traveledPath = new PathHistory();
        private readonly FrameGate gate = new FrameGate();
        private ViewerOptions options;
        private StreamClient client;
        private ConnectionStatus lastStatus = ConnectionStatus.Connecting;
        private JObject shownSession;
        private RunChoice choice;
        private double speed = 1.0;
        private double shownT = double.NaN;  // the simulation time that is shown; NaN before the first State
        private double pathT = double.NaN;   // of the traveled path's last point
        private ViewerCamera view = ViewerCamera.Orbit;
        private MapFrame artMap, map;        // the map of the site that has art, and the map shown
        private string shownSite;            // its checksum
        private string siteNotice;

        public ViewerState State => state;
        public ConsoleLog Console { get; } = new ConsoleLog();

        /// <summary>The names of the scene references that are not set.</summary>
        public IEnumerable<string> MissingReferences() =>
            GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Where(f => Attribute.IsDefined(f, typeof(SerializeField)) && f.GetValue(this) as UnityEngine.Object == null)
                .Select(f => f.Name);

        static string MapPath => Path.Combine(Application.streamingAssetsPath, "Viewer", "construction_site_v2.yaml");

        void Awake()
        {
            var missing = string.Join(", ", MissingReferences());
            if (missing.Length > 0) throw new InvalidOperationException("the scene's ViewerBootstrap lacks " + missing);
            try
            {
                options = ViewerOptions.Parse(System.Environment.GetCommandLineArgs());
            }
            catch (ArgumentException e)
            {
                optionsError = e.Message;  // shown; the viewer runs with the defaults
                options = new ViewerOptions();
            }
            var level = Array.IndexOf(QualitySettings.names, options.Quality);
            if (level >= 0) QualitySettings.SetQualityLevel(level, true);
            else optionsError = $"-quality: no quality level named {options.Quality} ({string.Join(", ", QualitySettings.names)})";
            if (options.FrameTimes != null) frameTimes = new List<(double, double)>(1 << 16);
            choice = new RunChoice(options.Scenario, options.Seed);
            speed = options.Speed;
            overlays.Set(Panel.Minimap, true);
            freeCamera.enabled = false;
            Application.logMessageReceived += OnUnityLog;
            client = new StreamClient(options.Host, options.Port, commands.Hello);
        }

        void Start()
        {
            consolePanel.Log = Console;
            consolePanel.Exported = what => Note(Severity.Info, "viewer", what);
            try
            {
                artMap = MapFrame.Load(MapPath);
            }
            catch (Exception e)  // whatever is wrong with the file, the viewer works without it
            {
                minimap.Missing = "the site's map could not be read: " + e.Message;
                Say(minimap.Missing);
            }
            shownSite = site.Checksum;
            ShowMap(artMap);
            client.Start();
        }

        void ShowMap(MapFrame frame)
        {
            map = frame;
            minimap.Initialize(map);
            if (map != null) StartCoroutine(PictureFromAbove());
        }

        // The site as its art, or as the boxes of the session's header, with a map made of them.
        void ShowSite(JObject hello)
        {
            var checksum = (string)hello["site_checksum"] ?? "";
            if (checksum == shownSite) return;
            shownSite = checksum;
            siteNotice = site.Show(checksum, (string)hello["site"]);
            var boxes = siteNotice == null ? null : SiteBoxes.FromHello(hello);
            boxSite.Show(boxes);
            ShowMap(boxes == null ? artMap : MapFrame.Of(boxes));
        }

        // One picture later, when the pipeline is ready; the site alone.
        IEnumerator PictureFromAbove()
        {
            yield return null;
            var hidden = new[] { robot.gameObject, environment.gameObject, goals.gameObject, route.gameObject, planOverlay.gameObject }
                .Where(g => g.activeSelf).ToList();
            hidden.ForEach(g => g.SetActive(false));
            minimap.RenderTopDown();
            hidden.ForEach(g => g.SetActive(true));
        }

        void Update()
        {
            var wall = Time.realtimeSinceStartupAsDouble;
            Console.BeginFrame();
            if (client.Status != lastStatus)
            {
                lastStatus = client.Status;
                Note(lastStatus == ConnectionStatus.Connected ? Severity.Info : Severity.Warning, "viewer", "connection: " + lastStatus);
            }
            for (var n = 0; n < MaxFramesPerUpdate && client.TryDequeue(out var frame); ++n)
            {
                gate.Offer(frame, f => Apply(f, wall));
            }
            var shows = state.TrySample(DisplayLagS, wall, out var sample);
            gate.Release(shows ? sample.T : state.NewestStateT, f => Apply(f, wall));
            while (state.Events.Count > 0) OnEvent(state.Events.Dequeue());
            robot.gameObject.SetActive(shows);  // before the first State there is no pose to show
            if (shows)
            {
                robot.Apply(sample, double.IsNaN(shownT) ? 0f : (float)Math.Max(0.0, sample.T - shownT));
                if (sample.T < pathT) traveledPath.Clear();  // another run
                traveledPath.Add(sample.X, sample.Y);
                shownT = pathT = sample.T;
            }
            environment.ApplyState(state);
            if (choice.Due(client.Status == ConnectionStatus.Connected, state.SessionHello != null, state.Scenarios, wall) is var (scenario, seed))
                Reset(scenario, seed, choice.RunThen);
            UpdateMinimap(shows ? (sample.X, sample.Y, sample.Yaw) : ((double, double, double)?)null);
            UpdateOverlays();
            foreach (var action in input.Actions) Perform(action);
            input.Actions.Clear();
            if (hud.PickedScenario != null)
            {
                Reset(hud.PickedScenario, 1, run: false);
                hud.PickedScenario = null;
            }
            frameTimes?.Add((wall, shownT));
            UpdatePanels(wall);
        }

        // A frame whose content does not match its type is reported in the console and skipped: it must not stop the display.
        void Apply(Frame frame, double wall)
        {
            try
            {
                state.Apply(frame, wall);
                if (frame.Type == FrameType.Hello && frame.Header["scenario"] == null) choice.NoteConnection();
                if (frame.Type == FrameType.Scan && overlays[Overlay.Lidar]) lidar.Cloud.AddScan(frame);
                if (!ReferenceEquals(state.SessionHello, shownSession)) OnSession(state.SessionHello);
            }
            catch (Exception e)
            {
                Note(Severity.Error, "viewer", $"a {frame.Type} frame could not be read: {e.Message}");
            }
        }

        void OnSession(JObject hello)
        {
            shownSession = hello;
            shownT = double.NaN;
            message.Clear();
            if (hello == null) return;  // a new connection: its run comes next, if it has one
            var known = (choice.Scenario, choice.Seed);
            var run = choice.NoteRun((string)hello["scenario"], (int?)hello["seed"] ?? 1);
            if (!state.Resumed || known != (choice.Scenario, choice.Seed))
            {
                traveledPath.Clear();
                lidar.Cloud.Clear();
            }
            ShowSite(hello);
            environment.ApplySession(hello);
            if (run) Run();
        }

        void OnEvent(Frame frame)
        {
            var (severity, subsystem, text) = ConsoleLog.FromFrame(frame);
            var wall = Time.realtimeSinceStartupAsDouble;
            Console.Add(severity, subsystem, (double?)frame.Header["t"], wall, text);
            var name = (string)frame.Header["event"];
            if (name == "run_stopped") choice.NoteFailure();
            // Refused: the run that is shown goes on, at the speed that was chosen meanwhile.
            if (name == "error" && choice.NoteFailure() && state.Running && !choice.Pending) Run();
            if (severity == Severity.Info || name == "behind" || name == "run_stopped") return;  // the status line has its own words
            message.Set(text, wall);
        }

        void UpdateMinimap((double x, double y, double yaw)? pose)
        {
            minimap.Open = overlays[Panel.Minimap];
            minimap.GoalsEnabled = state.Has("submit_goal") && state.Ended == null;
            minimap.Note = state.SessionHello == null ? "no run" : state.Ended != null ? "the run is over" : "this server's controller does not accept them";
            minimap.Robot = pose;
            minimap.Goal = state.Goal;
            minimap.Route = state.RoutePath;
            minimap.PlanSamples = overlays[Overlay.PlanPath] ? state.Plan?.Samples : null;
            foreach (var (press, release) in minimap.Gestures)
                SubmitGoal(MinimapGesture.Target(press, release, pose is { } p ? (p.x, p.y) : press));
            minimap.Gestures.Clear();
        }

        /// <summary>Asks for a destination, as a click on the minimap does.</summary>
        public void SubmitGoal((double x, double y, double yaw) target)
        {
            if (Send(commands.SubmitGoal(target.x, target.y, target.yaw)))
                state.Goal.NoteSubmitted(commands.LastClientRequest, target.x, target.y, target.yaw);
        }

        /// <summary>Does what a key does.</summary>
        public void Perform(ViewerAction action)
        {
            switch (action)
            {
                case ViewerAction.RunPause:
                    if (choice.Pending) choice.RunOrPauseThen();
                    else if (state.SessionHello == null || state.Ended != null) hud.PickerOpen = true;  // nothing to run
                    else if (!state.Running) Run();
                    else if (Send(commands.Pause())) state.NoteRunning(false, Time.realtimeSinceStartupAsDouble);
                    break;
                case ViewerAction.Step:
                    if (state.SessionHello != null && state.Ended == null && Send(commands.Step())) state.NoteRunning(false, Time.realtimeSinceStartupAsDouble);
                    break;
                case ViewerAction.SpeedDown:
                case ViewerAction.SpeedUp:
                    speed = action == ViewerAction.SpeedUp ? SpeedLadder.Up(speed) : SpeedLadder.Down(speed);
                    if (state.Running && !choice.Pending) Run();
                    break;
                case ViewerAction.NextCamera: SetCamera((ViewerCamera)(((int)view + 1) % 4)); break;
                case ViewerAction.Recenter:
                    SetCamera(ViewerCamera.Orbit);
                    break;
                case ViewerAction.ToggleMinimap: overlays.Set(Panel.Minimap, !overlays[Panel.Minimap]); break;
                case ViewerAction.CancelGoal:
                    if (state.Has("cancel_goal")) Send(commands.CancelGoal());
                    break;
                case ViewerAction.Reset:
                    if (state.SessionHello == null) hud.PickerOpen = true;
                    else Reset(choice.Scenario, choice.Seed, run: false);
                    break;
                case ViewerAction.ScenarioPicker: hud.PickerOpen = !hud.PickerOpen; break;
                case ViewerAction.NextPreset: overlays.Apply(OverlaySettings.Next(overlays.Current)); break;
                case ViewerAction.Telemetry: overlays.Toggle(Panel.Telemetry); break;
                case ViewerAction.Console: overlays.Toggle(Panel.Console); break;
                case ViewerAction.Legend: overlays.Toggle(Panel.Legend); break;
                case ViewerAction.Hud: overlays.Toggle(Panel.Hud); break;
                case ViewerAction.Pace: QualitySettings.vSyncCount = QualitySettings.vSyncCount == 2 ? 1 : 2; break;
                default: overlays.Toggle((Overlay)(action - ViewerAction.Overlay1)); break;
            }
        }

        void Run()
        {
            if (!Send(commands.Run(speed))) return;
            var wall = Time.realtimeSinceStartupAsDouble;
            state.NoteRunning(true, wall);
            state.NoteSpeedChange(speed, wall);
        }

        /// <summary>Starts a scenario; paused, or running at the viewer's speed.</summary>
        public void Reset(string name, int withSeed, bool run)
        {
            if (choice.Ask(name, withSeed, run) && Send(commands.Reset(name, withSeed))) state.NoteResetSent();
        }

        public void SetCamera(ViewerCamera next)
        {
            view = next;
            freeCamera.enabled = next == ViewerCamera.Free;
            robotCamera.enabled = next != ViewerCamera.Free;
            if (next != ViewerCamera.Free) robotCamera.Mode = next;
        }

        bool Send(JObject command)
        {
            if (client.Send(command)) return true;
            Say("not connected");
            return false;
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnUnityLog;
            WriteFrameTimes();
            client?.Dispose();
        }
    }
}
