using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using SaaSGame.Adapters;
using Vector2 = UnityEngine.Vector2;

namespace SaaSGame.UI
{
    /// <summary>
    /// Read-only notification list shared by the HUD, department totals, and tab badges.
    /// </summary>
    public class NotificationCenter
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Glass = Hex("#FFFFFFF2");
        public static readonly Color GlassSheet = Hex("#FAFBFCF7");
        public static readonly Color GlassSoft = Hex("#F1F3F7");
        public static readonly Color Border = Hex("#DDE2EA");
        public static readonly Color Hairline = Hex("#D3D9E3");
        public static readonly Color Lip = Hex("#D3D9E3");
        public static readonly Color Head = Hex("#2F6FD0");
        public static readonly Color TextPri = Hex("#1F2430");
        public static readonly Color TextSec = Hex("#5B6475");
        public static readonly Color Amber = Hex("#78350F");
        public static readonly Color WarnBg = Hex("#E8DEC1");
        public static readonly Color WarnEdge = Hex("#CBB985");

        public bool Opened = false;
        private bool _focusPending = false;
        [NonSerialized] public Button ButtonRef;
        [NonSerialized] public List<Dictionary<string, object>> Rows = new List<Dictionary<string, object>>();
        [NonSerialized] public Dictionary<string, object> Air = new Dictionary<string, object>();
        public bool AllClear = false;

        public static void Add(List<Dictionary<string, object>> outList, string id, string route, string title, int n = 1, string detail = "", string product = "")
        {
            if (n <= 0) return;
            outList.Add(new Dictionary<string, object>
            {
                ["id"] = id,
                ["route"] = route,
                ["title"] = title,
                ["n"] = n,
                ["detail"] = detail,
                ["product"] = product,
            });
        }

        public static Dictionary<string, int> Counts(List<Dictionary<string, object>> items)
        {
            var totals = new Dictionary<string, int>(StringComparer.Ordinal);
            if (items == null) return totals;
            foreach (var item in items)
            {
                string route = item.GetString("route", "");
                if (route == "resilience") route = "datacenter";
                else if (route == "managed") route = "vps";
                totals[route] = (totals.TryGetValue(route, out var prev) ? prev : 0) + item.GetInt("n", 1);
            }
            return totals;
        }

