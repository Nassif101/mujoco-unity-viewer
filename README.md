# mujoco-unity-viewer

Unity HDRP viewer for headless MuJoCo simulations: renders a live session streamed over TCP and sends user requests
(goals, pause, step).

![The robot carries its panel past a pallet and through leaning braces, then lets a worker cross](docs/viewer.webp)

*Two live runs, shown at six times real time. Green is what the medium planner plans for the panel, sky blue what the
MPC will do next, the dots are the lidar's points. The yellow box is not on the robot's map; the worker (orange) walks
across its way.*

The simulation runs without a window, on its own: physics, lidar, planning and control are the server's. The viewer
draws what the server sends, 0.1 s behind it, and sends back only what you ask for: a scenario, a destination, pause,
a step, a speed. The server is the live session of
[mujoco-site-testbed](https://github.com/Nassif101/mujoco-site-testbed); with the planner of
[wholebody-motion-planner](https://github.com/Nassif101/wholebody-motion-planner) in it, the robot drives where you
click.

## Quick start

1. **The server**, on Linux (or in a Linux container), from wholebody-motion-planner. Its
   [README](https://github.com/Nassif101/wholebody-motion-planner#build) lists the packages the build needs.

   ```bash
   git clone https://github.com/Nassif101/wholebody-motion-planner.git && cd wholebody-motion-planner
   cmake -S . -B build -DCMAKE_BUILD_TYPE=Release -DWHOLEBODY_ROS=OFF && cmake --build build -j
   build/wholebody_testbed_serve
   ```

   It listens on port 7700, for viewers on the same machine only. To run it in a container, start it with
   `--any-address` and publish the port to your machine alone (`docker run -p 127.0.0.1:7700:7700 …`): the stream has
   no password.

2. **The viewer.** Open this repository as a project in Unity 6000.5.2f1 (Unity Hub: *Add project from disk*; the
   first import takes some minutes), open `Assets/Viewer/Scenes/Viewer.unity` and press Play. Or build a player, with
   the Editor closed (`Unity` is the Editor's program; on macOS
   `/Applications/Unity/Hub/Editor/6000.5.2f1/Unity.app/Contents/MacOS/Unity`):

   ```bash
   Unity -batchmode -quit -projectPath . -buildOSXUniversalPlayer Builds/MujocoViewer.app   # or -buildWindows64Player ...
   open Builds/MujocoViewer.app --args -scenario v2_worker_crossing_nav
   ```

The viewer connects and, if the server has no run yet, starts the scenario `showcase_nav`; a run that the server has
is shown as it stands, paused (`Space` goes on, `Shift+R` starts it again). Click on the minimap: the robot drives
there; drag before you let go to set the heading it should arrive with. `F1` lists the scenarios; one chosen there
starts paused, and `Space` runs it. At first only the route is drawn: `P` adds the way the robot has come and the
medium planner's plan (preset Demo, without the minimap and the status line), and pressed again every overlay, with the
MPC's plan and the lidar's points. `M` brings the minimap back.

The player's options are `-host` and `-port` of the server (`localhost`, `7700`), `-scenario`, `-seed` and `-speed` of
a run to start with (in place of one that the server has), `-quality` (`Performant`, `Balanced` or `High Fidelity`),
and `-frame-times FILE`, which writes the times of every frame drawn to a CSV file.

## Keys

| Key | |
|---|---|
| `Space`, `.` | run or pause; one step of 0.02 s |
| `[`, `]` | slower, faster: 0.25 to 4 times real time |
| minimap click, drag; `X` | destination, with its heading; cancel it |
| `F1` (`fn F1` on a Mac), `Shift+R` | choose a scenario; start this one again (both paused) |
| `C`, `F` | next camera: around the robot, from its left side, on its panel, free; back to the first |
| right mouse button, wheel | turn and zoom; the free camera flies with `W A S D Q E` |
| `1` … `7` | overlays, below |
| `P` | presets: Off (the route alone), Demo, Diagnose (everything) |
| `M`, `T`, `L`, `H` | minimap, telemetry, legend, status line |
| `` ` `` | console: what the session and the viewer reported |
| `K` | draw only at every second refresh of the display |

## What it shows

| | Overlay | Color |
|---|---|---|
| 1 | the route to the destination | dark gray |
| 2 | the way the robot has come | blue |
| 3, 4, 5 | the medium planner's plan for the next 8 s: the base's path, ghosts of the arm and the panel, the panel's sweep | green; the path red when the plan is not feasible |
| 6 | the lidar's points, by what they hit | site gray, obstacle yellow, worker orange |
| 7 | the MPC's plan for the next 2 s | sky blue; purple while the robot holds instead |

Obstacles that the robot's map lacks are yellow, the others gray; workers are orange. A plan older than a second turns
gray, and when nothing has come from the server for half a second the status line says that the picture is old. A
destination is shown as accepted only once the server has answered; a refused one says why.

## Other sites

The scene holds the art of the test bed's `construction_site_v2`. For a session on [a site of your
own](https://github.com/Nassif101/mujoco-site-testbed#your-own-site-and-scenarios) the viewer draws the site's boxes
from the session's header, with a minimap made of them:

![A site without art, drawn as boxes](docs/other_site.jpg)

The robot is the test bed's; its model is in the scene, not in the stream.

## Other servers

Any server that speaks the test bed's
[protocol](https://github.com/Nassif101/mujoco-site-testbed/blob/main/PROTOCOL.md) will do: its Hello and State frames
alone show the robot, the workers and the site. Goals, routes and plans are the planner's frames, described in its
[live_planner.hpp](https://github.com/Nassif101/wholebody-motion-planner/blob/main/include/wholebody/testbed/live_planner.hpp).
The viewer was checked with mujoco-site-testbed `d91aeb1` and wholebody-motion-planner `5ff8b23`.

The viewer's core, in [Assets/Viewer/Core](Assets/Viewer/Core), is plain C# without Unity: the codec, the connection
and the picture of the session.

## Tests

```bash
dotnet test dotnet   # the core, without Unity; also in CI
# the same and the tests of the scene and the views, with the Editor closed:
Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml
```

The core's tests read a recorded session. Checked on a MacBook Air M4, with the server in a container on the same
machine: the scenarios `showcase_nav`, `v2_unknown_pallet_nav`, `v2_low_beam_123_nav`, `v2_worker_crossing_nav` and
`v2_worker_stops_in_lane_nav` run through the viewer at real time, and every destination is reached. In the Editor,
with every overlay and panel on, it draws 69 frames per second at 1920 × 1080 (99 % of them within 30 ms).

## Limits

- Live sessions only: it does not play back the test bed's run logs.
- A server has one viewer at a time; another one waits.
- Where the planner needs long to compute (a narrow passage), the server can fall behind real time; the status line
  shows the speed it reaches. The run is the same, only slower.
- Checked on macOS with Apple Silicon. Windows and Linux players were not tried.
- HDRP needs a GPU with compute shaders (Metal, DirectX 12 or 11, Vulkan).
- A destination can fail, or leave the robot holding where the planner finds no way on (turning inside a narrow
  passage): cancel it or pick another one.
- What the perception believes (its boxes) is not drawn, only the lidar's points.

## License and credits

- Apache-2.0, © 2026 Mohamad Nassif. The site's and the robot's models were made for this project.
- The site's textures are from [ambientCG](https://ambientcg.com), CC0 1.0
  ([sources](Assets/Viewer/Art/Site/Textures/SOURCES.md)).
- Unity's packages are downloaded by Unity under their own licenses.
