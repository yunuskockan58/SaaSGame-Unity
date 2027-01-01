using UnityEngine;

namespace SaaSGame.Office
{
    /// <summary>
    /// Moves the picture sideways without moving the camera, so the office stays visible next to an open side panel.
    /// One unit is half a screen width; negative values move the picture left.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ViewShift : MonoBehaviour
    {
        private Camera _camera;
        private float _target;
        private float _current;
        private bool _applied;

        public static void Set(Camera camera, float target)
        {
            if (camera == null) return;
            if (!camera.TryGetComponent<ViewShift>(out var shift))
            {
                if (Mathf.Approximately(target, 0f)) return;
                shift = camera.gameObject.AddComponent<ViewShift>();
            }
            shift._camera = camera;
            shift._target = target;
            if (Application.isPlaying) return;
            shift._current = target;
            shift.Apply();
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            _current = Mathf.Lerp(_current, _target, 1f - Mathf.Exp(-16f * Mathf.Min(Time.unscaledDeltaTime, 0.05f)));
            if (Mathf.Abs(_current - _target) < 0.002f) _current = _target;
            Apply();
        }

        private void Apply()
        {
            if (Mathf.Approximately(_current, 0f))
            {
                if (_applied) _camera.ResetProjectionMatrix();
                _applied = false;
                return;
            }
            _camera.ResetProjectionMatrix();
            var m = _camera.projectionMatrix;
            m.SetRow(0, m.GetRow(0) + m.GetRow(3) * _current);
            _camera.projectionMatrix = m;
            _applied = true;
        }

        private void OnDisable()
        {
            if (_applied && _camera != null) _camera.ResetProjectionMatrix();
            _applied = false;
            _current = 0f;
        }
    }
}
