using NUnit.Framework;
using PaintMaze.Services;

namespace PaintMaze.Tests
{
    public class LeaderboardStepTests
    {
        [TestCase(0, 12, 12)]
        [TestCase(0, 900, 50)]
        [TestCase(50, 900, 100)]
        [TestCase(880, 900, 900)]
        public void WritesClimbAtMostFiftyLevels(int remote, int completed, int expected)
        {
            Assert.AreEqual(expected, LeaderboardService.NextWriteLevel(remote, completed));
        }
    }
}
