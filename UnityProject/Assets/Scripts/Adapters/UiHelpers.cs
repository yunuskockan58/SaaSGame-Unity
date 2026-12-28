using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SaaSGame.Adapters
{
    /// <summary>Helper wrappers replacing common Godot Control / Label / Button / Panel creation.</summary>
    public static class UiHelpers
    {
        public static RectTransform CreatePanel(string name, Transform parent, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bgColor;
            return go.GetComponent<RectTransform>();
        }

        public static TextMeshProUGUI CreateLabel(string name, Transform parent, string text, int fontSize = 18)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            return tmp;
        }

        public static Button CreateButton(string name, Transform parent, string label, System.Action onClick = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var btn = go.GetComponent<Button>();
            var tmp = CreateLabel("Label", go.transform, label, 16);
            tmp.alignment = TextAlignmentOptions.Center;
            var labelRt = tmp.rectTransform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }
    }
}
