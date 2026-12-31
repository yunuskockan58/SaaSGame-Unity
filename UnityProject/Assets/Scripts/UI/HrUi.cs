using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;

namespace SaaSGame.UI
{
    /// <summary>
    /// Localized, read-only HR projections, promotion/dismissal reviews, and trait displays.
    /// Careers, eligibility, and money belong to Shift.
    /// </summary>
    public static class HrUi
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static string Title(Dictionary<string, object> e)
        {
            if (e == null) return "";
            string trait = e.GetString("trait", "");
            var entry = StaffTraits.Catalog.GetDict(trait);
            return DisplayText.L(entry.GetString("title", trait));
        }

        public static string Summary(Dictionary<string, object> e)
        {
            if (e == null) return "";
            string trait = e.GetString("trait", "");
            var entry = StaffTraits.Catalog.GetDict(trait);
            return DisplayText.L(entry.GetString("summary", ""));
        }

        public static string MentorHint(Menu080 sc, string desk)
        {
            if (sc == null || sc.Sim.Phase > 8 || sc.Crew == null) return "";
            var indices = sc.Crew.MentorsNear(sc.Data(), desk);
            if (indices.Count == 0) return "";
            string name = sc.Crew.Members[indices[0]].GetString("name", "");
            return string.Format(sc.Tx("Yakında Mentor: {0} · Başlangıç +%8", "Nearby mentor: {0} · Junior +8%"), name);
        }

        public static (string Title, string Detail, string Link, bool Warning) Effects(Menu080 sc, int i)
        {
            var crew = sc.Crew;
            var e = crew.Members[i];
            string desk = crew.StationIds[i];
            string detail = Summary(e);
            bool working = crew.AtWork(i) && !string.IsNullOrEmpty(crew.ProjectedTask(sc.Sim, i));
            bool warning = false;

            switch (e.GetString("trait", ""))
            {
                case "mentor":
                {
                    int count = 0;
                    foreach (var j in crew.NearbyMentors.Keys)
                    {
                        if (working && crew.MentorFor(j) == i && !string.IsNullOrEmpty(crew.ProjectedTask(sc.Sim, j)))
                            count++;
                    }
                    detail = count > 0
                        ? string.Format(sc.Tx("Mentorluk veriyor: {0} kişi", "Mentoring: {0}"), count)
                        : sc.Tx("Başlangıç ile aynı odada ≤ 2,4 m", "Share a room with a junior within 2.4 m");
                    break;
                }
                case "noise_sensitive":
                {
                    if (!string.IsNullOrEmpty(desk))
                    {
                        var m = WorkstationConditions.Measure(sc.Sim.State, desk);
                        string comp = m.GetString("complaint", "");
                        if (comp == "noise" || comp == "both")
                        {
                            detail = sc.Tx("Fan sesi ×1,5 · Kulaklık veya duvar önerilir", "Fan noise ×1.5 · Use headphones or walls");
                            warning = true;
                        }
                        else if (working && (m.GetDouble("noise", 0) < 0.35 || m.GetBool("headset", false)))
                        {
                            detail = sc.Tx("Sessiz masa · Konfor +3", "Quiet desk · Comfort +3");
                        }
                    }
                    break;
                }
                case "coffee_lover":
                {
                    if (!string.IsNullOrEmpty(desk) && !WorkstationConditions.Measure(sc.Sim.State, desk).GetBool("coffee_access", false))
                    {
                        detail = sc.Tx("Kahveye erişim yok · Motivasyon hedefi −3", "No coffee access · Motivation target −3");
                        warning = true;
                    }
                    break;
                }
                case "calm":
                {
                    if (working && sc.Sim.Queue > 3)
                        detail = sc.Tx("Yoğun kuyruk · Stres artışı −%35", "Busy queue · Stress gain −35%");
                    break;
                }
                case "meticulous":
                {
                    if (working)
                    {
                        bool support = crew.ProjectedTask(sc.Sim, i) == "support";
                        bool testing = sc.Sim.Phase != 8 && OfficeClock.Stage(
                            sc.Sim.State.GetDict("office").GetInt("done", 0),
                            OfficeClock.ProjectSize(sc.Sim.State),
                            OfficeClock.Edges(sc.Sim.State)) == 4;
                        if (support || testing) detail = sc.Tx("Destek/test hızı +%10", "Support/testing speed +10%");
                        else if (e.GetString("role", "") != "sales") detail = sc.Tx("Proje hızı −%4", "Project speed −4%");
                    }
                    break;
                }
            }

            int mentor = crew.MentorFor(i);
            string link = "";
            if (working && mentor >= 0 && !string.IsNullOrEmpty(crew.ProjectedTask(sc.Sim, mentor)))
                link = string.Format(sc.Tx("Mentor: {0} · Hız +%8 · Terfi +%20", "Mentor: {0} · Speed +8% · Promotion +20%"),
                    crew.Members[mentor].GetString("name", ""));
            return (Title(e), detail, link, warning);
        }

