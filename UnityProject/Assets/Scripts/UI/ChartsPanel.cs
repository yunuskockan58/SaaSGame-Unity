using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;

namespace SaaSGame.UI
{
    /// <summary>
    /// Procedural Unity Texture2D / RawImage growth charts panel (zero external libraries).
    /// Displays Cash, Daily Net Profit, Active Subscribers, and Company Trust across
    /// 15d / 30d / all windows with graceful 0- and 1-day empty/partial states.
    /// </summary>
    public static class ChartsPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color PlotBg = Hex("#CDD7E3");
        public static readonly Color PlotBorder = Hex("#ffffff24");
        public static readonly Color GridColor = Hex("#ffffff14");
        public static readonly Color ZeroColor = Hex("#eff5ec88");
        public static readonly Color Teal = Hex("#83dbc7");
        public static readonly Color Sky = Hex("#7cc4fa");
        public static readonly Color Coral = Hex("#ffad99");

        private sealed class MetricSpec
        {
            public string Key;
            public string Tr;
            public string En;
            public Color Accent;
            public string Kind;
            public bool Signed;
            public bool FixedBounds;
        }

        private static readonly MetricSpec[] Metrics =
        {
            new MetricSpec { Key = "cash", Tr = "Kasa ($)", En = "Cash ($)", Accent = MenuStyle071.Lime, Kind = "money", Signed = false, FixedBounds = false },
            new MetricSpec { Key = "net", Tr = "Günlük Net Kâr ($)", En = "Daily Net Profit ($)", Accent = Teal, Kind = "money", Signed = true, FixedBounds = false },
            new MetricSpec { Key = "subscribers", Tr = "Aktif Aboneler", En = "Active Subscribers", Accent = Sky, Kind = "int", Signed = false, FixedBounds = false },
            new MetricSpec { Key = "trust", Tr = "Şirket Güveni (0–100)", En = "Company Trust (0–100)", Accent = MenuStyle071.Gold, Kind = "int", Signed = false, FixedBounds = true },
        };

        private static string Fmt(int v, string kind, bool signed)
        {
            if (kind == "money")
            {
                if (signed) return (v < 0 ? "−" : (v > 0 ? "+" : "")) + $"${Math.Abs(v)}";
                return $"${v}";
            }
            if (signed && v > 0) return $"+{v}";
            if (signed && v < 0) return $"−{Math.Abs(v)}";
            return v.ToString();
        }

        private static Texture2D RenderPlotTexture(int width, int height, List<float> values, Color accent, Color negativeColor, bool showZero, bool useFixed, float fixedMin, float fixedMax)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "TrendPlotTex",
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color[width * height];
            for (int i = 0; i < px.Length; i++) px[i] = PlotBg;

            void Blend(int ix, int iy, Color col, float cov = 1f)
            {
                if (ix < 0 || ix >= width || iy < 0 || iy >= height || cov <= 0f) return;
                int py = (height - 1) - iy;
                int idx = py * width + ix;
                float sa = Mathf.Clamp01(col.a * cov);
                Color dst = px[idx];
                px[idx] = new Color(
                    Mathf.Lerp(dst.r, col.r, sa),
                    Mathf.Lerp(dst.g, col.g, sa),
                    Mathf.Lerp(dst.b, col.b, sa),
                    Mathf.Max(dst.a, sa));
            }

