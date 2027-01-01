using System.Collections.Generic;
using UnityEngine;

namespace SaaSGame.UI
{
    /// <summary>
    /// Keeps the interface compact. Screens are laid out on a 1280x720 sheet, which looks oversized on 1080p and above.
    /// Each block of touching widgets is shrunk as one piece toward the screen edge it belongs to, so its inner layout holds.
    /// </summary>
    public sealed class UiDensity : MonoBehaviour
    {
        public const float Scale = 0.82f;
        private const float Gap = 12f;
        private static readonly Vector3[] Corners = new Vector3[4];
        private readonly HashSet<RectTransform> _done = new HashSet<RectTransform>();
        private readonly List<(RectTransform rt, Rect box)> _fresh = new List<(RectTransform, Rect)>();

        /// <summary>Marks a block that is already drawn at its final size and place, so it is left alone.</summary>
        public static void Keep(RectTransform block)
        {
            if (block != null && block.parent != null && block.parent.TryGetComponent<UiDensity>(out var density))
                density._done.Add(block);
        }

        private void LateUpdate() => Apply();

        public void Apply()
        {
            var sheet = (RectTransform)transform;
            var area = sheet.rect;
            _done.RemoveWhere(done => done == null);
            _fresh.Clear();
            foreach (Transform child in sheet)
            {
                if (!(child is RectTransform rt) || !_done.Add(rt)) continue;
                if (!rt.gameObject.activeSelf) continue;
                rt.GetWorldCorners(Corners);
                Vector2 min = sheet.InverseTransformPoint(Corners[0]), max = sheet.InverseTransformPoint(Corners[2]);
                var box = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                // Backdrops covering the whole sheet keep their size.
                if (box.width >= area.width - 10f && box.height >= area.height - 10f) continue;
                _fresh.Add((rt, box));
            }

            // Full-page screens are one composition: shrink them as a single block so their spacing is kept.
            var menu = GetComponentInParent<Menu080>();
            var gap = menu != null && (menu.Stage == "title" || menu.Stage == "create") ? area.width : Gap;

            var used = new bool[_fresh.Count];
            var group = new List<int>();
            for (var i = 0; i < _fresh.Count; i++)
            {
                if (used[i]) continue;
                used[i] = true;
                group.Clear();
                group.Add(i);
                var bounds = _fresh[i].box;
                for (var g = 0; g < group.Count; g++)
                {
                    var near = _fresh[group[g]].box;
                    near = Rect.MinMaxRect(near.xMin - gap, near.yMin - gap, near.xMax + gap, near.yMax + gap);
                    for (var j = 0; j < _fresh.Count; j++)
                    {
                        if (used[j] || !near.Overlaps(_fresh[j].box)) continue;
                        used[j] = true;
                        group.Add(j);
                        var b = _fresh[j].box;
                        bounds = Rect.MinMaxRect(Mathf.Min(bounds.xMin, b.xMin), Mathf.Min(bounds.yMin, b.yMin),
                            Mathf.Max(bounds.xMax, b.xMax), Mathf.Max(bounds.yMax, b.yMax));
                    }
                }

                var anchor = new Vector3(Edge(bounds.center.x, bounds.width, area.xMin, area.xMax),
                    Edge(bounds.center.y, bounds.height, area.yMin, area.yMax), 0f);
                foreach (var index in group)
                {
                    var rt = _fresh[index].rt;
                    var p = rt.localPosition;
                    var moved = anchor + (p - anchor) * Scale;
                    moved.z = p.z;
                    rt.localPosition = moved;
                    rt.localScale = Vector3.Scale(rt.localScale, new Vector3(Scale, Scale, 1f));
                }
            }
        }

        /// <summary>The point that stays put on one axis: an edge for blocks near it, the middle otherwise.</summary>
        private static float Edge(float center, float size, float min, float max)
        {
            var length = max - min;
            if (size < length * 0.7f)
            {
                if (center < min + length * 0.34f) return min;
                if (center > max - length * 0.34f) return max;
            }
            return (min + max) * 0.5f;
        }
    }
}
