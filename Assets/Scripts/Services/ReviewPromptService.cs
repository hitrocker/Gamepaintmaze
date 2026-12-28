using System;
using System.Globalization;
using UnityEngine;

namespace PaintMaze.Services
{
    /// <summary>
    /// Asks Google Play for the in-app review card once the player has opened
    /// the game on <see cref="RequiredPlayDays"/> different local days. It asks
    /// at most once per install, and only at a calm moment (a level win), never
    /// on launch. Play may still decide not to show the card.
    /// </summary>
    public sealed class ReviewPromptService : MonoBehaviour
    {
        public const int RequiredPlayDays = 3;

        private const string KeyPlayDays = "pm_review_play_days";
        private const string KeyLastPlayDay = "pm_review_last_play_day";
        private const string KeyRequested = "pm_review_requested";
        private const string BridgeClass = "com.hitrocker.paintmaze.review.PlayReviewBridge";

        private bool _inFlight;

        public static int PlayDays => PlayerPrefs.GetInt(KeyPlayDays, 0);
        public static bool WasRequested => PlayerPrefs.GetInt(KeyRequested, 0) == 1;

        /// <summary>Counts today as a play day if it was not counted yet.</summary>
        public static void RecordPlayDay(DateTime localNow)
        {
            string today = localNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            if (PlayerPrefs.GetString(KeyLastPlayDay, string.Empty) == today) return;
            PlayerPrefs.SetString(KeyLastPlayDay, today);
            PlayerPrefs.SetInt(KeyPlayDays, PlayDays + 1);
            PlayerPrefs.Save();
        }

        public static bool IsEligible() =>
            !WasRequested && PlayDays >= RequiredPlayDays;

        private void Start()
        {
            RecordPlayDay(DateTime.Now);
        }

        private void OnApplicationPause(bool paused)
        {
            // A session left open across midnight still counts the new day.
            if (!paused) RecordPlayDay(DateTime.Now);
        }

        /// <summary>Call after a level win; does nothing unless eligible.</summary>
        public void MaybeRequestReview()
        {
            if (_inFlight || !IsEligible()) return;
            PlayerPrefs.SetInt(KeyRequested, 1);
            PlayerPrefs.Save();
            AnalyticsService.Log(AnalyticsService.EventReviewPrompt);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                _inFlight = true;
                using var bridge = new AndroidJavaClass(BridgeClass);
                bridge.CallStatic("requestReview", gameObject.name, nameof(OnReviewFlowDone));
            }
            catch (Exception e)
            {
                _inFlight = false;
                Debug.LogWarning("[Review] Could not start review flow: " + e.Message);
            }
#else
            Debug.Log("[Review] In-app review requested (Android only).");
#endif
        }

        // Called by PlayReviewBridge through UnitySendMessage.
        private void OnReviewFlowDone(string result)
        {
            _inFlight = false;
            Debug.Log("[Review] Flow finished: " + result);
        }
    }
}
