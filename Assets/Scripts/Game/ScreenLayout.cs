using UnityEngine;

namespace PaintMaze.Game
{
    /// <summary>
    /// The game is designed as a 9:16 portrait layout. Wider windows (tablets,
    /// foldables, landscape, split screen) keep that layout in a centred column
    /// while backgrounds, scrims and the 3D board use the whole window.
    /// </summary>
    public static class ScreenLayout
    {
        public const float DesignAspect = 1080f / 1920f;
        public const int LargeScreenMinWidthDp = 600;

        /// <summary>CanvasScaler width/height match for a window size.</summary>
        public static float CanvasMatch(float width, float height)
        {
            return width > height * DesignAspect ? 1f : 0.5f;
        }

        /// <summary>The safe area, limited to the centred design column.</summary>
        public static Rect ContentRect(Rect safe, float width, float height)
        {
            float column = Mathf.Min(width, height * DesignAspect);
            float left = (width - column) * 0.5f;
            return Rect.MinMaxRect(
                Mathf.Max(safe.xMin, left), safe.yMin,
                Mathf.Min(safe.xMax, left + column), safe.yMax);
        }

        /// <summary>Phones stay portrait; large screens follow the device.</summary>
        public static bool AllowsRotation(int smallestWidthDp)
        {
            return smallestWidthDp >= LargeScreenMinWidthDp;
        }

        public static void ApplyOrientation()
        {
            if (!AllowsRotation(SmallestWidthDp()))
            {
                Screen.orientation = ScreenOrientation.Portrait;
                return;
            }
            FollowDevice();
        }

        // Asks Android directly: setting Unity's AutoRotation still requested
        // portrait on a tablet.
        private static void FollowDevice()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const int fullUser = 13; // ActivityInfo.SCREEN_ORIENTATION_FULL_USER
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call("setRequestedOrientation", fullUser);
#endif
        }

        private static int SmallestWidthDp()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var resources = activity.Call<AndroidJavaObject>("getResources");
            using var configuration = resources.Call<AndroidJavaObject>("getConfiguration");
            return configuration.Get<int>("smallestScreenWidthDp");
#else
            return 0;
#endif
        }
    }
}
