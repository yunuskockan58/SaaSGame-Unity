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
    /// Pure read-model presentation for SaaS subscribers, B2B contracts, pricing, and leads.
    /// Only explicit button presses dispatch commands.
    /// </summary>
    public static class SubscriberPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#36537E");
        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color Danger = Hex("#881337");
        public static readonly string[] Strategies = { "accessible", "balanced", "premium" };

        public static string Reason(Menu080 sc, string key) => key switch
        {
            "backlog" => sc.Tx("Biriken destek talepleri", "Unresolved support tickets"),
            "trust" => sc.Tx("Düşük hizmet güveni", "Low service trust"),
            "version" => sc.Tx("Ürün sürümü planın gerisinde", "Product below plan requirements"),
            "premium" => sc.Tx("Yüksek fiyat · rakibe geçiş riski", "High price · risk of switching providers"),
            "undercut" => sc.Tx("HızBulut fiyat kırıyor", "SwiftCloud is undercutting prices"),
            "sla_pressure" => sc.Tx("BulutHan SLA baskısı", "BulutHan SLA pressure"),
            "feature_pressure" => sc.Tx("Rakip özellik duyurusu baskısı", "Rival feature launch pressure"),
            "recession" => sc.Tx("Ekonomik durgunluk baskısı", "Economic recession pressure"),
            "recovering" => sc.Tx("Memnuniyet henüz toparlanmadı", "Satisfaction has not yet recovered"),
            _ => sc.Tx("Hizmet beklentisi karşılanmadı", "Service expectations not met"),
        };

        public static string PlanLabel(Menu080 sc, string key) => key switch
        {
            "pro" => sc.Tx("Kurumsal", "Pro"),
            "business" => sc.Tx("İşletme", "Business"),
            _ => sc.Tx("Başlangıç", "Starter"),
        };

        public static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int sz, Color c)
            => sc.ManagementMenu.BoardLine(sc, p, id, t, x, y, w, h, sz, c);

        public static Button Btn(Menu080 sc, Transform p, string id, string t, Action cb, float x, float y, float w, bool hot = false)
        {
            var b = sc.Btn(id, t, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), 42, hot, p);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) { tmp.alignment = TextAlignmentOptions.Center; tmp.fontSize = 15; }
            return b;
        }

        public static RectTransform MakeList(Transform p, string id, float x, float y, float w, float h)
        {
            var scrollGo = new GameObject(id, typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(p, false);
            scrollGo.GetComponent<Image>().color = Color.clear;
            MenuStyle071.Place(scrollGo.GetComponent<RectTransform>(), x, y, w, h);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = Vector2.zero;
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            return contentRt;
        }

        public static RectTransform MakeRow(Transform rows, string id, float h)
        {
            var row = UiHelpers.CreatePanel(id, rows, Card);
            MenuStyle071.ApplyBoxBorder(row.gameObject, Hex("#ffffff22"), false);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
            return row;
        }

        private static void Metric(Menu080 sc, Transform p, string id, string title, string value, float x, float w, Color color)
        {
            Line(sc, p, id + "Title", title, x, 4, w, 24, 15, MenuStyle071.Muted);
            Line(sc, p, id, value, x, 30, w, 40, 28, color);
        }

        private static string PolicyName(Menu080 sc, string key) => key switch
        {
            "accessible" => sc.Tx("Erişilebilir", "Accessible"),
            "premium" => "Premium",
            _ => sc.Tx("Dengeli", "Balanced"),
        };

        private static string PolicyHint(Menu080 sc, string key) => key switch
        {
            "accessible" => sc.Tx("Gelir −%15. Daha çok talep, daha hoşgörülü aboneler.", "Revenue −15%. Attracts more leads; subscribers are more forgiving."),
            "premium" => sc.Tx("Gelir +%20. Üç aktif abonede HızBulut fiyat kırabilir.", "Revenue +20%. At three active subscribers SwiftCloud may undercut you."),
            _ => sc.Tx("Standart gelir, olağan talep ve destek beklentisi.", "Standard revenue, normal demand and service expectations."),
        };

        private static void Choose(Menu080 sc, string value)
        {
            bool ok = SaasSubscribers.SetPolicy(sc.Sim.State, value);
            sc.ManagementMenu.SubscriberNote = ok ? sc.Tx("Yeni fiyat gün kapanışında, talep etkisi ertesi gün uygulanır.", "New pricing applies at close; demand changes the next day.") : "";
            sc.Refresh();
        }

        private static void Decide(Menu080 sc, string id, bool expand, bool decline)
        {
            bool ok = decline ? SaasSubscribers.Decline(sc.Sim.State, id) : SaasSubscribers.Accept(sc.Sim.State, id, expand);
            if (!ok)
                sc.ManagementMenu.SubscriberNote = sc.Tx("İşlem yapılmadı. Güncel kapasite ve kasayı kontrol et.", "No change. Check available capacity and cash.");
            else if (decline)
                sc.ManagementMenu.SubscriberNote = sc.Tx("Başvuru reddedildi. Ücret veya güven kaybı yok.", "Application declined. No fee or loss of trust.");
            else if (sc.Sim.Day == 4)
                sc.ManagementMenu.SubscriberNote = sc.Tx("Kabul edildi. 5. ekip günü açıldı; ilk tahsilat o gün kapanışta.", "Accepted. Day 5 unlocked; the first payment is due at its close.");
            else
                sc.ManagementMenu.SubscriberNote = sc.Tx("Kabul edildi. Gelir ve destek yükü yarın başlar.", "Accepted. Revenue and support load start tomorrow.");
            sc.Refresh();
        }

        private static void DecideB2b(Menu080 sc, string id, bool decline)
        {
            bool ok = decline ? SaasSubscribers.DeclineB2b(sc.Sim.State, id) : SaasSubscribers.AcceptB2b(sc.Sim.State, id);
            if (!ok)
                sc.ManagementMenu.SubscriberNote = sc.Tx("B2B kontrat işlemi yapılamadı. Güven ≥70 ve kapasite ≥8 gerekir.", "B2B contract action failed. Requires trust ≥70 and capacity ≥8.");
            else if (decline)
                sc.ManagementMenu.SubscriberNote = sc.Tx("B2B kontrat reddedildi. Ceza yok.", "B2B contract declined. No penalty.");
            else
                sc.ManagementMenu.SubscriberNote = sc.Tx("B2B Kurumsal Kontrat imzalandı! Yüksek SLA beklenir; gelir yarın başlar.", "B2B Enterprise Contract signed! High SLA required; revenue starts tomorrow.");
            sc.Refresh();
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var view = ProductPortfolio.Snapshot(sc.Sim.State);
            if (sc.ManagementMenu.PortfolioTab != "booking")
            {
                ProductPortfolioPanel.Details(sc, parent, view);
                return;
            }

            var d = SaasSubscribers.Snapshot(sc.Sim.State);
            int dDay = d.GetInt("day", 1);
            int dRev = d.GetInt("daily_revenue", 0);
            int dNextRev = d.GetInt("next_daily_revenue", 0);
            var active = d.GetList("active");

            // Overlay corporate Booking quotes on this read-only forecast; DB billing is separate.
            var contracts = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var obj in ManagedServices.Snapshot(sc.Sim.State).GetList("customers"))
            {
                if (obj is Dictionary<string, object> svc && svc.GetString("kind", "") == "booking")
                    contracts[svc.GetString("id", "")] = svc;
            }
            for (int i = 0; i < active.Count; i++)
            {
                if (!(active[i] is Dictionary<string, object> row)) continue;
                string rid = row.GetString("id", "");
                if (!contracts.TryGetValue(rid, out var q))
                {
                    row["sla"] = false;
                    row["sla_risk"] = false;
                    continue;
                }
                bool sla = q.GetBool("sla", false);
                row["sla"] = sla;
                row["sla_risk"] = sla && q.GetBool("risk", false);
                if (!sla) continue;
                int premium = q.GetInt("gross", 0) - row.GetInt("daily_fee", 0);
                row["daily_fee"] = q.GetInt("gross", 0);
                dNextRev += premium;
                if (row.GetInt("joined_day", 0) < dDay) dRev += premium;
            }

            var p = new GameObject("SaaSSubscriberPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            p.SetParent(parent, false);
            MenuStyle071.Place(p, 0, 0, 941, 576);

            Line(sc, p, "SaaSTitle", sc.Tx("SaaS Ürün & Aboneler", "SaaS Product & Subscribers"), 26, 12, 620, 43, 29, MenuStyle071.Ink);
            ProductPortfolioPanel.Tabs(sc, p, view);

            int occupancy = d.GetInt("occupancy", 0);
            int capacity = d.GetInt("capacity", 0);
            var b2b = d.GetDict("b2b");
            int totalRev = dRev + b2b.GetInt("daily_revenue", 0);
            int totalNextRev = dNextRev + b2b.GetInt("next_daily_revenue", 0);
            string policy = d.GetString("policy", "balanced");

            var k = MenuStyle071.Surface(p, 26, 109, 888, 79, Card);
            Metric(sc, k, "SaaSVersion", sc.Tx("Ürün sürümü", "Product version"), d.GetString("version", "v1.0"), 15, 174, Sea);
            Metric(sc, k, "SaaSCount", sc.Tx("Abone / Kapasite", "Subscribers / Capacity"), $"{occupancy} / {capacity}", 201, 190, MenuStyle071.Ink);
            Metric(sc, k, "SaaSRevenue", sc.Tx("Randevu · tahmini brüt", "Booking · est. gross"), $"${totalRev}", 415, 200, MenuStyle071.Lime);
            Metric(sc, k, "SaaSSatisfaction", sc.Tx("Ortalama memnuniyet", "Average satisfaction"), occupancy > 0 ? $"{d.GetInt("average_satisfaction", 0)} / 100" : "—", 643, 225, MenuStyle071.Ink);

            Line(sc, p, "SaaSPricingLabel", sc.Tx("Fiyat stratejisi", "Pricing strategy"), 27, 190, 177, 42, 19, Sea);
            string[] suffixes = { "  −15%", "", "  +20%" };
            for (int i = 0; i < Strategies.Length; i++)
            {
                string key = Strategies[i];
                Btn(sc, p, "SaaSPrice" + Cap(key), (key == policy ? "✓ " : "") + PolicyName(sc, key) + suffixes[i], () => Choose(sc, key), 204 + i * 177, 190, 169, key == policy);
            }
            var work = Btn(sc, p, "ProductDevelop", sc.Tx("Masada geliştir", "Develop at desk"), () => ProductPortfolioPanel.Act(sc, "booking", "develop"), 741, 190, 172);
            work.interactable = sc.Sim.Feature < 6 && ProductPortfolioPanel.CanWork(sc);
            Line(sc, p, "SaaSPolicyHint", PolicyHint(sc, policy), 28, 234, 886, 25, 16, MenuStyle071.Muted);

            Line(sc, p, "SaaSPortfolioHeading", $"{sc.Tx("Aktif aboneler", "Active subscribers")}  ·  {occupancy}", 27, 264, 466, 29, 20, MenuStyle071.Ink);
            Line(sc, p, "SaaSLeadsHeading", $"{sc.Tx("Gelen başvurular", "Incoming leads")}  ·  {d.GetInt("pending_count", 0)}", 514, 264, 395, 29, 20, Sea);

            var portfolio = MakeList(p, "SaaSActiveList", 26, 297, 467, 200);
            var inbox = MakeList(p, "SaaSLeadList", 514, 297, 400, 200);

            var churn = d.GetList("churn");
            if (churn.Count > 0 && churn[churn.Count - 1] is Dictionary<string, object> latestLost)
                DrawDeparture(sc, portfolio, latestLost, 0);

            var b2bActive = b2b.GetList("active");
            for (int bi = 0; bi < b2bActive.Count; bi++)
                if (b2bActive[bi] is Dictionary<string, object> bRow) DrawB2bSubscriber(sc, portfolio, bRow, bi);

            for (int i = 0; i < active.Count; i++)
                if (active[i] is Dictionary<string, object> aRow) DrawSubscriber(sc, portfolio, aRow, i);

            if (active.Count == 0 && b2bActive.Count == 0)
            {
                var empty = MakeRow(portfolio, "SaaSEmptyPortfolio", 51);
                Line(sc, empty, "SaaSEmptyText", sc.Tx("Henüz aktif abone yok.", "No active subscribers yet."), 11, 6, 427, 38, 16, MenuStyle071.Muted);
            }
            for (int i = 1; i < churn.Count; i++)
                if (churn[churn.Count - 1 - i] is Dictionary<string, object> oldLost) DrawDeparture(sc, portfolio, oldLost, i);

            var b2bLeads = b2b.GetList("leads");
            for (int bi = 0; bi < b2bLeads.Count; bi++)
                if (b2bLeads[bi] is Dictionary<string, object> blRow) DrawB2bLead(sc, inbox, blRow, bi, d);

            var leads = d.GetList("leads");
            for (int i = 0; i < leads.Count; i++)
                if (leads[i] is Dictionary<string, object> lRow) DrawLead(sc, inbox, lRow, i, d);

            bool canAcceptToday = d.GetBool("can_accept_today", dDay < 5);
            if (leads.Count == 0 && b2bLeads.Count == 0)
            {
                bool finalDay = !canAcceptToday;
                var empty = MakeRow(inbox, "SaaSEmptyInbox", 70);
                Line(sc, empty, "SaaSNoLeads",
                    finalDay ? sc.Tx("Ek hizmet günü · yeni başvuru yok", "Extra service day · no new leads") : sc.Tx("Bugünün başvuruları tamamlandı.", "No more applications today."),
                    11, 5, 355, 29, 17, MenuStyle071.Ink);
                Line(sc, empty, "SaaSNextLeads",
                    finalDay ? sc.Tx("Kapanışta tahsilat, sonra barındırmaya geçiş.", "Close to collect fees, then move on to hosting.")
                             : (dDay == 4 ? sc.Tx("Bugünkü başvurular tamamlandı.", "No more applications today.") : sc.Tx("Yeni başvurular bir sonraki ekip gününde gelir.", "Check again on the next team day.")),
                    11, 35, 355, 26, 15, MenuStyle071.Muted);
            }

            Line(sc, p, "SaaSRiskRule",
                sc.Tx("Memnuniyet 45 altındaysa risk başlar. İkinci kapanışta hâlâ düşükse abone ayrılır.",
                      "Below 45 satisfaction: at risk. If still below 45 at the next close, the subscriber leaves."),
                27, 502, 882, 26, 15, MenuStyle071.Gold);

            string message = sc.ManagementMenu.SubscriberNote ?? "";
            if (dDay == 4 && string.IsNullOrEmpty(message))
                message = sc.Sim.HasSubscriptionExtension()
                    ? sc.Tx("5. gün açıldı. Yeni aboneler o gün ücret ve destek yükü getirecek.", "Day 5 unlocked. New subscribers will generate fees and support demand that day.")
                    : sc.Tx("Bugün abone kabul edersen ilk ücretini 5. gün alırsın. Kapanışta devam yolunu seçebilirsin.", "Accept today to unlock a fifth billable team day. Choose your next step at close.");
            else if (dDay >= 5 && !canAcceptToday)
                message = sc.Tx("5. gün · Son ekip günü. Kapanışta gelir tahsil edilir, ardından barındırmaya geçersin.", "Day 5 · Final team day. Collect subscription revenue at close, then move on to hosting.");
            if (string.IsNullOrEmpty(message))
                message = string.Format(sc.Tx("Yarın için tahmini gelir: ${0}. Yeni abonelerin gelir ve destek yükü yarın başlar.", "Estimated tomorrow: ${0}. New subscriptions start billing and generating support tomorrow."), totalNextRev);
            Line(sc, p, "SaaSFeedback", message, 27, 534, 882, 26, 16, Sea);
        }

        private static void DrawDeparture(Menu080 sc, Transform portfolio, Dictionary<string, object> lost, int i)
        {
            var gone = MakeRow(portfolio, $"SaaSLossRow{i}", 60);
            Line(sc, gone, $"SaaSChurn{i}", $"{sc.Tx("Ayrıldı", "Left")}  ·  {lost.GetString("name", "")}", 10, 3, 433, 26, 17, Danger);
            Line(sc, gone, $"SaaSChurnReason{i}", $"{string.Format(sc.Tx("Gün {0}", "Day {0}"), lost.GetInt("day", 1))}  ·  {Reason(sc, lost.GetString("reason", ""))}", 10, 30, 433, 23, 15, MenuStyle071.Muted);
        }

        private static void DrawSubscriber(Menu080 sc, Transform rows, Dictionary<string, object> r, int i)
        {
            bool risk = r.GetInt("risk_days", 0) > 0;
            var row = MakeRow(rows, $"SaaSActive{i}", risk ? 119 : 92);
            Line(sc, row, $"SaaSName{i}", r.GetString("name", ""), 11, 2, 285, 27, 18, MenuStyle071.Ink);
            Line(sc, row, $"SaaSPlan{i}", $"{PlanLabel(sc, r.GetString("plan", "starter"))}  ·  {string.Format(sc.Tx("${0}/gün", "${0}/day"), r.GetInt("daily_fee", 0))}", 11, 32, 215, 27, 15, MenuStyle071.Muted);

            int val = Mathf.Clamp(r.GetInt("satisfaction", 0), 0, 100);
            var track = UiHelpers.CreatePanel($"SaaSBar{i}", row, Hex("#BDCAD8"));
            track.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(track, 248, 42, 108, 8);
            var fill = UiHelpers.CreatePanel("Fill", track, risk ? Danger : Sea);
            fill.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(fill, 0, 0, 108f * (val / 100f), 8);

            Line(sc, row, $"SaaSPoints{i}", $"{val}/100", 364, 33, 70, 24, 15, MenuStyle071.Ink);
            bool sla = r.GetBool("sla", false);
            bool slaRisk = r.GetBool("sla_risk", false);
            string slaLabel = sc.Tx("Standart hizmet", "Standard service");
            if (sla) slaLabel = sc.Tx("SLA %99,9", "99.9% SLA") + (slaRisk ? " · " + sc.Tx("İhlal riski", "Breach risk") : "");
            if (r.GetBool("prepaid", false))
                slaLabel += " · " + string.Format(sc.Tx("Peşin ({0} gün)", "Prepaid ({0} d)"), r.GetInt("prepaid_remaining", 0));
            Line(sc, row, $"SaaSSLA{i}", slaLabel, 11, 61, 420, 22, 14, slaRisk ? Danger : Sea);
            if (risk)
            {
                Line(sc, row, $"SaaSRisk{i}", sc.Tx("Ayrılma riski", "At risk"), 290, 2, 146, 26, 16, Danger);
                Line(sc, row, $"SaaSRiskReason{i}", Reason(sc, r.GetString("reason", "")), 11, 88, 423, 25, 15, Danger);
            }
        }

        private static void DrawLead(Menu080 sc, Transform rows, Dictionary<string, object> r, int i, Dictionary<string, object> d)
        {
            int occ = d.GetInt("occupancy", 0), cap = d.GetInt("capacity", 0), dDay = d.GetInt("day", 1);
            bool filled = occ >= cap;
            int cost = SaasSubscribers.SlotCost;
            bool over = occ > cap;
            bool poor = filled && sc.Sim.Cash < cost;
            bool finalDay = !d.GetBool("can_accept_today", dDay < 5);

            var row = MakeRow(rows, $"SaaSLead{i}", 143);
            Line(sc, row, $"SaaSLeadName{i}", r.GetString("name", ""), 10, 2, 224, 25, 17, MenuStyle071.Ink);
            Line(sc, row, $"SaaSLeadPlan{i}", PlanLabel(sc, r.GetString("plan", "starter")), 241, 2, 127, 25, 15, Sea);
            Line(sc, row, $"SaaSQuote{i}", string.Format(sc.Tx("+${0}/gün  ·  +{1} destek/gün", "+${0}/day  ·  +{1} support/day"), r.GetInt("daily_fee", 0), r.GetInt("support_load", 0)), 10, 29, 358, 25, 16, MenuStyle071.Lime);

            string verb = filled ? string.Format(sc.Tx("Kapasite +1 (${0}) ve kabul", "Add slot (${0}) & accept"), cost) : sc.Tx("Kabul et", "Accept");
            if (over) verb = sc.Tx("Kapasite açığı", "Capacity shortfall");
            string capId = r.GetString("id", "");
            var take = Btn(sc, row, (filled ? "SaaSExpand" : "SaaSAccept") + i, verb, () => Decide(sc, capId, filled, false), 10, 59, 229, true);
            MenuStyle071.Nav(take, 229, 42, true, 14);
            take.interactable = !poor && !finalDay && !over;
            Btn(sc, row, $"SaaSReject{i}", sc.Tx("Reddet", "Decline"), () => Decide(sc, capId, false, true), 246, 59, 119);

            string note = sc.Tx("Reddedersen bu geliri kaçırırsın; ceza yok.", "Declining forgoes this revenue; no penalty.");
            if (dDay == 4) note = sc.Tx("Kabul: 5. gün açılır. Reddetmek cezasız.", "Accept: open day 5. No penalty for declining.");
            if (capId.Contains("-opportunity-")) note = string.Format(DisplayText.L("Fırsat · memnuniyet %d/100").Replace("%d", "{0}"), r.GetInt("satisfaction", 0));
            if (finalDay) note = sc.Tx("Son ekip günü: abonelik başlatılamaz.", "Final team day: cannot start a subscription.");
            else if (over) note = sc.Tx("Önce mevcut kapasite açığını kapat.", "Restore existing capacity first.");
            else if (poor) note = string.Format(sc.Tx("Kasa yetersiz · kapasite için ${0} gerekli.", "Insufficient cash · ${0} needed for a slot."), cost);
            Line(sc, row, $"SaaSLeadNote{i}", note, 10, 107, 356, 27, 14, poor ? MenuStyle071.Gold : MenuStyle071.Muted);
        }

        private static void DrawB2bSubscriber(Menu080 sc, Transform rows, Dictionary<string, object> r, int i)
        {
            bool breach = r.GetInt("breach_days", 0) > 0;
            var row = MakeRow(rows, $"SaaSB2BActive{i}", 92);
            Line(sc, row, $"SaaSB2BName{i}", r.GetString("name", ""), 11, 2, 275, 27, 18, MenuStyle071.Ink);
            Line(sc, row, $"SaaSB2BBadge{i}", sc.Tx("B2B Kurumsal", "B2B Enterprise"), 290, 2, 146, 25, 14, breach ? Danger : MenuStyle071.Gold);
            Line(sc, row, $"SaaSB2BPlan{i}", string.Format(sc.Tx("{0} koltuk · ${1}/gün", "{0} seats · ${1}/day"), r.GetInt("seats", 0), r.GetInt("daily_fee", 0)), 11, 32, 260, 27, 15, MenuStyle071.Lime);
            Line(sc, row, $"SaaSB2BPoints{i}", $"{r.GetInt("satisfaction", 0)}/100", 364, 33, 70, 24, 15, MenuStyle071.Ink);
            string slaTxt = breach
                ? sc.Tx("SLA ihlali! Tekrarında kontrat feshedilir", "SLA breached! Next breach terminates contract")
                : sc.Tx("SLA %99,9 · İhlalde %50 iade & −8 güven", "99.9% SLA · Breach: 50% refund & −8 trust");
            Line(sc, row, $"SaaSB2BSLA{i}", slaTxt, 11, 61, 420, 22, 14, breach ? Danger : Sea);
        }

        private static void DrawB2bLead(Menu080 sc, Transform rows, Dictionary<string, object> r, int i, Dictionary<string, object> d)
        {
            bool finalDay = !d.GetBool("can_accept_today", d.GetInt("day", 1) < 5);
            var row = MakeRow(rows, $"SaaSB2BLead{i}", 143);
            Line(sc, row, $"SaaSB2BLeadName{i}", r.GetString("name", ""), 10, 2, 224, 25, 17, MenuStyle071.Ink);
            Line(sc, row, $"SaaSB2BLeadPlan{i}", string.Format(sc.Tx("B2B · {0} koltuk", "B2B · {0} seats"), r.GetInt("seats", 0)), 238, 2, 132, 25, 15, MenuStyle071.Gold);
            Line(sc, row, $"SaaSB2BQuote{i}", string.Format(sc.Tx("+${0}/gün  ·  +{1} destek/gün", "+${0}/day  ·  +{1} support/day"), r.GetInt("daily_fee", 0), r.GetInt("support_load", 0)), 10, 29, 358, 25, 16, MenuStyle071.Lime);
            string capId = r.GetString("id", "");
            var take = Btn(sc, row, $"SaaSB2BAccept{i}", sc.Tx("B2B Kontratı İmzala", "Sign B2B Contract"), () => DecideB2b(sc, capId, false), 10, 59, 229, true);
            MenuStyle071.Nav(take, 229, 42, true, 14);
            take.interactable = !finalDay;
            Btn(sc, row, $"SaaSB2BReject{i}", sc.Tx("Reddet", "Decline"), () => DecideB2b(sc, capId, true), 246, 59, 119);
            Line(sc, row, $"SaaSB2BLeadNote{i}", sc.Tx("Yüksek SLA (%99,9) · ihlalde ağır güven/iade cezası", "Strict 99.9% SLA · heavy trust/refund penalty on breach"), 10, 107, 356, 27, 14, MenuStyle071.Gold);
        }
    }
}
