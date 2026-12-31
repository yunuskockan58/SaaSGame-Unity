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
    /// Modal overlay card presenting pending company events and decision choices.
    /// </summary>
    public static class CompanyEventCard
    {
        public static readonly Dictionary<string, string[]> Kinds = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["wave"] = new[] { "Beklenen ağ yoğunluğu başladı", "Forecast traffic surge has arrived", "Önceden duyurulan trafik dalgası şimdi hizmetlerine ulaştı.", "The traffic surge from the forecast has reached your services." },
            ["traffic"] = new[] { "Ani trafik dalgası", "Traffic surge", "Bir müşteri uygulamasına normalden fazla istek geliyor.", "A customer's app is receiving more requests than usual." },
            ["audit"] = new[] { "Yedek denetimi", "Backup audit", "Bir müşteri, verilerinin geri yüklenebildiğini doğrulamanı istiyor.", "A client wants proof that its data can be restored." },
            ["hardware"] = new[] { "Fırsat donanım teklifi", "Hardware offer", "Tedarikçin üst seviye bir monitörü indirimli sunuyor.", "Your supplier is offering a discounted monitor upgrade." },
            ["rival"] = new[] { "BulutHan kampanyası", "BulutHan campaign", "Rakibin, abonelerine geçiş indirimi teklif ediyor.", "A rival is offering your subscribers a switching discount." },
            ["energy"] = new[] { "Enerji tarifesi arttı", "Energy tariff increase", "Bugünkü işletme maliyetini karşıla veya güç tüketimini azalt.", "Cover today's higher operating cost or reduce power use." },
            ["community"] = new[] { "Teknoloji topluluğundan davet", "Local tech meetup", "Yerel teknoloji topluluğu kurucuyu kısa bir konuşmaya davet etti.", "The local tech community has invited the founder to give a short talk." },
        };

        public static readonly Dictionary<string, string[]> Options = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["shielded"] = new[] { "Kalkan raporunu onayla", "Acknowledge shield report", "Kalkan yükü karşıladı. Ek kuyruk ve güven kaybı yok.", "The shield handled this surge. No added backlog or loss of trust." },
            ["intervene"] = new[] { "Ağ uzmanını görevlendir", "Assign the network specialist", "Uzman bu dalgayı karşılar. Ek kuyruk ve güven kaybı yok.", "Your specialist handles this surge. No added backlog or loss of trust." },
            ["exposed"] = new[] { "Yoğunluk raporunu al", "Acknowledge the surge", "Kalkan ve aktif ağ uzmanı yok: destek +5, güven −3. SLA riski artar.", "No shield or active network specialist: backlog +5, trust −3. SLA exposure increases." },
            ["rent"] = new[] { "Geçici kapasite kirala", "Rent temporary capacity", "−$85 · Güven +3 · Ek destek talebi yok", "−$85 · Trust +3 · No extra support requests" },
            ["team"] = new[] { "Mevcut ekiple karşıla", "Handle with the current team", "$0 · Destek kuyruğu +3 · Aktif ekip stresi +6", "$0 · Support queue +3 · Active team stress +6" },
            ["expert"] = new[] { "Uzmanla trafiği düzenle", "Optimize traffic with a specialist", "$0 · Destek kuyruğu +1 · Güven +2", "$0 · Support queue +1 · Trust +2" },
            ["pass"] = new[] { "Denetimi tamamla", "Complete audit", "+$180 · Güven +4", "+$180 · Trust +4" },
            ["prepare"] = new[] { "Yedeklemeyi hazırla", "Set up backups", "−$80 · Yedek seviyesi 0 → 1 · Güven +2", "−$80 · Backup level 0 → 1 · Trust +2" },
            ["defer"] = new[] { "Denetimi ertele", "Defer audit", "$0 · Güven −3", "$0 · Trust −3" },
            ["buy"] = new[] { "İndirimli monitörü al", "Buy discounted monitor", "−$81 · Depoya: 1 adet seviye 2 monitör", "−$81 · Inventory: one tier 2 monitor" },
            ["skip"] = new[] { "Nakdi koru", "Keep the cash", "$0 · Envanter değişmez", "$0 · Inventory unchanged" },
            ["loyalty"] = new[] { "Sadakat desteği ver", "Offer a loyalty benefit", "−$60 · Her aktif abonede memnuniyet +6 · Güven +2", "−$60 · Satisfaction +6 per active subscriber · Trust +2" },
            ["hold"] = new[] { "Mevcut düzende kal", "Stay the course", "$0 · Her aktif abonede memnuniyet −5", "$0 · Satisfaction −5 per active subscriber" },
            ["pay"] = new[] { "Tarife farkını öde", "Pay the surcharge", "−$45 · Üretim hızı değişmez", "−$45 · Production speed unchanged" },
            ["save"] = new[] { "Güç tasarrufuna geç", "Use power saving", "$0 · Yalnızca bugün üretim hızı −%6", "$0 · Production speed −6% today only" },
            ["speak"] = new[] { "Kısa konuşma yap", "Give a short talk", "$0 · Güven +5 · Kurucu zamanı −1 saat", "$0 · Trust +5 · Founder time −1 hour" },
            ["focus"] = new[] { "Ofiste kal", "Stay in the office", "$0 · Kurucu zamanı ve stres değişmez", "$0 · Founder time and stress unchanged" },
        };

        public static string Title(Menu080 sc, string kind)
        {
            var k = Kinds[kind];
            return sc.Tx(k[0], k[1]);
        }

        public static string[] Option(Menu080 sc, string kind, string id)
        {
            var o = Options[id];
            return new[] { sc.Tx(o[0], o[1]), sc.Tx(o[2], o[3]) };
        }

        public static void Draw(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            var pending = sc.Sim.State.GetDict("company_events").GetDict("pending");
            if (pending.Count == 0 || sc.Stage != "play") return;

            var bg = sc.EventHidden ? Color.clear : (ColorUtility.TryParseHtmlString("#1F243066", out var col) ? col : new Color(0.118f, 0.161f, 0.231f, 0.4f));
            var guard = UiHelpers.CreatePanel("CompanyEventOverlay", sc.Paper, bg);
            guard.GetComponent<Image>().raycastTarget = true;
            MenuStyle071.Place(guard, 0, 0, 1280, 720);

            if (sc.EventHidden)
            {
                sc.Btn("CompanyEventBadge", sc.Tx("Şirket olayı · Duraklatıldı", "Company event · Paused"), () => sc.ToggleEvent(), 482, 96, 316, 48, true, guard);
                return;
            }

            string kind = pending.GetString("kind", "");
            if (!Kinds.TryGetValue(kind, out var k)) return;

            var cardBg = ColorUtility.TryParseHtmlString("#FAFBFCF7", out var cbg) ? cbg : MenuStyle071.GlassSheet;
            var card = MenuStyle071.Surface(guard, 215, 108, 850, 500, cardBg);
            card.name = "CompanyEventCard";

            sc.Put(sc.Tx("ŞİRKET OLAYI", "COMPANY EVENT") + "   /   " + sc.Tx("Gün ", "Day ") + pending.GetInt("day", 1), 27, 20, 480, 24, 16, MenuStyle071.Gold, card);
            sc.Btn("CompanyEventDismiss", sc.Tx("Küçült", "Minimize"), () => sc.ToggleEvent(), 649, 18, 174, 39, false, card);
            sc.Put(Title(sc, kind), 27, 60, 796, 48, 28, MenuStyle071.Ink, card);
            var descLbl = sc.Put(sc.Tx(k[2], k[3]), 27, 117, 796, 44, 17, MenuStyle071.Muted, card);
            if (descLbl != null) { descLbl.textWrappingMode = TextWrappingModes.Normal; descLbl.overflowMode = TextOverflowModes.Ellipsis; }

            var choices = CompanyEvents.Choices(sc.Sim.State);
            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                string cid = c.GetString("id", "");
                if (!Options.ContainsKey(cid)) continue;
                var lines = Option(sc, kind, cid);
                if (cid == "buy")
                    lines[1] = lines[1].Replace("−$81", $"−${Math.Abs(c.GetInt("cash", 81))}");

                string reasonKey = c.GetString("reason", "");
                string reason = reasonKey switch
                {
                    "cash" => sc.Tx("Yetersiz nakit", "Insufficient cash"),
                    "specialist" => sc.Tx("Sistem/ağ uzmanı gerekli", "Systems/network specialist required"),
                    "time" => sc.Tx("Kurucunun 1 saati gerekli", "Requires one founder hour"),
                    _ => ""
                };
                bool enabled = c.GetBool("enabled", false);
                string btnText = lines[0] + (!enabled && !string.IsNullOrEmpty(reason) ? " · " + reason : "");
                string capturedId = cid;
                var b = sc.Btn($"CompanyEventOption{i}", btnText, () => sc.ResolveEvent(capturedId), 27, 168 + i * 94, 796, 44, false, card);
                b.interactable = enabled;
                sc.Put(lines[1], 42, 214 + i * 94, 765, 30, 16, MenuStyle071.Muted, card);
            }

            sc.Put(sc.Tx("Karar verilene kadar ofis saati durur.", "Office time stays paused until you decide."), 27, 463, 796, 25, 15, MenuStyle071.Muted, card);
        }
    }
}
