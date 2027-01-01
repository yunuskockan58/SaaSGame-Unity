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
    /// Marketing channel selector, market conditions, and rival drama/poaching panel.
    /// </summary>
    public static class MarketingPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["none"] = "Kampanya kapalı",
            ["content"] = "Organik içerik",
            ["enterprise"] = "Kurumsal kampanya",
            ["referral"] = "Referans programı",
        };

        private static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["none"] = "Organik başvurular değişmez; kampanya gideri yok.",
            ["content"] = "Randevu için talep yaratır; uzman daha nitelikli fırsat getirir.",
            ["enterprise"] = "Pro ve DB + SLA hedefler. Güven 70 altı veya dolu kapasite verimi düşürür.",
            ["referral"] = "Güven 75+ ve memnun aboneler gerekir; yeni fırsatlar yüksek memnuniyetle başlar.",
        };

        private static readonly Dictionary<string, string> Markets = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["calm"] = "Dengeli pazar",
            ["price_war"] = "Fiyat kırımı",
            ["reliability_push"] = "Güvenilirlik kampanyası",
        };

        private static readonly Dictionary<string, string> Effects = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["calm"] = "Olağan talep. Fiyat ve hizmet düzeyine göre kanal seç.",
            ["price_war"] = "Premium fiyat baskı altında. Ölçülü fiyat, satış uzmanı veya 80+ güven avantaj sağlar.",
            ["reliability_push"] = "Kurumsal ilgiyi yüksek memnuniyet veya yedekleme + çoklu bölge korur.",
        };

        private static readonly Dictionary<string, string> Reasons = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["time"] = "09:00–09:30 dışında",
            ["decided"] = "Bugün seçim yapıldı",
            ["cash"] = "Kasa yetersiz",
            ["unavailable"] = "Canlı ürün gerekli",
        };

        public static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int sizePx, Color color)
            => SubscriberPanel.Line(sc, p, id, t, x, y, w, h, sizePx, color);

        public static void Choose(Menu080 sc, string id)
        {
            MarketingSales.Choose(sc.Sim.State, id);
            sc.Refresh();
        }

        private static string Totals(Menu080 sc, List<object> leads)
        {
            int booking = 0, db = 0;
            for (int i = 0; i < leads.Count; i++)
            {
                if (!(leads[i] is Dictionary<string, object> lead)) continue;
                string kind = lead.GetString("kind", "");
                if (kind == "db") db++;
                else if (kind == "booking") booking++;
            }
            return sc.Own(FormatPrintf(DisplayText.L("%d Randevu · %d Yönetilen DB"), booking, db));
        }

        private static string FormatPrintf(string fmt, params object[] args)
        {
            int idx = 0;
            return System.Text.RegularExpressions.Regex.Replace(fmt ?? "", @"%[ds]", m => idx < args.Length ? (args[idx++]?.ToString() ?? "") : m.Value);
        }

        private static void Seize(Menu080 sc, int window)
        {
            MarketingSales.Seize(sc.Sim.State, window);
            sc.Refresh();
        }

        private static void Poach(Menu080 sc, string decision)
        {
            RivalDrama.ResolvePoach(sc.Sim.State, decision);
            sc.Refresh();
        }

        private static string DaysLeft(int n) => n == 1 ? DisplayText.L("Son gün") : DisplayText.L("%d gün kaldı").Replace("%d", n.ToString());

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);

        private static void DrawRival(Menu080 sc, Transform page, Dictionary<string, object> r, bool swift)
        {
            string tag = swift ? "Swift" : "Han";
            bool outage = r.GetString("outage", "") == (swift ? "swift" : "han");
            int days = r.GetInt(swift ? "price_days" : "sla_days", 0);
            int loss = r.GetInt(swift ? "price_loss" : "sla_loss", 0);
            string brand = swift ? DisplayText.L("HızBulut") : "BulutHan";
            string status = DisplayText.L(swift ? "Fiyat kırıyor" : "SLA baskısı");
            string effect = loss > 0 ? DisplayText.L("Memnuniyet −%d/gün").Replace("%d", loss.ToString()) : DisplayText.L("Memnuniyet korunuyor");
            Color accent = outage ? MenuStyle071.Gold : (days > 0 ? SubscriberPanel.Danger : SubscriberPanel.Sea);

            var tile = MenuStyle071.Surface(page, swift ? 476 : 25, 56, 439, 105, outage ? Hex("#E8DEC1") : MenuStyle071.WorkCard);
            tile.name = "Rival" + tag;

            string state = outage
                ? $"{DisplayText.L("Kesintide!")} · {DaysLeft(r.GetInt("days", 1))}"
                : (days > 0 ? $"{status} · {DaysLeft(days)}" : DisplayText.L("Sakin"));
            Line(sc, tile, tag + "Name", brand, 12, 3, 138, 28, 20, MenuStyle071.Ink);
            var title = Line(sc, tile, tag + "State", state, 150, 4, 276, 26, 16, accent);
            if (title != null) title.alignment = TextAlignmentOptions.Right;

            string segment = sc.Own(DisplayText.L(swift ? "KOBİ · Randevu ve VeriAkış" : "Kurumsal · ÖdemeKapısı ve Yönetilen DB"));
            string detail = DisplayText.L(swift ? "Düşük fiyat, daha sık kesinti" : "Yüksek güvenilirlik ve güçlü SLA");
            if (days > 0)
            {
                detail = effect;
                segment = DisplayText.L(swift ? "Dengeli veya erişilebilir fiyat baskıyı azaltır." : "80+ güven ve yedek veya koruma gerekir.");
            }
            else if (!swift && r.GetInt("feature_days", 0) > 0)
            {
                detail = string.Format(sc.Tx("Özellik duyurusu · kalite baskısı (−{0}/gün)", "Feature launch · quality pressure (−{0}/day)"), r.GetInt("feature_loss", 0));
                segment = sc.Tx("Rakip yeni özellik çıkardı; v2.0+ veya Bulut Gen 2+ korur.", "Rival shipped new features; v2.0+ or Cloud Gen 2+ protects.");
                accent = r.GetInt("feature_loss", 0) > 0 ? SubscriberPanel.Danger : SubscriberPanel.Sea;
            }

            bool claimed = r.GetBool("claimed", false);
            if (outage)
            {
                string incident = DisplayText.L(swift ? "4 saatlik kesinti" : "Bölge arızası");
                segment = days == 0 ? incident : $"{incident} · {status} · {DaysLeft(days)} · {effect}";
                if (claimed)
                {
                    detail = DisplayText.L("Bu fırsat kullanıldı") + (r.GetBool("bought_today", false) ? "  ·  " + DisplayText.L("Başvurular bugün geçerli") : "");
                }
                else
                {
                    int window = r.GetInt("window", 0);
                    int cost = r.GetInt("cost", 0);
                    bool enabled = r.GetBool("enabled", false);
                    var buy = SubscriberPanel.Btn(sc, tile, "RivalCampaign", DisplayText.L("Fırsat Kampanyası ($%d)").Replace("%d", cost.ToString()), () => Seize(sc, window), 11, 56, 246, true);
                    buy.interactable = enabled;
                    string gain = DisplayText.L("+2 başvuru · +%d güven").Replace("%d", r.GetInt("trust_gain", 0).ToString());
                    Line(sc, tile, "RivalReward", gain, 265, 54, 168, 22, 14, MenuStyle071.Lime);
                    string hint = enabled ? DisplayText.L(r.GetBool("specialist", false) ? "Satış indirimi" : "Başvurular bugün geçerli") : DisplayText.L("Kasa yetersiz");
                    Line(sc, tile, "RivalHint", hint, 265, 76, 168, 22, 13, enabled ? MenuStyle071.Muted : SubscriberPanel.Danger);
                }
            }

            Line(sc, tile, tag + "Detail", segment, 12, 31, 415, 24, 15, MenuStyle071.Ink);
            if (!outage || claimed) Line(sc, tile, tag + "Effect", detail, 12, 62, 414, 30, 16, accent);
        }

        public static void Draw(Menu080 sc, Transform parent, bool showWindow = true)
        {
            if (sc == null || parent == null) return;
            var d = MarketingSales.Snapshot(sc.Sim.State);
            var page = new GameObject("MarketingPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            page.SetParent(parent, false);
            MenuStyle071.Place(page, 0, 0, 941, 576);

            Line(sc, page, "MarketingTitle", DisplayText.L("Pazarlama ve Pazar"), 25, 9, 344, 44, 27, MenuStyle071.Ink);
            string market = d.GetString("market", "calm");
            var rivals = d.GetDict("rivals");
            DrawRival(sc, page, rivals, false);
            DrawRival(sc, page, rivals, true);

            Line(sc, page, "MarketingRival", DisplayText.L(Markets.TryGetValue(market, out var mLbl) ? mLbl : market), 26, 164, 207, 25, 16, SubscriberPanel.Sea);
            Line(sc, page, "MarketingRivalEffect", DisplayText.L(Effects.TryGetValue(market, out var eLbl) ? eLbl : ""), 238, 164, 676, 25, 14, MenuStyle071.Muted);
            if (showWindow) Line(sc, page, "MarketingWindow", DisplayText.L("Günlük kanal · 09:00–09:30"), 397, 15, 323, 31, 16, MenuStyle071.Muted);

            var channels = d.GetList("channels");
            for (int i = 0; i < channels.Count; i++)
            {
                if (channels[i] is Dictionary<string, object> ch)
                    DrawCard(sc, page, d, ch, 25 + (i % 2) * 451, 193 + (i / 2) * 124);
            }

            var panel = MenuStyle071.Surface(page, 25, 442, 890, 124, MenuStyle071.WorkCard);
            bool activeSales = d.GetBool("active_sales", false);
            string specialist = DisplayText.L(activeSales ? "Bugün satış uzmanı katkısı var" : "Bugün henüz uzman katkısı yok");
            Line(sc, panel, "MarketingSpecialist", specialist + "  ·  " + DisplayText.L("Nitelikli fırsat çalışması: %d dk").Replace("%d", d.GetInt("sales_minutes", 0).ToString()), 14, 4, 855, 26, 17, SubscriberPanel.Sea);

            var leads = d.GetList("leads");
            int salesLeads = 0;
            var oppNames = new List<string>();
            for (int i = 0; i < leads.Count; i++)
            {
                if (!(leads[i] is Dictionary<string, object> lead)) continue;
                string src = lead.GetString("source", "");
                if (src == "sales") salesLeads++;
                else if (src == "opportunity") oppNames.Add(lead.GetString("name", ""));
            }
            string sources = oppNames.Count > 0
                ? FormatPrintf(DisplayText.L("Fırsat kampanyası · %s"), string.Join(", ", oppNames))
                : FormatPrintf(DisplayText.L("Kampanyadan %d · uzmandan %d"), leads.Count - salesLeads, salesLeads);

            var poach = rivals.GetDict("poach");
            if (poach.GetString("status", "") == "pending")
            {
                int pCost = poach.GetInt("raise", 25) * 2;
                string pWho = poach.GetString("emp_name", "");
                string pRival = poach.GetString("rival", "") == "swift" ? DisplayText.L("HızBulut") : "BulutHan";
                Line(sc, panel, "MarketingPoachText",
                    string.Format(sc.Tx("{0}, {1} için teklif yaptı! Tutmak için ${2} prim öde veya ayrılmasına izin ver.", "{0} is poaching {1}! Pay ${2} retention bonus or let them leave."), pRival, pWho, pCost),
                    14, 4, 530, 26, 15, SubscriberPanel.Danger);
                var bKeep = SubscriberPanel.Btn(sc, panel, "MarketingPoachKeep", string.Format(sc.Tx("Zam & Tut (${0})", "Raise & Keep (${0})"), pCost), () => Poach(sc, "raise"), 550, 2, 175, true);
                bKeep.interactable = sc.Sim.Cash >= pCost;
                SubscriberPanel.Btn(sc, panel, "MarketingPoachDrop", sc.Tx("Ayrılmasına İzin Ver", "Let Leave"), () => Poach(sc, "decline"), 730, 2, 150);
            }

            Line(sc, panel, "MarketingCurrent", $"{DisplayText.L("Bugün gelen: %s").Replace("%s", Totals(sc, leads))}    |    {sources}", 14, 35, 855, 23, 16, MenuStyle071.Ink);
            int prevDay = d.GetInt("previous_day", 0);
            string previous = prevDay > 0
                ? FormatPrintf(DisplayText.L("Gün %d sonucu: %s"), prevDay, Totals(sc, d.GetList("previous_leads")))
                : DisplayText.L("Önceki gün: henüz sonuç yok");
            Line(sc, panel, "MarketingPrevious", previous, 14, 62, 855, 23, 16, MenuStyle071.Ink);
            Line(sc, panel, "MarketingAcceptance", DisplayText.L("Fırsat satış değildir. Başvuruları Ürün ve aboneler veya Hizmetler ve SLA ekranında değerlendir."), 14, 91, 855, 25, 15, MenuStyle071.Muted);
        }

        private static void DrawCard(Menu080 sc, Transform p, Dictionary<string, object> s, Dictionary<string, object> c, float x, float y)
        {
            string id = c.GetString("id", "none");
            string tag = Cap(id);
            string why = c.GetString("reason", "");
            bool selected = s.GetString("channel", "") == id && why == "decided";

            var tile = MenuStyle071.Surface(p, x, y, 439, 118, selected ? Hex("#CBE3D4") : SubscriberPanel.Card);
            Line(sc, tile, "MarketingName" + tag, DisplayText.L(Names.TryGetValue(id, out var nm) ? nm : id), 12, 1, 302, 26, 18, MenuStyle071.Ink);
            Line(sc, tile, "MarketingCost" + tag, DisplayText.L("$%d/gün").Replace("%d", c.GetInt("cost", 0).ToString()), 316, 2, 113, 23, 16, MenuStyle071.Gold);

            var desc = MenuStyle071.Label(tile, sc.Own(DisplayText.L(Descriptions.TryGetValue(id, out var ds) ? ds : "")), 13, MenuStyle071.Muted);
            desc.name = "MarketingDescription" + tag;
            desc.textWrappingMode = TextWrappingModes.Normal;
            MenuStyle071.Place(desc.rectTransform, 12, 29, 414, 40);

            string reason = Reasons.TryGetValue(why, out var rKey) ? DisplayText.L(rKey) : "";
            string forecast = DisplayText.L("Beklenen fırsat: %d").Replace("%d", c.GetInt("forecast_leads", 0).ToString());
            Line(sc, tile, "MarketingForecast" + tag, forecast, 12, 70, 225, 23, 15, SubscriberPanel.Sea);
            Line(sc, tile, "MarketingReason" + tag, reason, 12, 94, 225, 21, 13, MenuStyle071.Muted);

            string capId = id;
            var b = SubscriberPanel.Btn(sc, tile, "MarketingChannel" + tag, DisplayText.L(selected ? "Etkin kanal" : "Kanalı seç"), () => Choose(sc, capId), 248, 71, 178, selected);
            b.interactable = c.GetBool("enabled", false) && !selected;
        }
    }
}
