using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Sim;

namespace SaaSGame.UI
{
    /// <summary>
    /// Service market and subscriptions layer (0.7.7): pricing tiers, quarterly leads,
    /// sales pause, sunsetting, and early termination quotes.
    /// </summary>
    public class Menu077 : Menu076
    {
        public string Account = "";
        public string MarketNote = "";

        public override void OnReady()
        {
            base.OnReady();
        }

        public override bool HostExampleAllowed(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.Contains("/pazarornekprofili/") || path.Contains("/inceleme/surum-077/"));
        }

        public override void RecoveryPage()
        {
            base.RecoveryPage();
            Btn("Market", Tx("Hizmet pazarı", "Service market"), OpenMarket, 805, 25, 377, 45, true);
        }

        public void OpenMarket()
        {
            if (!Sim.Team.ContainsKey("market") && !Sim.TeamAction("market_open")) return;
            var m = Sim.Team.GetDict("market");
            if (!m.GetDict("accounts").ContainsKey(Account))
                Account = Sim.Goal.GetString("inc_id", "");
            Nav("market");
            PositionOps();
        }

        public void SelectAccount(string id)
        {
            Account = id;
            MarketNote = "";
            Refresh();
        }

        public void Ma(string a)
        {
            var why = TeamShift.Reason(Sim.Team, Sim.Hosts, a, Sim.Cash);
            if (why == "") Sim.TeamAction(a);
            MarketNote = Word(why);
            Refresh();
        }

