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
    /// Semi-transparent Live VPS / Hosting (IaaS) panel.
    /// Pure read model until an explicit Accept/Decline/Release click commits state.
    /// </summary>
    public static class VpsPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#83dbc7");
        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color CardInner = MenuStyle071.WorkInset;
        public static readonly Color Danger = Hex("#ffab96");

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string value, float x, float y, float w, float h, int sz, Color tint, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var lbl = sc.ManagementMenu.BoardLine(sc, p, id, value, x, y, w, h, sz, tint);
            if (lbl != null) lbl.alignment = align;
            return lbl;
        }

        private static Button Btn(Menu080 sc, Transform p, string id, string value, Action cb, float x, float y, float w, float h = 36f, bool hot = false)
        {
            var b = sc.Btn(id, value, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), hot, p);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) { tmp.alignment = TextAlignmentOptions.Center; tmp.fontSize = 14; }
            return b;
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

        private static RectTransform MakeRow(Transform rows, float h)
        {
            var r = UiHelpers.CreatePanel("Row", rows, CardInner);
            MenuStyle071.ApplyBoxBorder(r.gameObject, Hex("#ffffff22"), false);
            var le = r.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
            return r;
        }

        private static string ReasonText(Menu080 sc, string key) => key switch
        {
            "no_rack" => sc.Tx("Önce sistem odasına aktif bir kabin kur.", "Install an active rack in the server room first."),
            "capacity" => sc.Tx("Boş fiziksel kapasite yetersiz.", "Not enough free physical capacity."),
            "phase" => sc.Tx("Yalnızca canlı SaaS iş gününde kullanılabilir.", "Available only during a live SaaS workday."),
            "used" => sc.Tx("Bu teklif bugün işlendi.", "This offer was already handled today."),
            _ => sc.Tx("İşlem tamamlanamadı.", "Action could not be completed."),
        };

        private static void Accept(Menu080 sc, string offerId)
        {
            var res = VpsHosting.Accept(sc.Sim.State, offerId);
            if (res.GetBool("ok", false))
            {
                var d = res.GetDict("data");
                sc.ManagementMenu.SubscriberNote = string.Format(
                    sc.Tx("VPS kiracısı eklendi: +{0} yuva · yarından itibaren ${1}/gün.", "VPS tenant added: +{0} slots · ${1}/day starting tomorrow."),
                    d.GetInt("slots", 1), d.GetInt("daily_fee", 0));
            }
            else
            {
                sc.ManagementMenu.SubscriberNote = ReasonText(sc, res.GetString("reason", ""));
            }
            sc.Refresh();
        }

        private static void Decline(Menu080 sc, string offerId)
        {
            var res = VpsHosting.Decline(sc.Sim.State, offerId);
            sc.ManagementMenu.SubscriberNote = res.GetBool("ok", false)
                ? sc.Tx("VPS teklifi reddedildi.", "VPS offer declined.")
                : ReasonText(sc, res.GetString("reason", ""));
            sc.Refresh();
        }

        private static void Release(Menu080 sc, string tenantId)
        {
            var res = VpsHosting.Release(sc.Sim.State, tenantId);
            if (res.GetBool("ok", false))
                sc.ManagementMenu.SubscriberNote = string.Format(
                    sc.Tx("VPS kiracısı sonlandırıldı; {0} yuva serbest kaldı.", "VPS tenant released; {0} slots freed."),
                    res.GetDict("data").GetInt("slots", 0));
            else
                sc.ManagementMenu.SubscriberNote = ReasonText(sc, res.GetString("reason", ""));
            sc.Refresh();
        }

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var d = VpsHosting.Snapshot(sc.Sim.State);

            var p = new GameObject("VpsPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            p.SetParent(parent, false);
            MenuStyle071.Place(p, 0, 0, 941, 576);

            Line(sc, p, "VpsTitle", sc.Tx("Canlı VPS / Barındırma (IaaS)", "Live VPS / Hosting (IaaS)"), 26, 10, 620, 40, 27, MenuStyle071.Ink);
            Line(sc, p, "VpsIntro", sc.Tx("Sistem odasındaki boş fiziksel kapasiteyi işletmelere kirala. Her kiracı gerçek yuva ve ısı üretir.", "Rent spare physical server room capacity to businesses. Each tenant consumes real slots and adds heat."), 26, 56, 888, 24, 15, MenuStyle071.Muted);

            string zone = d.GetString("zone", "cool");
            Color tempColor = zone == "hot" ? Danger : (zone == "warm" ? MenuStyle071.Gold : Sea);
            int freeSlots = d.GetInt("free_slots", 0);
            int heatUnits = d.GetInt("heat_units", 0);
            var tenants = d.GetList("tenants");
            var offers = d.GetList("offers");

            var kpis = new (string Id, string Title, string Value, string Hint, Color Col)[]
            {
                ("VpsFreeSlots", sc.Tx("Boş Fiziksel Kapasite", "Free Physical Capacity"),
                    string.Format(sc.Tx("{0} yuva", "{0} slots"), freeSlots),
                    string.Format(sc.Tx("Kabin: {0} · {1:F1} °C", "Racks: {0} · {1:F1} °C"), d.GetInt("racks", 0), d.GetDouble("temperature", 22.0)),
                    freeSlots > 0 ? Sea : MenuStyle071.Gold),
                ("VpsActiveCount", sc.Tx("Aktif Kiracılar", "Active Tenants"),
                    string.Format(sc.Tx("{0} kiracı", "{0} tenants"), tenants.Count),
                    string.Format(sc.Tx("Kullanılan: {0} yuva · Isı +{1}", "Used: {0} slots · Heat +{1}"), d.GetInt("used_slots", 0), heatUnits),
                    heatUnits < 4 ? MenuStyle071.Ink : tempColor),
                ("VpsDailyRevenue", sc.Tx("Günlük IaaS Geliri", "Daily IaaS Revenue"),
                    string.Format(sc.Tx("${0} / gün", "${0} / day"), d.GetInt("daily_revenue", 0)),
                    string.Format(sc.Tx("Son kapanış: ${0}", "Last close: ${0}"), d.GetInt("last_gross", 0)),
                    MenuStyle071.Lime),
            };
            for (int i = 0; i < kpis.Length; i++)
            {
                var k = kpis[i];
                var tile = MenuStyle071.Surface(p, 26 + i * 300, 84, 288, 86, Card);
                Line(sc, tile, k.Id + "Title", k.Title, 14, 6, 260, 22, 14, Sea);
                Line(sc, tile, k.Id, k.Value, 14, 28, 260, 32, 24, k.Col);
                Line(sc, tile, k.Id + "Hint", k.Hint, 14, 62, 260, 20, 13, MenuStyle071.Muted);
            }

            // Left panel: Offers
            var offerBox = MenuStyle071.Surface(p, 26, 182, 436, 336, Card);
            offerBox.name = "VpsOffersCard";
            Line(sc, offerBox, "VpsOffersHeader", sc.Tx("Günlük VPS Teklifleri", "Daily VPS Offers"), 14, 8, 408, 26, 18, MenuStyle071.Ink);
            var offerRows = MakeList(offerBox, "VpsOffersList", 12, 40, 412, 286);
            if (!d.GetBool("has_rack", false))
            {
                var empty = MakeRow(offerRows, 76);
                Line(sc, empty, "VpsNoRackHint", sc.Tx("VPS kiralamak için önce kabin ekle.", "Add a server rack first to rent VPS."), 12, 22, 388, 30, 15, MenuStyle071.Gold);
            }
            else if (offers.Count == 0)
            {
                var empty = MakeRow(offerRows, 64);
                Line(sc, empty, "VpsOffersEmpty", sc.Tx("Bugün için açık VPS teklifi kalmadı.", "No open VPS offers remaining today."), 12, 18, 388, 28, 15, MenuStyle071.Muted);
            }
            else
            {
                for (int i = 0; i < offers.Count; i++)
                {
                    if (!(offers[i] is Dictionary<string, object> o)) continue;
                    var card = MakeRow(offerRows, 88);
                    string title = sc.Tx(o.GetString("title_tr", ""), o.GetString("title_en", ""));
                    bool eligible = o.GetBool("eligible", false);
                    Line(sc, card, $"VpsOfferName{i}", o.GetString("name", ""), 12, 5, 250, 24, 15, MenuStyle071.Ink);
                    Line(sc, card, $"VpsOfferFee{i}", string.Format(sc.Tx("${0}/gün", "${0}/day"), o.GetInt("daily_fee", 0)), 266, 5, 134, 24, 16, MenuStyle071.Lime, TextAlignmentOptions.Right);
                    Line(sc, card, $"VpsOfferMeta{i}", string.Format(sc.Tx("{0} · {1} yuva · Isı +{2}", "{0} · {1} slots · Heat +{2}"), title, o.GetInt("slots", 1), o.GetInt("heat", 1)), 12, 29, 388, 20, 13, eligible ? Sea : MenuStyle071.Gold);

                    string capId = o.GetString("id", ""), tier = o.GetString("tier", i.ToString());
                    var acceptBtn = Btn(sc, card, $"VpsAccept_{tier}", sc.Tx("Kirala", "Rent out"), () => Accept(sc, capId), 12, 51, 210, 30, eligible);
                    acceptBtn.interactable = eligible;
                    Btn(sc, card, $"VpsDecline_{tier}", sc.Tx("Reddet", "Decline"), () => Decline(sc, capId), 230, 51, 170, 30);
                }
            }

            // Right panel: Active tenants
            var tenantBox = MenuStyle071.Surface(p, 478, 182, 436, 336, Card);
            tenantBox.name = "VpsTenantsCard";
            Line(sc, tenantBox, "VpsTenantsHeader", sc.Tx("Aktif Kiracılar", "Active Tenants"), 14, 8, 408, 26, 18, MenuStyle071.Ink);
            var tenantRows = MakeList(tenantBox, "VpsTenantsList", 12, 40, 412, 286);
            if (tenants.Count == 0)
            {
                var empty = MakeRow(tenantRows, 64);
                Line(sc, empty, "VpsTenantsEmpty", sc.Tx("Henüz aktif VPS kiracısı yok.", "No active VPS tenants yet."), 12, 18, 388, 28, 15, MenuStyle071.Muted);
            }
            else
            {
                int today = sc.Sim.Day;
                for (int i = 0; i < tenants.Count; i++)
                {
                    if (!(tenants[i] is Dictionary<string, object> t)) continue;
                    var card = MakeRow(tenantRows, 80);
                    string billTxt = t.GetInt("joined", today) >= today ? sc.Tx("Yarın faturalanır", "Bills tomorrow") : sc.Tx("Bugün tahsil edilir", "Bills today");
                    Line(sc, card, $"VpsTenantName{i}", t.GetString("name", ""), 12, 6, 250, 24, 15, MenuStyle071.Ink);
                    Line(sc, card, $"VpsTenantFee{i}", string.Format(sc.Tx("${0}/gün", "${0}/day"), t.GetInt("daily_fee", 0)), 266, 6, 134, 24, 16, MenuStyle071.Lime, TextAlignmentOptions.Right);
                    Line(sc, card, $"VpsTenantMeta{i}", string.Format(sc.Tx("{0} yuva · Isı +{1} · {2}", "{0} slots · Heat +{1} · {2}"), t.GetInt("slots", 1), t.GetInt("heat", 1), billTxt), 12, 30, 258, 20, 13, MenuStyle071.Muted);

                    string capTid = t.GetString("id", "");
                    Btn(sc, card, $"VpsRelease{i}", sc.Tx("Bırak", "Release"), () => Release(sc, capTid), 278, 34, 122, 32);
                }
            }

            string note = sc.ManagementMenu.SubscriberNote ?? "";
            Line(sc, p, "VpsFeedback",
                !string.IsNullOrEmpty(note) ? note : sc.Tx("Yeni kiracılar ilk tam hizmet gününden itibaren günlük IaaS geliri üretir.", "New tenants generate daily IaaS revenue starting from their first full service day."),
                26, 530, 888, 28, 15, !string.IsNullOrEmpty(note) ? MenuStyle071.Gold : MenuStyle071.Muted);
        }
    }
}
