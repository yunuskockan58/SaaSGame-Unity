using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vector2 = UnityEngine.Vector2;

namespace SaaSGame.UI
{
    /// <summary>
    /// Minimalist Spatial OS monoline vector icons in a shared 48x48 coordinate system.
    /// Rasterizes anti-aliased icons into cached Unity Texture2D / Sprite assets with
    /// automatic light/dark surface contrast adaptation.
    /// </summary>
    public class OfficeIcon : MonoBehaviour
    {
        public static readonly Color Ink = Hex("#F1F5F9");
        public static readonly Color White = Hex("#F1F5F9");
        public static readonly Color Sky = Hex("#93C5FD");
        public static readonly Color Blue = Hex("#93C5FD");
        public static readonly Color Sun = Hex("#FCD34D");
        public static readonly Color Orange = Hex("#FDBA74");
        public static readonly Color Coral = Hex("#FDA4AF");
        public static readonly Color Mint = Hex("#86EFAC");
        public static readonly Color Leaf = Hex("#4ADE80");
        public static readonly Color Violet = Hex("#C4B5FD");
        public static readonly Color Ice = Hex("#E1E5EC");

        private static readonly Color DarkInk = Hex("#1F2430");
        private static readonly Color DarkMuted = Hex("#414A5C");
        private static readonly Color DarkSky = Hex("#2F6FD0");
        private static readonly Color DarkMint = Hex("#14532D");
        private static readonly Color DarkSun = Hex("#92400E");
        private static readonly Color DarkCoral = Hex("#881337");
        private static readonly Color DarkViolet = Hex("#4C1D95");

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        public string Kind = "";
        public bool OnLightSurface = true;

        private const int TexSize = 96; // 2x oversampled 48x48 coordinate space
        private const float Scale = TexSize / 48f;

        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static RectTransform Create(Transform parent, string kind, int px, bool onLight = true)
        {
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(OfficeIcon));
            go.transform.SetParent(parent, false);
            var icon = go.GetComponent<OfficeIcon>();
            icon.Kind = kind;
            icon.OnLightSurface = onLight;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.sprite = GetSprite(kind, onLight, px);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(px, px);
            return rt;
        }

