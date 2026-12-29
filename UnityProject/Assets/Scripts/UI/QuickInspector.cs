using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SaaSGame.Adapters;
using SaaSGame.Core;
using SaaSGame.Core.Office;
using SaaSGame.Core.Sim;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Vector2Int = UnityEngine.Vector2Int;

namespace SaaSGame.UI
{
    /// <summary>
    /// Presentation-only floating quick inspector for workstations, staff members,
    /// social/ops spaces, and tracked equipment maintenance.
    /// Translated from scripts/ui/quick_inspector.gd.
    /// </summary>
    public class QuickInspector
    {
        public static readonly Vector3 Entry = new Vector3(0f, 0f, 2.64f);
        public static readonly Color Glass = MenuStyle071.Hex("#E0E7F0EB");
        public static readonly Color GlassSheet = MenuStyle071.Hex("#D8E0EAF5");
        public static readonly Color GlassSoft = MenuStyle071.Hex("#E5EBF2");
        public static readonly Color Hairline = MenuStyle071.Hex("#9EB0C4");
        public static readonly Color TextPri = MenuStyle071.Hex("#1E293B");
        public static readonly Color TextSec = MenuStyle071.Hex("#475569");
        public static readonly Color Emerald = MenuStyle071.Hex("#14532D");
        public static readonly Color Amber = MenuStyle071.Hex("#78350F");
        public static readonly Color Coral = MenuStyle071.Hex("#881337");
        public static readonly Color Ice = MenuStyle071.Hex("#36537E");
        public static readonly Color Head = MenuStyle071.Hex("#36537E");
        public static readonly Color OnPrimary = MenuStyle071.Hex("#F1F5F9");

        public string SocialId = "";
        public string EquipId = "";
        public int SocialRevision = -1;
        public bool SocialReachable = false;
        public string StationId = "";
        public string WorkerId = "";
        public string Feedback = "";
        public float Elapsed = 0f;
        public string CardStamp = "";
        public RectTransform Card;
        public Dictionary<string, (RectTransform Fill, TextMeshProUGUI Value)> NeedsRows = new Dictionary<string, (RectTransform, TextMeshProUGUI)>();

        private static int ClampCardY(Menu080 sc, int preferred, int h)
        {
            var minY = sc.Paper != null && sc.Paper.Find("EmergencyStrip") != null ? 98 : 88;
            var maxBottom = 652;
            return Mathf.Clamp(preferred, minY, Mathf.Max(minY, maxBottom - h));
        }

        private static RectTransform GlassCard(Transform parent, int x, int y, int w, int h, Color fill, string name = "QuickCard")
        {
            var rt = UiHelpers.CreatePanel(name, parent, fill);
            MenuStyle071.Place(rt, x, y, w, h);
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = Hairline;
            outline.effectDistance = new Vector2(1f, -1f);
            return rt;
        }

        public bool Active() => !string.IsNullOrEmpty(StationId) || !string.IsNullOrEmpty(WorkerId) || !string.IsNullOrEmpty(SocialId) || !string.IsNullOrEmpty(EquipId);

        public void Clear()
        {
            SocialId = "";
            EquipId = "";
            SocialRevision = -1;
            StationId = "";
            WorkerId = "";
            Feedback = "";
            Card = null;
            NeedsRows.Clear();
            CardStamp = "";
        }

        public void Close(Menu080 sc)
        {
            Clear();
            sc.SelectedItem = "";
            sc.Refresh();
        }

        public void OpenEquipment(Menu080 sc, string id)
        {
            var item = sc.Data().GetDict("items").GetDict(id);
            if (item.Count == 0 || !EquipmentMaintenance.IsTracked(item.GetString("kind", ""))) return;
            Clear();
            EquipId = id;
            sc.SelectedItem = "";
            sc.Refresh();
        }

