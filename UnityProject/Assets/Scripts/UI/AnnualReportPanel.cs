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
    /// Year-End Balance Sheet, Corporate Tax (15%) & Company Anniversary UI
    /// inside Management -> Finance.
    /// </summary>
    public static class AnnualReportPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Scrim = Hex("#1E293B66");
        public static readonly Color CardBg = Hex("#D8E0EAF5");
        public static readonly Color TileBg = MenuStyle071.WorkCard;
        public static readonly Color BadgeBg = Hex("#CBE3D4");
        public static readonly Color Teal = Hex("#83dbc7");
        public static readonly Color Coral = Hex("#ffad99");

        public static readonly Dictionary<string, string[]> IncomeLabels = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["consulting"] = new[] { "Danışmanlık", "Consulting" },
            ["subscriptions"] = new[] { "Abonelikler", "Subscriptions" },
            ["resale"] = new[] { "İkinci el satış", "Resale" },
            ["event_income"] = new[] { "Olay geliri", "Event income" },
            ["managed_db"] = new[] { "Yönetilen DB", "Managed DB" },
            ["portfolio_income"] = new[] { "Ürün abonelikleri", "Product subscriptions" },
            ["vps_income"] = new[] { "VPS / IaaS", "VPS / IaaS" },
            ["loan_disbursement"] = new[] { "Kredi kullanımı", "Loan proceeds" },
            ["prepaid_income"] = new[] { "Peşin sözleşmeler", "Prepaid contracts" },
        };

        public static string SignedCash(int v) => (v < 0 ? "−" : (v > 0 ? "+" : "")) + $"${Math.Abs(v)}";
        public static string SignedInt(int v) => (v < 0 ? "−" : (v > 0 ? "+" : "")) + $"{Math.Abs(v)}";

        public static string IncomeLabel(Menu080 sc, string key)
        {
            if (string.IsNullOrEmpty(key)) return "—";
            return IncomeLabels.TryGetValue(key, out var pair) ? sc.Tx(pair[0], pair[1]) : key;
        }

        private static TextMeshProUGUI Line(
            Menu080 sc,
            Transform p,
            string id,
            string text,
            float x,
            float y,
            float w,
            float h,
            int px,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var lbl = sc.ManagementMenu.BoardLine(sc, p, id, text, x, y, w, h, px, color);
            if (lbl != null) lbl.alignment = align;
            return lbl;
        }

        private static RectTransform Badge(Menu080 sc, Transform p, string id, string text, float x, float y, float w, float h, Color accent)
        {
            var box = MenuStyle071.Surface(p, x, y, w, h, BadgeBg);
            box.name = id + "Box";
            MenuStyle071.ApplyBoxBorder(box.gameObject, accent, false);
            Line(sc, box, id, text, 8, 3, w - 16, h - 6, 14, accent, TextAlignmentOptions.Center);
            return box;
        }

        private static void RenderReportBody(Menu080 sc, Transform card, Dictionary<string, object> report, string prefix, float topY, float width, int currentDue)
        {
            float innerW = width - 40f;
            float tileGap = 12f;
            float tileW = Mathf.Floor((innerW - tileGap * 3f) / 4f);
            int net = report.GetInt("net_profit", 0);
            int tax = report.GetInt("tax", 0);
            int paid = report.GetInt("tax_paid", 0);
            int dueAdded = report.GetInt("tax_due_added", 0);

            var tiles = new (string Id, string Label, string Value, Color Col)[]
            {
                ("Income", sc.Tx("Toplam Gelir", "Total Income"), $"${report.GetInt("income", 0)}", Teal),
                ("Cost", sc.Tx("Toplam Gider", "Total Expenses"), $"${report.GetInt("cost", 0)}", MenuStyle071.Gold),
                ("Net", sc.Tx("Net Kâr", "Net Profit"), SignedCash(net), net >= 0 ? MenuStyle071.Lime : Coral),
                ("Tax", sc.Tx("Vergi (%15)", "Tax (15%)"), $"${tax}", tax > 0 ? Coral : Teal),
            };
            for (int i = 0; i < tiles.Length; i++)
            {
                var t = tiles[i];
                float txPos = 20f + i * (tileW + tileGap);
                var tile = MenuStyle071.Surface(card, txPos, topY, tileW, 78f, TileBg);
                tile.name = $"{prefix}Tile_{t.Id}";
                Line(sc, tile, $"{prefix}Label_{t.Id}", t.Label, 12, 8, tileW - 24, 22, 13, MenuStyle071.Muted);
                Line(sc, tile, $"{prefix}Value_{t.Id}", t.Value, 12, 33, tileW - 24, 34, 22, t.Col);
            }

            var taxBox = MenuStyle071.Surface(card, 20f, topY + 92f, innerW, 48f, TileBg);
            taxBox.name = $"{prefix}TaxRow";
            string taxMsg;
            Color taxColor = Teal;
            if (tax == 0)
            {
                taxMsg = sc.Tx("Zarar veya sıfır kâr — Kurumlar vergisi uygulanmadı ($0).", "Loss or break-even — No corporate tax charged ($0).");
            }
            else if (dueAdded > 0)
            {
                taxMsg = string.Format(sc.Tx("Ödenen vergi: ${0}   ·   Vergi borcuna eklenen: ${1}", "Tax paid: ${0}   ·   Added to tax due: ${1}"), paid, dueAdded);
                taxColor = Coral;
            }
            else
            {
                taxMsg = string.Format(sc.Tx("Kurumlar vergisi ödendi: ${0}   ·   Kalan bu yıl borcu: $0", "Corporate tax paid: ${0}   ·   Unpaid from this year: $0"), paid);
                taxColor = MenuStyle071.Lime;
            }
            Line(sc, taxBox, $"{prefix}TaxDetail", taxMsg, 14, 11, innerW - 28, 26, 15, taxColor);

            float kpiW = Mathf.Floor((innerW - tileGap * 2f) / 3f);
            float ky = topY + 154f;

            var k1 = MenuStyle071.Surface(card, 20f, ky, kpiW, 72f, TileBg);
            Line(sc, k1, $"{prefix}CashTitle", sc.Tx("Kasa Değişimi", "Cash Change"), 12, 7, kpiW - 24, 20, 13, MenuStyle071.Muted);
            Line(sc, k1, $"{prefix}CashRange", $"${report.GetInt("start_cash", 0)} → ${report.GetInt("end_cash", 0)}", 12, 31, kpiW - 24, 30, 18, MenuStyle071.Ink);

            var k2 = MenuStyle071.Surface(card, 20f + kpiW + tileGap, ky, kpiW, 72f, TileBg);
            int tdelta = report.GetInt("trust_delta", 0);
            Line(sc, k2, $"{prefix}TrustTitle", sc.Tx("Güven Değişimi", "Trust Change"), 12, 7, kpiW - 24, 20, 13, MenuStyle071.Muted);
            Line(sc, k2, $"{prefix}TrustRange", $"{report.GetInt("start_trust", 0)} → {report.GetInt("end_trust", 0)}  ({SignedInt(tdelta)})", 12, 31, kpiW - 24, 30, 18, tdelta >= 0 ? MenuStyle071.Lime : Coral);

            var k3 = MenuStyle071.Surface(card, 20f + (kpiW + tileGap) * 2f, ky, kpiW, 72f, TileBg);
            Line(sc, k3, $"{prefix}BestTitle", sc.Tx("En İyi Gelir Kalemi", "Top Revenue Source"), 12, 7, kpiW - 24, 20, 13, MenuStyle071.Muted);
            string bestKey = report.GetString("best_income_key", "");
            string bestTxt = string.IsNullOrEmpty(bestKey) ? "—" : $"{IncomeLabel(sc, bestKey)} · ${report.GetInt("best_income_amount", 0)}";
            Line(sc, k3, $"{prefix}BestValue", bestTxt, 12, 31, kpiW - 24, 30, 16, Teal);

            string footTxt = currentDue > 0
                ? string.Format(sc.Tx("Toplam güncel vergi borcu: ${0} · Sonraki tahsilat ve kapanışlarda ödenir.", "Total current tax due: ${0} · Collected on future receipts and closes."), currentDue)
                : sc.Tx("Şirketin vergi borcu yok. Mali kayıtlar kaydedildi.", "Your company has no unpaid tax balance. Records saved.");
            Line(sc, card, $"{prefix}FooterNote", footTxt, 20, ky + 84f, innerW, 24, 14, currentDue > 0 ? Coral : MenuStyle071.Muted);
        }

        public static void DrawHistory(Menu080 sc, Transform main, OfficeManagement mgmt)
        {
            if (sc == null || main == null || mgmt == null) return;
            var hist = AnnualReport.History(sc.Sim.State);
            var prog = AnnualReport.CurrentProgress(sc.Sim.State);
            int currentDue = prog.GetInt("tax_due", 0);

            Line(sc, main, "AnnualHistoryTitle", sc.Tx("Yıllık Bilançolar ve Vergi", "Annual Reports & Tax"), 28, 16, 650, 42, 28, MenuStyle071.Ink);

            var strip = MenuStyle071.Surface(main, 28, 68, 885, 58, TileBg);
            strip.name = "AnnualCurrentYearStrip";
            string ytdTxt = string.Format(
                sc.Tx("{0} (Devam ediyor)   ·   Gelir: ${1}   ·   Gider: ${2}   ·   Net: {3}",
                      "{0} (In progress)   ·   Income: ${1}   ·   Expenses: ${2}   ·   Net: {3}"),
                prog.GetInt("year", 2027),
                prog.GetInt("income", 0),
                prog.GetInt("cost", 0),
                SignedCash(prog.GetInt("net_profit", 0)));
            Line(sc, strip, "AnnualYTDText", ytdTxt, 16, 8, 640, 24, 15, Teal);
            string dueTxt = string.Format(sc.Tx("Vergi borcu: ${0}", "Tax due: ${0}"), currentDue);
            Line(sc, strip, "AnnualYTDDue", dueTxt, 666, 8, 203, 24, 15, currentDue > 0 ? Coral : MenuStyle071.Lime, TextAlignmentOptions.Right);
            Line(sc, strip, "AnnualYTDRule", sc.Tx("Kurumlar vergisi (%15) yalnızca yıl geçişinde pozitif net kâr üzerinden uygulanır.", "Corporate tax (15%) applies at year-end on positive net profit only."), 16, 33, 853, 20, 13, MenuStyle071.Muted);

            if (hist.Count == 0)
            {
                var empty = MenuStyle071.Surface(main, 28, 146, 885, 220, TileBg);
                empty.name = "AnnualHistoryEmpty";
                Line(sc, empty, "AnnualEmptyTitle", sc.Tx("Henüz kapanmış bir mali yıl yok", "No closed fiscal years yet"), 24, 72, 837, 36, 22, MenuStyle071.Ink, TextAlignmentOptions.Center);
                Line(sc, empty, "AnnualEmptyDesc", sc.Tx("İlk yıl dönümü bilançonuz 2027 → 2028 geçişinde burada görünür.", "Your first annual balance sheet will appear here at the 2027 → 2028 rollover."), 24, 114, 837, 28, 15, MenuStyle071.Muted, TextAlignmentOptions.Center);
                return;
            }

            int selectedYear = mgmt.AnnualReportYear;
            var chosen = AnnualReport.FindReport(sc.Sim.State, selectedYear);
            if (chosen == null || chosen.Count == 0)
            {
                chosen = hist[hist.Count - 1] as Dictionary<string, object> ?? new Dictionary<string, object>();
                selectedYear = chosen.GetInt("year", 2027);
                mgmt.AnnualReportYear = selectedYear;
            }

            int startIdx = Mathf.Max(0, hist.Count - 6);
            int shownCount = hist.Count - startIdx;
            for (int i = 0; i < shownCount; i++)
            {
                var row = hist[startIdx + i] as Dictionary<string, object> ?? new Dictionary<string, object>();
                int yr = row.GetInt("year", 2027);
                int capYear = yr;
                var yb = sc.Btn($"AnnualYearTab_{yr}", yr.ToString(), () => mgmt.SelectAnnualReportYear(sc, capYear), 28 + i * 118, 138, 110, 38, yr == selectedYear, main);
                var tmp = yb.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) { tmp.alignment = TextAlignmentOptions.Center; tmp.fontSize = 15; }
            }

            float panelW = 885f;
            var panel = MenuStyle071.Surface(main, 28, 188, panelW, 364, CardBg);
            panel.name = "AnnualHistoryCard";
            MenuStyle071.ApplyBoxBorder(panel.gameObject, Teal, false);
            Badge(sc, panel, "AnnualHistBadge", string.Format(sc.Tx("{0}. Yıl Tamamlandı", "Year {0} Complete"), chosen.GetInt("anniversary", 1)), 20, 16, 224, 28, MenuStyle071.Lime);
            Line(sc, panel, "AnnualHistHeading", string.Format(sc.Tx("Yıl Sonu Bilançosu · {0}", "Year-End Report · {0}"), selectedYear), 256, 13, panelW - 276, 34, 22, MenuStyle071.Ink);
            RenderReportBody(sc, panel, chosen, "AH", 62, panelW, currentDue);
        }
    }
}