        public static List<Dictionary<string, object>> Collect(Menu080 sc)
        {
            var s = sc.Sim;
            var st = s.State;
            var outList = new List<Dictionary<string, object>>();
            bool en = DisplayText.Locale == "en";

            if (s.Phase <= 9)
            {
                var loan = BankLoans.Snapshot(st);
                int overdue = loan.GetInt("overdue", 0);
                if (loan.GetBool("banned", false) || loan.GetBool("defaulted", false) || overdue > 0)
                {
                    string msg = overdue > 0 ? DisplayText.L("Gecikmiş Kredi: $%d").Replace("%d", overdue.ToString()) : DisplayText.L("Kredi Temerrüdü · Finans");
                    Add(outList, "LoanHUDWarning", "loans", msg);
                }

                var devices = EquipmentMaintenance.Summary(st);
                int attn = devices.GetInt("attention", 0);
                if (attn > 0)
                {
                    int fault = devices.GetInt("fault", 0);
                    string msg = fault > 0
                        ? DisplayText.L("Arıza: %d cihaz · Bakım / Tamir").Replace("%d", fault.ToString())
                        : DisplayText.L("Bakım gerekli: %d cihaz").Replace("%d", devices.GetInt("worn", 0).ToString());
                    Add(outList, "MaintenanceHUDWarning", "maintenance", msg, attn);
                }

                int year = AnnualReport.PendingYear(st);
                int due = AnnualReport.TaxDue(st);
                if (year > 0 || due > 0)
                {
                    string msg = year > 0
                        ? string.Format(sc.Tx("Yıl Sonu Bilançosu Hazır: {0}", "Year-End Report Ready: {0}"), year)
                        : string.Format(sc.Tx("Vergi Borcu: ${0} · Bilançolar", "Tax Due: ${0} · Reports"), due);
                    Add(outList, "AnnualReportHUDAlert", "annual", msg);
                }

                var macro = MacroEconomy.Snapshot(st);
                if (!macro.GetBool("is_normal", true) || macro.GetBool("forecast_active", false))
                {
                    string name = macro.GetString(en ? "label_en" : "label_tr", "");
                    if (macro.GetBool("forecast_active", false))
                        name += " → " + macro.GetString(en ? "next_label_en" : "next_label_tr", "");
                    Add(outList, "MacroClimateBadge", "finance", string.Format(sc.Tx("Makro: {0}", "Macro: {0}"), name));
                }

                if (InsolvencyTracker.Snapshot(st).GetBool("just_recovered", false))
                    Add(outList, "LiquidityRecovered", "finance", sc.Tx("Likidite toparlandı — konkordato kapandı", "Liquidity restored — insolvency cleared"));

                sc.Quick?.CollectAlerts(sc, outList);
            }

            if (s.Phase >= 8 && s.Product)
            {
                var protection = ResilienceOps.Snapshot(st);
                if (protection.GetBool("warning", false))
                {
                    string forecast = protection.GetBool("enrolled", false)
                        ? sc.Tx("Ağ Yoğunluğu Uyarısı", "Traffic surge warning")
                        : sc.Tx("Planı etkinleştirirsen: ağ yoğunluğu", "If you opt in: traffic surge");
                    Add(outList, "ResilienceHUDWarning", "resilience", $"{forecast} · {sc.Tx("Gün", "Day")} {protection.GetInt("warning_day", 1)}");
                }
            }

            if (s.Phase == 8 && s.Product)
            {
                var dc = CloudDatacenter.Snapshot(st);
                double temp = dc.GetDouble("temperature", 22.0);
                if (dc.GetInt("racks", 0) > 0 && temp >= 34.0)
                    Add(outList, "DatacenterHUDWarning", "datacenter", $"{DisplayText.L("Sunucu sıcaklığı")} · {temp:F2} °C");

                var book = SaasSubscribers.Snapshot(st);
                string bookingName = ProductPortfolioPanel.NameOf(sc, "booking") + " · ";
                Add(outList, "SaasRiskBadge", "subscribers", bookingName + sc.Tx("Abone riskte", "Subscriber at risk"), book.GetInt("risk_count", 0), "", "booking");
                Add(outList, "SaasLeadBadge", "subscribers", bookingName + sc.Tx("Yeni abone talebi", "New subscriber request"), book.GetInt("pending_count", 0), "", "booking");

                if (s.Subscribers.ContainsKey("product_portfolio"))
                {
                    foreach (var obj in ProductPortfolio.Snapshot(st).GetList("products"))
                    {
                        if (!(obj is Dictionary<string, object> prod)) continue;
                        string key = prod.GetString("id", "");
                        if (key == "booking" || !prod.GetBool("active", false)) continue;
                        string title = ProductPortfolioPanel.NameOf(sc, key) + " · ";
                        int low = 0;
                        foreach (var cObj in prod.GetList("customers"))
                        {
                            if (cObj is Dictionary<string, object> cust && cust.GetInt("satisfaction", 100) < 45) low++;
                        }
                        Add(outList, "ProductRisk" + key, "subscribers", title + DisplayText.L("Düşük abone memnuniyeti"), low,
                            DisplayText.L("Memnuniyet 45’in altında. Günlük değerlendirmede 25’in altına inen müşteri ayrılır."), key);
                        Add(outList, "ProductLead" + key, "subscribers", title + sc.Tx("Yeni abone talebi", "New subscriber request"), prod.GetList("leads").Count, "", key);
                    }
                }

                Add(outList, "ManagedLead", "managed", DisplayText.L("Yönetilen DB") + " · " + sc.Tx("Yeni abone talebi", "New subscriber request"), ManagedServices.Snapshot(st).GetList("leads").Count);

                var rival = RivalDrama.Snapshot(st);
                if (rival.GetInt("days", 0) > 0 || rival.GetInt("price_days", 0) > 0 || rival.GetInt("sla_days", 0) > 0)
                {
                    string msg = DisplayText.L("Rakip hamlesi");
                    if (rival.GetInt("days", 0) > 0)
                        msg = DisplayText.L(rival.GetBool("claimed", false) ? "Kesinti sürüyor" : "Pazar fırsatı");
                    Add(outList, "RivalBadge", "marketing", msg);
                }

                var fair = AnnualFairs.HudAlert(st);
                if (fair.Count > 0)
                {
                    string fname = fair.GetString(en ? "name_en" : "name_tr", "");
                    string msg = fair.GetString("status", "") == "active"
                        ? string.Format(sc.Tx("Aktif Fuar: {0} · Fuarlar", "Live Fair: {0} · Fairs"), fname)
                        : string.Format(sc.Tx("Yaklaşan Fuar: {0} ({1} iş günü)", "Upcoming Fair: {0} ({1} wd)"), fname, fair.GetInt("workdays_left", 0));
                    Add(outList, "FairsHUDAlert", "fairs", msg);
                }

                var tech = TechEvolution.HudAlert(st);
                if (tech.Count > 0)
                {
                    string tname = tech.GetString(en ? "name_en" : "name_tr", "");
                    string msg = tech.GetString("status", "") == "available"
                        ? string.Format(sc.Tx("Yeni Kuşak Hazır: {0} (${1})", "New Gen Ready: {0} (${1})"), tname, tech.GetInt("cost", 0))
                        : string.Format(sc.Tx("Duyuruldu: {0} ({1} gün)", "Announced: {0} ({1} d)"), tname, tech.GetInt("days_until", 0));
                    Add(outList, "TechGenHUDAlert", "tech", msg);
                }
            }

            if (s.Phase <= 8 && sc.OfficeHudRef?.Notifications != null)
            {
                var center = sc.OfficeHudRef.Notifications;
                if (center.Air.Count > 0)
                {
                    var affectedDict = center.Air.GetDict("affected");
                    if (affectedDict.Count > 0)
                    {
                        var vals = new List<Dictionary<string, object>>();
                        foreach (var v in affectedDict.Values)
                            if (v is Dictionary<string, object> vd) vals.Add(vd);
                        if (vals.Count > 0)
                        {
                            int idx = (st.GetDict("office").GetInt("day", 1) - 1) % vals.Count;
                            if (idx < 0) idx += vals.Count;
                            var row = vals[idx];
                            double clim = center.Air.GetDouble("climate", 22.0);
                            string txt = $"{row.GetString("name", "")} · {HrUi.Metrics(clim, row.GetDouble("noise", 0.0))}";
                            Add(outList, "OfficeEnvironment", "team", txt, vals.Count, HrUi.Complaint(row.GetString("cause", ""), clim));
                        }
                    }
                    else if (center.AllClear)
                    {
                        Add(outList, "OfficeEnvironment", "team", DisplayText.L("Ofis yeniden serin ve sessiz."));
                    }
                }
            }
            return outList;
        }

