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
    /// Product portfolio tabs, subscriber/application lists, and launch review overlay.
    /// </summary>
    public static class ProductPortfolioPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#36537E");
        public static readonly Color Card = MenuStyle071.WorkCard;

        public static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string value, float x, float y, float w, float h, int sz, Color tint)
            => sc.ManagementMenu.BoardLine(sc, p, id, value, x, y, w, h, sz, tint);

        public static Button CreateBtn(Menu080 sc, Transform p, string id, string value, Action cb, float x, float y, float w, float h = 39f, bool hot = false)
        {
            var b = sc.Btn(id, value, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), hot, p);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) { tmp.alignment = TextAlignmentOptions.Center; tmp.fontSize = 16; }
            return b;
        }

        public static string NameOf(Menu080 sc, string key)
        {
            var spec = ProductPortfolio.Catalog().GetDict(key);
            return sc.Tx(spec.GetString("name_tr", key), spec.GetString("name_en", key));
        }

        public static void Tabs(Menu080 sc, Transform p, Dictionary<string, object> d)
        {
            var products = d.GetList("products");
            for (int i = 0; i < products.Count; i++)
            {
                if (!(products[i] is Dictionary<string, object> r)) continue;
                string key = r.GetString("id", "");
                string text = NameOf(sc, key);
                if (!r.GetBool("active", false))
                    text += " · " + (r.GetBool("eligible", false) ? sc.Tx("Açık", "Ready") : sc.Tx("Kilitli", "Locked"));
                string capKey = key;
                var b = CreateBtn(sc, p, "ProductTab" + Cap(key), text, () => Browse(sc, capKey), 26 + 224 * i, 62, 216, 38, sc.ManagementMenu.PortfolioTab == key);
                var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) tmp.fontSize = 14;
            }
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);

        public static void Browse(Menu080 sc, string key)
        {
            sc.ManagementMenu.PortfolioTab = key;
            sc.ManagementMenu.SubscriberNote = "";
            sc.Refresh();
        }

        public static bool CanWork(Menu080 sc)
        {
            var off = sc.Sim.State.GetDict("office");
            string job = off.GetString("job", "");
            return sc.Sim.Phase == 8
                && off.GetInt("speed", 1) > 0
                && !off.ContainsKey("night")
                && (job == "" || job == "feature")
                && off.GetDouble("minute", 0) < OfficeClock.CloseFor(sc.Sim.State);
        }

        public static string Reason(Menu080 sc, string key) => key switch
        {
            "funds" or "cash" => sc.Tx("Kurulum için kasa yetersiz.", "Not enough cash for setup."),
            "capacity" => sc.Tx("Kullanılabilir kapasite yetersiz.", "Not enough available capacity."),
            "prerequisite" or "locked" => sc.Tx("Ürün önkoşulu henüz sağlanmadı.", "Product prerequisite not met."),
            "backup" => sc.Tx("Önce yedekleme kur.", "Set up backups first."),
            "phase" or "inactive" => sc.Tx("Canlı SaaS hizmeti gerekli.", "An active SaaS service is required."),
            _ => sc.Tx("Koşullar değişti. Güncel durumu kontrol et.", "Conditions changed. Check the current status."),
        };

        public static void Act(Menu080 sc, string key, string kind, string leadId = "")
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            switch (kind)
            {
                case "activate":
                    result = ProductPortfolio.Activate(sc.Sim.State, key);
                    break;
                case "develop":
                    if (!CanWork(sc)) return;
                    result = ProductPortfolio.Select(sc.Sim.State, key);
                    if (result.GetBool("ok", false))
                    {
                        sc.Nav("play");
                        if (sc.Sim.State.GetDict("office").GetString("job", "") == "feature")
                            sc.StartSceneWork(sc.WorkingDesk);
                        else
                            sc.Order("feature");
                        return;
                    }
                    break;
                case "accept":
                    result = ProductPortfolio.Accept(sc.Sim.State, key, leadId);
                    break;
                case "decline":
                    result = ProductPortfolio.Decline(sc.Sim.State, key, leadId);
                    break;
            }
            sc.ManagementMenu.SubscriberNote = !result.GetBool("ok", false) ? Reason(sc, result.GetString("reason", "")) : "";
            sc.Refresh();
        }

        private static RectTransform MakeList(Transform p, string id, float x, float y, float w, float h)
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
            vlg.spacing = 5f;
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

        private static RectTransform MakeRow(Transform rows, float h)
        {
            var r = UiHelpers.CreatePanel("Row", rows, Card);
            MenuStyle071.ApplyBoxBorder(r.gameObject, Hex("#ffffff22"), false);
            var le = r.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
            return r;
        }

        public static void Details(Menu080 sc, Transform p, Dictionary<string, object> d)
        {
            if (sc == null || p == null || d == null) return;
            string key = sc.ManagementMenu.PortfolioTab ?? "";
            Dictionary<string, object> r = null;
            foreach (var obj in d.GetList("products"))
            {
                if (obj is Dictionary<string, object> prod && prod.GetString("id", "") == key) { r = prod; break; }
            }
            if (r == null) return;

            Line(sc, p, "PortfolioTitle", sc.Tx("Ürün ve aboneler", "Product & subscribers"), 26, 12, 620, 42, 29, MenuStyle071.Ink);
            Tabs(sc, p, d);

            bool active = r.GetBool("active", false);
            bool eligible = r.GetBool("eligible", false);

            var panel = MenuStyle071.Surface(p, 26, 110, 888, 117, Card);
            Line(sc, panel, "ProductBrand", $"{NameOf(sc, key)}   /   {(active ? r.GetString("version", "") : sc.Tx("Geliştirme kataloğu", "Development catalog"))}", 16, 9, 575, 33, 24, MenuStyle071.Ink);
            Line(sc, panel, "ProductPrice", string.Format(sc.Tx("${0} / abone / gün", "${0} / subscriber / day"), r.GetInt("price", 0)), 590, 10, 278, 32, 20, MenuStyle071.Lime);

            string profile = key switch
            {
                "payshield" => sc.Tx("Ödeme altyapısı · Yedek, SLA ve kesintisizlik memnuniyeti korur.", "Payment infrastructure · Backups, SLA and uptime protect satisfaction."),
                "cloudvault" => sc.Tx("Nesne depolama ve yedekleme SaaS'ı · Yüksek gelir, orta-yüksek CPU/ısı, düşük destek.", "Object storage & backup SaaS · High revenue, mid-high CPU/heat, light support."),
                _ => sc.Tx("Günlük kayıt analizi · Yüksek CPU ve ısı, düşük destek ihtiyacı.", "Log analytics · High compute and heat, light support demand."),
            };
            Line(sc, panel, "ProductProfile", profile, 16, 47, 855, 26, 17, Sea);
            Line(sc, panel, "ProductLoads",
                string.Format(sc.Tx("Abone başına: CPU {0}   ·   Isı {1}   ·   Günlük destek {2}", "Per subscriber: CPU {0}   ·   Heat {1}   ·   Daily support {2}"),
                    r.GetInt("cpu", 0), r.GetString("heat", ""), r.GetString("support", "")),
                16, 81, 845, 25, 16, MenuStyle071.Muted);

            string req = key switch
            {
                "payshield" => sc.Tx("Randevu v2.0 veya VeriAkış v1.5", "Booking v2.0 or LogPulse v1.5"),
                "cloudvault" => sc.Tx("Randevu v1.5 veya VeriAkış aktif", "Booking v1.5 or active LogPulse"),
                _ => sc.Tx("Canlı SaaS; Randevu v1.5 ile indirimli kurulum", "Live SaaS; discounted setup at Booking v1.5"),
            };
            int setup = r.GetInt("setup", 0);
            Line(sc, p, "ProductRequirements", string.Format(sc.Tx("Önkoşul: {0}   ·   Tek seferlik kurulum: ${1}", "Prerequisite: {0}   ·   One-time setup: ${1}"), req, setup), 26, 237, 865, 30, 18, MenuStyle071.Ink);

            if (!active)
            {
                string capKey = key;
                var b = CreateBtn(sc, p, "ProductActivate", string.Format(sc.Tx("Ürünü başlat  ·  ${0}", "Launch product  ·  ${0}"), setup), () => Act(sc, capKey, "activate"), 28, 285, 285, 44, eligible);
                b.interactable = eligible;
                Line(sc, p, "ProductLockReason", !eligible ? Reason(sc, r.GetString("reason", "")) : sc.Tx("Koşullar sağlandı. Kurulum bedeli bir kez ödenir.", "Ready to launch. Setup is charged once."), 333, 287, 564, 40, 17, !eligible ? MenuStyle071.Gold : Sea);
                return;
            }

            int feature = r.GetInt("feature", 0);
            Line(sc, p, "ProductProgress", string.Format(sc.Tx("Geliştirme: {0}/6", "Development: {0}/6"), feature) + "   ·   v1.5: 3/6   ·   v2.0: 6/6", 27, 275, 565, 36, 18, MenuStyle071.Ink);
            string capDevKey = key;
            var develop = CreateBtn(sc, p, "ProductDevelop", sc.Tx("Masada geliştir", "Develop at desk"), () => Act(sc, capDevKey, "develop"), 653, 272, 260, 41, true);
            develop.interactable = feature < 6 && CanWork(sc);

            int subs = r.GetInt("subscribers", 0);
            Line(sc, p, "ProductRevenue",
                string.Format(sc.Tx("Son kapanış: ${0}   ·   Abone: {1}   ·   Memnuniyet: {2}", "Last close: ${0}   ·   Subscribers: {1}   ·   Satisfaction: {2}"),
                    r.GetInt("gross", 0), subs, subs > 0 ? r.GetString("satisfaction", "0") : "—"),
                27, 319, 880, 27, 17, MenuStyle071.Lime);

            Line(sc, p, "ProductActiveHeader", sc.Tx("Aktif aboneler", "Active subscribers"), 27, 354, 405, 30, 20, MenuStyle071.Ink);
            Line(sc, p, "ProductLeadsHeader", sc.Tx("Başvurular", "Applications"), 476, 354, 435, 30, 20, Sea);

            var subscribers = MakeList(p, "ProductCustomerList", 27, 390, 427, 136);
            var leads = MakeList(p, "ProductOfferList", 476, 390, 437, 136);

            var customers = r.GetList("customers");
            if (customers.Count == 0)
                Line(sc, MakeRow(subscribers, 50), "ProductEmptyCustomers", sc.Tx("Henüz aktif abone yok.", "No active subscribers yet."), 10, 5, 394, 38, 16, MenuStyle071.Muted);
            for (int i = 0; i < customers.Count; i++)
            {
                if (!(customers[i] is Dictionary<string, object> cust)) continue;
                Line(sc, MakeRow(subscribers, 50), $"ProductCustomer{i}", $"{cust.GetString("name", "")}   ·   {cust.GetInt("satisfaction", 0)}/100", 10, 5, 393, 38, 16, MenuStyle071.Ink);
            }

            var offerList = r.GetList("leads");
            if (offerList.Count == 0)
                Line(sc, MakeRow(leads, 50), "ProductEmptyLeads", sc.Tx("Bugün açık başvuru yok.", "No pending applications today."), 10, 5, 404, 38, 16, MenuStyle071.Muted);
            for (int i = 0; i < offerList.Count; i++)
            {
                if (!(offerList[i] is Dictionary<string, object> offer)) continue;
                var risks = offer.ContainsKey("warnings") ? offer.GetList("warnings") : r.GetList("warnings");
                var leadRow = MakeRow(leads, risks.Count == 0 ? 85 : 113);
                string oName = offer.GetString("name", "") + (offer.GetBool("organic", false) ? "   ·   " + sc.Tx("Organik", "Organic") : "");
                Line(sc, leadRow, $"ProductLeadName{i}", oName, 10, 3, 396, 28, 16, MenuStyle071.Ink);
                if (risks.Count > 0)
                {
                    var labels = new List<string>(risks.Count);
                    for (int k = 0; k < risks.Count; k++)
                    {
                        string rk = risks[k]?.ToString() ?? "";
                        if (rk == "backup") labels.Add(sc.Tx("yedek", "backup"));
                        else if (rk == "sla") labels.Add("SLA");
                        else if (rk == "protection") labels.Add(sc.Tx("ağ koruması", "network protection"));
                    }
                    Line(sc, leadRow, $"ProductLeadRisk{i}", sc.Tx("Eksik", "Missing") + ": " + string.Join(", ", labels), 10, 77, 398, 26, 14, MenuStyle071.Gold);
                }
                string capKey = key;
                string capOfferId = offer.GetString("id", "");
                var accept = CreateBtn(sc, leadRow, $"ProductAccept{i}", sc.Tx("Kabul et", "Accept"), () => Act(sc, capKey, "accept", capOfferId), 10, 37, 192, 37, true);
                if (offer.ContainsKey("eligible")) accept.interactable = offer.GetBool("eligible", false);
                CreateBtn(sc, leadRow, $"ProductDecline{i}", sc.Tx("Reddet", "Decline"), () => Act(sc, capKey, "decline", capOfferId), 210, 37, 185, 37);
            }

            Line(sc, p, "ProductFeedback", sc.ManagementMenu.SubscriberNote, 27, 532, 880, 28, 16, MenuStyle071.Gold);
        }

        public static void Launch(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            var r = ProductPortfolio.Pending(sc.Sim.State);
            if (r == null || r.Count == 0) return;

            var guard = UiHelpers.CreatePanel("ProductLaunchOverlay", sc.Paper, Hex("#1E293B66"));
            guard.GetComponent<Image>().raycastTarget = true;
            MenuStyle071.Place(guard, 0, 0, 1280, 720);

            var card = MenuStyle071.Surface(guard, 245, 106, 790, 505, Hex("#D8E0EAF5"));
            card.name = "ProductLaunchCard";

            Line(sc, card, "ProductLaunchKicker", string.Format(sc.Tx("ÜRÜN LANSMANI   /   Gün {0}", "PRODUCT LAUNCH   /   Day {0}"), r.GetInt("day", 1)), 28, 20, 700, 30, 16, Sea);
            Line(sc, card, "ProductLaunchTitle", $"{NameOf(sc, r.GetString("product", ""))}    {r.GetString("version", "")}", 27, 60, 720, 51, 33, MenuStyle071.Ink);

            var score = MenuStyle071.Surface(card, 27, 122, 736, 61, Hex("#CDD7E3"));
            Line(sc, score, "ProductLaunchScore", string.Format(sc.Tx("Lansman puanı   {0} / 100", "Launch score   {0} / 100"), r.GetInt("score", 0)), 16, 8, 695, 43, 23, MenuStyle071.Lime);

            Line(sc, card, "ProductReviewsTitle", sc.Tx("Müşterilerin ilk izlenimleri", "First impressions from customers"), 27, 197, 735, 32, 20, MenuStyle071.Ink);
            var comments = r.GetList("comments");
            int cCount = Mathf.Min(3, comments.Count);
            for (int i = 0; i < cCount; i++)
            {
                if (comments[i] is Dictionary<string, object> rev)
                    Line(sc, card, $"ProductReview{i}", sc.Tx(rev.GetString("tr", ""), rev.GetString("en", "")), 28, 239 + 36 * i, 733, 32, 17, MenuStyle071.Muted);
            }

            bool bonus = r.GetBool("bonus", false);
            string reward = bonus
                ? sc.Tx("Güven en fazla +2 · Ertesi iş günü bir organik başvuru.", "Up to +2 trust · One organic lead on the next working day.")
                : sc.Tx("80 puanın altında: ek güven veya organik başvuru yok.", "Below 80: no extra trust or organic lead.");
            Line(sc, card, "ProductLaunchBonus", reward, 27, 364, 736, 45, 18, bonus ? Sea : MenuStyle071.Muted);
            Line(sc, card, "ProductLaunchPaused", sc.Tx("Ofis saati durdu.", "Office clock paused."), 28, 435, 400, 37, 16, MenuStyle071.Muted);

            var keep = CreateBtn(sc, card, "ProductLaunchContinue", sc.Tx("Devam", "Continue"), () => sc.ContinueLaunch(), 522, 427, 241, 49, true);
            keep.Select();
        }
    }
}