        public static string Status(string cause) => DisplayText.L(cause switch
        {
            "heat" => "Sıcaklık",
            "noise" => "Gürültü",
            "both" => "Sıcaklık ve gürültü",
            _ => "Normal",
        });

        public static string Complaint(string cause, double temp) => cause switch
        {
            "both" => DisplayText.L("Ofis çok sıcak ve gürültülü. Kabini duvarla ayıralım."),
            "heat" => string.Format(DisplayText.L("Ofis %.1f °C oldu. Klima veya ayrı bir oda gerek.").Replace("%.1f", "{0:F1}"), temp),
            "noise" => DisplayText.L("Sunucu fanı çok gürültülü, odaklanamıyorum."),
            _ => "",
        };

        public static string Metrics(double temp, double noise) => $"{temp:F1} °C  ·  {DisplayText.L("Gürültü")} {Mathf.RoundToInt((float)noise * 100f)}%";

        public static void Environment(Menu080 sc, Transform card, int i, Dictionary<string, object> row, double temp)
        {
            var line = sc.Put("", 13, 212, 834, 23, 15, MenuStyle071.Lime, card);
            line.name = $"CrewEnvironment{i}";
            line.textWrappingMode = TextWrappingModes.NoWrap;
            line.overflowMode = TextOverflowModes.Ellipsis;
            UpdateEnvironment(sc, line, row, temp);
        }

        public static void UpdateEnvironment(Menu080 sc, TextMeshProUGUI line, Dictionary<string, object> row, double temp)
        {
            if (line == null || row == null) return;
            string cause = row.GetString("cause", "");
            string text = sc.Tx("Ortam", "Environment") + "  ·  " + Status(cause);
            if (!string.IsNullOrEmpty(cause))
                text += "  ·  " + Metrics(temp, row.GetDouble("noise", 0)) + "   —   " + Complaint(cause, temp);
            line.text = text;
            line.color = !string.IsNullOrEmpty(cause) ? MenuStyle071.Gold : MenuStyle071.Lime;
        }

        public static string Role(Menu080 sc, string key) => key switch
        {
            "systems" => sc.Tx("Sistemci", "Systems"),
            "dev" => sc.Tx("Yazılımcı", "Developer"),
            "support" => sc.Tx("Destek uzmanı", "Support specialist"),
            "network" => sc.Tx("Ağ mühendisi", "Network engineer"),
            "sales" => sc.Tx("Satış uzmanı", "Sales specialist"),
            "consulting" => sc.Tx("Danışmanlık", "Consulting"),
            _ => key,
        };

        public static string Rank(Menu080 sc, string key) => key switch
        {
            "junior" => sc.Tx("Başlangıç", "Junior"),
            "mid" => sc.Tx("Orta", "Mid-level"),
            "senior" => sc.Tx("Kıdemli", "Senior"),
            "lead" => sc.Tx("Lider", "Lead"),
            _ => key,
        };

