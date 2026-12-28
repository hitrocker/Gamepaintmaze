using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#endif

namespace PaintMaze.Services
{
    /// <summary>
    /// Schedules the local daily-puzzle reminder (6 PM, skipped when the puzzle
    /// is already done). Reminders are rebuilt whenever the app is backgrounded,
    /// a daily puzzle is finished, or the setting changes, so they always match
    /// the current streak. Android 13+ permission is asked only after the
    /// player's first daily puzzle, behind an in-game explanation.
    /// </summary>
    public sealed class DailyReminderService : MonoBehaviour
    {
        public const string ChannelId = "daily_puzzle";

        private const string KeyEnabled = "pm_daily_reminder_enabled";
        private const string KeyPromptShown = "pm_daily_reminder_prompted";

        public static DailyReminderService Instance { get; private set; }

        private DailyPuzzleService _daily;

        /// <summary>The player's choice; on by default until they decline.</summary>
        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(KeyEnabled, 1) == 1;
            private set
            {
                PlayerPrefs.SetInt(KeyEnabled, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool PromptShown
        {
            get => PlayerPrefs.GetInt(KeyPromptShown, 0) == 1;
            private set
            {
                PlayerPrefs.SetInt(KeyPromptShown, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Reminders run only after the player opted in, through the explainer or
        /// the Settings toggle (also on Android 12 and below, where the system
        /// grants notification permission without asking).
        /// </summary>
        public static bool Active => Enabled && PromptShown;

        /// <summary>
        /// The explainer is due after the first daily puzzle unless the player
        /// has already answered it or turned reminders on in Settings.
        /// </summary>
        public bool ShouldShowPrompt() => !PromptShown && Enabled;

        public void Init(DailyPuzzleService daily)
        {
            Instance = this;
            _daily = daily;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                AndroidNotificationCenter.Initialize();
                AndroidNotificationCenter.RegisterNotificationChannel(
                    new AndroidNotificationChannel
                    {
                        Id = ChannelId,
                        Name = "Daily puzzle",
                        Description = "One reminder a day when the daily puzzle is waiting.",
                        Importance = Importance.Default
                    });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Reminder] Channel setup failed: " + e.Message);
            }
#endif
            Reschedule();
        }

        /// <summary>Player answered the in-game explainer.</summary>
        public void AnswerPrompt(bool accepted)
        {
            PromptShown = true;
            if (!accepted)
            {
                Enabled = false;
                Reschedule();
                return;
            }

            Enabled = true;
            StartCoroutine(RequestPermissionThenSchedule());
        }

        /// <summary>Settings toggle.</summary>
        public void SetEnabled(bool on)
        {
            Enabled = on;
            if (on)
            {
                PromptShown = true;
                StartCoroutine(RequestPermissionThenSchedule());
            }
            else
            {
                Reschedule();
            }
        }

        public void Reschedule()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                AndroidNotificationCenter.CancelAllScheduledNotifications();
                if (!Active || _daily == null) return;
                if (AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed)
                    return;

                foreach (PlannedReminder reminder in DailyReminderPlanner.Plan(
                             DateTime.Now, _daily.StatusFor))
                {
                    AndroidNotificationCenter.SendNotification(
                        new AndroidNotification
                        {
                            Title = reminder.Title,
                            Text = reminder.Body,
                            FireTime = reminder.FireTimeLocal,
                            ShouldAutoCancel = true
                        },
                        ChannelId);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Reminder] Scheduling failed: " + e.Message);
            }
#else
            if (Active && _daily != null)
                Debug.Log("[Reminder] Would schedule " +
                          DailyReminderPlanner.Plan(DateTime.Now, _daily.StatusFor).Count +
                          " reminder(s) (Android only).");
#endif
        }

        private IEnumerator RequestPermissionThenSchedule()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed)
            {
                var request = new PermissionRequest();
                while (request.Status == PermissionStatus.RequestPending)
                    yield return null;
                if (request.Status != PermissionStatus.Allowed)
                {
                    // Declined at the system prompt: keep the setting honest.
                    Enabled = false;
                    Reschedule();
                    yield break;
                }
            }
#endif
            Reschedule();
            yield break;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Reschedule();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