        public void DrawEquipment(Menu080 sc)
        {
            var q = EquipmentMaintenance.Quote(sc.Sim.State, EquipId);
            if (q.Count == 0) { Clear(); return; }
            var ch = 256;
            var cy = ClampCardY(sc, 148, ch);
            Card = GlassCard(sc.Paper, 886, cy, 374, ch, GlassSheet, "QuickInspector");
            ShortLine(sc, Card, "QuickKind", sc.Tx("EKİPMAN BAKIMI", "EQUIPMENT MAINTENANCE"), 16, 10, 280, 22, 12, Amber);
            ShortLine(sc, Card, "QuickTitle", MaintenancePanel.DeviceName(sc, q), 16, 33, 286, 32, 20, TextPri);
            Command(sc, Card, "QuickClose", "×", () => Close(sc), 314, 9, 44);

            var info = GlassCard(Card, 14, 76, 346, 84, GlassSoft, "EquipInfo");
            var cond = (float)q.GetDouble("condition", 0.0);
            var status = q.GetString("status", "good");
            var stateCol = MaintenancePanel.StatusColor(status);
            ShortLine(sc, info, "QuickEquipCondition", string.Format(sc.Tx("Kondisyon: {0}%", "Condition: {0}%"), Mathf.RoundToInt(cond)), 12, 8, 195, 24, 15, TextPri);
            var statusLbl = ShortLine(sc, info, "QuickEquipStatus", MaintenancePanel.StatusLabel(sc, status), 206, 8, 128, 24, 14, stateCol);
            statusLbl.alignment = TextAlignmentOptions.Right;

            var track = UiHelpers.CreatePanel("Track", info, new Color(1f, 1f, 1f, 0.12f));
            MenuStyle071.Place(track, 12, 38, 322, 4);
            var fill = UiHelpers.CreatePanel("Fill", track, stateCol);
            MenuStyle071.Place(fill, 0, 0, 322f * Mathf.Clamp01(cond / 100f), 4);
            ShortLine(sc, info, "QuickEquipEffect", MaintenancePanel.EffectText(sc, q), 12, 52, 322, 22, 13, status == "good" ? TextSec : stateCol);

            var action = q.GetString("action", "none");
            var cost = q.GetInt("cost", 0);
            var canAct = q.GetBool("can_act", false);
            var btnText = action switch
            {
                "repair" => string.Format(sc.Tx("Tamir Et · ${0}", "Repair · ${0}"), cost),
                "service" => string.Format(sc.Tx("Bakım Yap · ${0}", "Service · ${0}"), cost),
                _ => sc.Tx("İyi", "Good"),
            };
            var actBtn = Command(sc, Card, "QuickEquipAction", btnText, () => RunMaintenance(sc, EquipId), 14, 174, 346, canAct && action != "none");
            actBtn.interactable = canAct;
            if (!string.IsNullOrEmpty(Feedback)) ShortLine(sc, Card, "QuickFeedback", Feedback, 14, 224, 346, 22, 13, Amber);
        }

        private void RunMaintenance(Menu080 sc, string id)
        {
            var r = EquipmentMaintenance.Perform(sc.Sim.State, id);
            if (r.GetBool("ok", false))
                Feedback = string.Format(r.GetString("action", "") == "repair" ? sc.Tx("Tamir edildi · −${0}", "Repaired · −${0}") : sc.Tx("Bakım tamamlandı · −${0}", "Serviced · −${0}"), r.GetInt("cost", 0));
            else if (r.GetString("reason", "") == "cash")
                Feedback = string.Format(sc.Tx("Kasa yetersiz · ${0} gerekiyor.", "Not enough cash · ${0} needed."), r.GetInt("cost", 0));
            else if (r.GetString("reason", "") == "healthy")
                Feedback = sc.Tx("Bu cihaz zaten iyi durumda.", "This device is already in good shape.");
            else
                Feedback = r.GetString("reason", "");
            sc.Refresh();
        }

        public void OpenSocial(Menu080 sc, string id)
        {
            var kind = sc.Data().GetDict("items").GetDict(id).GetString("kind", "");
            if (kind != "sofa" && kind != "snack" && kind != "meeting" && kind != "ops_kiosk") return;
            Clear();
            SocialId = id;
            sc.SelectedItem = id;
            sc.Refresh();
        }

