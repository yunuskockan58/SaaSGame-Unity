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
    /// Semi-transparent Modular Rack Cabinet, Server CPU/RAM/NAS Upgrade & Service Assignment panel.
    /// Pure read model until an explicit button click executes a ModularRacks action.
    /// </summary>
    public static class RackPanel
    {
        private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        public static readonly Color Sea = Hex("#83dbc7");
        public static readonly Color Card = MenuStyle071.WorkCard;
        public static readonly Color CardInner = MenuStyle071.WorkInset;
        public static readonly Color Danger = Hex("#ff8a7a");

        private static TextMeshProUGUI Line(Menu080 sc, Transform p, string id, string value, float x, float y, float w, float h, int sz, Color tint, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var lbl = sc.ManagementMenu.BoardLine(sc, p, id, value, x, y, w, h, sz, tint);
            if (lbl != null) lbl.alignment = align;
            return lbl;
        }

        private static Button Btn(Menu080 sc, Transform p, string id, string value, Action cb, float x, float y, float w, float h = 32f, bool hot = false)
        {
            var b = sc.Btn(id, value, cb, Mathf.RoundToInt(x), Mathf.RoundToInt(y), Mathf.RoundToInt(w), Mathf.RoundToInt(h), hot, p);
            var tmp = b.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.fontSize = 13;
                tmp.rectTransform.offsetMin = new Vector2(6f, 2f);
                tmp.rectTransform.offsetMax = new Vector2(-6f, -2f);
            }
            MenuStyle071.Place(b.GetComponent<RectTransform>(), x, y, w, h);
            return b;
        }

        private static void Bar(Transform p, float x, float y, float w, float h, float ratio, Color fillCol)
        {
            var track = UiHelpers.CreatePanel("BarTrack", p, Hex("#ffffff1c"));
            track.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(track, x, y, w, h);
            var fill = UiHelpers.CreatePanel("BarFill", track, fillCol);
            fill.GetComponent<Image>().raycastTarget = false;
            MenuStyle071.Place(fill, 0, 0, Mathf.Max(0f, w * Mathf.Clamp01(ratio)), h);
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

        private static RectTransform MakeRow(Transform rows, float h, Color? border = null)
        {
            var r = UiHelpers.CreatePanel("Row", rows, CardInner);
            MenuStyle071.ApplyBoxBorder(r.gameObject, border ?? Hex("#ffffff22"), false);
            var le = r.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
            return r;
        }

        private static string ModTitle(Menu080 sc, string mtype) => mtype switch
        {
            "server_1u" => sc.Tx("1U Standart Sunucu", "1U Standard Server"),
            "server_2u" => sc.Tx("2U Kurumsal Sunucu", "2U Enterprise Server"),
            "nas_1u" => sc.Tx("1U NAS Depolama", "1U NAS Storage"),
            "ups_2u" => sc.Tx("2U UPS Güç Kaynağı", "2U UPS Battery"),
            "switch_1u" => sc.Tx("1U Fiber Switch", "1U Fiber Switch"),
            _ => mtype,
        };

        private static string SvcName(Menu080 sc, string stype)
        {
            var sd = ModularRacks.ServiceDef(stype);
            if (sd == null || sd.Count == 0) return stype;
            return sc.Tx(sd.GetString("name_tr", stype), sd.GetString("name_en", stype));
        }

        private static string ReasonText(Menu080 sc, string key, Dictionary<string, object> extra = null)
        {
            extra ??= new Dictionary<string, object>();
            return key switch
            {
                "cash" => string.Format(sc.Tx("Kasa yetersiz · ${0} gerekiyor.", "Not enough cash · ${0} needed."), extra.GetInt("cost", 0)),
                "no_u_space" => sc.Tx("Kabinde yeterli boş U yuvası yok.", "Not enough free U space in this cabinet."),
                "max_capacity" => sc.Tx("Maksimum kapasite — yeni sunucu ekle.", "Max capacity — install a new server."),
                "max_gen" => sc.Tx("Zaten en güncel donanım kuşağında.", "Already at the latest researched hardware gen."),
                "in_use" => sc.Tx("Önce bu sunucudaki servisleri taşı.", "Move services off this server first."),
                "storage_in_use" => sc.Tx("Depolama kullanımda; önce servisleri azalt.", "Storage in use; reduce active demand first."),
                "cpu" => string.Format(sc.Tx("Hedefte boş vCPU yetersiz ({0} gerekli, {1} boş).", "Not enough free vCPU on target ({0} needed, {1} free)."), extra.GetInt("need", 0), extra.GetInt("free", 0)),
                "ram" => string.Format(sc.Tx("Hedefte boş RAM yetersiz ({0} GB gerekli, {1} GB boş).", "Not enough free RAM on target ({0} GB needed, {1} GB free)."), extra.GetInt("need", 0), extra.GetInt("free", 0)),
                "storage" => string.Format(sc.Tx("NAS depolama yetersiz ({0} TB gerekli, {1} TB boş).", "Not enough NAS storage ({0} TB needed, {1} TB free)."), extra.GetInt("need", extra.GetInt("need_tb", 0)), extra.GetInt("free", extra.GetInt("free_tb", 0))),
                "fault" => sc.Tx("Hedef sunucu arızalı.", "Target server is faulted."),
                "overheat" => sc.Tx("Hedef sunucu aşırı ısınmış.", "Target server is overheating."),
                "power_off" => sc.Tx("Hedef sunucu kapalı.", "Target server is powered off."),
                "capacity" => sc.Tx("Uygun boş sunucu yok. Yükselt veya yeni sunucu ekle.", "No healthy server has room. Upgrade or add a server."),
                "no_rack" => sc.Tx("Önce sistem odasına bir kabin yerleştir.", "Place a rack in the server room first."),
                "already_installed" => sc.Tx("NOC İzleme Ekranı zaten kurulu.", "NOC screen is already installed."),
                "unavailable" => sc.Tx("Yalnızca canlı SaaS iş gününde kullanılabilir.", "Available only during a live SaaS workday."),
                _ => sc.Tx("İşlem tamamlanamadı.", "Action could not be completed."),
            };
        }

        private static void SetNote(Menu080 sc, string msg)
        {
            sc.ManagementMenu.SubscriberNote = msg;
            sc.Refresh();
        }

        private static void Migrate(Menu080 sc)
        {
            var res = ModularRacks.MigrateFromStudio(sc.Sim.State);
            var data = res.GetDict("data");
            if (res.GetBool("ok", false))
            {
                var mig = data.GetList("migrated");
                var asg = data.GetList("assigned");
                if (mig.Count > 0) sc.ManagementMenu.SelectedRackId = mig[0]?.ToString() ?? "";
                SetNote(sc, string.Format(sc.Tx("{0} kabin aktarıldı · {1} servis otomatik yerleştirildi.", "{0} rack(s) converted · {1} service(s) auto-assigned."), mig.Count, asg.Count));
            }
            else
            {
                SetNote(sc, ReasonText(sc, res.GetString("reason", ""), data));
            }
        }

        private static void SelectRack(Menu080 sc, string rid)
        {
            sc.ManagementMenu.SelectedRackId = rid;
            sc.ManagementMenu.SubscriberNote = "";
            sc.Refresh();
        }

        private static void InstallMod(Menu080 sc, string rid, string mtype)
        {
            var res = ModularRacks.InstallModule(sc.Sim.State, rid, mtype);
            var data = res.GetDict("data");
            if (res.GetBool("ok", false))
                SetNote(sc, string.Format(sc.Tx("{0} takıldı (U{1}) · −${2}", "{0} installed (U{1}) · −${2}"), ModTitle(sc, mtype), data.GetInt("slot", 1), data.GetInt("cost", 0)));
            else
                SetNote(sc, ReasonText(sc, res.GetString("reason", ""), data));
        }

        private static void RemoveMod(Menu080 sc, string rid, string mid)
        {
            var res = ModularRacks.RemoveModule(sc.Sim.State, rid, mid);
            var data = res.GetDict("data");
            if (res.GetBool("ok", false))
                SetNote(sc, string.Format(sc.Tx("Modül çıkarıldı · iade +${0}", "Module removed · refund +${0}"), data.GetInt("refund", 0)));
            else
                SetNote(sc, ReasonText(sc, res.GetString("reason", ""), data));
        }

        private static void UpgradeMod(Menu080 sc, string rid, string mid, string stat)
        {
            var res = ModularRacks.UpgradeModule(sc.Sim.State, rid, mid, stat);
            var data = res.GetDict("data");
            if (res.GetBool("ok", false))
            {
                string unit = stat == "cpu" ? "vCPU" : (stat == "ram" ? "GB RAM" : "TB");
                SetNote(sc, string.Format(sc.Tx("Yükseltildi: {0}/{1} {2} · −${3}", "Upgraded: {0}/{1} {2} · −${3}"), data.GetInt("value", 0), data.GetInt("max", 0), unit, data.GetInt("cost", 0)));
            }
            else
            {
                SetNote(sc, ReasonText(sc, res.GetString("reason", ""), data));
            }
        }

        private static void UpgradeGen(Menu080 sc, string rid, string mid)
        {
            var res = ModularRacks.UpgradeGen(sc.Sim.State, rid, mid);
            var data = res.GetDict("data");
            if (res.GetBool("ok", false))
                SetNote(sc, string.Format(sc.Tx("Donanım kuşağı yükseltildi: {0} · −${1}", "Hardware gen upgraded: {0} · −${1}"), data.GetString("gen", "gen1").ToUpperInvariant(), data.GetInt("cost", 0)));
            else
                SetNote(sc, ReasonText(sc, res.GetString("reason", ""), data));
        }

        private static void TogglePower(Menu080 sc, string rid, string mid, bool on)
        {
            ModularRacks.SetModulePower(sc.Sim.State, rid, mid, on);
            SetNote(sc, on ? sc.Tx("Sunucu gücü açıldı.", "Module powered on.") : sc.Tx("Sunucu gücü kapatıldı.", "Module powered off."));
        }

        private static void BuyNoc(Menu080 sc)
        {
            var res = ModularRacks.InstallNoc(sc.Sim.State);
            var data = res.GetDict("data");
            if (res.GetBool("ok", false))
                SetNote(sc, string.Format(sc.Tx("NOC İzleme Ekranı kuruldu · −${0}", "NOC Monitor installed · −${0}"), data.GetInt("cost", 0)));
            else
                SetNote(sc, ReasonText(sc, res.GetString("reason", ""), data));
        }

        private static void AutoSvc(Menu080 sc, string skey)
        {
            var res = ModularRacks.AutoAssign(sc.Sim.State, skey);
            var data = res.GetDict("data");
            if (res.GetBool("ok", false))
            {
                if (res.GetString("reason", "") == "already")
                    SetNote(sc, sc.Tx("Servis zaten sağlıklı bir sunucuda çalışıyor.", "Service is already running on a healthy server."));
                else
                    SetNote(sc, string.Format(sc.Tx("{0} yerleştirildi → {1} / {2}", "{0} placed → {1} / {2}"),
                        SvcName(sc, ModularRacks.ServiceBaseType(skey)), data.GetString("rack_id", "").ToUpperInvariant(), data.GetString("module_id", "").ToUpperInvariant()));
            }
            else
            {
                SetNote(sc, ReasonText(sc, res.GetString("reason", ""), data));
            }
        }

        private static void MoveSvc(Menu080 sc, string skey, TMP_Dropdown picker, List<(string RackId, string ModId)> targets)
        {
            if (picker == null || targets == null || picker.value < 0 || picker.value >= targets.Count) return;
            var t = targets[picker.value];
            var res = ModularRacks.MoveService(sc.Sim.State, skey, t.RackId, t.ModId);
            var data = res.GetDict("data");
            if (res.GetBool("ok", false))
                SetNote(sc, string.Format(sc.Tx("{0} taşındı → {1} / {2}", "{0} moved → {1} / {2}"),
                    SvcName(sc, ModularRacks.ServiceBaseType(skey)), data.GetString("rack_id", "").ToUpperInvariant(), data.GetString("module_id", "").ToUpperInvariant()));
            else
                SetNote(sc, ReasonText(sc, res.GetString("reason", ""), data));
        }

        private static string NocLevelText(Menu080 sc, string lvl) => lvl switch
        {
            "critical" => sc.Tx("Kritik Risk", "Critical Risk"),
            "warning" => sc.Tx("Dikkat", "Warning"),
            _ => sc.Tx("Güvenli", "Healthy"),
        };

        private static Color NocColor(string lvl) => lvl == "critical" ? Danger : (lvl == "warning" ? MenuStyle071.Gold : Sea);

        public static void Draw(Menu080 sc, Transform parent)
        {
            if (sc == null || parent == null) return;
            var snap = ModularRacks.Snapshot(sc.Sim.State);
            var p = new GameObject("RackPanel", typeof(RectTransform)).GetComponent<RectTransform>();
            p.SetParent(parent, false);
            MenuStyle071.Place(p, 0, 0, 941, 576);

            Line(sc, p, "RackTitle", sc.Tx("Modüler Rack & Sunucu Atama", "Modular Racks & Assignment"), 22, 8, 474, 38, 26, MenuStyle071.Ink);
            if (snap.GetList("unmigrated_racks").Count > 0)
                Btn(sc, p, "RackMigrateBtn", sc.Tx("Kabinleri Aktar", "Migrate Racks"), () => Migrate(sc), 504, 10, 194, 34, true);

            // Top NOC summary strip
            var noc = snap.GetDict("noc");
            var tot = snap.GetDict("totals");
            string lvl = noc.GetString("level", "healthy");
            bool nocInstalled = snap.GetBool("noc_installed", false);
            bool active = snap.GetBool("active", false);
            int nocCost = snap.GetInt("noc_cost", 0);

            Color bandBg = lvl == "critical" ? Hex("#2a161be6") : (lvl == "warning" ? Hex("#261f12e6") : MenuStyle071.WorkCard);
            var band = MenuStyle071.Surface(p, 22, 52, 896, 60, bandBg);
            band.name = "NocSummaryCard";
            Line(sc, band, "NocULabel", sc.Tx("U Doluluğu", "U Usage"), 12, 6, 130, 18, 13, Sea);
            Line(sc, band, "NocUVal", $"{tot.GetInt("used_u", 0)} / {tot.GetInt("max_u", 0)} U", 12, 26, 130, 26, 20, MenuStyle071.Ink);
            Line(sc, band, "NocResLabel", sc.Tx("vCPU / RAM / NAS", "vCPU / RAM / NAS"), 154, 6, 268, 18, 13, Sea);
            Line(sc, band, "NocResVal", $"{tot.GetInt("cpu_used", 0)}/{tot.GetInt("cpu_total", 0)}C · {tot.GetInt("ram_used", 0)}/{tot.GetInt("ram_total", 0)}G · {tot.GetInt("tb_used", 0)}/{tot.GetInt("tb_total", 0)}T", 154, 28, 268, 24, 16, MenuStyle071.Ink);
            Line(sc, band, "NocUtilLabel", sc.Tx("Koruma & Ağ", "Power & Net"), 432, 6, 162, 18, 13, Sea);
            Line(sc, band, "NocUtilVal", $"UPS {tot.GetInt("ups", 0)} · SW {tot.GetInt("switches", 0)} · ${tot.GetInt("power", 0)}{sc.Tx("/g", "/d")}", 432, 28, 162, 24, 15, MenuStyle071.Ink);

            string nocTxt = NocLevelText(sc, lvl);
            if (nocInstalled)
                nocTxt += $" · F:{noc.GetInt("fault_count", 0)} H:{noc.GetInt("overheat_count", 0)} SLA:{noc.GetList("sla_risk_services").Count}";
            Color nCol = NocColor(lvl);
            Line(sc, band, "NocStateLabel", sc.Tx("NOC İzleme", "NOC Monitor"), 606, 6, 146, 18, 13, nCol);
            Line(sc, band, "NocStateVal", nocTxt, 606, 28, nocInstalled ? 276 : 140, 24, 15, nCol);
            if (!nocInstalled && active)
            {
                var nocBtn = Btn(sc, band, "RackBuyNocBtn", $"NOC · ${nocCost}", () => BuyNoc(sc), 754, 12, 130, 36, sc.Sim.Cash >= nocCost);
                nocBtn.interactable = sc.Sim.Cash >= nocCost;
            }

            var racks = snap.GetList("racks");
            if (!active || racks.Count == 0)
            {
                var empty = MenuStyle071.Surface(p, 22, 130, 896, 380, Card);
                empty.name = "RackEmptyCard";
                Line(sc, empty, "RackEmptyTitle", sc.Tx("Modüler kabin sistemini etkinleştir", "Enable modular rack cabinets"), 26, 36, 844, 34, 24, MenuStyle071.Ink);
                var body = MenuStyle071.Label(empty,
                    sc.Tx("Kompakt kabinler 4U, endüstriyel kabinler 8U yuva sunar. 1U/2U sunucu, NAS depolama, UPS ve Fiber Switch takabilir; vCPU/RAM/TB yükselterek servisleri sunucu bazlı yalıtabilirsiniz.",
                          "Compact racks hold 4U and industrial racks hold 8U. Install 1U/2U servers, NAS storage, UPS and Fiber Switch, upgrade vCPU/RAM/TB in place, and isolate faults per server."),
                    16, MenuStyle071.Muted);
                body.name = "RackEmptyDesc";
                body.textWrappingMode = TextWrappingModes.Normal;
                MenuStyle071.Place(body.rectTransform, 26, 86, 844, 72);

                int studioRackCount = snap.GetInt("studio_rack_count", 0);
                if (studioRackCount > 0)
                {
                    Btn(sc, empty, "RackStartMigrateBtn", string.Format(sc.Tx("Mevcut kabinleri modüler yapıya geçir ({0} kabin)", "Convert existing racks to modular ({0} racks)"), studioRackCount), () => Migrate(sc), 26, 180, 460, 46, true);
                }
                else
                {
                    Line(sc, empty, "RackNoRackHint", sc.Tx("Sistem odasında henüz kabin yok. Önce bir kabin yerleştir.", "No rack installed in the server room yet. Place a rack first."), 26, 184, 844, 28, 16, MenuStyle071.Gold);
                    Btn(sc, empty, "RackGoBuildBtn", sc.Tx("Kabin ekle", "Place rack"), () => sc.ManagementMenu.Place(sc, "rack", 0), 26, 224, 220, 42, true);
                }
                string note0 = sc.ManagementMenu.SubscriberNote ?? "";
                Line(sc, p, "RackFeedback", !string.IsNullOrEmpty(note0) ? note0 : sc.Tx("Eski kayıtlar etkilenmez; etkinleştirme ücretsizdir.", "Legacy saves are untouched; conversion is free."), 22, 526, 896, 30, 15, !string.IsNullOrEmpty(note0) ? MenuStyle071.Gold : MenuStyle071.Muted);
                return;
            }

            // Rack selector tabs
            string selId = sc.ManagementMenu.SelectedRackId ?? "";
            Dictionary<string, object> selRack = null;
            for (int i = 0; i < racks.Count; i++)
            {
                if (racks[i] is Dictionary<string, object> r && r.GetString("id", "") == selId) { selRack = r; break; }
            }
            if (selRack == null)
            {
                selRack = racks[0] as Dictionary<string, object> ?? new Dictionary<string, object>();
                selId = selRack.GetString("id", "");
                sc.ManagementMenu.SelectedRackId = selId;
            }

            int tabCount = Mathf.Min(4, racks.Count);
            for (int i = 0; i < tabCount; i++)
            {
                if (!(racks[i] is Dictionary<string, object> r)) continue;
                string rid = r.GetString("id", "");
                string badge = $"{rid.ToUpperInvariant()} · {r.GetInt("used_u", 0)}/{r.GetInt("max_u", 4)}U";
                if (r.GetBool("ups", false)) badge += " · UPS";
                if (r.GetBool("switch", false)) badge += " · SW";
                string capRid = rid;
                Btn(sc, p, $"RackTab_{rid}", badge, () => SelectRack(sc, capRid), 22 + i * 226, 118, 218, 32, rid == selId);
            }

            // Left column: modules inside selected rack
            var modBox = MenuStyle071.Surface(p, 22, 158, 566, 358, Card);
            modBox.name = "RackModulesCard";
            string rKind = selRack.GetInt("tier", 0) >= 1 ? sc.Tx("Endüstriyel Kabin", "Industrial Rack") : sc.Tx("Kompakt Kabin", "Compact Rack");
            int usedU = selRack.GetInt("used_u", 0);
            int maxU = selRack.GetInt("max_u", 4);
            Line(sc, modBox, "RackModulesHeader", $"{rKind} {selId.ToUpperInvariant()} · {usedU}/{maxU}U · NAS {selRack.GetInt("nas_tb", 0)} TB", 12, 6, 542, 24, 16, MenuStyle071.Ink);

            var modBtns = new (string Type, string Label)[]
            {
                ("server_1u", "+1U $160"),
                ("server_2u", "+2U $310"),
                ("nas_1u", "+NAS $140"),
                ("ups_2u", "+UPS $190"),
                ("switch_1u", "+SW $120"),
            };
            for (int i = 0; i < modBtns.Length; i++)
            {
                string mtype = modBtns[i].Type;
                var md = ModularRacks.ModuleDef(mtype);
                string capSel = selId, capMt = mtype;
                var b = Btn(sc, modBox, $"RackAdd_{mtype}", modBtns[i].Label, () => InstallMod(sc, capSel, capMt), 10 + i * 110, 33, 105, 30, false);
                bool fitsU = (maxU - usedU) >= md.GetInt("u", 1);
                b.interactable = fitsU && sc.Sim.Cash >= md.GetInt("cost", 0);
            }

            var modRows = MakeList(modBox, "RackModulesScroll", 10, 70, 546, 278);
            var modules = selRack.GetList("modules");
            if (modules.Count == 0)
            {
                var emptyM = MakeRow(modRows, 56);
                Line(sc, emptyM, "RackNoModules", sc.Tx("Bu kabinde henüz modül yok. Yukarıdan ekleyin.", "No modules in this rack yet. Add one above."), 12, 16, 508, 24, 14, MenuStyle071.Muted);
            }
            else
            {
                for (int i = 0; i < modules.Count; i++)
                {
                    if (!(modules[i] is Dictionary<string, object> m)) continue;
                    string mid = m.GetString("id", "");
                    string kind = m.GetString("kind", "");
                    bool power = m.GetBool("power", true);
                    bool fault = m.GetBool("fault", false);
                    bool overheat = m.GetBool("overheat", false);
                    bool healthy = m.GetBool("healthy", true);
                    double temp = m.GetDouble("temp", 22.0);

                    Color border = (fault || overheat) ? Danger : (healthy ? Hex("#3b645c") : Hex("#4a4a50"));
                    string statusTxt = sc.Tx("Sağlıklı", "Healthy");
                    Color statusCol = Sea;
                    if (!power) { statusTxt = sc.Tx("Kapalı", "Off"); statusCol = MenuStyle071.Muted; }
                    else if (fault) { statusTxt = sc.Tx("Arızalı", "Fault"); statusCol = Danger; }
                    else if (overheat) { statusTxt = sc.Tx("Aşırı Isı", "Overheat"); statusCol = Danger; }
                    else if (temp >= 34.0) { statusTxt = sc.Tx("Sıcak", "Warm"); statusCol = MenuStyle071.Gold; }

                    string capSel = selId, capMid = mid;
                    bool capPower = power;

                    if (kind == "compute")
                    {
                        var uq = m.GetDict("upgrade_gen");
                        bool hasGenUp = uq.GetString("current", "gen1") != uq.GetString("target", "gen1");
                        var card = MakeRow(modRows, hasGenUp ? 166 : 134, border);
                        string gTag = m.GetString("gen", "gen1").ToUpperInvariant();
                        int slot = m.GetInt("slot", 1);
                        int mu = m.GetInt("u", 1);
                        Line(sc, card, $"RackModTitle_{mid}", $"{mid.ToUpperInvariant()} · {ModTitle(sc, m.GetString("type", ""))} [{gTag}] (U{slot}–{slot + mu - 1})", 10, 5, 316, 22, 14, MenuStyle071.Ink);
                        Line(sc, card, $"RackModStatus_{mid}", statusTxt, 330, 5, 102, 22, 13, statusCol, TextAlignmentOptions.Right);
                        Line(sc, card, $"RackModTemp_{mid}", $"{temp:F1} °C", 436, 5, 82, 22, 13, statusCol, TextAlignmentOptions.Right);

                        int cpuUsed = m.GetInt("cpu_used", 0), cpu = m.GetInt("cpu", 1), cpuMax = m.GetInt("cpu_max", 1);
                        int ramUsed = m.GetInt("ram_used", 0), ram = m.GetInt("ram", 1), ramMax = m.GetInt("ram_max", 1);
                        Line(sc, card, $"RackCpu_{mid}", $"vCPU {cpuUsed}/{cpu} ({sc.Tx("maks", "max")} {cpuMax})", 10, 29, 248, 18, 12, MenuStyle071.Muted);
                        Bar(card, 10, 48, 248, 6, (float)cpuUsed / Mathf.Max(1, cpu), cpuUsed >= cpu ? MenuStyle071.Gold : Sea);
                        Line(sc, card, $"RackRam_{mid}", $"RAM {ramUsed}/{ram} GB ({sc.Tx("maks", "max")} {ramMax})", 268, 29, 248, 18, 12, MenuStyle071.Muted);
                        Bar(card, 268, 48, 248, 6, (float)ramUsed / Mathf.Max(1, ram), ramUsed >= ram ? MenuStyle071.Gold : Sea);

                        bool cpuAtMax = cpu >= cpuMax;
                        int cpuStepCost = m.GetInt("cpu_step_cost", 0);
                        var cb = Btn(sc, card, $"RackUpCpu_{mid}", cpuAtMax ? sc.Tx("Maksimum kapasite", "Max capacity") : $"+{m.GetInt("cpu_step", 1)} vCPU ${cpuStepCost}", () => UpgradeMod(sc, capSel, capMid, "cpu"), 10, 62, 148, 30, !cpuAtMax && sc.Sim.Cash >= cpuStepCost);
                        cb.interactable = !cpuAtMax && sc.Sim.Cash >= cpuStepCost;

                        bool ramAtMax = ram >= ramMax;
                        int ramStepCost = m.GetInt("ram_step_cost", 0);
                        var rb = Btn(sc, card, $"RackUpRam_{mid}", ramAtMax ? sc.Tx("Maksimum kapasite", "Max capacity") : $"+{m.GetInt("ram_step", 1)} GB ${ramStepCost}", () => UpgradeMod(sc, capSel, capMid, "ram"), 164, 62, 148, 30, !ramAtMax && sc.Sim.Cash >= ramStepCost);
                        rb.interactable = !ramAtMax && sc.Sim.Cash >= ramStepCost;

                        Btn(sc, card, $"RackPower_{mid}", power ? sc.Tx("Kapat", "Off") : sc.Tx("Aç", "On"), () => TogglePower(sc, capSel, capMid, !capPower), 318, 62, 96, 30);
                        var rm = Btn(sc, card, $"RackRem_{mid}", sc.Tx("Çıkar", "Remove"), () => RemoveMod(sc, capSel, capMid), 420, 62, 96, 30);
                        var svcs = m.GetList("services");
                        rm.interactable = svcs.Count == 0;

                        var chipNames = new List<string>(svcs.Count);
                        for (int k = 0; k < svcs.Count; k++) chipNames.Add(SvcName(sc, ModularRacks.ServiceBaseType(svcs[k]?.ToString() ?? "")));
                        string chipTxt = chipNames.Count > 0 ? sc.Tx("Servisler: ", "Services: ") + string.Join(" · ", chipNames) : sc.Tx("Atanmış servis yok", "No services assigned");
                        Line(sc, card, $"RackModSvcs_{mid}", chipTxt, 10, 106, 506, 22, 12, (chipNames.Count > 0 && !healthy) ? statusCol : Sea);

                        if (hasGenUp)
                        {
                            int ugCost = uq.GetInt("cost", 0);
                            bool ugOk = uq.GetBool("ok", false);
                            var ugBtn = Btn(sc, card, $"RackUpGen_{mid}", string.Format(sc.Tx("Nesil Yükselt → {0} (${1})", "Upgrade Gen → {0} (${1})"), uq.GetString("target", "").ToUpperInvariant(), ugCost), () => UpgradeGen(sc, capSel, capMid), 10, 130, 260, 28, ugOk);
                            ugBtn.interactable = ugOk;
                        }
                    }
                    else if (kind == "storage")
                    {
                        var card = MakeRow(modRows, 96, border);
                        Line(sc, card, $"RackModTitle_{mid}", $"{mid.ToUpperInvariant()} · {ModTitle(sc, m.GetString("type", ""))} (U{m.GetInt("slot", 1)})", 10, 5, 316, 22, 14, MenuStyle071.Ink);
                        Line(sc, card, $"RackModStatus_{mid}", statusTxt, 330, 5, 102, 22, 13, statusCol, TextAlignmentOptions.Right);
                        Line(sc, card, $"RackModTemp_{mid}", $"{temp:F1} °C", 436, 5, 82, 22, 13, statusCol, TextAlignmentOptions.Right);
                        int tb = m.GetInt("tb", 1), tbMax = m.GetInt("tb_max", 1);
                        Line(sc, card, $"RackTb_{mid}", $"NAS {tb} TB ({sc.Tx("maks", "max")} {tbMax} TB)", 10, 29, 250, 18, 12, MenuStyle071.Muted);
                        Bar(card, 268, 35, 248, 7, (float)tb / Mathf.Max(1, tbMax), Sea);
                        bool tbAtMax = tb >= tbMax;
                        int tbCost = m.GetInt("tb_step_cost", 0);
                        var tbBtn = Btn(sc, card, $"RackUpTb_{mid}", tbAtMax ? sc.Tx("Maksimum kapasite", "Max capacity") : $"+{m.GetInt("tb_step", 1)} TB ${tbCost}", () => UpgradeMod(sc, capSel, capMid, "tb"), 10, 52, 200, 30, !tbAtMax && sc.Sim.Cash >= tbCost);
                        tbBtn.interactable = !tbAtMax && sc.Sim.Cash >= tbCost;
                        Btn(sc, card, $"RackPower_{mid}", power ? sc.Tx("Kapat", "Off") : sc.Tx("Aç", "On"), () => TogglePower(sc, capSel, capMid, !capPower), 318, 52, 96, 30);
                        Btn(sc, card, $"RackRem_{mid}", sc.Tx("Çıkar", "Remove"), () => RemoveMod(sc, capSel, capMid), 420, 52, 96, 30);
                    }
                    else
                    {
                        var card = MakeRow(modRows, 76, border);
                        int slot = m.GetInt("slot", 1), mu = m.GetInt("u", 1);
                        string slotLbl = mu > 1 ? $"U{slot}–{slot + mu - 1}" : $"U{slot}";
                        Line(sc, card, $"RackModTitle_{mid}", $"{mid.ToUpperInvariant()} · {ModTitle(sc, m.GetString("type", ""))} ({slotLbl})", 10, 6, 340, 22, 14, MenuStyle071.Ink);
                        Line(sc, card, $"RackModStatus_{mid}", statusTxt, 360, 6, 156, 22, 13, statusCol, TextAlignmentOptions.Right);
                        string eff = kind == "ups" ? sc.Tx("Ani güç kesintisi etkisi −%50 (bu kabin)", "Outage impact −50% (this rack)") : sc.Tx("Yoğun trafik/ağ kuyruk azaltma: −1", "High-traffic queue relief: −1");
                        Line(sc, card, $"RackModEff_{mid}", eff, 10, 35, 300, 22, 12, Sea);
                        Btn(sc, card, $"RackPower_{mid}", power ? sc.Tx("Kapat", "Off") : sc.Tx("Aç", "On"), () => TogglePower(sc, capSel, capMid, !capPower), 318, 31, 96, 30);
                        Btn(sc, card, $"RackRem_{mid}", sc.Tx("Çıkar", "Remove"), () => RemoveMod(sc, capSel, capMid), 420, 31, 96, 30);
                    }
                }
            }

            // Right column: service assignment & transfer
            var svcBox = MenuStyle071.Surface(p, 598, 158, 320, 358, Card);
            svcBox.name = "RackServicesCard";
            Line(sc, svcBox, "RackServicesHeader", sc.Tx("Servis Atama & Taşıma", "Service Assignment"), 12, 6, 296, 24, 16, MenuStyle071.Ink);
            var svcRows = MakeList(svcBox, "RackServicesScroll", 8, 34, 304, 314);
            var services = snap.GetList("services");
            var rawTargets = snap.GetList("targets");
            var targetPairs = new List<(string RackId, string ModId)>(rawTargets.Count);
            var targetLabels = new List<string>(rawTargets.Count);
            for (int ti = 0; ti < rawTargets.Count; ti++)
            {
                if (!(rawTargets[ti] is Dictionary<string, object> t)) continue;
                string tr = t.GetString("rack_id", ""), tm = t.GetString("module_id", "");
                targetPairs.Add((tr, tm));
                targetLabels.Add($"{tr.ToUpperInvariant()}/{tm.ToUpperInvariant()} ({t.GetInt("free_cpu", 0)}C/{t.GetInt("free_ram", 0)}G)");
            }

            if (services.Count == 0)
            {
                var emptyS = MakeRow(svcRows, 56);
                Line(sc, emptyS, "RackNoServices", sc.Tx("Henüz aktif servis yok.", "No active services yet."), 10, 16, 268, 24, 14, MenuStyle071.Muted);
            }
            else
            {
                for (int i = 0; i < services.Count; i++)
                {
                    if (!(services[i] is Dictionary<string, object> sv)) continue;
                    string skey = sv.GetString("key", "");
                    bool healthy = sv.GetBool("healthy", true);
                    bool assigned = sv.GetBool("assigned", false);
                    var card = MakeRow(svcRows, 96, (assigned && !healthy) ? Danger : Hex("#ffffff22"));
                    string sname = SvcName(sc, sv.GetString("service", "")) + (sv.GetBool("critical", false) ? " ★" : "");
                    Line(sc, card, $"RackSvcName_{skey}", sname, 8, 4, 168, 22, 14, MenuStyle071.Ink);
                    Line(sc, card, $"RackSvcSpec_{skey}", $"{sv.GetInt("cpu", 0)}C·{sv.GetInt("ram", 0)}G·{sv.GetInt("tb", 0)}T", 178, 4, 102, 22, 12, Sea, TextAlignmentOptions.Right);

                    string svRack = sv.GetString("rack_id", ""), svMod = sv.GetString("module_id", "");
                    string locTxt = sc.Tx("Atanmadı", "Unassigned");
                    Color locCol = MenuStyle071.Gold;
                    if (assigned)
                    {
                        locTxt = $"{svRack.ToUpperInvariant()}/{svMod.ToUpperInvariant()} · {(healthy ? sc.Tx("Sağlıklı", "Healthy") : sc.Tx("Etkilendi", "Impacted"))}";
                        locCol = healthy ? Sea : Danger;
                        if (sv.GetBool("ups_protected", false)) locTxt += " · UPS";
                    }
                    Line(sc, card, $"RackSvcLoc_{skey}", locTxt, 8, 26, 272, 20, 12, locCol);

                    var ddBox = UiHelpers.CreatePanel($"RackMoveTarget_{skey}", card, MenuStyle071.GlassSoft);
                    MenuStyle071.ApplyBoxBorder(ddBox.gameObject, MenuStyle071.Border, true);
                    MenuStyle071.Place(ddBox, 8, 52, 142, 34);
                    int selIdx = 0;
                    for (int ti = 0; ti < targetPairs.Count; ti++)
                    {
                        if (assigned && targetPairs[ti].RackId == svRack && targetPairs[ti].ModId == svMod) { selIdx = ti; break; }
                    }
                    var ddLbl = UiHelpers.CreateLabel("Label", ddBox, targetLabels.Count > 0 ? targetLabels[selIdx] : "—", 12);
                    ddLbl.color = MenuStyle071.Ink;
                    ddLbl.overflowMode = TextOverflowModes.Ellipsis;
                    ddLbl.alignment = TextAlignmentOptions.MidlineLeft;
                    ddLbl.rectTransform.anchorMin = Vector2.zero;
                    ddLbl.rectTransform.anchorMax = Vector2.one;
                    ddLbl.rectTransform.offsetMin = new Vector2(6, 0);
                    ddLbl.rectTransform.offsetMax = new Vector2(-18, 0);
                    var picker = ddBox.gameObject.AddComponent<TMP_Dropdown>();
                    picker.captionText = ddLbl;
                    picker.options.Clear();
                    for (int ti = 0; ti < targetLabels.Count; ti++) picker.options.Add(new TMP_Dropdown.OptionData(targetLabels[ti]));
                    picker.SetValueWithoutNotify(selIdx);
                    picker.interactable = targetLabels.Count > 0;

                    string capKey = skey;
                    var mvBtn = Btn(sc, card, $"RackMoveBtn_{skey}", sc.Tx("Taşı", "Move"), () => MoveSvc(sc, capKey, picker, targetPairs), 154, 52, 62, 34, false);
                    mvBtn.interactable = targetLabels.Count > 0;
                    Btn(sc, card, $"RackAutoBtn_{skey}", sc.Tx("Oto", "Auto"), () => AutoSvc(sc, capKey), 220, 52, 60, 34, !assigned);
                }
            }

            string note = sc.ManagementMenu.SubscriberNote ?? "";
            Line(sc, p, "RackFeedback", !string.IsNullOrEmpty(note) ? note : sc.Tx("Bir sunucudaki arıza veya aşırı ısınma yalnızca o sunucudaki servisleri etkiler.", "A server fault or overheat affects only the services running on that server."),
                22, 526, 896, 30, 14, !string.IsNullOrEmpty(note) ? MenuStyle071.Gold : MenuStyle071.Muted);
        }
    }
}
