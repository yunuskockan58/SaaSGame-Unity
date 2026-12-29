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
    /// Semi-transparent Annual Tech Fairs panel inside Management -> Jobs.
    /// Reads pure projections from AnnualFairs and commits explicit single-shot choices.
    /// </summary>
    public static class FairsPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#83dbc7");
        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color CardInner = MenuStyle071.WorkInset;
        public static readonly Color CardActive = Hex("#CBE3D4");
        public static readonly Color Danger = Hex("#ffab96");

        private static TextMeshProUGUI Line(
            Menu080 sc,
            Transform p,
            string id,
            string t,
            float x,
            float y,
            float w,
            float h,
            int sz,
            Color c,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var lbl = sc.ManagementMenu.BoardLine(sc, p, id, t, x, y, w, h, sz, c);
            if (lbl != null) lbl.alignment = align;
            return lbl;
        }

        private static Button CompactBtn(
            Menu080 sc,
            Transform p,
            string id,
            string t,
            Action cb,
            float x,
            float y,
            float w,
            float h,
            bool hot = false,
            int sz = 14)
        {
            var b = sc.Btn(id, t, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), hot, p);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = sz;
                var lrt = tmp.rectTransform;
                lrt.offsetMin = new Vector2(6f, 2f);
                lrt.offsetMax = new Vector2(-6f, -2f);
            }
            MenuStyle071.Place(b.GetComponent<RectTransform>(), x, y, w, h);
            return b;
        }

        private static string TierName(Menu080 sc, string tier) => tier switch
        {
            "skip" => sc.Tx("Katılma", "Skip"),
            "visit" => sc.Tx("Ziyaretçi", "Visitor"),
            "booth" => sc.Tx("Stant Aç", "Open Booth"),
            _ => tier,
        };

        private static string StatusLabel(Menu080 sc, Dictionary<string, object> entry) => entry.GetString("status", "") switch
        {
            "active" => sc.Tx("Aktif!", "Live!"),
            "upcoming" => string.Format(sc.Tx("{0} iş günü", "{0} wd left"), entry.GetInt("workdays_left", 0)),
            "decided" => TierName(sc, entry.GetString("chosen_tier", "")),
            "ended" => sc.Tx("Geçti", "Ended"),
            _ => string.Format(sc.Tx("Ç{0}", "Q{0}"), entry.GetInt("quarter", 1)),
        };

        private static Color StatusColor(string status) => status switch
        {
            "active" => MenuStyle071.Lime,
            "upcoming" => Sea,
            "decided" => MenuStyle071.Gold,
            _ => MenuStyle071.Muted,
        };

        private static void SelectFair(Menu080 sc, string fairId)
        {
            sc.ManagementMenu.SelectedFairId = fairId;
            sc.ManagementMenu.FairsNote = "";
            sc.Refresh();
        }

        private static void ChooseOption(Menu080 sc, string fairId, string tier)
        {
            var res = AnnualFairs.Choose(sc.Sim.State, fairId, tier);
            bool en = sc.Locale == "en";
            if (res.GetBool("ok", false))
            {
                var d = res.GetDict("data");
                if (tier == "skip")
                {
                    sc.ManagementMenu.FairsNote = sc.Tx("Fuar pas geçildi. Ücret ve zaman kaybı yok.", "Fair skipped. No cost or time spent.");
                }
                else
                {
                    int totalL = d.GetInt("booking_leads", 0) + d.GetInt("db_leads", 0) + d.GetInt("vps_leads", 0);
                    sc.ManagementMenu.FairsNote = string.Format(
                        sc.Tx("{0} tamamlandı · −${1} · +{2} güven · {3} sıcak fırsat ({4}g soğur).",
                              "{0} complete · −${1} · +{2} trust · {3} hot lead(s) (cools {4}d)."),
                        TierName(sc, tier), d.GetInt("cost", 0), d.GetInt("trust_gain", 0), totalL, AnnualFairs.LeadCoolDays);
                }
            }
            else
            {
                sc.ManagementMenu.FairsNote = AnnualFairs.ReasonText(res.GetString("reason", ""), en);
            }
            sc.Refresh();
        }

        private static void LeadAction(Menu080 sc, string leadId, string nextStatus)
        {
            bool en = sc.Locale == "en";
            var res = AnnualFairs.SetLeadStatus(sc.Sim.State, leadId, nextStatus);
            if (res.GetBool("ok", false))
            {
                if (nextStatus == "declined")
                    sc.ManagementMenu.FairsNote = sc.Tx("Fırsat kaldırıldı.", "Lead dismissed.");
                else if (res.GetDict("data").GetString("kind", "") == "booking")
                    sc.ManagementMenu.FairsNote = sc.Tx("Fırsat Abone paneline aktarıldı.", "Lead converted to Subscribers.");
                else
                    sc.ManagementMenu.FairsNote = sc.Tx("Fırsat görüşmeye alındı.", "Lead moved to engaged.");
            }
            else
            {
                sc.ManagementMenu.FairsNote = AnnualFairs.ReasonText(res.GetString("reason", ""), en);
            }
            sc.Refresh();
        }

        private static string DefaultSelected(Dictionary<string, object> snap)
        {
            var alert = snap.GetDict("alert");
            if (alert.Count > 0) return alert.GetString("id", "");
            var sched = snap.GetList("schedule");
            if (sched.Count > 0 && sched[0] is Dictionary<string, object> first)
                return first.GetString("id", "");
            return "";
        }

        public static void Draw(Menu080 sc, Transform main)
        {
            if (sc == null || main == null) return;
            var s = sc.Sim.State;
            bool en = sc.Locale == "en";
            var snap = AnnualFairs.Snapshot(s);
            var sched = snap.GetList("schedule");

            string selId = sc.ManagementMenu.SelectedFairId ?? "";
            Dictionary<string, object> selected = null;
            for (int i = 0; i < sched.Count; i++)
            {
                if (sched[i] is Dictionary<string, object> e && e.GetString("id", "") == selId)
                {
                    selected = e;
                    break;
                }
            }
            if (selected == null)
            {
                selId = DefaultSelected(snap);
                sc.ManagementMenu.SelectedFairId = selId;
                for (int i = 0; i < sched.Count; i++)
                {
                    if (sched[i] is Dictionary<string, object> e && e.GetString("id", "") == selId)
                    {
                        selected = e;
                        break;
                    }
                }
            }

            // Header
            Line(sc, main, "FairsTitle", sc.Tx("Teknoloji Fuarları", "Annual Tech Fairs"), 28, 12, 410, 40, 28, MenuStyle071.Ink);
            Line(sc, main, "FairsCurrentDate", OfficeClock.DateText(snap.GetInt("civil_day", 1), en), 446, 20, 266, 26, 15, Sea, TextAlignmentOptions.Right);

            // Summary strip
            var bar = MenuStyle071.Surface(main, 28, 58, 885, 40, Card);
            bar.name = "FairsSummaryBar";
            string statusSummary = sc.Tx("Aktif/yaklaşan fuar yok", "No live/upcoming fair");
            var alert = snap.GetDict("alert");
            if (alert.Count > 0)
            {
                string aname = alert.GetString(en ? "name_en" : "name_tr", "");
                if (alert.GetString("status", "") == "active")
                    statusSummary = string.Format(sc.Tx("Aktif: {0}", "Live: {0}"), aname);
                else
                    statusSummary = string.Format(sc.Tx("Yaklaşan: {0} ({1} iş günü)", "Upcoming: {0} ({1} wd)"), aname, alert.GetInt("workdays_left", 0));
            }
            bool alertActive = alert.Count > 0 && alert.GetString("status", "") == "active";
            Line(sc, bar, "FairsSumStatus", statusSummary, 14, 8, 336, 24, 14, alertActive ? MenuStyle071.Lime : Sea);
            Line(sc, bar, "FairsSumDecided", string.Format(sc.Tx("Bu yıl karar: {0}/{1}", "Decided: {0}/{1}"), snap.GetInt("decided_this_year", 0), sched.Count), 358, 8, 168, 24, 14, MenuStyle071.Ink);
            Line(sc, bar, "FairsSumCost", string.Format(sc.Tx("Fuar gideri: ${0}", "Fair spend: ${0}"), snap.GetInt("total_cost", 0)), 532, 8, 174, 24, 14, MenuStyle071.Gold);
            Line(sc, bar, "FairsSumLeads", string.Format(sc.Tx("Fırsatlar: {0}", "Leads: {0}"), snap.GetInt("total_leads", 0)), 714, 8, 156, 24, 14, MenuStyle071.Lime, TextAlignmentOptions.Right);

            // Left column: 4 seasonal fairs + history
            Line(sc, main, "FairsListHeading", sc.Tx("YILLIK FUAR TAKVİMİ", "ANNUAL SCHEDULE"), 28, 106, 290, 22, 13, Sea);
            for (int i = 0; i < sched.Count; i++)
            {
                if (!(sched[i] is Dictionary<string, object> entry)) continue;
                string fid = entry.GetString("id", "");
                bool isSel = fid == selId;
                var card = MenuStyle071.Surface(main, 28, 130 + i * 72, 290, 66, isSel ? CardActive : Card);
                card.name = $"FairCard_{fid}";
                Line(sc, card, $"FairCardName_{fid}", entry.GetString(en ? "name_en" : "name_tr", fid), 10, 6, 186, 23, 14, MenuStyle071.Ink);
                Color stCol = StatusColor(entry.GetString("status", ""));
                Line(sc, card, $"FairCardStatus_{fid}", StatusLabel(sc, entry), 198, 7, 82, 21, 12, stCol, TextAlignmentOptions.Right);
                Line(sc, card, $"FairCardDate_{fid}", AnnualFairs.DateRangeText(entry.GetInt("year", 2027), entry, en), 10, 31, 198, 22, 12, MenuStyle071.Muted);

                string capFid = fid;
                var hit = UiHelpers.CreateButton($"FairSelect_{fid}", card, "", () => SelectFair(sc, capFid));
                var hitImg = hit.GetComponent<Image>();
                if (hitImg != null) hitImg.color = Color.clear;
                MenuStyle071.Place(hit.GetComponent<RectTransform>(), 0, 0, 290, 66);
            }

            var hbox = MenuStyle071.Surface(main, 28, 422, 290, 134, CardInner);
            hbox.name = "FairsHistoryBox";
            Line(sc, hbox, "FairsHistoryTitle", sc.Tx("GEÇMİŞ KATILIMLAR", "PAST ATTENDANCE"), 12, 6, 266, 22, 12, Sea);
            var hist = snap.GetList("history");
            if (hist.Count == 0)
            {
                Line(sc, hbox, "FairsHistoryEmpty", sc.Tx("Henüz fuar kararı verilmedi.", "No fair decisions recorded yet."), 12, 34, 266, 24, 13, MenuStyle071.Muted);
            }
            else
            {
                int count = Mathf.Min(4, hist.Count);
                for (int i = 0; i < count; i++)
                {
                    if (!(hist[i] is Dictionary<string, object> rec)) continue;
                    string rfid = rec.GetString("fair_id", "");
                    var def = AnnualFairs.FairDef(rfid);
                    string fn = def.GetString(en ? "name_en" : "name_tr", rfid);
                    if (fn.Length > 14) fn = fn.Substring(0, 14);
                    string tier = rec.GetString("tier", "");
                    string txt = $"{rec.GetInt("year", 2027)} · {fn} · {TierName(sc, tier)} (−${rec.GetInt("cost", 0)})";
                    Line(sc, hbox, $"FairsHistoryRow{i}", txt, 12, 30 + i * 24, 266, 22, 12, tier != "skip" ? MenuStyle071.Ink : MenuStyle071.Muted);
                }
            }

            if (selected == null) return;

            // Right column: Selected fair detail
            var dcard = MenuStyle071.Surface(main, 330, 106, 583, 86, Card);
            dcard.name = "FairsDetailCard";
            Line(sc, dcard, "FairDetailTitle", selected.GetString(en ? "name_en" : "name_tr", ""), 16, 7, 405, 28, 20, MenuStyle071.Ink);
            Line(sc, dcard, "FairDetailStatus", StatusLabel(sc, selected), 426, 9, 142, 24, 14, StatusColor(selected.GetString("status", "")), TextAlignmentOptions.Right);
            Line(sc, dcard, "FairDetailDate", $"Q{selected.GetInt("quarter", 1)}  ·  {AnnualFairs.DateRangeText(selected.GetInt("year", 2027), selected, en)}", 16, 35, 552, 20, 13, Sea);
            Line(sc, dcard, "FairDetailDesc", selected.GetString(en ? "desc_en" : "desc_tr", ""), 16, 56, 552, 22, 13, MenuStyle071.Muted);

            // 3 participation tier cards
            var opts = selected.GetDict("options");
            int salesCnt = snap.GetInt("sales_count", 0);
            for (int i = 0; i < AnnualFairs.Tiers.Count; i++)
            {
                string tier = AnnualFairs.Tiers[i];
                var opt = opts.GetDict(tier);
                var oc = MenuStyle071.Surface(main, 330 + i * 197, 200, 189, 196, Card);
                oc.name = $"FairOptCard_{tier}";
                Line(sc, oc, $"FairOptTitle_{tier}", TierName(sc, tier), 12, 8, 165, 24, 16, MenuStyle071.Ink);
                int costVal = opt.GetInt("cost", 0);
                Line(sc, oc, $"FairOptCost_{tier}", costVal == 0 ? "$0" : $"−${costVal}", 12, 34, 165, 28, 21, costVal == 0 ? MenuStyle071.Muted : MenuStyle071.Gold);
                string timeTxt = string.Format(sc.Tx("Kurucu: {0} saat", "Founder: {0} h"), opt.GetInt("founder_hours", 0));
                if (tier == "booth") timeTxt += sc.Tx(" + ekip", " + team");
                Line(sc, oc, $"FairOptTime_{tier}", timeTxt, 12, 65, 165, 20, 13, MenuStyle071.Muted);
                int trustGain = opt.GetInt("trust_gain", 0);
                Line(sc, oc, $"FairOptTrust_{tier}", string.Format(sc.Tx("Marka güveni: +{0}", "Brand trust: +{0}"), trustGain), 12, 86, 165, 20, 13, trustGain > 0 ? MenuStyle071.Lime : MenuStyle071.Muted);

                var leadParts = new List<string>();
                if (opt.GetInt("booking_leads", 0) > 0) leadParts.Add($"{opt.GetInt("booking_leads", 0)} SaaS");
                if (opt.GetInt("db_leads", 0) > 0) leadParts.Add($"{opt.GetInt("db_leads", 0)} DB");
                if (opt.GetInt("vps_leads", 0) > 0) leadParts.Add($"{opt.GetInt("vps_leads", 0)} VPS");
                string leadsTxt = leadParts.Count == 0 ? sc.Tx("Fırsat: yok", "Leads: none") : sc.Tx("Havuz: ", "Pool: ") + string.Join(" · ", leadParts);
                Line(sc, oc, $"FairOptLeads_{tier}", leadsTxt, 10, 107, 169, 20, 12, leadParts.Count > 0 ? Sea : MenuStyle071.Muted);

                string reason = opt.GetString("reason", "");
                bool isChosen = selected.GetString("status", "") == "decided" && selected.GetString("chosen_tier", "") == tier;
                string statusLine;
                Color statusCol;
                if (isChosen)
                {
                    statusLine = sc.Tx("Seçilen katılım", "Selected option");
                    statusCol = MenuStyle071.Lime;
                }
                else if (!string.IsNullOrEmpty(reason))
                {
                    statusLine = AnnualFairs.ReasonText(reason, en);
                    statusCol = (reason == "cash" || reason == "time") ? Danger : MenuStyle071.Gold;
                }
                else if (tier == "booth")
                {
                    statusLine = salesCnt > 0 ? sc.Tx("Sales ile dönüşür", "Converts w/ Sales") : sc.Tx("Sales gerekli (5g)", "Needs Sales (5d)");
                    statusCol = salesCnt > 0 ? MenuStyle071.Lime : MenuStyle071.Gold;
                }
                else if (tier == "visit")
                {
                    statusLine = sc.Tx("5g içinde dönüşür", "5d conversion");
                    statusCol = MenuStyle071.Lime;
                }
                else
                {
                    statusLine = sc.Tx("Katılıma uygun", "Available now");
                    statusCol = MenuStyle071.Lime;
                }
                Line(sc, oc, $"FairOptReason_{tier}", statusLine, 12, 129, 165, 19, 12, statusCol);

                bool eligible = opt.GetBool("eligible", false);
                string btnLabel = TierName(sc, tier);
                if (isChosen) btnLabel = sc.Tx("Seçildi", "Chosen");
                else if (tier == "visit" && eligible) btnLabel = sc.Tx("Ziyaret et", "Visit");
                else if (tier == "booth" && eligible) btnLabel = sc.Tx("Stant aç", "Open booth");

                string capSelId = selected.GetString("id", "");
                string capTier = tier;
                var b = CompactBtn(sc, oc, $"FairChoose_{tier}", btnLabel, () => ChooseOption(sc, capSelId, capTier), 10, 152, 169, 34, eligible && tier == "booth", 13);
                b.interactable = eligible;
            }

            // Leads box
            var lbox = MenuStyle071.Surface(main, 330, 404, 583, 124, CardInner);
            lbox.name = "FairsLeadsBox";
            Line(sc, lbox, "FairsLeadsTitle", string.Format(sc.Tx("SICAK LEAD HAVUZU ({0}G SOĞUR)", "HOT LEAD POOL ({0}D COOL)"), AnnualFairs.LeadCoolDays), 14, 6, 330, 22, 12, Sea);
            string salesBadge = salesCnt > 0
                ? string.Format(sc.Tx("Satış ekibi: {0} kişi", "Sales team: {0}"), salesCnt)
                : sc.Tx("Satış yok (kısıtlı)", "No Sales (limited)");
            Line(sc, lbox, "FairsLeadsSalesInfo", salesBadge, 350, 6, 218, 22, 12, salesCnt > 0 ? MenuStyle071.Lime : MenuStyle071.Gold, TextAlignmentOptions.Right);

            var scrollGo = new GameObject("FairsLeadsScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(lbox, false);
            scrollGo.GetComponent<Image>().color = Color.clear;
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            MenuStyle071.Place(scrollRt, 10, 31, 563, 86);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = new Vector2(0f, 0f);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;

            var pLeads = snap.GetList("pipeline_leads");
            if (pLeads.Count == 0)
            {
                var empty = UiHelpers.CreateLabel("EmptyLeads", contentRt, sc.Tx("Henüz fuardan gelen sıcak fırsat yok. Stant lead'leri Sales ekibiyle dönüşür.", "No fair leads yet. Booth leads convert via your Sales team."), 12);
                empty.color = MenuStyle071.Muted;
                empty.rectTransform.sizeDelta = new Vector2(548f, 24f);
            }
            else
            {
                int sday = snap.GetInt("service_day", 1);
                int pidx = 0;
                for (int i = 0; i < pLeads.Count; i++)
                {
                    if (!(pLeads[i] is Dictionary<string, object> row)) continue;
                    var lineP = UiHelpers.CreatePanel($"FairPipeLead{pidx}", contentRt, Card);
                    MenuStyle071.ApplyBoxBorder(lineP.gameObject, Hex("#ffffff1f"), false);
                    lineP.sizeDelta = new Vector2(548f, 25f);
                    var le = lineP.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = 25f;
                    le.minHeight = 25f;

                    string kind = row.GetString("kind", "booking");
                    string kindTag = kind == "booking" ? "SaaS" : (kind == "db" ? "DB" : "VPS");
                    string st = row.GetString("status", "");
                    int daysLeft = Mathf.Max(0, row.GetInt("expires_day", sday) - sday);
                    string rname = row.GetString("name", "");
                    int estDaily = row.GetInt("est_daily", 0);
                    string plan = row.GetString("plan", "");
                    string txt;
                    if (kind == "booking" && !string.IsNullOrEmpty(plan))
                        txt = en ? $"[SaaS {plan.ToUpperInvariant()}] {rname} · ${estDaily}/d ({daysLeft}d)" : $"[SaaS {plan.ToUpperInvariant()}] {rname} · ${estDaily}/g ({daysLeft}g)";
                    else
                        txt = en ? $"[{kindTag}] {rname} · ~${estDaily}/d ({daysLeft}d)" : $"[{kindTag}] {rname} · ~${estDaily}/g ({daysLeft}g)";

                    bool activeLead = st == "hot" || st == "converted" || st == "engaged";
                    Line(sc, lineP, $"FairPLeadText{pidx}", txt, 8, 2, 344, 20, 12, activeLead ? MenuStyle071.Ink : MenuStyle071.Muted);
                    if (st == "hot")
                    {
                        bool needsSales = salesCnt <= 0 && (kind != "booking" || plan == "pro");
                        string btnLbl = needsSales ? sc.Tx("Sales yok", "No Sales") : (kind == "booking" ? sc.Tx("Dönüştür", "Convert") : sc.Tx("Görüş", "Engage"));
                        string capLeadId = row.GetString("id", "");
                        CompactBtn(sc, lineP, $"FairLeadEngage_{capLeadId}", btnLbl, () => LeadAction(sc, capLeadId, "engaged"), 358, 2, 86, 21, !needsSales, 11);
                        CompactBtn(sc, lineP, $"FairLeadDismiss_{capLeadId}", sc.Tx("Kaldır", "Dismiss"), () => LeadAction(sc, capLeadId, "declined"), 450, 2, 86, 21, false, 11);
                    }
                    else
                    {
                        string sl = st == "converted" ? sc.Tx("Abone panelinde", "In Subscribers")
                            : (st == "engaged" ? sc.Tx("Görüşmede", "Engaged")
                            : (st == "cooled" ? sc.Tx("Soğudu", "Cooled")
                            : sc.Tx("Kaldırıldı", "Dismissed")));
                        Color scol = st == "converted" ? MenuStyle071.Lime : (st == "engaged" ? Sea : (st == "cooled" ? Danger : MenuStyle071.Muted));
                        Line(sc, lineP, $"FairPLeadState{pidx}", sl, 412, 2, 126, 20, 12, scol, TextAlignmentOptions.Right);
                    }
                    pidx++;
                }
            }

            // Bottom feedback line
            string note = sc.ManagementMenu.FairsNote ?? "";
            if (string.IsNullOrEmpty(note))
                note = sc.Tx("Fuarlar gerçek oyun takviminde (2027+) açılır. Aynı yıl her fuar için tek karar verilir.", "Fairs open on the live calendar (2027+). One decision per fair each year.");
            Line(sc, main, "FairsNote", note, 330, 534, 583, 22, 13, !string.IsNullOrEmpty(sc.ManagementMenu.FairsNote) ? MenuStyle071.Lime : MenuStyle071.Muted);
        }
    }
}