        public string PlacementTip(Menu080 sc, string kind) => kind switch
        {
            "sofa" => sc.Tx("Önünü açık bırak: çalışan burada oturarak enerji toplar ve stres atar.", "Leave the front clear: staff sit here to recover energy and ease stress."),
            "snack" => sc.Tx("Önünü açık bırak: aç çalışan su ve atıştırmalık için mola verebilir.", "Leave the front clear: hungry staff can stop here for a drink and a snack."),
            "ops_kiosk" => sc.Tx("Önünü açık bırak: destek kuyruğu 3'ü aşınca erişebilen çalışanların kuyruk stresi azalır.", "Leave the front clear: staff with access gain less queue-related stress when the support backlog exceeds 3."),
            "meeting" => sc.Tx("Erişilebilir masa, Analiz ve Tasarımı hızlandırır; birden çok masa bonusu katlamaz.", "An accessible table speeds up Analysis and Design; extra tables do not stack."),
            _ => "",
        };

        public void DrawSocial(Menu080 sc)
        {
            var item = sc.Data().GetDict("items").GetDict(SocialId);
            if (item.Count == 0) { Clear(); return; }
            var k = item.GetString("kind", "");
            var cy = ClampCardY(sc, 140, 372);
            Card = GlassCard(sc.Paper, 886, cy, 374, 372, GlassSheet, "QuickInspector");
            ShortLine(sc, Card, "QuickKind", k == "ops_kiosk" ? sc.Tx("OPERASYON NOKTASI", "OPERATIONS DESK") : sc.Tx("SOSYAL OFİS ALANI", "SOCIAL OFFICE SPACE"), 16, 10, 263, 24, 12, Emerald);
            ShortLine(sc, Card, "QuickTitle", k, 16, 35, 290, 35, 22, TextPri);
            Command(sc, Card, "QuickClose", "×", () => Close(sc), 314, 9, 44);
            var info = GlassCard(Card, 14, 82, 346, 96, GlassSoft, "SocialInfo");
            ShortLine(sc, info, "QuickSocialStatus", "", 11, 6, 324, 26, 15, Ice);
            ShortLine(sc, info, "QuickSocialUse", "", 11, 35, 324, 22, 14, TextPri);
            ShortLine(sc, info, "QuickSocialCondition", "", 11, 63, 324, 23, 14, TextSec);
            ShortLine(sc, Card, "QuickEffectLabel", sc.Tx("OYUNA ETKİSİ", "GAMEPLAY EFFECT"), 17, 194, 338, 22, 12, Emerald);

            var effect = k switch
            {
                "sofa" => sc.Tx("Oturarak dinlenmek enerjiyi artırır.\nStres normal moladan hızlı azalır.", "Resting here restores energy.\nStress falls faster than on a normal break."),
                "snack" => sc.Tx("Kısa mola açlığı azaltır ve motivasyonu destekler.", "Short breaks ease hunger and support morale."),
                "ops_kiosk" => PlacementTip(sc, k),
                "meeting" => sc.Tx("Analiz ve Tasarım daha hızlı ilerler.", "Analysis and Design progress faster."),
                _ => "",
            };
            var detail = k == "meeting" ? MeetingLine(sc, false) : "";
            var body = ShortLine(sc, Card, "QuickSocialEffect", effect, 16, 219, 341, 63, 14, MenuStyle071.Ink);
            body.textWrappingMode = TextWrappingModes.Normal;
            ShortLine(sc, Card, "QuickSocialDetail", detail, 16, 284, 341, 24, 14, MenuStyle071.Muted);
            Command(sc, Card, "QuickMove", sc.Tx("Taşı", "Move"), () => EditStation(sc, SocialId, "move"), 14, 315, 168);
            Command(sc, Card, "QuickDepot", sc.Tx("Depoya al", "Store"), () => EditStation(sc, SocialId, "store"), 190, 315, 170);
            UpdateSocial(sc);
        }

        public static string MeetingLine(Menu080 sc, bool full)
        {
            var speed = Mathf.RoundToInt((float)(WorkstationConditions.MEETING_SPEED - 1.0) * 100f);
            var morale = Mathf.RoundToInt((float)WorkstationConditions.MEETING_MORALE);
            return string.Format(
                full ? sc.Tx("Toplantı: Analiz/Tasarım +%{0} · Moral hedefi +{1}", "Meeting: Analysis/Design +{0}% · Morale target +{1}")
                     : sc.Tx("Aşama hızı +%{0} · Motivasyon hedefi +{1}", "Stage speed +{0}% · Motivation target +{1}"),
                speed, morale);
        }