        public override string Word(string k)
        {
            switch (k)
            {
                case "market_closed": return Tx("Pazar kapalı", "Market closed");
                case "market_pending": return Tx("Önce feshi onayla veya iptal et", "Resolve or cancel the termination quote first");
                case "active_terms": return Tx("Aktif sözleşmeler önce sona ermeli", "Active agreements must end first");
                case "sales_paused": return Tx("Yeni satışlar durduruldu", "New sales paused");
                case "term_boundary": return Tx("Yeni müşteri dönem başında alınır", "Start new agreements at a period boundary");
                case "taken": return Tx("Bu çeyreğin müşterisi zaten işlendi", "This quarter's lead has already been handled");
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
                    if (label.text != null && label.text.EndsWith("0.7.6"))
                        label.text = label.text.Substring(0, label.text.Length - 5) + "0.7.7";
                }
            }
            if (Stage == "market" && Sim.Team.ContainsKey("market")) MarketPage();
        }

        public Button Mb(string id, string label, string act, int x, int y, int w, Transform p, bool hot = false)
        {
            return Btn(id, label, () => Ma(act), x, y, w, 39, hot, p);
        }

        public virtual void MarketPage()
        {
            var s = Sim.Team.GetDict("market");
            var q = ServiceMarket.Q(s);
            var p = MenuStyle071.Surface(Paper, 15, 15, 753, 680, new Color(0.06f, 0.15f, 0.19f, 0.96f));
            Put(Tx("TİCARET / ABONELİK", "COMMERCE / SUBSCRIPTIONS"), 17, 6, 716, 25, 15, MenuStyle071.Gold, p);
            Put($"{Tx("Hizmet pazarı", "Service market")}    ${Sim.Cash}", 17, 31, 716, 42, 29, MenuStyle071.Ink, p);

            var demandKey = q.GetString("demand", "cost");
            var demandLabel = demandKey switch
            {
                "reliability" => Tx("güvenilirlik", "reliability"),
                "growth" => Tx("büyüme", "growth"),
                "budget" => Tx("bütçe", "budget"),
                _ => Tx("maliyet", "cost"),
            };
            var periodHours = ServiceMarket.C().GetInt("period_hours", 8);
            Put($"{q.GetString("name", "")} · {Tx("Talep", "Demand")}: {demandLabel} · {Tx("Rakip fiyat / SLA", "Rival price / SLA")} ${q.GetInt("rival_price", 0)} / {q.GetInt("rival_service", 0)} · {Tx("Enerji", "Energy")} {q.GetInt("power_index", 100)}%", 17, 77, 716, 30, 17, MenuStyle071.Muted, p);
            Put($"{Tx("Dönem", "Period")} {s.GetInt("period", 0) + 1} · {Tx("Saat", "Hour")} {s.GetInt("hour", 0) % periodHours}/{periodHours} · {Tx("İtibar cezası", "Reputation loss")} −{Mathf.Abs(s.GetInt("goodwill", 0))}", 17, 107, 716, 28, 17, MenuStyle071.Gold, p);

            var accounts = s.GetDict("accounts");
            var shown = accounts.Keys.Where(id => accounts.GetDict(id).GetString("status", "") == "active" || id == Account).Take(4).ToList();
            var y = 140;
            foreach (var id in shown)
            {
                var acc = accounts.GetDict(id);
                var st = acc.GetString("status", "active");
                var stLabel = st switch
                {
                    "cancelled" => Tx("Feshedildi", "Terminated"),
                    "churned" => Tx("Rakibe gitti", "Lost renewal"),
                    "ended" => Tx("Sözleşme bitti", "Term expired"),
                    "pilot_failed" => Tx("Pilot ölçütü tutmadı", "Pilot KPI missed"),
                    _ => Tx("Aktif", "Active"),
                };
                var cid = id;
                Btn(cid + "Account", $"{cid} · {stLabel}", () => SelectAccount(cid), 17, y, 308, 32, cid == Account, p);
                Put($"{Tx("Kalan", "Left")} {acc.GetInt("remaining", 0)} · ${acc.GetInt("fee", 0)} · {Tx("Destek", "Support")} {acc.GetInt("support", 0)}", 336, y, 395, 32, 16, MenuStyle071.Ink, p);
                y += 34;
            }

            if (accounts.ContainsKey(Account))
            {
                var a = accounts.GetDict(Account);
                var last = a.GetDict("last");
                Put($"{Tx("Tahsilat", "Income")}  ${last.GetInt("income", 0)}   {Tx("Maliyet", "Cost")}  ${last.GetInt("cost", 0)}   {Tx("Marj", "Margin")}  ${last.GetInt("margin", 0)}   {Tx("SLA", "Service")}  {last.GetInt("quality", 0)}%", 17, 281, 716, 36, 19, MenuStyle071.Gold, p);
                if (a.GetString("status", "") == "active")
                {
                    string[] tiers = { "low", "standard", "premium" };
                    int[] deltas = { -30, 0, 25 };
                    string[] labels = { Tx("İndirim", "Discount"), Tx("Standart", "Standard"), Tx("Premium", "Premium") };
                    for (var i = 0; i < 3; i++)
                    {
                        var price = a.GetInt("fee", 0) + deltas[i];
                        Mb(tiers[i], $"{labels[i]} ${price}", $"market_price|{Account}|{tiers[i]}", 17 + 239 * i, 321, 225, p, price == a.GetInt("offer", 0));
                    }
                }
            }

            var lead = ServiceMarket.Lead(s);
            var saleState = s.GetBool("closed", false) ? Tx("Kapalı", "Closed")
                : s.GetBool("sales_paused", false) ? Tx("Duraklatıldı", "Paused")
                : Tx("Açık", "Open");
            Put($"{Tx("Yeni satış: ", "New sales: ")}{saleState} · {Tx("Çeyrek adayı", "Quarter lead")} ${lead.GetInt("fee", 0)}", 17, 363, 710, 30, 17, MenuStyle071.Ink, p);
            Mb("LeadAnnex", Tx("Yeni müşteri → ANNEX", "Sign new lead → ANNEX"), "market_accept|annex", 17, 401, 232, p);
            Mb("LeadRack", Tx("Yeni müşteri → RACK", "Sign new lead → RACK"), "market_accept|rack", 258, 401, 232, p);
            Mb("Pause", Tx("Yeni satışı durdur/aç", "Toggle new sales"), "market_pause", 499, 401, 232, p);
            Mb("Sunset", Tx("Dönem sonu kapat", "End after term"), "market_sunset", 17, 445, 232, p);
            Mb("Early", Tx("Erken fesih teklifi", "Quote termination"), "market_request|" + Account, 258, 445, 232, p);
            Mb("CloseProduct", Tx("Ürünü kapat", "Close product"), "market_close", 499, 445, 232, p);

            var pending = s.GetString("pending", "");
            if (pending != "")
            {
                Put($"{Tx("Erken fesih bedeli", "Early termination fee")}  ${ServiceMarket.Early(s, pending)}  ·  {Tx("İtibar", "Reputation")} -{ServiceMarket.C().GetDict("terms").GetInt("early_reputation", 0)}", 17, 499, 379, 34, 18, MenuStyle071.Gold, p);
                Mb("ConfirmTerm", Tx("Onayla", "Confirm"), "market_confirm", 412, 495, 153, p, true);
                Mb("CancelTerm", Tx("Vazgeç", "Cancel"), "market_cancel", 578, 495, 153, p);
            }
            else Put(MarketNote, 17, 498, 715, 33, 18, MenuStyle071.Gold, p);

            Put(Tx("İtibar kaybı, yeni müşteri fiyatını ve yenileme tavanını düşürür.", "Reputation loss lowers the lead quote and renewal ceiling."), 17, 575, 711, 18, 13, MenuStyle071.Muted, p);
            Put($"{Tx("Toplam tahsilat", "Collected total")}  ${s.GetInt("revenue", 0)} · {Tx("Ölçülen ek işletim gideri", "Measured operating cost")}  ${s.GetInt("operator_cost", 0)}", 17, 545, 711, 28, 15, MenuStyle071.Muted, p);
            Mb("MarketHour", Tx("1 saat hizmet işlet", "Run one service hour"), "tick", 17, 597, 232, p, true);
            Btn("SaveMarket", Tx("Kaydet", "Save"), SaveGame, 258, 597, 232, 39, false, p);
            Btn("MarketTech", Tx("Altyapıya dön", "Back to infrastructure"), OpenRecovery, 499, 597, 232, 39, false, p);
        }
    }
}
