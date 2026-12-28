using NUnit.Framework;
using PaintMaze.Game;
using UnityEngine;

namespace PaintMaze.Tests
{
    public sealed class ScreenLayoutTests
    {
        [Test]
        public void TallPhoneKeepsFullWidthAndBalancedScaling()
        {
            var safe = new Rect(0f, 40f, 1080f, 2300f);
            Assert.AreEqual(safe, ScreenLayout.ContentRect(safe, 1080f, 2400f));
            Assert.AreEqual(0.5f, ScreenLayout.CanvasMatch(1080f, 2400f));
        }

        [Test]
        public void LandscapeWindowCentresPortraitColumn()
        {
            Rect content = ScreenLayout.ContentRect(
                new Rect(0f, 0f, 2560f, 1600f), 2560f, 1600f);
            Assert.AreEqual(900f, content.width, 0.01f);
            Assert.AreEqual(1280f, content.center.x, 0.01f);
            Assert.AreEqual(1f, ScreenLayout.CanvasMatch(2560f, 1600f));
        }

        [Test]
        public void OnlyLargeScreensRotate()
        {
            Assert.IsFalse(ScreenLayout.AllowsRotation(411));
            Assert.IsTrue(ScreenLayout.AllowsRotation(600));
        }
    }
}