        public static string Parts(Menu080 sc, string job, string band)
        {
            var list = new List<string>();
            var thresholds = StaffExpectations.Requirements(job, band);
            foreach (var kv in thresholds)
                list.Add($"{sc.ProductName(kv.Key)} {kv.Value + 1}");
            return string.Join(", ", list);
        }

        public static Dictionary<string, object> Employee(Menu080 sc, string id)
        {
            foreach (var p in sc.Sim.Employees())
            {
                if (p != null && p.GetString("id", "") == id) return p;
            }
            return new Dictionary<string, object>();
        }

        public static void Review(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            bool promote = sc.ConfirmAction.StartsWith("hr_promote:", StringComparison.Ordinal);
            int sep = sc.ConfirmAction.IndexOf(':');
            string id = sep >= 0 ? sc.ConfirmAction.Substring(sep + 1) : "";
            var q = sc.Sim.HrPreview(id);
            var e = Employee(sc, id);

            var bg = UiHelpers.CreatePanel("HrScrim", sc.Paper, Hex("#1E293B66"));
            bg.GetComponent<Image>().raycastTarget = true;
            MenuStyle071.Place(bg, 0, 0, 1280, 720);

            var card = MenuStyle071.Surface(sc.Paper, 300, 150, 680, 420, Hex("#D8E0EAF5"));
            card.name = "HrReview";

            string title = promote ? sc.Tx("Terfi değerlendirmesi", "Promotion review") : sc.Tx("İşten ayrılış", "Dismissal review");
            sc.Put(title, 26, 18, 623, 42, 27, MenuStyle071.Ink, card);

            bool canAct = false;
            if (q.Count > 0 && e.Count > 0)
            {
                string empRole = e.GetString("role", "");
                sc.Put($"{e.GetString("name", "")}   ·   {Role(sc, empRole)}", 26, 66, 628, 34, 21, MenuStyle071.Ink, card);
                if (promote)
                {
                    string curRankKey = q.GetString("rank", "junior");
                    string nextRankKey = q.GetString("next_rank", "mid");
                    sc.Put($"{Rank(sc, curRankKey)}   →   {Rank(sc, nextRankKey)}", 26, 110, 625, 30, 19, MenuStyle071.Lime, card);
                    sc.Put(string.Format(
                        sc.Tx("Günlük maaş: ${0} → ${1}    ·    Temel hız: ×{2:F2} → ×{3:F2}",
                              "Daily wage: ${0} → ${1}    ·    Base speed: ×{2:F2} → ×{3:F2}"),
                        q.GetInt("wage", 0), q.GetInt("next_wage", 0), q.GetDouble("rate", 1.0), q.GetDouble("next_rate", 1.0)),
                        26, 150, 628, 34, 18, MenuStyle071.Ink, card);
                    sc.Put(sc.Tx("Mevcut donanım beklentisi: ", "Current equipment required: ") + Parts(sc, empRole, curRankKey), 26, 195, 630, 32, 16, MenuStyle071.Muted, card);
                    sc.Put(sc.Tx("Terfi beklentisi: ", "After promotion: ") + Parts(sc, empRole, nextRankKey), 26, 230, 630, 32, 16, MenuStyle071.Ink, card);
                    sc.Put(string.Format(
                        sc.Tx("Görev günü {0}/{1}   ·   Üretken dakika {2}/{3}",
                              "Service days {0}/{1}   ·   Productive minutes {2}/{3}"),
                        q.GetInt("days", 0), q.GetInt("required_days", 0), Mathf.FloorToInt((float)q.GetDouble("minutes", 0)), q.GetInt("required_minutes", 0)),
                        26, 273, 628, 31, 17, MenuStyle071.Gold, card);

                    canAct = q.GetBool("can_promote", false);
                    string reason = canAct
                        ? sc.Tx("Koşullar tamamlandı.", "Eligible for promotion.")
                        : sc.Tx("Gün ve üretim şartları sağlanmalı.", "Service and production requirements not met.");
                    if (q.GetString("reason", "") == "book")
                        reason = sc.Tx("Dönem kapanana kadar terfi yapılamaz.", "Promotions are locked until this period closes.");
                    if (q.GetInt("level", 0) > 0)
                        reason = sc.Tx("Bu çalışan terfisinin en üst seviyesinde.", "This employee has reached the promotion cap.");
                    sc.Put(reason, 26, 308, 628, 28, 16, MenuStyle071.Muted, card);
                }
                else
                {
                    int sev = q.GetInt("severance", 0);
                    sc.Put(string.Format(sc.Tx("Tazminat: ${0}", "Severance: ${0}"), sev), 26, 113, 620, 40, 24, MenuStyle071.Gold, card);
                    sc.Put(string.Format(sc.Tx("Kasa: ${0}   ·   Günlük maaş: ${1}", "Cash on hand: ${0}   ·   Daily wage: ${1}"), sc.Sim.Cash, q.GetInt("wage", 0)), 26, 163, 626, 32, 18, MenuStyle071.Ink, card);
                    var details = sc.Put(
                        sc.Tx("Sabit ve hibrit masa atamaları kaldırılır. Ödenmemiş bordro silinmez.",
                              "Dedicated and shared desk assignments end. Outstanding payroll remains due."),
                        26, 210, 620, 58, 17, MenuStyle071.Muted, card);
                    details.textWrappingMode = TextWrappingModes.Normal;

                    canAct = q.GetBool("can_dismiss", false);
                    string result = canAct
                        ? string.Format(sc.Tx("Onay sonrası kasa: ${0}", "Cash after confirmation: ${0}"), sc.Sim.Cash - sev)
                        : sc.Tx("Tazminat için kasa yetersiz. İşlem yapılmaz.", "Insufficient cash for severance. No change will be made.");
                    if (!canAct && q.GetString("reason", "") == "on_call")
                        result = sc.Tx("Bu kişi nöbetteki son uzman. Nöbet bittikten sonra tekrar deneyin.", "Last specialist on call. Review dismissal after the on-call shift.");
                    if (!canAct && q.GetString("reason", "") == "book")
                        result = sc.Tx("Bu dönemde ekip sabit. Dönem sonunu bekleyin.", "Roster locked for this period. Wait until it ends.");
                    sc.Put(result, 26, 282, 628, 48, 17, MenuStyle071.Gold, card);
                }
            }
            else
            {
                sc.Put(sc.Tx("Çalışan artık ekipte değil.", "Employee is no longer on this team."), 26, 106, 628, 43, 18, MenuStyle071.Gold, card);
            }

            var cancel = sc.Btn("HrCancel", sc.Tx("Vazgeç", "Cancel"), () => sc.ConfirmAsk(""), 26, 347, 296, 49, true, card);
            var yes = sc.Btn("HrConfirm", promote ? sc.Tx("Terfiyi onayla", "Confirm promotion") : sc.Tx("İşten çıkarmayı onayla", "Confirm dismissal"), () => sc.ConfirmYes(), 336, 347, 318, 49, false, card);
            yes.interactable = canAct;
            cancel.Select();
        }

        public static void Commit(Menu080 sc)
        {
            string action = sc.ConfirmAction;
            int sep = action.IndexOf(':');
            string id = sep >= 0 ? action.Substring(sep + 1) : "";
            bool promoting = action.StartsWith("hr_promote:", StringComparison.Ordinal);
            var e = Employee(sc, id);
            bool ok = promoting ? sc.Sim.Promote(id) : sc.Sim.Dismiss(id);
            sc.ConfirmAction = "";
            if (ok)
            {
                sc.Quick.Clear();
                sc.SelectedItem = "";
                sc.ManagementMenu.Planner.PersonId = "";
                sc.ManagementMenu.Message = e.GetString("name", "") + " · " + (promoting ? sc.Tx("Terfi uygulandı", "Promotion recorded") : sc.Tx("İşten ayrıldı", "Dismissal recorded"));
            }
            else
            {
                sc.ManagementMenu.Message = sc.Tx("Koşullar değişti. İşlem yapılmadı.", "Conditions changed. Nothing was applied.");
            }
            sc.Refresh();
        }
    }
}
