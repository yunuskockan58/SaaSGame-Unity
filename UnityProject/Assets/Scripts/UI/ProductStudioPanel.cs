using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Preparing a release: talk to customers, spread ten points, pick three features, then choose the release day.
    /// The expected score is never shown; the player only sees whether the plan follows what customers said.
    /// </summary>
    public static class ProductStudioPanel
    {
        private static Color Hex(string h) => MenuStyle071.Hex(h);

        private static readonly Color Good = Hex("#1B6E62");
        private static readonly Color Danger = Hex("#A8322D");

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int sz, Color c, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var lbl = sc.ManagementMenu.BoardLine(sc, p, id, t, x, y, w, h, sz, c);
            lbl.alignment = align;
            lbl.raycastTarget = false;
            return lbl;
        }

        private static Button Btn(Menu080 sc, Transform p, string id, string t, Action cb, float x, float y, float w, float h = 36f, bool hot = false)
        {
            var b = sc.Btn(id, t, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), hot, p);
            return MenuStyle071.Nav(b, w, h, hot, 14);
        }

        // ---------------------------------------------------------------- words

        private static string AxisName(Menu080 sc, int axis) => axis switch
        {
            0 => sc.Tx("Kolaylık", "Ease of use"),
            1 => sc.Tx("Hız", "Speed"),
            2 => sc.Tx("Güvenlik", "Security"),
            _ => sc.Tx("Verimlilik", "Efficiency"),
        };

        private static string TopQuote(Menu080 sc, int axis) => axis switch
        {
            0 => sc.Tx("“İlk günden herkes kullanabilsin.”", "“Everyone should manage it from day one.”"),
            1 => sc.Tx("“Beklemeye hiç vaktimiz yok.”", "“We have no time to wait.”"),
            2 => sc.Tx("“Verimiz sızarsa biteriz.”", "“A data leak would finish us.”"),
            _ => sc.Tx("“Her işi daha az emekle yapmalıyız.”", "“We must do more with less work.”"),
        };

        private static string FeatureName(Menu080 sc, string id)
        {
            var f = ProductStudio.FeatureDef(id);
            return sc.Tx(f.GetString("name_tr", id), f.GetString("name_en", id));
        }

        private static string ReasonText(Menu080 sc, string reason) => reason switch
        {
            "weights_sum" => sc.Tx("Önce 10 puanın hepsini dağıt.", "Spend all 10 points first."),
            "features_limit" => sc.Tx("En fazla 3 özellik seçebilirsin.", "You can pick at most 3 features."),
            "inactive_product" => sc.Tx("Bu ürün henüz yayında değil.", "This product is not live yet."),
            "qa_busy" => sc.Tx("Bir yayın günü belirledin; önce o çıksın.", "A release is already planned; let it go live first."),
            "weekend" => sc.Tx("Hafta sonu yayın yapılmaz.", "No releases on weekends."),
            "phase" => sc.Tx("Bunu iş günü içinde yapabilirsin.", "You can do this during a workday."),
            "cash" => sc.Tx("Kasadaki para yetmiyor.", "Not enough cash."),
            "time" => sc.Tx("Bugün yeterli saatin kalmadı. Yarın devam et.", "Not enough hours left today. Continue tomorrow."),
            _ => sc.Tx("İşlem tamamlanamadı.", "Action could not be completed."),
        };

        internal static Color ScoreColor(int score) => score >= 80 ? MenuStyle071.Lime : score >= 55 ? MenuStyle071.Gold : Danger;

        // ---------------------------------------------------------------- the plan being prepared

        public static Dictionary<string, object> EnsureDraft(Menu080 sc)
        {
            var mm = sc.ManagementMenu;
            if (mm.StudioDraft == null || mm.StudioDraft.Count == 0)
            {
                var draft = ProductStudio.Snapshot(sc.Sim.State).GetDict("draft").Duplicate(true);
                // Plans saved before the ten points used percentages and any number of features.
                if (ProductStudio.Axes.Any(a => draft.GetDict("weights").GetInt(a, 0) % 10 != 0)) draft["weights"] = ProductStudio.StartWeights();
                draft["features"] = draft.GetList("features").Take(CustomerTaste.FeatureLimit).ToList();
                mm.StudioDraft = draft;
            }
            return mm.StudioDraft;
        }

        private static void SelectProduct(Menu080 sc, string pid)
        {
            var d = EnsureDraft(sc);
            d["product"] = pid;
            d["weights"] = ProductStudio.StartWeights();
            d["features"] = new List<object>();
            sc.ManagementMenu.StudioNote = "";
            sc.Refresh();
        }

        /// <summary>Opens the page on the given product; a plan already started for it is kept.</summary>
        public static void OpenFor(Menu080 sc, string pid)
        {
            if (EnsureDraft(sc).GetString("product", "booking") != pid) SelectProduct(sc, pid);
            sc.ManagementMenu.OpenRoute(sc, "studio");
        }

        private static void Move(Menu080 sc, string axis, int step)
        {
            var w = EnsureDraft(sc).GetDict("weights");
            var next = w.GetInt(axis, 0) + step * 10;
            if (next < 0 || ProductStudio.WeightsSum(w) + step * 10 > 100) return;
            w[axis] = next;
            sc.ManagementMenu.StudioNote = "";
            sc.Refresh();
        }

        private static void ToggleFeature(Menu080 sc, string id)
        {
            var d = EnsureDraft(sc);
            var chosen = d.GetList("features");
            var full = chosen.Count >= CustomerTaste.FeatureLimit;
            sc.ManagementMenu.StudioNote = "";
            if (chosen.RemoveAll(x => x?.ToString() == id) == 0)
            {
                if (full) sc.ManagementMenu.StudioNote = ReasonText(sc, "features_limit");
                else chosen.Add(id);
            }
            d["features"] = ProductStudio.NormalizeFeatures(chosen).Cast<object>().ToList();
            sc.Refresh();
        }

        private static void Interview(Menu080 sc, string pid)
        {
            var res = ProductStudio.Interview(sc.Sim.State, pid);
            sc.ManagementMenu.StudioNote = res.GetBool("ok", false) ? "" : ReasonText(sc, res.GetString("reason", ""));
            sc.Refresh();
        }

        private static void Decide(Menu080 sc, int days)
        {
            var d = EnsureDraft(sc);
            var res = ProductStudio.Launch(sc.Sim.State, days == 0 ? "ship_now" : "polish", d.GetString("product", "booking"), d.GetDict("weights"), d.GetList("features"), days == 0 ? -1 : days);
            sc.ManagementMenu.StudioNote = res.GetBool("ok", false) ? "" : ReasonText(sc, res.GetString("reason", ""));
            if (res.GetBool("ok", false) && days == 0) sc.News.Show(sc);
            else sc.Refresh();
        }

        private static string DayName(Menu080 sc, int civil)
        {
            var names = DisplayText.Locale == "en" ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" } : new[] { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };
            return names[((civil - 1) % 7 + 7) % 7];
        }

        private static string ReasonName(Menu080 sc, string reason) => reason switch
        {
            "trust" => sc.Tx("güven", "trust"),
            "ads" => sc.Tx("reklam", "ads"),
            "fair" => sc.Tx("fuar", "fair"),
            _ => sc.Tx("merak", "curiosity"),
        };

        // ---------------------------------------------------------------- drawing

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var state = sc.Sim.State;
            var snap = ProductStudio.Snapshot(state);
            var d = EnsureDraft(sc);
            var pid = d.GetString("product", "booking");
            var live = snap.GetDict("live_products").GetBool(pid, false);
            var qa = snap.GetDict("qa_pending");

            var p = new GameObject("ProductStudioPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            p.SetParent(parent, false);
            MenuStyle071.Place(p, 0, 0, 941, 576);
            Line(sc, p, "StudioTitle", sc.Tx("Yeni sürüm hazırla", "Prepare a new version"), 24, 10, 560, 38, 26, MenuStyle071.Ink);
            Line(sc, p, "StudioHours", string.Format(sc.Tx("Bugün kalan saatin: {0}", "Your hours left today: {0}"), sc.Sim.Time), 600, 14, 317, 30, 15, MenuStyle071.Muted, TextAlignmentOptions.Right);

            for (var i = 0; i < ProductStudio.Products.Count; i++)
            {
                var key = ProductStudio.Products[i];
                var caption = ProductPortfolioPanel.NameOf(sc, key) + (snap.GetDict("live_products").GetBool(key, false) ? "" : " · " + sc.Tx("Kilitli", "Locked"));
                Btn(sc, p, "StudioProd_" + key, caption, () => SelectProduct(sc, key), 24 + i * 225, 55, 217, 36, key == pid);
            }

            Talks(sc, p, pid, d, live && qa.Count == 0);
            Points(sc, p, d.GetDict("weights"));
            Features(sc, p, d.GetList("features"));
            Decision(sc, p, pid, d, snap, live, qa);
            Report(sc, p, pid, snap.GetList("history").OfType<Dictionary<string, object>>().Where(h => h.GetString("product", "") == pid).ToList());
        }

        private static void Talks(Menu080 sc, Transform p, string pid, Dictionary<string, object> d, bool open)
        {
            var card = MenuStyle071.Surface(p, 24, 99, 438, 176, MenuStyle071.WorkCard);
            card.name = "StudioTalksCard";
            Line(sc, card, "StudioTalksTitle", sc.Tx("Müşteri ne istiyor?", "What do customers want?"), 14, 8, 240, 28, 16, MenuStyle071.Ink);
            var known = CustomerTaste.Clues(sc.Sim.State, pid);
            var market = CustomerTaste.Market(sc.Sim.State, pid);
            var talk = ProductStudio.InterviewHours(sc.Sim.State, pid);
            if (known < CustomerTaste.ClueCount)
                Btn(sc, card, "StudioInterview", talk == 0 ? sc.Tx("Arayan müşteriyi dinle", "Take a customer's call") : sc.Tx("Müşteriyle görüş · 1 saat", "Talk to a customer · 1 h"), () => Interview(sc, pid), 232, 7, 192, 32, true).interactable = open && sc.Sim.Time >= talk;
            else Line(sc, card, "StudioTalksDone", sc.Tx("Herkesle görüştün", "You talked to everyone"), 232, 8, 192, 28, 14, MenuStyle071.Muted, TextAlignmentOptions.Right);

            var points = CustomerTaste.Points(pid, market);
            var wanted = CustomerTaste.Wanted(pid, market);
            var chosen = d.GetList("features").Select(f => f.ToString()).ToList();
            for (var i = 0; i < CustomerTaste.ClueCount; i++)
            {
                var row = MenuStyle071.Surface(card, 10, 44 + i * 43, 418, 39, MenuStyle071.WorkInset);
                row.name = "StudioClue_" + i;
                if (i >= known)
                {
                    Line(sc, row, "StudioClueHidden_" + i, sc.Tx("?   Görüşünce öğreneceksin", "?   A talk will tell you"), 12, 6, 390, 27, 14, MenuStyle071.Muted);
                    continue;
                }
                var (quote, clue) = i switch
                {
                    0 => (TopQuote(sc, CustomerTaste.Top(points)), string.Format(sc.Tx("En önemlisi {0}: en az {1} puan", "{0} matters most: at least {1} points"), AxisName(sc, CustomerTaste.Top(points)), points[CustomerTaste.Top(points)])),
                    1 => (sc.Tx("“Bu ikisi olursa hemen alırız.”", "“With these two we would buy at once.”"), FeatureName(sc, wanted[1]) + " + " + FeatureName(sc, wanted[2])),
                    _ => (sc.Tx("“Ona pek bakmıyoruz açıkçası.”", "“Frankly, we hardly look at that.”"), string.Format(sc.Tx("{0} için {1} puan yeter", "{1} point(s) are enough for {0}"), AxisName(sc, CustomerTaste.Low(points)), points[CustomerTaste.Low(points)])),
                };
                var follows = CustomerTaste.Follows(pid, market, i, d.GetDict("weights"), chosen);
                Line(sc, row, "StudioQuote_" + i, quote, 12, 1, 300, 18, 12, MenuStyle071.Muted);
                Line(sc, row, "StudioClueText_" + i, clue, 12, 18, 310, 20, 14, MenuStyle071.Ink);
                Line(sc, row, "StudioClueState_" + i, follows ? sc.Tx("√ Planında", "√ In your plan") : sc.Tx("Planında yok", "Not planned"), 318, 8, 90, 23, 13, follows ? Good : MenuStyle071.Gold, TextAlignmentOptions.Right);
            }
        }

        private static void Points(Menu080 sc, Transform p, Dictionary<string, object> weights)
        {
            var card = MenuStyle071.Surface(p, 24, 283, 438, 168, MenuStyle071.WorkCard);
            card.name = "StudioPointsCard";
            var left = 10 - ProductStudio.WeightsSum(weights) / 10;
            Line(sc, card, "StudioPointsTitle", sc.Tx("10 puanı dağıt", "Spread 10 points"), 14, 7, 230, 26, 16, MenuStyle071.Ink);
            Line(sc, card, "StudioPointsLeft", left == 0 ? sc.Tx("Hepsi dağıtıldı", "All spent") : string.Format(sc.Tx("Kalan puan: {0}", "Points left: {0}"), left), 250, 7, 174, 26, 15, left == 0 ? Good : MenuStyle071.Gold, TextAlignmentOptions.Right);
            for (var i = 0; i < ProductStudio.Axes.Count; i++)
            {
                var axis = ProductStudio.Axes[i];
                var given = weights.GetInt(axis, 0) / 10;
                var y = 38 + i * 31;
                Line(sc, card, "StudioAxis_" + axis, AxisName(sc, i), 14, y, 110, 28, 15, MenuStyle071.Ink);
                Btn(sc, card, "StudioLess_" + axis, "−", () => Move(sc, axis, -1), 128, y, 36, 28).interactable = given > 0;
                for (var dot = 0; dot < 10; dot++)
                {
                    var mark = UiHelpers.CreatePanel("Dot", card, dot < given ? MenuStyle071.Accent : Hex("#DDE2EA"));
                    MenuStyle071.ApplyRounded(mark.GetComponent<Image>());
                    mark.GetComponent<Image>().raycastTarget = false;
                    MenuStyle071.Place(mark, 174 + dot * 17, y + 8, 13, 13);
                }
                Btn(sc, card, "StudioMore_" + axis, "+", () => Move(sc, axis, 1), 350, y, 36, 28).interactable = left > 0;
                Line(sc, card, "StudioGiven_" + axis, given.ToString(), 390, y, 34, 28, 17, MenuStyle071.Ink, TextAlignmentOptions.Right);
            }
        }

        private static void Features(Menu080 sc, Transform p, List<object> chosen)
        {
            var card = MenuStyle071.Surface(p, 474, 99, 443, 236, MenuStyle071.WorkCard);
            card.name = "StudioFeaturesCard";
            Line(sc, card, "StudioFeaturesTitle", sc.Tx("En fazla 3 özellik seç", "Pick up to 3 features"), 14, 8, 290, 26, 16, MenuStyle071.Ink);
            Line(sc, card, "StudioFeaturesCount", $"{chosen.Count} / {CustomerTaste.FeatureLimit}", 330, 8, 99, 26, 16, MenuStyle071.Muted, TextAlignmentOptions.Right);
            var all = ProductStudio.Catalog().GetList("features").OfType<Dictionary<string, object>>().ToList();
            for (var i = 0; i < all.Count; i++)
            {
                var f = all[i];
                var id = f.GetString("id", "");
                var on = chosen.Any(x => x?.ToString() == id);
                var tile = UiHelpers.CreateButton("StudioFeat_" + id, card, "", () => ToggleFeature(sc, id));
                MenuStyle071.Place(tile.GetComponent<RectTransform>(), 12 + i % 2 * 212, 40 + i / 2 * 64, 206, 58);
                MenuStyle071.ApplyButtonColors(tile, on ? Hex("#DCE8FA") : Color.white, Hex("#EEF3FB"), Hex("#DCE8FA"), Hex("#F1F3F7"), on ? MenuStyle071.Accent : MenuStyle071.Border, MenuStyle071.Ink, MenuStyle071.Muted, 14, false);
                Line(sc, tile.transform, "StudioFeatName_" + id, (on ? "√ " : "") + FeatureName(sc, id), 12, 6, 186, 24, 15, MenuStyle071.Ink);
                Line(sc, tile.transform, "StudioFeatCost_" + id, string.Format(sc.Tx("${0}  ·  {1} saat  ·  {2} hata riski", "${0}  ·  {1} h  ·  {2} bug risk"), f.GetInt("dev_cost", 0), f.GetInt("dev_hours", 0), f.GetInt("bug_risk", 0)), 12, 31, 188, 20, 13, MenuStyle071.Muted);
            }
        }

        private static void Decision(Menu080 sc, Transform p, string pid, Dictionary<string, object> d, Dictionary<string, object> snap, bool live, Dictionary<string, object> qa)
        {
            var s = sc.Sim.State;
            var today = sc.Sim.Office.GetInt("day", sc.Sim.Day);
            var interest = ReleasePlan.Interest(s);
            var daily = interest.Sum(i => i.people);
            var why = string.Join(", ", interest.Select(i => $"{ReasonName(sc, i.reason)} {i.people}"));
            var card = MenuStyle071.Surface(p, 474, 343, 443, 215, MenuStyle071.WorkCard);
            card.name = "StudioDecisionCard";
            if (qa.Count > 0)
            {
                var left = qa.GetInt("days_left", 0);
                Line(sc, card, "StudioDecisionTitle", sc.Tx("Yayın günü belli", "The release is planned"), 14, 8, 415, 26, 16, MenuStyle071.Ink);
                var bar = MenuStyle071.Surface(card, 14, 42, 415, 92, Hex("#DCE8FA"));
                bar.name = "StudioPlanned";
                Line(sc, bar, "StudioPlannedDay", $"{ProductPortfolioPanel.NameOf(sc, qa.GetString("product", ""))}  ·  {DayName(sc, today + left)}, {OfficeClock.DateText(today + left, DisplayText.Locale == "en")}", 14, 8, 387, 28, 17, MenuStyle071.Ink);
                Line(sc, bar, "StudioPlannedBugs", string.Format(sc.Tx("Kalan gün: {0}  ·  Ekip hataları ayıklıyor: {1} → {2}", "Days left: {0}  ·  Bugs being fixed: {1} → {2}"), left, qa.GetInt("bugs_initial", 0), qa.GetInt("bugs_remaining", 0)), 14, 36, 387, 24, 14, MenuStyle071.Muted);
                Line(sc, bar, "StudioPlannedLine", string.Format(sc.Tx("Bekleme listesi: {0} kişi, günde +{1}", "Waiting list: {0}, +{1} a day"), ReleasePlan.Waiting(s, qa.GetString("product", "")), daily), 14, 60, 387, 24, 14, MenuStyle071.Muted);
                Line(sc, card, "StudioPlannedWhy", string.Format(sc.Tx("Günlük ilgi: {0}", "Daily interest: {0}"), why), 14, 142, 415, 24, 14, MenuStyle071.Muted);
                Line(sc, card, "StudioPlannedRoom", string.Format(sc.Tx("Sunucuda boş yer: {0}. Yer yoksa gelenler sırada bekler.", "Free server room: {0}. Without room they stay in line."), ReleasePlan.Room(s, qa.GetString("product", ""))), 14, 168, 415, 24, 14, MenuStyle071.Gold);
                return;
            }

            Line(sc, card, "StudioDecisionTitle", sc.Tx("Ne zaman yayınlayacaksın?", "When will you release it?"), 14, 8, 270, 26, 16, MenuStyle071.Ink);
            Line(sc, card, "StudioWaiting", string.Format(sc.Tx("Bekleyen: {0} kişi", "Waiting: {0}"), ReleasePlan.Waiting(s, pid)), 284, 8, 145, 26, 14, MenuStyle071.Muted, TextAlignmentOptions.Right);
            var days = ReleasePlan.Open(s, d.GetInt("days", 0)) ? d.GetInt("days", 0) : 0;
            for (var i = 0; i <= ReleasePlan.MaxDays; i++)
            {
                var pick = i;
                var name = i == 0 ? sc.Tx("Bugün", "Today") : i == 1 && ReleasePlan.Open(s, 1) ? sc.Tx("Yarın", "Tomorrow") : DayName(sc, today + i);
                Btn(sc, card, "StudioDay_" + i, name, () => { EnsureDraft(sc)["days"] = pick; sc.ManagementMenu.StudioNote = ""; sc.Refresh(); }, 14 + i * 84, 38, 79, 36, i == days).interactable = ReleasePlan.Open(s, i);
            }

            var plan = ProductStudio.Estimate(pid, d.GetDict("weights"), d.GetList("features"), days == 0 ? "ship_now" : "polish", ProductStudio.CloudMods(s), CustomerTaste.Market(s, pid), days == 0 ? -1 : days);
            var ready = plan.Count > 0;
            var note = sc.ManagementMenu.StudioNote ?? "";
            var color = MenuStyle071.Gold;
            if (note == "" && !live) note = sc.Tx("Bu ürünü önce Aboneler sayfasından aç.", "Open this product on the Subscribers page first.");
            else if (note == "" && !ready) note = ReasonText(sc, "weights_sum");
            else if (note == "" && sc.Sim.Time < plan.GetInt("hours", 0)) note = ReasonText(sc, "time");
            else if (note == "" && sc.Sim.Cash < plan.GetInt("cost", 0)) note = ReasonText(sc, "cash");
            else if (note == "")
            {
                color = MenuStyle071.Muted;
                var q = snap.GetDict("quality").GetDict(pid);
                note = days > 0 && sc.Sim.DailyWages() > 0 ? string.Format(sc.Tx("Ekibin günlük maaşı ${0}; beklerken de ödenir.", "Daily wages of ${0} go on while you wait."), sc.Sim.DailyWages())
                    : q.GetBool("has_release", false) ? string.Format(sc.Tx("Yayındaki sürüm: {0}/100  ·  gelire etkisi %{1:+0;-0;0}", "Live version: {0}/100  ·  income effect {1:+0;-0;0}%"), q.GetInt("effective_score", 0), (q.GetDouble("revenue_mult", 1.0) - 1.0) * 100.0)
                    : sc.Tx("Puanını yayından sonra müşteriler verecek.", "Customers will give the score after release.");
            }
            if (ready)
            {
                Line(sc, card, "StudioDayBugs", days == 0
                    ? string.Format(sc.Tx("{0} hata müşteriye gider. Aceleye gelen sürüm puan kaybeder.", "{0} bugs reach customers. A rushed version loses points."), plan.GetInt("bugs_remaining", 0))
                    : string.Format(sc.Tx("{0} hatadan {1} kalır  ·  Bekleme listesine +{2} kişi", "{1} of {0} bugs stay  ·  +{2} on the waiting list"), plan.GetInt("bugs_initial", 0), plan.GetInt("bugs_remaining", 0), daily * days), 14, 82, 415, 24, 14, MenuStyle071.Ink);
                Line(sc, card, "StudioDayWhy", string.Format(sc.Tx("Beklersen listeye günde +{0}: {1}", "Waiting adds +{0} a day: {1}"), daily, why), 14, 106, 415, 24, 14, MenuStyle071.Muted);
            }
            Line(sc, card, "StudioNote", note, 14, 131, 415, 26, 14, color);
            var go = Btn(sc, card, "StudioRelease", !ready ? "—" : string.Format(days == 0 ? sc.Tx("Bugün yayınla  ·  ${0}  ·  {1} saat", "Release today  ·  ${0}  ·  {1} h") : sc.Tx("Yayın gününü ayarla  ·  ${0}  ·  {1} saat", "Plan the release  ·  ${0}  ·  {1} h"),
                plan.GetInt("cost", 0), plan.GetInt("hours", 0)), () => Decide(sc, days), 14, 164, 415, 40, true);
            go.interactable = live && ready && sc.Sim.Cash >= plan.GetInt("cost", 0) && sc.Sim.Time >= plan.GetInt("hours", 0);
        }

        /// <summary>The last release in the customers' eyes: the score and the one thing that was missing most.</summary>
        private static void Report(Menu080 sc, Transform p, string pid, List<Dictionary<string, object>> history)
        {
            var card = MenuStyle071.Surface(p, 24, 459, 438, 99, MenuStyle071.WorkCard);
            card.name = "StudioReportCard";
            if (history.Count == 0)
            {
                Line(sc, card, "StudioReportTitle", sc.Tx("Son sürüm", "Last version"), 14, 8, 300, 26, 16, MenuStyle071.Ink);
                Line(sc, card, "StudioReportEmpty", sc.Tx("Henüz sürüm yayınlamadın.", "You have not released a version yet."), 14, 38, 410, 26, 14, MenuStyle071.Muted);
                return;
            }
            var last = history[history.Count - 1];
            var score = last.GetInt("score", 0);
            Line(sc, card, "StudioReportTitle", string.Format(sc.Tx("Son sürüm  ·  {0}/100", "Last version  ·  {0}/100"), score), 14, 8, 230, 26, 16, ScoreColor(score));
            var older = history.Take(history.Count - 1).Reverse().Take(4).Select(h => h.GetInt("score", 0).ToString()).ToList();
            if (older.Count > 0) Line(sc, card, "StudioReportOlder", sc.Tx("Önceki: ", "Before: ") + string.Join("  ", older), 244, 8, 180, 26, 14, MenuStyle071.Muted, TextAlignmentOptions.Right);
            Line(sc, card, "StudioReportWhy", Why(sc, pid, last), 14, 37, 412, 26, 14, MenuStyle071.Ink);
            var goal = Comeback.Open(sc.Sim.State, pid);
            if (goal.HasValue)
            {
                Line(sc, card, "StudioReportGoal", string.Format(sc.Tx("Toparlanma: {0} iş günü içinde en az {1} al, güven +{2}", "Comeback: reach {1} within {0} working days, trust +{2}"), goal.Value.DaysLeft, Comeback.Target, Comeback.Trust), 14, 66, 412, 24, 14, MenuStyle071.Gold);
                return;
            }
            Line(sc, card, "StudioReportEffect", string.Format(sc.Tx("Güven {0:+0;-0;0}  ·  Destek talebi +{1}  ·  Yeni başvuru +{2}", "Trust {0:+0;-0;0}  ·  Support requests +{1}  ·  New leads +{2}"),
                last.GetInt("trust_delta", 0), last.GetInt("queue_added", 0), last.GetInt("leads_added", 0)), 14, 66, 412, 24, 14, MenuStyle071.Muted);
        }

        internal static string Why(Menu080 sc, string pid, Dictionary<string, object> release)
        {
            var market = release.GetString("market", "");
            if (market == "") return sc.Tx("Eski usulle hazırlanmış bir sürüm.", "A version prepared the old way.");
            var wish = CustomerTaste.Points(pid, market);
            var gaps = wish.Select((points, i) => points - release.GetDict("weights").GetInt(ProductStudio.Axes[i], 0) / 10).ToArray();
            var worst = Array.IndexOf(gaps, gaps.Max());
            var bugs = release.GetDict("breakdown").GetInt("bugs_remaining", 0);
            if (gaps[worst] >= 2) return string.Format(sc.Tx("“{0} bekledik, yeterince bulamadık.”", "“We hoped for {0} and did not get enough.”"), AxisName(sc, worst));
            var chosen = release.GetList("features").Select(f => f.ToString()).ToList();
            var missing = CustomerTaste.Wanted(pid, market).FirstOrDefault(f => !chosen.Contains(f));
            if (missing != null) return string.Format(sc.Tx("“{0} de olsaydı tam olurdu.”", "“{0} would have made it complete.”"), FeatureName(sc, missing));
            if (bugs > 2) return string.Format(sc.Tx("“İstediğimiz bu, ama {0} hata bizi yordu.”", "“What we wanted, but {0} bugs wore us out.”"), bugs);
            return sc.Tx("“Tam istediğimiz gibi olmuş.”", "“Exactly what we wanted.”");
        }
    }
}
