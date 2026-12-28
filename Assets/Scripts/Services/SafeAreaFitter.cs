using PaintMaze.Game;
using UnityEngine;

namespace PaintMaze.Services
{
    /// <summary>
    /// Keeps a full-screen child inside the safe content column, including after
    /// rotation, folding or window resizing.
    /// </summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private Rect _safe;
        private int _width;
        private int _height;

        public void Apply()
        {
            _safe = Screen.safeArea;
            _width = Mathf.Max(1, Screen.width);
            _height = Mathf.Max(1, Screen.height);
            Rect content = ScreenLayout.ContentRect(_safe, _width, _height);
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(content.xMin / _width, content.yMin / _height);
            rt.anchorMax = new Vector2(content.xMax / _width, content.yMax / _height);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void Update()
        {
            if (_safe != Screen.safeArea || _width != Screen.width || _height != Screen.height)
                Apply();
        }
    }
}
