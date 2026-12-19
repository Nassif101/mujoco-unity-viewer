using System;
using System.Collections.Generic;
using System.Linq;
using MujocoViewer.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MujocoViewer.Tests
{
    /// <summary>The robot, the scenario's objects and the plans, where the session's frames put them.</summary>
    public sealed class ViewTests
    {
        static readonly double[] Carry = { 0, 0, 0, 0, 0.968, -1.735, 0, 0.767, 0 };

        [SetUp]
        public void Empty() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        static RobotView Robot() => ((GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(SceneContractTests.RobotPath))).GetComponent<RobotView>();

        static void Near(Vector3 expected, Vector3 actual, float tolerance = 1e-4f, string what = "") =>
            Assert.Less(Vector3.Distance(expected, actual), tolerance, $"{what} expected {expected:F4}, got {actual:F4}");

        [Test]
        public void MapPosesTurnAsInTheMapFrame()
        {
            Near(new Vector3(-2, 3, 1), MapPose.ToUnityPosition(1, 2, 3));
            Near(MapPose.ToUnityPosition(0, 1, 0), MapPose.ToUnityRotation(Math.PI / 2) * Vector3.forward, what: "yaw 90: x becomes y");
            foreach (var (roll, pitch, yaw) in new[] { (0.3, 0.0, 0.0), (0.0, 0.4, 0.0), (0.3, -0.4, 1.2), (0.0, 0.0, -2.0) })
            {
                // Rz Ry Rx on the axes x, y, z
                (double x, double y, double z) Turn(double x, double y, double z)
                {
                    (y, z) = (y * Math.Cos(roll) - z * Math.Sin(roll), y * Math.Sin(roll) + z * Math.Cos(roll));
                    (x, z) = (x * Math.Cos(pitch) + z * Math.Sin(pitch), -x * Math.Sin(pitch) + z * Math.Cos(pitch));
                    return (x * Math.Cos(yaw) - y * Math.Sin(yaw), x * Math.Sin(yaw) + y * Math.Cos(yaw), z);
                }
                var q = MapPose.ToUnityRotation(roll, pitch, yaw);
                foreach (var (x, y, z) in new[] { (1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0) })
                {
                    var t = Turn(x, y, z);
                    Near(MapPose.ToUnityPosition(t.x, t.y, t.z), q * MapPose.ToUnityPosition(x, y, z), what: $"{roll} {pitch} {yaw}");
                }
            }
        }

        [Test]
        public void TheRobotStandsAndBendsAsTheStateSays()
        {
            var robot = Robot();
            var joints = new[] { 0.5, 0.4, -1.2, 0.3, 1.0, -0.4 };
            robot.Apply(new RobotSample(0, 3, -2, 1.2, 0, 0, joints), 0f);
            Near(new Vector3(2, 0, 3), robot.transform.position);
            for (var j = 0; j < 6; ++j) Assert.AreEqual(joints[j], robot.Arm[j].Angle, 1e-5);
            var wheels = robot.GetComponentsInChildren<ViewJoint>(true).Where(j => j.JointName.Contains("wheel")).ToList();
            robot.Apply(new RobotSample(0, 3, -2, 1.2, 0.5, 0, joints), 0.1f);
            foreach (var w in wheels) Assert.AreEqual(0.05 / 0.14, w.Angle, 0.02, "0.05 m on a 0.14 m wheel");
        }

        // The model's own kinematics, in the carry pose: the panel lies level above the chassis.
        [Test]
        public void ThePanelsCornersAreWhereThePlanHasThem()
        {
            var robot = Robot();
            foreach (var state in new[] { Carry, new[] { 3, -2, 1.2, 0.5, 0.4, -1.2, 0.3, 1.0, -0.4 } })
            {
                var c = PlanOverlay.PanelCorners(robot, state);
                for (var k = 0; k < 4; ++k) Assert.AreEqual(1.2, (c[k] - c[(k + 1) % 4]).Length(), 0.002, "a 1.2 m square");
                var center = (c[0] + c[1] + c[2] + c[3]) / 4f;
                Assert.Less(Math.Sqrt(Math.Pow(center.X - state[0], 2) + Math.Pow(center.Y - state[1], 2)), 2.0, "over the planned base");
            }
            var level = PlanOverlay.PanelCorners(robot, Carry);
            Assert.Less(level.Max(p => p.Z) - level.Min(p => p.Z), 0.05f);
        }

        static JObject Hello() => JObject.Parse(@"{
            'site_boxes': [{'name': 'wall', 'center': [0,0,1], 'size': [1,1,2], 'rpy': [0,0,0]}],
            'boxes': [
                {'name': 'wall', 'center': [0,0,1], 'size': [1,1,2], 'rpy': [0,0,0], 'known': true},
                {'name': 'beam', 'center': [4,-2,1.5], 'size': [3,0.2,0.1], 'rpy': [0,0.3,0.5], 'known': true},
                {'name': 'pallet', 'center': [1,2,0.5], 'size': [1.2,0.8,1], 'rpy': [0,0,0], 'known': false}],
            'movers': [{'name': 'worker', 'size': [0.5,0.5,1.8]}],
            'reserved': [{'name': 'reserved/0', 'size': [0.6,0.6,1.8]}]}".Replace('\'', '"'));

        static Material Plain() => new Material(Shader.Find("HDRP/Lit"));

        [Test]
        public void TheScenariosObjectsStandWhereTheSessionPutsThem()
        {
            var view = new GameObject("env").AddComponent<EnvironmentView>();
            (view.BoxMaterial, view.UnmappedMaterial, view.WorkerMaterial) = (Plain(), Plain(), Plain());
            view.ApplySession(Hello());
            Transform Find(string n) => view.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == n);
            Assert.IsNull(Find("wall"), "the site has it");
            var beam = Find("beam");
            Near(new Vector3(2, 1.5f, 4), beam.position);
            Near(new Vector3(0.2f, 0.1f, 3), beam.localScale);
            Assert.Less(Quaternion.Angle(MapPose.ToUnityRotation(0, 0.3, 0.5), beam.rotation), 0.01f);
            Assert.AreSame(view.BoxMaterial, beam.GetComponent<MeshRenderer>().sharedMaterial);
            Assert.AreSame(view.UnmappedMaterial, Find("pallet").GetComponent<MeshRenderer>().sharedMaterial, "the robot's map lacks it");
            Assert.IsFalse(Find("worker").gameObject.activeSelf || Find("reserved/0").gameObject.activeSelf, "nowhere yet");

            var state = new ViewerState();
            state.Apply(new Frame
            {
                Type = FrameType.State, Blocks = new float[0][],
                Header = JObject.Parse("{\"t\":1,\"movers\":[[\"worker\",5,6],[\"stranger\",0,0]],\"bodies\":[[\"reserved/0\",1,2,0.9,0.5]]}"),
            }, 0.0);
            view.ApplyState(state);
            Near(new Vector3(-6, 0.9f, 5), Find("worker").position);
            Assert.IsTrue(Find("worker").gameObject.activeSelf);
            Near(new Vector3(-2, 0.9f, 1), Find("reserved/0").position);
            Assert.IsEmpty(view.GetComponentsInChildren<Collider>(true));

            view.ApplySession(new JObject());  // a run with nothing of it
            Assert.AreEqual(0, view.transform.childCount);
        }

        [Test]
        public void AnotherSiteHidesTheArtAndDrawsItsBoxes()
        {
            var site = new GameObject("site").AddComponent<ViewerSite>();
            var art = new GameObject("art");
            site.Configure("sha256:a", art);
            Assert.IsNull(site.Show("sha256:a", "yard"));
            Assert.IsTrue(art.activeSelf);
            StringAssert.Contains("hall", site.Show("sha256:b", "hall"));
            Assert.IsFalse(art.activeSelf);

            var view = new GameObject("boxes").AddComponent<BoxSiteView>();
            (view.BoxMaterial, view.GroundMaterial) = (Plain(), Plain());
            view.Show(SiteBoxes.FromHello(JObject.Parse(
                "{\"site_boxes\":[{\"name\":\"a\",\"center\":[4,-2,1.5],\"size\":[3,0.2,0.1],\"rpy\":[0.1,0.3,0.5]}]}")));
            Assert.AreEqual(1, view.Count);
            var mesh = view.GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.AreEqual(24 + 4, mesh.vertexCount);
            var corners = new SiteBox { X = 4, Y = -2, Z = 1.5, SizeX = 3, SizeY = 0.2, SizeZ = 0.1, Roll = 0.1, Pitch = 0.3, Yaw = 0.5 }.Corners()
                .Select(c => MapPose.ToUnityPosition(c.x, c.y, c.z)).ToList();
            foreach (var v in mesh.vertices.Take(24)) Assert.Less(corners.Min(c => Vector3.Distance(c, v)), 1e-4f, "its corners, tilted as it is");
            var faces = mesh.GetTriangles(0);
            for (var i = 0; i < faces.Length; i += 3)  // seen from outside: each face turns towards its normal
            {
                var v = mesh.vertices;
                Assert.Greater(Vector3.Dot(Vector3.Cross(v[faces[i + 1]] - v[faces[i]], v[faces[i + 2]] - v[faces[i]]), mesh.normals[faces[i]]), 0f);
            }
            view.Show(null);
            Assert.AreEqual(0, view.transform.childCount);
            view.Show(SiteBoxes.FromHello(null));  // a site of no boxes: the ground
            Assert.AreEqual(1, view.transform.childCount);
        }

        static MediumPlan Plan(Func<int, double[]> state)
        {
            var rows = new List<float>();
            for (var k = 0; k <= 20; ++k)
            {
                rows.Add(0.1f * k);
                rows.AddRange(state(k).Select(v => (float)v));
            }
            return MediumPlan.FromFrame(new Frame { Type = FrameType.Plans, Header = new JObject { ["plan_id"] = 1, ["status"] = "ok" }, Blocks = new[] { rows.ToArray() } });
        }

        [Test]
        public void GhostsStandAtEvenTimesAndNotOnOneSpot()
        {
            var moving = PlanOverlay.GhostStates(Plan(k => new[] { 0.1 * k, 0, 0, 0, 0, 0, 0, 0, 0 }), 4);
            CollectionAssert.AreEqual(new[] { 0.5, 1.0, 1.5, 2.0 }, moving.Select(s => Math.Round(s[0], 3)));
            Assert.AreEqual(1, PlanOverlay.GhostStates(Plan(k => new double[9]), 4).Count, "standing still");
            Assert.AreEqual(2.0, PlanOverlay.GhostStates(Plan(k => new[] { k < 10 ? 0 : 0.2 * (k - 10), 0, 0, 0, 0, 0, 0, 0, 0 }), 4).Last()[0], 1e-6, "the end is there");
            Assert.AreEqual(0, PlanOverlay.GhostStates(null, 4).Count);
            Assert.AreEqual(0, PredictionOverlay.GhostStates(null).Count);
        }

        [Test]
        public void ThePredictionsGhostsStayWithinItsHorizon()
        {
            MpcPrediction Over(int stages) => MpcPrediction.FromFrame(new Frame
            {
                Type = FrameType.Prediction, Header = new JObject { ["stage_dt"] = 0.1, ["status"] = "ok" }, Blocks = new[] { new float[9 * (stages + 1)] },
            });
            Assert.AreEqual(4, PredictionOverlay.GhostStates(Over(20)).Count);
            Assert.AreEqual(2, PredictionOverlay.GhostStates(Over(12)).Count);
        }
    }
}
