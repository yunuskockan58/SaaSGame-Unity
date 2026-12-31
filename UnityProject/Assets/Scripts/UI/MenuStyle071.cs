using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;

namespace SaaSGame.UI
{
    /// <summary>
    /// Dengeli Arduvaz (Mat Indie Tycoon) visual system tokens and shared Unity uGUI builders.
    /// </summary>
    public static class MenuStyle071
    {
        public static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        // Canonical Dengeli Arduvaz tokens (low-glare matte stone-blue & steel-indigo)
        public static readonly Color Win = Hex("#D8E0EA");
        public static readonly Color Glass = Hex("#E0E7F0EB");
        public static readonly Color GlassSheet = Hex("#D8E0EAF5");
        public static readonly Color GlassSoft = Hex("#E5EBF2");
        public static readonly Color WorkInset = Hex("#CDD7E3");
        public static readonly Color Border = Hex("#B6C4D4");
        public static readonly Color Hairline = Hex("#9EB0C4");
        public static readonly Color Lip = Hex("#8D9FB3");
        public static readonly Color Head = Hex("#36537E");
        public static readonly Color HeadLip = Hex("#273E61");
        public static readonly Color OnPrimary = Hex("#F1F5F9");
        public static readonly Color OnLight = Hex("#1E293B");
        public static readonly Color Emerald = Hex("#14532D");
        public static readonly Color Amber = Hex("#78350F");
        public static readonly Color Coral = Hex("#881337");
        public static readonly Color Ice = Hex("#36537E");

        // Semantic badge / status tokens
        public static readonly Color OkBg = Hex("#CBE3D4");
        public static readonly Color OkEdge = Hex("#96C2A7");
        public static readonly Color OkInk = Hex("#14532D");
        public static readonly Color WarnBg = Hex("#E8DEC1");
        public static readonly Color WarnEdge = Hex("#CBB985");
        public static readonly Color WarnInk = Hex("#78350F");
        public static readonly Color ErrBg = Hex("#EBD2D2");
        public static readonly Color ErrEdge = Hex("#D1A1A1");
        public static readonly Color ErrInk = Hex("#881337");
        public static readonly Color Danger = Hex("#9F2A3B");
        public static readonly Color Track = Hex("#BDCAD8");
        public static readonly Color Fill = Hex("#3D6092");

        // Core palette (exact names preserved for Menu071..Menu080 callers)
        public static readonly Color Ink = Hex("#1E293B");
        public static readonly Color Muted = Hex("#475569");
        public static readonly Color Lime = Emerald;
        public static readonly Color Gold = Amber;
        public static readonly Color SurfaceColor = GlassSheet;
        public static readonly Color Accent = Head;
        public static readonly Color PanelColor = GlassSheet;
        public static readonly Color WorkCard = GlassSoft;
        public static readonly Color Skyline = Head;

        // Legacy HUD/management aliases mapped to Dengeli Arduvaz high-contrast values
        public static readonly Color Navy = Hex("#1E293B");
        public static readonly Color Paper = GlassSheet;
        public static readonly Color Blue = Head;
        public static readonly Color Mint = Emerald;
        public static readonly Color Slate = Hex("#475569");
        public static readonly Color Seam = Border;

        // Internal interactive surface tones
        public static readonly Color FocusOnDark = Hex("#FDE68A");
        public static readonly Color FocusOnLight = Hex("#B45309");
        private static readonly Color HoverLight = Hex("#EEF3F8");
        private static readonly Color PressedLight = Hex("#C9D4E2");
        private static readonly Color HoverPri = Hex("#416292");
        private static readonly Color PressedPri = Hex("#2C466C");
        private static readonly Color DisabledBg = Hex("#CBD5E199");
        private static readonly Color DisabledEdge = Hex("#9EB0C480");
        private static readonly Color DisabledInk = Hex("#64748B");
        private static readonly Color EdgeStrong = Hex("#7F94AD");
        private static readonly Color CardSelected = Hex("#D3DFEC");

