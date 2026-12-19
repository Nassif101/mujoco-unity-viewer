using MujocoViewer.Core;
using NUnit.Framework;

namespace MujocoViewer.Core.Tests
{
    public sealed class OverlaySettingsTests
    {
        [Test]
        public void ThePresetsShowWhatTheySay()
        {
            var s = new OverlaySettings();
            Assert.AreEqual(Preset.Off, s.Current);
            Assert.IsTrue(s[Overlay.Route] && s[Panel.Hud]);
            Assert.IsFalse(s[Overlay.Ghosts] || s[Overlay.Lidar] || s[Panel.Telemetry]);
            s.Apply(Preset.Demo);
            Assert.IsTrue(s[Overlay.Route] && s[Overlay.Traveled] && s[Overlay.Ghosts] && s[Overlay.Sweep]);
            Assert.IsFalse(s[Overlay.Lidar] || s[Overlay.Prediction] || s[Panel.Hud]);
            s.Apply(Preset.Diagnose);
            foreach (Overlay o in System.Enum.GetValues(typeof(Overlay))) Assert.IsTrue(s[o], o.ToString());
            Assert.IsTrue(s[Panel.Hud] && s[Panel.Telemetry] && s[Panel.Console] && s[Panel.Legend]);
            Assert.AreEqual(Preset.Off, OverlaySettings.Next(Preset.Diagnose));
            Assert.AreEqual(Preset.Demo, OverlaySettings.Next(Preset.Off));
        }

        [Test]
        public void ASwitchMarksThePresetModifiedUntilTheNextOne()
        {
            var s = new OverlaySettings();
            s.Toggle(Overlay.Lidar);
            Assert.IsTrue(s[Overlay.Lidar] && s.Modified);
            s.Toggle(Panel.Hud);
            Assert.IsFalse(s[Panel.Hud]);
            s.Apply(Preset.Off);
            Assert.IsTrue(s[Panel.Hud] && !s.Modified && !s[Overlay.Lidar]);
        }

        [Test]
        public void TheMinimapKeepsItsOwnState()
        {
            var s = new OverlaySettings();
            s.Set(Panel.Minimap, true);
            Assert.IsFalse(s.Modified);
            s.Apply(Preset.Diagnose);
            Assert.IsTrue(s[Panel.Minimap]);
            s.Apply(Preset.Demo);
            Assert.IsFalse(s[Panel.Minimap]);
        }
    }
}
