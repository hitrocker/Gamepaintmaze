using System;
using System.Collections.Generic;

namespace PaintMaze.Services
{
    public readonly struct PlannedReminder
    {
        public DateTime FireTimeLocal { get; }
        public string Title { get; }
        public string Body { get; }

        public PlannedReminder(DateTime fireTimeLocal, string title, string body)
        {
            FireTimeLocal = fireTimeLocal;
            Title = title;
            Body = body;
        }
    }

    /// <summary>
    /// Decides which daily-puzzle reminders to schedule: one per local day at
    /// <see cref="DefaultHour"/>, skipping any day whose puzzle (UTC day at fire
    /// time) is already done, and mentioning the streak only when it is still
    /// alive at fire time.
    /// </summary>
    public static class DailyReminderPlanner
    {
        public const int DefaultHour = 18;
        public const int DaysAhead = 7;
        public const string Title = "PaintMaze";

        public static string BodyFor(int streak) =>
            streak > 0
                ? $"Today's puzzle is ready. Keep your {streak}-day streak going!"
                : "Today's PaintMaze puzzle is ready!";

        /// <param name="localNow">Current local time.</param>
        /// <param name="statusForUtcDay">Daily-puzzle status for a UTC date.</param>
        public static List<PlannedReminder> Plan(
            DateTime localNow,
            Func<DateTime, DailyPuzzleStatus> statusForUtcDay,
            int hour = DefaultHour,
            int daysAhead = DaysAhead)
        {
            var plan = new List<PlannedReminder>();
            if (statusForUtcDay == null) return plan;

            for (int day = 0; day <= daysAhead; day++)
            {
                DateTime fire = localNow.Date.AddDays(day).AddHours(hour);
                if (fire <= localNow) continue;

                DateTime puzzleDay = ToUtc(fire).Date;
                DailyPuzzleStatus status = statusForUtcDay(puzzleDay);
                if (status == null || status.IsCompleted) continue;
                plan.Add(new PlannedReminder(fire, Title, BodyFor(status.CurrentStreak)));
            }

            return plan;
        }

        private static DateTime ToUtc(DateTime local) =>
            local.Kind == DateTimeKind.Utc
                ? local
                : DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
    }
}
