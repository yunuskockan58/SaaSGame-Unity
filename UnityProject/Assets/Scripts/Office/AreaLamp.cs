using System.Collections.Generic;
using UnityEngine;

namespace SaaSGame.Office
{
    /// <summary>Real light of a floor or wall lamp: faint by day, full in the evening.</summary>
    public sealed class AreaLamp : MonoBehaviour
    {
        private static readonly List<AreaLamp> All = new List<AreaLamp>();
        private static float _dusk;

        private Light _light;
        private float _power;

        public static void Attach(GameObject item, bool wall)
        {
            var go = new GameObject("LampLight");
            go.transform.SetParent(item.transform, false);
            go.transform.localPosition = wall ? new Vector3(0f, 0.16f, -0.16f) : new Vector3(0f, 1.40f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.83f, 0.62f);
            light.range = wall ? 3.2f : 4.4f;
            light.shadows = LightShadows.None;
            var lamp = go.AddComponent<AreaLamp>();
            lamp._light = light;
            lamp._power = wall ? 0.7f : 2.2f;
            All.Add(lamp);
            lamp.Apply();
        }

        /// <param name="dusk">0 at noon, 1 at night.</param>
        public static void SetDusk(float dusk)
        {
            _dusk = Mathf.Clamp01(dusk);
            All.RemoveAll(l => l == null);
            foreach (var lamp in All) lamp.Apply();
        }

        private void Apply()
        {
            if (_light != null) _light.intensity = _power * Mathf.Lerp(0.06f, 1f, _dusk);
        }
    }
}
