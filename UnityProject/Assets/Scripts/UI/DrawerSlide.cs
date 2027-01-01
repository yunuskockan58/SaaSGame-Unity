using UnityEngine;

namespace SaaSGame.UI
{
    /// <summary>Slides a freshly opened side panel in from the right edge. It removes itself once the panel is in place.</summary>
    public sealed class DrawerSlide : MonoBehaviour
    {
        private const float Seconds = 0.2f;
        private RectTransform _panel;
        private Vector2 _rest;
        private float _distance;
        private float _elapsed;

        public static void Play(RectTransform panel, float distance)
        {
            if (panel == null || !Application.isPlaying) return;
            var slide = panel.gameObject.AddComponent<DrawerSlide>();
            slide._panel = panel;
            slide._rest = panel.anchoredPosition;
            slide._distance = distance;
            slide.Place(0f);
        }

        private void Place(float t)
        {
            var left = 1f - t;
            _panel.anchoredPosition = _rest + new Vector2(_distance * left * left * left, 0f);
        }

        private void Update()
        {
            // A long frame (the panel has just been built) must not swallow the movement.
            _elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Place(Mathf.Clamp01(_elapsed / Seconds));
            if (_elapsed >= Seconds) Destroy(this);
        }
    }
}
