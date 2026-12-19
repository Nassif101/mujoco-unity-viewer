using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MujocoViewer.Tests
{
    /// <summary>What the scene and the project must hold, and what they must not.</summary>
    public sealed class SceneContractTests
    {
        public const string ScenePath = "Assets/Viewer/Scenes/Viewer.unity";
        public const string RobotPath = "Assets/Viewer/Art/Robot/Robot.prefab";
        Scene scene;

        [OneTimeSetUp]
        public void Open() => scene = EditorSceneManager.OpenScene(ScenePath);

        T[] All<T>() where T : Component => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        [Test]
        public void EveryAssetTheSceneUsesLiesInTheViewersFoldersOrAPackage()
        {
            var others = AssetDatabase.GetDependencies(ScenePath, true).Where(p => !p.StartsWith("Assets/Viewer/") && !p.StartsWith("Packages/"));
            CollectionAssert.IsEmpty(others);
        }

        [Test]
        public void TheProjectHasNoAssetOutsideItsOwnFolders()
        {
            var folders = Directory.GetFileSystemEntries("Assets").Select(Path.GetFileName).Where(n => !n.EndsWith(".meta") && n[0] != '.');
            CollectionAssert.IsSubsetOf(folders, new[] { "Viewer", "StreamingAssets" });
        }

        [Test]
        public void NothingIsMissingAndThereIsNoPhysics()
        {
            foreach (var t in All<Transform>())
            {
                Assert.IsFalse(PrefabUtility.IsPrefabAssetMissing(t.gameObject), t.name);
                Assert.IsFalse(t.GetComponents<Component>().Any(c => c == null), t.name + " has a missing script");
            }
            Assert.IsEmpty(All<Collider>());
            Assert.IsEmpty(All<Rigidbody>());
            Assert.IsEmpty(All<ArticulationBody>());
            foreach (var r in All<MeshRenderer>()) Assert.IsFalse(r.sharedMaterials.Any(m => m == null), r.name + " lacks a material");
            foreach (var m in All<MeshFilter>()) Assert.IsNotNull(m.sharedMesh, m.name);
        }

        [Test]
        public void TheViewerIsWired()
        {
            CollectionAssert.IsEmpty(All<ViewerBootstrap>().Single().MissingReferences());
            var camera = All<OrbitCamera>().Single();
            Assert.IsNotNull(camera.Target);
            Assert.IsNotNull(camera.PayloadTarget);
            var environment = All<EnvironmentView>().Single();
            Assert.IsTrue(environment.BoxMaterial && environment.UnmappedMaterial && environment.WorkerMaterial);
            Assert.AreEqual(ScenePath, EditorBuildSettings.scenes.Single(s => s.enabled).path);
        }

        // the checksum mujoco-site-testbed's construction_site_v2 gives in a session's Hello
        [Test]
        public void TheSceneKnowsItsSite()
        {
            var site = All<ViewerSite>().Single();
            Assert.AreEqual("sha256:477b81a9f1547f0deaac762b715c2fc3a2bd20fc9c130afc40b9e8dd8670aa20", site.Checksum);
            Assert.Greater(site.Art.GetComponentsInChildren<MeshRenderer>(true).Length, 300);
        }

        [Test]
        public void TheRobotHasItsSixJointsFourWheelsAndPanel()
        {
            var robot = AssetDatabase.LoadAssetAtPath<GameObject>(RobotPath).GetComponent<RobotView>();
            CollectionAssert.AreEqual(new[]
            {
                "shoulder_pan_joint", "shoulder_lift_joint", "elbow_joint", "wrist_1_joint", "wrist_2_joint", "wrist_3_joint",
            }, robot.Arm.Select(j => j.JointName));
            Assert.AreEqual(4, robot.Wheels);
            Assert.IsNotNull(robot.Panel);
            Assert.IsNotNull(robot.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == "Lidar"));
        }

        [Test]
        public void EveryTextureIsListedInTheSources()
        {
            const string folder = "Assets/Viewer/Art/Site/Textures";
            var sources = File.ReadAllText(folder + "/SOURCES.md");
            foreach (var f in Directory.GetFiles("Assets/Viewer/Art", "*.*", SearchOption.AllDirectories)
                         .Where(f => new[] { ".jpg", ".jpeg", ".png", ".tga", ".exr", ".hdr" }.Contains(Path.GetExtension(f).ToLowerInvariant())))
            {
                StringAssert.StartsWith(folder, f.Replace('\\', '/'));
                StringAssert.Contains($"| {Path.GetFileName(Path.GetDirectoryName(f))} |", sources);
            }
        }
    }
}