            void DrawLine(float x0, float y0, float x1, float y1, Color col, float thickness)
            {
                float half = thickness * 0.5f;
                float dx = x1 - x0, dy = y1 - y0;
                float lenSq = dx * dx + dy * dy;
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - half - 1));
                int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + half + 1));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - half - 1));
                int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + half + 1));
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        float t = lenSq > 1e-6f ? Mathf.Clamp01(((x + 0.5f - x0) * dx + (y + 0.5f - y0) * dy) / lenSq) : 0f;
                        float qx = x0 + t * dx, qy = y0 + t * dy;
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(qx, qy));
                        Blend(x, y, col, Mathf.Clamp01(0.5f - (d - half)));
                    }
            }

            void DrawCircle(float cx, float cy, float r, Color col)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1));
                int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(cx + r + 1));
                int minY = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1));
                int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(cy + r + 1));
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - r;
                        Blend(x, y, col, Mathf.Clamp01(0.5f - d));
                    }
            }

            void FillSpan(float x0, float y0, float x1, float y1, float baseY, Color col)
            {
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1)));
                int ix1 = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(x0, x1)));
                float spanX = x1 - x0;
                for (int x = ix0; x <= ix1; x++)
                {
                    float t = Mathf.Abs(spanX) > 1e-5f ? Mathf.Clamp01((x + 0.5f - x0) / spanX) : 0f;
                    float py = Mathf.Lerp(y0, y1, t);
                    int ya = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(py, baseY)));
                    int yb = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(py, baseY)));
                    for (int y = ya; y <= yb; y++)
                        Blend(x, y, col, 1f);
                }
            }

            // Border
            for (int x = 0; x < width; x++) { Blend(x, 0, PlotBorder); Blend(x, height - 1, PlotBorder); }
            for (int y = 0; y < height; y++) { Blend(0, y, PlotBorder); Blend(width - 1, y, PlotBorder); }

            float padX = 10f, padTop = 12f, padBottom = 12f;
            float innerW = width - padX * 2f;
            float innerH = height - padTop - padBottom;

            // Horizontal gridlines (25%, 50%, 75%)
            foreach (float step in new[] { 0.25f, 0.5f, 0.75f })
            {
                float gy = padTop + innerH * step;
                DrawLine(padX, gy, width - padX, gy, GridColor, 1f);
            }

            if (values != null && values.Count >= 2)
            {
                float lo = useFixed ? fixedMin : values[0];
                float hi = useFixed ? fixedMax : values[0];
                if (!useFixed)
                {
                    for (int i = 0; i < values.Count; i++)
                    {
                        float fv = values[i];
                        if (fv < lo) lo = fv;
                        if (fv > hi) hi = fv;
                    }
                    if (showZero)
                    {
                        lo = Mathf.Min(lo, 0f);
                        hi = Mathf.Max(hi, 0f);
                    }
                    if (Mathf.Approximately(lo, hi))
                    {
                        lo -= 1f;
                        hi += 1f;
                    }
                    else
                    {
                        float margin = (hi - lo) * 0.12f;
                        if (!showZero || lo < 0f) lo -= margin;
                        hi += margin;
                    }
                }
                float span = Mathf.Max(1e-6f, hi - lo);
                float zeroY = padTop + innerH * (1f - Mathf.Clamp01((0f - lo) / span));

                if (showZero && lo <= 0f && hi >= 0f)
                {
                    float dx = padX;
                    while (dx < width - padX)
                    {
                        float segEnd = Mathf.Min(dx + 6f, width - padX);
                        DrawLine(dx, zeroY, segEnd, zeroY, ZeroColor, 1.25f);
                        dx += 10f;
                    }
                }

                int count = values.Count;
                var pts = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)Mathf.Max(1, count - 1);
                    float x = padX + t * innerW;
                    float norm = Mathf.Clamp01((values[i] - lo) / span);
                    float y = padTop + innerH * (1f - norm);
                    pts[i] = new Vector2(x, y);
                }

                float baseY = showZero ? zeroY : (padTop + innerH);
                var fillPos = new Color(accent.r, accent.g, accent.b, 0.19f);
                var fillNeg = new Color(negativeColor.r, negativeColor.g, negativeColor.b, 0.21f);

                for (int i = 0; i < count - 1; i++)
                {
                    Vector2 p0 = pts[i], p1 = pts[i + 1];
                    float v0 = values[i], v1 = values[i + 1];
                    if (showZero && ((v0 >= 0f && v1 < 0f) || (v0 < 0f && v1 >= 0f)))
                    {
                        float tCross = Mathf.Abs(v0) / Mathf.Max(1e-6f, Mathf.Abs(v0) + Mathf.Abs(v1));
                        var mid = new Vector2(Mathf.Lerp(p0.x, p1.x, tCross), zeroY);
                        FillSpan(p0.x, p0.y, mid.x, mid.y, zeroY, v0 >= 0f ? fillPos : fillNeg);
                        FillSpan(mid.x, mid.y, p1.x, p1.y, zeroY, v1 >= 0f ? fillPos : fillNeg);
                        DrawLine(p0.x, p0.y, mid.x, mid.y, v0 >= 0f ? accent : negativeColor, 2.4f);
                        DrawLine(mid.x, mid.y, p1.x, p1.y, v1 >= 0f ? accent : negativeColor, 2.4f);
                    }
                    else
                    {
                        bool isNeg = showZero && (v0 < 0f || v1 < 0f);
                        FillSpan(p0.x, p0.y, p1.x, p1.y, baseY, isNeg ? fillNeg : fillPos);
                        DrawLine(p0.x, p0.y, p1.x, p1.y, isNeg ? negativeColor : accent, 2.4f);
                    }
                }

                if (count <= 35)
                {
                    float radius = count <= 20 ? 2.8f : 1.9f;
                    for (int i = 0; i < count - 1; i++)
                    {
                        Color dc = (showZero && values[i] < 0f) ? negativeColor : accent;
                        DrawCircle(pts[i].x, pts[i].y, radius, dc);
                    }
                }

                Vector2 lastP = pts[count - 1];
                Color lastC = (showZero && values[count - 1] < 0f) ? negativeColor : accent;
                DrawCircle(lastP.x, lastP.y, 5.2f, Hex("#E5EBF2"));
                DrawCircle(lastP.x, lastP.y, 3.8f, lastC);
            }

            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        public static void Draw(Menu080 sc, Transform main, OfficeManagement mgmt)
        {
            if (sc == null || main == null || mgmt == null) return;
            string activeRange = mgmt.ChartsRange ?? "all";
            if (!GrowthHistory.Ranges.Contains(activeRange)) activeRange = "all";
            var data = GrowthHistory.Summary(sc.Sim.State, activeRange);

            var titleLbl = sc.Put(sc.Tx("Büyüme Grafikleri", "Growth Charts"), 28, 16, 355, 42, 28, MenuStyle071.Ink, main);
            titleLbl.name = "ChartsTitle";

            var ranges = new (string Id, string Label)[]
            {
                ("15d", sc.Tx("15 Gün", "15 Days")),
                ("30d", sc.Tx("30 Gün", "30 Days")),
                ("all", sc.Tx("Tümü", "All")),
            };
            for (int i = 0; i < ranges.Length; i++)
            {
                string rid = ranges[i].Id;
                var rb = sc.Btn($"ChartsRange_{rid}", ranges[i].Label, () => mgmt.SetChartsRange(sc, rid), 398 + i * 110, 18, 102, 40, rid == activeRange, main);
                var tmp = rb.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) { tmp.alignment = TextAlignmentOptions.Center; tmp.fontSize = 14; }
            }

            int total = data.GetInt("total_days", 0);
            int shown = data.GetInt("shown_days", 0);
            var points = data.GetList("points");
            string metaText;
            if (total == 0)
            {
                metaText = string.Format(sc.Tx("Kayıtlı: 0 gün  ·  En fazla {0} gün tutulur", "Recorded: 0 days  ·  Max {0} days kept"), GrowthHistory.MaxPoints);
            }
            else
            {
                int firstDay = (points[0] as Dictionary<string, object>)?.GetInt("day", 1) ?? 1;
                int lastDay = (points[Mathf.Max(0, shown - 1)] as Dictionary<string, object>)?.GetInt("day", firstDay) ?? firstDay;
                metaText = string.Format(
                    sc.Tx("Kayıtlı: {0} gün  ·  Gösterilen: {1} gün (Gün {2} – Gün {3})  ·  En fazla {4} gün tutulur",
                          "Recorded: {0} days  ·  Showing: {1} days (Day {2} – Day {3})  ·  Max {4} days kept"),
                    total, shown, firstDay, lastDay, GrowthHistory.MaxPoints);
            }
            sc.ManagementMenu.BoardLine(sc, main, "ChartsMeta", metaText, 28, 63, 885, 22, 14, Teal);

            for (int idx = 0; idx < Metrics.Length; idx++)
            {
                var m = Metrics[idx];
                var stats = data.GetDict(m.Key);
                int col = idx % 2;
                int row = idx / 2;
                float x = 28f + col * 449f;
                float y = 94f + row * 239f;

                var card = MenuStyle071.Surface(main, x, y, 436, 227, Card);
                card.name = $"ChartCard_{m.Key}";

                int count = stats.GetInt("count", 0);
                Color accent = m.Accent;
                if (m.Signed && count > 0 && stats.GetInt("last", 0) < 0)
                    accent = Coral;

                sc.ManagementMenu.BoardLine(sc, card, $"ChartTitle_{m.Key}", sc.Tx(m.Tr, m.En), 14, 7, 210, 24, 15, m.Accent);

                string lastStr = count == 0 ? "—" : Fmt(stats.GetInt("last", 0), m.Kind, m.Signed);
                var lastLbl = sc.ManagementMenu.BoardLine(sc, card, $"ChartLast_{m.Key}", lastStr, 228, 6, 194, 25, 17, accent);
                if (lastLbl != null) lastLbl.alignment = TextAlignmentOptions.Right;

                string statsStr;
                if (count == 0)
                {
                    statsStr = sc.Tx("Henüz veri noktası yok", "No data points yet");
                }
                else
                {
                    string mnS = Fmt(stats.GetInt("min", 0), m.Kind, m.Signed);
                    string mxS = Fmt(stats.GetInt("max", 0), m.Kind, m.Signed);
                    string dlS = Fmt(stats.GetInt("delta", 0), m.Kind, true);
                    statsStr = string.Format(sc.Tx("Min {0}  ·  Maks {1}  ·  Δ {2}", "Min {0}  ·  Max {1}  ·  Δ {2}"), mnS, mxS, dlS);
                }
                sc.ManagementMenu.BoardLine(sc, card, $"ChartStats_{m.Key}", statsStr, 14, 31, 408, 20, 12, MenuStyle071.Muted);

                var rawValues = stats.GetList("values");
                var floatVals = new List<float>(rawValues.Count);
                for (int i = 0; i < rawValues.Count; i++)
                    floatVals.Add(Convert.ToSingle(rawValues[i]));

                var plotGo = new GameObject($"ChartPlot_{m.Key}", typeof(RectTransform), typeof(RawImage));
                plotGo.transform.SetParent(card, false);
                var plotRt = plotGo.GetComponent<RectTransform>();
                var plotImg = plotGo.GetComponent<RawImage>();
                plotImg.raycastTarget = false;
                plotImg.texture = RenderPlotTexture(408, 144, floatVals, m.Accent, Coral, m.Key == "net", m.FixedBounds, 0f, 100f);
                MenuStyle071.Place(plotRt, 14, 55, 408, 144);

                if (count < 2)
                {
                    string emptyMsg = sc.Tx("Henüz yeterli günlük veri yok", "Not enough daily data yet");
                    if (count == 1) emptyMsg += sc.Tx(" (1 gün kayıtlı)", " (1 day recorded)");
                    var elbl = sc.ManagementMenu.BoardLine(sc, plotRt, $"ChartEmpty_{m.Key}", emptyMsg, 12, 58, 384, 28, 14, MenuStyle071.Muted);
                    if (elbl != null) elbl.alignment = TextAlignmentOptions.Center;
                }
                else if (m.Key == "net" && stats.GetInt("min", 0) <= 0 && stats.GetInt("max", 0) >= 0)
                {
                    float lo = Mathf.Min(stats.GetInt("min", 0), 0f);
                    float hi = Mathf.Max(stats.GetInt("max", 0), 0f);
                    if (Mathf.Approximately(lo, hi)) { lo -= 1f; hi += 1f; }
                    else { float pad = (hi - lo) * 0.12f; if (lo < 0f) lo -= pad; hi += pad; }
                    float zy = 12f + (144f - 24f) * (1f - Mathf.Clamp01((0f - lo) / Mathf.Max(1e-6f, hi - lo)));
                    bool above = floatVals[0] < 0f;
                    float zyLbl = Mathf.Clamp(above ? zy - 16f : zy + 2f, 2f, 126f);
                    var zPanel = UiHelpers.CreatePanel($"ChartZeroHint_{m.Key}", plotRt, Hex("#E0E7F0EB"));
                    zPanel.GetComponent<Image>().raycastTarget = false;
                    MenuStyle071.Place(zPanel, 6, zyLbl, 26, 15);
                    var zlbl = sc.Put("$0", 0, 0, 26, 15, 11, Hex("#eff5ecdd"), zPanel);
                    zlbl.alignment = TextAlignmentOptions.Center;
                }

                string startTxt = "", midTxt = "", endTxt = "";
                if (count > 0)
                {
                    var days = stats.GetList("days");
                    startTxt = string.Format(sc.Tx("Gün {0}", "Day {0}"), Convert.ToInt32(days[0]));
                    if (count > 1)
                    {
                        endTxt = string.Format(sc.Tx("Gün {0}", "Day {0}"), Convert.ToInt32(days[days.Count - 1]));
                        midTxt = string.Format(sc.Tx("{0} nokta", "{0} pts"), count);
                    }
                    else
                    {
                        midTxt = sc.Tx("1 nokta", "1 pt");
                    }
                }
                sc.ManagementMenu.BoardLine(sc, card, $"ChartDayStart_{m.Key}", startTxt, 14, 202, 130, 18, 12, MenuStyle071.Muted);
                var midLbl = sc.ManagementMenu.BoardLine(sc, card, $"ChartCount_{m.Key}", midTxt, 150, 202, 136, 18, 12, MenuStyle071.Muted);
                if (midLbl != null) midLbl.alignment = TextAlignmentOptions.Center;
                var endLbl = sc.ManagementMenu.BoardLine(sc, card, $"ChartDayEnd_{m.Key}", endTxt, 292, 202, 130, 18, 12, MenuStyle071.Muted);
                if (endLbl != null) endLbl.alignment = TextAlignmentOptions.Right;
            }
        }
    }
}