        public void UpdateSocial(Menu080 sc)
        {
            if (Card == null) return;
            var d = sc.Data();
            var item = d.GetDict("items").GetDict(SocialId);
            if (item.Count == 0) return;
            var kind = item.GetString("kind", "");
            var entrySys = new System.Numerics.Vector3(Entry.x, Entry.y, Entry.z);
            var spot = kind == "ops_kiosk"
                ? StudioNavigation.KioskSpot(d, entrySys, item)
                : StudioNavigation.SocialSpot(d, entrySys, item);
            SocialReachable = float.IsFinite(spot.X) && float.IsFinite(spot.Y) && float.IsFinite(spot.Z);
            var state = SocialReachable ? sc.Tx("Erişilebilir", "Accessible") : sc.Tx("Erişim yok", "No accessible approach");
            var quote = CompanyInventory.Quote(sc.Sim.State, SocialId);
            SetChildText(Card, "QuickSocialStatus", state);
            SetChildText(Card, "QuickSocialCondition", string.Format(sc.Tx("Kondisyon: {0:F2} / 100", "Condition: {0:F2} / 100"), quote.GetDouble("condition", 0.0)));
        }

        private static void SetChildText(Transform root, string name, string value)
        {
            var t = root.Find(name) ?? FindRecursive(root, name);
            var lbl = t != null ? t.GetComponent<TextMeshProUGUI>() : null;
            if (lbl != null) lbl.text = value;
        }

        private static Transform FindRecursive(Transform root, string name)
        {
            foreach (Transform child in root)
            {
                if (child.name == name) return child;
                var hit = FindRecursive(child, name);
                if (hit != null) return hit;
            }
            return null;
        }

        public void OpenStation(Menu080 sc, string id)
        {
            if (!sc.Data().GetDict("items").ContainsKey(id)) return;
            Clear();
            StationId = id;
            sc.SelectedItem = id;
            sc.Refresh();
        }

        public void OpenWorker(Menu080 sc, string id)
        {
            if (string.IsNullOrEmpty(id) || Member(sc, id).Count == 0) return;
            Clear();
            WorkerId = id;
            sc.SelectedItem = "";
            sc.Refresh();
        }

        public Dictionary<string, object> Member(Menu080 sc, string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                foreach (var e in sc.Sim.Employees())
                    if (e.GetString("id", "") == id) return e;
            }
            return new Dictionary<string, object>();
        }

        public string ActiveId(Menu080 sc, string desk)
        {
            return HybridDesk.ActiveWorker(sc.Data(), desk, sc.Sim.Office.GetInt("day", 1), sc.Sim.Office.GetDouble("minute", 540.0));
        }

        public string DeskNow(Menu080 sc, string id)
        {
            return HybridDesk.StationFor(sc.Data(), id, sc.Sim.Office.GetInt("day", 1), sc.Sim.Office.GetDouble("minute", 540.0));
        }

        public int WorkerIndex(Menu080 sc, string id)
        {
            if (sc.Crew == null) return -1;
            for (var i = 0; i < sc.Crew.Members.Count; i++)
                if (sc.Crew.Members[i].GetString("id", "") == id) return i;
            return -1;
        }

        public Dictionary<string, object> FitInfo(Menu080 sc, Dictionary<string, object> e, string desk)
        {
            if (e == null || e.Count == 0) return new Dictionary<string, object>();
            return StaffExpectations.Measure(sc.Sim.State, e, desk);
        }

        public TextMeshProUGUI ShortLine(Menu080 sc, Transform p, string id, string t, int x, int y, int w, int h, int px = 16, Color? c = null)
        {
            var line = sc.Put(t, x, y, w, h, px, c ?? TextPri, p);
            line.name = id;
            line.overflowMode = TextOverflowModes.Ellipsis;
            return line;
        }

        public Button Command(Menu080 sc, Transform p, string id, string title, Action fn, int x, int y, int w, bool hot = false)
        {
            return sc.Btn(id, title, fn, x, y, w, 40, hot, p);
        }

