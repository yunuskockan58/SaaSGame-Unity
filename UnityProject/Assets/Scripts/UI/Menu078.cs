using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// Technology Expo 2027 layer (0.7.8): synthetic demo preparation, participation choice,
    /// and conditional fair pilot acceptance.
    /// </summary>
    public class Menu078 : Menu077
    {
        public string ExpoNote = "";

        public override void OnReady()
        {
            base.OnReady();
        }

        public override bool HostExampleAllowed(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.Contains("/fuarornekprofili/") || path.Contains("/inceleme/surum-078/"));
        }

        public override void MarketPage()
        {
            base.MarketPage();
            Btn("Expo", Tx("Teknoloji takvimi", "Technology calendar"), OpenExpo, 795, 25, 379, 44, true);
        }

        public void OpenExpo()
        {
            if (!Sim.Team.ContainsKey("expo") && !Sim.TeamAction("expo_open")) return;
            Nav("expo");
            PositionOps();
        }

        public void Ea(string a)
        {
            var why = TeamShift.Reason(Sim.Team, Sim.Hosts, a, Sim.Cash);
            if (why == "") Sim.TeamAction(a);
            ExpoNote = Word(why);
            Refresh();
        }

        public override string Word(string k)
        {
            switch (k)
            {
                case "expo_locked": return Tx("Fuar için hizmet pazarını aç", "Open the service market first");
                case "expo_cutoff": return Tx("Fuar tarihi geldi; kayıt kapalı", "Event arrived; registration is closed");
                case "expo_chosen": return Tx("Katılım kararı kaydedildi", "Participation choice recorded");
                case "expo_proto_needed": return Tx("Önce iki VM ile ölçülmüş v1 testi", "Complete the v1 test with two measured VMs");
                case "expo_demo_needed": return Tx("Prototip, hazır ürün ve iki bağımsız kontrol saati gerekli", "Requires prototype, ready product and two independent check hours");
                case "expo_paid_pending": return Tx("Ücretli fuar sonuçlanmadan ürünü kapatamazsın", "Resolve the paid fair before closing the product");
                case "expo_no_lead": return Tx("Alınabilir fuar pilotu yok", "No fair pilot is available");
                default: return base.Word(k);
            }
        }

        public override void Render()
        {
            base.Render();
            if (Paper != null)
            {
                foreach (var label in Paper.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (label.text != null && label.text.EndsWith("0.7.7"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + "0.7.8";
                }
            }
            if (Stage == "expo" && Sim.Team.ContainsKey("expo")) ExpoPage();
        }

        public Button Eb(string id, string t, string a, int x, int y, int w, Transform p, bool hot = false)
        {
            return Btn(id, t, () => Ea(a), x, y, w, 40, hot, p);
        }

        public void ExpoPage()
        {
            var t = Sim.Team;
            var s = t.GetDict("expo");
            var market = t.GetDict("market");
            var q = ServiceMarket.Q(market);
            var cfg = VirtualExpo.C();
            var p = MenuStyle071.Surface(Paper, 15, 15, 753, 679, new Color(0.07f, 0.17f, 0.20f, 0.96f));
            Put(Tx("TAKVİM / SANALLAŞTIRMA", "CALENDAR / VIRTUALIZATION"), 17, 6, 708, 24, 15, MenuStyle071.Gold, p);
            Put($"{Tx("Teknoloji Fuarı 2027", "Technology Expo 2027")}   ${Sim.Cash}", 17, 31, 710, 44, 28, MenuStyle071.Ink, p);
            Put(Tx("Duyuru 2027/Ç1 · Fuar 2027/Ç3", "Announced 2027/Q1 · Fair 2027/Q3"), 17, 77, 708, 33, 19, MenuStyle071.Ink, p);
            var hoursLeft = Mathf.Max(0, cfg.GetInt("cutoff_period", 0) * ServiceMarket.C().GetInt("period_hours", 8) - market.GetInt("hour", 0));
            Put($"{Tx("Şimdi", "Current")} {q.GetString("name", "")}   ·   {Tx("Fuar kapısına kalan saat", "Hours until registration closes")} {hoursLeft}", 17, 113, 710, 30, 18, MenuStyle071.Muted, p);
            Put($"{Tx("Rakip: ", "Competitor: ")}{cfg.GetDict("competitor").GetString("name", "")}  ·  {Tx("Gösterim puanı", "Presentation score")} {s.GetInt("competitor_score", 0)}", 17, 145, 710, 30, 17, MenuStyle071.Gold, p);
            Put($"{Tx("Sentetik kontrol", "Synthetic checks")}  {s.GetInt("prepared", 0)}/{cfg.GetDict("demo").GetInt("hours", 2)} · {Tx("Canlı müşteri verisi kullanılmaz.", "No live customer data used.")}", 17, 187, 710, 30, 17, MenuStyle071.Muted, p);

            Eb("ExpoPrep", Tx("VM uzmanı: kontrol", "VM engineer: assign check"), "assign|virtual|expo_check", 17, 224, 228, p);
            Eb("ExpoSupport", Tx("VM uzmanı: destek", "VM engineer: assign support"), "assign|virtual|vm_support", 255, 224, 228, p);
            Eb("ExpoClear", Tx("Görevi kaldır", "Clear assignment"), "clear|virtual", 493, 224, 228, p);
            Put(Tx("Hazırlık aynı uzman saatini kullanır; nöbet maliyeti geçerli.", "Preparation uses the same staff hour; normal on-call costs apply."), 17, 270, 709, 31, 16, MenuStyle071.Muted, p);

            Eb("ExpoSkip", Tx("Katılma · $0", "Skip · $0"), "expo_skip", 17, 316, 228, p);
            Eb("ExpoProto", string.Format(Tx("Prototip · ${0}", "Prototype · ${0}"), cfg.GetDict("prototype").GetInt("fee", 0)), "expo_try", 255, 316, 228, p);
            Eb("ExpoDemo", string.Format(Tx("Doğrulanmış demo · ${0}", "Verified demo · ${0}"), cfg.GetDict("demo").GetInt("fee", 0)), "expo_demo", 493, 316, 228, p, true);

            var statusKey = s.GetBool("settled", false) ? s.GetString("result", "") : s.GetString("decision", "");
            var statusLabel = statusKey switch
            {
                "skip" => Tx("Katılmıyor", "Skipping"),
                "prototype" => Tx("Sınırlı prototip", "Limited prototype"),
                "demo" => Tx("Doğrulanmış demo", "Verified demo"),
                "skipped" => Tx("Katılmadı · Ceza yok", "Skipped · No penalty"),
                "limited" => Tx("Sınırlı prototip · Pilot yok", "Limited prototype · No pilot"),
                "verified" => Tx("Demo doğrulandı", "Demo verified"),
                "outscored" => Tx("Demo doğrulandı · Rakip daha yüksek", "Demo verified · Competitor scored higher"),
                _ => Tx("Seçilmedi", "Undecided"),
            };
            Put($"{statusLabel}  ·  {Tx("Katılım ücreti", "Entry fee")} ${s.GetInt("fee", 0)}  ·  {Tx("Puan", "Score")} {s.GetInt("score", 0)}", 17, 369, 715, 35, 20, MenuStyle071.Gold, p);
            if (s.GetBool("lead", false))
            {
                Put(string.Format(Tx("Koşullu pilot: ilk dönemde {0}% hizmet. Hemen tahsilat yok.", "Conditional pilot: {0}% first-period service. No immediate receipt."), cfg.GetDict("pilot").GetInt("min_service", 80)), 17, 411, 714, 27, 16, MenuStyle071.Muted, p);
                Eb("ExpoAnnex", Tx("Pilot → ANNEX", "Pilot → ANNEX"), "market_fair_accept|annex", 17, 448, 343, p);
                Eb("ExpoRack", Tx("Pilot → RACK", "Pilot → RACK"), "market_fair_accept|rack", 375, 448, 346, p);
            }
            else if (s.GetBool("issued", false))
            {
                Put(Tx("Pilot önerisi işlendi, tekrar oluşturulmaz.", "Pilot lead was handled and cannot be issued again."), 17, 412, 712, 31, 17, MenuStyle071.Muted, p);
            }
            Put(ExpoNote, 17, 519, 712, 34, 18, MenuStyle071.Gold, p);
            Eb("ExpoHour", Tx("1 saat ilerlet", "Advance one hour"), "tick", 17, 596, 228, p, true);
            Btn("ExpoSave", Tx("Kaydet", "Save"), SaveGame, 255, 596, 228, 40, false, p);
            Btn("ExpoMarket", Tx("Pazara dön", "Back to market"), OpenMarket, 493, 596, 228, 40, false, p);
        }
    }
}
