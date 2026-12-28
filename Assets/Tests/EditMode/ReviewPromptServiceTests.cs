using System;
using NUnit.Framework;
using PaintMaze.Services;

namespace PaintMaze.Tests
{
    public class ReviewPromptServiceTests
    {
        [SetUp]
        public void SetUp() => EditModeTestSupport.ClearPlayerPrefs();

        [TearDown]
        public void TearDown() => EditModeTestSupport.ClearPlayerPrefs();

        [Test]
        public void CountsEachLocalDayOnce()
        {
            var day = new DateTime(2026, 12, 28, 9, 0, 0);
            ReviewPromptService.RecordPlayDay(day);
            ReviewPromptService.RecordPlayDay(day.AddHours(10));
            Assert.AreEqual(1, ReviewPromptService.PlayDays);
            ReviewPromptService.RecordPlayDay(day.AddDays(1));
            Assert.AreEqual(2, ReviewPromptService.PlayDays);
        }

        [Test]
        public void EligibleFromThirdDayUntilRequested()
        {
            var day = new DateTime(2026, 12, 28, 9, 0, 0);
            ReviewPromptService.RecordPlayDay(day);
            ReviewPromptService.RecordPlayDay(day.AddDays(1));
            Assert.IsFalse(ReviewPromptService.IsEligible());
            ReviewPromptService.RecordPlayDay(day.AddDays(5));
            Assert.IsTrue(ReviewPromptService.IsEligible());
        }
    }
}
