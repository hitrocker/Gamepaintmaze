using System;
using System.Collections.Generic;
using Firebase.Analytics;
using Firebase.Crashlytics;
using PaintMaze.Domain;
using UnityEngine;

namespace PaintMaze.Services
{
    /// <summary>
    /// Thin wrapper over Google Analytics for Firebase and Crashlytics. Events
    /// logged before Firebase is ready are queued (bounded) and flushed on
    /// <see cref="OnFirebaseReady"/>. Event names follow GA4 recommended events
    /// where one exists (level_start, level_end, earn/spend_virtual_currency).
    /// </summary>
    public static class AnalyticsService
    {
        public const string EventLevelStart = "level_start";
        public const string EventLevelEnd = "level_end";
        public const string EventLevelRestart = "level_restart";
        public const string EventLevelQuit = "level_quit";
        public const string EventHintUsed = "hint_used";
        public const string EventEarnCurrency = "earn_virtual_currency";
        public const string EventSpendCurrency = "spend_virtual_currency";
        public const string EventReviewPrompt = "review_prompt";

        public const string ParamLevelName = "level_name";
        public const string ParamDifficulty = "difficulty";
        public const string ParamLevel = "level";
        public const string ParamDaily = "daily";
        public const string ParamSuccess = "success";
        public const string ParamMoves = "moves";
        public const string ParamSeconds = "seconds";
        public const string ParamProgress = "progress_pct";
        public const string ParamHintType = "hint_type";
        public const string ParamCurrencyName = "virtual_currency_name";
        public const string ParamValue = "value";
        public const string ParamItemName = "item_name";
        public const string ParamSource = "source";

        private const string CurrencyName = "coins";
        private const int MaxQueued = 100;

        private static readonly Queue<(string name, Parameter[] parameters)> Queued = new();
        private static bool _ready;

        public static void OnFirebaseReady()
        {
            if (_ready) return;
            try
            {
                FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);
                Crashlytics.ReportUncaughtExceptionsAsFatal = true;
                Crashlytics.IsCrashlyticsCollectionEnabled = true;
                _ready = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Analytics] Init failed: " + e.Message);
                return;
            }

            while (Queued.Count > 0)
            {
                (string name, Parameter[] parameters) = Queued.Dequeue();
                Send(name, parameters);
            }
        }

        public static void Log(string name, params Parameter[] parameters)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (!_ready)
            {
                if (Queued.Count >= MaxQueued) Queued.Dequeue();
                Queued.Enqueue((name, parameters));
                return;
            }

            Send(name, parameters);
        }

        public static void LevelStart(Difficulty difficulty, int level, bool daily) =>
            Log(EventLevelStart, LevelParams(difficulty, level, daily));

        public static void LevelEnd(Difficulty difficulty, int level, bool daily,
            int moves, double seconds)
        {
            var p = new List<Parameter>(LevelParams(difficulty, level, daily))
            {
                new(ParamSuccess, 1L),
                new(ParamMoves, (long)moves),
                new(ParamSeconds, Math.Round(seconds, 1))
            };
            Log(EventLevelEnd, p.ToArray());
        }

        public static void LevelRestart(Difficulty difficulty, int level, bool daily,
            int moves, double seconds)
        {
            var p = new List<Parameter>(LevelParams(difficulty, level, daily))
            {
                new(ParamMoves, (long)moves),
                new(ParamSeconds, Math.Round(seconds, 1))
            };
            Log(EventLevelRestart, p.ToArray());
        }

        public static void LevelQuit(Difficulty difficulty, int level, bool daily,
            int moves, double seconds, int progressPercent)
        {
            var p = new List<Parameter>(LevelParams(difficulty, level, daily))
            {
                new(ParamMoves, (long)moves),
                new(ParamSeconds, Math.Round(seconds, 1)),
                new(ParamProgress, (long)progressPercent)
            };
            Log(EventLevelQuit, p.ToArray());
        }

        public static void HintUsed(bool paid, Difficulty difficulty, int level, bool daily)
        {
            var p = new List<Parameter>(LevelParams(difficulty, level, daily))
            {
                new(ParamHintType, paid ? "paid" : "free")
            };
            Log(EventHintUsed, p.ToArray());
        }

        public static void CoinsEarned(int amount, string source) =>
            Log(EventEarnCurrency,
                new Parameter(ParamCurrencyName, CurrencyName),
                new Parameter(ParamValue, (long)amount),
                new Parameter(ParamSource, source ?? string.Empty));

        public static void CoinsSpent(int amount, string itemName) =>
            Log(EventSpendCurrency,
                new Parameter(ParamCurrencyName, CurrencyName),
                new Parameter(ParamValue, (long)amount),
                new Parameter(ParamItemName, itemName ?? string.Empty));

        private static Parameter[] LevelParams(Difficulty difficulty, int level, bool daily) =>
            new[]
            {
                new Parameter(ParamLevelName,
                    (daily ? "daily_" : string.Empty) + difficulty + "_" + level),
                new Parameter(ParamDifficulty, difficulty.ToString()),
                new Parameter(ParamLevel, (long)level),
                new Parameter(ParamDaily, daily ? 1L : 0L)
            };

        private static void Send(string name, Parameter[] parameters)
        {
            try
            {
                if (parameters == null || parameters.Length == 0)
                    FirebaseAnalytics.LogEvent(name);
                else
                    FirebaseAnalytics.LogEvent(name, parameters);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Analytics] LogEvent failed: " + e.Message);
            }
        }
    }
}
