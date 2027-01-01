using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SaaSGame.Adapters
{
    /// <summary>Helper wrappers for creating Unity UI panels, labels, buttons, dropdowns, and scroll views.</summary>
    public static class UiHelpers
    {
        public static RectTransform CreatePanel(string name, Transform parent, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            if (parent != null) go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bgColor;
            return go.GetComponent<RectTransform>();
        }

        public static TextMeshProUGUI CreateLabel(string name, Transform parent, string text, int fontSize = 18)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            if (parent != null) go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            var ink = ReadableInk(tmp.font);
            if (ink != null) tmp.fontSharedMaterial = ink;
            SetReadable(tmp, fontSize);
            return tmp;
        }

        /// <summary>Small text grows to this size wherever its box has room for it.</summary>
        public const float ComfortSize = 14f;
        private const float InkWeight = 0.14f;
        private static Material _ink;
        private static TMP_FontAsset _inkFont;

        /// <summary>Sets a font size. Sizes below <see cref="ComfortSize"/> are a lower limit, used only when the box is tight.</summary>
        public static void SetReadable(TMP_Text label, float size)
        {
            if (label == null) return;
            label.fontSize = Mathf.Max(size, ComfortSize);
            label.enableAutoSizing = size < ComfortSize;
            if (!label.enableAutoSizing) return;
            label.fontSizeMin = size;
            label.fontSizeMax = ComfortSize;
        }

        /// <summary>The game font with slightly heavier strokes: thin dark letters look washed out on white in linear colour.</summary>
        private static Material ReadableInk(TMP_FontAsset font)
        {
            if (font == null || font.material == null || !font.material.HasProperty(ShaderUtilities.ID_FaceDilate)) return null;
            if (_ink != null && _inkFont == font && _ink.mainTexture == font.material.mainTexture) return _ink;
            if (_ink != null) Object.DestroyImmediate(_ink);
            _inkFont = font;
            _ink = new Material(font.material) { name = font.material.name + " Readable", hideFlags = HideFlags.HideAndDontSave };
            _ink.SetFloat(ShaderUtilities.ID_FaceDilate, InkWeight);
            return _ink;
        }

        public static Button CreateButton(string name, Transform parent, string label, System.Action onClick = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            if (parent != null) go.transform.SetParent(parent, false);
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

        public static TMP_Dropdown CreateDropdown(
            Transform parent,
            string name,
            IReadOnlyList<string> options,
            Color bg,
            Color border,
            Color textColor,
            int fontSize = 14)
        {
            var root = new GameObject(string.IsNullOrEmpty(name) ? "Dropdown" : name, typeof(RectTransform), typeof(Image), typeof(TMP_Dropdown));
            if (parent != null) root.transform.SetParent(parent, false);

            var rootImg = root.GetComponent<Image>();
            rootImg.color = bg;
            rootImg.raycastTarget = true;

            if (border.a > 0f)
            {
                var outline = root.AddComponent<Outline>();
                outline.effectColor = border;
                outline.effectDistance = new Vector2(1f, -1f);
            }

            var caption = CreateLabel("Label", root.transform, "", fontSize);
            caption.color = textColor;
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            caption.raycastTarget = false;
            var captionRt = caption.rectTransform;
            captionRt.anchorMin = Vector2.zero;
            captionRt.anchorMax = Vector2.one;
            captionRt.offsetMin = new Vector2(10f, 2f);
            captionRt.offsetMax = new Vector2(-24f, -2f);

            var arrow = CreateLabel("Arrow", root.transform, "v", Mathf.Max(10, fontSize - 2));
            arrow.color = new Color(textColor.r, textColor.g, textColor.b, Mathf.Clamp01(textColor.a * 0.78f));
            arrow.alignment = TextAlignmentOptions.Center;
            arrow.raycastTarget = false;
            var arrowRt = arrow.rectTransform;
            arrowRt.anchorMin = new Vector2(1f, 0f);
            arrowRt.anchorMax = new Vector2(1f, 1f);
            arrowRt.pivot = new Vector2(1f, 0.5f);
            arrowRt.sizeDelta = new Vector2(22f, 0f);
            arrowRt.anchoredPosition = new Vector2(-2f, 0f);

            // Complete TMP_Dropdown Template hierarchy
            var templateGo = new GameObject("Template", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            templateGo.transform.SetParent(root.transform, false);
            var templateRt = templateGo.GetComponent<RectTransform>();
            templateRt.anchorMin = new Vector2(0f, 0f);
            templateRt.anchorMax = new Vector2(1f, 0f);
            templateRt.pivot = new Vector2(0.5f, 1f);
            templateRt.anchoredPosition = new Vector2(0f, -2f);
            templateRt.sizeDelta = new Vector2(0f, 168f);

            var listBg = new Color(bg.r, bg.g, bg.b, Mathf.Max(bg.a, 0.97f));
            var templateImg = templateGo.GetComponent<Image>();
            templateImg.color = listBg;
            templateImg.raycastTarget = true;

            if (border.a > 0f)
            {
                var tOutline = templateGo.AddComponent<Outline>();
                tOutline.effectColor = border;
                tOutline.effectDistance = new Vector2(1f, -1f);
            }

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(templateGo.transform, false);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.pivot = new Vector2(0f, 1f);
            viewportRt.offsetMin = new Vector2(0f, 2f);
            viewportRt.offsetMax = new Vector2(0f, -2f);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 30f);

            var itemGo = new GameObject("Item", typeof(RectTransform), typeof(Toggle));
            itemGo.transform.SetParent(contentGo.transform, false);
            var itemRt = itemGo.GetComponent<RectTransform>();
            itemRt.anchorMin = new Vector2(0f, 0.5f);
            itemRt.anchorMax = new Vector2(1f, 0.5f);
            itemRt.pivot = new Vector2(0.5f, 0.5f);
            itemRt.sizeDelta = new Vector2(0f, 28f);

            var itemBgGo = new GameObject("Item Background", typeof(RectTransform), typeof(Image));
            itemBgGo.transform.SetParent(itemGo.transform, false);
            var itemBgRt = itemBgGo.GetComponent<RectTransform>();
            itemBgRt.anchorMin = Vector2.zero;
            itemBgRt.anchorMax = Vector2.one;
            itemBgRt.offsetMin = Vector2.zero;
            itemBgRt.offsetMax = Vector2.zero;
            var itemBgImg = itemBgGo.GetComponent<Image>();
            itemBgImg.color = new Color(
                Mathf.Clamp01(listBg.r * 0.92f),
                Mathf.Clamp01(listBg.g * 0.92f),
                Mathf.Clamp01(listBg.b * 0.92f),
                0.9f);

            var itemCheckGo = new GameObject("Item Checkmark", typeof(RectTransform), typeof(Image));
            itemCheckGo.transform.SetParent(itemGo.transform, false);
            var itemCheckRt = itemCheckGo.GetComponent<RectTransform>();
            itemCheckRt.anchorMin = new Vector2(0f, 0.5f);
            itemCheckRt.anchorMax = new Vector2(0f, 0.5f);
            itemCheckRt.pivot = new Vector2(0.5f, 0.5f);
            itemCheckRt.anchoredPosition = new Vector2(12f, 0f);
            itemCheckRt.sizeDelta = new Vector2(8f, 8f);
            var itemCheckImg = itemCheckGo.GetComponent<Image>();
            itemCheckImg.color = textColor;
            itemCheckImg.raycastTarget = false;

            var itemLabel = CreateLabel("Item Label", itemGo.transform, "", fontSize);
            itemLabel.color = textColor;
            itemLabel.alignment = TextAlignmentOptions.MidlineLeft;
            itemLabel.overflowMode = TextOverflowModes.Ellipsis;
            itemLabel.raycastTarget = false;
            var itemLabelRt = itemLabel.rectTransform;
            itemLabelRt.anchorMin = Vector2.zero;
            itemLabelRt.anchorMax = Vector2.one;
            itemLabelRt.offsetMin = new Vector2(24f, 2f);
            itemLabelRt.offsetMax = new Vector2(-8f, -2f);

            var toggle = itemGo.GetComponent<Toggle>();
            toggle.targetGraphic = itemBgImg;
            toggle.graphic = itemCheckImg;
            toggle.isOn = false;

            var sr = templateGo.GetComponent<ScrollRect>();
            sr.viewport = viewportRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 24f;

            templateGo.SetActive(false);

            var dd = root.GetComponent<TMP_Dropdown>();
            dd.targetGraphic = rootImg;
            dd.template = templateRt;
            dd.captionText = caption;
            dd.itemText = itemLabel;
            dd.options.Clear();
            if (options != null)
            {
                for (int i = 0; i < options.Count; i++)
                    dd.options.Add(new TMP_Dropdown.OptionData(options[i] ?? ""));
            }
            dd.SetValueWithoutNotify(0);
            dd.RefreshShownValue();
            return dd;
        }

        public static ScrollRect CreateScrollRect(
            Transform parent,
            string name,
            float spacing = 6f,
            RectOffset padding = null,
            bool horizontal = false,
            bool vertical = true)
        {
            var scrollGo = new GameObject(string.IsNullOrEmpty(name) ? "ScrollView" : name, typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            if (parent != null) scrollGo.transform.SetParent(parent, false);
            var bg = scrollGo.GetComponent<Image>();
            bg.color = Color.clear;
            bg.raycastTarget = true;

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = Vector2.zero;
            viewportRt.offsetMax = Vector2.zero;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = padding ?? new RectOffset(0, 0, 0, 0);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = vertical ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            fitter.horizontalFit = horizontal ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = viewportRt;
            sr.content = contentRt;
            sr.horizontal = horizontal;
            sr.vertical = vertical;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 24f;
            return sr;
        }
    }
}
