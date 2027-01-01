using System.Collections.Generic;
using UnityEngine;
using SaaSGame.Adapters;

namespace SaaSGame.Office
{
    /// <summary>Door and "in use" light of a toilet cabin. The door swings open for a moment when somebody goes in or comes out.</summary>
    public sealed class ToiletCabin : MonoBehaviour
    {
        /// <summary>Cabins with somebody inside right now, by item id.</summary>
        public static readonly HashSet<string> Busy = new HashSet<string>();

        private const float OpenAngle = -82f;
        private const float OpenSeconds = 1.1f;
        private static Material _free, _taken;

        public string ItemId = "";
        private Transform _leaf;
        private Renderer _light;
        private bool _busy;
        private float _openFor, _swing;

        public static ToiletCabin Attach(GameObject model)
        {
            var cabin = model.AddComponent<ToiletCabin>();
            var prefab = Resources.Load<GameObject>("ekipman/toilet_door");
            if (prefab != null)
            {
                cabin._leaf = Instantiate(prefab, model.transform, false).transform;
                cabin._leaf.name = "ToiletDoor";
                cabin._leaf.localPosition = new Vector3(0.385f, 0f, -0.5575f);
                cabin._leaf.localRotation = Quaternion.identity;
            }
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lamp.name = "ToiletLight";
            NodeHelpers.SafeDestroy(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(model.transform, false);
            lamp.transform.localPosition = new Vector3(-0.20f, 1.80f, -0.586f);
            lamp.transform.localScale = new Vector3(0.055f, 0.055f, 0.02f);
            cabin._light = lamp.GetComponent<Renderer>();
            cabin.Paint();
            return cabin;
        }

        private void Paint()
        {
            if (_free == null) _free = NodeHelpers.CreateStandardMaterial(new Color(0.27f, 0.74f, 0.45f), 0f, 0.4f);
            if (_taken == null) _taken = NodeHelpers.CreateStandardMaterial(new Color(0.90f, 0.30f, 0.26f), 0f, 0.4f);
            if (_light != null) _light.sharedMaterial = _busy ? _taken : _free;
        }

        private void Update()
        {
            var busy = ItemId.Length > 0 && Busy.Contains(ItemId);
            if (busy != _busy)
            {
                _busy = busy;
                _openFor = OpenSeconds;
                Paint();
            }
            _openFor = Mathf.Max(0f, _openFor - Time.deltaTime);
            var want = _openFor > 0f ? 1f : 0f;
            if (Mathf.Approximately(_swing, want)) return;
            _swing = Mathf.MoveTowards(_swing, want, Time.deltaTime * 3.2f);
            if (_leaf != null) _leaf.localRotation = Quaternion.AngleAxis(OpenAngle * Mathf.SmoothStep(0f, 1f, _swing), Vector3.up);
        }
    }
}