        private static readonly Dictionary<string, Texture2D> FadeCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static Sprite _roundedSprite;

        public static Sprite GetRoundedSprite()
        {
            if (_roundedSprite != null) return _roundedSprite;
            const int size = 32;
            const int r = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[size * size];
            var white = new Color32(255, 255, 255, 255);
            var clear = new Color32(255, 255, 255, 0);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = x < r ? r - x : (x >= size - r ? x - (size - r - 1) : 0);
                    int dy = y < r ? r - y : (y >= size - r ? y - (size - r - 1) : 0);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dx == 0 || dy == 0 || dist <= r)
                        px[y * size + x] = white;
                    else if (dist <= r + 1f)
                        px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt((r + 1f - dist) * 255f));
                    else
                        px[y * size + x] = clear;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            _roundedSprite.hideFlags = HideFlags.HideAndDontSave;
            return _roundedSprite;
        }

        private static void ApplyRounded(Image img)
        {
            if (img == null) return;
            img.sprite = GetRoundedSprite();
            img.type = Image.Type.Sliced;
        }

        /// <summary>Top-left anchored placement helper matching the 1280x720 coordinate system.</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Reparents and places a RectTransform in top-left 1280x720 coordinates.</summary>
        public static void Place(Transform parent, RectTransform rt, float x, float y, float w, float h)
        {
            if (rt == null) return;
            if (parent != null && rt.parent != parent)
                rt.SetParent(parent, false);
            Place(rt, x, y, w, h);
        }

        public static RectTransform Surface(Transform parent, float x, float y, float w, float h, Color? c = null)
        {
            var rt = UiHelpers.CreatePanel("Surface", parent, c ?? SurfaceColor);
            ApplyRounded(rt.GetComponent<Image>());
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = Border;
            outline.effectDistance = new Vector2(1f, -1f);
            Place(rt, x, y, w, h);
            return rt;
        }

        public static RectTransform Island(Transform parent, float x, float y, float w, float h, Color? fill = null)
        {
            var col = fill ?? Paper;
            var rt = UiHelpers.CreatePanel("Island", parent, col);
            if (col.a > 0.05f)
            {
                var outline = rt.gameObject.AddComponent<Outline>();
                outline.effectColor = Hairline;
                outline.effectDistance = new Vector2(1f, -1f);
                var shadow = rt.gameObject.AddComponent<Shadow>();
                shadow.effectColor = Hex("#1E293B2E");
                shadow.effectDistance = new Vector2(0f, -3f);
            }
            Place(rt, x, y, w, h);
            return rt;
        }

        public static void ApplyBoxBorder(GameObject go, Color borderColor, bool bottomLip = false)
        {
            if (go == null) return;
            var outline = go.GetComponent<Outline>();
            if (outline == null) outline = go.AddComponent<Outline>();
            outline.enabled = borderColor.a > 0f;
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1f, bottomLip ? -2f : -1f);
        }

        public static TextMeshProUGUI Label(Transform parent, string t, int px, Color? c = null)
        {
            var tmp = UiHelpers.CreateLabel("Label", parent, t, px);
            tmp.color = c ?? Ink;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreateButton(Transform parent, string t, Action cb, bool hot = false)
        {
            var btn = UiHelpers.CreateButton("Button", parent, t, cb);
            var rt = btn.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 38f);
            var label = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.alignment = TextAlignmentOptions.Left;
            Paint(btn, hot);
            return btn;
        }

        public static void Paint(Button b, bool hot = false)
        {
            if (b == null) return;
            ApplyButtonColors(
                b,
                hot ? Head : GlassSoft,
                hot ? HoverPri : HoverLight,
                hot ? PressedPri : PressedLight,
                DisabledBg,
                hot ? HeadLip : Border,
                hot ? OnPrimary : Ink,
                DisabledInk,
                14,
                true);
        }

        public static void WorkspaceButton(Button b, bool active)
        {
            if (b == null) return;
            ApplyButtonColors(
                b,
                active ? Head : GlassSoft,
                active ? HoverPri : HoverLight,
                active ? PressedPri : PressedLight,
                DisabledBg,
                active ? HeadLip : Border,
                active ? OnPrimary : Ink,
                DisabledInk,
                14,
                true);
        }

        public static Button Nav(Button b, float w, float h, bool active = false, int px = 14)
        {
            if (b == null) return null;
            WorkspaceButton(b, active);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.fontSize = px;
                tmp.alignment = TextAlignmentOptions.Center;
            }
            var rt = b.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, h);
            return b;
        }

        public static RectTransform Icon(Transform parent, string key, float x, float y, int px, bool onLight = true)
        {
            var rt = OfficeIcon.Create(parent, key, px, onLight);
            Place(rt, x, y, px, px);
            return rt;
        }

        public static void Fade(Transform parent, float alpha, float end)
        {
            if (parent == null) return;
            string key = $"{Mathf.RoundToInt(alpha * 1000)}_{Mathf.RoundToInt(end * 1000)}";
            if (!FadeCache.TryGetValue(key, out var tex) || tex == null)
            {
                tex = new Texture2D(64, 1, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = $"Fade_{key}",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                var pixels = new Color[64];
                for (int i = 0; i < 64; i++)
                {
                    float t = i / 63f;
                    float a;
                    if (t < 0.38f)
                        a = Mathf.Lerp(alpha, alpha * 0.95f, t / 0.38f);
                    else if (t < 0.7f)
                        a = Mathf.Lerp(alpha * 0.95f, end + 0.04f, (t - 0.38f) / 0.32f);
                    else
                        a = Mathf.Lerp(end + 0.04f, end, (t - 0.7f) / 0.3f);
                    pixels[i] = new Color(0.847f, 0.878f, 0.918f, Mathf.Clamp01(a));
                }
                tex.SetPixels(pixels);
                tex.Apply(false, false);
                FadeCache[key] = tex;
            }
            var go = new GameObject("Fade", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static Button ActionBtn(Button b, float w, float h, bool selected = false, int px = 14, string mode = "light", string symbol = "", int count = 0)
        {
            if (b == null) return null;
            bool stacked = mode == "dock";
            bool hasIcon = !string.IsNullOrEmpty(symbol);
            bool bright = mode == "primary" || (selected && mode != "card");

            Color baseCol = Color.clear;
            if (mode == "card") baseCol = GlassSoft;
            else if (mode == "soft") baseCol = Hex("#DCE4EE");
            else if (mode == "primary") baseCol = Head;
            if (bright) baseCol = Head;
            else if (selected && mode == "card") baseCol = CardSelected;

            Color hoverCol = bright ? HoverPri : (mode == "card" ? HoverLight : Hex("#1E293B14"));
            Color pressCol = bright ? PressedPri : (mode == "card" ? PressedLight : Hex("#1E293B24"));
            Color edgeCol = mode == "card" ? (selected ? Head : Border) : (mode == "soft" && !bright ? Hairline : (bright ? HeadLip : Color.clear));
            Color inkCol = bright ? OnPrimary : Ink;

            ApplyButtonColors(b, baseCol, hoverCol, pressCol, DisabledBg, edgeCol, inkCol, DisabledInk, px, bright || mode == "card" || mode == "soft");

            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.alignment = (mode == "side" || mode == "card") ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
                var lrt = tmp.rectTransform;
                float padLeft = 6f;
                float padRight = count == 0 ? 6f : 42f;
                bool compactDock = stacked && h < 60f;
                float dockDim = compactDock ? Mathf.Clamp(h - 24f, 18f, 34f) : 34f;
                float padTop = stacked ? (compactDock ? dockDim + 5f : 41f) : 0f;
                if (hasIcon && !stacked && !string.IsNullOrEmpty(tmp.text))
                    padLeft = (mode == "side" || mode == "card") ? 49f : 34f;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(padLeft, 0f);
                lrt.offsetMax = new Vector2(-padRight, -padTop);
            }

            if (hasIcon)
            {
                bool compactDock = stacked && h < 60f;
                int dockDim = compactDock ? Mathf.RoundToInt(Mathf.Clamp(h - 24f, 18f, 34f)) : 34;
                int dim = stacked ? dockDim : (mode == "side" ? 28 : (mode == "card" || (tmp != null && string.IsNullOrEmpty(tmp.text)) ? 24 : 20));
                float ix = stacked || (tmp != null && string.IsNullOrEmpty(tmp.text)) ? Mathf.Floor((w - dim) * 0.5f) : (mode == "side" ? 12f : 8f);
                float iy = stacked ? 4f : Mathf.Floor((h - dim) * 0.5f);
                Icon(b.transform, symbol, ix, iy, dim, !bright);
            }

            if (count > 0)
            {
                var badge = UiHelpers.CreatePanel("Badge", b.transform, WarnBg);
                badge.GetComponent<Image>().raycastTarget = false;
                ApplyBoxBorder(badge.gameObject, WarnEdge, false);
                Place(badge, w - 38f, Mathf.Floor((h - 20f) * 0.5f), 30f, 20f);
                var num = Label(badge, count < 100 ? count.ToString() : "99+", 11, WarnInk);
                num.alignment = TextAlignmentOptions.Center;
                Place(num.rectTransform, 0f, 0f, 30f, 20f);
            }

            b.GetComponent<RectTransform>().sizeDelta = new Vector2(w, h);
            return b;
        }

        public static void Catalog(Button b, float w, string symbol, string title, string price, bool selected = false)
        {
            if (b == null) return;
            var oldTmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (oldTmp != null) oldTmp.text = "";
            ActionBtn(b, w, 49f, selected, 13, "card");
            Icon(b.transform, symbol, 10f, 11f, 27, true);
            var nameLbl = Label(b.transform, title, 13, Ink);
            nameLbl.alignment = TextAlignmentOptions.Left;
            Place(nameLbl.rectTransform, 46f, string.IsNullOrEmpty(price) ? 15f : 5f, w - 52f, 19f);
            var quote = Label(b.transform, price, 12, OkInk);
            quote.name = "Quote";
            quote.alignment = TextAlignmentOptions.Left;
            Place(quote.rectTransform, 46f, 25f, w - 52f, 19f);
        }

        /// <summary>
        /// Flat, borderless tab fill. The Button tint multiplies Image.color, so the fill has to live in the ColorBlock;
        /// assigning Image.color as well would darken it twice and hide the label.
        /// </summary>
        public static void FlatFill(Button b, Color normal, Color hover, Color pressed)
        {
            if (b == null) return;
            var img = b.GetComponent<Image>();
            if (img != null) img.color = Color.white;
            var cb = b.colors;
            cb.normalColor = normal;
            cb.highlightedColor = hover;
            cb.pressedColor = pressed;
            cb.selectedColor = normal;
            b.colors = cb;
            ApplyBoxBorder(b.gameObject, Color.clear, false);
        }

        public static void ApplyButtonColors(
            Button b,
            Color normal,
            Color hover,
            Color pressed,
            Color disabled,
            Color border,
            Color textColor,
            Color disabledTextColor,
            int fontSize,
            bool bottomLip)
        {
            var img = b.GetComponent<Image>();
            if (img != null)
            {
                img.color = Color.white;
                ApplyRounded(img);
            }
            var cb = b.colors;
            cb.normalColor = normal;
            cb.highlightedColor = hover;
            cb.pressedColor = pressed;
            cb.selectedColor = hover;
            cb.disabledColor = disabled;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.targetGraphic = img;

            ApplyBoxBorder(b.gameObject, border, bottomLip);

            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.fontSize = fontSize;
                tmp.color = b.interactable ? textColor : disabledTextColor;
                tmp.raycastTarget = false;
            }
        }
    }
}
