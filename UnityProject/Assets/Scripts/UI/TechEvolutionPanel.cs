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
    /// Technology & Hardware Generations panel inside Management -> Jobs.
    /// Reads pure projections from TechEvolution and performs explicit one-click upgrades.
    /// </summary>
    public static class TechEvolutionPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#83dbc7");
        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color CardInner = MenuStyle071.WorkInset;
        public static readonly Color CardActive = Hex("#CBE3D4");
        public static readonly Color CardReady = Hex("#E8DEC1");
        public static readonly Color Danger = Hex("#ffab96");

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string t, float x, float y, float w, float h, int sz, Color c, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var lbl = sc.ManagementMenu.BoardLine(sc, p, id, t, x, y, w, h, sz, c);
            if (lbl != null) lbl.alignment = align;
            return lbl;
        }

        private static Button CompactBtn(Menu080 sc, Transform p, string id, string t, Action cb, float x, float y, float w, float h, bool hot = false, int sz = 13)
        {
            var b = sc.Btn(id, t, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), hot, p);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = sz;
                tmp.rectTransform.offsetMin = new Vector2(6f, 2f);
                tmp.rectTransform.offsetMax = new Vector2(-6f, -2f);
            }
            MenuStyle071.Place(b.GetComponent<RectTransform>(), x, y, w, h);
            return b;
        }

        private static (string Label, Color Col) StatusBadge(Menu080 sc, Dictionary<string, object> item)
        {
            if (item.GetBool("is_current", false)) return (sc.Tx("Aktif", "Active"), MenuStyle071.Lime);
            if (item.GetBool("is_superseded", false)) return (sc.Tx("Geçildi", "Passed"), MenuStyle071.Muted);
            return item.GetString("status", "") switch
            {
                "available" => (sc.Tx("Hazır", "Ready"), item.GetBool("can_adopt", false) ? MenuStyle071.Lime : MenuStyle071.Gold),
                "announced" => (sc.Tx("Duyuruldu", "Announced"), Sea),
                _ => (sc.Tx("Yakında", "Upcoming"), MenuStyle071.Muted),
            };
        }

        private static void Adopt(Menu080 sc, string track, string genId)
        {
            bool en = sc.Locale == "en";
            var res = TechEvolution.Adopt(sc.Sim.State, track, genId);
            if (res.GetBool("ok", false))
            {
                var d = TechEvolution.GenDef(track, genId);
                string gname = d.GetString(en ? "name_en" : "name_tr", genId);
                sc.ManagementMenu.TechNote = string.Format(
                    sc.Tx("{0} benimsendi · −${1}. Yeni avantajlar etkin.", "{0} adopted · −${1}. Benefits are now active."),
                    gname, d.GetInt("cost", 0));
            }
            else
            {
                sc.ManagementMenu.TechNote = TechEvolution.ReasonText(res.GetString("reason", ""), en);
            }
            sc.Refresh();
        }

        private static void DrawTrack(Menu080 sc, Transform main, string track, Dictionary<string, object> data, float topY, bool en)
        {
            var section = MenuStyle071.Surface(main, 28, topY, 885, 208, CardInner);
            section.name = $"TechTrack_{track}";
            string heading = track == "hardware" ? sc.Tx("SUNUCU & DONANIM HATTI", "SERVER & HARDWARE TRACK") : sc.Tx("YAZILIM & BULUT ÇEKİRDEĞİ HATTI", "SOFTWARE & CLOUD CORE TRACK");
            string sub = track == "hardware" ? sc.Tx("Sistem odası ısı ve güç çarpanlarını iyileştirir", "Improves server room heat and power multipliers") : sc.Tx("Ürün Stüdyosu puanı, geliştirme süresi ve bug riski", "Improves Product Studio score, dev time and bug risk");
            Line(sc, section, $"TechTrackTitle_{track}", heading, 14, 7, 370, 22, 13, Sea);
            Line(sc, section, $"TechTrackSub_{track}", sub, 390, 7, 481, 22, 12, MenuStyle071.Muted, TextAlignmentOptions.Right);

            var items = data.GetList("items");
            for (int i = 0; i < items.Count; i++)
            {
                if (!(items[i] is Dictionary<string, object> item)) continue;
                string gid = item.GetString("id", "");
                bool isCurrent = item.GetBool("is_current", false);
                bool isSuperseded = item.GetBool("is_superseded", false);
                bool canAdopt = item.GetBool("can_adopt", false);

                Color cardBg = isCurrent ? CardActive : (canAdopt ? CardReady : Card);
                var card = MenuStyle071.Surface(section, 10 + i * 290, 32, 284, 166, cardBg);
                card.name = $"TechCard_{track}_{gid}";

                Line(sc, card, $"TechName_{track}_{gid}", item.GetString(en ? "name_en" : "name_tr", gid), 10, 6, 186, 22, 13, MenuStyle071.Ink);
                var badge = StatusBadge(sc, item);
                Line(sc, card, $"TechBadge_{track}_{gid}", badge.Label, 198, 7, 76, 20, 12, badge.Col, TextAlignmentOptions.Right);

                string annStr = TechEvolution.FormatDate(item.GetInt("announce_year", 2027), item.GetInt("announce_month", 1), item.GetInt("announce_day", 1), en);
                string relStr = TechEvolution.FormatDate(item.GetInt("release_year", 2027), item.GetInt("release_month", 1), item.GetInt("release_day", 1), en);
                string st = item.GetString("status", "");
                Line(sc, card, $"TechAnn_{track}_{gid}", string.Format(sc.Tx("Duyuru: {0}", "Announced: {0}"), annStr), 10, 30, 264, 18, 12, MenuStyle071.Muted);
                Line(sc, card, $"TechRel_{track}_{gid}", string.Format(sc.Tx("Çıkış: {0}", "Release: {0}"), relStr), 10, 48, 264, 18, 12, (st == "available" || st == "adopted") ? Sea : MenuStyle071.Muted);

                string b1, b2;
                if (track == "hardware")
                {
                    double hm = item.GetDouble("heat_mult", 1.0);
                    double pm = item.GetDouble("power_mult", 1.0);
                    int hpct = Mathf.RoundToInt((float)(1.0 - hm) * 100f);
                    int ppct = Mathf.RoundToInt((float)(1.0 - pm) * 100f);
                    b1 = hpct > 0 ? string.Format(sc.Tx("Isı: ×{0:F2} (−{1}%)", "Heat: ×{0:F2} (−{1}%)"), hm, hpct) : sc.Tx("Isı: ×1.00 (temel)", "Heat: ×1.00 (base)");
                    b2 = ppct > 0 ? string.Format(sc.Tx("Güç: ×{0:F2} (−{1}%)", "Power: ×{0:F2} (−{1}%)"), pm, ppct) : sc.Tx("Güç: ×1.00 (temel)", "Power: ×1.00 (base)");
                }
                else
                {
                    int sb = item.GetInt("score_bonus", 0);
                    int dpct = Mathf.RoundToInt((float)(1.0 - item.GetDouble("dev_time_mult", 1.0)) * 100f);
                    int br = item.GetInt("bug_reduction", 0);
                    b1 = sb > 0 ? string.Format(sc.Tx("Stüdyo çekirdek: +{0} puan", "Studio core: +{0} pts"), sb) : sc.Tx("Stüdyo çekirdek: +0 puan", "Studio core: +0 pts");
                    b2 = string.Format(sc.Tx("Süre: −{0}%  ·  Bug riski: −{1}", "Dev time: −{0}%  ·  Bug risk: −{1}"), dpct, br);
                }
                Line(sc, card, $"TechBen1_{track}_{gid}", b1, 10, 71, 264, 18, 12, MenuStyle071.Ink);
                Line(sc, card, $"TechBen2_{track}_{gid}", b2, 10, 89, 264, 18, 12, MenuStyle071.Ink);

                int cost = item.GetInt("cost", 0);
                string costTxt = cost == 0 ? sc.Tx("Bedel: $0 (Başlangıç)", "Cost: $0 (Starter)") : string.Format(sc.Tx("Geçiş bedeli: ${0}", "Upgrade cost: ${0}"), cost);
                Line(sc, card, $"TechCost_{track}_{gid}", costTxt, 10, 110, 264, 19, 13, cost == 0 ? MenuStyle071.Muted : MenuStyle071.Gold);

                string btnLabel;
                bool btnEnabled = false;
                if (isCurrent) btnLabel = sc.Tx("Aktif Kuşak", "Active Gen");
                else if (isSuperseded) btnLabel = sc.Tx("Tamamlandı", "Completed");
                else if (canAdopt) { btnLabel = string.Format(sc.Tx("Geçiş Yap · ${0}", "Upgrade · ${0}"), cost); btnEnabled = true; }
                else
                {
                    btnLabel = item.GetString("reason", "") switch
                    {
                        "not_released" => sc.Tx("Çıkış bekleniyor", "Not released"),
                        "prereq" => sc.Tx("Önce 2. kuşak", "Requires Gen 2"),
                        "cash" => string.Format(sc.Tx("Kasa yetersiz (${0})", "Need ${0} cash"), cost),
                        _ => sc.Tx("Kullanılamıyor", "Unavailable"),
                    };
                }
                string capTrack = track, capGid = gid;
                var b = CompactBtn(sc, card, $"TechAdopt_{track}_{gid}", btnLabel, () => Adopt(sc, capTrack, capGid), 10, 132, 264, 28, btnEnabled, 12);
                b.interactable = btnEnabled;
            }
        }

        public static void Draw(Menu080 sc, Transform main)
        {
            if (sc == null || main == null) return;
            var s = sc.Sim.State;
            bool en = sc.Locale == "en";
            var snap = TechEvolution.Snapshot(s);

            Line(sc, main, "TechTitle", sc.Tx("Teknoloji & Donanım Nesilleri", "Tech & Hardware Generations"), 28, 12, 470, 40, 26, MenuStyle071.Ink);
            Line(sc, main, "TechCurrentDate", OfficeClock.DateText(snap.GetInt("civil_day", 1), en), 506, 20, 206, 26, 15, Sea, TextAlignmentOptions.Right);

            var bar = MenuStyle071.Surface(main, 28, 58, 885, 40, Card);
            bar.name = "TechSummaryBar";
            int hwNum = TechEvolution.GenIndex(snap.GetString("hardware_gen", "gen1")) + 1;
            int clNum = TechEvolution.GenIndex(snap.GetString("cloud_gen", "gen1")) + 1;
            var cmods = snap.GetDict("cloud_mods");
            Line(sc, bar, "TechSumHw", string.Format(sc.Tx("Donanım: G{0} · Isı ×{1:F2} · Güç ×{2:F2}", "Hardware: G{0} · Heat ×{1:F2} · Power ×{2:F2}"), hwNum, snap.GetDouble("heat_mult", 1.0), snap.GetDouble("power_mult", 1.0)), 14, 9, 324, 22, 13, Sea);
            Line(sc, bar, "TechSumCloud", string.Format(sc.Tx("Bulut: G{0} · +{1} puan · Süre ×{2:F2} · Bug −{3}", "Cloud: G{0} · +{1} pts · Time ×{2:F2} · Bug −{3}"), clNum, cmods.GetInt("score_bonus", 0), cmods.GetDouble("dev_time_mult", 1.0), cmods.GetInt("bug_reduction", 0)), 344, 9, 344, 22, 13, MenuStyle071.Ink);
            Line(sc, bar, "TechSumSpent", string.Format(sc.Tx("Toplam yatırım: ${0}", "Total spent: ${0}"), snap.GetInt("total_spent", 0)), 694, 9, 177, 22, 13, MenuStyle071.Gold, TextAlignmentOptions.Right);

            var tracks = snap.GetDict("tracks");
            DrawTrack(sc, main, "hardware", tracks.GetDict("hardware"), 106, en);
            DrawTrack(sc, main, "cloud", tracks.GetDict("cloud"), 322, en);

            string note = sc.ManagementMenu.TechNote ?? "";
            if (string.IsNullOrEmpty(note))
                note = sc.Tx("Geçişler zorunlu değildir. Mevcut kuşakta kalarak nakdini koruyabilirsin.", "Upgrades are optional. Stay on your current generation to preserve cash.");
            Line(sc, main, "TechNote", note, 28, 538, 885, 24, 13, !string.IsNullOrEmpty(sc.ManagementMenu.TechNote) ? MenuStyle071.Lime : MenuStyle071.Muted);
        }
    }
}