        private void ApplyBellStyle(bool hasItems)
        {
            if (ButtonRef == null) return;
            Color edge = (hasItems || Opened) ? WarnEdge : Lip;
            Color bg = hasItems ? WarnBg : (Opened ? Hex("#D0DAE6") : Glass);
            MenuStyle071.ApplyButtonColors(
                ButtonRef,
                bg,
                hasItems ? Hex("#EFE6CB") : Hex("#E8ECF3"),
                hasItems ? Hex("#DDD0AA") : Hex("#DCE2EC"),
                Glass,
                edge,
                hasItems ? Amber : TextPri,
                TextSec,
                13,
                true);
        }

        public void Draw(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            float bx = 1190f, by = 662f;
            var dockRt = sc.Paper.Find("OfficeDock") as RectTransform;
            if (dockRt != null)
            {
                bx = dockRt.anchoredPosition.x + dockRt.sizeDelta.x + 8f;
                by = -dockRt.anchoredPosition.y;
                if (bx + 68f > 1260f) bx = 1260f - 68f;
            }
            ButtonRef = sc.Btn("NotificationCenter", "", () => Toggle(sc), Mathf.RoundToInt(bx), Mathf.RoundToInt(by), 68, 46);
            MenuStyle071.Place(ButtonRef.GetComponent<RectTransform>(), bx, by, 68, 46);
            var tmp = ButtonRef.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.alignment = TextAlignmentOptions.Right;
                tmp.raycastTarget = false;
                tmp.rectTransform.offsetMin = new Vector2(28, 0);
                tmp.rectTransform.offsetMax = new Vector2(-12, 0);
            }
            MenuStyle071.Icon(ButtonRef.transform, "bell", 11, 14, 18, true);
            ApplyBellStyle(false);
            Rows.Clear();
            Update(sc, true);
        }

        public void Update(Menu080 sc, bool force = false)
        {
            if (ButtonRef == null || sc == null) return;
            var current = Collect(sc);
            if (!force && current.Count == Rows.Count)
            {
                bool same = true;
                for (int i = 0; i < current.Count; i++)
                {
                    if (current[i].GetString("id", "") != Rows[i].GetString("id", "") ||
                        current[i].GetInt("n", 0) != Rows[i].GetInt("n", 0) ||
                        current[i].GetString("title", "") != Rows[i].GetString("title", "") ||
                        current[i].GetString("detail", "") != Rows[i].GetString("detail", "") ||
                        current[i].GetString("product", "") != Rows[i].GetString("product", ""))
                    { same = false; break; }
                }
                if (same) return;
            }
            Rows = current;
            int total = 0;
            foreach (var item in Rows) total += item.GetInt("n", 0);
            var tmp = ButtonRef.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.text = total.ToString();
            ApplyBellStyle(total > 0);
            if (Opened && !force) DrawDrawer(sc);
        }

        public void Toggle(Menu080 sc)
        {
            Opened = !Opened;
            _focusPending = Opened;
            sc.Refresh();
        }

        public void Follow(Menu080 sc, string route, string product = "")
        {
            Opened = false;
            if (route == "subscribers" && !string.IsNullOrEmpty(product))
            {
                sc.ManagementMenu.OpenSubscribers(sc, product);
                return;
            }
            sc.ManagementMenu.OpenRoute(sc, route);
        }

        public void DrawDrawer(Menu080 sc)
        {
            if (sc == null || sc.Paper == null) return;
            var toastWrap = sc.Paper.Find("OfficeToastWrap");
            if (toastWrap != null) toastWrap.gameObject.SetActive(false);

            var old = sc.Paper.Find("NotificationDrawer");
            bool hasPreviousScroll = false;
            float previousScroll = 1f;
            if (old != null)
            {
                var oldSr = old.GetComponentInChildren<ScrollRect>(true);
                if (oldSr != null)
                {
                    hasPreviousScroll = true;
                    previousScroll = oldSr.verticalNormalizedPosition;
                }
                old.gameObject.SetActive(false);
                old.SetParent(null, false);
                NodeHelpers.SafeDestroy(old.gameObject);
            }

            float w = 496f;
            float h = Mathf.Min(462f, 72f + Mathf.Max(1, Rows.Count) * 50f);
            float x = 764f, y = 104f;
            var dockRt = sc.Paper.Find("OfficeDock") as RectTransform;
            if (dockRt != null)
            {
                float anchorRight = dockRt.anchoredPosition.x + dockRt.sizeDelta.x + 76f;
                x = Mathf.Clamp(anchorRight - w, 20f, 1260f - w);
                y = Mathf.Max(96f, (-dockRt.anchoredPosition.y) - 10f - h);
            }
            else if (sc.Paper.Find("EmergencyStrip") != null)
            {
                y = 98f;
            }

            var panel = MenuStyle071.Surface(sc.Paper, x, y, w, h, GlassSheet);
            panel.name = "NotificationDrawer";
            MenuStyle071.ApplyBoxBorder(panel.gameObject, Hairline, true);
            panel.GetComponent<Image>().raycastTarget = true;

            sc.Put(DisplayText.L("Bildirim Merkezi"), 16, 12, 350, 28, 16, TextPri, panel);
            var sep = UiHelpers.CreatePanel("Sep", panel, Border);
            sep.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(sep, 12, 48, w - 24f, 1);

            var close = sc.Btn("NotificationsClose", "×", () => Toggle(sc), Mathf.RoundToInt(w - 46), 10, 32, 30, false, panel);
            var cTmp = close.GetComponentInChildren<TextMeshProUGUI>();
            if (cTmp != null) { cTmp.alignment = TextAlignmentOptions.Center; cTmp.fontSize = 17; }
            MenuStyle071.ApplyButtonColors(close, GlassSoft, Hex("#E8ECF3"), Hex("#DCE2EC"), GlassSoft, Border, TextPri, TextSec, 17, true);

            var sr = UiHelpers.CreateScrollRect(panel, "List", 4f, null, false, true);
            MenuStyle071.Place(sr.GetComponent<RectTransform>(), 12, 56, w - 24f, h - 66f);
            var contentRt = sr.content;

            Button first = null;
            if (Rows.Count == 0)
            {
                var empty = MenuStyle071.Label(contentRt, DisplayText.L("Bekleyen bildirim yok."), 13, TextSec);
                empty.rectTransform.sizeDelta = new Vector2(452f, 28f);
            }
            else
            {
                foreach (var item in Rows)
                {
                    string route = item.GetString("route", "");
                    string product = item.GetString("product", "");
                    int n = item.GetInt("n", 1);
                    var b = UiHelpers.CreateButton(item.GetString("id", "Notif"), contentRt, item.GetString("title", ""), () => Follow(sc, route, product));
                    var le = b.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = 44f;
                    le.minHeight = 44f;
                    MenuStyle071.ApplyButtonColors(b, GlassSoft, Hex("#E8ECF3"), Hex("#D0DAE6"), GlassSoft, Border, TextPri, TextSec, 13, true);
                    var bTmp = b.GetComponentInChildren<TextMeshProUGUI>();
                    if (bTmp != null)
                    {
                        bTmp.alignment = TextAlignmentOptions.MidlineLeft;
                        bTmp.overflowMode = TextOverflowModes.Ellipsis;
                        bTmp.rectTransform.offsetMin = new Vector2(38, 0);
                        bTmp.rectTransform.offsetMax = new Vector2(-42, 0);
                    }
                    MenuStyle071.Icon(b.transform, route, 10, 12, 20, true);
                    if (n > 0)
                    {
                        var badge = UiHelpers.CreatePanel("Badge", b.transform, WarnBg);
                        badge.GetComponent<Image>().raycastTarget = false;
                        MenuStyle071.ApplyBoxBorder(badge.gameObject, WarnEdge, false);
                        MenuStyle071.Place(badge, 416, 12, 28, 20);
                        var num = MenuStyle071.Label(badge, n < 100 ? n.ToString() : "99+", 11, Amber);
                        num.raycastTarget = false;
                        num.alignment = TextAlignmentOptions.Center;
                        MenuStyle071.Place(num.rectTransform, 0, 0, 28, 20);
                    }
                    if (first == null) first = b;
                }
            }
            if (hasPreviousScroll)
            {
                Canvas.ForceUpdateCanvases();
                sr.verticalNormalizedPosition = Mathf.Clamp01(previousScroll);
            }
            if (_focusPending)
            {
                _focusPending = false;
                (first ?? close).Select();
            }
        }
    }
}