        public string InfoStamp(Menu080 sc, string desk, string who)
        {
            var d = sc.Sim.Office;
            var live = "";
            var i = WorkerIndex(sc, who);
            if (i >= 0 && sc.Crew != null && i < sc.Crew.Records.Count)
                live = $"{sc.OfficeHudRef.WorkerState(sc, i)}/{sc.Crew.DutyFor(i)}";
            if (!string.IsNullOrEmpty(desk) && sc.Data().GetDict("items").ContainsKey(desk))
            {
                var c = WorkstationConditions.Measure(sc.Sim.State, desk);
                live += $"|{c.GetDouble("climate", 22.0):F1}/{c.GetDouble("noise", 0.0):F2}/{c.GetDouble("net_speed", 1.0):F2}";
            }
            return $"{live}|{desk}|{who}|{HybridDesk.Window(d.GetInt("day", 1), d.GetDouble("minute", 540.0))}";
        }

        private static string DeskPcId(Dictionary<string, object> d, string desk)
        {
            foreach (var kv in d.GetDict("items"))
            {
                if (kv.Value is Dictionary<string, object> e && e.GetString("kind", "") == "pc" && e.GetString("desk", "") == desk)
                    return kv.Key;
            }
            return "";
        }

        public void Draw(Menu080 sc)
        {
            if (!string.IsNullOrEmpty(EquipId)) { DrawEquipment(sc); return; }
            if (!string.IsNullOrEmpty(SocialId)) { DrawSocial(sc); return; }
            var desk = !string.IsNullOrEmpty(StationId) ? StationId : DeskNow(sc, WorkerId);
            var who = !string.IsNullOrEmpty(WorkerId) ? WorkerId : ActiveId(sc, desk);
            var e = Member(sc, who);
            if ((!string.IsNullOrEmpty(StationId) && !sc.Data().GetDict("items").ContainsKey(StationId)) || (!string.IsNullOrEmpty(WorkerId) && e.Count == 0))
            {
                Clear();
                return;
            }
            var hasPc = !string.IsNullOrEmpty(StationId) && !string.IsNullOrEmpty(DeskPcId(sc.Data(), desk));
            var extra = !string.IsNullOrEmpty(WorkerId) ? 56 : (hasPc ? 48 : 0);
            var ch = 446 + extra;
            var topY = ClampCardY(sc, 134 - extra / 2, ch);
            Card = GlassCard(sc.Paper, 886, topY, 374, ch, GlassSheet, "QuickInspector");
            NeedsRows.Clear();
            CardStamp = InfoStamp(sc, desk, who);
            ShortLine(sc, Card, "QuickKind", !string.IsNullOrEmpty(WorkerId) ? $"{sc.Tx("PERSONEL", "STAFF")} · {HrUi.Role(sc, e.GetString("role", ""))}" : sc.Tx("İSTASYON", "WORKSTATION"), 15, 8, 250, 22, 12, Ice);
            var leadBadge = !string.IsNullOrEmpty(WorkerId) && PoliciesPanel.IsLeader(sc, WorkerId);
            ShortLine(sc, Card, "QuickTitle", !string.IsNullOrEmpty(WorkerId) ? e.GetString("name", "") : desk.ToUpper(), 15, 30, leadBadge ? 181 : 286, 30, 20, TextPri);
            if (leadBadge) PoliciesPanel.Badge(sc, Card, "QuickLeadBadge", 198, 35, 104);
            Command(sc, Card, "QuickClose", "×", () => Close(sc), 314, 9, 44);
            if (!string.IsNullOrEmpty(WorkerId)) DrawWorker(sc, desk, e);
            else DrawDesk(sc, desk, who, e);
            if (!string.IsNullOrEmpty(Feedback)) ShortLine(sc, Card, "QuickFeedback", Feedback, 14, 421 + (!string.IsNullOrEmpty(WorkerId) ? 56 : 0), 346, 22, 13, Amber);
        }