        public static Sprite GetSprite(string kind, bool onLight = true, int displayPx = 24)
        {
            int bucket = Mathf.Clamp(Mathf.RoundToInt(displayPx / 8f) * 8, 16, 64);
            string cacheKey = $"{kind}|{(onLight ? 'L' : 'D')}|{bucket}";
            if (Cache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = $"OfficeIcon_{kind}",
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color[TexSize * TexSize];
            var painter = new Painter(pixels, TexSize, TexSize, Scale);

            float k = bucket / 48f;
            float sw = Mathf.Clamp(1.75f / Mathf.Max(k, 0.25f), 1.9f, 4.2f);
            Color fg = onLight ? DarkInk : Ink;
            Color sub = onLight ? DarkMuted : Ice;
            Color fill = onLight ? new Color(0.118f, 0.161f, 0.231f, 0.08f) : new Color(1f, 1f, 1f, 0.14f);
            Color sky = onLight ? DarkSky : Sky;
            Color mint = onLight ? DarkMint : Mint;
            Color sun = onLight ? DarkSun : Sun;
            Color coral = onLight ? DarkCoral : Coral;
            Color violet = onLight ? DarkViolet : Violet;

            DrawIcon(painter, kind, sw, fg, sub, fill, sky, mint, sun, coral, violet);

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            var sprite = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Cache[cacheKey] = sprite;
            return sprite;
        }

        private static void DrawIcon(Painter p, string kind, float sw, Color fg, Color sub, Color fill, Color sky, Color mint, Color sun, Color coral, Color violet)
        {
            switch (kind)
            {
                case "jobs":
                case "studio":
                    p.StrokeRect(7, 15, 34, 25, fg, sw, 5, fill);
                    p.Path(new float[] { 17, 15, 17, 10, 19, 8, 29, 8, 31, 10, 31, 15 }, fg, sw);
                    p.Path(new float[] { 7, 24, 41, 24 }, sub, sw);
                    p.Block(21, 21, 6, 6, sun, 2);
                    break;
                case "hammer":
                case "maintenance":
                    p.Path(new float[] { 9, 39, 25, 23 }, fg, sw * 1.2f);
                    p.OutlinePoly(new float[] { 21, 15, 28, 8, 39, 19, 32, 26 }, sky, sw, fill);
                    p.Path(new float[] { 33, 13, 37, 9 }, sun, sw);
                    p.Dot(9, 39, 1.8f, sub);
                    break;
                case "camera":
                    p.StrokeRect(6, 15, 36, 24, fg, sw, 6, fill);
                    p.Path(new float[] { 16, 15, 19, 9, 29, 9, 32, 15 }, fg, sw);
                    p.Ring(24, 27, 7.5f, sky, sw);
                    p.Dot(24, 27, 2.4f, sky);
                    p.Dot(36, 21, 1.8f, mint);
                    break;
                case "palette":
                    p.OutlinePoly(new float[] { 24, 7, 35, 10, 41, 19, 39, 28, 31, 31, 28, 35, 28, 40, 21, 41, 12, 37, 7, 28, 9, 16, 15, 9 }, fg, sw, fill);
                    p.Dot(17, 19, 2.6f, coral);
                    p.Dot(25, 14, 2.6f, sun);
                    p.Dot(33, 19, 2.6f, sky);
                    p.Dot(16, 29, 2.6f, mint);
                    break;
                case "settings":
                case "tech":
                    p.Ring(24, 24, 11.5f, fg, sw);
                    p.Ring(24, 24, 5.0f, sky, sw);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        p.Line(24 + dir.x * 12.5f, 24 + dir.y * 12.5f, 24 + dir.x * 18.5f, 24 + dir.y * 18.5f, fg, sw * 1.1f);
                    }
                    break;
                case "coffee":
                case "snack":
                    p.StrokeRect(9, 17, 24, 21, fg, sw, 5, fill);
                    p.Arc(33, 27, 6.0f, -Mathf.PI * 0.5f, Mathf.PI * 0.5f, fg, sw);
                    p.Path(new float[] { 8, 40, 36, 40 }, sub, sw);
                    p.Path(new float[] { 16, 13, 17, 9, 15, 6 }, sun, sw);
                    p.Path(new float[] { 24, 13, 25, 9, 23, 6 }, sun, sw);
                    break;
                case "finance":
                case "loans":
                    p.StrokeRect(7, 12, 34, 25, fg, sw, 5, fill);
                    p.Path(new float[] { 7, 20, 41, 20 }, sub, sw);
                    p.StrokeRect(28, 25, 13, 8, mint, sw, 3, fill);
                    p.Dot(33, 29, 1.8f, mint);
                    p.Path(new float[] { 13, 30, 21, 30 }, mint, sw);
                    break;
                case "calendar":
                case "fairs":
                case "annual":
                    p.StrokeRect(8, 12, 32, 29, fg, sw, 5, fill);
                    p.Path(new float[] { 8, 21, 40, 21 }, fg, sw);
                    p.Path(new float[] { 16, 7, 16, 15 }, sky, sw);
                    p.Path(new float[] { 32, 7, 32, 15 }, sky, sw);
                    foreach (int x in new[] { 15, 24, 33 })
                    {
                        p.Dot(x, 27, 1.8f, sub);
                        p.Dot(x, 34, 1.8f, x == 24 ? sun : sub);
                    }
                    break;
                case "bell":
                    p.Arc(24, 22, 11.0f, Mathf.PI, Mathf.PI * 2f, fg, sw);
                    p.Path(new float[] { 13, 22, 13, 30, 9, 35, 39, 35, 35, 30, 35, 22 }, fg, sw);
                    p.Arc(24, 36, 4.0f, 0f, Mathf.PI, sun, sw);
                    p.Dot(24, 9, 2.2f, fg);
                    break;
                case "team":
                case "subscribers":
                case "policies":
                    p.Ring(18, 17, 6.0f, fg, sw);
                    p.Arc(18, 37, 11.0f, Mathf.PI, Mathf.PI * 2f, fg, sw);
                    p.Ring(32, 19, 4.5f, sky, sw);
                    p.Arc(32, 36, 8.0f, Mathf.PI * 1.12f, Mathf.PI * 2f, sky, sw);
                    break;
                case "marketing":
                case "milestones":
                case "charts":
                    p.Path(new float[] { 8, 39, 40, 39 }, sub, sw);
                    p.StrokeRect(10, 27, 6, 12, fg, sw, 2, fill);
                    p.StrokeRect(21, 21, 6, 18, fg, sw, 2, fill);
                    p.StrokeRect(32, 14, 6, 25, mint, sw, 2, fill);
                    p.Path(new float[] { 10, 21, 21, 14, 30, 16, 38, 8 }, mint, sw);
                    p.Path(new float[] { 32, 8, 38, 8, 38, 14 }, mint, sw);
                    break;
                case "main":
                case "office_room":
                    p.Path(new float[] { 6, 23, 24, 9, 42, 23 }, fg, sw);
                    p.Path(new float[] { 11, 20, 11, 39, 37, 39, 37, 20 }, fg, sw);
                    p.StrokeRect(20, 28, 8, 11, sky, sw, 2, fill);
                    break;
                case "campus_technopark":
                case "expansion":
                    p.StrokeRect(7, 18, 17, 22, fg, sw, 3, fill);
                    p.StrokeRect(22, 9, 19, 31, sky, sw, 3, fill);
                    for (int i = 0; i < 3; i++)
                    {
                        p.Path(new float[] { 27, 15 + i * 7, 30, 15 + i * 7 }, sky, sw);
                        p.Path(new float[] { 34, 15 + i * 7, 37, 15 + i * 7 }, sky, sw);
                    }
                    p.Path(new float[] { 12, 24, 18, 24 }, sub, sw);
                    p.Path(new float[] { 12, 31, 18, 31 }, sub, sw);
                    break;
                case "campus_datacenter":
                case "datacenter":
                case "rack":
                case "racks":
                case "vps":
                case "managed":
                case "resilience":
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 9 + i * 11;
                        p.StrokeRect(8, y, 32, 9, i != 1 ? fg : sky, sw, 3, fill);
                        p.Dot(14, y + 4.5f, 1.8f, i == 0 ? mint : (i == 1 ? sky : sun));
                        p.Path(new float[] { 21, y + 4.5f, 34, y + 4.5f }, sub, sw);
                    }
                    break;
                case "station":
                case "pc":
                case "monitor":
                case "desk":
                    if (kind != "desk")
                    {
                        p.StrokeRect(8, 8, 32, 20, fg, sw, 4, fill);
                        p.Path(new float[] { 14, 14, 22, 14 }, sky, sw);
                        p.Path(new float[] { 24, 28, 24, 33 }, fg, sw);
                    }
                    if (kind == "station" || kind == "desk")
                    {
                        float y = kind == "desk" ? 24 : 33;
                        p.Path(new float[] { 6, y, 42, y }, fg, sw * 1.1f);
                        p.Path(new float[] { 10, y, 10, 41 }, sub, sw);
                        p.Path(new float[] { 38, y, 38, 41 }, sub, sw);
                        if (kind == "desk")
                            p.StrokeRect(25, 28, 11, 9, sun, sw, 2, fill);
                    }
                    else
                    {
                        p.Path(new float[] { 16, 35, 32, 35 }, sky, sw * 1.1f);
                    }
                    break;
                case "parts":
                case "shop":
                    p.OutlinePoly(new float[] { 24, 7, 40, 15, 24, 23, 8, 15 }, fg, sw, fill);
                    p.Path(new float[] { 8, 15, 8, 33, 24, 41, 40, 33, 40, 15 }, fg, sw);
                    p.Path(new float[] { 24, 23, 24, 41 }, sub, sw);
                    p.Path(new float[] { 16, 11, 32, 19 }, sky, sw);
                    break;
                case "room":
                    p.OutlinePoly(new float[] { 24, 7, 41, 15, 24, 23, 7, 15 }, sky, sw, fill);
                    p.Path(new float[] { 7, 15, 7, 33, 24, 41, 41, 33, 41, 15 }, fg, sw);
                    p.Path(new float[] { 24, 23, 24, 41 }, sub, sw);
                    p.Path(new float[] { 13, 22, 13, 34, 19, 37, 19, 25 }, sub, sw);
                    break;
                case "ac":
                    p.StrokeRect(6, 11, 36, 17, fg, sw, 4, fill);
                    p.Path(new float[] { 11, 22, 37, 22 }, sub, sw);
                    p.Dot(36, 16, 1.8f, mint);
                    foreach (int x in new[] { 14, 24, 34 })
                        p.Path(new float[] { x, 32, x + 2, 36, x - 1, 40 }, sky, sw);
                    break;
                case "heatmap":
                    p.StrokeRect(12, 8, 8, 20, fg, sw, 4, fill);
                    p.Dot(16, 33, 5.2f, sun);
                    p.Path(new float[] { 16, 15, 16, 31 }, sun, sw);
                    p.Path(new float[] { 26, 18, 31, 14, 31, 22, 26, 18 }, sky, sw);
                    p.Path(new float[] { 34, 13, 39, 18, 34, 23 }, sky, sw);
                    p.Path(new float[] { 28, 29, 34, 25, 39, 29 }, sub, sw);
                    break;
                case "plant":
                    p.Path(new float[] { 14, 29, 34, 29, 31, 41, 17, 41, 14, 29 }, fg, sw);
                    p.Path(new float[] { 24, 29, 24, 14 }, mint, sw);
                    p.OutlinePoly(new float[] { 24, 21, 13, 18, 12, 10, 21, 12 }, mint, sw, fill);
                    p.OutlinePoly(new float[] { 24, 17, 35, 14, 36, 6, 27, 9 }, mint, sw, fill);
                    break;
                case "painting":
                    p.StrokeRect(8, 11, 32, 28, fg, sw, 2, fill);
                    p.Path(new float[] { 12, 34, 20, 24, 26, 30, 31, 25, 36, 34 }, mint, sw);
                    p.Dot(31, 18, 2.6f, sun);
                    break;
                case "rug":
                    p.StrokeRect(8, 14, 32, 20, fg, sw, 2, fill);
                    p.StrokeRect(13, 19, 22, 10, sky, sw, 1, Color.clear);
                    foreach (int ry in new[] { 17, 24, 31 })
                    {
                        p.Path(new float[] { 4, ry, 8, ry }, sub, sw);
                        p.Path(new float[] { 40, ry, 44, ry }, sub, sw);
                    }
                    break;
                case "bookshelf":
                    p.StrokeRect(10, 7, 28, 34, fg, sw, 2, fill);
                    p.Path(new float[] { 10, 24, 38, 24 }, fg, sw);
                    p.Path(new float[] { 16, 12, 16, 23 }, coral, sw);
                    p.Path(new float[] { 21, 12, 21, 23 }, sky, sw);
                    p.Path(new float[] { 26, 14, 30, 23 }, mint, sw);
                    p.Path(new float[] { 32, 29, 32, 40 }, sun, sw);
                    p.Path(new float[] { 27, 29, 27, 40 }, sky, sw);
                    break;
                case "kitchen":
                    p.StrokeRect(8, 22, 32, 19, fg, sw, 2, fill);
                    p.Path(new float[] { 6, 22, 42, 22 }, fg, sw);
                    p.Path(new float[] { 24, 22, 24, 41 }, sub, sw);
                    p.Path(new float[] { 17, 22, 17, 11, 25, 11, 25, 15 }, sky, sw);
                    p.StrokeRect(31, 13, 7, 9, sun, sw, 1, Color.clear);
                    break;
                case "toilet":
                    p.StrokeRect(14, 7, 20, 11, fg, sw, 2, fill);
                    p.OutlinePoly(new float[] { 11, 21, 37, 21, 34, 31, 28, 35, 20, 35, 14, 31 }, fg, sw, fill);
                    p.Path(new float[] { 20, 35, 19, 41, 29, 41, 28, 35 }, fg, sw);
                    p.Path(new float[] { 21, 12, 27, 12 }, sky, sw);
                    break;
                case "floor_lamp":
                case "wall_lamp":
                    p.Path(new float[] { 13, 40, 33, 40 }, fg, sw);
                    p.Path(new float[] { 20, 40, 15, 26, 24, 12, 32, 16 }, fg, sw);
                    p.OutlinePoly(new float[] { 26, 12, 36, 12, 41, 22, 22, 22 }, sun, sw, fill);
                    p.Path(new float[] { 28, 26, 35, 26 }, sun, sw);
                    break;
                case "chair":
                case "sofa":
                    p.StrokeRect(12, 10, 24, 18, fg, sw, 6, fill);
                    p.Path(new float[] { 9, 21, 9, 32, 39, 32, 39, 21 }, fg, sw);
                    p.Path(new float[] { 14, 32, 14, 40 }, sub, sw);
                    p.Path(new float[] { 34, 32, 34, 40 }, sub, sw);
                    p.Path(new float[] { 15, 25, 33, 25 }, mint, sw);
                    break;
                case "meeting":
                    p.StrokeRect(8, 16, 32, 16, fg, sw, 8, fill);
                    p.Path(new float[] { 16, 10, 20, 10 }, sky, sw);
                    p.Path(new float[] { 28, 10, 32, 10 }, sky, sw);
                    p.Path(new float[] { 16, 38, 20, 38 }, sky, sw);
                    p.Path(new float[] { 28, 38, 32, 38 }, sky, sw);
                    p.Dot(24, 24, 2.2f, sun);
                    break;
                case "project_board":
                case "ops_kiosk":
                    p.StrokeRect(7, 9, 34, 24, fg, sw, 4, fill);
                    p.Path(new float[] { 24, 33, 24, 40 }, fg, sw);
                    p.Path(new float[] { 15, 40, 33, 40 }, fg, sw);
                    if (kind == "project_board")
                    {
                        p.StrokeRect(12, 14, 6, 11, sun, sw, 1, Color.clear);
                        p.StrokeRect(21, 14, 6, 14, coral, sw, 1, Color.clear);
                        p.StrokeRect(30, 14, 6, 9, mint, sw, 1, Color.clear);
                    }
                    else
                    {
                        p.Path(new float[] { 11, 23, 17, 23, 21, 15, 25, 27, 29, 19, 37, 19 }, mint, sw);
                    }
                    break;
                case "select":
                    p.OutlinePoly(new float[] { 13, 8, 37, 24, 26, 26, 32, 38, 27, 40, 21, 28, 13, 35 }, fg, sw, fill);
                    break;
                case "rotate":
                    p.Arc(24, 25, 12.5f, -Mathf.PI * 0.45f, Mathf.PI * 1.18f, fg, sw);
                    p.Path(new float[] { 20, 8, 28, 13, 20, 18 }, sky, sw);
                    break;
                case "box_room":
                    p.StrokeRect(9, 9, 30, 30, fg, sw, 2, fill);
                    p.Path(new float[] { 9, 27, 23, 27, 23, 39 }, sky, sw);
                    break;
                case "free_wall":
                    p.StrokeRect(6, 13, 36, 23, fg, sw, 2, fill);
                    p.Path(new float[] { 6, 24, 42, 24 }, fg, sw);
                    p.Path(new float[] { 24, 13, 24, 24 }, sky, sw);
                    p.Path(new float[] { 15, 24, 15, 36 }, sky, sw);
                    p.Path(new float[] { 33, 24, 33, 36 }, sky, sw);
                    break;
                case "walls":
                    p.OutlinePoly(new float[] { 6, 14, 24, 7, 24, 27, 6, 35 }, fg, sw, fill);
                    p.OutlinePoly(new float[] { 24, 7, 42, 14, 42, 35, 24, 27 }, fg, sw, fill);
                    p.Path(new float[] { 6, 41, 24, 33, 42, 41 }, sky, sw);
                    break;
                case "free_door":
                    p.StrokeRect(13, 7, 22, 33, fg, sw, 2, fill);
                    p.Path(new float[] { 7, 40, 41, 40 }, sub, sw);
                    p.Dot(30, 24, 2.4f, sky);
                    break;
                case "free_window":
                    p.StrokeRect(8, 9, 32, 30, fg, sw, 2, fill);
                    p.Path(new float[] { 24, 9, 24, 39 }, sky, sw);
                    p.Path(new float[] { 8, 24, 40, 24 }, sky, sw);
                    break;
                case "floor_paint":
                    p.OutlinePoly(new float[] { 24, 10, 43, 24, 24, 38, 5, 24 }, fg, sw, fill);
                    p.Path(new float[] { 14.5f, 17, 33.5f, 31 }, sky, sw);
                    p.Path(new float[] { 33.5f, 17, 14.5f, 31 }, sky, sw);
                    break;
                case "bulldoze":
                    p.Path(new float[] { 9, 13, 39, 13 }, fg, sw);
                    p.Path(new float[] { 19, 13, 19, 8, 29, 8, 29, 13 }, fg, sw);
                    p.StrokeRect(13, 13, 22, 27, fg, sw, 3, fill);
                    p.Path(new float[] { 20, 20, 20, 33 }, coral, sw);
                    p.Path(new float[] { 28, 20, 28, 33 }, coral, sw);
                    break;
                case "copy_bp":
                    p.StrokeRect(8, 8, 23, 23, sub, sw, 3, Color.clear);
                    p.StrokeRect(17, 17, 23, 23, fg, sw, 3, fill);
                    break;
                case "place_bp":
                    p.StrokeRect(10, 11, 28, 30, fg, sw, 3, fill);
                    p.StrokeRect(18, 7, 12, 8, fg, sw, 2, fill);
                    p.Path(new float[] { 24, 20, 24, 34 }, sky, sw);
                    p.Path(new float[] { 18, 28, 24, 34, 30, 28 }, sky, sw);
                    break;
                case "logo_0": // scissors
                    p.Ring(14, 36, 5, fg, sw);
                    p.Ring(34, 36, 5, fg, sw);
                    p.Line(17, 32, 32, 8, fg, sw);
                    p.Line(31, 32, 16, 8, fg, sw);
                    break;
                case "logo_1": // fork and knife
                    p.Path(new float[] { 12, 8, 12, 18, 16, 22, 20, 18, 20, 8 }, fg, sw);
                    p.Line(16, 8, 16, 41, fg, sw);
                    p.Path(new float[] { 32, 41, 32, 8, 37, 14, 37, 26, 32, 26 }, fg, sw);
                    break;
                case "logo_2": // medical cross
                    p.OutlinePoly(new float[] { 19, 8, 29, 8, 29, 19, 40, 19, 40, 29, 29, 29, 29, 40, 19, 40, 19, 29, 8, 29, 8, 19, 19, 19 }, fg, sw, fill);
                    break;
                case "logo_3": // dumbbell
                    p.StrokeRect(10, 14, 7, 20, fg, sw, 2, fill);
                    p.StrokeRect(31, 14, 7, 20, fg, sw, 2, fill);
                    p.Line(17, 24, 31, 24, fg, sw);
                    p.Line(6, 20, 6, 28, fg, sw);
                    p.Line(42, 20, 42, 28, fg, sw);
                    break;
                case "logo_4": // calendar with a tick
                    p.StrokeRect(8, 11, 32, 29, fg, sw, 5, fill);
                    p.Line(16, 7, 16, 14, fg, sw);
                    p.Line(32, 7, 32, 14, fg, sw);
                    p.Path(new float[] { 17, 27, 22, 32, 32, 21 }, fg, sw);
                    break;
                case "logo_5": // clock
                    p.Ring(24, 24, 16, fg, sw);
                    p.Path(new float[] { 24, 14, 24, 25, 31, 29 }, fg, sw);
                    break;
                case "logo_6": // star
                    p.OutlinePoly(new float[] { 24, 7, 29, 18, 41, 19, 32, 27, 35, 39, 24, 33, 13, 39, 16, 27, 7, 19, 19, 18 }, fg, sw, fill);
                    break;
                case "logo_7": // lightning
                    p.OutlinePoly(new float[] { 27, 6, 12, 27, 23, 27, 20, 42, 36, 20, 25, 20 }, fg, sw, fill);
                    break;
                case "logo_8": // speech bubble
                    p.StrokeRect(7, 9, 34, 24, fg, sw, 7, fill);
                    p.Path(new float[] { 15, 33, 15, 41, 24, 33 }, fg, sw);
                    p.Dot(17, 21, 2, fg);
                    p.Dot(24, 21, 2, fg);
                    p.Dot(31, 21, 2, fg);
                    break;
                case "logo_9": // bell
                    p.Path(new float[] { 10, 34, 14, 29, 14, 20, 18, 13, 24, 11, 30, 13, 34, 20, 34, 29, 38, 34, 10, 34 }, fg, sw);
                    p.Line(24, 7, 24, 11, fg, sw);
                    p.Line(21, 40, 27, 40, fg, sw);
                    break;
                case "logo_10": // leaf
                    p.Path(new float[] { 11, 37, 11, 23, 18, 13, 38, 9, 36, 27, 27, 36, 14, 34 }, fg, sw);
                    p.Line(9, 41, 28, 19, fg, sw);
                    break;
                case "logo_11": // heart
                    p.OutlinePoly(new float[] { 24, 40, 9, 26, 7, 19, 10, 12, 17, 10, 24, 16, 31, 10, 38, 12, 41, 19, 39, 26 }, fg, sw, fill);
                    break;
                case "pause":
                    p.StrokeRect(14, 11, 7, 26, fg, sw, 2, fill);
                    p.StrokeRect(27, 11, 7, 26, fg, sw, 2, fill);
                    break;
            }
        }

        private sealed class Painter
        {
            private readonly Color[] _px;
            private readonly int _w;
            private readonly int _h;
            private readonly float _s;

            public Painter(Color[] px, int w, int h, float scale)
            {
                _px = px;
                _w = w;
                _h = h;
                _s = scale;
            }

            private void Blend(int ix, int iy, Color col, float cov)
            {
                if (ix < 0 || ix >= _w || iy < 0 || iy >= _h || cov <= 0f) return;
                // Flip Y so top-left origin matches the 48x48 design space.
                int py = (_h - 1) - iy;
                int idx = py * _w + ix;
                float sa = Mathf.Clamp01(col.a * cov);
                if (sa <= 0.001f) return;
                Color dst = _px[idx];
                float outA = sa + dst.a * (1f - sa);
                if (outA <= 0.0001f) return;
                _px[idx] = new Color(
                    (col.r * sa + dst.r * dst.a * (1f - sa)) / outA,
                    (col.g * sa + dst.g * dst.a * (1f - sa)) / outA,
                    (col.b * sa + dst.b * dst.a * (1f - sa)) / outA,
                    outA);
            }

            private static float RoundedBoxSdf(float px, float py, float cx, float cy, float hx, float hy, float r)
            {
                float qx = Mathf.Abs(px - cx) - hx + r;
                float qy = Mathf.Abs(py - cy) - hy + r;
                float ox = Mathf.Max(qx, 0f);
                float oy = Mathf.Max(qy, 0f);
                return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
            }

            public void Block(float x, float y, float w, float h, Color col, float r = 4f)
            {
                float sx = x * _s, sy = y * _s, sw = w * _s, sh = h * _s, sr = Mathf.Min(r * _s, Mathf.Min(sw, sh) * 0.5f);
                float cx = sx + sw * 0.5f, cy = sy + sh * 0.5f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(sx - 2)), x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(sx + sw + 2));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(sy - 2)), y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(sy + sh + 2));
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        float d = RoundedBoxSdf(px + 0.5f, py + 0.5f, cx, cy, sw * 0.5f, sh * 0.5f, sr);
                        Blend(px, py, col, Mathf.Clamp01(0.5f - d));
                    }
            }

            public void StrokeRect(float x, float y, float w, float h, Color col, float strokeWidth, float r, Color fill)
            {
                float sx = x * _s, sy = y * _s, sw = w * _s, sh = h * _s, sr = Mathf.Min(r * _s, Mathf.Min(sw, sh) * 0.5f);
                float half = Mathf.Max(0.5f, strokeWidth * _s * 0.5f);
                float cx = sx + sw * 0.5f, cy = sy + sh * 0.5f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(sx - half - 2)), x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(sx + sw + half + 2));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(sy - half - 2)), y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(sy + sh + half + 2));
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        float d = RoundedBoxSdf(px + 0.5f, py + 0.5f, cx, cy, sw * 0.5f, sh * 0.5f, sr);
                        if (fill.a > 0f) Blend(px, py, fill, Mathf.Clamp01(0.5f - d));
                        Blend(px, py, col, Mathf.Clamp01(0.5f - (Mathf.Abs(d) - half)));
                    }
            }

            public void Dot(float x, float y, float r, Color col)
            {
                float cx = x * _s, cy = y * _s, sr = r * _s;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - sr - 2)), x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(cx + sr + 2));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - sr - 2)), y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(cy + sr + 2));
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        float d = Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), new Vector2(cx, cy)) - sr;
                        Blend(px, py, col, Mathf.Clamp01(0.5f - d));
                    }
            }

            public void Ring(float x, float y, float r, Color col, float strokeWidth)
            {
                float cx = x * _s, cy = y * _s, sr = r * _s, half = Mathf.Max(0.5f, strokeWidth * _s * 0.5f);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - sr - half - 2)), x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(cx + sr + half + 2));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - sr - half - 2)), y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(cy + sr + half + 2));
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        float d = Mathf.Abs(Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), new Vector2(cx, cy)) - sr) - half;
                        Blend(px, py, col, Mathf.Clamp01(0.5f - d));
                    }
            }

            public void Arc(float x, float y, float r, float startAngle, float endAngle, Color col, float strokeWidth, int segments = 28)
            {
                float[] pts = new float[(segments + 1) * 2];
                for (int i = 0; i <= segments; i++)
                {
                    float a = Mathf.Lerp(startAngle, endAngle, i / (float)segments);
                    pts[i * 2] = x + Mathf.Cos(a) * r;
                    pts[i * 2 + 1] = y + Mathf.Sin(a) * r;
                }
                Path(pts, col, strokeWidth);
            }

            public void Line(float x0, float y0, float x1, float y1, Color col, float strokeWidth)
            {
                float ax = x0 * _s, ay = y0 * _s, bx = x1 * _s, by = y1 * _s;
                float half = Mathf.Max(0.5f, strokeWidth * _s * 0.5f);
                float dx = bx - ax, dy = by - ay;
                float lenSq = dx * dx + dy * dy;
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, bx) - half - 2));
                int maxX = Mathf.Min(_w - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + half + 2));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, by) - half - 2));
                int maxY = Mathf.Min(_h - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + half + 2));
                for (int py = minY; py <= maxY; py++)
                    for (int px = minX; px <= maxX; px++)
                    {
                        float t = lenSq > 1e-6f ? Mathf.Clamp01(((px + 0.5f - ax) * dx + (py + 0.5f - ay) * dy) / lenSq) : 0f;
                        float qx = ax + t * dx, qy = ay + t * dy;
                        float dist = Mathf.Sqrt((px + 0.5f - qx) * (px + 0.5f - qx) + (py + 0.5f - qy) * (py + 0.5f - qy));
                        Blend(px, py, col, Mathf.Clamp01(0.5f - (dist - half)));
                    }
            }

            public void Path(float[] coords, Color col, float strokeWidth)
            {
                for (int i = 0; i + 3 < coords.Length; i += 2)
                    Line(coords[i], coords[i + 1], coords[i + 2], coords[i + 3], col, strokeWidth);
            }

            public void OutlinePoly(float[] coords, Color col, float strokeWidth, Color fill)
            {
                if (fill.a > 0f && coords.Length >= 6)
                {
                    int n = coords.Length / 2;
                    float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                    for (int i = 0; i < n; i++)
                    {
                        float vx = coords[i * 2] * _s, vy = coords[i * 2 + 1] * _s;
                        if (vx < minX) minX = vx; if (vx > maxX) maxX = vx;
                        if (vy < minY) minY = vy; if (vy > maxY) maxY = vy;
                    }
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(minX)), x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(maxX));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(minY)), y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(maxY));
                    for (int py = y0; py <= y1; py++)
                        for (int px = x0; px <= x1; px++)
                        {
                            float sx = px + 0.5f, sy = py + 0.5f;
                            bool inside = false;
                            for (int i = 0, j = n - 1; i < n; j = i++)
                            {
                                float xi = coords[i * 2] * _s, yi = coords[i * 2 + 1] * _s;
                                float xj = coords[j * 2] * _s, yj = coords[j * 2 + 1] * _s;
                                if (((yi > sy) != (yj > sy)) && (sx < (xj - xi) * (sy - yi) / (yj - yi + 1e-6f) + xi))
                                    inside = !inside;
                            }
                            if (inside) Blend(px, py, fill, 1f);
                        }
                }
                for (int i = 0; i + 1 < coords.Length; i += 2)
                {
                    int next = (i + 2) % coords.Length;
                    Line(coords[i], coords[i + 1], coords[next], coords[next + 1], col, strokeWidth);
                }
            }
        }
    }
}
