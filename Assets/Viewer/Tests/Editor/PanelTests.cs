using System;
using System.Collections.Generic;
using System.Linq;
using MujocoViewer.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MujocoViewer.Tests
{
    public sealed class PanelTests
    {
        [Test]
        public void OpenPanelsDoNotOverlap()
        {
            foreach (var (w, h) in new[] { (1920f, 1080f), (1280f, 720f), (1024f, 768f), (2560f, 1440f) })
            {
                var map = PanelLayout.Minimap(w, h, 1000, 800);
                var console = PanelLayout.Console(w, h, map.xMin);
                var telemetry = PanelLayout.Telemetry(w, h, console.yMin, map.xMin);
                var legend = PanelLayout.Legend(w, h, 15, console.yMin, map.xMin);
                var areas = new[] { map, console, telemetry, legend };
                for (var i = 0; i < areas.Length; ++i)
                {
                    Assert.IsTrue(areas[i].xMin >= 0 && areas[i].yMin >= 0 && areas[i].xMax <= w + 1 && areas[i].yMax <= h + 1, $"{w}x{h}: {areas[i]}");
                    for (var j = i + 1; j < areas.Length; ++j)
                        Assert.IsFalse(areas[i].Overlaps(areas[j]), $"{w}x{h}: {areas[i]} {areas[j]}");
                }
            }
        }

        [Test]
        public void ThePointerIsOverAPanelFromEitherCorner()
        {
            var panel = new Rect(10, 20, 100, 50);  // from the top left
            Assert.IsTrue(PanelLayout.PointerOver(new Vector2(50, 1080 - 40), 1080, panel));  // from the bottom left
            Assert.IsFalse(PanelLayout.PointerOver(new Vector2(50, 40), 1080, panel));
            Assert.IsFalse(PanelLayout.PointerOver(new Vector2(0, 1080), 1080, default(Rect)));
        }

        [Test]
        public void TheSearchFieldGivesTheKeyboardBack()
        {
            Assert.IsTrue(ConsolePanel.ReleasesFocus(EventType.KeyDown, KeyCode.Escape, true));
            Assert.IsTrue(ConsolePanel.ReleasesFocus(EventType.KeyDown, KeyCode.Return, true));
            Assert.IsTrue(ConsolePanel.ReleasesFocus(EventType.MouseDown, KeyCode.None, false));
            Assert.IsFalse(ConsolePanel.ReleasesFocus(EventType.MouseDown, KeyCode.None, true));
            Assert.IsFalse(ConsolePanel.ReleasesFocus(EventType.KeyDown, KeyCode.A, true));
        }

        [Test]
        public void EveryActionHasOneKey()
        {
            var actions = ViewerKeymap.BoundKeys.Select(k => ViewerKeymap.Resolve(k, true, false).Value).ToList();
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(ViewerAction)).Cast<ViewerAction>(), actions);
            foreach (var key in new[] { Key.W, Key.A, Key.S, Key.D, Key.Q, Key.E })
                CollectionAssert.DoesNotContain(ViewerKeymap.BoundKeys, key, "the free camera's");
        }

        [Test]
        public void AResetNeedsShiftAndTypingIsNoCommand()
        {
            Assert.IsNull(ViewerKeymap.Resolve(Key.R, false, false));
            Assert.AreEqual(ViewerAction.Reset, ViewerKeymap.Resolve(Key.R, true, false));
            Assert.IsNull(ViewerKeymap.Resolve(Key.Space, false, true));
            Assert.AreEqual((int)Overlay.Prediction, ViewerAction.Overlay7 - ViewerAction.Overlay1, "keys 1 to 7 are the overlays in order");
        }
    }
}
