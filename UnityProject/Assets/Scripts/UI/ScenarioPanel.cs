using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Starting scenario goals card, HUD widget, and completion/timeout result modal.
    /// </summary>
    public static class ScenarioPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#2F6FD0");
        public static readonly Color PanelBg = Hex("#FAFBFCF7");

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int px, Color c)
            => sc.ManagementMenu.BoardLine(sc, p, id, t, x, y, w, h, px, c);

        private static string NameOf(string id) => DisplayText.L(StartingScenarios.Entry(id).GetString("name", id));

        private static string TimeText(Menu080 sc, Dictionary<string, object> d)
        {
            var res = d.GetDict("result");
            if (res.Count > 0)
                return DisplayText.L(res.GetString("status", "") == "win" ? "Başarıyla tamamlandı" : "Süre doldu");
            if (d.GetString("id", "") == "turnaround")
                return string.Format(sc.Tx("Kalan iş günü · {0}", "Workdays left · {0}"), d.GetInt("left", 0));
            return string.Format(sc.Tx("Kalan gün · {0}", "Days left · {0}"), d.GetInt("left", 0));
        }

        private static List<(string Label, string Value, bool Met)> BuildRows(Menu080 sc, string id, Dictionary<string, object> m)
        {
            var rows = new List<(string, string, bool)>();
            int subs = m.GetInt("subscribers", 0);
            int products = m.GetInt("products", 0);
            int feature = m.GetInt("feature", 0);
            int staff = m.GetInt("staff", 0);
            int trust = m.GetInt("trust", 0);
            int debt = m.GetInt("debt", 0);
            int cash = m.GetInt("cash", 0);

            if (id == "turnaround")
            {
                rows.Add((sc.Tx("Aktif aboneler", "Active subscribers"), $"{subs} / 3", subs >= 3));
            }
            else
            {
                bool scale = products >= 2 || (feature >= 6 && subs >= 5);
                string version = feature >= 6 ? "v2.0" : (feature >= 3 ? "v1.5" : (products > 0 ? "v1.0" : "—"));
                rows.Add((sc.Tx("Ürün veya v2.0 + abone", "Products or v2.0 + subscribers"), $"{products}/2   ·   {version} + {subs}/5", scale));
                rows.Add((sc.Tx("Aktif çalışanlar", "Active staff"), $"{staff} / 3", staff >= 3));
            }
            rows.Add((sc.Tx("Güven", "Trust"), $"{trust} / 80", trust >= 80));
            rows.Add((sc.Tx("Toplam borç", "Total debt"), $"${debt} / $0", debt == 0));
            rows.Add((sc.Tx("Pozitif kasa", "Positive cash"), $"${cash}", cash > 0));
            return rows;
        }

        private static void DrawMetrics(Menu080 sc, Transform p, string id, Dictionary<string, object> m, string tag, float y)
        {
            var rows = BuildRows(sc, id, m);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var tile = MenuStyle071.Surface(p, 18, y + i * 49, 479, 42, row.Met ? Hex("#CBE3D4") : Hex("#E9ECF2"));
                Color ink = row.Met ? Hex("#14532D") : Hex("#78350F");
                Line(sc, tile, $"{tag}Goal{i}", (row.Met ? "√  " : "○  ") + row.Label, 12, 5, 263, 31, 16, MenuStyle071.Ink);
                var val = Line(sc, tile, $"{tag}Value{i}", row.Value, 277, 5, 188, 31, 17, ink);
                if (val != null) val.alignment = TextAlignmentOptions.Right;
            }
        }

        public static bool Goals(Menu080 sc, Transform page, int selected)
        {
            if (sc == null || sc.Sim.Scenario.Count == 0) return false;
            var d = StartingScenarios.Snapshot(sc.Sim.State);
            var back = sc.Btn("ScenarioGoals", DisplayText.L("Senaryo hedefleri"), () => sc.ManagementMenu.PreviewMilestone(sc, 0), 638, 24, 276, 46, selected == 0, page);
            var backTmp = back.GetComponentInChildren<TextMeshProUGUI>();
            if (backTmp != null) backTmp.alignment = TextAlignmentOptions.Center;
            if (selected != 0) return false;

            string id = d.GetString("id", "garage");
            var metrics = d.GetDict("metrics");
            var card = MenuStyle071.Surface(page, 400, 105, 515, 446, PanelBg);
            Line(sc, card, "ScenarioTitle", NameOf(id), 18, 10, 479, 38, 25, MenuStyle071.Ink);
            Line(sc, card, "ScenarioRemaining", TimeText(sc, d), 18, 49, 479, 30, 17, Sea);
            DrawMetrics(sc, card, id, metrics, "Scenario", 92);

            string tip = id == "turnaround"
                ? DisplayText.L("Destek kuyruğu boşsa iş günü kapanışında +3 güven.")
                : sc.Tx("İki ürün aç veya v2.0 ve beş aboneye ulaş.", "Launch two products or reach v2.0 with five subscribers.");
            if (d.GetDict("result").Count > 0)
                tip = sc.Tx("Sonuç kaydedildi. Değerler canlı oyunu gösterir.", "Result recorded. Values show current progress.");
            Line(sc, card, "ScenarioTip", tip, 19, 351, 475, 31, 16, MenuStyle071.Muted);

            string route = "finance";
            string title = sc.Tx("Finansı incele", "Review finances");
            if (id == "turnaround" && sc.Sim.Queue > 0)
            {
                route = "crew";
                title = sc.Tx("Destek önceliklerini ayarla", "Review support priorities");
            }
            else if (id == "accelerator" && sc.Sim.Phase == 0 && FounderGuide.Snapshot(sc.Sim.State).GetString("id", "") == "station")
            {
                route = "shop";
                title = sc.Tx("İlk iş istasyonunu incele", "Browse your first workstation");
            }
            else if (id == "accelerator" && sc.Sim.Phase < 8)
            {
                route = "jobs";
                title = sc.Tx("Müşteri işlerini incele", "Review client work");
            }
            else if (id == "accelerator" && metrics.GetInt("staff", 0) < 3)
            {
                route = "team";
                title = sc.Tx("Personel adaylarını incele", "Review hiring candidates");
            }
            else if (id == "accelerator")
            {
                route = "studio";
                title = sc.Tx("Ürün geliştirmeyi incele", "Review product development");
            }
            else if (id == "turnaround")
            {
                route = "subscribers";
                title = sc.Tx("Abone durumunu incele", "Review subscriber health");
            }

            string capRoute = route;
            var action = sc.Btn("ScenarioRoute", title + "   ›", () => OpenNext(sc, capRoute), 19, 386, 475, 43, false, card);
            var actTmp = action.GetComponentInChildren<TextMeshProUGUI>();
            if (actTmp != null) actTmp.alignment = TextAlignmentOptions.Center;
            return true;
        }

        private static void OpenNext(Menu080 sc, string route)
        {
            if (route == "crew")
            {
                sc.ManagementMenu.Category = 2;
                sc.ManagementMenu.OpenRoute(sc, "team");
            }
            else if (route == "team" || route == "shop" || route == "jobs")
            {
                sc.ManagementMenu.OpenMilestoneRoute(sc, route);
            }
            else
            {
                sc.ManagementMenu.OpenRoute(sc, route);
            }
        }

        public static void Hud(Menu080 sc, float y)
        {
            if (sc == null || sc.Paper == null) return;
            var d = StartingScenarios.Snapshot(sc.Sim.State);
            var m = d.GetDict("metrics");
            string id = d.GetString("id", "garage");

            var b = sc.Btn("ScenarioHUD", "", () => sc.ManagementMenu.OpenMilestones(sc), 23, Mathf.RoundToInt(y), 310, 145);
            MenuStyle071.ApplyButtonColors(b, PanelBg, PanelBg, PanelBg, PanelBg, Sea, MenuStyle071.Ink, MenuStyle071.Muted, 14, false);
            var brt = b.GetComponent<RectTransform>();

            Line(sc, brt, "ScenarioHUDTitle", NameOf(id), 12, 4, 286, 28, 18, MenuStyle071.Lime);
            Line(sc, brt, "ScenarioHUDTime", TimeText(sc, d), 12, 32, 286, 24, 15, Sea);

            int subs = m.GetInt("subscribers", 0);
            string scale = string.Format(sc.Tx("Abone {0}/3", "Subscribers {0}/3"), subs);
            if (id == "accelerator")
            {
                int feat = m.GetInt("feature", 0), prods = m.GetInt("products", 0);
                string version = feat >= 6 ? "v2.0" : (feat >= 3 ? "v1.5" : (prods > 0 ? "v1.0" : "—"));
                scale = string.Format(sc.Tx("Ürün {0}/2 veya {1} · {2}/5 abone", "Products {0}/2 or {1} · {2}/5 subs"), prods, version, subs);
            }
            else
            {
                scale += string.Format(sc.Tx("  ·  Destek {0}", "  ·  Tickets {0}"), sc.Sim.Queue);
            }
            Line(sc, brt, "ScenarioHUDScale", scale, 12, 58, 286, 24, 15, MenuStyle071.Ink);

            string team = string.Format(sc.Tx("Güven {0}/80", "Trust {0}/80"), m.GetInt("trust", 0));
            if (id == "accelerator")
                team += string.Format(sc.Tx("   ·   Ekip {0}/3", "   ·   Staff {0}/3"), m.GetInt("staff", 0));
            Line(sc, brt, "ScenarioHUDTrust", team, 12, 84, 286, 24, 15, MenuStyle071.Ink);
            Line(sc, brt, "ScenarioHUDFunds", string.Format(sc.Tx("Borç ${0}   ·   Kasa ${1}", "Debt ${0}   ·   Cash ${1}"), m.GetInt("debt", 0), m.GetInt("cash", 0)), 12, 110, 286, 25, 15, MenuStyle071.Ink);
        }

        public static void Result(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            var d = StartingScenarios.Snapshot(sc.Sim.State);
            var r = d.GetDict("result");
            string id = d.GetString("id", "garage");

            var overlay = UiHelpers.CreatePanel("ScenarioResult", sc.Paper, Hex("#1F243066"));
            overlay.GetComponent<Image>().raycastTarget = true;
            MenuStyle071.Place(overlay, 0, 0, 1280, 720);

            var card = MenuStyle071.Surface(overlay, 382, 94, 515, 532, PanelBg);
            Line(sc, card, "ScenarioOutcomeTitle", DisplayText.L("Senaryo sonucu") + "   /   " + NameOf(id), 19, 14, 478, 29, 17, Sea);
            bool success = r.GetString("status", "") == "win";
            Line(sc, card, "ScenarioStatus", success ? sc.Tx("Başarılı", "Success") : DisplayText.L("Süre doldu"), 19, 49, 478, 53, 34, success ? MenuStyle071.Lime : MenuStyle071.Gold);
            Line(sc, card, "ScenarioDate", string.Format(sc.Tx("Gün {0} · Sonuç anındaki değerler", "Day {0} · Final figures"), r.GetInt("day", 1)), 19, 107, 475, 27, 16, MenuStyle071.Muted);
            DrawMetrics(sc, card, id, r.GetDict("metrics"), "Outcome", 153);
            Line(sc, card, "ScenarioFreeHint", sc.Tx("Şirketin ve tüm ilerlemen korunur.", "Your company and progress will carry over."), 19, 406, 475, 32, 16, MenuStyle071.Ink);

            var resume = sc.Btn("ScenarioContinue", DisplayText.L("Serbest oyuna devam et"), () => sc.ContinueScenario(), 18, 458, 479, 52, true, card);
            var tmp = resume.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.alignment = TextAlignmentOptions.Center;
            resume.Select();
        }
    }
}