        private void DrawDesk(Menu080 sc, string desk, string who, Dictionary<string, object> e)
        {
            var m = WorkstationConditions.Measure(sc.Sim.State, desk);
            ShortLine(sc, Card, "QuickStatus", e.Count > 0 ? e.GetString("name", "") : sc.Tx("Şu an boş", "Available now"), 15, 64, 345, 25, 15, Ice);
            ShortLine(sc, Card, "QuickEnvironment", HrUi.Status(m.GetString("complaint", "")), 161, 33, 146, 28, 15, !string.IsNullOrEmpty(m.GetString("complaint", "")) ? MenuStyle071.Gold : Ice);
            ShortLine(sc, Card, "QuickFit", string.Format(sc.Tx("Net hız ×{0:F2}", "Net speed ×{0:F2}"), m.GetDouble("net_speed", 1.0)), 15, 175, 344, 20, 14, Ice);
            if (m.GetBool("meeting_access", false) && string.IsNullOrEmpty(Feedback))
                ShortLine(sc, Card, "QuickMeeting", MeetingLine(sc, true), 14, 421, 346, 22, 13, Emerald);
            Command(sc, Card, "QuickMove", sc.Tx("Taşı", "Move"), () => EditStation(sc, desk, "move"), 13, 330, 111);
            Command(sc, Card, "QuickDepot", sc.Tx("Depoya al", "Store"), () => EditStation(sc, desk, "store"), 249, 330, 111);
            var pcId = DeskPcId(sc.Data(), desk);
            if (!string.IsNullOrEmpty(pcId))
            {
                var pq = EquipmentMaintenance.Quote(sc.Sim.State, pcId);
                ShortLine(sc, Card, "QuickMaintenanceStatus", $"PC {Mathf.RoundToInt((float)pq.GetDouble("condition", 100.0))}% · {MaintenancePanel.StatusLabel(sc, pq.GetString("status", "good"))}", 15, 451, 197, 24, 14, MaintenancePanel.StatusColor(pq.GetString("status", "good")));
                var mb = Command(sc, Card, "QuickMaintenanceBtn", pq.GetString("action", "none") == "repair" ? sc.Tx("Tamir", "Repair") : sc.Tx("Bakım", "Service"), () => RunMaintenance(sc, pcId), 216, 445, 144, pq.GetBool("can_act", false));
                mb.interactable = pq.GetBool("can_act", false);
            }
        }

        private void DrawWorker(Menu080 sc, string desk, Dictionary<string, object> e)
        {
            var i = WorkerIndex(sc, WorkerId);
            var state = i >= 0 ? sc.OfficeHudRef.StateLabel(sc, sc.OfficeHudRef.WorkerState(sc, i)) : "";
            ShortLine(sc, Card, "QuickStatus", $"{state}   ·   {(string.IsNullOrEmpty(desk) ? sc.Tx("Etkin masa yok", "No active station") : desk.ToUpper())}", 15, 62, 345, 22, 15, Ice);
            var info = HrUi.Effects(sc, i);
            ShortLine(sc, Card, "QuickTrait", info.Title, 15, 84, 344, 22, 15, MenuStyle071.Lime);
            ShortLine(sc, Card, "QuickEffect", info.Detail, 15, 106, 344, 21, 14, info.Warning ? MenuStyle071.Gold : MenuStyle071.Ink);
            string[] keys = { "energy", "hunger", "motivation", "comfort", "stress" };
            string[] labels = { sc.Tx("Enerji", "Energy"), sc.Tx("Açlık", "Hunger"), sc.Tx("Motivasyon", "Motivation"), sc.Tx("Konfor", "Comfort"), sc.Tx("Stres", "Stress") };
            for (var n = 0; n < keys.Length; n++)
            {
                var y = 149 + n * 21;
                var key = keys[n];
                ShortLine(sc, Card, "QuickNeedLabel" + key, labels[n], 15, y, 118, 20, 14);
                var track = UiHelpers.CreatePanel("Track_" + key, Card, new Color(1f, 1f, 1f, 0.12f));
                MenuStyle071.Place(track, 139, y + 8, 169, 4);
                var fill = UiHelpers.CreatePanel("Fill_" + key, track, key == "hunger" || key == "stress" ? Amber : Ice);
                MenuStyle071.Place(fill, 0, 0, 0, 4);
                var val = ShortLine(sc, Card, "QuickNeedValue" + key, "", 314, y, 43, 20, 14);
                val.alignment = TextAlignmentOptions.Right;
                NeedsRows[key] = (fill, val);
            }
            UpdateNeeds(sc, i);
            if (!string.IsNullOrEmpty(desk) && string.IsNullOrEmpty(Feedback))
                Command(sc, Card, "QuickStation", sc.Tx("İstasyonu incele", "Inspect workstation"), () => OpenStation(sc, desk), 13, 408, 347);
        }

