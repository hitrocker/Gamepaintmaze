using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PaintMaze.Domain;
using PaintMaze.Services;

namespace PaintMaze.Tests
{
    public class DailyReminderPlannerTests
    {
        private static DateTime Utc(int y, int m, int d, int h = 0) =>
            new(y, m, d, h, 0, 0, DateTimeKind.Utc);

        private static Func<DateTime, DailyPuzzleStatus> Statuses(
            ISet<DateTime> completed, int streakThroughYesterday, DateTime today)
        {
            return day =>
            {
                bool done = completed.Contains(day.Date);
                int streak = 0;
                if (day.Date == today.Date) streak = streakThroughYesterday;
                else if (day.Date == today.Date.AddDays(1) && completed.Contains(today.Date))
                    streak = streakThroughYesterday + 1;
                return new DailyPuzzleStatus(
                    day.Date, DailyPuzzleService.DayId(day.Date), Difficulty.Medium,
                    1, done, streak, streak, 0, false);
            };
        }

        [Test]
        public void SchedulesTodayAndNextSevenDaysAtSixPm()
        {
            DateTime now = Utc(2026, 12, 28, 9);
            var plan = DailyReminderPlanner.Plan(
                now, Statuses(new HashSet<DateTime>(), 0, now));
            Assert.AreEqual(8, plan.Count);
            Assert.AreEqual(Utc(2026, 12, 28, 18), plan[0].FireTimeLocal);
            Assert.IsTrue(plan.All(r => r.FireTimeLocal.Hour == 18));
        }

        [Test]
        public void SkipsTodayAfterSixPmAndWhenPuzzleDone()
        {
            DateTime evening = Utc(2026, 12, 28, 19);
            var plan = DailyReminderPlanner.Plan(
                evening, Statuses(new HashSet<DateTime>(), 0, evening));
            Assert.AreEqual(Utc(2026, 12, 29, 18), plan[0].FireTimeLocal);

            DateTime morning = Utc(2026, 12, 28, 9);
            var done = new HashSet<DateTime> { morning.Date };
            plan = DailyReminderPlanner.Plan(morning, Statuses(done, 4, morning));
            Assert.IsFalse(plan.Any(r => r.FireTimeLocal.Date == morning.Date));
        }

        [Test]
        public void MentionsStreakOnlyWhileItIsAlive()
        {
            DateTime now = Utc(2026, 12, 28, 9);
            var done = new HashSet<DateTime> { now.Date };
            var plan = DailyReminderPlanner.Plan(now, Statuses(done, 4, now));
            StringAssert.Contains("5-day streak", plan[0].Body);
            Assert.AreEqual(DailyReminderPlanner.BodyFor(0), plan[1].Body);

            plan = DailyReminderPlanner.Plan(now, Statuses(new HashSet<DateTime>(), 3, now));
            StringAssert.Contains("3-day streak", plan[0].Body);
            Assert.AreEqual(DailyReminderPlanner.BodyFor(0), plan[1].Body);
        }
    }
}
