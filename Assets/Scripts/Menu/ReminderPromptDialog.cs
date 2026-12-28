using System;
using PaintMaze.Services;
using UnityEngine;
using UnityEngine.UI;

namespace PaintMaze.Menu
{
    /// <summary>
    /// Explains the daily reminder before Android's notification permission
    /// prompt. Shown once, after the player's first daily puzzle.
    /// </summary>
    public sealed class ReminderPromptDialog : MonoBehaviour
    {
        private Action<bool> _answered;

        public bool IsVisible => gameObject.activeSelf;

        public void Build(RectTransform parent)
        {
            transform.SetParent(parent, false);
            var root = (RectTransform)transform;
            UiKit.Stretch(root);

            Image scrim = gameObject.AddComponent<Image>();
            scrim.color = new Color(0f, 0f, 0f, 0.58f);
            scrim.raycastTarget = true;

            Image card = UiKit.Image(
                root,
                "ReminderCard",
                Theme.CardBg,
                SpriteFactory.RoundedRect(64, 28));
            UiKit.Anchor(
                card.rectTransform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(860f, 560f),
                Vector2.zero);

            Text title = UiKit.Text(
                card.rectTransform,
                "Title",
                "DAILY REMINDER?",
                48,
                Theme.Ink,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiKit.Anchor(
                title.rectTransform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(740f, 70f),
                new Vector2(0f, -60f));

            Text detail = UiKit.Text(
                card.rectTransform,
                "Detail",
                "Get one reminder at 6 PM when a new daily puzzle is waiting, " +
                "so you never lose your streak. You can turn it off in Settings.",
                27,
                Theme.InkSoft,
                TextAnchor.MiddleCenter);
            UiKit.Anchor(
                detail.rectTransform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(740f, 190f),
                new Vector2(0f, -150f));

            Button later = UiKit.Button(
                card.rectTransform,
                "NotNow",
                Theme.CircleBg,
                SpriteFactory.RoundedRect(64, 26),
                out Image laterImage);
            UiKit.Anchor(
                laterImage.rectTransform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(330f, 84f),
                new Vector2(-184f, 56f));
            Text laterText = UiKit.Text(
                laterImage.rectTransform,
                "Label",
                "NOT NOW",
                27,
                Theme.OnCircle,
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiKit.Stretch(laterText.rectTransform);
            later.onClick.AddListener(() => Answer(false));

            Button accept = UiKit.Button(
                card.rectTransform,
                "RemindMe",
                Theme.Gold,
                SpriteFactory.RoundedRect(64, 26),
                out Image acceptImage);
            UiKit.Anchor(
                acceptImage.rectTransform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(330f, 84f),
                new Vector2(184f, 56f));
            Text acceptText = UiKit.Text(
                acceptImage.rectTransform,
                "Label",
                "REMIND ME",
                27,
                Theme.Hex("#3A3320"),
                TextAnchor.MiddleCenter,
                FontStyle.Bold);
            UiKit.Stretch(acceptText.rectTransform);
            accept.onClick.AddListener(() => Answer(true));

            gameObject.SetActive(false);
        }

        public void Show(Action<bool> answered)
        {
            _answered = answered;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        private void Answer(bool accepted)
        {
            Action<bool> callback = _answered;
            _answered = null;
            gameObject.SetActive(false);
            callback?.Invoke(accepted);
        }
    }
}