        public void EditStation(Menu080 sc, string desk, string mode)
        {
            Clear();
            if (!sc.Building) sc.ToggleBuild();
            sc.SelectedItem = desk;
            if (mode == "store") sc.ChooseTool("select");
            sc.Refresh();
        }

        public void UpdateNeeds(Menu080 sc, int i)
        {
            if (sc.Crew == null || i < 0 || i >= sc.Crew.Records.Count) return;
            var vals = sc.Crew.Records[i].GetDict("needs");
            foreach (var kv in NeedsRows)
            {
                if (kv.Value.Fill == null || kv.Value.Value == null) continue;
                var v = (float)vals.GetDouble(kv.Key, 0.0);
                kv.Value.Fill.sizeDelta = new Vector2(169f * Mathf.Clamp01(v / 100f), 4f);
                kv.Value.Value.text = Mathf.RoundToInt(v).ToString();
            }
        }

        public void CollectAlerts(Menu080 sc, List<Dictionary<string, object>> outList)
        {
            var d = sc.Data();
            var alert = FinanceSummary.Health(sc.Sim.State).GetString("alert", "");
            if (!string.IsNullOrEmpty(alert))
                NotificationCenter.Add(outList, "ChipFinance", "finance", alert == "debt" ? sc.Tx("Ödenmemiş borç", "Unpaid debt") : sc.Tx("Nakit kritik", "Low cash"));
            var homeless = 0;
            var gaps = 0;
            if (sc.Sim.Phase <= 8)
            {
                foreach (var e in sc.Sim.Employees())
                {
                    if (e.Count == 0) continue;
                    var id = e.GetString("id", "");
                    var desk = DeskNow(sc, id);
                    if (string.IsNullOrEmpty(desk) && !HybridDesk.ScheduledPerson(d, id)) homeless++;
                    if (!string.IsNullOrEmpty(desk) && FitInfo(sc, e, desk).GetList("missing").Count > 0) gaps++;
                }
            }
            NotificationCenter.Add(outList, "ChipStaff", "team", sc.Tx("Masasız personel", "Unassigned staff"), homeless);
            NotificationCenter.Add(outList, "ChipEquipment", "shop", sc.Tx("Eksik ekipman", "Equipment gap"), gaps);
            if (sc.Sim.Phase == 0) NotificationCenter.Add(outList, "ChipJobs", "jobs", sc.Tx("Bekleyen teklifler", "Pending offers"), Shift.Offers.Count);
        }

        public void Tick(Menu080 sc, float delta)
        {
            if (sc.Building || sc.Stage != "play") return;
            Elapsed += delta;
            if (Elapsed < 0.7f) return;
            Elapsed = 0f;
            sc.OfficeHudRef.Notifications.Update(sc);
            if (Active() && Card != null)
            {
                if (!string.IsNullOrEmpty(EquipId))
                {
                    if (!sc.Data().GetDict("items").ContainsKey(EquipId)) Close(sc);
                    return;
                }
                if (!string.IsNullOrEmpty(SocialId))
                {
                    if (!sc.Data().GetDict("items").ContainsKey(SocialId)) Close(sc);
                    else UpdateSocial(sc);
                    return;
                }
                var desk = !string.IsNullOrEmpty(StationId) ? StationId : DeskNow(sc, WorkerId);
                var who = !string.IsNullOrEmpty(WorkerId) ? WorkerId : ActiveId(sc, desk);
                if (CardStamp != InfoStamp(sc, desk, who)) { sc.Refresh(); return; }
                UpdateNeeds(sc, WorkerIndex(sc, WorkerId));
            }
        }
    }
}
